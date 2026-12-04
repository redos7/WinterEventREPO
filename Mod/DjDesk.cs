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
    // its menu buttons (hover, click, sounds, gamepad focus) and the settings' sliders, which can be dragged. Two
    // decks across the top, the mixer under them, the library and the queue below. Opened by E at the booth or from
    // the pause menu; Esc closes it. What it does is DjDeck's; the page only shows it and passes the clicks on.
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
        const float W=700,H=396,Col=330,Gap=20,RowH=17f;const int Rows=6;
        static readonly Color Ink=new Color(.87f,.90f,.92f,1),Amber=new Color(1f,.86f,.4f,1),Dim=new Color(.62f,.66f,.70f,1),Hot=new Color(1f,.45f,.35f,1),Go=new Color(.45f,.95f,.55f,1);

        MenuPagePopUp popup;MenuPage page;MenuButton template;float type;CanvasGroup beneath;float beneathAlpha;RectTransform layer;TMP_FontAsset font;
        internal static void Show(bool fromBooth)
        {
            if(shown||!MenuManager.instance)return;
            // A pop-up stands on a page; in the middle of the game there is none, so the pause page goes under it
            // (unseen), and Esc or Back leaves both (as the market stall does).
            if(!Current(MenuManager.instance))MenuManager.instance.PageOpen(MenuPageIndex.Escape);
            MenuManager.instance.PagePopUp("Пульт диджея",Color.white,"","Назад",false);
            var popup=MenuPagePopUp.instance;var desk=popup.gameObject.AddComponent<DjDesk>();desk.FromBooth=fromBooth;desk.Build(popup);
            DjDeck.Scan(true);
        }
        bool closing;
        internal void Close(){if(closing)return;closing=true;if(FromBooth)MenuManager.instance.PageCloseAll();else popup.ButtonEvent();}

        // ---- building
        void Build(MenuPagePopUp popup)
        {
            this.popup=popup;shown=this;page=popup.GetComponent<MenuPage>();template=popup.okButton;font=popup.bodyTextMesh.font;
            var sample=template.GetComponentInChildren<TextMeshProUGUI>(true);type=sample.enableAutoSizing?sample.fontSizeMax:sample.fontSize;
            popup.bodyTextMesh.text="";popup.bodyTextMesh.raycastTarget=false;
            var under=Under(page);beneath=under?under.GetComponent<CanvasGroup>():null;if(beneath){beneathAlpha=beneath.alpha;beneath.alpha=0;}
            var panel=(RectTransform)popup.transform.Find("Panel");
            if(panel){panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,W/panel.localScale.x);panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,H/panel.localScale.y);}
            var header=(RectTransform)page.menuHeader.transform.parent;header.anchoredPosition=Vector2.up*(H/2-26);
            page.menuHeader.enableAutoSizing=false;page.menuHeader.fontSize*=.52f;page.menuHeader.textWrappingMode=TextWrappingModes.NoWrap;
            layer=new GameObject("DJ desk",typeof(RectTransform)).GetComponent<RectTransform>();layer.SetParent(popup.transform,false);
            layer.anchorMin=layer.anchorMax=layer.pivot=new Vector2(.5f,.5f);layer.sizeDelta=Vector2.zero;layer.anchoredPosition=Vector2.zero;

            status=Text("Status",-W/2+20,H/2-46,W-40,14,11,Amber,TextAlignmentOptions.Center);
            for(int d=0;d<2;d++)BuildDeck(d);
            BuildMixer();
            BuildLists();
            // The bottom: Back (the page's own button) and what moves the evening on.
            template.resizeButton=true;template.transform.SetParent(layer,false);
            bottom=new Strip(this,0,-H/2+20,.74f,Strip.Align.Centre);
            bottom.Use(template,"Назад",Close);
            bottom.Add("Пред.",()=>DjDeck.Prev());bottom.Add("Далее",()=>DjDeck.Next());bottom.Add("Стоп",()=>DjDeck.Stop("Музыка остановлена"));bottom.Add("",()=>{DjDeck.AutoMix=!DjDeck.AutoMix;DjDeck.Changed();});
            Labels();
            Wire();
        }
        TextMeshProUGUI Text(string name,float x,float y,float width,float height,float size,Color colour,TextAlignmentOptions align,Transform parent=null)
        {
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
            internal float Width{get;private set;}
            internal Strip(DjDesk desk,float x,float y,float scale,Align align,Transform parent=null){this.desk=desk;this.x=x;this.y=y;this.scale=scale;this.align=align;this.parent=parent?parent:desk.layer;}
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
                    CabaretPauseMenu.Pin(r,new Vector3(at+r.pivot.x*widths[i],y+(r.pivot.y-.5f)*r.sizeDelta.y*scale,0));at+=widths[i]+gap*scale;
                }
            }
        }
        Strip bottom;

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
        sealed class DeckView{internal TextMeshProUGUI Title,Time,State;internal Knob Seek;internal Strip Keys;}
        readonly DeckView[] decks=new DeckView[2];
        void BuildDeck(int d)
        {
            float x=d==0?-W/2+20:Gap/2,top=H/2-60;var v=decks[d]=new DeckView();
            Box("Deck "+DjDeck.Name(d),x-6,top-84,Col+12,90,new Color(1,1,1,.035f));
            v.Title=Text("Title",x,top-6,Col-70,16,14,Ink,TextAlignmentOptions.MidlineLeft);
            v.State=Text("State",x+Col-70,top-6,70,16,11,Dim,TextAlignmentOptions.MidlineRight);
            v.Time=Text("Time",x,top-22,Col,13,11,Dim,TextAlignmentOptions.MidlineLeft);
            v.Seek=Slider("Позиция",x,top-42,Col,20,1000,()=>{var m=DjDeck.Mixer[d];return m.Length>0?(float)(m.Seconds/m.Length):0;},f=>DjDeck.Seek(d,f*DjDeck.Mixer[d].Length),
                ()=>{var m=DjDeck.Mixer[d];return m.Length>0?"−"+Clock(m.Length-(float)m.Seconds):"";},()=>{var m=DjDeck.Mixer[d];return m.Length>0?Clock((float)m.Seconds)+" / "+Clock(m.Length):"нет трека";});
            v.Keys=new Strip(this,x,top-66,.56f,Strip.Align.Left);
            v.Keys.Add("Пуск",()=>DjDeck.Toggle(d));v.Keys.Add("Cue",()=>DjDeck.Cue(d));v.Keys.Add("Слушать",()=>DjDeck.Listen(d));v.Keys.Add("Свести сюда",()=>DjDeck.MixTo(d));
        }
        static string Clock(float seconds){int s=Mathf.Max(0,Mathf.RoundToInt(seconds));return s/60+":"+(s%60).ToString("00");}

        // ---- the mixer
        Knob music,mic,duck,fader,fade,monitor;TextMeshProUGUI meterValue,talk,clip;Image meterFill,meterPeak,meterColour;Strip mixKeys;float meterShown,meterHeld,meterHeldAt;
        const float MeterW=200;
        void BuildMixer()
        {
            float left=-W/2+20,right=Gap/2,top=34;
            Text("Mixer",left,top+17,Col,12,10,Amber,TextAlignmentOptions.MidlineLeft).text="МИКШЕР";
            music=Slider("Музыка",left,top,Col,17,100,()=>DjDeck.Mixer.MusicLevel,f=>{DjDeck.Mixer.MusicLevel=f;DjDeck.Changed();},()=>Db(DjMixer.MusicGain(DjDeck.Mixer.MusicLevel)));
            mic=Slider("Микрофон",left,top-18,Col,17,100,()=>DjDeck.Mixer.MicLevel,f=>{DjDeck.Mixer.MicLevel=f;DjDeck.Changed();},()=>Db(DjMixer.MicGain(DjDeck.Mixer.MicLevel)));
            duck=Slider("Музыка под голос",left,top-36,Col,17,24,()=>DjDeck.Mixer.DuckDb/24f,f=>{DjDeck.Mixer.DuckDb=Mathf.Round(f*24);DjDeck.Changed();},()=>DjDeck.Mixer.DuckDb<.5f?"не тише":"−"+DjDeck.Mixer.DuckDb.ToString("F0")+" дБ");
            fader=Slider("Кроссфейдер",right,top,Col,17,100,()=>DjDeck.Mixer.Fader,f=>DjDeck.SetFader(f),()=>{int b=Mathf.RoundToInt(DjDeck.Mixer.Fader*100);return b==0?"A":b==100?"B":"A"+(100-b)+" B"+b;});
            fade=Slider("Сведение",right,top-18,Col,17,20,()=>DjDeck.FadeSeconds/20f,f=>{DjDeck.FadeSeconds=Mathf.Round(f*20);DjDeck.Changed();},()=>DjDeck.FadeSeconds<.5f?"сразу":DjDeck.FadeSeconds.ToString("F0")+" с");
            monitor=Slider("Наушники",right,top-36,Col,17,100,()=>DjDeck.Monitor,f=>{DjDeck.Monitor=f;DjDeck.Changed();},()=>Mathf.RoundToInt(DjDeck.Monitor*100)+"%");
            // What goes out, as the hall gets it (after the limiter): the level, its peak, and when the mix went over
            // full scale before the limiter caught it.
            float y=top-54;
            Text("Out",left,y,64,12,11,Amber,TextAlignmentOptions.MidlineLeft).text="В ЗАЛ";
            Box("Meter track",left+64,y-6,MeterW,12,new Color(.16f,.16f,.18f,1));
            Box("Meter loud",left+64+MeterW*.85f,y-6,MeterW*.15f,12,new Color(.35f,.1f,.08f,1));
            meterFill=Box("Meter fill",left+64,y-6,0,12,Go);meterColour=meterFill;meterPeak=Box("Meter peak",left+64,y-8,3,16,new Color(1f,.95f,.8f,1));
            meterValue=Text("Meter value",left+64+MeterW+6,y,Col-64-MeterW-6,12,11,Ink,TextAlignmentOptions.MidlineLeft);
            clip=Text("Clip",left+64+MeterW-46,y+14,46,10,9,Hot,TextAlignmentOptions.MidlineRight);
            mixKeys=new Strip(this,right,y,.56f,Strip.Align.Left);mixKeys.Add("",()=>DjDeck.MicToggle());
            talk=Text("Talk",right+130,y,Col-130,12,11,Go,TextAlignmentOptions.MidlineLeft);
        }
        static string Db(float gain)=>gain<1e-4f?"выкл":(20*Mathf.Log10(gain)>=0?"+":"−")+Mathf.Abs(20*Mathf.Log10(gain)).ToString("F0")+" дБ";

        // ---- the library and the queue: a window of rows each, the wheel moves it
        TextMeshProUGUI libraryTitle,queueTitle;Strip libraryKeys,queueKeys;RectTransform libraryArea,queueArea;int libraryFrom,queueFrom;
        readonly List<GameObject> rows=new List<GameObject>();string listSignature;
        void BuildLists()
        {
            float left=-W/2+20,right=Gap/2,top=-38;
            libraryTitle=Text("Library",left,top,150,13,12,Amber,TextAlignmentOptions.MidlineLeft);
            libraryKeys=new Strip(this,left+Col,top,.5f,Strip.Align.Right);
            libraryKeys.Add("Поиск",Search);libraryKeys.Add("Сброс",()=>{DjDeck.Filter="";libraryFrom=0;});libraryKeys.Add("Обновить",()=>DjDeck.Scan(true));libraryKeys.Add("Папка",DjDeck.OpenFolder);
            queueTitle=Text("Queue",right,top,120,13,12,Amber,TextAlignmentOptions.MidlineLeft);
            queueKeys=new Strip(this,right+Col,top,.5f,Strip.Align.Right);
            queueKeys.Add("",()=>{DjDeck.Shuffle=!DjDeck.Shuffle;DjDeck.Changed();});queueKeys.Add("",()=>{DjDeck.Repeat=(DjDeck.Repeat+1)%3;DjDeck.Changed();});queueKeys.Add("Очистить",DjDeck.ClearQueue);
            libraryArea=Area("Library rows",left,top-10,Col);queueArea=Area("Queue rows",right,top-10,Col);
        }
        RectTransform Area(string name,float x,float top,float width)
        {
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(layer,false);Place(r,x,top-Rows*RowH,width,Rows*RowH);
            Box("Shade",0,0,width,Rows*RowH,new Color(1,1,1,.03f),r);return r;
        }
        void Search()
        {
            MenuManager.instance.PagePopUpTextInput("Поиск по библиотеке",null,Color.white,"Слова из названия трека",null,DjDeck.Filter??"","Найти",null,false,40,true,text=>{DjDeck.Filter=(text??"").Trim();libraryFrom=0;listSignature=null;},null);
            var prompt=MenuPagePopUpTextInput.instance;if(!prompt||!prompt.backButton)return;
            foreach(var localizer in prompt.backButton.GetComponentsInChildren<LocalizationChangedEvent>(true))DestroyImmediate(localizer);
            prompt.backButton.buttonTextString="Назад";prompt.backButton.GetComponentInChildren<TextMeshProUGUI>(true).text="Назад";
        }
        void Lists()
        {
            var shown=DjDeck.Shown();var queue=DjDeck.Queue;
            libraryFrom=Mathf.Clamp(libraryFrom,0,Mathf.Max(0,shown.Count-Rows));queueFrom=Mathf.Clamp(queueFrom,0,Mathf.Max(0,queue.Count-Rows));
            string now=libraryFrom+"|"+queueFrom+"|"+DjDeck.Filter+"|"+string.Join("/",shown.Skip(libraryFrom).Take(Rows).Select(t=>t.Title+t.Seconds.ToString("F0")))+"|"+string.Join("/",queue.Skip(queueFrom).Take(Rows).Select(t=>t.Title))+"|"+queue.Count+"|"+DjDeck.Tracks.Count
                +"|"+DjDeck.Sides[0].Track?.Path+"|"+DjDeck.Sides[1].Track?.Path;
            if(now==listSignature)return;listSignature=now;
            foreach(var row in rows)if(row){row.SetActive(false);Destroy(row);}rows.Clear();
            libraryTitle.text=DjDeck.Filter.Length>0?"ПОИСК «"+DjDeck.Filter+"» · "+shown.Count+" из "+DjDeck.Tracks.Count:"БИБЛИОТЕКА · "+DjDeck.Tracks.Count;
            libraryKeys.Show(1,DjDeck.Filter.Length>0);
            if(DjDeck.Tracks.Count==0){Row(libraryArea,0,"Музыки нет: положите ogg, mp3 или wav в папку",null);Row(libraryArea,1,DjDeck.Folder,null);}
            else if(shown.Count==0)Row(libraryArea,0,"Ничего не нашлось",null);
            for(int i=0;i<Rows&&libraryFrom+i<shown.Count;i++)
            {
                var t=shown[libraryFrom+i];string on=DjDeck.Sides[0].Track==t?" [A]":DjDeck.Sides[1].Track==t?" [B]":"";
                Row(libraryArea,i,t.Title+(t.Seconds>0?" · "+Clock(t.Seconds):"")+on,new (string,UnityAction)[]{("A",()=>DjDeck.Load(0,t)),("B",()=>DjDeck.Load(1,t)),("В очередь",()=>DjDeck.Enqueue(t))});
            }
            if(libraryFrom+Rows<shown.Count||libraryFrom>0)libraryTitle.text+="  ("+(libraryFrom+1)+"–"+Mathf.Min(shown.Count,libraryFrom+Rows)+")";
            queueTitle.text="ОЧЕРЕДЬ · "+queue.Count;
            if(queue.Count==0)Row(queueArea,0,DjDeck.Tracks.Count>0?"Пусто: «В очередь» у трека в библиотеке":"Пусто",null);
            for(int i=0;i<Rows&&queueFrom+i<queue.Count;i++)
            {
                int at=queueFrom+i;var t=queue[at];
                Row(queueArea,i,(at+1)+". "+t.Title+(t.Seconds>0?" · "+Clock(t.Seconds):""),new (string,UnityAction)[]{("Выше",()=>DjDeck.Move(at,-1)),("Ниже",()=>DjDeck.Move(at,1)),("Убрать",()=>DjDeck.Unqueue(at))});
            }
            Wire();
        }
        void Row(RectTransform area,int index,string text,(string label,UnityAction action)[] buttons)
        {
            var row=new GameObject("DJ row",typeof(RectTransform));row.transform.SetParent(area,false);rows.Add(row);
            var rect=(RectTransform)row.transform;Place(rect,0,area.rect.height-(index+1)*RowH,area.rect.width,RowH);
            float right=0;
            if(buttons!=null)
            {
                var strip=new Strip(this,area.rect.width,RowH/2,.46f,Strip.Align.Right,row.transform);
                foreach(var b in buttons)strip.Add(b.label,b.action);right=strip.Width+6;
            }
            var label=Text("Text",4,RowH/2,area.rect.width-right-6,RowH-2,12,Ink,TextAlignmentOptions.MidlineLeft,row.transform);label.text=text;
        }
        void Wheel()
        {
            float wheel=Input.mouseScrollDelta.y;if(wheel==0)return;var canvas=layer.GetComponentInParent<Canvas>();var eye=canvas&&canvas.renderMode!=RenderMode.ScreenSpaceOverlay?canvas.worldCamera:null;
            int step=wheel>0?-1:1;
            if(RectTransformUtility.RectangleContainsScreenPoint(libraryArea,Input.mousePosition,eye))libraryFrom+=step*2;
            else if(RectTransformUtility.RectangleContainsScreenPoint(queueArea,Input.mousePosition,eye))queueFrom+=step*2;
        }
        void Wire()
        {
            page.WireVerticalNavigation();
            var box=page.GetComponentInChildren<MenuSelectionBox>(true);if(box)box.transform.SetAsLastSibling();
        }

        // ---- every frame
        float listsAt;
        void Update()
        {
            if(!popup)return;
            // Esc: the game's own pop-ups do not close by it; this one does (from the pause menu, back to it).
            if(Current(MenuManager.instance)==page&&!Typing&&SemiFunc.InputDown(InputKey.Back)){Close();return;}
            var m=DjDeck.Mixer;
            foreach(var k in knobs)Drive(k);
            Wheel();
            if(Time.unscaledTime>=listsAt){listsAt=Time.unscaledTime+.25f;DjDeck.Scan();Lists();}
        }
        void LateUpdate()
        {
            if(!popup)return;var m=DjDeck.Mixer;bool desk=DjDeck.KeysActive;
            foreach(var k in knobs)Paint(k);
            for(int d=0;d<2;d++)
            {
                var v=decks[d];var deck=m[d];var side=DjDeck.Sides[d];
                string title=DjDeck.Name(d)+" · "+(side.Loading?"загрузка: "+side.Coming?.Title:side.Track!=null?side.Track.Title:side.Error??"пусто");
                Set(v.Title,title);v.Title.color=deck.Playing?Amber:Ink;
                bool live=deck.Playing&&DjDeck.Live==d;
                Set(v.State,side.Loading?"…":deck.Playing?(live?"В ЗАЛЕ":"ИГРАЕТ"):deck.Clip?"ПАУЗА":"");v.State.color=live?Go:deck.Playing?Amber:Dim;
                // (Elapsed, length and what is left are on the position slider.)
                Set(v.Time,deck.Clip?(deck.Clip.frequency/1000f).ToString("0.#")+" кГц · "+(deck.Clip.channels>1?"стерео":"моно")+" · cue "+Clock((float)(deck.CuePoint/deck.Clip.frequency))+(side.Listen?" · в наушниках":""):"Загрузите трек: кнопка A или B у трека в библиотеке");
                v.Keys.Say(0,deck.Playing?"Пауза":"Пуск");v.Keys.Say(2,side.Listen?"Слушаю":"Слушать");v.Keys.Show(3,deck.Clip&&!live);
            }
            // The meter: decibels below full scale, -54 at the left end, 0 at the right.
            float level=m.OutPeak,db=level>1e-4f?20*Mathf.Log10(level):-80,now=Mathf.InverseLerp(-54,0,db);
            meterShown=Mathf.Max(now,meterShown-Time.unscaledDeltaTime*.8f);if(meterShown>=meterHeld||Time.unscaledTime-meterHeldAt>1.2f){meterHeld=meterShown;meterHeldAt=Time.unscaledTime;}
            ((RectTransform)meterFill.transform).sizeDelta=new Vector2(MeterW*meterShown,12);var peak=(RectTransform)meterPeak.transform;peak.anchoredPosition=new Vector2(-W/2+20+64+MeterW*meterHeld-1.5f,peak.anchoredPosition.y);
            meterColour.color=meterShown>.85f?new Color(1f,.28f,.2f):meterShown>.62f?new Color(1f,.8f,.25f):new Color(.35f,.9f,.45f);
            Set(meterValue,!desk?"не за пультом":db<-70?"тишина":Mathf.RoundToInt(db)+" дБ"+(m.Reduction<.97f?" · лимитер "+(20*Mathf.Log10(Mathf.Max(m.Reduction,1e-4f))).ToString("F0"):""));
            Set(clip,Time.unscaledTime-m.ClippedAt<1.5f?"ПИК":"");
            mixKeys.Say(0,m.MicOn?"Микрофон: вкл":"Микрофон: выкл");
            Set(talk,!m.MicOn?"":!m.HasMicrophone?"микрофона нет":!m.MicAllowed?"микрофон заглушён":m.Talking?"ГОВОРИТЕ · музыка тише":"");talk.color=m.Talking?Go:Dim;
            bottom.Say(4,DjDeck.AutoMix?"Автомикс: да":"Автомикс: нет");
            queueKeys.Say(0,DjDeck.Shuffle?"Вперемешку":"По порядку");queueKeys.Say(1,DjDeck.Repeat==0?"Повтор: нет":DjDeck.Repeat==1?"Повтор: трек":"Повтор: всё");
            string say=!StageRoles.Supported?"Этот сервер не знает ролей":(string)StageRoles.Mine?["role"]?["kind"]!="dj"?"Пульт только для диджея":!desk?"Вы не за пультом — зал не слышит. Встаньте за пульт: F":DjDeck.Status;
            string onAir=DjDeck.OnAir;Set(status,onAir.Length>0&&desk?"В ЗАЛЕ: «"+onAir+"»"+(say.Length>0&&!say.StartsWith("В эфире")?"  ·  "+say:""):say);
        }
        static void Set(TextMeshProUGUI t,string text){if(t&&t.text!=text)t.text=text;}
        void Labels(){bottom.Say(4,DjDeck.AutoMix?"Автомикс: да":"Автомикс: нет");queueKeys.Say(0,DjDeck.Shuffle?"Вперемешку":"По порядку");queueKeys.Say(1,"Повтор: всё");mixKeys.Say(0,"Микрофон: вкл");}
        TextMeshProUGUI status;
        void OnDestroy()
        {
            if(beneath)beneath.alpha=beneathAlpha;if(shown==this)shown=null;DjDeck.Save();
            // Put behind the desk while the page was up (E), the DJ still faces where they came from: the desk faces the hall.
            // (On the Event Server the camera's aim is the player's facing, as a seat sets it.)
            if((bool?)StageRoles.Mine?["role"]?["at_desk"]==true&&CameraAim.Instance)CameraAim.Instance.SetPlayerAim(Quaternion.Euler(0,180,0),true);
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
            return "texts "+texts.Length+" buttons "+buttons.Length+" sliders "+d.knobs.Count(k=>k.S)+" overlaps "+overlaps+(said.Count>0?" ("+string.Join(", ",said)+")":"")+" | "+LastLayout;
        }
    }
}
