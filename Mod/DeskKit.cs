using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
namespace StarlightCabaret
{
    // The pieces the host's and the operator's desk (QuestConsole, 2.25) are made of: the game's own menu buttons
    // (hover, click, sound, gamepad focus), its font and its settings slider's sprites, laid out freely on the stock
    // pop-up panel. Everything is placed from the top-left corner of its parent, in menu units (the menu canvas is about
    // 720 by 405). A widget is built once and then only rewritten in place: nothing is taken from under the pointer.
    internal sealed class DeskKit
    {
        internal static readonly Color Ink=new Color(.87f,.90f,.92f,1),Dim=new Color(.70f,.75f,.81f,1),Gold=new Color(1f,.84f,.42f,1),
            Hot=new Color(1f,.45f,.36f,1),Go=new Color(.45f,.92f,.55f,1),Panel=new Color(.55f,.68f,.9f,.06f),PanelHi=new Color(.55f,.68f,.9f,.11f),
            Line=new Color(.55f,.68f,.9f,.22f),Free=new Color(.42f,.48f,.56f,1),Busy=new Color(1f,.74f,.25f,1),Late=new Color(1f,.38f,.30f,1),Cold=new Color(.50f,.72f,1f,1);
        /// A team's own colour (chips, roster swatches, room cards): eight hues that read apart on the dark panel.
        static readonly Color[] Teams={new Color(.98f,.36f,.33f),new Color(.36f,.66f,1f),new Color(.45f,.88f,.42f),new Color(1f,.80f,.25f),new Color(.80f,.50f,1f),new Color(.27f,.88f,.86f),new Color(1f,.55f,.80f),new Color(1f,.60f,.22f)};
        internal static Color TeamColour(int id)=>id<=0?new Color(.55f,.58f,.62f):Teams[(id-1)%Teams.Length];
        internal static Color Faded(Color c,float a)=>new Color(c.r,c.g,c.b,a);
        internal bool NavigationChanged;
        internal readonly MenuPage Page;readonly MenuButton template;internal readonly TMP_FontAsset Font;internal readonly float Type;
        internal DeskKit(MenuPage page,MenuButton template,TMP_FontAsset font)
        {
            Page=page;this.template=template;Font=font;
            var sample=template.GetComponentInChildren<TextMeshProUGUI>(true);Type=sample.enableAutoSizing?sample.fontSizeMax:sample.fontSize;
        }
        // ---- placing
        internal static RectTransform Put(RectTransform r,float x,float y,float w,float h)
        {
            r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.sizeDelta=new Vector2(w,h);r.anchoredPosition=new Vector2(x,-y);return r;
        }
        internal static RectTransform Node(string name,Transform parent,float x,float y,float w,float h)
        {
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);return Put(r,x,y,w,h);
        }
        internal static Image Box(string name,Transform parent,float x,float y,float w,float h,Color colour)
        {
            var r=Node(name,parent,x,y,w,h);var image=r.gameObject.AddComponent<Image>();image.color=colour;image.raycastTarget=false;return image;
        }
        internal TextMeshProUGUI Text(string name,Transform parent,float x,float y,float w,float h,float size,Color colour,TextAlignmentOptions align=TextAlignmentOptions.Left)
        {
            var t=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();t.transform.SetParent(parent,false);
            t.font=Font;t.fontSize=size;t.color=colour;t.raycastTarget=false;t.richText=false;t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Ellipsis;
            t.alignment=align;t.verticalAlignment=VerticalAlignmentOptions.Middle;t.margin=Vector4.zero;
            // y is the line's middle. Taller than its line: a glyph from a fallback font (a dash, «») is higher than the line
            // and would count as overflow.
            Put(t.rectTransform,x,y-h/2-6,w,h+12);return t;
        }
        internal static void Say(TextMeshProUGUI t,string text){if(t&&t.text!=(text??""))t.text=text??"";}
        internal static void Tint(Graphic g,Color c){if(g&&g.color!=c)g.color=c;}
        internal static void Show(Component c,bool on){if(c&&c.gameObject.activeSelf!=on)c.gameObject.SetActive(on);}
        // ---- the pointer
        internal static Vector2 Local(RectTransform r)=>CabaretMenuPointer.Local(r);
        internal static bool Over(RectTransform r)=>r&&r.gameObject.activeInHierarchy&&r.rect.Contains(Local(r));
        internal static bool Pressed=>Pad.On?PadMenu.Drives&&SemiFunc.InputUIClick():Input.GetMouseButtonDown(0);
        internal static bool Held=>Pad.On?PadMenu.Drives&&SemiFunc.InputHold(InputKey.UIClick):Input.GetMouseButton(0);
        internal void Hover()=>MenuManager.instance.MenuEffectHover();
        internal void Click()=>MenuManager.instance.MenuEffectClick(MenuManager.MenuClickEffectType.Action,Page);
        internal void Tick()=>MenuManager.instance.MenuEffectClick(MenuManager.MenuClickEffectType.Tick,Page);
        // ---- the game's button
        internal MenuButton Button(Transform parent,string label,UnityAction action,float scale)
        {
            var b=UnityEngine.Object.Instantiate(template,parent,false);b.name="Desk "+label;b.maxWidth=float.PositiveInfinity;b.resizeButton=true;
            CabaretPauseMenu.SetAction(b,label,action);b.transform.localScale=Vector3.one*scale;CabaretPauseMenu.Fit(b,Type);return b;
        }
        /// A button whose left edge is at x and whose middle is y below its parent's top-left corner (the parent's pivot).
        internal float Place(MenuButton b,float x,float y)
        {
            // (2.34.30) The word it is to say, before it is measured: the stock pop-up writes its button's new name into the
            // label a frame later, so «Назад» was given the width of the «OK» still standing there.
            var word=b.GetComponentInChildren<TextMeshProUGUI>(true);if(word.text!=b.buttonTextString)word.text=b.buttonTextString;
            var r=(RectTransform)b.transform;float s=r.localScale.x;float w=CabaretPauseMenu.Fit(b,Type)*s;
            CabaretPauseMenu.Pin(r,new Vector3(x+r.pivot.x*w,-y+(r.pivot.y-.5f)*r.sizeDelta.y*s,0));b.GetComponent<MenuPin>().Word=Type;return w;
        }
        internal static string Label(MenuButton b)=>b?b.buttonTextString:"";
        /// Another word on a button laid here: its box follows the word and its left edge stays (2.34.30: the box kept the
        /// old word's width, and the end of a longer one took no click). What is laid by
        /// something else (a plate, a menu row) is left to it.
        internal static void Relabel(MenuButton b,string label)
        {
            if(!b||b.buttonTextString==label)return;b.buttonTextString=label;var word=b.GetComponentInChildren<TextMeshProUGUI>(true);word.text=label;
            var pin=b.GetComponent<MenuPin>();if(!pin||pin.Word<=0)return;float type=pin.Word;
            var r=(RectTransform)b.transform;float was=r.sizeDelta.x,now=CabaretPauseMenu.Fit(b,type);
            CabaretPauseMenu.Pin(r,pin.Local+Vector3.right*((now-was)*r.localScale.x*r.pivot.x));pin.Word=type;
        }
        internal static void Rebind(MenuButton b,UnityAction action){var ui=b.GetComponent<Button>();ui.onClick=new Button.ButtonClickedEvent();ui.onClick.AddListener(action);}
        internal static void Enable(MenuButton b,bool on)
        {
            if(!b||b.gameObject.activeSelf==on)return;b.gameObject.SetActive(on);var e=b.GetComponent<MenuSelectableElement>();if(e)e.interactable=on;
        }
        internal static void Colour(MenuButton b,Color normal)
        {
            if(!b)return;b.customColors=true;if(b.colorNormal==normal)return;b.colorNormal=normal;b.colorHover=Color.white;b.colorClick=Gold;
            var t=b.GetComponentInChildren<TextMeshProUGUI>(true);if(t)t.color=normal;
        }
        // ---- the settings slider's look (its track, fill and pointer sprites), for faders and timelines
        static MenuSlider stockSlider;
        internal static MenuSlider StockSlider()
        {
            if(stockSlider)return stockSlider;
            foreach(var p in MenuManager.instance.menuPages)
            {
                if(!p.menuPage||(p.menuPageIndex!=MenuPageIndex.SettingsAudio&&p.menuPageIndex!=MenuPageIndex.SettingsGameplay))continue;
                var s=p.menuPage.GetComponentsInChildren<MenuSlider>(true).FirstOrDefault(x=>x.hasBar&&!x.hasCustomOptions);if(s){stockSlider=s;break;}
            }
            return stockSlider;
        }
        static Image Look(Transform t)=>t?t.GetComponent<Image>()??t.GetComponentInChildren<Image>(true):null;
        internal static Image Dressed(string name,Transform parent,Transform like,Color fallback)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);var image=go.GetComponent<Image>();image.raycastTarget=false;
            var l=Look(like);if(l&&l.sprite){image.sprite=l.sprite;image.type=l.type;image.pixelsPerUnitMultiplier=l.pixelsPerUnitMultiplier;image.color=l.color;}else image.color=l?l.color:fallback;
            return image;
        }
    }

    /// (2.30) A shape for the game's button: a plate in the desks' palette behind its word, with even padding, that
    /// tells apart normal, pointed, pressed, on and unavailable (the stock button only recolours its word, grey on
    /// black). Two images under the button (an edge and its fill), drawn before its word. Optionally the name of the
    /// key that does the same, small, inside the plate after the word. The button keeps its own hover, click, sound and
    /// gamepad focus; Frame() only paints.
    internal sealed class DeskPlate
    {
        internal enum Kind{Plain,Primary,Danger}
        static readonly HarmonyLib.AccessTools.FieldRef<MenuButton,bool> Hovering=HarmonyLib.AccessTools.FieldRefAccess<MenuButton,bool>("hovering");
        static readonly Color Fill=new Color(.10f,.13f,.19f,1),FillHi=new Color(.17f,.22f,.31f,1),Edge=new Color(.30f,.37f,.50f,1),Off=new Color(.07f,.08f,.10f,1);
        internal readonly MenuButton Button;readonly Image edge,fill;internal readonly TextMeshProUGUI Key;
        internal Kind Look;internal Func<bool> On;internal Func<bool> Enabled;
        readonly string keyName;
        /// What does the same on a gamepad (the DJ desk's transport has the two buttons a menu leaves over).
        static string PadName(string key)=>key=="Esc"?StarlightCabaret.Pad.Word("buttonEast"):key==L.T("Пробел")?StarlightCabaret.Pad.Word("buttonWest"):key=="N"?StarlightCabaret.Pad.Word("buttonNorth"):"";
        /// Menu units: padding each side, the key's room, the plate's height.
        internal float Pad=5,KeyWidth,Height=18;
        /// `keyParent`: the button's own parent (the key's name stands beside the word, outside the button: the stock code
        /// takes a button's first text as its word).
        internal DeskPlate(MenuButton button,TMP_FontAsset font,string key=null,Kind look=Kind.Plain)
        {
            Button=button;Look=look;keyName=key;var parent=button.transform;
            edge=DeskKit.Box("Plate edge",parent,0,0,1,1,Edge);fill=DeskKit.Box("Plate",edge.transform,0,0,1,1,Fill);
            foreach(var r in new[]{edge.rectTransform,fill.rectTransform}){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.pivot=new Vector2(.5f,.5f);}
            edge.transform.SetAsFirstSibling();
            var target=button.GetComponent<PlateTarget>();if(!target)target=button.gameObject.AddComponent<PlateTarget>();target.Area=edge.rectTransform;
            if(!string.IsNullOrEmpty(key))
            {
                Key=new GameObject("Key "+key,typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();Key.transform.SetParent(parent.parent,false);
                Key.font=font;Key.raycastTarget=false;Key.richText=false;Key.textWrappingMode=TextWrappingModes.NoWrap;Key.alignment=TextAlignmentOptions.Center;Key.text=key;Key.color=DeskKit.Dim;
                var r=Key.rectTransform;r.anchorMin=r.anchorMax=Vector2.zero;r.pivot=new Vector2(0,.5f);
            }
            DeskKit.Colour(button,DeskKit.Ink);
        }
        /// Fits the plate round the button's word (call after the button was laid; the button's scale is its own).
        /// `middle`: where the line's middle is, in the button's parent (the plate stays on it whatever small move the
        /// word's baseline asked of the button).
        internal void Fit(float keySize,float middle)
        {
            var r=(RectTransform)Button.transform;float s=Mathf.Max(.01f,r.localScale.x),h=r.rect.height,w=r.rect.width;
            float extra=Key?KeyWidth:0,centre=r.localPosition.y+(.5f-r.pivot.y)*h*s,right=r.localPosition.x+(1-r.pivot.x)*w*s;
            edge.rectTransform.sizeDelta=new Vector2((2*Pad+extra)/s,Height/s-h);edge.rectTransform.anchoredPosition=new Vector2(extra/2/s,(middle-centre)/s);
            fill.rectTransform.sizeDelta=new Vector2(-2/s,-2/s);fill.rectTransform.anchoredPosition=Vector2.zero;
            if(Key){Key.fontSize=keySize;var k=Key.rectTransform;k.sizeDelta=new Vector2(KeyWidth,Height);k.anchoredPosition=new Vector2(right+1,middle);DeskKit.Show(Key,Button.gameObject.activeSelf);}
        }
        /// The plate's state, painted (cheap: only what changed is written).
        internal void Frame()
        {
            if(!Button||!Button.gameObject.activeInHierarchy)return;
            bool enabled=Enabled==null||Enabled(),on=On!=null&&On(),hover=enabled&&Hovering(Button),down=hover&&DeskKit.Held;
            if(Key){string says=StarlightCabaret.Pad.On?PadName(keyName):keyName;if(Key.text!=says)Key.text=says;}
            Color f,e,word;
            if(!enabled&&on){f=new Color(.08f,.15f,.10f,1);e=new Color(.30f,.55f,.36f,1);word=new Color(.62f,.80f,.66f,1);}
            else if(!enabled){f=Off;e=new Color(.18f,.20f,.24f,1);word=new Color(.45f,.48f,.52f,1);}
            else if(Look==Kind.Danger){f=down?new Color(.45f,.12f,.10f,1):hover?new Color(.32f,.10f,.09f,1):new Color(.20f,.07f,.07f,1);e=DeskKit.Hot;word=hover?Color.white:DeskKit.Hot;}
            else if(Look==Kind.Primary){f=down?new Color(.55f,.42f,.14f,1):hover?new Color(.42f,.33f,.12f,1):new Color(.30f,.24f,.10f,1);e=DeskKit.Gold;word=hover?Color.white:new Color(1f,.93f,.75f,1);}
            else if(on){f=down?new Color(.16f,.40f,.20f,1):hover?new Color(.14f,.33f,.18f,1):new Color(.10f,.25f,.14f,1);e=DeskKit.Go;word=hover?Color.white:new Color(.80f,1f,.84f,1);}
            else{f=down?new Color(.40f,.33f,.14f,1):hover?FillHi:Fill;e=down?DeskKit.Gold:hover?new Color(.62f,.70f,.84f,1):Edge;word=DeskKit.Ink;}
            DeskKit.Tint(fill,f);DeskKit.Tint(edge,e);
            if(Button.colorNormal!=word){Button.colorNormal=word;if(!hover){var t=Button.GetComponentInChildren<TextMeshProUGUI>(true);if(t)t.color=word;}}
            if(Key)DeskKit.Tint(Key,!enabled?new Color(.40f,.43f,.47f,1):on||Look!=Kind.Plain?new Color(word.r,word.g,word.b,.75f):DeskKit.Dim);
        }
    }

    /// A level the host drags: the stock slider's track and fill, its value written OUTSIDE the track (to its right, in
    /// plain ink: never dark letters on the orange fill), a preview while held and ONE command on release (a seek, a
    /// volume), as the video timeline always did. Pointing shows where a press would put it; the wheel steps it.
    internal sealed class DeskFader
    {
        internal RectTransform Area;readonly RectTransform fill,pointer;readonly TextMeshProUGUI readout;readonly TextMeshProUGUI name;
        readonly DeskKit kit;readonly Func<float> get;readonly Action<float> commit;readonly Func<float,string> shows;readonly Func<float,string> right;readonly int steps;
        internal Func<bool> Live=()=>true;
        bool dragging,hovering,stepping;float preview,heldUntil,held,wheelAt,steppedAt;internal bool Dragging=>dragging||stepping;
        /// `steps` > 0 snaps to that many steps (a volume in 5 % steps: 20); 0 is continuous (a timeline). `readout` is the
        /// width kept at the right for the value (0: none — the caller writes it elsewhere).
        internal DeskFader(DeskKit kit,Transform parent,string name,string caption,float x,float y,float w,float h,float captionWidth,int steps,Func<float> get,Action<float> commit,Func<float,string> shows,Func<float,string> right=null,float readout=64)
        {
            this.kit=kit;this.get=get;this.commit=commit;this.shows=shows;this.right=right;this.steps=steps;
            if(captionWidth>0){this.name=kit.Text(name+" caption",parent,x,y+h/2,captionWidth-6,h,Mathf.Clamp(h-2,10,12),DeskKit.Dim);this.name.text=caption;}
            float track=w-captionWidth-(readout>0?readout+6:0);
            var stock=DeskKit.StockSlider();
            var back=DeskKit.Dressed(name,parent,stock?stock.sliderBG:null,new Color(.12f,.16f,.30f,1));Area=DeskKit.Put(back.rectTransform,x+captionWidth,y,track,h);
            fill=new GameObject("Fill mask",typeof(RectTransform),typeof(RectMask2D)).GetComponent<RectTransform>();fill.SetParent(Area,false);DeskKit.Put(fill,0,0,0,h);
            DeskKit.Put(DeskKit.Dressed("Fill",fill,stock?stock.settingsBar:null,new Color(1f,.58f,.12f,1)).rectTransform,0,0,track,h);
            if(readout>0){this.readout=kit.Text(name+" value",parent,x+w-readout,y+h/2,readout,h,Mathf.Clamp(h-1,11,13),DeskKit.Ink);this.readout.fontStyle=FontStyles.Bold;}
            pointer=DeskKit.Dressed("Pointer",Area,stock?stock.barPointer:null,Color.white).rectTransform;DeskKit.Put(pointer,0,-2,2,h+4);pointer.gameObject.SetActive(false);PadSpot.Make(Area,Step);
            Frame();
        }
        /// Shown or not, its caption and value with it.
        internal void Visible(bool on){DeskKit.Show(Area,on);if(name)DeskKit.Show(name,on);if(readout)DeskKit.Show(readout,on);}
        /// What the value says now (for a caller that writes it in its own line).
        internal string Says=>shows(Shown());
        /// A gamepad's left or right: one step at once in the picture, and one command when it has stopped stepping.
        void Step(int by)
        {
            if(!Live())return;held=Snap(Shown()+by*(steps>0?1f/steps:.02f));heldUntil=Time.unscaledTime+2f;stepping=true;steppedAt=Time.unscaledTime;kit.Tick();
        }
        float Snap(float f)=>steps>0?Mathf.Round(Mathf.Clamp01(f)*steps)/steps:Mathf.Clamp01(f);
        internal void Frame()
        {
            if(stepping&&(Time.unscaledTime-steppedAt>.35f||!PadMenu.Holds(Area)||DeskKit.Pressed)){stepping=false;heldUntil=Time.unscaledTime+2f;if(Live())commit(held);}
            if(!Area||!Area.gameObject.activeInHierarchy)return;
            bool live=Live(),focus=live&&PadMenu.Holds(Area);float width=Area.rect.width;var local=DeskKit.Local(Area);
            bool over=live&&!Pad.On&&Area.rect.Contains(local);float at=Snap((local.x-Area.rect.xMin)/width);
            if(over&&!hovering)kit.Hover();hovering=over;
            if(over&&DeskKit.Pressed){dragging=true;kit.Click();}
            if(dragging)
            {
                if(!live)dragging=false;
                else{if(Mathf.Abs(at-preview)>.0001f&&steps>0)kit.Tick();preview=at;
                    if(!DeskKit.Held){dragging=false;commit(preview);held=preview;heldUntil=Time.unscaledTime+2f;}}
            }
            if(over&&!dragging&&Time.unscaledTime>=wheelAt)
            {
                float wheel=Input.mouseScrollDelta.y;var mouse=UnityEngine.InputSystem.Mouse.current;if(Mathf.Abs(wheel)<.01f&&mouse!=null)wheel=mouse.scroll.ReadValue().y;
                if(Mathf.Abs(wheel)>.01f){float step=steps>0?1f/steps:.02f;held=Snap(Shown()+(wheel>0?step:-step));commit(held);heldUntil=Time.unscaledTime+2f;wheelAt=Time.unscaledTime+.12f;kit.Tick();}
            }
            float value=Shown();
            DeskKit.Show(pointer,over||dragging||focus);if(over||dragging||focus)pointer.anchoredPosition=new Vector2((focus?value:dragging?preview:at)*width-1,2);
            fill.sizeDelta=new Vector2(width*value,Area.rect.height);
            if(readout)
            {
                // Held or pointed: where it would go, in gold; else the value (and the right-hand words, a time left).
                bool aiming=dragging||stepping||over&&Mathf.Abs(at-value)>.004f;string r=right!=null?right(value):"";
                DeskKit.Say(readout,dragging?"→ "+shows(preview):over?"→ "+shows(at):shows(value)+(r.Length>0?"  "+r:""));DeskKit.Tint(readout,aiming?DeskKit.Gold:live?DeskKit.Ink:DeskKit.Dim);
            }
        }
        /// What the fader shows: the drag, or what the host just set until the world says so (2 s at most), or the world.
        float Shown()
        {
            if(dragging)return preview;float now=Mathf.Clamp01(get());
            if(Time.unscaledTime<heldUntil&&Mathf.Abs(now-held)>.004f)return held;heldUntil=0;return now;
        }
    }

    /// A one-line text field typed into in place (no prompt on top of the desk): pressed, it takes the keyboard (the game
    /// sees a text input and leaves its keys alone); Enter, Esc or a press elsewhere lets go. Every change is applied at once.
    internal sealed class DeskField
    {
        internal RectTransform Area;readonly TextMeshProUGUI text;readonly Image back,edge;readonly DeskKit kit;readonly string hint;readonly Action<string> changed;readonly int most;
        internal string Value{get;private set;}="";internal bool Focused{get;private set;}bool hovering;float blink;
        /// Shown as asterisks (the room password window).
        internal bool Masked;
        /// Of a longer text only the end that fits is shown, so many letters (0: all of it).
        internal int Window;string Fits(string s)=>Window>0&&s.Length>Window?"…"+s.Substring(s.Length-Window):s;
        internal static DeskField Typing;
        /// The frame a field let go of the keyboard: the Esc that did it must not also close the desk.
        internal static int ReleasedFrame=-10;
        static readonly System.Text.StringBuilder events=new System.Text.StringBuilder();static UnityEngine.InputSystem.Keyboard listening;
        static void Heard(char c){if(Typing!=null)events.Append(c);}
        internal DeskField(DeskKit kit,Transform parent,string name,string hint,float x,float y,float w,float h,int most,Action<string> changed)
        {
            var board=UnityEngine.InputSystem.Keyboard.current;if(board!=null&&board!=listening){if(listening!=null)listening.onTextInput-=Heard;board.onTextInput+=Heard;listening=board;}
            this.kit=kit;this.hint=hint;this.changed=changed;this.most=most;
            edge=DeskKit.Box(name,parent,x,y,w,h,DeskKit.Line);Area=edge.rectTransform;
            back=DeskKit.Box("Inside",Area,1,1,w-2,h-2,new Color(.04f,.05f,.08f,.85f));
            text=kit.Text("Text",Area,7,h/2,w-14,0,Mathf.Min(12,h-5),DeskKit.Dim);text.rectTransform.sizeDelta=new Vector2(w-14,h+12);text.rectTransform.anchoredPosition=new Vector2(7,6);PadSpot.Make(Area);
            Paint();
        }
        internal void Set(string value){Value=value??"";Paint();}
        internal void Focus(bool on)
        {
            if(Focused==on)return;Focused=on;if(on){if(Typing!=null&&Typing!=this)Typing.Focus(false);Typing=this;}else if(Typing==this){Typing=null;ReleasedFrame=Time.frameCount;}Paint();
        }
        void Paint()
        {
            bool focused=Focused||PadKeyboard.For(Area);string caret=focused&&(Time.unscaledTime*2%2)<1.2f?"|":" ";
            DeskKit.Say(text,Value.Length==0&&!focused?hint:(Masked?new string('*',Value.Length):Fits(Value))+(focused?caret:""));DeskKit.Tint(text,Value.Length==0&&!focused?DeskKit.Dim:DeskKit.Ink);
            DeskKit.Tint(edge,focused?DeskKit.Gold:hovering?new Color(1,1,1,.35f):DeskKit.Line);
        }
        internal void Frame()
        {
            if(!Area||!Area.gameObject.activeInHierarchy){Focus(false);return;}
            bool over=DeskKit.Over(Area);if(over&&!hovering)kit.Hover();hovering=over;
            // A gamepad has no letters: its press brings the keyboard on the screen.
            if(Pad.On){if(over&&DeskKit.Pressed)PadKeyboard.Open(kit,()=>Value,s=>{Value=s;changed(Value);Paint();},most,Area,null,()=>Masked);}
            else if(DeskKit.Pressed){if(over&&!Focused){Focus(true);kit.Click();}else if(!over&&Focused)Focus(false);}
            if(Focused)
            {
                MenuManager.instance.TextInputActive();
                // The legacy text when there is any (the game's own fields read it), else what the Input System heard.
                string typed=Input.inputString;if(string.IsNullOrEmpty(typed))typed=events.ToString();events.Clear();bool edited=false;
                foreach(char c in typed??"")
                {
                    if(c=='\b'){if(Value.Length>0){Value=Value.Substring(0,Value.Length-1);edited=true;}}
                    else if(c=='\n'||c=='\r'){Focus(false);break;}
                    else if(!char.IsControl(c)&&Value.Length<most){Value+=c;edited=true;}
                }
                var keys=UnityEngine.InputSystem.Keyboard.current;
                bool ctrl=keys!=null&&(keys.leftCtrlKey.isPressed||keys.rightCtrlKey.isPressed||keys.leftCommandKey.isPressed);
                if(ctrl&&keys.vKey.wasPressedThisFrame){string paste=(GUIUtility.systemCopyBuffer??"").Replace("\n"," ").Replace("\r"," ").Trim();Value=(Value+paste);if(Value.Length>most)Value=Value.Substring(0,most);edited=true;}
                // Enter or Esc lets go (from either input path: the legacy text carries Enter only on some systems).
                if(Input.GetKeyDown(KeyCode.Escape)||Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter)||keys!=null&&(keys.escapeKey.wasPressedThisFrame||keys.enterKey.wasPressedThisFrame||keys.numpadEnterKey.wasPressedThisFrame))Focus(false);
                if(edited)changed(Value);
            }
            // Only while no field has the keyboard: with two fields on a page the other one's frame would throw away what was
            // typed into this one before it reads it (the Input System's text, when the legacy one is empty).
            else if(Typing==null)events.Clear();
            if(Time.unscaledTime>=blink){blink=Time.unscaledTime+.25f;Paint();}
        }
    }

    /// A window of rows (text and the row's buttons at its right end) over a longer list; the wheel over it moves the
    /// window. A row whose buttons are the same as before keeps them (only words and actions change); a press on a row
    /// outside its buttons selects it; a row may be dragged (to a team chip, a room card).
    internal sealed class DeskRows
    {
        internal struct Item{internal string Key,Text,Tag;internal Color? Colour;internal (string label,UnityAction action)[] Buttons;internal Action Select;internal bool Selected;internal object Drag;internal string Poster;/** (2.37) A video's id for its wide picture; "": none, its stand-in. */internal string Still;internal Color? Swatch;/** The player's title, beside the words. */internal Titles.Title Title;}
        sealed class Row{internal RectTransform Rect;internal Image Shade;internal TextMeshProUGUI Text,Tag;internal List<MenuButton> Buttons=new List<MenuButton>();internal string Shape;internal Item Item;internal RawImage Poster,Still;internal string PosterUrl;internal Image Swatch;}
        readonly DeskKit kit;internal readonly RectTransform Area;readonly float rowHeight,textSize,buttonScale,tagWidth,columnWidth;readonly int visible,perColumn;readonly List<Row> rows=new List<Row>();
        internal int From;internal int Count{get;private set;}List<Item> items=new List<Item>();internal string Empty="";TextMeshProUGUI empty,more;bool hovering;
        internal Action<object,string> BeginDrag;internal Action Changed;
        /// `visible` rows a column; `columns` > 1 lays the window out as a grid (the list runs down each column in turn).
        internal DeskRows(DeskKit kit,Transform parent,string name,float x,float y,float w,int visible,float rowHeight,float textSize=11,float buttonScale=.46f,float tagWidth=0,int columns=1)
        {
            this.kit=kit;perColumn=visible;this.visible=visible*Math.Max(1,columns);columnWidth=(w-(Math.Max(1,columns)-1)*8)/Math.Max(1,columns);this.rowHeight=rowHeight;this.textSize=textSize;this.buttonScale=buttonScale;this.tagWidth=tagWidth;
            Area=DeskKit.Node(name,parent,x,y,w,perColumn*rowHeight);
            empty=kit.Text("Empty",Area,6,rowHeight/2,w-12,rowHeight-2,textSize,DeskKit.Dim);
            more=kit.Text("More",Area,w-120,perColumn*rowHeight+7,120,11,10,DeskKit.Dim,TextAlignmentOptions.Right);
            PadList.Make(Area,by=>{int was=From;Scroll(by);return From!=was;});
        }
        internal void Scroll(int by){int was=From;From=Mathf.Clamp(From+by,0,Mathf.Max(0,Count-visible));if(From!=was)Fill();}
        internal void Set(List<Item> list){items=list;Count=list.Count;From=Mathf.Clamp(From,0,Mathf.Max(0,Count-visible));Fill();}
        void Fill()
        {
            DeskKit.Say(empty,Count==0?Empty:"");
            DeskKit.Say(more,Count>visible?(From+1)+"–"+Mathf.Min(Count,From+visible)+L.T(" из ")+Count+"":"");
            bool rebuilt=false;
            for(int i=0;i<visible;i++)
            {
                int at=From+i;bool has=at<Count;
                if(!has){if(i<rows.Count&&rows[i].Rect)DeskKit.Show(rows[i].Rect,false);continue;}
                var item=items[at];string shape=string.Join("|",item.Buttons?.Select(b=>b.label)??Enumerable.Empty<string>())+"|"+(item.Poster!=null)+(item.Swatch!=null)+(item.Still!=null);
                while(rows.Count<=i)rows.Add(new Row());var row=rows[i];
                if(!row.Rect||row.Shape!=shape){Build(row,i,item,shape);rebuilt=true;}
                DeskKit.Show(row.Rect,true);row.Item=item;if(item.Select!=null||item.Buttons==null||item.Buttons.Length==0)PadSpot.Make(row.Rect,null,new Vector2(5,rowHeight/2));
                DeskKit.Say(row.Text,item.Text);DeskKit.Tint(row.Text,item.Colour??DeskKit.Ink);TitleTag.Set(row.Text,item.Title);if(row.Tag)DeskKit.Say(row.Tag,item.Tag);
                DeskKit.Tint(row.Shade,item.Selected?new Color(1f,.84f,.42f,.16f):new Color(.6f,.72f,.9f,i%2==0?.055f:.02f));
                for(int k=0;k<row.Buttons.Count&&item.Buttons!=null&&k<item.Buttons.Length;k++)DeskKit.Rebind(row.Buttons[k],item.Buttons[k].action);
                if(row.Swatch)DeskKit.Tint(row.Swatch,item.Swatch??Color.clear);
                if(row.Poster&&row.PosterUrl!=item.Poster){row.PosterUrl=item.Poster;Poster(row);}
                if(row.Still){var t=VideoPosters.Or(item.Still.Length>0?item.Still:null);if(row.Still.texture!=t)QuestConsole.Fill(row.Still,t);}
            }
            if(rebuilt)Changed?.Invoke();
        }
        void Poster(Row row)
        {
            var old=row.Poster.GetComponent<FilmPoster>();if(old)UnityEngine.Object.Destroy(old);row.Poster.texture=null;row.Poster.color=new Color(.2f,.22f,.25f);
            if(!string.IsNullOrEmpty(row.PosterUrl))row.Poster.gameObject.AddComponent<FilmPoster>().Load(row.PosterUrl);
        }
        void Build(Row row,int i,Item item,string shape)
        {
            if(row.Rect)UnityEngine.Object.Destroy(row.Rect.gameObject);row.Buttons.Clear();row.Shape=shape;row.Poster=row.Still=null;row.PosterUrl=null;row.Swatch=null;
            float w=columnWidth;
            // «Quest row»: the name the release probes look rows up by.
            row.Rect=DeskKit.Node("Quest row",Area,(i/perColumn)*(columnWidth+8),(i%perColumn)*rowHeight,w,rowHeight);
            row.Shade=DeskKit.Box("Row shade",row.Rect,0,0,w,rowHeight,DeskKit.Panel);
            // The row's own words first (before its buttons' labels): a probe reads a row by its first text.
            row.Text=kit.Text("Text",row.Rect,6,rowHeight/2,w-12,rowHeight-2,textSize,DeskKit.Ink);
            float right=w-4;
            if(item.Buttons!=null)foreach(var e in Enumerable.Reverse(item.Buttons))
            {
                var b=kit.Button(row.Rect,e.label,e.action,buttonScale);float bw=CabaretPauseMenu.Fit(b,kit.Type)*buttonScale;kit.Place(b,right-bw,rowHeight/2);right-=bw+8;row.Buttons.Insert(0,b);
            }
            float left=6;
            if(item.Swatch!=null){row.Swatch=DeskKit.Box("Swatch",row.Rect,0,0,4,rowHeight,item.Swatch.Value);left+=3;}
            if(item.Poster!=null){var p=new GameObject("Film poster",typeof(RectTransform),typeof(RawImage));p.transform.SetParent(row.Rect,false);DeskKit.Put((RectTransform)p.transform,4,1,(rowHeight-2)*.68f,rowHeight-2);row.Poster=p.GetComponent<RawImage>();row.Poster.raycastTarget=false;left+=(rowHeight-2)*.68f+4;}
            if(item.Still!=null){float sw=(rowHeight-2)*16/9;var p=new GameObject("Video picture",typeof(RectTransform),typeof(RawImage));p.transform.SetParent(row.Rect,false);DeskKit.Put((RectTransform)p.transform,2,1,sw,rowHeight-2);row.Still=p.GetComponent<RawImage>();row.Still.raycastTarget=false;left+=sw;}
            if(tagWidth>0){row.Tag=kit.Text("Tag",row.Rect,right-tagWidth,rowHeight/2,tagWidth,rowHeight-2,textSize-1,DeskKit.Dim,TextAlignmentOptions.Right);right-=tagWidth+6;}
            DeskKit.Put(row.Text.rectTransform,left,rowHeight/2-(rowHeight-2)/2-6,right-left,rowHeight-2+12);
        }
        internal void Frame()
        {
            bool over=DeskKit.Over(Area);
            if(over)
            {
                float wheel=Input.mouseScrollDelta.y;var mouse=UnityEngine.InputSystem.Mouse.current;if(Mathf.Abs(wheel)<.01f&&mouse!=null)wheel=mouse.scroll.ReadValue().y;
                if(Mathf.Abs(wheel)>.01f&&Count>visible&&Time.unscaledTime>=wheelAt){Scroll(wheel>0?-2:2);wheelAt=Time.unscaledTime+.08f;}
                if(DeskKit.Pressed)
                {
                    for(int i=0;i<visible&&i<rows.Count;i++)
                    {
                        var row=rows[i];if(!row.Rect||!row.Rect.gameObject.activeSelf||!DeskKit.Over(row.Rect))continue;
                        if(row.Buttons.Any(b=>b.gameObject.activeInHierarchy&&DeskKit.Over((RectTransform)b.transform)))break;
                        if(row.Item.Drag!=null)BeginDrag?.Invoke(row.Item.Drag,row.Item.Text);
                        if(row.Item.Select!=null){row.Item.Select();kit.Click();}
                        break;
                    }
                }
            }
            hovering=over;
        }
        float wheelAt;
        internal bool Contains(string text)=>items.Any(i=>i.Text==text);
        /// The shown row of the item with this key (null: scrolled away).
        internal RectTransform At(string key){int i=items.FindIndex(x=>x.Key==key)-From;return i>=0&&i<rows.Count&&i<visible&&i+From<Count?rows[i].Rect:null;}
    }
}
