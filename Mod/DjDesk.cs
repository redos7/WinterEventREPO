using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace StarlightCabaret
{
    // The DJ desk's page (2.19), all of it the game's own pieces: the stock pop-up's panel stretched over the screen,
    // its menu buttons (hover, click, sounds, gamepad focus) and the settings' sliders, which can be dragged. Opened by
    // E at the booth or from the pause menu; Esc closes it. What it does is DjDeck's; the page only shows it and passes
    // the clicks on.
    // (2.30) Laid out as the host's desk is (DeskKit's panels, lines and colours): what the hall hears now is the
    // biggest thing, across the top (the deck on air, its title, the time left, a progress line, what comes next and
    // the level going out); the live transport right under it (previous, play/pause of the deck on air, next, automix;
    // the microphone at the left, stop set apart at the right in red), each with its key; then the two decks (the one
    // on air marked green), the mixer, and the library and the queue. Back is at the top right.
    internal sealed class DjDesk : MonoBehaviour
    {
        static readonly AccessTools.FieldRef<MenuPage,MenuPage> Under=AccessTools.FieldRefAccess<MenuPage,MenuPage>("pageUnderThisPage");
        static readonly AccessTools.FieldRef<MenuManager,MenuPage> Current=AccessTools.FieldRefAccess<MenuManager,MenuPage>("currentMenuPage");
        static readonly AccessTools.FieldRef<MenuSlider,float> Setting=AccessTools.FieldRefAccess<MenuSlider,float>("settingsValue");
        static readonly AccessTools.FieldRef<MenuSlider,int> Value=AccessTools.FieldRefAccess<MenuSlider,int>("currentValue");
        static DjDesk shown;
        internal static bool Shown=>shown;
        /// The game's text prompt (the library's search) is up: the desk's letter keys are the DJ's typing.
        internal static bool Typing=>MenuPagePopUpTextInput.instance&&MenuPagePopUpTextInput.instance.isActiveAndEnabled;
        internal bool FromBooth{get;private set;}
        internal static string LastLayout="";

        // Menu units (the menu canvas is about 720 by 405): the panel takes nearly all of it.
        const float W=700,H=396,Col=320,Gap=20,RowH=19f,Left=-W/2+20,Right=Gap/2;const int Rows=5;
        // From the top: the header, what plays now, the transport, the decks, the mixer, the lists.
        // (2.30 b) One grid: every block spans Left..W/2-20; no word under 12.5 units (the meter's numbers 11).
        const float NowTop=H/2-38,NowH=68,TransportY=NowTop-NowH-16,DeckTop=TransportY-15,DeckH=80,MixTop=DeckTop-DeckH-12,ListTop=MixTop-50;
        static readonly Color Ink=DeskKit.Ink,Amber=DeskKit.Gold,Dim=DeskKit.Dim,Hot=DeskKit.Hot,Go=DeskKit.Go;

        MenuPagePopUp popup;MenuPage page;MenuButton template;float type;CanvasGroup beneath;float beneathAlpha;RectTransform layer;TMP_FontAsset font;
        internal static void Show(bool fromBooth)
        {
            if(shown||!MenuManager.instance)return;
            // A pop-up stands on a page; in the middle of the game there is none, so the pause page goes under it
            // (unseen), and Esc or Back leaves both (as the market stall does).
            if(!Current(MenuManager.instance))MenuManager.instance.PageOpen(MenuPageIndex.Escape);
            MenuManager.instance.PagePopUp(L.T("Пульт диджея"),Color.white,"",L.T("Назад"),false);
            var popup=MenuPagePopUp.instance;var desk=popup.gameObject.AddComponent<DjDesk>();desk.FromBooth=fromBooth;desk.Build(popup);
            DjDeck.Scan(true);
        }
        bool closing;
        internal static void CloseTop(){var d=shown;if(!d||!RoleDesk.Top(d.page))return;d.SetLights(false);d.Close();}
        internal void Close(){if(closing)return;closing=true;if(FromBooth)MenuManager.instance.PageCloseAll();else popup.ButtonEvent();}

        // ---- building
        void Build(MenuPagePopUp popup)
        {
            this.popup=popup;shown=this;page=popup.GetComponent<MenuPage>();CabaretMenuPointer.OwnPage(page);template=popup.okButton;font=popup.bodyTextMesh.font;
            var sample=template.GetComponentInChildren<TextMeshProUGUI>(true);type=sample.enableAutoSizing?sample.fontSizeMax:sample.fontSize;
            popup.bodyTextMesh.text="";popup.bodyTextMesh.raycastTarget=false;
            var under=Under(page);beneath=under?under.GetComponent<CanvasGroup>():null;if(beneath){beneathAlpha=beneath.alpha;beneath.alpha=0;}
            var panel=(RectTransform)popup.transform.Find("Panel");
            if(panel){panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,W/panel.localScale.x);panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,H/panel.localScale.y);}
            var header=(RectTransform)page.menuHeader.transform.parent;header.anchoredPosition=Vector2.up*(H/2-26);
            page.menuHeader.enableAutoSizing=false;page.menuHeader.fontSize*=.52f;page.menuHeader.textWrappingMode=TextWrappingModes.NoWrap;
            layer=new GameObject("DJ desk",typeof(RectTransform)).GetComponent<RectTransform>();layer.SetParent(popup.transform,false);
            layer.anchorMin=layer.anchorMax=layer.pivot=new Vector2(.5f,.5f);layer.sizeDelta=Vector2.zero;layer.anchoredPosition=Vector2.zero;

            BuildNow();
            for(int d=0;d<2;d++)BuildDeck(d);
            BuildMixer();
            BuildLists();
            // Back (the page's own button) at the top right; the live transport under what plays now: the microphone and
            // whether the voice ducks the music at the left; previous / play-pause of the deck on air (the main button) /
            // next / automix; stop alone at the right, in red. Each with its key inside its plate.
            template.resizeButton=true;template.transform.SetParent(layer,false);
            back=Line("back",W/2-20,H/2-24,.6f,Strip.Align.Right);back.PlateHeight=16;back.Use(template,L.T("Назад"),Close,"Esc");
            BuildLights();
            // (2.30 c) Sizes by role, not by word (the same in RU and EN): the two toggles at the left (a name and a state
            // chip), the voice's state beside them as a badge (no plate: it is not a button); in the right deck's column
            // previous / play-pause of the deck on air (the widest, gold) / next, and stop apart at the column's end.
            mixKeys=Line("mixer",Left,TransportY,.66f,Strip.Align.Left);mixKeys.PlateHeight=20;mixKeys.Fixed=ToggleW;mixKeys.MinScale=.6f;
            mixKeys.Add(L.T("Микрофон"),()=>DjDeck.MicToggle(),"M");mixKeys.Plate(0).On=()=>DjDeck.Mixer.MicOn;micChip=mixKeys.AddChip(0,ChipW);
            mixKeys.Add(L.T("Автомикс"),()=>{DjDeck.AutoMix=!DjDeck.AutoMix;DjDeck.Changed();}," ");mixKeys.Plate(1).On=()=>DjDeck.AutoMix;autoChip=mixKeys.AddChip(1,ChipW);
            talkPlate=Box("Talk plate",Left+110,TransportY-8f,180,16,Go);talk=Text("Talk",Left+110,TransportY,180,15,12.5f,OnPlate,TextAlignmentOptions.Midline);talk.enableAutoSizing=true;talk.fontSizeMin=10;talk.fontSizeMax=12.5f;
            stop=Line("stop",W/2-20,TransportY,.66f,Strip.Align.Right);stop.PlateHeight=20;stop.Fixed=SecondW;stop.Add(L.T("Стоп"),()=>DjDeck.Stop(L.T("Музыка остановлена")),null,DeskPlate.Kind.Danger);
            bottom=Line("bottom",Right,TransportY,.66f,Strip.Align.Left);bottom.PlateHeight=20;bottom.Fixed=SecondW;bottom.Widths[1]=PrimaryW;
            bottom.Add(L.T("Пред."),()=>DjDeck.Prev());bottom.Add("",()=>DjDeck.Toggle(DjDeck.Live),L.T("Пробел"),DeskPlate.Kind.Primary);bottom.Add(L.T("Далее"),()=>DjDeck.Next(),"N");
            Labels();
            Wire();built=Time.unscaledTime;
            // (2.34.34) On a gamepad: the lists' windows move under the focus, the triggers turn them, the two buttons a menu
            // leaves over are play/pause and next.
            PadList.Make(libraryArea,by=>Slide(ref libraryFrom,by,DjDeck.Shown().Count));PadList.Make(queueArea,by=>Slide(ref queueFrom,by,DjDeck.Queue.Count));
            var pad=PadPage.On(popup);pad.Scope=()=>lightsOpen?lightsPanel:null;pad.Start=()=>bottom.Buttons[1].transform;
            pad.Back=()=>{if(lightsOpen||ask.Asked==null)return false;ask.Clear();AskFrame();return true;};
            pad.Turn=by=>{if(lightsOpen)return;if(DeskKit.Over(queueArea))Slide(ref queueFrom,by*Rows,DjDeck.Queue.Count);else Slide(ref libraryFrom,by*Rows,DjDeck.Shown().Count);};
            pad.West=()=>DjDeck.Toggle(DjDeck.Live);pad.North=()=>DjDeck.Next();
        }
        bool Slide(ref int from,int by,int count){int was=from;from=Mathf.Clamp(from+by,0,Mathf.Max(0,count-Rows));if(from!=was)listsAt=0;return from!=was;}
        TextMeshProUGUI Text(string name,float x,float y,float width,float height,float size,Color colour,TextAlignmentOptions align,Transform parent=null)
        {
            // Middle by the font's line, not the letters' shapes: a line's baseline must not move with what it says.
            align=align==TextAlignmentOptions.MidlineLeft?TextAlignmentOptions.Left:align==TextAlignmentOptions.MidlineRight?TextAlignmentOptions.Right:align==TextAlignmentOptions.Midline?TextAlignmentOptions.Center:align;
            var t=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();t.transform.SetParent(parent?parent:layer,false);
            t.font=font;t.fontSize=size;t.color=colour;t.raycastTarget=false;t.richText=false;t.text="";t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Ellipsis;t.alignment=align;t.margin=Vector4.zero;
            // Taller than its line: a glyph from a fallback font is higher than the line and would count as overflow.
            Place(t.rectTransform,x,y-height/2-6,width,height+12);return t;
        }
        // From the parent's lower-left corner (the desk's layer has no size: its corner is the screen's middle).
        static void Place(RectTransform rect,float x,float y,float width,float height){rect.anchorMin=rect.anchorMax=Vector2.zero;rect.pivot=Vector2.zero;rect.sizeDelta=new Vector2(width,height);rect.anchoredPosition=new Vector2(x,y);}
        Image Box(string name,float x,float y,float width,float height,Color colour,Transform parent=null)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent?parent:layer,false);var image=go.GetComponent<Image>();image.color=colour;image.raycastTarget=false;
            Place((RectTransform)go.transform,x,y,width,height);return image;
        }

        // A row of stock buttons, laid left to right from a point, right to left, or centred, at one scale. (2.30) Each
        // button stands on a plate (DeskPlate): even padding, an even gap between plates, the key's name inside.
        sealed class Strip
        {
            internal enum Align{Left,Right,Centre}
            readonly DjDesk desk;readonly float x,y,scale;readonly Align align;readonly Transform parent;
            internal readonly List<MenuButton> Buttons=new List<MenuButton>();
            internal readonly List<DeskPlate> Plates=new List<DeskPlate>();
            /// The line's own words (a row's title, a header): set on the buttons' baseline.
            internal readonly List<TextMeshProUGUI> Texts=new List<TextMeshProUGUI>();
            internal readonly string Name;
            internal float Width{get;private set;}
            /// Where the line starts (its left edge), after it was laid.
            internal float Left{get;private set;}
            /// Menu units: the plates' height and the gap between them.
            internal float PlateHeight=18,Gap=6;
            /// (2.30 c) The size system: a plate's width is its class's (menu units), not its word's; a word too long for it
            /// is drawn smaller (down to MinScale), then cut with «…». 0: sized by the word (the back button).
            internal float Fixed,MinScale=.72f;internal readonly Dictionary<int,float> Widths=new Dictionary<int,float>();
            /// (2.30.1, owner) One type size for the whole line: the word that needs the most shrinking sets it for all (toggles apart).
            internal bool Uniform;
            float WidthOf(int i)=>Widths.TryGetValue(i,out float w)?w:Fixed;
            /// A toggle's state chip: a small lit field of fixed width at the plate's right (before its key).
            internal sealed class Chip{internal Image Back;internal TextMeshProUGUI Text;internal float Width,Key;}
            internal readonly Dictionary<int,Chip> Chips=new Dictionary<int,Chip>();
            internal Chip AddChip(int i,float width)
            {
                var c=new Chip{Width=width};c.Back=desk.Box("Chip",0,0,width-4,PlateHeight-6,new Color(.07f,.08f,.10f,1),parent);
                c.Text=desk.Text("Chip text",0,0,width-4,PlateHeight-6,11.5f,DeskKit.Ink,TextAlignmentOptions.Midline,parent);
                var p=Plates[i];c.Key=p.Key&&p.Key.text.Trim().Length>0?p.KeyWidth:0;p.KeyWidth+=width;if(p.Key)p.Key.alignment=TextAlignmentOptions.Right;Chips[i]=c;Lay();return c;
            }
            internal Strip(DjDesk desk,string name,float x,float y,float scale,Align align,Transform parent=null){this.desk=desk;Name=name;this.x=x;this.y=y;this.scale=scale;this.align=align;this.parent=parent?parent:desk.layer;}
            internal MenuButton Add(string label,UnityAction action,string key=null,DeskPlate.Kind look=DeskPlate.Kind.Plain){var b=Instantiate(desk.template,parent,false);b.name="DJ "+label;
                // (2.30 d) The template is the back button, which has its plate already: a clone carried a copy of it, a
                // second frame that stood off the real one once plates had fixed widths.
                foreach(Transform c in b.transform.Cast<Transform>().ToArray())if(c.name=="Plate edge")DestroyImmediate(c.gameObject);
                return Use(b,label,action,key,look);}
            internal MenuButton Use(MenuButton b,string label,UnityAction action,string key=null,DeskPlate.Kind look=DeskPlate.Kind.Plain)
            {
                b.maxWidth=float.PositiveInfinity;CabaretPauseMenu.SetAction(b,label,action);b.transform.localScale=Vector3.one*scale;Buttons.Add(b);
                var plate=new DeskPlate(b,desk.font,key,look){Height=PlateHeight};if(key!=null){plate.Key.fontSize=KeySize;plate.KeyWidth=Mathf.Ceil(plate.Key.GetPreferredValues(key).x)+5;}
                Plates.Add(plate);Lay();return b;
            }
            const float KeySize=12f;
            internal DeskPlate Plate(int i)=>Plates[i];
            /// A new label for one of them (the row is laid again only when it changed).
            internal void Say(int i,string label){var b=Buttons[i];if(b.buttonTextString==label)return;b.buttonTextString=label;Label(b).text=label;Lay();}
            internal void Show(int i,bool on){var b=Buttons[i];if(b.gameObject.activeSelf==on)return;b.gameObject.SetActive(on);var e=b.GetComponent<MenuSelectableElement>();if(e)e.interactable=on;Lay();}
            internal void Lay()
            {
                var shown=Enumerable.Range(0,Buttons.Count).Where(i=>Buttons[i].gameObject.activeSelf).ToArray();Shrunk.Clear();
                var words=shown.Select(i=>CabaretPauseMenu.Fit(Buttons[i],desk.type)*scale).ToArray();
                Even();for(int k=0;k<shown.Length;k++)if(evened.ContainsKey(Buttons[shown[k]])){var b=Buttons[shown[k]];float w=Label(b).GetPreferredValues(Label(b).text).x;var rt=(RectTransform)b.transform;rt.sizeDelta=new Vector2(w,rt.sizeDelta.y);words[k]=w*scale;}
                if(Uniform)
                {
                    float f=1;
                    for(int k=0;k<shown.Length;k++){int i=shown[k];float plateW=WidthOf(i);if(plateW<=0||Chips.ContainsKey(i))continue;float extra=Plates[i].Key?Plates[i].KeyWidth:0,room=plateW-2*MinPad-extra;if(words[k]>room)f=Mathf.Min(f,room/words[k]);}
                    f=Mathf.Max(MinScale,f*.995f);
                    if(f<1)for(int k=0;k<shown.Length;k++){int i=shown[k];if(WidthOf(i)<=0||Chips.ContainsKey(i))continue;var b=Buttons[i];var t=Label(b);t.enableAutoSizing=false;t.fontSize*=f;if(f<.995f)Shrunk.Add(b);float w=t.GetPreferredValues(t.text).x*scale;var rt=(RectTransform)b.transform;rt.sizeDelta=new Vector2(w/scale,rt.sizeDelta.y);words[k]=w;}
                }
                for(int k=0;k<shown.Length;k++)
                {
                    int i=shown[k];float plateW=WidthOf(i);if(plateW<=0)continue;var b=Buttons[i];var t=Label(b);
                    // A toggle: its word at the left, its key at the right end, the chip just before the key.
                    bool toggle=Chips.TryGetValue(i,out var tc);if(toggle)Plates[i].KeyWidth=tc.Width+tc.Key+4;
                    float extra=Plates[i].Key?Plates[i].KeyWidth:0,room=plateW-2*(toggle?ToggleRim:MinPad)-extra;
                    if(words[k]>room)
                    {
                        t.enableAutoSizing=false;t.fontSize*=Mathf.Max(MinScale,room/words[k]);Shrunk.Add(b);float w=t.GetPreferredValues(t.text).x*scale;
                        if(w>room){t.overflowMode=TextOverflowModes.Ellipsis;w=room;}
                        var rt=(RectTransform)b.transform;rt.sizeDelta=new Vector2(w/scale,rt.sizeDelta.y);words[k]=w;
                    }
                    if(toggle){Plates[i].Pad=ToggleRim;Plates[i].KeyWidth=plateW-2*ToggleRim-words[k];}
                    else Plates[i].Pad=(plateW-words[k]-extra)/2;
                }
                var plates=shown.Select((i,k)=>words[k]+2*Plates[i].Pad+(Plates[i].Key?Plates[i].KeyWidth:0)).ToArray();
                Width=plates.Sum()+Gap*Math.Max(0,shown.Length-1);
                float at=align==Align.Left?x:align==Align.Right?x-Width:x-Width/2;Left=at;
                for(int k=0;k<shown.Length;k++)
                {
                    var b=Buttons[shown[k]];var r=(RectTransform)b.transform;var plate=Plates[shown[k]];
                    CabaretPauseMenu.Pin(r,new Vector3(at+plate.Pad+r.pivot.x*words[k],y+(r.pivot.y-.5f)*r.sizeDelta.y*scale,0));
                    plate.Height=PlateHeight;plate.Fit(KeySize,y);
                    if(Chips.TryGetValue(shown[k],out var chip)){float cx=at+plates[k]-plate.Pad-chip.Key-chip.Width;
                        Place(chip.Back.rectTransform,cx,y-(PlateHeight-6)/2,chip.Width-4,PlateHeight-6);var ct=chip.Text.rectTransform;ct.anchoredPosition=new Vector2(cx,y-(PlateHeight-6)/2-6);ct.sizeDelta=new Vector2(chip.Width-4,PlateHeight+6);}
                    at+=plates[k]+Gap;
                }
                Snap();
            }
            /// (2.30) One height for the capitals of the line: a word whose letters come from another face (CUE among
            /// Cyrillic words; the menu's own face has no Cyrillic, the game's fallback draws it) has capitals of another
            /// height, so on one baseline their middles stood apart (1.2 px at 1080p). Such a word is drawn a little larger
            /// or smaller so its capitals are as tall as the line's.
            readonly Dictionary<MenuButton,float> evened=new Dictionary<MenuButton,float>();
            void Even()
            {
                var caps=new List<(MenuButton b,float cap)>();
                foreach(var b in Buttons){if(!b.gameObject.activeSelf)continue;var t=Label(b);float c=Cap(t);if(c>0)caps.Add((b,c/(t.fontSize>0?t.fontSize:1)));}
                if(caps.Count<2)return;var sorted=caps.Select(c=>c.cap).OrderBy(c=>c).ToArray();float want=sorted[sorted.Length/2];
                // (The stock Fit has just put every word back at the line's size: the ratio is applied again each time.)
                foreach(var (b,cap) in caps)
                {
                    float ratio=want/cap;if(Mathf.Abs(ratio-1)<.03f){evened.Remove(b);continue;}
                    evened[b]=ratio;var t=Label(b);t.enableAutoSizing=false;t.fontSize*=ratio;
                }
            }
            /// The capitals' height of a label as drawn (median of the letters' tops over the baseline).
            static float Cap(TextMeshProUGUI t)
            {
                if(!t||string.IsNullOrEmpty(t.text))return 0;t.ForceMeshUpdate();var i=t.textInfo;if(i==null||i.characterCount==0)return 0;
                var tops=new List<float>();float base_=float.NaN;
                for(int k=0;k<i.characterCount;k++){var c=i.characterInfo[k];if(!c.isVisible||!char.IsLetter(c.character))continue;tops.Add(c.topLeft.y);if(float.IsNaN(base_))base_=c.baseLine;}
                if(tops.Count==0)return 0;tops.Sort();return tops[tops.Count/2]-base_;
            }
            /// One baseline for the line: each label's own (a word whose letters come from another font sits otherwise
            /// higher or lower), measured from the made text and the button moved by the difference.
            internal void Snap()
            {
                float target=float.NaN;
                foreach(var b in Buttons.Where(b=>b.gameObject.activeSelf))
                {
                    float line=desk.Baseline(Label(b));if(float.IsNaN(line))continue;if(float.IsNaN(target)){target=line;continue;}
                    var r=(RectTransform)b.transform;if(Mathf.Abs(target-line)>.01f){CabaretPauseMenu.Pin(r,r.localPosition+Vector3.up*(target-line));}
                }
                // The plates stay on the line's middle whatever the word's baseline asked of its button.
                foreach(var p in Plates)if(p.Button.gameObject.activeSelf)p.Fit(KeySize,y);
                if(float.IsNaN(target))return;
                foreach(var t in Texts){if(!t||!t.isActiveAndEnabled)continue;float line=desk.Baseline(t);if(!float.IsNaN(line)&&Mathf.Abs(target-line)>.01f)t.rectTransform.anchoredPosition+=Vector2.up*(target-line);}
            }
            internal void Frame(){foreach(var p in Plates)p.Frame();}
            const float MinPad=3,ToggleRim=6;
            /// Words drawn smaller to keep their class's width: on the line's baseline, so their capitals' middle is lower by
            /// half the difference in height (~2 px at 1080p); the alignment measure leaves them out of «centre».
            internal readonly HashSet<MenuButton> Shrunk=new HashSet<MenuButton>();
            internal static TextMeshProUGUI Label(MenuButton b)=>b.GetComponentsInChildren<TextMeshProUGUI>(true).FirstOrDefault(t=>t.name!="Key");
        }
        /// A text's first baseline in the desk's layer (its mesh made now).
        float Baseline(TextMeshProUGUI t)
        {
            if(!t||string.IsNullOrEmpty(t.text))return float.NaN;t.ForceMeshUpdate();var info=t.textInfo;if(info==null||info.lineCount==0||info.characterCount==0)return float.NaN;
            return layer.InverseTransformPoint(t.rectTransform.TransformPoint(new Vector3(0,info.lineInfo[0].baseline,0))).y;
        }
        readonly List<Strip> strips=new List<Strip>(),rowStrips=new List<Strip>();
        Strip Line(string name,float x,float y,float scale,Strip.Align align,Transform parent=null){var st=new Strip(this,name,x,y,scale,align,parent);(parent?rowStrips:strips).Add(st);return st;}
        Strip bottom,back,stop;Image talkPlate;Strip.Chip micChip,autoChip;
        // (2.30 c) The desk's button classes, plate widths in menu units: primary transport, secondary transport, toggles
        // (name + state chip), deck actions, section actions (a list's header), row actions, light scenes; the chip.
        const float PrimaryW=112,SecondW=56,ToggleW=132,ChipW=36,DeckW=74,SectionW=66,RowW=44,ModeW=200;

        // ---- the settings' slider, made the desk's: no game setting behind it, the desk reads and sets it
        sealed class Knob
        {
            internal MenuSlider S;internal int Steps,Written=int.MinValue;internal float Hold;internal Func<float> Get;internal Action<float> Set;internal Func<string> Name,Shows;
            internal TextMeshProUGUI Value,Label;internal Image Thumb;internal RectTransform Fill;internal RawImage[] Frame;
        }
        readonly List<Knob> knobs=new List<Knob>();
        static GameObject sliderSource;
        static GameObject SliderSource()
        {
            if(sliderSource)return sliderSource;
            foreach(var p in MenuManager.instance.menuPages)
            {
                if(!p.menuPage||(p.menuPageIndex!=MenuPageIndex.SettingsAudio&&p.menuPageIndex!=MenuPageIndex.SettingsGameplay))continue;
                var s=p.menuPage.GetComponentsInChildren<MenuSlider>(true).FirstOrDefault(x=>x.hasBar&&!x.hasCustomOptions);if(s){sliderSource=s.gameObject;break;}
            }
            return sliderSource;
        }
        const float ValueW=58,NameW=118;
        /// `rest`: where it stands by default (0..1), marked on the track; below 0 none.
        Knob Slider(string name,float x,float y,float width,float tall,int steps,Func<float> get,Action<float> set,Func<string> shows,Func<string> label=null,float rest=-1)
        {
            var source=SliderSource();if(!source)return null;
            // Made inside a switched-off holder so that nothing of the setting it came from wakes: no saved setting,
            // no big caption, no input percentage. Then it joins the page (and finds the page as its own).
            var holder=new GameObject("Slider holder",typeof(RectTransform));holder.SetActive(false);holder.transform.SetParent(layer,false);
            var go=Instantiate(source,holder.transform,false);go.name="DJ slider "+name;
            foreach(var c in go.GetComponentsInChildren<MenuSetting>(true))DestroyImmediate(c);
            foreach(var c in go.GetComponentsInChildren<MenuBigSettingText>(true))DestroyImmediate(c);
            foreach(var c in go.GetComponentsInChildren<MenuInputPercentSetting>(true))DestroyImmediate(c);
            foreach(var l in go.GetComponentsInChildren<LocalizationChangedEvent>(true))DestroyImmediate(l);
            var s=go.GetComponent<MenuSlider>();
            s.startValue=0;s.endValue=steps;s.buttonSegmentJump=Mathf.Max(1,steps/20);s.pointerSegmentJump=1;s.stringAtStartOfValue="";s.stringAtEndOfValue="";s.wrapAround=false;
            s.hasCustomOptions=false;s.hasCustomValues=false;s.customOptions=new List<MenuSlider.CustomOption>();s.onChange=new UnityEvent();s.elementName=name;
            float now=Mathf.Clamp01(get());Setting(s)=now;
            go.transform.SetParent(layer,false);Destroy(holder);
            // (2.30) Longer and quiet: the slider's own name stands beside it in the desk's type; the stock slider (its
            // arrows and its bar) is stretched over the rest of the row but for the value, which is written after it in
            // plain ink; its words and arrows are drawn back at their own width. The settings page's bright blue frame is
            // not drawn: a quiet track under the bar instead, a thumb where it is, a tick where it rests.
            var r=(RectTransform)go.transform;float ky=tall/Mathf.Max(1,r.rect.height);r.localScale=new Vector3(ky,ky,1);
            float lo=0,hi=r.rect.width;var corners=new Vector3[4];
            foreach(var arrow in go.GetComponentsInChildren<MenuButton>(true)){var ar=(RectTransform)arrow.transform;ar.GetWorldCorners(corners);float a=r.InverseTransformPoint(corners[0]).x,b=r.InverseTransformPoint(corners[2]).x;if(arrow.name.Contains("<"))lo=a;else if(arrow.name.Contains(">"))hi=b;}
            float kx=Mathf.Max(ky,(width-ValueW-NameW)/Mathf.Max(1,hi-lo));r.localScale=new Vector3(kx,ky,1);
            CabaretPauseMenu.Pin(r,new Vector3(x+NameW-lo*kx,y+(r.pivot.y-.5f)*r.rect.height*ky,0));float k=ky;
            foreach(var t in go.GetComponentsInChildren<TextMeshProUGUI>(true))t.transform.localScale=new Vector3(ky/kx,1,1);
            var pointer=go.transform.Find("Bar Pointer");if(pointer)pointer.localScale=new Vector3(ky/kx,1,1);
            var frame=go.transform.Find("SliderBG");if(frame)foreach(var raw in frame.GetComponentsInChildren<RawImage>(true))raw.enabled=false;
            if(s.segmentText)s.segmentText.enabled=false;if(s.segmentMaskText)s.segmentMaskText.enabled=false;
            if(s.elementNameText)s.elementNameText.color=Color.clear;
            if(s.elementNameText){s.elementNameText.richText=false;s.elementNameText.text=name;}
            // The stock labels are centred by their letters' shapes: two rows' words would then sit on two baselines.
            foreach(var t in new[]{s.elementNameText,s.segmentText,s.segmentMaskText})if(t)t.verticalAlignment=VerticalAlignmentOptions.Middle;
            var knob=new Knob{S=s,Steps=steps,Get=get,Set=set,Shows=shows,Name=label??(()=>name),Frame=frame?frame.GetComponentsInChildren<RawImage>(true):new RawImage[0]};knobs.Add(knob);
            knob.Label=Text("Slider name",x+2,y,NameW-8,15,12.5f,Ink,TextAlignmentOptions.MidlineLeft);knob.Label.text=name;
            knob.Value=Text("Value",x+width-ValueW+6,y,ValueW-6,15,13,Ink,TextAlignmentOptions.MidlineLeft);
            var bar=go.transform.Find("Bar");knob.Fill=bar?bar.GetComponentsInChildren<RawImage>(true).Select(i=>i.rectTransform).FirstOrDefault():null;
            knob.Thumb=Box("Thumb",0,y-tall*.45f,3,tall*.9f,new Color(1f,.95f,.85f,1));knob.Thumb.gameObject.SetActive(false);
            var track=go.transform.Find("BarSize") as RectTransform;
            if(track)
            {
                var c=new Vector3[4];track.GetWorldCorners(c);float a=layer.InverseTransformPoint(c[0]).x,b=layer.InverseTransformPoint(c[2]).x;
                var under=Box("Track",a,y-tall*.32f,b-a,tall*.64f,new Color(.17f,.20f,.27f,1));under.transform.SetSiblingIndex(go.transform.GetSiblingIndex());
                if(rest>=0)Box("Rest",a+(b-a)*rest-.75f,y-tall*.55f,1.5f,tall*1.1f,DeskKit.Faded(Amber,.9f));
            }
            if(LastLayout.Length==0)LastLayout="slider "+source.name+" "+r.rect.width.ToString("F0")+"x"+r.rect.height.ToString("F0")+" scale "+k.ToString("F2");
            return knob;
        }
        void Drive(Knob k)
        {
            var s=k.S;if(!s)return;int v=Value(s);
            if(k.Written!=int.MinValue&&v!=k.Written){k.Set(Mathf.Clamp01(v/(float)k.Steps));k.Written=v;k.Hold=Time.unscaledTime+.3f;}
            else if(Time.unscaledTime>k.Hold)
            {
                float want=Mathf.Clamp01(k.Get());int w=Mathf.RoundToInt(want*k.Steps);
                // (SetBar writes its number as the value: painted over at once, not only in LateUpdate.)
                if(w!=v||k.Written==int.MinValue){s.SetBar(want);Paint(k);}
                k.Written=Value(s);
            }
        }
        void Paint(Knob k)
        {
            var s=k?.S;if(!s)return;string value=k.Shows(),name=k.Name();
            // (2.30 d) The stock slider lights its blue frame again on hover: kept off.
            foreach(var f in k.Frame)if(f&&f.enabled)f.enabled=false;
            if(k.Frame.Length>0&&k.Frame[0]&&k.Frame[0].transform.parent.gameObject.activeSelf)k.Frame[0].transform.parent.gameObject.SetActive(false);
            if(s.segmentText&&s.segmentText.text!=value)s.segmentText.text=value;
            // (The copy drawn over the bar's filled part follows the text only in the slider's next frame.)
            if(s.segmentMaskText&&s.segmentMaskText.text!=value)s.segmentMaskText.text=value;
            if(s.elementNameText&&s.elementNameText.text!=name)s.elementNameText.text=name;
            if(k.Value)Set(k.Value,value);if(k.Label)Set(k.Label,name);
            // The thumb at the fill's end (the fill is the stock bar's own, scaled by the slider as it moves).
            if(k.Thumb&&k.Fill){var c=new Vector3[4];k.Fill.GetWorldCorners(c);float end=layer.InverseTransformPoint(c[2]).x;var t=k.Thumb.rectTransform;
                if(!k.Thumb.gameObject.activeSelf)k.Thumb.gameObject.SetActive(true);if(Mathf.Abs(t.anchoredPosition.x-(end-1.5f))>.05f)t.anchoredPosition=new Vector2(end-1.5f,t.anchoredPosition.y);}
        }

        // ---- the decks
        // ---- what the hall hears now: the deck on air in a lit state plate, its title and the time left in the panel's
        // largest type, a progress line with the time gone and the length at its ends, what comes next (or why the hall
        // hears nothing); at the right the level going out with its scale, the limiter's and the peak's lamps.
        Image nowStripe,nowFill,nowPlate,limitPlate,clipPlate;TextMeshProUGUI nowState,nowTitle,nowLeft,nowNext,nowGone,nowLength,outLabel,limitText;float meterX;
        const float NowW=W-40,MeterW=160,NowLeftW=466;
        static readonly Color OnPlate=new Color(.06f,.07f,.10f,1),LampOff=new Color(.30f,.33f,.40f,1);
        void BuildNow()
        {
            float x=Left,line1=NowTop-19,line2=NowTop-40,line3=NowTop-57;
            Box("Now",x,NowTop-NowH,NowW,NowH,new Color(.55f,.68f,.9f,.09f));nowStripe=Box("Now stripe",x,NowTop-NowH,4,NowH,Dim);
            nowPlate=Box("Now state plate",x+12,line1-10,82,20,Dim);nowState=Text("Now state",x+12,line1,82,15,13,OnPlate,TextAlignmentOptions.Midline);
            nowTitle=Text("Now title",x+102,line1,NowLeftW-102-104,26,23,Ink,TextAlignmentOptions.MidlineLeft);
            nowLeft=Text("Now left",x+NowLeftW-104,line1,100,30,27,Amber,TextAlignmentOptions.MidlineRight);
            nowGone=Text("Now gone",x+12,line2,46,15,13,Ink,TextAlignmentOptions.MidlineLeft);
            Box("Now track",x+60,line2-3,NowLeftW-60-50,6,new Color(.22f,.26f,.34f,1));nowFill=Box("Now fill",x+60,line2-3,0,6,Amber);
            nowLength=Text("Now length",x+NowLeftW-46,line2,42,15,13,Dim,TextAlignmentOptions.MidlineRight);
            nowNext=Text("Now next",x+12,line3,NowLeftW-16,16,13.5f,new Color(.80f,.84f,.88f,1),TextAlignmentOptions.MidlineLeft);
            Box("Now split",x+NowLeftW+8,NowTop-NowH+8,1,NowH-16,DeskKit.Line);
            // The level, as the hall gets it (after the limiter): -54 dB at the left, 0 at the right; red from -6 dB,
            // the limiter's ceiling (-1 dB) a bright mark; the peak held 1.2 s.
            meterX=x+NowW-12-MeterW;float my=NowTop-31;
            outLabel=Text("Out",meterX,line1,80,15,13,Amber,TextAlignmentOptions.MidlineLeft);outLabel.text=L.T("В ЗАЛ");
            meterValue=Text("Meter value",meterX+60,line1,MeterW-60,16,14,Ink,TextAlignmentOptions.MidlineRight);
            Box("Meter track",meterX,my-5,MeterW,10,new Color(.16f,.16f,.18f,1));
            float Scale(float db)=>Mathf.InverseLerp(-54,0,db);
            Box("Meter loud",meterX+MeterW*Scale(-6),my-5,MeterW*(1-Scale(-6)),10,new Color(.38f,.10f,.08f,1));
            meterFill=Box("Meter fill",meterX,my-5,0,10,Go);meterColour=meterFill;meterPeak=Box("Meter peak",meterX,my-7,2,14,new Color(1f,.95f,.8f,1));
            Box("Meter ceiling",meterX+MeterW*Scale(-1)-1,my-7,2,14,Hot);
            foreach(var db in new[]{-36,-24,-12,-6,0}){float at=meterX+MeterW*Scale(db);Box("Meter tick",at-.5f,my-8,1,3,Dim);var t=Text("Meter scale",at-14,my-15,28,12,11,Dim,TextAlignmentOptions.Midline);t.text=db==0?"0":db.ToString();}
            // (2.30 d) Lamps, not plates: a dot and its word (they are states, not buttons).
            limitPlate=Box("Limiter lamp",meterX,line3-4,8,8,LampOff);limitText=Text("Limiter",meterX+12,line3,84,14,12.5f,Dim,TextAlignmentOptions.MidlineLeft);
            clipPlate=Box("Peak lamp",meterX+MeterW-52,line3-4,8,8,LampOff);
            clip=Text("Clip",meterX+MeterW-40,line3,40,14,12.5f,Hot,TextAlignmentOptions.MidlineLeft);
            var peakOff=Text("Peak off",meterX+MeterW-40,line3,40,14,12.5f,Dim,TextAlignmentOptions.MidlineLeft);peakOff.text=L.T("ПИК");peakOff.transform.SetSiblingIndex(clip.transform.GetSiblingIndex());peakLabel=peakOff;
        }
        TextMeshProUGUI peakLabel;

        sealed class DeckView{internal TextMeshProUGUI Title,Time,State;internal SeekBar Seek;internal Strip Keys;internal Image Back,Stripe,Plate;}
        readonly DeckView[] decks=new DeckView[2];
        void BuildDeck(int d)
        {
            float x=d==0?Left:Right,top=DeckTop;var v=decks[d]=new DeckView();
            v.Back=Box("Deck "+DjDeck.Name(d),x-6,top-DeckH,Col+12,DeckH+4,DeskKit.Panel);v.Stripe=Box("Deck stripe "+DjDeck.Name(d),x-6,top-DeckH,3,DeckH+4,DeskKit.Line);
            v.Plate=Box("Deck state plate",x+2,top-18,70,17,new Color(.24f,.27f,.32f,1));v.State=Text("State",x+2,top-9.5f,70,14,12.5f,Ink,TextAlignmentOptions.Midline);
            v.Title=Text("Title",x+80,top-9.5f,Col-80,18,16,Ink,TextAlignmentOptions.MidlineLeft);
            v.Time=Text("Time",x+2,top-26,Col,14,12.5f,Dim,TextAlignmentOptions.MidlineLeft);
            // The position: the deck's whole width, the stock slider's own track and fill (the idle deck's fill quieter).
            v.Seek=new SeekBar(this,d,x,top-40,Col,14);
            v.Keys=Line("deck "+DjDeck.Name(d),x,top-56,.58f,Strip.Align.Left);v.Keys.PlateHeight=16;v.Keys.Gap=5;v.Keys.Fixed=DeckW;
            v.Keys.Add(L.T("Пуск"),()=>DjDeck.Toggle(d));v.Keys.Add("CUE",()=>DjDeck.Cue(d));v.Keys.Add(L.T("Слушать"),()=>DjDeck.Listen(d));v.Keys.Add(L.T("Свести сюда"),()=>DjDeck.MixTo(d));
            v.Keys.Plate(2).On=()=>DjDeck.Sides[d].Listen;
            Slider(L.T("Наушники ")+DjDeck.Name(d),x,top-74,Col,11,100,()=>DjDeck.Sides[d].Headphones,f=>{DjDeck.Sides[d].Headphones=f;DjDeck.Changed();},()=>Mathf.RoundToInt(DjDeck.Sides[d].Headphones*100)+"%");
        }
        static string Clock(float seconds){int s=Mathf.Max(0,Mathf.RoundToInt(seconds));return s/60+":"+(s%60).ToString("00");}

        // A deck's position over its whole width, in the stock slider's own dress (its track's and fill's sprite and
        // colour, its pointer), the time over it light on the track and dark on the fill as the slider writes its
        // value. Pressed and dragged with the mouse, with the menu's own hover, click and tick.
        internal sealed class SeekBar
        {
            readonly DjDesk desk;readonly int deck;internal RectTransform Area;readonly RectTransform fillMask,pointer;readonly TextMeshProUGUI[] times=new TextMeshProUGUI[4];
            bool dragging,hovering;float lastSet=-1,lastTick;internal Image FillImage;internal Color FillColour;
            static readonly Color OnFill=new Color(.07f,.08f,.14f,1);
            static Image Look(Transform t)=>t?t.GetComponent<Image>()??t.GetComponentInChildren<Image>(true):null;
            Image Piece(string name,Transform parent,Image like,Color fallback)
            {
                var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);var image=go.GetComponent<Image>();image.raycastTarget=false;
                if(like&&like.sprite){image.sprite=like.sprite;image.type=like.type;image.pixelsPerUnitMultiplier=like.pixelsPerUnitMultiplier;image.color=like.color;}else image.color=like?like.color:fallback;
                return image;
            }
            internal SeekBar(DjDesk desk,int deck,float x,float y,float width,float height)
            {
                this.desk=desk;this.deck=deck;var stock=SliderSource()?.GetComponent<MenuSlider>();
                var back=Piece("Seek "+DjDeck.Name(deck),desk.layer,Look(stock?stock.sliderBG:null),new Color(.12f,.16f,.30f,1));Area=back.rectTransform;Place(Area,x,y-height/2,width,height);
                fillMask=new GameObject("Seek fill",typeof(RectTransform),typeof(RectMask2D)).GetComponent<RectTransform>();fillMask.SetParent(Area,false);Place(fillMask,0,0,0,height);
                FillImage=Piece("Fill",fillMask,Look(stock?stock.settingsBar:null),new Color(1f,.58f,.12f,1));FillColour=FillImage.color;Place(FillImage.rectTransform,0,0,width,height);
                for(int i=0;i<4;i++)
                {
                    bool onFill=i>=2,right=i%2==1;
                    times[i]=desk.Text(right?"Left":"Elapsed",right?width/2:6,height/2,width/2-6,height-2,12,onFill?OnFill:Ink,right?TextAlignmentOptions.Right:TextAlignmentOptions.Left,onFill?fillMask:Area);
                }
                pointer=Piece("Pointer",Area,Look(stock?stock.barPointer:null),Color.white).rectTransform;Place(pointer,0,-2,2,height+4);pointer.gameObject.SetActive(false);
                // A gamepad's left and right: five seconds.
                PadSpot.Make(Area,by=>{var m=DjDeck.Mixer[this.deck];if(m.Length<=0)return;DjDeck.Seek(this.deck,Mathf.Clamp((float)m.Seconds+by*5,0,m.Length-.5f));MenuManager.instance.MenuEffectClick(MenuManager.MenuClickEffectType.Tick,this.desk.page);});
            }
            /// Where the deck is, as a pointer dragging the bar to `at` (0..1) puts it.
            internal void Set(float at)
            {
                var m=DjDeck.Mixer[deck];if(m.Length<=0||Mathf.Abs(at-lastSet)<.0005f)return;lastSet=at;DjDeck.Seek(deck,at*m.Length);
                if(Time.unscaledTime-lastTick>.06f){lastTick=Time.unscaledTime;MenuManager.instance.MenuEffectClick(MenuManager.MenuClickEffectType.Tick,desk.page);}
            }
            internal void Frame(Camera eye)
            {
                var m=DjDeck.Mixer[deck];float length=m.Length,at=length>0?(float)(m.Seconds/length):0,width=Area.rect.width;
                var local=CabaretMenuPointer.Local(Area);
                bool over=length>0&&Area.rect.Contains(local);
                if(over&&!hovering)MenuManager.instance.MenuEffectHover();hovering=over;
                if(over&&Input.GetMouseButtonDown(0)){dragging=true;lastSet=-1;MenuManager.instance.MenuEffectClick(MenuManager.MenuClickEffectType.Action,desk.page);}
                if(dragging&&!Input.GetMouseButton(0))dragging=false;
                if(over||dragging)
                {
                    float f=PadMenu.Holds(Area)?at:Mathf.Clamp01((local.x-Area.rect.xMin)/width);pointer.gameObject.SetActive(true);pointer.anchoredPosition=new Vector2(f*width-1,-2);if(dragging){Set(f);at=f;}
                }
                else if(pointer.gameObject.activeSelf)pointer.gameObject.SetActive(false);
                fillMask.sizeDelta=new Vector2(width*at,Area.rect.height);
                string elapsed=length>0?Clock(at*length)+" / "+Clock(length):L.T("нет трека"),left=length>0?"−"+Clock(length-at*length):"";
                for(int i=0;i<4;i++)DjDesk.Set(times[i],i%2==0?elapsed:left);
            }
        }
        internal void DragSeek(int deck,float at)=>decks[deck].Seek.Set(at);

        // ---- the mixer
        Knob music,mic,duck,fader,fade,monitor;TextMeshProUGUI meterValue,talk,clip;Image meterFill,meterPeak,meterColour;Strip mixKeys;float meterShown,meterHeld,meterHeldAt;
        void BuildMixer()
        {
            float left=Left,right=Right,top=MixTop;
            // Two quiet plates, one a column, the sliders on them at one step.
            Box("Mixer",left-6,top-38,Col+12,46,DeskKit.Panel);Box("Mixer",right-6,top-38,Col+12,46,DeskKit.Panel);
            music=Slider(L.T("Музыка"),left+4,top,Col-8,12,100,()=>DjDeck.Mixer.MusicLevel,f=>{DjDeck.Mixer.MusicLevel=f;DjDeck.Changed();},()=>Db(DjMixer.MusicGain(DjDeck.Mixer.MusicLevel)),null,DefaultMusic);
            mic=Slider(L.T("Микрофон"),left+4,top-15,Col-8,12,100,()=>DjDeck.Mixer.MicLevel,f=>{DjDeck.Mixer.MicLevel=f;DjDeck.Changed();},()=>Db(DjMixer.MicGain(DjDeck.Mixer.MicLevel)),null,.5f);
            duck=Slider(L.T("Музыка под голоса"),left+4,top-30,Col-8,12,24,()=>DjDeck.Mixer.DuckDb/24f,f=>{DjDeck.Mixer.DuckDb=Mathf.Round(f*24);DjDeck.Changed();},()=>DjDeck.Mixer.DuckDb<.5f?L.T("не тише"):"−"+DjDeck.Mixer.DuckDb.ToString("F0")+L.T(" дБ"),null,.5f);
            fader=Slider(L.T("Кроссфейдер"),right+4,top,Col-8,12,100,()=>DjDeck.Mixer.Fader,f=>DjDeck.SetFader(f),()=>{int b=Mathf.RoundToInt(DjDeck.Mixer.Fader*100);return b==0?"A":b==100?"B":"A"+(100-b)+" B"+b;},null,.5f);
            fade=Slider(L.T("Сведение"),right+4,top-15,Col-8,12,20,()=>DjDeck.FadeSeconds/20f,f=>{DjDeck.FadeSeconds=Mathf.Round(f*20);DjDeck.Changed();},()=>DjDeck.FadeSeconds<.5f?L.T("сразу"):DjDeck.FadeSeconds.ToString("F0")+L.T(" с"),null,.2f);
            monitor=Slider(L.T("Наушники"),right+4,top-30,Col-8,12,100,()=>DjDeck.Monitor,f=>{DjDeck.Monitor=f;DjDeck.Changed();},()=>Mathf.RoundToInt(DjDeck.Monitor*100)+"%",null,.5f);
        }
        // Where the music rests when the desk is new (DjMixer's own starting value).
        const float DefaultMusic=.8f;
        static string Db(float gain)=>gain<1e-4f?L.T("выкл"):(20*Mathf.Log10(gain)>=0?"+":"−")+Mathf.Abs(20*Mathf.Log10(gain)).ToString("F0")+L.T(" дБ");

        // ---- the lights (2.30.2, owner 18 Dec: «свет уберем в какой-то аналог подменю … в кнопке рядом с назад»). One
        // button in the header, left of Back, says what the hall is lit as («Свет: Концерт ▾», key L); it opens a panel under
        // it, over the desk: the ten scenes as a grid of equal plates (the one on lit), and the music reaction as three
        // segments. A scene closes the panel; the mode does not. Esc, a click outside, L or the button again close it.
        // Where the DJ may not choose, the panel opens with everything unavailable and one line why.
        Strip lightsKey;readonly List<Strip> lightRows=new List<Strip>();Strip modeRow;
        RectTransform lightsPanel;TextMeshProUGUI lightsNote,modeTitle;bool lightsOpen;float lightsOpenedAt;
        readonly List<Behaviour> lightsMuted=new List<Behaviour>();
        const float LightsW=150,PanelItemW=112,PanelGap=6,PanelPad=9,PanelRowH=21,ModeSegW=73;const int PanelCols=2;
        internal bool LightsOpen=>lightsOpen;
        void BuildLights()
        {
            float right=W/2-20-back.Width-back.Gap;
            lightsKey=Line("lights",right,H/2-24,.6f,Strip.Align.Right);lightsKey.PlateHeight=16;lightsKey.Fixed=LightsW;lightsKey.MinScale=.75f;
            lightsKey.Add(LightsLabel(),ToggleLights,"L");lightsKey.Plate(0).On=()=>lightsOpen;
            int n=DjLights.Ids.Length,rows=(n+PanelCols-1)/PanelCols;
            float pw=PanelCols*PanelItemW+(PanelCols-1)*PanelGap+2*PanelPad,ph=PanelPad+rows*PanelRowH+10+16+PanelRowH+16+PanelPad;
            float px=right-pw,top=H/2-24-8-4;
            lightsPanel=new GameObject("Lights panel",typeof(RectTransform)).GetComponent<RectTransform>();lightsPanel.SetParent(layer,false);Place(lightsPanel,px,top-ph,pw,ph);
            Box("Panel edge",-1,-1,pw+2,ph+2,new Color(.30f,.37f,.50f,1),lightsPanel);Box("Panel",0,0,pw,ph,new Color(.06f,.07f,.10f,.98f),lightsPanel);
            float y=ph-PanelPad-PanelRowH/2;
            for(int r=0;r<rows;r++,y-=PanelRowH)
            {
                var row=Line("lights panel "+(r+1),PanelPad,y,.54f,Strip.Align.Left,lightsPanel);row.PlateHeight=16;row.Gap=PanelGap;row.Fixed=PanelItemW;row.MinScale=.6f;row.Uniform=true;Keep(row);
                for(int c=0;c<PanelCols&&r*PanelCols+c<n;c++){int k=r*PanelCols+c;string id=DjLights.Ids[k];row.Add(DjLights.Label(k),()=>PickScene(id));int at=row.Buttons.Count-1;row.Plate(at).On=()=>(DjLights.Asked??DjLights.Active)==DjLights.Ids[k];row.Plate(at).Enabled=()=>DjLights.CanSet&&DjLights.Available(k);}
                lightRows.Add(row);
            }
            y+=PanelRowH/2-6;Box("Panel line",PanelPad,y,pw-2*PanelPad,1,new Color(.30f,.37f,.50f,.7f),lightsPanel);
            y-=4+8;modeTitle=Text("Mode title",PanelPad,y,pw-2*PanelPad,14,12.5f,Dim,TextAlignmentOptions.MidlineLeft,lightsPanel);modeTitle.text=HallMusic.ModeLabel;
            y-=8+PanelRowH/2;
            modeRow=Line("lights mode",PanelPad,y,.54f,Strip.Align.Left,lightsPanel);modeRow.PlateHeight=16;modeRow.Gap=4;modeRow.Fixed=ModeSegW;modeRow.MinScale=.7f;modeRow.Uniform=true;Keep(modeRow);
            for(int i=0;i<HallMusic.ModeIds.Length;i++){string id=HallMusic.ModeIds[i];modeRow.Add(HallMusic.ModeNames[i],()=>HallMusic.RequestMode(id));modeRow.Plate(i).On=()=>(HallMusic.AskedMode??HallMusic.Mode)==id;modeRow.Plate(i).Enabled=()=>DjLights.CanSetMode;}
            y-=PanelRowH/2+8;lightsNote=Text("Lights note",PanelPad,y,pw-2*PanelPad,14,12.5f,Dim,TextAlignmentOptions.MidlineLeft,lightsPanel);lightsNote.enableAutoSizing=true;lightsNote.fontSizeMin=10.5f;lightsNote.fontSizeMax=12.5f;
            lightsPanel.gameObject.SetActive(false);
        }
        // The panel's rows live under it, not on the layer, yet are not list rows: the lists' refresh must not drop them.
        void Keep(Strip st){rowStrips.Remove(st);strips.Add(st);}
        string LightsLabel(){int i=System.Array.IndexOf(DjLights.Ids,DjLights.Asked??DjLights.Active);return L.T("Свет")+": "+(i>=0?DjLights.Label(i):"—");}
        void PickScene(string id){int k=System.Array.IndexOf(DjLights.Ids,id);if(!DjLights.CanSet||k<0||!DjLights.Available(k))return;DjLights.Request(id);SetLights(false);}
        void ToggleLights()=>SetLights(!lightsOpen);
        void SetLights(bool open)
        {
            if(open==lightsOpen||!lightsPanel)return;
            if(open&&!DjLights.Shown)return;
            lightsOpen=open;lightsOpenedAt=Time.unscaledTime;lightsPanel.gameObject.SetActive(open);
            if(open)
            {
                // Over everything; what lies under it takes no pointer while it is open (the stock controls read the mouse
                // themselves, not through raycasts, so they are switched off, and on again on closing).
                lightsPanel.SetAsLastSibling();PadMenu.Want(()=>lightsPanel);
                var own=new HashSet<MenuButton>(lightRows.SelectMany(r=>r.Buttons).Concat(modeRow.Buttons).Concat(lightsKey.Buttons));
                foreach(var b in layer.GetComponentsInChildren<MenuButton>(false))if(!own.Contains(b)&&b.enabled){b.enabled=false;lightsMuted.Add(b);var ui=b.GetComponent<Button>();if(ui&&ui.enabled){ui.enabled=false;lightsMuted.Add(ui);}}
                foreach(var s in layer.GetComponentsInChildren<MenuSlider>(false))if(s.enabled){s.enabled=false;lightsMuted.Add(s);}
            }
            else{foreach(var b in lightsMuted)if(b)b.enabled=true;lightsMuted.Clear();}
            foreach(var row in lightRows)row.Lay();modeRow.Lay();
        }
        // Esc, L, or a click outside the panel and its button: closed. Answers true when it used the key.
        bool LightsKeys()
        {
            if(Typing)return false;
            if(Input.GetKeyDown(KeyCode.L)&&DjLights.Shown){ToggleLights();return true;}
            if(!lightsOpen)return false;
            if(SemiFunc.InputDown(InputKey.Back)){SetLights(false);return true;}
            if(Input.GetMouseButtonDown(0)&&Time.unscaledTime-lightsOpenedAt>.15f&&!DeskKit.Over(lightsPanel)&&!DeskKit.Over((RectTransform)lightsKey.Buttons[0].transform)){SetLights(false);return true;}
            return false;
        }
        string lightsSaid;
        void LightsFrame()
        {
            bool shown=DjLights.Shown;if(lightsKey.Buttons[0].gameObject.activeSelf!=shown)lightsKey.Show(0,shown);
            if(!shown&&lightsOpen)SetLights(false);
            string label=LightsLabel();if(label!=lightsSaid){lightsSaid=label;CabaretPauseMenu.SetAction(lightsKey.Buttons[0],label,ToggleLights);lightsKey.Lay();}
            if(!lightsOpen)return;
            foreach(var row in lightRows)for(int i=0;i<row.Buttons.Count;i++){var e=row.Buttons[i].GetComponent<MenuSelectableElement>();bool can=row.Plate(i).Enabled();if(e&&e.interactable!=can)e.interactable=can;}
            bool modes=DjLights.ModeShown;DeskKit.Show(modeTitle,modes);for(int i=0;i<modeRow.Buttons.Count;i++)if(modeRow.Buttons[i].gameObject.activeSelf!=modes)modeRow.Show(i,modes);
            Set(lightsNote,!DjLights.CanSet?DjLights.Unavailable:!DjLights.MoreShown?string.Join(", ",DjLights.Names.Skip(HallLightScenes.Classic))+": "+DjLights.MoreUnavailable:"");
        }

        // ---- the library and the queue: a window of rows each, the wheel moves it. (2.30 b) Rows as tall as the type
        // needs, every other one shaded and the one under the pointer lit; a track on a deck carries that deck's plate;
        // a list longer than its window shows where the window is.
        TextMeshProUGUI libraryTitle,queueTitle;Strip libraryKeys,queueKeys;RectTransform libraryArea,queueArea;int libraryFrom,queueFrom;
        readonly List<GameObject> rows=new List<GameObject>();string listSignature;
        readonly List<(Image back,RectTransform rect,Color colour)> rowBacks=new List<(Image,RectTransform,Color)>();
        Image libraryThumb,queueThumb,libraryTrack,queueTrack;
        void BuildLists()
        {
            float left=Left,right=Right,top=ListTop;
            libraryTitle=Text("Library",left,top,170,15,13.5f,Amber,TextAlignmentOptions.MidlineLeft);
            libraryKeys=Line("library header",left+Col,top,.54f,Strip.Align.Right);libraryKeys.PlateHeight=16;libraryKeys.Gap=5;libraryKeys.Fixed=SectionW;libraryKeys.MinScale=.6f;libraryKeys.Texts.Add(libraryTitle);
            libraryKeys.Add(L.T("Поиск"),Search);libraryKeys.Add(L.T("Сброс"),()=>{DjDeck.Filter="";libraryFrom=0;});libraryKeys.Add(L.T("Обновить"),()=>DjDeck.Scan(true));libraryKeys.Add(L.T("Папка"),DjDeck.OpenFolder);
            queueTitle=Text("Queue",right,top,120,15,13.5f,Amber,TextAlignmentOptions.MidlineLeft);
            queueKeys=Line("queue header",right+Col,top,.54f,Strip.Align.Right);queueKeys.PlateHeight=16;queueKeys.Gap=5;queueKeys.Fixed=SectionW;queueKeys.MinScale=.6f;queueKeys.Texts.Add(queueTitle);
            queueKeys.Add("",()=>{DjDeck.Shuffle=!DjDeck.Shuffle;DjDeck.Changed();});queueKeys.Add("",()=>{DjDeck.Repeat=(DjDeck.Repeat+1)%3;DjDeck.Changed();});queueKeys.Add(L.T("Очистить"),ClearQueue);
            queueKeys.Plate(0).On=()=>DjDeck.Shuffle;queueKeys.Plate(1).On=()=>DjDeck.Repeat!=0;
            libraryArea=Area("Library rows",left,top-11,Col);queueArea=Area("Queue rows",right,top-11,Col);
            libraryTrack=Box("Library scroll",left+Col+3,top-11-Rows*RowH,3,Rows*RowH,new Color(.20f,.23f,.30f,1));libraryThumb=Box("Library scroll thumb",left+Col+3,top-11-Rows*RowH,3,10,Amber);
            queueTrack=Box("Queue scroll",right+Col+3,top-11-Rows*RowH,3,Rows*RowH,new Color(.20f,.23f,.30f,1));queueThumb=Box("Queue scroll thumb",right+Col+3,top-11-Rows*RowH,3,10,Amber);
        }
        // (2.34.30) The queue is kept between evenings and there is no way back: asked once more, the header saying what goes
        // (the other two keys make room for it).
        readonly TwoPress ask=new TwoPress();
        void ClearQueue(){if(DjDeck.Queue.Count==0)return;if(ask.Press("queue"))DjDeck.ClearQueue();listsAt=0;AskFrame();}
        void AskFrame()
        {
            if(ask.Lapsed||DjDeck.Queue.Count==0)ask.Clear();bool asking=ask.Asked!=null;
            queueKeys.Show(0,!asking);queueKeys.Show(1,!asking);queueKeys.Say(2,asking?L.T("Точно?"):L.T("Очистить"));
            queueTitle.rectTransform.sizeDelta=new Vector2(asking?Col-SectionW-8:120,queueTitle.rectTransform.sizeDelta.y);
            Set(queueTitle,asking?L.T("УБРАТЬ ВСЮ ОЧЕРЕДЬ · ")+L.N(DjDeck.Queue.Count,L.T("трек|трека|треков")):L.T("ОЧЕРЕДЬ · ")+DjDeck.Queue.Count);
        }
        RectTransform Area(string name,float x,float top,float width)
        {
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(layer,false);Place(r,x,top-Rows*RowH,width,Rows*RowH);
            Box("Shade",0,0,width,Rows*RowH,DeskKit.Panel,r);return r;
        }
        /// The scroll bar beside a list: shown only when the list is longer than its window.
        void Scroll(Image track,Image thumb,int from,int count)
        {
            bool on=count>Rows;DeskKit.Show(track,on);DeskKit.Show(thumb,on);if(!on)return;
            float h=Rows*RowH,size=Mathf.Max(8,h*Rows/count),at=(h-size)*from/Mathf.Max(1,count-Rows);
            var t=thumb.rectTransform;var tr=track.rectTransform;t.sizeDelta=new Vector2(3,size);t.anchoredPosition=new Vector2(tr.anchoredPosition.x,tr.anchoredPosition.y+h-size-at);
        }
        void Search()
        {
            MenuManager.instance.PagePopUpTextInput(L.T("Поиск по библиотеке"),null,Color.white,L.T("Слова из названия трека"),null,DjDeck.Filter??"",L.T("Найти"),null,false,40,true,text=>{DjDeck.Filter=(text??"").Trim();libraryFrom=0;listSignature=null;},null);
            var prompt=MenuPagePopUpTextInput.instance;if(!prompt||!prompt.backButton)return;
            foreach(var localizer in prompt.backButton.GetComponentsInChildren<LocalizationChangedEvent>(true))DestroyImmediate(localizer);
            prompt.backButton.buttonTextString=L.T("Назад");prompt.backButton.GetComponentInChildren<TextMeshProUGUI>(true).text=L.T("Назад");
        }
        void Lists()
        {
            var shown=DjDeck.Shown();var queue=DjDeck.Queue;
            libraryFrom=Mathf.Clamp(libraryFrom,0,Mathf.Max(0,shown.Count-Rows));queueFrom=Mathf.Clamp(queueFrom,0,Mathf.Max(0,queue.Count-Rows));
            string now=libraryFrom+"|"+queueFrom+"|"+DjDeck.Filter+"|"+string.Join("/",shown.Skip(libraryFrom).Take(Rows).Select(t=>t.Title+t.Seconds.ToString("F0")))+"|"+string.Join("/",queue.Skip(queueFrom).Take(Rows).Select(t=>t.Title))+"|"+queue.Count+"|"+DjDeck.Tracks.Count
                +"|"+DjDeck.Sides[0].Track?.Path+"|"+DjDeck.Sides[1].Track?.Path
                // (2.30) and which deck is on the air: a row's deck mark is green for it, and stayed as it was drawn.
                +"|"+DjDeck.Live+(DjMixer.Live!=null&&DjMixer.Live.A.Playing?"a":"")+(DjMixer.Live!=null&&DjMixer.Live.B.Playing?"b":"");
            if(now==listSignature)return;listSignature=now;
            foreach(var row in rows)if(row){row.SetActive(false);Destroy(row);}rows.Clear();rowStrips.Clear();rowBacks.Clear();
            libraryTitle.text=DjDeck.Filter.Length>0?L.T("ПОИСК «")+DjDeck.Filter+L.Close+" · "+shown.Count+L.T(" из ")+DjDeck.Tracks.Count:L.T("БИБЛИОТЕКА · ")+DjDeck.Tracks.Count;
            libraryKeys.Show(1,DjDeck.Filter.Length>0);libraryKeys.Snap();
            if(DjDeck.Tracks.Count==0){Empty(libraryArea,1,L.T("Музыки нет: положите ogg, mp3 или wav в папку"));Empty(libraryArea,2,DjDeck.Folder);}
            else if(shown.Count==0)Empty(libraryArea,1,L.T("Ничего не нашлось"));
            for(int i=0;i<Rows&&libraryFrom+i<shown.Count;i++)
            {
                var t=shown[libraryFrom+i];int deck=DjDeck.Sides[0].Track==t?0:DjDeck.Sides[1].Track==t?1:-1;
                Row(libraryArea,i,t.Title+(t.Seconds>0?" · "+Clock(t.Seconds):""),deck>=0,deck,new (string,UnityAction)[]{("A",()=>DjDeck.Load(0,t)),("B",()=>DjDeck.Load(1,t)),(L.T("В очередь"),()=>DjDeck.Enqueue(t))});
            }
            if(libraryFrom+Rows<shown.Count||libraryFrom>0)libraryTitle.text+="  ("+(libraryFrom+1)+"–"+Mathf.Min(shown.Count,libraryFrom+Rows)+")";libraryKeys.Snap();
            AskFrame();queueKeys.Snap();
            if(queue.Count==0)Empty(queueArea,1.5f,DjDeck.Tracks.Count>0?L.T("Пусто: «В очередь» у трека в библиотеке"):L.T("Пусто"));
            for(int i=0;i<Rows&&queueFrom+i<queue.Count;i++)
            {
                int at=queueFrom+i;var t=queue[at];
                Row(queueArea,i,(at+1)+". "+t.Title+(t.Seconds>0?" · "+Clock(t.Seconds):""),at==0,-1,new (string,UnityAction)[]{(L.T("Выше"),()=>DjDeck.Move(at,-1)),(L.T("Ниже"),()=>DjDeck.Move(at,1)),(L.T("Убрать"),()=>DjDeck.Unqueue(at))});
            }
            Scroll(libraryTrack,libraryThumb,libraryFrom,shown.Count);Scroll(queueTrack,queueThumb,queueFrom,queue.Count);
            Wire();
        }
        /// A list's empty state: centred in its window, readable.
        void Empty(RectTransform area,float index,string text)
        {
            var row=new GameObject("DJ row",typeof(RectTransform));row.transform.SetParent(area,false);rows.Add(row);
            var rect=(RectTransform)row.transform;Place(rect,0,area.rect.height-(index+1)*RowH,area.rect.width,RowH);
            var label=Text("Text",8,RowH/2,area.rect.width-16,RowH-2,13.5f,new Color(.74f,.78f,.84f,1),TextAlignmentOptions.Midline,row.transform);label.text=text;
        }
        void Row(RectTransform area,int index,string text,bool marked,int deck,(string label,UnityAction action)[] buttons)
        {
            var row=new GameObject("DJ row",typeof(RectTransform));row.transform.SetParent(area,false);rows.Add(row);
            var rect=(RectTransform)row.transform;Place(rect,0,area.rect.height-(index+1)*RowH,area.rect.width,RowH);
            var shade=index%2==1?new Color(1,1,1,.035f):new Color(1,1,1,0);var back=Box("Row",0,0,area.rect.width,RowH,shade,row.transform);rowBacks.Add((back,rect,shade));
            if(deck>=0){bool live=DjMixer.Live!=null&&DjMixer.Live[deck].Playing&&DjDeck.Live==deck;Box("Deck mark",4,RowH/2-6.5f,16,13,live?Go:Amber,row.transform);var m=Text("Deck mark text",4,RowH/2,16,13,12,OnPlate,TextAlignmentOptions.Midline,row.transform);m.text=DjDeck.Name(deck);}
            float right=0;Strip strip=null;
            if(buttons!=null)
            {
                strip=Line((area==libraryArea?"library":"queue")+" row "+(index+1),area.rect.width-3,RowH/2,.52f,Strip.Align.Right,row.transform);strip.PlateHeight=15;strip.Gap=6;strip.Fixed=RowW;strip.Uniform=true;if(area==libraryArea&&buttons.Length==3)strip.Widths[2]=DeckW; // (2.30.1, owner) «В очередь» readable: the deck-action width
                foreach(var b in buttons)strip.Add(b.label,b.action);right=strip.Width+6;
            }
            float indent=area==libraryArea?24:6;var label=Text("Text",indent,RowH/2,area.rect.width-right-indent-4,RowH-2,14,marked?Amber:Ink,TextAlignmentOptions.MidlineLeft,row.transform);label.text=text;
            if(strip!=null){strip.Texts.Add(label);strip.Snap();}
        }
        void Wheel()
        {
            float wheel=Input.mouseScrollDelta.y;if(wheel==0)return;var canvas=layer.GetComponentInParent<Canvas>();var eye=canvas&&canvas.renderMode!=RenderMode.ScreenSpaceOverlay?canvas.worldCamera:null;
            int step=wheel>0?-1:1;
            if(libraryArea.rect.Contains(CabaretMenuPointer.Local(libraryArea)))libraryFrom+=step*2;
            else if(queueArea.rect.Contains(CabaretMenuPointer.Local(queueArea)))queueFrom+=step*2;
        }
        /// The menu's own selection frame (one for the whole menu, not the page's) is drawn round whatever the pointer is
        /// over, a slider included: off while the desk is up, given back when it closes.
        readonly List<Graphic> hiddenSelection=new List<Graphic>();float selectionAt;
        void HideSelection()
        {
            foreach(var box in FindObjectsOfType<MenuSelectionBox>())foreach(var g in box.GetComponentsInChildren<Graphic>(true))if(g.enabled){g.enabled=false;if(!hiddenSelection.Contains(g))hiddenSelection.Add(g);}
            // (2.30.1) The menu draws a second copy of that frame on top (it follows the active box's place and colour):
            // the blue box that stayed round the hovered slider. Off as well, given back with the rest.
            foreach(var top in FindObjectsOfType<MenuSelectionBoxTop>())foreach(var g in top.GetComponentsInChildren<Graphic>(true))if(g.enabled){g.enabled=false;if(!hiddenSelection.Contains(g))hiddenSelection.Add(g);}
        }
        void Wire()
        {
            page.WireVerticalNavigation();
            var box=page.GetComponentInChildren<MenuSelectionBox>(true);if(box)box.transform.SetAsLastSibling();
            // (2.30 d) Its blue frame is not drawn here: every plate lights itself under the pointer, and around a slider
            // the frame stood as a stray box.
            if(box)foreach(var g in box.GetComponentsInChildren<Graphic>(true))g.enabled=false;
            HideSelection();
        }

        // ---- every frame
        float listsAt,snapAt,built;bool labelsEven;
        void Update()
        {
            if(!popup||Current(MenuManager.instance)!=page)return;
            // Esc: the game's own pop-ups do not close by it; this one does (from the pause menu, back to it).
            // (2.30.2) The lights panel takes Esc first, and while it is open nothing under it moves.
            if(LightsKeys())return;
            if(Current(MenuManager.instance)==page&&!Typing&&SemiFunc.InputDown(InputKey.Back)){Close();return;}
            if(lightsOpen){LightsFrame();return;}
            var m=DjDeck.Mixer;
            foreach(var k in knobs)Drive(k);
            // The stock labels size themselves to their words (a long name shrinks): once they have, all six take the
            // smallest, so the two columns' rows share their baselines.
            if(!labelsEven&&Time.unscaledTime-built>.3f)
            {
                labelsEven=true;var names=knobs.Where(k=>k.S&&k.S.elementNameText).Select(k=>k.S.elementNameText).ToArray();
                foreach(var t in names)t.ForceMeshUpdate();float size=names.Length>0?names.Min(t=>t.fontSize):0;
                foreach(var t in names){t.enableAutoSizing=false;t.fontSize=size;}
            }
            var canvas=layer.GetComponentInParent<Canvas>();var eye=canvas&&canvas.renderMode!=RenderMode.ScreenSpaceOverlay?canvas.worldCamera:null;
            foreach(var v in decks)v.Seek.Frame(eye);
            // The mixer line's words change as it plays: their baseline is checked twice a second.
            if(Time.unscaledTime>=snapAt){snapAt=Time.unscaledTime+.5f;mixKeys.Snap();}
            Wheel();if(ask.Lapsed)AskFrame();
            if(Time.unscaledTime>=listsAt){listsAt=Time.unscaledTime+.25f;DjDeck.Scan();Lists();}
        }
        void LateUpdate()
        {
            if(!popup)return;var m=DjDeck.Mixer;bool desk=DjDeck.KeysActive;
            if(Time.unscaledTime>=selectionAt){selectionAt=Time.unscaledTime+.2f;HideSelection();}
            foreach(var k in knobs)Paint(k);
            foreach(var st in strips)st.Frame();foreach(var st in rowStrips)st.Frame();
            LightsFrame();
            // The row under the pointer is lit.
            foreach(var (rb,rr,rc) in rowBacks)if(rb)DeskKit.Tint(rb,DeskKit.Over(rr)?new Color(.55f,.68f,.9f,.13f):rc);
            for(int d=0;d<2;d++)
            {
                var v=decks[d];var deck=m[d];var side=DjDeck.Sides[d];
                string title=DjDeck.Name(d)+" · "+(side.Loading?L.T("загрузка: ")+side.Coming?.Title:side.Track!=null?side.Track.Title:side.Error??L.T("пусто"));
                Set(v.Title,title);v.Title.color=deck.Playing&&DjDeck.Live==d?Color.white:deck.Playing?Amber:Ink;
                bool live=deck.Playing&&DjDeck.Live==d;
                // The deck's state on a lit plate: in the hall green, playing in the headphones only gold, paused grey; none empty.
                string state=side.Loading?"…":deck.Playing?(live?L.T("В ЗАЛЕ"):L.T("ИГРАЕТ")):deck.Clip?L.T("ПАУЗА"):"";
                Set(v.State,state);v.State.color=live||deck.Playing?OnPlate:Ink;DeskKit.Show(v.Plate,state.Length>0);DeskKit.Tint(v.Plate,live?Go:deck.Playing?Amber:new Color(.26f,.29f,.35f,1));
                if(v.Seek.FillImage)DeskKit.Tint(v.Seek.FillImage,live?v.Seek.FillColour:Color.Lerp(v.Seek.FillColour,new Color(.42f,.44f,.50f,1),.55f));
                // (Elapsed, length and what is left are on the position slider.)
                Set(v.Time,deck.Clip?(deck.Clip.frequency/1000f).ToString("0.#")+L.T(" кГц · ")+(deck.Clip.channels>1?L.T("стерео"):L.T("моно"))+" · cue "+Clock((float)(deck.CuePoint/deck.Clip.frequency))+(side.Listen?L.T(" · в наушниках"):""):L.T("Загрузите трек: кнопка A или B у трека в библиотеке"));
                v.Keys.Say(0,deck.Playing?L.T("Пауза"):L.T("Пуск"));v.Keys.Say(2,side.Listen?L.T("Слушаю"):L.T("Слушать"));v.Keys.Show(3,deck.Clip&&!live);
                // The deck the hall hears: green; one playing only in the headphones: gold; the other: plain.
                DeskKit.Tint(v.Back,live?DeskKit.Faded(Go,.09f):DeskKit.Panel);DeskKit.Tint(v.Stripe,live?Go:deck.Playing?Amber:DeskKit.Line);
            }
            Now(m,desk);
            // The meter: decibels below full scale, -54 at the left end, 0 at the right.
            float level=m.OutPeak,db=level>1e-4f?20*Mathf.Log10(level):-80,now=Mathf.InverseLerp(-54,0,db);
            meterShown=Mathf.Max(now,meterShown-Time.unscaledDeltaTime*.8f);if(meterShown>=meterHeld||Time.unscaledTime-meterHeldAt>1.2f){meterHeld=meterShown;meterHeldAt=Time.unscaledTime;}
            ((RectTransform)meterFill.transform).sizeDelta=new Vector2(MeterW*meterShown,10);var peak=(RectTransform)meterPeak.transform;peak.anchoredPosition=new Vector2(meterX+MeterW*meterHeld-1,peak.anchoredPosition.y);
            meterColour.color=meterShown>.85f?new Color(1f,.28f,.2f):meterShown>.62f?new Color(1f,.8f,.25f):new Color(.35f,.9f,.45f);
            Set(meterValue,!desk?"—":db<-70?L.T("тишина"):Mathf.RoundToInt(db)+L.T(" дБ"));
            // The lamps: the limiter at work (its gain in dB), the mix over full scale before it caught it.
            bool limiting=desk&&m.Reduction<.97f,clipped=Time.unscaledTime-m.ClippedAt<1.5f;
            Set(limitText,limiting?L.T("Лимитер")+" "+(20*Mathf.Log10(Mathf.Max(m.Reduction,1e-4f))).ToString("F0"):L.T("Лимитер"));limitText.color=limiting?Amber:Dim;
            DeskKit.Tint(limitPlate,limiting?Amber:LampOff);
            Set(clip,clipped?L.T("ПИК"):"");DeskKit.Show(peakLabel,!clipped);DeskKit.Tint(clipPlate,clipped?Hot:LampOff);
            PaintChip(micChip,m.MicOn?L.T("вкл"):L.T("выкл"),m.MicOn);PaintChip(autoChip,DjDeck.AutoMix?L.T("вкл"):L.T("выкл"),DjDeck.AutoMix);
            // The voice's state beside the microphone, a lit badge: the DJ talking or a host talking (the music is down)
            // green; no microphone or muted grey; nothing to say: no badge.
            {float tx=Left+mixKeys.Width+8,tw=Mathf.Min(talk.text.Length>0?talk.GetPreferredValues(talk.text).x+16:0,bottom.Left-tx-10);var mr=talk.rectTransform;var pr=talkPlate.rectTransform;
             if(Mathf.Abs(mr.anchoredPosition.x-tx)>.5f||Mathf.Abs(mr.sizeDelta.x-tw)>.5f){mr.anchoredPosition=new Vector2(tx,mr.anchoredPosition.y);mr.sizeDelta=new Vector2(tw,mr.sizeDelta.y);pr.anchoredPosition=new Vector2(tx,pr.anchoredPosition.y);pr.sizeDelta=new Vector2(tw,pr.sizeDelta.y);}}
            // (2.30 c) A badge, short (the room between the toggles and the transport): lit green while a voice ducks the music;
            // a grey state is a plain word, no plate (it is not a button).
            bool hostTalks=m.HostDucking&&!m.Talking,lit=m.Talking||hostTalks;
            Set(talk,hostTalks?L.T("Ведущий говорит").ToUpperInvariant():!m.MicOn?"":!m.HasMicrophone?L.T("Микрофона нет"):!m.MicAllowed?L.T("микрофон заглушён"):m.Talking?L.T("Говорите").ToUpperInvariant():"");
            DeskKit.Show(talkPlate,lit&&talk.text.Length>0);DeskKit.Tint(talkPlate,Go);talk.color=lit?OnPlate:Dim;
            bottom.Say(1,(m[DjDeck.Live].Playing?L.T("Пауза"):L.T("Пуск"))+" "+DjDeck.Name(DjDeck.Live));
            queueKeys.Say(0,DjDeck.Shuffle?L.T("Вперемешку"):L.T("По порядку"));queueKeys.Say(1,DjDeck.Repeat==0?L.T("Повтор: нет"):DjDeck.Repeat==1?L.T("Повтор: трек"):L.T("Повтор: всё"));
        }
        /// The band across the top: the deck on air (the one the hall hears, or the one the crossfader leans to), its title
        /// and the time left in large type, a progress line, then what comes next, or why the hall hears nothing.
        void Now(DjMixer m,bool desk)
        {
            int live=DjDeck.Live;var deck=m[live];var side=DjDeck.Sides[live];bool playing=deck.Playing,heard=playing&&desk;
            string state=side.Loading?"…":playing?(heard?L.T("В ЗАЛЕ"):L.T("ИГРАЕТ")):deck.Clip?L.T("ПАУЗА"):"";
            Set(nowState,state);nowState.color=heard||playing?OnPlate:Ink;DeskKit.Show(nowPlate,state.Length>0);DeskKit.Tint(nowPlate,heard?Go:playing?Amber:new Color(.26f,.29f,.35f,1));
            Set(nowTitle,DjDeck.Name(live)+" · "+(side.Loading?L.T("загрузка: ")+side.Coming?.Title:side.Track!=null?side.Track.Title:side.Error??L.T("пусто")));nowTitle.color=playing?Color.white:Dim;
            bool clock=deck.Clip&&deck.Length>0;float at=clock?Mathf.Clamp01((float)(deck.Seconds/deck.Length)):0;
            Set(nowLeft,clock?"−"+Clock(deck.Length-(float)deck.Seconds):"");nowLeft.color=playing&&clock&&deck.Length-deck.Seconds<15?Hot:Amber;
            Set(nowGone,clock?Clock((float)deck.Seconds):"");Set(nowLength,clock?Clock(deck.Length):"");
            ((RectTransform)nowFill.transform).sizeDelta=new Vector2((NowLeftW-60-50)*at,6);DeskKit.Tint(nowFill,heard?Go:Amber);DeskKit.Tint(nowStripe,heard?Go:playing?Amber:Dim);
            string say=!StageRoles.Supported?L.T("Этот сервер не знает ролей"):(string)StageRoles.Mine?["role"]?["kind"]!="dj"?L.T("Пульт только для диджея"):!desk?(Pad.On?L.T("Вы не за пультом — зал не слышит. Закройте пульт и встаньте за него: ")+Pad.Name(PadKey.Role):L.T("Вы не за пультом — зал не слышит. Встаньте за пульт: F")):DjDeck.Status;
            bool warn=!desk||!StageRoles.Supported;
            string next=warn?"":DjDeck.NextLine()??"";if(!warn&&say.StartsWith(L.T("В эфире")))say="";
            Set(nowNext,say.Length>0&&next.Length>0?say+"  ·  "+next:say+next);nowNext.color=warn?Hot:new Color(.80f,.84f,.88f,1);
        }
        static void Set(TextMeshProUGUI t,string text){if(t&&t.text!=text)t.text=text;}
        void PaintChip(Strip.Chip c,string text,bool lit,bool shown=true)
        {
            if(c==null)return;DeskKit.Show(c.Back,shown);DeskKit.Show(c.Text,shown);if(!shown)return;
            Set(c.Text,text);DeskKit.Tint(c.Back,lit?Go:new Color(.24f,.27f,.33f,1));DeskKit.Tint(c.Text,lit?OnPlate:new Color(.82f,.85f,.89f,1));
        }
        void Labels(){bottom.Say(1,L.T("Пауза")+" A");queueKeys.Say(0,DjDeck.Shuffle?L.T("Вперемешку"):L.T("По порядку"));queueKeys.Say(1,L.T("Повтор: всё"));}
        void OnDestroy()
        {
            if(beneath)beneath.alpha=beneathAlpha;if(shown==this)shown=null;DjDeck.Save();
            foreach(var g in hiddenSelection)if(g)g.enabled=true;
            // Put behind the desk while the page was up (E), the DJ still faces where they came from: the desk faces the hall.
            // (On the Event Server the camera's aim is the player's facing, as a seat sets it.)
            if((bool?)StageRoles.Mine?["role"]?["at_desk"]==true&&CameraAim.Instance)CameraAim.Instance.SetPlayerAim(Quaternion.Euler(0,180,0),true);
        }

        /// How straight the page's lines are, measured on what is drawn, in pixels of a 1080-line screen: in each line of
        /// buttons the labels' baselines and the middles of their capitals, the buttons' own middles and the gaps between
        /// them; the line's own words against its buttons; the rows' buttons in columns; the slider rows of the two
        /// mixer columns. For the probe: "worst baseline 0.0 centre 0.3 ..." and the worst line of each.
        internal static string Alignment()
        {
            var d=shown;if(!d)return "closed";var canvas=d.layer.GetComponentInParent<Canvas>();var eye=canvas&&canvas.renderMode!=RenderMode.ScreenSpaceOverlay?canvas.worldCamera:null;float px=1080f/Screen.height;
            Vector2 P(Vector3 world)=>RectTransformUtility.WorldToScreenPoint(eye,world)*px;
            float Line(TextMeshProUGUI t){var i=t.textInfo;return i==null||i.lineCount==0?float.NaN:P(t.rectTransform.TransformPoint(new Vector3(0,i.lineInfo[0].baseline,0))).y;}
            // The middle of the capitals: half way between the baseline and the tops of the letters drawn.
            // (The letters' tops by their median: an accent, Ё, or a full stop does not move it.)
            float Middle(TextMeshProUGUI t){var i=t.textInfo;if(i==null||i.characterCount==0)return float.NaN;var tops=new List<float>();float base_=float.NaN;
                for(int k=0;k<i.characterCount;k++){var c=i.characterInfo[k];if(!c.isVisible)continue;tops.Add(P(t.rectTransform.TransformPoint(new Vector3(0,c.topLeft.y,0))).y);if(float.IsNaN(base_))base_=P(t.rectTransform.TransformPoint(new Vector3(0,c.baseLine,0))).y;}
                if(tops.Count==0)return float.NaN;tops.Sort();return (tops[tops.Count/2]+base_)/2;}
            float Spread(IEnumerable<float> v){var a=v.Where(x=>!float.IsNaN(x)).ToArray();return a.Length<2?0:a.Max()-a.Min();}
            var worst=new Dictionary<string,(float value,string line)>();void Note(string what,float value,string line){if(!worst.TryGetValue(what,out var w)||value>w.value)worst[what]=(value,line);}
            var columns=new Dictionary<string,List<float>>();int lines=0;
            foreach(var st in d.strips.Concat(d.rowStrips))
            {
                var bs=st.Buttons.Where(b=>b&&b.isActiveAndEnabled).OrderBy(b=>b.transform.position.x).ToArray();if(bs.Length==0)continue;lines++;
                foreach(var b in bs)Strip.Label(b).ForceMeshUpdate();
                var labels=bs.Select(Strip.Label).ToArray();var baselines=labels.Select(Line).ToArray();
                Note("baseline",Spread(baselines),st.Name);Note("centre",Spread(bs.Where(b=>!st.Shrunk.Contains(b)).Select(b=>Middle(Strip.Label(b)))),st.Name);
                // (2.30) What is seen of a button is its plate: its edges, not the bare word's box.
                var rects=bs.Select(b=>{var c=new Vector3[4];var edge=b.transform.Find("Plate edge") as RectTransform;(edge?edge:(RectTransform)b.transform).GetWorldCorners(c);return (a:P(c[0]),b:P(c[2]));}).ToArray();
                Note("rect",Spread(rects.Select(r=>(r.a.y+r.b.y)/2)),st.Name);
                if(rects.Length>2)Note("gap",Spread(Enumerable.Range(1,rects.Length-1).Select(k=>rects[k].a.x-rects[k-1].b.x)),st.Name);
                foreach(var t in st.Texts.Where(t=>t&&t.isActiveAndEnabled&&t.text.Length>0)){t.ForceMeshUpdate();Note("text",Mathf.Abs(Line(t)-baselines[0]),st.Name+" «"+t.name+"»");}
                if(st.Name.Contains(" row ")){string area=st.Name.Substring(0,st.Name.IndexOf(" row "));for(int k=0;k<rects.Length;k++){string key=area+" column "+k;if(!columns.ContainsKey(key))columns[key]=new List<float>();columns[key].Add(rects[k].a.x);}}
            }
            foreach(var c in columns)Note("column",Spread(c.Value),c.Key);
            // The mixer's slider rows: left and right on one line, the rows evenly apart.
            var rows=d.knobs.Where(k=>k.S&&k.S.elementNameText&&!k.S.name.StartsWith("DJ slider "+L.T("Наушники "))).Select(k=>{k.S.elementNameText.ForceMeshUpdate();return Line(k.S.elementNameText);}).OrderByDescending(y=>y).ToArray();
            var pairs=new List<float>();for(int k=0;k+1<rows.Length;k+=2){Note("baseline",Mathf.Abs(rows[k]-rows[k+1]),"mixer sliders row "+(k/2+1));pairs.Add((rows[k]+rows[k+1])/2);}
            if(pairs.Count>2)Note("gap",Spread(Enumerable.Range(1,pairs.Count-1).Select(k=>pairs[k-1]-pairs[k])),"mixer sliders");
            return "lines "+lines+" | "+string.Join(" | ",new[]{"baseline","centre","rect","gap","text","column"}.Where(worst.ContainsKey).Select(k=>k+" "+worst[k].value.ToString("F2")+" px ("+worst[k].line+")"));
        }

        /// What the page shows, in words, for the probe (positions in menu units, and anything that overlaps).
        internal static string Describe()
        {
            var d=shown;if(!d)return "closed";
            var texts=d.layer.GetComponentsInChildren<TextMeshProUGUI>().Where(t=>t.isActiveAndEnabled&&t.text.Length>0).ToArray();
            var buttons=d.layer.GetComponentsInChildren<MenuButton>().Where(b=>b.isActiveAndEnabled).ToArray();
            Rect Of(RectTransform r){var c=new Vector3[4];r.GetWorldCorners(c);var a=d.layer.InverseTransformPoint(c[0]);var b=d.layer.InverseTransformPoint(c[2]);return Rect.MinMaxRect(a.x,a.y,b.x,b.y);}
            var boxes=buttons.Select(b=>(name:"button "+b.buttonTextString,rect:Of((RectTransform)b.transform))).ToList();
            int overlaps=0;var said=new List<string>();
            for(int i=0;i<boxes.Count;i++)for(int j=i+1;j<boxes.Count;j++){var a=boxes[i].rect;var b=boxes[j].rect;var o=Rect.MinMaxRect(Mathf.Max(a.xMin,b.xMin),Mathf.Max(a.yMin,b.yMin),Mathf.Min(a.xMax,b.xMax),Mathf.Min(a.yMax,b.yMax));
                if(o.width>1&&o.height>1){overlaps++;if(said.Count<4)said.Add(boxes[i].name+"×"+boxes[j].name);}}
            return "texts "+texts.Length+" buttons "+buttons.Length+" sliders "+d.knobs.Count(k=>k.S)+" seekbars "+d.decks.Count(v=>v?.Seek!=null)+" overlaps "+overlaps+(said.Count>0?" ("+string.Join(", ",said)+")":"")+" | "+LastLayout+" | plates "+d.strips.Concat(d.rowStrips).Sum(st=>st.Plates.Count);
        }
    }
}
