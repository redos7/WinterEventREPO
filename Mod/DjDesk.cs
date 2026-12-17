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
        const float W=700,H=396,Col=320,Gap=20,RowH=18f,Left=-W/2+20,Right=Gap/2;const int Rows=5;
        // From the top: the header, what plays now, the transport, the decks, the mixer, the lists.
        const float NowTop=H/2-40,NowH=56,TransportY=NowTop-NowH-14,DeckTop=TransportY-22,MixTop=DeckTop-99,ListTop=MixTop-56;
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
            // Back (the page's own button) at the top right; the live transport under what plays now: the microphone at
            // the left, previous / play-pause of the deck on air / next / automix in the middle, stop alone at the right.
            template.resizeButton=true;template.transform.SetParent(layer,false);
            back=Line("back",W/2-20,H/2-26,.66f,Strip.Align.Right);back.Use(template,L.T("Назад"),Close);
            mixKeys=Line("mixer",Left,TransportY,.66f,Strip.Align.Left);mixKeys.Add("",()=>DjDeck.MicToggle());mixKeys.Hint(0,"M");
            talk=Text("Talk",Left+100,TransportY,130,12,10,Go,TextAlignmentOptions.MidlineLeft);mixKeys.Texts.Add(talk);
            bottom=Line("bottom",12,TransportY,.66f,Strip.Align.Centre);
            bottom.Add(L.T("Пред."),()=>DjDeck.Prev());bottom.Add("",()=>DjDeck.Toggle(DjDeck.Live));bottom.Add(L.T("Далее"),()=>DjDeck.Next());bottom.Add("",()=>{DjDeck.AutoMix=!DjDeck.AutoMix;DjDeck.Changed();});
            bottom.Hint(1,L.T("Пробел"));bottom.Hint(2,"N");
            stop=Line("stop",W/2-20,TransportY,.66f,Strip.Align.Right);DeskKit.Colour(stop.Add(L.T("Стоп"),()=>DjDeck.Stop(L.T("Музыка остановлена"))),Hot);
            Labels();
            Wire();built=Time.unscaledTime;
        }
        TextMeshProUGUI Text(string name,float x,float y,float width,float height,float size,Color colour,TextAlignmentOptions align,Transform parent=null)
        {
            // Middle by the font's line, not the letters' shapes: a line's baseline must not move with what it says.
            align=align==TextAlignmentOptions.MidlineLeft?TextAlignmentOptions.Left:align==TextAlignmentOptions.MidlineRight?TextAlignmentOptions.Right:align==TextAlignmentOptions.Midline?TextAlignmentOptions.Center:align;
            var t=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();t.transform.SetParent(parent?parent:layer,false);
            t.font=font;t.fontSize=size;t.color=colour;t.raycastTarget=false;t.richText=false;t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Ellipsis;t.alignment=align;t.margin=Vector4.zero;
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

        // A row of stock buttons, laid left to right from a point, right to left, or centred, at one scale.
        sealed class Strip
        {
            internal enum Align{Left,Right,Centre}
            readonly DjDesk desk;readonly float x,y,scale;readonly Align align;readonly Transform parent;
            internal readonly List<MenuButton> Buttons=new List<MenuButton>();
            /// The line's own words (a row's title, a header): set on the buttons' baseline.
            internal readonly List<TextMeshProUGUI> Texts=new List<TextMeshProUGUI>();
            internal readonly string Name;
            internal float Width{get;private set;}
            /// A key's name, small under its button (the key does the same as the press).
            readonly List<(MenuButton button,TextMeshProUGUI text)> hints=new List<(MenuButton,TextMeshProUGUI)>();
            internal void Hint(int i,string key){var t=desk.Text("Key "+key,0,0,60,10,9.5f,DeskKit.Dim,TextAlignmentOptions.Center,parent);t.text=key;hints.Add((Buttons[i],t));Lay();}
            internal Strip(DjDesk desk,string name,float x,float y,float scale,Align align,Transform parent=null){this.desk=desk;Name=name;this.x=x;this.y=y;this.scale=scale;this.align=align;this.parent=parent?parent:desk.layer;}
            internal MenuButton Add(string label,UnityAction action){var b=Instantiate(desk.template,parent,false);b.name="DJ "+label;return Use(b,label,action);}
            internal MenuButton Use(MenuButton b,string label,UnityAction action)
            {
                b.maxWidth=float.PositiveInfinity;CabaretPauseMenu.SetAction(b,label,action);b.transform.localScale=Vector3.one*scale;Buttons.Add(b);Lay();return b;
            }
            /// A new label for one of them (the row is laid again only when it changed).
            internal void Say(int i,string label){var b=Buttons[i];if(b.buttonTextString==label)return;b.buttonTextString=label;b.GetComponentInChildren<TextMeshProUGUI>(true).text=label;Lay();}
            internal void Show(int i,bool on){var b=Buttons[i];if(b.gameObject.activeSelf==on)return;b.gameObject.SetActive(on);var e=b.GetComponent<MenuSelectableElement>();if(e)e.interactable=on;Lay();}
            internal void Lay()
            {
                const float gap=10;var shown=Buttons.Where(b=>b.gameObject.activeSelf).ToArray();
                var widths=shown.Select(b=>CabaretPauseMenu.Fit(b,desk.type)*scale).ToArray();Width=widths.Sum()+gap*scale*Math.Max(0,shown.Length-1);
                float at=align==Align.Left?x:align==Align.Right?x-Width:x-Width/2;
                for(int i=0;i<shown.Length;i++)
                {
                    var r=(RectTransform)shown[i].transform;
                    CabaretPauseMenu.Pin(r,new Vector3(at+r.pivot.x*widths[i],y+(r.pivot.y-.5f)*r.sizeDelta.y*scale,0));
                    at+=widths[i]+gap*scale;
                }
                Snap();
            }
            /// One baseline for the line: each label's own (a word whose letters come from another font sits otherwise
            /// higher or lower: CUE among Cyrillic words), measured from the made text and the button moved by the difference.
            internal void Snap()
            {
                float target=float.NaN;
                foreach(var b in Buttons.Where(b=>b.gameObject.activeSelf))
                {
                    float line=desk.Baseline(Label(b));if(float.IsNaN(line))continue;if(float.IsNaN(target)){target=line;continue;}
                    var r=(RectTransform)b.transform;if(Mathf.Abs(target-line)>.01f)CabaretPauseMenu.Pin(r,r.localPosition+Vector3.up*(target-line));
                }
                if(float.IsNaN(target))return;
                foreach(var t in Texts){if(!t||!t.isActiveAndEnabled)continue;float line=desk.Baseline(t);if(!float.IsNaN(line)&&Mathf.Abs(target-line)>.01f)t.rectTransform.anchoredPosition+=Vector2.up*(target-line);}
            }
            internal static TextMeshProUGUI Label(MenuButton b)=>b.GetComponentInChildren<TextMeshProUGUI>(true);
            /// The keys' names under their buttons, in the middle of each label as drawn (every frame: the stock button
            /// sizes itself to its words in its own Update, after the line was laid). Returns the worst miss, in menu units.
            internal float PlaceHints()
            {
                float worst=0;var c=new Vector3[4];
                foreach(var h in hints)
                {
                    bool on=h.button.gameObject.activeInHierarchy;DeskKit.Show(h.text,on);if(!on)continue;
                    var label=Label(h.button);if(!label||label.textInfo==null||label.textInfo.characterCount==0)continue;var bounds=label.textBounds;
                    ((RectTransform)h.button.transform).GetWorldCorners(c);
                    float mid=desk.layer.InverseTransformPoint(label.rectTransform.TransformPoint(bounds.center)).x,bottom=desk.layer.InverseTransformPoint(c[0]).y;
                    var r=h.text.rectTransform;var want=new Vector2(mid-30,bottom-2-16);if((r.anchoredPosition-want).sqrMagnitude>.04f)Place(r,want.x,want.y,60,22);
                    float rectMid=(desk.layer.InverseTransformPoint(c[0]).x+desk.layer.InverseTransformPoint(c[2]).x)/2;
                    worst=Mathf.Max(worst,Mathf.Max(Mathf.Abs(desk.layer.InverseTransformPoint(r.TransformPoint(r.rect.center)).x-mid),Mathf.Abs(rectMid-mid)));
                }
                return worst;
            }
        }
        /// A text's first baseline in the desk's layer (its mesh made now).
        float Baseline(TextMeshProUGUI t)
        {
            if(!t||string.IsNullOrEmpty(t.text))return float.NaN;t.ForceMeshUpdate();var info=t.textInfo;if(info==null||info.lineCount==0||info.characterCount==0)return float.NaN;
            return layer.InverseTransformPoint(t.rectTransform.TransformPoint(new Vector3(0,info.lineInfo[0].baseline,0))).y;
        }
        readonly List<Strip> strips=new List<Strip>(),rowStrips=new List<Strip>();
        Strip Line(string name,float x,float y,float scale,Strip.Align align,Transform parent=null){var st=new Strip(this,name,x,y,scale,align,parent);(parent?rowStrips:strips).Add(st);return st;}
        Strip bottom,back,stop;

        // ---- the settings' slider, made the desk's: no game setting behind it, the desk reads and sets it
        sealed class Knob
        {
            internal MenuSlider S;internal int Steps,Written=int.MinValue;internal float Hold;internal Func<float> Get;internal Action<float> Set;internal Func<string> Name,Shows;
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
        Knob Slider(string name,float x,float y,float width,float tall,int steps,Func<float> get,Action<float> set,Func<string> shows,Func<string> label=null)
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
            var r=(RectTransform)go.transform;float k=Mathf.Min(width/Mathf.Max(1,r.rect.width),tall/Mathf.Max(1,r.rect.height));r.localScale=Vector3.one*k;
            CabaretPauseMenu.Pin(r,new Vector3(x+r.pivot.x*r.rect.width*k,y+(r.pivot.y-.5f)*r.rect.height*k,0));
            if(s.elementNameText){s.elementNameText.richText=false;s.elementNameText.text=name;}
            // The stock labels are centred by their letters' shapes: two rows' words would then sit on two baselines.
            foreach(var t in new[]{s.elementNameText,s.segmentText,s.segmentMaskText})if(t)t.verticalAlignment=VerticalAlignmentOptions.Middle;
            var knob=new Knob{S=s,Steps=steps,Get=get,Set=set,Shows=shows,Name=label??(()=>name)};knobs.Add(knob);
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
            if(s.segmentText&&s.segmentText.text!=value)s.segmentText.text=value;
            // (The copy drawn over the bar's filled part follows the text only in the slider's next frame.)
            if(s.segmentMaskText&&s.segmentMaskText.text!=value)s.segmentMaskText.text=value;
            if(s.elementNameText&&s.elementNameText.text!=name)s.elementNameText.text=name;
        }

        // ---- the decks
        // ---- what the hall hears now: the deck on air, its title, the time left and a progress line; what comes next
        // (or why the hall hears nothing); the level going out with its peak.
        Image nowStripe,nowFill;TextMeshProUGUI nowState,nowTitle,nowLeft,nowNext,outLabel;float meterX;
        const float NowW=W-40,MeterW=110,MeterValueW=100;
        void BuildNow()
        {
            float x=Left,line1=NowTop-14,line2=NowTop-43;
            Box("Now",x,NowTop-NowH,NowW,NowH,DeskKit.PanelHi);nowStripe=Box("Now stripe",x,NowTop-NowH,4,NowH,Dim);
            nowState=Text("Now state",x+12,line1,74,16,11,Dim,TextAlignmentOptions.MidlineLeft);
            nowTitle=Text("Now title",x+88,line1,NowW-88-118,20,17,Ink,TextAlignmentOptions.MidlineLeft);
            nowLeft=Text("Now left",x+NowW-118,line1,110,20,17,Amber,TextAlignmentOptions.MidlineRight);
            Box("Now track",x+12,NowTop-30,NowW-24,3,DeskKit.Line);nowFill=Box("Now fill",x+12,NowTop-30,0,3,Amber);
            meterX=x+NowW-8-MeterValueW-MeterW;
            nowNext=Text("Now next",x+12,line2,meterX-56-(x+12)-8,13,11,Dim,TextAlignmentOptions.MidlineLeft);
            // What goes out, as the hall gets it (after the limiter): the level, its peak, and when the mix went over
            // full scale before the limiter caught it (the label turns into the peak lamp).
            outLabel=Text("Out",meterX-56,line2,50,12,10,Amber,TextAlignmentOptions.MidlineRight);outLabel.text=L.T("В ЗАЛ");
            clip=Text("Clip",meterX-56,line2,50,12,10,Hot,TextAlignmentOptions.MidlineRight);
            Box("Meter track",meterX,line2-4,MeterW,8,new Color(.16f,.16f,.18f,1));
            Box("Meter loud",meterX+MeterW*.85f,line2-4,MeterW*.15f,8,new Color(.35f,.1f,.08f,1));
            meterFill=Box("Meter fill",meterX,line2-4,0,8,Go);meterColour=meterFill;meterPeak=Box("Meter peak",meterX,line2-6,2,12,new Color(1f,.95f,.8f,1));
            meterValue=Text("Meter value",meterX+MeterW+6,line2,MeterValueW-6,12,10,Ink,TextAlignmentOptions.MidlineLeft);
        }

        sealed class DeckView{internal TextMeshProUGUI Title,Time,State;internal SeekBar Seek;internal Strip Keys;internal Image Back,Stripe;}
        readonly DeckView[] decks=new DeckView[2];
        void BuildDeck(int d)
        {
            float x=d==0?Left:Right,top=DeckTop;var v=decks[d]=new DeckView();
            v.Back=Box("Deck "+DjDeck.Name(d),x-6,top-84,Col+12,86,DeskKit.Panel);v.Stripe=Box("Deck stripe "+DjDeck.Name(d),x-6,top-84,3,86,DeskKit.Line);
            v.Title=Text("Title",x+2,top-8,Col-72,16,13,Ink,TextAlignmentOptions.MidlineLeft);
            v.State=Text("State",x+Col-70,top-8,70,16,10,Dim,TextAlignmentOptions.MidlineRight);
            v.Time=Text("Time",x+2,top-21,Col,12,9.5f,Dim,TextAlignmentOptions.MidlineLeft);
            // The position: the deck's whole width, the stock slider's own track and fill.
            v.Seek=new SeekBar(this,d,x,top-36,Col,16);
            v.Keys=Line("deck "+DjDeck.Name(d),x,top-55,.58f,Strip.Align.Left);
            v.Keys.Add(L.T("Пуск"),()=>DjDeck.Toggle(d));v.Keys.Add("CUE",()=>DjDeck.Cue(d));v.Keys.Add(L.T("Слушать"),()=>DjDeck.Listen(d));v.Keys.Add(L.T("Свести сюда"),()=>DjDeck.MixTo(d));
            Slider(L.T("Наушники ")+DjDeck.Name(d),x,top-73,Col,13,100,()=>DjDeck.Sides[d].Headphones,f=>{DjDeck.Sides[d].Headphones=f;DjDeck.Changed();},()=>Mathf.RoundToInt(DjDeck.Sides[d].Headphones*100)+"%");
        }
        static string Clock(float seconds){int s=Mathf.Max(0,Mathf.RoundToInt(seconds));return s/60+":"+(s%60).ToString("00");}

        // A deck's position over its whole width, in the stock slider's own dress (its track's and fill's sprite and
        // colour, its pointer), the time over it light on the track and dark on the fill as the slider writes its
        // value. Pressed and dragged with the mouse, with the menu's own hover, click and tick.
        internal sealed class SeekBar
        {
            readonly DjDesk desk;readonly int deck;internal RectTransform Area;readonly RectTransform fillMask,pointer;readonly TextMeshProUGUI[] times=new TextMeshProUGUI[4];
            bool dragging,hovering;float lastSet=-1,lastTick;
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
                Place(Piece("Fill",fillMask,Look(stock?stock.settingsBar:null),new Color(1f,.58f,.12f,1)).rectTransform,0,0,width,height);
                for(int i=0;i<4;i++)
                {
                    bool onFill=i>=2,right=i%2==1;
                    times[i]=desk.Text(right?"Left":"Elapsed",right?width/2:6,height/2,width/2-6,height-2,12,onFill?OnFill:Ink,right?TextAlignmentOptions.Right:TextAlignmentOptions.Left,onFill?fillMask:Area);
                }
                pointer=Piece("Pointer",Area,Look(stock?stock.barPointer:null),Color.white).rectTransform;Place(pointer,0,-2,2,height+4);pointer.gameObject.SetActive(false);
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
                    float f=Mathf.Clamp01((local.x-Area.rect.xMin)/width);pointer.gameObject.SetActive(true);pointer.anchoredPosition=new Vector2(f*width-1,-2);if(dragging){Set(f);at=f;}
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
            Box("Split",Left,top+9,NowW,1,DeskKit.Line);
            music=Slider(L.T("Музыка"),left,top,Col,16,100,()=>DjDeck.Mixer.MusicLevel,f=>{DjDeck.Mixer.MusicLevel=f;DjDeck.Changed();},()=>Db(DjMixer.MusicGain(DjDeck.Mixer.MusicLevel)));
            mic=Slider(L.T("Микрофон"),left,top-17,Col,16,100,()=>DjDeck.Mixer.MicLevel,f=>{DjDeck.Mixer.MicLevel=f;DjDeck.Changed();},()=>Db(DjMixer.MicGain(DjDeck.Mixer.MicLevel)));
            duck=Slider(L.T("Музыка под голоса"),left,top-34,Col,16,24,()=>DjDeck.Mixer.DuckDb/24f,f=>{DjDeck.Mixer.DuckDb=Mathf.Round(f*24);DjDeck.Changed();},()=>DjDeck.Mixer.DuckDb<.5f?L.T("не тише"):"−"+DjDeck.Mixer.DuckDb.ToString("F0")+L.T(" дБ"));
            fader=Slider(L.T("Кроссфейдер"),right,top,Col,16,100,()=>DjDeck.Mixer.Fader,f=>DjDeck.SetFader(f),()=>{int b=Mathf.RoundToInt(DjDeck.Mixer.Fader*100);return b==0?"A":b==100?"B":"A"+(100-b)+" B"+b;});
            fade=Slider(L.T("Сведение"),right,top-17,Col,16,20,()=>DjDeck.FadeSeconds/20f,f=>{DjDeck.FadeSeconds=Mathf.Round(f*20);DjDeck.Changed();},()=>DjDeck.FadeSeconds<.5f?L.T("сразу"):DjDeck.FadeSeconds.ToString("F0")+L.T(" с"));
            monitor=Slider(L.T("Наушники"),right,top-34,Col,16,100,()=>DjDeck.Monitor,f=>{DjDeck.Monitor=f;DjDeck.Changed();},()=>Mathf.RoundToInt(DjDeck.Monitor*100)+"%");
            Box("Split",Left,top-45,NowW,1,DeskKit.Line);
        }
        static string Db(float gain)=>gain<1e-4f?L.T("выкл"):(20*Mathf.Log10(gain)>=0?"+":"−")+Mathf.Abs(20*Mathf.Log10(gain)).ToString("F0")+L.T(" дБ");

        // ---- the library and the queue: a window of rows each, the wheel moves it
        TextMeshProUGUI libraryTitle,queueTitle;Strip libraryKeys,queueKeys;RectTransform libraryArea,queueArea;int libraryFrom,queueFrom;
        readonly List<GameObject> rows=new List<GameObject>();string listSignature;
        void BuildLists()
        {
            float left=Left,right=Right,top=ListTop;
            libraryTitle=Text("Library",left,top,150,13,12,Amber,TextAlignmentOptions.MidlineLeft);
            libraryKeys=Line("library header",left+Col,top,.54f,Strip.Align.Right);libraryKeys.Texts.Add(libraryTitle);
            libraryKeys.Add(L.T("Поиск"),Search);libraryKeys.Add(L.T("Сброс"),()=>{DjDeck.Filter="";libraryFrom=0;});libraryKeys.Add(L.T("Обновить"),()=>DjDeck.Scan(true));libraryKeys.Add(L.T("Папка"),DjDeck.OpenFolder);
            queueTitle=Text("Queue",right,top,120,13,12,Amber,TextAlignmentOptions.MidlineLeft);
            queueKeys=Line("queue header",right+Col,top,.54f,Strip.Align.Right);queueKeys.Texts.Add(queueTitle);
            queueKeys.Add("",()=>{DjDeck.Shuffle=!DjDeck.Shuffle;DjDeck.Changed();});queueKeys.Add("",()=>{DjDeck.Repeat=(DjDeck.Repeat+1)%3;DjDeck.Changed();});queueKeys.Add(L.T("Очистить"),DjDeck.ClearQueue);
            libraryArea=Area("Library rows",left,top-10,Col);queueArea=Area("Queue rows",right,top-10,Col);
        }
        RectTransform Area(string name,float x,float top,float width)
        {
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(layer,false);Place(r,x,top-Rows*RowH,width,Rows*RowH);
            Box("Shade",0,0,width,Rows*RowH,DeskKit.Panel,r);return r;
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
                +"|"+DjDeck.Sides[0].Track?.Path+"|"+DjDeck.Sides[1].Track?.Path;
            if(now==listSignature)return;listSignature=now;
            foreach(var row in rows)if(row){row.SetActive(false);Destroy(row);}rows.Clear();rowStrips.Clear();
            libraryTitle.text=DjDeck.Filter.Length>0?L.T("ПОИСК «")+DjDeck.Filter+L.Close+" · "+shown.Count+L.T(" из ")+DjDeck.Tracks.Count:L.T("БИБЛИОТЕКА · ")+DjDeck.Tracks.Count;
            libraryKeys.Show(1,DjDeck.Filter.Length>0);libraryKeys.Snap();
            if(DjDeck.Tracks.Count==0){Row(libraryArea,0,L.T("Музыки нет: положите ogg, mp3 или wav в папку"),null);Row(libraryArea,1,DjDeck.Folder,null);}
            else if(shown.Count==0)Row(libraryArea,0,L.T("Ничего не нашлось"),null);
            for(int i=0;i<Rows&&libraryFrom+i<shown.Count;i++)
            {
                var t=shown[libraryFrom+i];string on=DjDeck.Sides[0].Track==t?" [A]":DjDeck.Sides[1].Track==t?" [B]":"";
                Row(libraryArea,i,t.Title+(t.Seconds>0?" · "+Clock(t.Seconds):"")+on,on.Length>0,new (string,UnityAction)[]{("A",()=>DjDeck.Load(0,t)),("B",()=>DjDeck.Load(1,t)),(L.T("В очередь"),()=>DjDeck.Enqueue(t))});
            }
            if(libraryFrom+Rows<shown.Count||libraryFrom>0)libraryTitle.text+="  ("+(libraryFrom+1)+"–"+Mathf.Min(shown.Count,libraryFrom+Rows)+")";libraryKeys.Snap();
            queueTitle.text=L.T("ОЧЕРЕДЬ · ")+queue.Count;queueKeys.Snap();
            if(queue.Count==0)Row(queueArea,0,DjDeck.Tracks.Count>0?L.T("Пусто: «В очередь» у трека в библиотеке"):L.T("Пусто"),null);
            for(int i=0;i<Rows&&queueFrom+i<queue.Count;i++)
            {
                int at=queueFrom+i;var t=queue[at];
                Row(queueArea,i,(at+1)+". "+t.Title+(t.Seconds>0?" · "+Clock(t.Seconds):""),at==0,new (string,UnityAction)[]{(L.T("Выше"),()=>DjDeck.Move(at,-1)),(L.T("Ниже"),()=>DjDeck.Move(at,1)),(L.T("Убрать"),()=>DjDeck.Unqueue(at))});
            }
            Wire();
        }
        void Row(RectTransform area,int index,string text,(string label,UnityAction action)[] buttons)=>Row(area,index,text,false,buttons);
        void Row(RectTransform area,int index,string text,bool marked,(string label,UnityAction action)[] buttons)
        {
            var row=new GameObject("DJ row",typeof(RectTransform));row.transform.SetParent(area,false);rows.Add(row);
            var rect=(RectTransform)row.transform;Place(rect,0,area.rect.height-(index+1)*RowH,area.rect.width,RowH);
            float right=0;Strip strip=null;
            if(buttons!=null)
            {
                strip=Line((area==libraryArea?"library":"queue")+" row "+(index+1),area.rect.width,RowH/2,.5f,Strip.Align.Right,row.transform);
                foreach(var b in buttons)strip.Add(b.label,b.action);right=strip.Width+6;
            }
            var label=Text("Text",4,RowH/2,area.rect.width-right-6,RowH-2,12,marked?Amber:Ink,TextAlignmentOptions.MidlineLeft,row.transform);label.text=text;
            if(strip!=null){strip.Texts.Add(label);strip.Snap();}
        }
        void Wheel()
        {
            float wheel=Input.mouseScrollDelta.y;if(wheel==0)return;var canvas=layer.GetComponentInParent<Canvas>();var eye=canvas&&canvas.renderMode!=RenderMode.ScreenSpaceOverlay?canvas.worldCamera:null;
            int step=wheel>0?-1:1;
            if(libraryArea.rect.Contains(CabaretMenuPointer.Local(libraryArea)))libraryFrom+=step*2;
            else if(queueArea.rect.Contains(CabaretMenuPointer.Local(queueArea)))queueFrom+=step*2;
        }
        void Wire()
        {
            page.WireVerticalNavigation();
            var box=page.GetComponentInChildren<MenuSelectionBox>(true);if(box)box.transform.SetAsLastSibling();
        }

        // ---- every frame
        float listsAt,snapAt,built;bool labelsEven;
        void Update()
        {
            if(!popup||Current(MenuManager.instance)!=page)return;
            // Esc: the game's own pop-ups do not close by it; this one does (from the pause menu, back to it).
            if(Current(MenuManager.instance)==page&&!Typing&&SemiFunc.InputDown(InputKey.Back)){Close();return;}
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
            Wheel();
            if(Time.unscaledTime>=listsAt){listsAt=Time.unscaledTime+.25f;DjDeck.Scan();Lists();}
        }
        void LateUpdate()
        {
            if(!popup)return;var m=DjDeck.Mixer;bool desk=DjDeck.KeysActive;
            foreach(var k in knobs)Paint(k);
            HintMiss=Mathf.Max(mixKeys.PlaceHints(),bottom.PlaceHints());
            for(int d=0;d<2;d++)
            {
                var v=decks[d];var deck=m[d];var side=DjDeck.Sides[d];
                string title=DjDeck.Name(d)+" · "+(side.Loading?L.T("загрузка: ")+side.Coming?.Title:side.Track!=null?side.Track.Title:side.Error??L.T("пусто"));
                Set(v.Title,title);v.Title.color=deck.Playing?Amber:Ink;
                bool live=deck.Playing&&DjDeck.Live==d;
                Set(v.State,side.Loading?"…":deck.Playing?(live?L.T("В ЗАЛЕ"):L.T("ИГРАЕТ")):deck.Clip?L.T("ПАУЗА"):"");v.State.color=live?Go:deck.Playing?Amber:Dim;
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
            ((RectTransform)meterFill.transform).sizeDelta=new Vector2(MeterW*meterShown,8);var peak=(RectTransform)meterPeak.transform;peak.anchoredPosition=new Vector2(meterX+MeterW*meterHeld-1,peak.anchoredPosition.y);
            meterColour.color=meterShown>.85f?new Color(1f,.28f,.2f):meterShown>.62f?new Color(1f,.8f,.25f):new Color(.35f,.9f,.45f);
            Set(meterValue,!desk?L.T("не за пультом"):db<-70?L.T("тишина"):Mathf.RoundToInt(db)+L.T(" дБ")+(m.Reduction<.97f?L.T(" · лимитер ")+(20*Mathf.Log10(Mathf.Max(m.Reduction,1e-4f))).ToString("F0"):""));meterValue.color=m.Reduction<.97f?Amber:Ink;
            Set(clip,Time.unscaledTime-m.ClippedAt<1.5f?L.T("ПИК"):"");DeskKit.Show(outLabel,clip.text.Length==0);
            mixKeys.Say(0,m.MicOn?L.T("Микрофон: вкл"):L.T("Микрофон: выкл"));
            {var mr=talk.rectTransform;float tx=Left+mixKeys.Width+8;if(Mathf.Abs(mr.anchoredPosition.x-tx)>.5f)mr.anchoredPosition=new Vector2(tx,mr.anchoredPosition.y);}
            Set(talk,m.HostDucking&&!m.Talking?L.T("ВЕДУЩИЙ ГОВОРИТ · музыка тише"):!m.MicOn?"":!m.HasMicrophone?L.T("микрофона нет"):!m.MicAllowed?L.T("микрофон заглушён"):m.Talking?L.T("ГОВОРИТЕ · музыка тише"):"");talk.color=m.Talking||m.HostDucking?Go:Dim;
            bottom.Say(3,DjDeck.AutoMix?L.T("Автомикс: да"):L.T("Автомикс: нет"));bottom.Say(1,(m[DjDeck.Live].Playing?L.T("Пауза"):L.T("Пуск"))+" "+DjDeck.Name(DjDeck.Live));
            queueKeys.Say(0,DjDeck.Shuffle?L.T("Вперемешку"):L.T("По порядку"));queueKeys.Say(1,DjDeck.Repeat==0?L.T("Повтор: нет"):DjDeck.Repeat==1?L.T("Повтор: трек"):L.T("Повтор: всё"));
        }
        /// The band across the top: the deck on air (the one the hall hears, or the one the crossfader leans to), its title
        /// and the time left in large type, a progress line, then what comes next, or why the hall hears nothing.
        void Now(DjMixer m,bool desk)
        {
            int live=DjDeck.Live;var deck=m[live];var side=DjDeck.Sides[live];bool playing=deck.Playing,heard=playing&&desk;
            Set(nowState,side.Loading?"…":playing?(heard?L.T("В ЗАЛЕ"):L.T("ИГРАЕТ")):deck.Clip?L.T("ПАУЗА"):"");nowState.color=heard?Go:playing?Amber:Dim;
            Set(nowTitle,DjDeck.Name(live)+" · "+(side.Loading?L.T("загрузка: ")+side.Coming?.Title:side.Track!=null?side.Track.Title:side.Error??L.T("пусто")));nowTitle.color=playing?Ink:Dim;
            bool clock=deck.Clip&&deck.Length>0;float at=clock?Mathf.Clamp01((float)(deck.Seconds/deck.Length)):0;
            Set(nowLeft,clock?"−"+Clock(deck.Length-(float)deck.Seconds):"");nowLeft.color=playing&&clock&&deck.Length-deck.Seconds<15?Hot:Amber;
            ((RectTransform)nowFill.transform).sizeDelta=new Vector2((NowW-24)*at,3);DeskKit.Tint(nowFill,heard?Go:Amber);DeskKit.Tint(nowStripe,heard?Go:playing?Amber:Dim);
            string say=!StageRoles.Supported?L.T("Этот сервер не знает ролей"):(string)StageRoles.Mine?["role"]?["kind"]!="dj"?L.T("Пульт только для диджея"):!desk?L.T("Вы не за пультом — зал не слышит. Встаньте за пульт: F"):DjDeck.Status;
            bool warn=!desk||!StageRoles.Supported;
            string next=warn?"":DjDeck.NextLine()??"";if(!warn&&say.StartsWith(L.T("В эфире")))say="";
            Set(nowNext,say.Length>0&&next.Length>0?say+"  ·  "+next:say+next);nowNext.color=warn?Hot:Dim;
        }
        static void Set(TextMeshProUGUI t,string text){if(t&&t.text!=text)t.text=text;}
        float HintMiss;
        void Labels(){bottom.Say(3,DjDeck.AutoMix?L.T("Автомикс: да"):L.T("Автомикс: нет"));bottom.Say(1,L.T("Пауза")+" A");queueKeys.Say(0,DjDeck.Shuffle?L.T("Вперемешку"):L.T("По порядку"));queueKeys.Say(1,L.T("Повтор: всё"));mixKeys.Say(0,L.T("Микрофон: вкл"));}
        void OnDestroy()
        {
            if(beneath)beneath.alpha=beneathAlpha;if(shown==this)shown=null;DjDeck.Save();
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
                Note("baseline",Spread(baselines),st.Name);Note("centre",Spread(labels.Select(Middle)),st.Name);
                var rects=bs.Select(b=>{var c=new Vector3[4];((RectTransform)b.transform).GetWorldCorners(c);return (a:P(c[0]),b:P(c[2]));}).ToArray();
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
            return "texts "+texts.Length+" buttons "+buttons.Length+" sliders "+d.knobs.Count(k=>k.S)+" seekbars "+d.decks.Count(v=>v?.Seek!=null)+" overlaps "+overlaps+(said.Count>0?" ("+string.Join(", ",said)+")":"")+" | "+LastLayout+" | key hints off their labels by "+d.HintMiss.ToString("F1");
        }
    }
}
