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
        internal static readonly Color Ink=new Color(.87f,.90f,.92f,1),Dim=new Color(.60f,.65f,.71f,1),Gold=new Color(1f,.84f,.42f,1),
            Hot=new Color(1f,.45f,.36f,1),Go=new Color(.45f,.92f,.55f,1),Panel=new Color(.55f,.68f,.9f,.06f),PanelHi=new Color(.55f,.68f,.9f,.11f),
            Line=new Color(.55f,.68f,.9f,.16f),Free=new Color(.42f,.48f,.56f,1),Busy=new Color(1f,.74f,.25f,1),Late=new Color(1f,.38f,.30f,1),Cold=new Color(.50f,.72f,1f,1);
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
        internal static bool Pressed=>Input.GetMouseButtonDown(0);
        internal static bool Held=>Input.GetMouseButton(0);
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
            var r=(RectTransform)b.transform;float s=r.localScale.x;float w=CabaretPauseMenu.Fit(b,Type)*s;
            CabaretPauseMenu.Pin(r,new Vector3(x+r.pivot.x*w,-y+(r.pivot.y-.5f)*r.sizeDelta.y*s,0));return w;
        }
        internal static string Label(MenuButton b)=>b?b.buttonTextString:"";
        internal static void Relabel(MenuButton b,string label){if(!b||b.buttonTextString==label)return;b.buttonTextString=label;b.GetComponentInChildren<TextMeshProUGUI>(true).text=label;}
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

    /// A level the host drags: the stock slider's track and fill, the value written on it (light on the track, dark on
    /// the fill), a preview while held and ONE command on release (a seek, a volume), as the video timeline always did.
    /// Pointing shows where a press would put it; the wheel steps it.
    internal sealed class DeskFader
    {
        internal RectTransform Area;readonly RectTransform fill,pointer;readonly TextMeshProUGUI[] texts=new TextMeshProUGUI[4];readonly TextMeshProUGUI name;
        readonly DeskKit kit;readonly Func<float> get;readonly Action<float> commit;readonly Func<float,string> shows;readonly Func<float,string> right;readonly int steps;
        internal Func<bool> Live=()=>true;
        bool dragging,hovering;float preview,heldUntil,held,wheelAt;internal bool Dragging=>dragging;
        static readonly Color OnFill=new Color(.02f,.02f,.05f,1);
        /// `steps` > 0 snaps to that many steps (a volume in 5 % steps: 20); 0 is continuous (a timeline).
        internal DeskFader(DeskKit kit,Transform parent,string name,string caption,float x,float y,float w,float h,float captionWidth,int steps,Func<float> get,Action<float> commit,Func<float,string> shows,Func<float,string> right=null)
        {
            this.kit=kit;this.get=get;this.commit=commit;this.shows=shows;this.right=right;this.steps=steps;
            if(captionWidth>0){this.name=kit.Text(name+" caption",parent,x,y+h/2,captionWidth-6,h,Mathf.Min(11,h-3),DeskKit.Dim);this.name.text=caption;}
            var stock=DeskKit.StockSlider();
            var back=DeskKit.Dressed(name,parent,stock?stock.sliderBG:null,new Color(.12f,.16f,.30f,1));Area=DeskKit.Put(back.rectTransform,x+captionWidth,y,w-captionWidth,h);
            fill=new GameObject("Fill mask",typeof(RectTransform),typeof(RectMask2D)).GetComponent<RectTransform>();fill.SetParent(Area,false);DeskKit.Put(fill,0,0,0,h);
            DeskKit.Put(DeskKit.Dressed("Fill",fill,stock?stock.settingsBar:null,new Color(1f,.58f,.12f,1)).rectTransform,0,0,w-captionWidth,h);
            float size=Mathf.Clamp(h-5,8,12);
            for(int i=0;i<4;i++)
            {
                bool onFill=i>=2,r=i%2==1;var t=kit.Text(r?"Right":"Value",onFill?fill:Area,r?(w-captionWidth)/2:5,h/2,(w-captionWidth)/2-5,0,size,onFill?OnFill:DeskKit.Ink,r?TextAlignmentOptions.Right:TextAlignmentOptions.Left);
                t.rectTransform.sizeDelta=new Vector2(t.rectTransform.sizeDelta.x,h+12);t.rectTransform.anchoredPosition=new Vector2(t.rectTransform.anchoredPosition.x,6);if(onFill)t.fontStyle=FontStyles.Bold;texts[i]=t;
            }
            pointer=DeskKit.Dressed("Pointer",Area,stock?stock.barPointer:null,Color.white).rectTransform;DeskKit.Put(pointer,0,-2,2,h+4);pointer.gameObject.SetActive(false);
            Frame();
        }
        /// Shown or not, its caption with it.
        internal void Visible(bool on){DeskKit.Show(Area,on);if(name)DeskKit.Show(name,on);}
        float Snap(float f)=>steps>0?Mathf.Round(Mathf.Clamp01(f)*steps)/steps:Mathf.Clamp01(f);
        internal void Frame()
        {
            if(!Area||!Area.gameObject.activeInHierarchy)return;
            bool live=Live();float width=Area.rect.width;var local=DeskKit.Local(Area);
            bool over=live&&Area.rect.Contains(local);float at=Snap((local.x-Area.rect.xMin)/width);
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
            DeskKit.Show(pointer,over||dragging);if(over||dragging)pointer.anchoredPosition=new Vector2((dragging?preview:at)*width-1,2);
            fill.sizeDelta=new Vector2(width*value,Area.rect.height);
            string left=dragging?"→ "+shows(preview):over?shows(value)+"   → "+shows(at):shows(value),r=right!=null?right(value):"";
            for(int i=0;i<4;i++)DeskKit.Say(texts[i],i%2==0?left:r);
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
            text=kit.Text("Text",Area,7,h/2,w-14,0,Mathf.Min(12,h-5),DeskKit.Dim);text.rectTransform.sizeDelta=new Vector2(w-14,h+12);text.rectTransform.anchoredPosition=new Vector2(7,6);
            Paint();
        }
        internal void Set(string value){Value=value??"";Paint();}
        internal void Focus(bool on)
        {
            if(Focused==on)return;Focused=on;if(on){if(Typing!=null&&Typing!=this)Typing.Focus(false);Typing=this;}else if(Typing==this){Typing=null;ReleasedFrame=Time.frameCount;}Paint();
        }
        void Paint()
        {
            string caret=Focused&&(Time.unscaledTime*2%2)<1.2f?"|":" ";
            DeskKit.Say(text,Value.Length==0&&!Focused?hint:Value+(Focused?caret:""));DeskKit.Tint(text,Value.Length==0&&!Focused?DeskKit.Dim:DeskKit.Ink);
            DeskKit.Tint(edge,Focused?DeskKit.Gold:hovering?new Color(1,1,1,.35f):DeskKit.Line);
        }
        internal void Frame()
        {
            if(!Area||!Area.gameObject.activeInHierarchy){Focus(false);return;}
            bool over=DeskKit.Over(Area);if(over&&!hovering)kit.Hover();hovering=over;
            if(DeskKit.Pressed){if(over&&!Focused){Focus(true);kit.Click();}else if(!over&&Focused)Focus(false);}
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
            else events.Clear();
            if(Time.unscaledTime>=blink){blink=Time.unscaledTime+.25f;Paint();}
        }
    }

    /// A window of rows (text and the row's buttons at its right end) over a longer list; the wheel over it moves the
    /// window. A row whose buttons are the same as before keeps them (only words and actions change); a press on a row
    /// outside its buttons selects it; a row may be dragged (to a team chip, a room card).
    internal sealed class DeskRows
    {
        internal struct Item{internal string Key,Text,Tag;internal Color? Colour;internal (string label,UnityAction action)[] Buttons;internal Action Select;internal bool Selected;internal object Drag;internal string Poster;}
        sealed class Row{internal RectTransform Rect;internal Image Shade;internal TextMeshProUGUI Text,Tag;internal List<MenuButton> Buttons=new List<MenuButton>();internal string Shape;internal Item Item;internal RawImage Poster;internal string PosterUrl;}
        readonly DeskKit kit;internal readonly RectTransform Area;readonly float rowHeight,textSize,buttonScale,tagWidth;readonly int visible;readonly List<Row> rows=new List<Row>();
        internal int From;internal int Count{get;private set;}List<Item> items=new List<Item>();internal string Empty="";TextMeshProUGUI empty,more;bool hovering;
        internal Action<object,string> BeginDrag;internal Action Changed;
        internal DeskRows(DeskKit kit,Transform parent,string name,float x,float y,float w,int visible,float rowHeight,float textSize=11,float buttonScale=.46f,float tagWidth=0)
        {
            this.kit=kit;this.visible=visible;this.rowHeight=rowHeight;this.textSize=textSize;this.buttonScale=buttonScale;this.tagWidth=tagWidth;
            Area=DeskKit.Node(name,parent,x,y,w,visible*rowHeight);
            empty=kit.Text("Empty",Area,6,rowHeight/2,w-12,rowHeight-2,textSize,DeskKit.Dim);
            more=kit.Text("More",Area,w-90,visible*rowHeight+6,90,10,9,DeskKit.Dim,TextAlignmentOptions.Right);
        }
        internal void Scroll(int by){int was=From;From=Mathf.Clamp(From+by,0,Mathf.Max(0,Count-visible));if(From!=was)Fill();}
        internal void Set(List<Item> list){items=list;Count=list.Count;From=Mathf.Clamp(From,0,Mathf.Max(0,Count-visible));Fill();}
        void Fill()
        {
            DeskKit.Say(empty,Count==0?Empty:"");
            DeskKit.Say(more,Count>visible?(From+1)+"–"+Mathf.Min(Count,From+visible)+" из "+Count+"":"");
            bool rebuilt=false;
            for(int i=0;i<visible;i++)
            {
                int at=From+i;bool has=at<Count;
                if(!has){if(i<rows.Count&&rows[i].Rect)DeskKit.Show(rows[i].Rect,false);continue;}
                var item=items[at];string shape=string.Join("|",item.Buttons?.Select(b=>b.label)??Enumerable.Empty<string>())+"|"+(item.Poster!=null);
                while(rows.Count<=i)rows.Add(new Row());var row=rows[i];
                if(!row.Rect||row.Shape!=shape){Build(row,i,item,shape);rebuilt=true;}
                DeskKit.Show(row.Rect,true);row.Item=item;
                DeskKit.Say(row.Text,item.Text);DeskKit.Tint(row.Text,item.Colour??DeskKit.Ink);if(row.Tag)DeskKit.Say(row.Tag,item.Tag);
                DeskKit.Tint(row.Shade,item.Selected?new Color(1f,.84f,.42f,.16f):new Color(.6f,.72f,.9f,i%2==0?.055f:.02f));
                for(int k=0;k<row.Buttons.Count&&item.Buttons!=null&&k<item.Buttons.Length;k++)DeskKit.Rebind(row.Buttons[k],item.Buttons[k].action);
                if(row.Poster&&row.PosterUrl!=item.Poster){row.PosterUrl=item.Poster;Poster(row);}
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
            if(row.Rect)UnityEngine.Object.Destroy(row.Rect.gameObject);row.Buttons.Clear();row.Shape=shape;row.Poster=null;row.PosterUrl=null;
            float w=Area.rect.width;
            // «Quest row»: the name the release probes look rows up by.
            row.Rect=DeskKit.Node("Quest row",Area,0,i*rowHeight,w,rowHeight);
            row.Shade=DeskKit.Box("Row shade",row.Rect,0,0,w,rowHeight,DeskKit.Panel);
            // The row's own words first (before its buttons' labels): a probe reads a row by its first text.
            row.Text=kit.Text("Text",row.Rect,6,rowHeight/2,w-12,rowHeight-2,textSize,DeskKit.Ink);
            float right=w-4;
            if(item.Buttons!=null)foreach(var e in item.Buttons.Reverse())
            {
                var b=kit.Button(row.Rect,e.label,e.action,buttonScale);float bw=CabaretPauseMenu.Fit(b,kit.Type)*buttonScale;kit.Place(b,right-bw,rowHeight/2);right-=bw+8;row.Buttons.Insert(0,b);
            }
            float left=6;
            if(item.Poster!=null){var p=new GameObject("Film poster",typeof(RectTransform),typeof(RawImage));p.transform.SetParent(row.Rect,false);DeskKit.Put((RectTransform)p.transform,4,1,(rowHeight-2)*.68f,rowHeight-2);row.Poster=p.GetComponent<RawImage>();row.Poster.raycastTarget=false;left+=(rowHeight-2)*.68f+4;}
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
    }
}
