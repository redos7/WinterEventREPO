using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;
namespace StarlightCabaret
{
    /// What the event asks of a gamepad in the world. Use is the game's own interact button; every other one is pressed
    /// while the D-pad is held down (the one direction the game leaves unbound).
    internal enum PadKey{Use,Role,Leave,Air,Second,Applause,Cheer,Party,DeckPlay,DeckNext,DeckMic,Desk,Bag,BagPrev,BagNext}

    /// (2.34.34) The gamepad in the world: one layer over the game's own bindings. While the D-pad is held down the game's
    /// actions on the other buttons are switched off (its own DisableControlsSpecific), so a press is one thing or the other.
    /// The menus are PadMenu's.
    [DefaultExecutionOrder(-500)]
    internal sealed class Pad:MonoBehaviour
    {
        /// The game says a gamepad is what the player holds now (it changes with the last thing touched).
        internal static bool On=>InputManager.instance&&SemiFunc.InputMode()==InputModes.Gamepad;
        internal static Gamepad Device=>On?Gamepad.current:null;
        /// The D-pad is held down in the event's world (or in the lobby the host leaves from).
        internal static bool Layer{get;private set;}
        static List<InputKey> off;static bool aimOff;
        static readonly AccessTools.FieldRef<InputManager,List<InputKey>> OffList=AccessTools.FieldRefAccess<InputManager,List<InputKey>>("disableControlsIncludeList");
        static readonly AccessTools.FieldRef<InputManager,float> OffTimer=AccessTools.FieldRefAccess<InputManager,float>("disableControlsIncludeTimer"),AimTimer=AccessTools.FieldRefAccess<InputManager,float>("disableAimingTimer");
        static bool tail,useTaken;static int scopeFrame=-10;
        static bool Here=>WorldKeys.Live&&CabaretPlugin.TakesKeys;
        static readonly List<InputKey> LayerOff=new List<InputKey>(),ScopeOff=new List<InputKey>{InputKey.Map,InputKey.Grab,InputKey.PushPull,InputKey.Push,InputKey.Pull,InputKey.Rotate,
            InputKey.Inventory1,InputKey.Inventory2,InputKey.Inventory3,InputKey.ExpressionWheel};
        static readonly InputKey[] Taken={InputKey.Jump,InputKey.Interact,InputKey.Map,InputKey.ExpressionWheel,InputKey.Rotate,InputKey.Tumble,InputKey.Crouch,InputKey.PushPull,InputKey.Push,InputKey.Pull,
            InputKey.Inventory1,InputKey.Inventory2,InputKey.Inventory3,InputKey.Menu,InputKey.Back,InputKey.DebugConsole};
        static IEnumerable<ButtonControl> Buttons(Gamepad g){yield return g.buttonSouth;yield return g.buttonEast;yield return g.buttonWest;yield return g.buttonNorth;yield return g.leftShoulder;yield return g.rightShoulder;
            yield return g.leftTrigger;yield return g.rightTrigger;yield return g.rightStickButton;yield return g.startButton;yield return g.selectButton;}
        void Update()
        {
            var g=Device;bool here=g!=null&&Here;
            // A thumb rolling over from a slot of the inventory does not open the layer; once open it stays till let go.
            Layer=here&&!Places.LensOpen&&!EveningDevice.Open&&g.dpad.down.isPressed&&(Layer||!g.dpad.left.isPressed&&!g.dpad.right.isPressed);
            // A button pressed in the layer stays the layer's until it is let go (else the game would take the rest of it).
            tail=Layer||tail&&here&&Buttons(g).Any(b=>b.isPressed);
            // A rebound Interact can be the top button, a trigger or a bumper.
            useTaken=g!=null&&(Layer||useTaken&&!InputManager.instance.KeyDown(InputKey.Interact,true))&&
                (InputManager.instance.KeyHold(InputKey.Interact,true)||InputManager.instance.KeyUp(InputKey.Interact,true));
            if(tail)
            {
                LayerOff.Clear();LayerOff.AddRange(Taken);
                // What is in the hand stays in it; the DJ's right stick is the crossfader here, everybody else's still looks.
                if(!(PhysGrabber.instance&&PhysGrabber.instance.grabbed))LayerOff.Add(InputKey.Grab);
                if(DjDeck.KeysActive){InputManager.instance.DisableAiming(.1f);aimOff=true;}
                InputManager.instance.DisableControlsSpecific(.1f,LayerOff);off=LayerOff;
            }
            // Reserve Back and the inventory slots on the first frame after opening the lens too.
            else if(g!=null&&(Places.LensOpen||Time.frameCount-scopeFrame<=2)){InputManager.instance.DisableControlsSpecific(.1f,ScopeOff);off=ScopeOff;}
            else if(off!=null)
            {
                // Given back at once, not when the game's own countdown gets there; another's list is left alone.
                var im=InputManager.instance;if(im){if(ReferenceEquals(OffList(im),off))OffTimer(im)=0;if(aimOff)AimTimer(im)=0;}
                off=null;aimOff=false;
            }
            Card();
            // (Here, before any page looks at the keyboard: the desks take a letter with no field open as the start of a search.)
            RoleDesk.Frame();
        }
        static ButtonControl Of(PadKey key,Gamepad g)
        {
            switch(key)
            {
                case PadKey.Role:return g.rightTrigger;
                case PadKey.Leave:return g.leftTrigger;
                case PadKey.Air:case PadKey.Party:case PadKey.DeckMic:return g.rightStickButton;
                case PadKey.Second:return g.buttonNorth;
                case PadKey.Applause:case PadKey.DeckPlay:return g.buttonSouth;
                case PadKey.Cheer:case PadKey.DeckNext:return g.buttonEast;
                case PadKey.Desk:return g.selectButton;
                case PadKey.BagPrev:return g.leftShoulder;
                case PadKey.BagNext:return g.rightShoulder;
                default:return g.buttonWest;
            }
        }
        static string PathOf(PadKey key)
        {
            switch(key)
            {
                case PadKey.Role:return "rightTrigger";
                case PadKey.Leave:return "leftTrigger";
                case PadKey.Air:case PadKey.Party:case PadKey.DeckMic:return "rightStickPress";
                case PadKey.Second:return "buttonNorth";
                case PadKey.Applause:case PadKey.DeckPlay:return "buttonSouth";
                case PadKey.Cheer:case PadKey.DeckNext:return "buttonEast";
                case PadKey.Desk:return "select";
                case PadKey.BagPrev:return "leftShoulder";
                case PadKey.BagNext:return "rightShoulder";
                default:return "buttonWest";
            }
        }
        internal static bool Down(PadKey key)
        {
            var g=Device;if(g==null||EveningDevice.Open)return false;
            if(key==PadKey.Use)return !Layer&&!tail&&InputManager.instance.KeyDown(InputKey.Interact,true);
            return Layer&&Of(key,g).wasPressedThisFrame;
        }
        /// The use button, held (a throw gathered, snow packed, a berth left).
        internal static bool UseHeld=>On&&!EveningDevice.Open&&!useTaken&&InputManager.instance.KeyHold(InputKey.Interact,true);
        internal static bool UseUp=>On&&!useTaken&&InputManager.instance.KeyUp(InputKey.Interact,true);
        /// A key of the world's as the pad has it (WorldKeys.Down asks for every one of them).
        internal static bool World(KeyCode key)
        {
            if(!On)return false;if(key==CabaretPlugin.UseKey&&!Places.LensOpen)return Down(PadKey.Use);
            switch(key)
            {
                case KeyCode.T:case KeyCode.Y:return Down(PadKey.Second);
                case KeyCode.Q:case KeyCode.X:return Down(PadKey.Leave);
                case KeyCode.W:return Reverser<0;case KeyCode.S:return Reverser>0;case KeyCode.Space:return Brake;
                case KeyCode.Escape:return ScopeBack();
                case KeyCode.Alpha1:return Slot(0);case KeyCode.Alpha2:return Slot(1);case KeyCode.Alpha3:return Slot(2);case KeyCode.Alpha4:return Slot(3);
                default:return false;
            }
        }
        /// The use key on either device.
        internal static bool KeyDown(KeyCode key)=>Input.GetKeyDown(key)||Down(PadKey.Use);
        internal static bool KeyHeld(KeyCode key)=>Input.GetKey(key)||UseHeld;
        internal static bool KeyUp(KeyCode key)=>Input.GetKeyUp(key)||UseUp;
        // ---- a view that takes the player's eyes (the telescope, the planets, the owl's flight, the moon line): asked each
        // frame it is open. Back leaves it; the map, the hands and the slots are not the game's meanwhile.
        // If Interact took Back or a trigger, its old west button is free for that lens control.
        static bool Uses(string name)=>Binding(InputKey.Interact)?.EndsWith(name,StringComparison.Ordinal)==true;
        static ButtonControl LensButton(Gamepad g,ButtonControl button)=>Uses(button.name)?g.buttonWest:button;
        internal static string LensWord(string name)=>Word(Uses(name)?"buttonWest":name);
        internal static bool ScopeBack(){scopeFrame=Time.frameCount;var g=Device;return g!=null&&!Layer&&!WorldKeys.Typing&&LensButton(g,g.buttonEast).wasPressedThisFrame;}
        /// Triggers: closer (right) and wider (left), -1..1.
        internal static float Zoom{get{var g=Device;return g==null||Layer||WorldKeys.Typing?0:LensButton(g,g.rightTrigger).ReadValue()-LensButton(g,g.leftTrigger).ReadValue();}}
        /// The planets: the D-pad's left, up and right are 1, 2 and 3, as they are the game's three slots; the top button is 4.
        internal static bool Slot(int i){var g=Device;return g!=null&&!Layer&&!WorldKeys.Typing&&(i==0?g.dpad.left:i==1?g.dpad.up:i==2?g.dpad.right:g.buttonNorth).wasPressedThisFrame;}
        /// The trigger one grabs with, pressed: a hand held out (to the Mouse King).
        internal static bool Reach{get{var g=Device;return g!=null&&!Layer&&!WorldKeys.Typing&&g.rightTrigger.wasPressedThisFrame;}}
        /// The engine driver's stick: pushed ahead (-1, as W), pulled back (1, as S).
        internal static int Reverser{get{var g=Device;return g==null||Layer||WorldKeys.Typing?0:g.leftStick.up.wasPressedThisFrame?-1:g.leftStick.down.wasPressedThisFrame?1:0;}}
        internal static bool Brake=>On&&!Layer&&!WorldKeys.Typing&&InputManager.instance.KeyDown(InputKey.Jump,true);
        /// The DJ's right stick inside the layer: the crossfader across, the music's level up and down.
        internal static Vector2 Mix{get{var g=Device;return g!=null&&Layer?g.rightStick.ReadValue():Vector2.zero;}}
        /// The operator's flight: up with the jump button, down with the crouch button, held.
        internal static float Climb{get{var g=Device;return g==null||Layer?0:(InputManager.instance.KeyHold(InputKey.Jump,true)?1:0)-(InputManager.instance.KeyHold(InputKey.Crouch,true)?1:0);}}

        // ---- names
        static readonly Dictionary<string,string[]> Words=new Dictionary<string,string[]>
        {
            // Xbox (and anything unknown), PlayStation, Switch
            {"buttonSouth",new[]{"A","×","B"}},{"buttonEast",new[]{"B","○","A"}},{"buttonWest",new[]{"X","□","Y"}},{"buttonNorth",new[]{"Y","△","X"}},
            {"leftShoulder",new[]{"LB","L1","L"}},{"rightShoulder",new[]{"RB","R1","R"}},{"leftTrigger",new[]{"LT","L2","ZL"}},{"rightTrigger",new[]{"RT","R2","ZR"}},
            {"leftStickPress",new[]{"L3","L3","L3"}},{"rightStickPress",new[]{"R3","R3","R3"}},{"start",new[]{"Menu","Options","+"}},{"select",new[]{"View","Create","−"}}
        };
        internal static InputDeviceType Kind=>InputGlyphs.CurrentDevice;
        /// A button in plain words, for our own small labels (their type has no pictures of buttons).
        internal static string Word(string path)
        {
            path=path.Replace("<Gamepad>/","");if(path=="dpad/down")return L.T("крест вниз");
            if(!Words.TryGetValue(path,out var w))return path;var kind=Kind;return w[kind==InputDeviceType.PlayStation?1:kind==InputDeviceType.Switch?2:0];
        }
        static readonly MethodInfo TagOf=AccessTools.Method(typeof(InputGlyphs),"TagForPath");
        /// The game's own picture of a button, for the prompt line (its type draws them); the word where it has none.
        static string Glyph(string path)
        {
            try
            {
                string tag=TagOf?.Invoke(null,new object[]{"<Gamepad>/"+(path=="dpad/down"?"dpad":path),Kind,InputKey.Interact,false}) as string;
                if(tag!=null&&tag.StartsWith("<sprite"))return path=="dpad/down"?tag+L.T(" вниз"):tag;
            }
            catch(Exception){}
            return Word(path);
        }
        internal static string Binding(InputKey key)
        {
            try{return InputManager.instance.GetActiveControlPath(key);}catch(Exception){return null;}
        }
        static string PathFor(InputKey key,string fallback){var p=Binding(key);return string.IsNullOrEmpty(p)?fallback:p.Replace("<Gamepad>/","");}
        internal static string MapButton=>Word(PathFor(InputKey.Map,"buttonEast"));
        internal static string Name(PadKey key,bool pictures=false)
        {
            string Say(string path)=>pictures?Glyph(path):Word(path);
            return key==PadKey.Use?Say(PathFor(InputKey.Interact,"buttonWest")):Say("dpad/down")+" + "+Say(PathOf(key));
        }
        /// The keyboard's name as it is, or the pad's while the pad is in use.
        internal static string Say(string keyboard,PadKey key)=>On?Name(key):keyboard;

        // ---- hints: «E   Сесть», «[F] …», «держать E: бросить» are written with the keyboard's keys wherever they are made;
        // here the keys are named again for a pad.
        static readonly Regex Bracketed=new Regex(@"\[([^\]\n<>]{1,32})\]",RegexOptions.Compiled);
        static Regex loose;
        static KeyCode hintUse;
        static string lastHint,lastSaid,lastBinding;static bool lastPictures;static InputDeviceType lastKind;
        static string Named(string key,bool pictures)
        {
            var plugin=CabaretPlugin.KeyNames;
            if(key==plugin.use)return Name(PadKey.Use,pictures);
            if(key==plugin.play||key=="T"||key=="Y")return Name(PadKey.Second,pictures);
            if(key==plugin.desk)return Name(PadKey.Desk,pictures);
            switch(key)
            {
                case "F":return Name(PadKey.Role,pictures);
                case "Q":case "X":return Name(PadKey.Leave,pictures);
                case "R":return Name(PadKey.Air,pictures);
                case "P":return Name(PadKey.Party,pictures);
                case "N":return Name(PadKey.DeckNext,pictures);
                case "M":return Name(PadKey.DeckMic,pictures);
                case "B":return Name(PadKey.Applause,pictures);
                case "V":return Name(PadKey.Cheer,pictures);
                case "Esc":return pictures?Glyph("start"):Word("start");
                case "Shift+9":case "0":case "5":case "6":case "7":case "8":case "9":return Name(PadKey.Bag,pictures);
            }
            if(key==L.T("Пробел"))return Name(PadKey.DeckPlay,pictures);
            if(key==L.T("Стрелки"))return (pictures?Glyph("dpad/down"):Word("dpad/down"))+" + "+L.T("правый стик");
            if(key==L.T("Пробел/Ctrl"))return pictures?Glyph("buttonSouth")+"/"+Glyph("rightStickPress"):Word("buttonSouth")+"/"+Word("rightStickPress");
            return null;
        }
        internal static string Hint(string text,bool pictures=false)
        {
            if(!On||string.IsNullOrEmpty(text))return text;
            // The display can change without the text changing, e.g. rebinding Interact in the pause menu.
            var binding=Binding(InputKey.Interact);
            if(loose==null||hintUse!=CabaretPlugin.UseKey)
            {
                hintUse=CabaretPlugin.UseKey;
                loose=new Regex(@"(?<![\p{L}\p{N}\[<=#/.,«""+–-])("+Regex.Escape(hintUse.ToString())+@"|Shift\+9|F\d{1,2}|Esc|[A-Z]|[05-9])(?=\s{2,}|:\s|\s[—-]\s|\s(?:или|or|for)\s|(?<=[A-Za-z])\))",RegexOptions.Compiled); // loc:keep
            }
            else if(text==lastHint&&pictures==lastPictures&&Kind==lastKind&&binding==lastBinding)return lastSaid;
            string said=Bracketed.Replace(text,m=>{string n=Named(m.Groups[1].Value,pictures);return n==null?m.Value:pictures?n:"["+n+"]";});
            said=loose.Replace(said,m=>Named(m.Groups[1].Value,pictures)??m.Value);
            string grab=pictures?Glyph("rightTrigger"):Word("rightTrigger");said=said.Replace("ЛКМ",grab).Replace("LMB",grab); // loc:keep
            lastHint=text;lastPictures=pictures;lastKind=Kind;lastBinding=binding;return lastSaid=said;
        }

        /// «▼ + RT …  ·  ▼ + LT …»: the held button named once a row, the rest of the row being pressed while it is held.
        internal static string Once(string text)
        {
            if(!On||string.IsNullOrEmpty(text))return text;string held=Glyph("dpad/down")+" + ";var rows=text.Split('\n');
            for(int i=0;i<rows.Length;i++){int at=rows[i].IndexOf(held,StringComparison.Ordinal);if(at<0)continue;at+=held.Length;rows[i]=rows[i].Substring(0,at)+rows[i].Substring(at).Replace(held,"");}
            return string.Join("\n",rows);
        }

        // ---- the card: what the layer does here and now, while it is held
        GameObject card;RectTransform plate;TextMeshProUGUI rows;string cardSaid;float heldSince=-1;
        /// A second action was offered by whatever is near (a bell to hear, the cat to play with): said on the card.
        static int secondFrame=-10;internal static void OfferSecond()=>secondFrame=Time.frameCount;
        static IEnumerable<(string name,string says)> Lines()
        {
            string B(PadKey k)=>Word(PathOf(k));
            if(!CabaretPlugin.Inside)yield break;
            if(Places.Piloting)
            {
                yield return (B(PadKey.Second),L.T("Сменить подарок"));
                yield return (B(PadKey.Leave),L.T("Вернуться к лавке"));
                yield break;
            }
            bool dj=DjDeck.KeysActive;string role=NativeCabaretClient.Viewing&&StageRoles.Supported?(string)StageRoles.Mine?["role"]?["kind"]??"guest":"guest";
            if(dj)
            {
                yield return (B(PadKey.DeckPlay),L.T("Пуск / пауза"));yield return (B(PadKey.DeckNext),L.T("Следующий трек"));yield return (B(PadKey.DeckMic),L.T("Микрофон"));
                yield return (L.T("Правый стик"),L.T("Кроссфейдер / музыка"));
            }
            else if(Karaoke.CanReact){yield return (B(PadKey.Applause),L.T("Аплодисменты"));yield return (B(PadKey.Cheer),L.T("Браво"));}
            if(Karaoke.CanVote)yield return (B(PadKey.BagPrev)+" / "+B(PadKey.BagNext),L.T("Оценка: меньше / больше")+(Karaoke.VoteFor(Karaoke.RunN)>0?"  ·  "+Karaoke.VoteFor(Karaoke.RunN):""));
            else if(GoodsStage.PadSays is string bag){yield return (B(PadKey.BagPrev)+" / "+B(PadKey.BagNext),L.T("Выбрать в инвентаре"));yield return (B(PadKey.Bag),bag);}
            else if(FestiveShop.PadBag!=null){yield return (B(PadKey.BagPrev)+" / "+B(PadKey.BagNext),L.T("Выбрать в сумке"));yield return (B(PadKey.Bag),FestiveShop.PadBag);}
            if(Time.frameCount-secondFrame<=2)yield return (B(PadKey.Second),L.T("Второе действие рядом"));
            if(role=="host")yield return (B(PadKey.Role),L.T("Взять или вернуть микрофон"));
            else if(role=="dj")yield return (B(PadKey.Role),L.T("За пульт / отойти"));
            else if(role=="operator"){yield return (B(PadKey.Role),L.T("Скрыться / показаться"));yield return (B(PadKey.Leave),L.T("Взлететь / приземлиться"));yield return (B(PadKey.Air),L.T("В эфир / снять"));}
            else if(PartyGame.SignupOpen)yield return (B(PadKey.Party),L.T("Записаться на игру / отказаться"));
            if(RoleDesk.Role is string desk)yield return (B(PadKey.Desk),RoleDesk.Named(desk));
        }
        void Card()
        {
            if(!Layer){heldSince=-1;if(card&&card.activeSelf)card.SetActive(false);return;}
            if(heldSince<0)heldSince=Time.unscaledTime;
            // Only for one who holds and looks, not for a quick press of a known pair.
            if(Time.unscaledTime-heldSince<.18f)return;
            if(!card&&!BuildCard())return;
            var lines=Lines().ToList();
            if(lines.Count==0){card.SetActive(false);return;}
            string all=string.Join("\n",lines.Select(l=>l.name+"\t"+l.says));
            if(all!=cardSaid)
            {
                // One text, the words at a tab stop: two columns of their own drifted apart where a fallback face lent letters.
                cardSaid=all;float nw=lines.Max(l=>rows.GetPreferredValues(l.name).x),sw=lines.Max(l=>rows.GetPreferredValues(l.says).x);
                rows.text=string.Join("\n",lines.Select(l=>"<color=#FFD66B>"+l.name+"</color><pos="+Mathf.CeilToInt(nw+16)+"px>"+l.says));
                float h=rows.GetPreferredValues(rows.text).y;plate.sizeDelta=new Vector2(nw+sw+48,h+18);rows.rectTransform.anchoredPosition=new Vector2(15,-9);rows.rectTransform.sizeDelta=new Vector2(nw+sw+20,h);
            }
            if(!card.activeSelf)card.SetActive(true);
        }
        bool BuildCard()
        {
            var font=Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().Select(t=>t.font).FirstOrDefault(f=>f);if(!font)return false;
            card=new GameObject("Gamepad layer",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler)){layer=5};DontDestroyOnLoad(card);
            var canvas=card.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=7;
            var scaler=card.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=1;
            var back=new GameObject("Plate",typeof(RectTransform),typeof(Image)).GetComponent<Image>();back.transform.SetParent(card.transform,false);back.color=new Color(.04f,.05f,.08f,.86f);back.raycastTarget=false;
            plate=back.rectTransform;plate.anchorMin=plate.anchorMax=plate.pivot=new Vector2(.5f,0);plate.anchoredPosition=new Vector2(0,150);
            TextMeshProUGUI Text(string name,Color colour)
            {
                var t=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();t.transform.SetParent(plate,false);
                t.font=font;t.fontSize=18;t.color=colour;t.richText=true;t.raycastTarget=false;t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Overflow;
                t.alignment=TextAlignmentOptions.TopLeft;t.enableAutoSizing=false;t.margin=Vector4.zero;
                t.rectTransform.anchorMin=t.rectTransform.anchorMax=t.rectTransform.pivot=new Vector2(0,1);return t;
            }
            rows=Text("Buttons",DeskKit.Ink);card.SetActive(false);return true;
        }
        void OnDestroy(){if(card)Destroy(card);}
    }
}
