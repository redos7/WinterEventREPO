using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
namespace StarlightCabaret
{
    /// What a page of ours tells the gamepad driver (PadMenu): put on the page's object by whoever builds the page.
    internal sealed class PadPage:MonoBehaviour
    {
        /// The open layer on top of the page (a dropdown, a question): only its controls are walked. Null: the whole page.
        internal Func<Transform> Scope;
        /// Where the focus goes when the page opens and when it is asked for (Want).
        internal Func<Transform> Start;
        /// Back: closes the top layer and says so; false leaves it to the page's own Back.
        internal Func<bool> Back;
        /// The bumpers (sections), the triggers (pages of a list), the two buttons left over.
        internal Action<int> Tab,Turn;internal Action West,North;
        /// The page wired its own neighbours (the wardrobe's and the stall's grids): they stay.
        internal bool OwnWiring;
        internal static PadPage On(Component page){var p=page.GetComponent<PadPage>();return p?p:page.gameObject.AddComponent<PadPage>();}
    }

    /// A place on a page that is no button of the game's (a row, a card, a poster, a slider, a text field) and that a
    /// gamepad can stand on. Only while a gamepad is in use: the keyboard's walk over the page is as it was.
    internal sealed class PadSpot:MonoBehaviour
    {
        internal MenuSelectableElement Element;internal Action<int> Step;
        /// Where the press lands, from the top-left corner (null: the middle): a row's own words, not a button on it.
        internal Vector2? At;
        internal static PadSpot Make(RectTransform r,Action<int> step=null,Vector2? at=null)
        {
            var s=r.GetComponent<PadSpot>();if(!s)s=r.gameObject.AddComponent<PadSpot>();s.Step=step;s.At=at;
            if(!s.Element)
            {
                s.Element=r.GetComponent<MenuSelectableElement>();if(!s.Element)s.Element=r.gameObject.AddComponent<MenuSelectableElement>();
                // (A Selectable greys its picture while it is not interactable: this one only marks a place.)
                s.Element.transition=Selectable.Transition.None;s.Element.targetGraphic=null;s.Element.interactable=Pad.On;
            }
            return s;
        }
        internal Vector3 Point{get{var r=(RectTransform)transform;var q=r.rect;return r.TransformPoint(At.HasValue?new Vector2(q.xMin+At.Value.x,q.yMax-At.Value.y):q.center);}}
    }
    /// A window over a longer list: walking past its first or last row moves the window (true: it moved).
    internal sealed class PadList:MonoBehaviour
    {
        internal Func<int,bool> Move;
        internal static void Make(RectTransform area,Func<int,bool> move){var l=area.GetComponent<PadList>();if(!l)l=area.gameObject.AddComponent<PadList>();l.Move=move;}
    }

    /// (2.34.34) A gamepad on the mod's pages. The game already walks its own buttons; what it cannot do there is done here,
    /// once for all of them: the focus is always on something (a list rebuilt, a control gone: the nearest one), it is
    /// always seen (one white frame, the game's blue one off meanwhile), neighbours are found by where things stand, sliders
    /// go left and right, and the page's hit tests read the focused place as if the pointer stood on it (Pointer).
    [DefaultExecutionOrder(-400)]
    internal sealed class PadMenu:MonoBehaviour
    {
        static readonly AccessTools.FieldRef<MenuManager,MenuPage> CurrentPage=AccessTools.FieldRefAccess<MenuManager,MenuPage>("currentMenuPage");
        static readonly AccessTools.FieldRef<MenuManager,string> LastID=AccessTools.FieldRefAccess<MenuManager,string>("lastHoverMenuID");
        static readonly AccessTools.FieldRef<MenuPage,List<MenuSelectableElement>> Elements=AccessTools.FieldRefAccess<MenuPage,List<MenuSelectableElement>>("selectableElements");
        static readonly AccessTools.FieldRef<MenuPage,MenuPage> Under=AccessTools.FieldRefAccess<MenuPage,MenuPage>("pageUnderThisPage");
        static PadMenu me;
        MenuPage page;PadPage hooks;MenuSelectableElement at;Navigation was;bool wired;Rect lastRect;string lastName;Func<Transform> want;
        RectTransform frame;readonly List<Graphic> hidden=new List<Graphic>();float slidersAt,hideAt;
        readonly List<MenuSelectableElement> live=new List<MenuSelectableElement>();readonly List<Rect> rects=new List<Rect>();
        void Awake()=>me=this;
        /// The pad drives this page now.
        internal static bool Drives=>me&&me.page&&Pad.On;
        internal static MenuSelectableElement Focused=>Drives?me.at:null;
        /// Where the pointer would be: on the focused place (false: nowhere on a page of ours).
        internal static bool Pointer(out Vector3 world)
        {
            world=default;var e=Focused;if(!e)return false;var spot=e.GetComponent<PadSpot>();
            world=spot?spot.Point:((RectTransform)e.transform).TransformPoint(((RectTransform)e.transform).rect.center);return true;
        }
        internal static bool Holds(RectTransform r)=>r&&Focused&&Focused.transform==r;
        /// The focus goes to the first control under what `where` answers, once it is there (a section shown, a card opened).
        internal static void Want(Func<Transform> where){if(me)me.want=where;}

        // The same walk as the game's (MenuManager.GetRepeatedNavigationDirection), for what it does not walk itself.
        Vector2 heldWay;float again;int times;
        Vector2 Way()
        {
            var v=SemiFunc.InputUINavigate();var w=v.sqrMagnitude<.25f?Vector2.zero:Mathf.Abs(v.x)>Mathf.Abs(v.y)?new Vector2(Mathf.Sign(v.x),0):new Vector2(0,Mathf.Sign(v.y));
            if(w==Vector2.zero){heldWay=w;return w;}
            if(w!=heldWay){heldWay=w;again=.3f;times=0;return w;}
            again-=Time.deltaTime;if(again>0)return Vector2.zero;times++;again=times>=3?.1f:.3f;return w;
        }
        void Update()
        {
            var mm=MenuManager.instance;var p=mm?CurrentPage(mm):null;var h=Pad.On&&p?p.GetComponent<PadPage>():null;
            if(PadKeyboard.Tick()){if(frame)frame.gameObject.SetActive(false);return;}
            if(!h){Release();return;}
            // The game's text prompt stands over the page without becoming the current one; the page waits, its place kept.
            if(p==page&&Prompt()){Unwire();if(frame)frame.gameObject.SetActive(false);ShowStock();return;}
            if(p!=page){Release();page=p;hooks=h;at=null;lastName=null;slidersAt=hideAt=0;want=h.Start;}
            Sliders();Gather();
            if(Time.unscaledTime>=hideAt){hideAt=Time.unscaledTime+.1f;HideStock();}
            Find(mm);
            var way=Way();
            if(at)
            {
                Wire(way);
                var spot=at.GetComponent<PadSpot>();
                if(way.x!=0&&spot&&spot.Step!=null)spot.Step(way.x>0?1:-1);
            }
            Draw();
            // (A page may close or change under these: last, and one at a time.)
            if(SemiFunc.InputDown(InputKey.Back)){if(hooks.Back!=null&&hooks.Back())Eat();}
            else if(SemiFunc.InputDown(InputKey.UITabLeft)||SemiFunc.InputDown(InputKey.UITabRight)){if(hooks.Tab!=null)hooks.Tab(SemiFunc.InputDown(InputKey.UITabRight)?1:-1);}
            else
            {
                var g=Pad.Device;if(g==null)return;
                if(g.leftTrigger.wasPressedThisFrame)hooks.Turn?.Invoke(-1);else if(g.rightTrigger.wasPressedThisFrame)hooks.Turn?.Invoke(1);
                else if(g.buttonWest.wasPressedThisFrame)hooks.West?.Invoke();else if(g.buttonNorth.wasPressedThisFrame)hooks.North?.Invoke();
            }
        }
        /// This press was used here: nobody else sees it (the game's own way of keeping a pad's buttons from the menu).
        internal static void Eat()=>InputManager.instance.GamepadTextInputBlock(.12f,true);
        /// The game's own text prompt over a page of ours: it asks Steam for a keyboard, which is there only in Big Picture
        /// or on a Deck; ours comes up instead, at once and on a press of the field.
        MenuPagePopUpTextInput prompted;
        static readonly AccessTools.FieldRef<MenuPage,MenuPage.PageState> State=AccessTools.FieldRefAccess<MenuPage,MenuPage.PageState>("currentPageState");
        static readonly AccessTools.FieldRef<MenuTextInput,string> Typed=AccessTools.FieldRefAccess<MenuTextInput,string>("textCurrent");
        bool Prompt()
        {
            var prompt=MenuPagePopUpTextInput.instance;if(!prompt||!prompt.isActiveAndEnabled||!prompt.menuTextInput)return false;
            var p=prompt.GetComponent<MenuPage>();if(!p||Under(p)!=page||State(p)==MenuPage.PageState.Closing||State(p)==MenuPage.PageState.Closed)return false;
            var input=prompt.menuTextInput;bool first=prompted!=prompt&&p.isInteractableNow();
            var box=input.GetComponent<MenuSelectableElement>();bool pressed=box&&LastID(MenuManager.instance)==box.menuIDNow()&&SemiFunc.InputUIClick();
            if(first||pressed)
            {
                prompted=prompt;var kit=PadKeyboard.KitFor(p,prompt.confirmButton,prompt.bodyTextMesh.font);
                PadKeyboard.Open(kit,()=>Typed(input),s=>Typed(input)=s,input.maxLength,(RectTransform)input.transform,()=>{if(prompt)prompt.ButtonEventConfirm();},()=>input.obscureText);
            }
            return true;
        }
        // ---- the controls on the page
        void Sliders()
        {
            // The game's own sliders are walked by their two arrows; on a pad the slider is one place, left and right move it.
            if(Time.unscaledTime<slidersAt)return;slidersAt=Time.unscaledTime+.3f;
            foreach(var s in page.GetComponentsInChildren<MenuSlider>(false))
            {
                if(!s.barSize||s.barSize.GetComponent<PadSpot>())continue;var slider=s;
                PadSpot.Make(s.barSize.GetComponent<RectTransform>(),d=>{if(!slider||!slider.isActiveAndEnabled)return;if(d>0)slider.OnIncrease();else slider.OnDecrease();});
            }
        }
        static readonly Vector3[] Corners=new Vector3[4];
        Rect Box(RectTransform r)
        {
            r.GetWorldCorners(Corners);var t=page.transform;Vector2 a=t.InverseTransformPoint(Corners[0]),b=t.InverseTransformPoint(Corners[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x,b.x),Mathf.Min(a.y,b.y),Mathf.Max(a.x,b.x),Mathf.Max(a.y,b.y));
        }
        static RectTransform Shown(MenuSelectableElement e){var plate=e.GetComponent<PlateTarget>();return plate&&plate.Area?plate.Area:(RectTransform)e.transform;}
        void Gather()
        {
            live.Clear();rects.Clear();var all=Elements(page);all.RemoveAll(e=>!e);var scope=hooks.Scope?.Invoke();
            foreach(var e in all)
            {
                var spot=e.GetComponent<PadSpot>();if(spot&&!e.interactable)e.interactable=true;
                if(!e.isActiveAndEnabled||!e.IsInteractable()||e.transform.lossyScale.x==0)continue;
                if(scope&&!e.transform.IsChildOf(scope))continue;
                if(!spot&&e.GetComponentInParent<MenuSlider>())continue;
                var b=e.GetComponent<MenuButton>();if(b&&!b.enabled)continue;
                var box=Box(Shown(e));if(box.width<1||box.height<1)continue;
                live.Add(e);rects.Add(box);
            }
        }
        void Find(MenuManager mm)
        {
            if(want!=null)
            {
                var root=want();if(root){var first=First(root);if(first){want=null;Go(mm,first);return;}}
            }
            string id=LastID(mm);int now=live.FindIndex(e=>e.menuIDNow()==id);
            if(now>=0){Go(mm,live[now]);return;}
            // What had the focus is gone (its list was written anew, its layer closed): the nearest thing of its kind, else the nearest.
            if(live.Count==0){at=null;return;}
            if(lastName==null){Go(mm,First(page.transform));return;}
            int best=-1;float least=float.MaxValue;
            for(int i=0;i<live.Count;i++)
            {
                float d=(rects[i].center-lastRect.center).magnitude;if(live[i].name==lastName)d*=.4f;
                if(d<least){least=d;best=i;}
            }
            Go(mm,live[best]);
        }
        /// The first control under `root` as one reads: the top row, its left end.
        MenuSelectableElement First(Transform root)
        {
            MenuSelectableElement best=null;float score=float.MaxValue;
            for(int i=0;i<live.Count;i++){if(!live[i].transform.IsChildOf(root))continue;float s=-rects[i].yMax*4+rects[i].xMin;if(s<score){score=s;best=live[i];}}
            return best;
        }
        void Go(MenuManager mm,MenuSelectableElement e)
        {
            LastID(mm)=e.menuIDNow();
            if(at!=e){Unwire();if(at&&e.GetComponent<PadSpot>())mm.MenuEffectHover();at=e;}
            int i=live.IndexOf(e);if(i>=0)lastRect=rects[i];lastName=e.name;
        }
        // ---- neighbours: the nearest thing that way, one level with it first (the game's own measure, kept to this page)
        MenuSelectableElement Next(int from,Vector2 way,Transform only=null)
        {
            var a=rects[from];bool across=way.x!=0;float sign=across?way.x:way.y;MenuSelectableElement best=null;float least=float.MaxValue;
            for(int i=0;i<live.Count;i++)
            {
                if(i==from||only&&!live[i].transform.IsChildOf(only))continue;var b=rects[i];
                float ahead=(across?b.center.x-a.center.x:b.center.y-a.center.y)*sign;if(ahead<=.5f)continue;
                // A thing inside the other (a card's own button) lies ahead when its middle does.
                float gap=across?(sign>0?b.xMin-a.xMax:a.xMin-b.xMax):(sign>0?b.yMin-a.yMax:a.yMin-b.yMax);
                float aside=across?Mathf.Max(0,b.yMin-a.yMax,a.yMin-b.yMax):Mathf.Max(0,b.xMin-a.xMax,a.xMin-b.xMax);
                float level=across?Mathf.Min(a.yMax,b.yMax)-Mathf.Max(a.yMin,b.yMin):Mathf.Min(a.xMax,b.xMax)-Mathf.Max(a.xMin,b.xMin);
                // Going across, only what shares the line counts as beside it; else a step aside costs more than a step ahead.
                if(across&&level<=.5f&&aside>ahead)continue;
                float off=across?Mathf.Abs(b.center.y-a.center.y):Mathf.Abs(b.center.x-a.center.x);
                float s=Mathf.Max(0,gap)+ahead*.15f+aside*(across?4f:2f)+off*.1f;if(s<least){least=s;best=live[i];}
            }
            return best;
        }
        void Wire(Vector2 way)
        {
            if(hooks.OwnWiring)return;
            if(!wired){was=at.navigation;wired=true;}
            int i=live.IndexOf(at);if(i<0)return;var spot=at.GetComponent<PadSpot>();bool steps=spot&&spot.Step!=null;
            var list=at.GetComponentInParent<PadList>();
            // (A slider keeps left and right for itself: at the page's edge, up or down steps off it to its side.)
            MenuSelectableElement Down(Vector2 d)
            {
                if(list)
                {
                    var inside=Next(i,d,list.transform);if(inside)return inside;
                    // At the window's edge: the list moves under the focus while it has more that way.
                    if(way==d&&list.Move!=null&&list.Move(d.y>0?-1:1))return at;
                }
                return Next(i,d)??(steps?Next(i,Vector2.left)??Next(i,Vector2.right):null)??at;
            }
            var n=at.navigation;n.mode=Navigation.Mode.Explicit;
            n.selectOnUp=Down(Vector2.up);n.selectOnDown=Down(Vector2.down);
            n.selectOnLeft=steps?at:Next(i,Vector2.left)??at;n.selectOnRight=steps?at:Next(i,Vector2.right)??at;at.navigation=n;
        }
        void Unwire(){if(wired&&at)at.navigation=was;wired=false;}
        /// For the probe: every control the focus can come to from where it stands, with the way there (U, D, L, R), and
        /// those it cannot.
        internal static Dictionary<MenuSelectableElement,string> Routes()
        {
            var seen=new Dictionary<MenuSelectableElement,string>();if(!Drives||!me.at)return seen;seen[me.at]="";var todo=new Queue<MenuSelectableElement>();todo.Enqueue(me.at);
            while(todo.Count>0)
            {
                var e=todo.Dequeue();int i=me.live.IndexOf(e);if(i<0)continue;var spot=e.GetComponent<PadSpot>();var list=e.GetComponentInParent<PadList>();
                foreach(var (d,name) in new[]{(Vector2.up,"U"),(Vector2.down,"D"),(Vector2.left,"L"),(Vector2.right,"R")})
                {
                    if(d.x!=0&&spot&&spot.Step!=null)continue;MenuSelectableElement n;
                    if(me.hooks.OwnWiring){var w=e.navigation;n=(d.x>0?w.selectOnRight:d.x<0?w.selectOnLeft:d.y>0?w.selectOnUp:w.selectOnDown) as MenuSelectableElement;if(n&&!me.live.Contains(n))n=null;}
                    else n=(d.y!=0&&list?me.Next(i,d,list.transform):null)??me.Next(i,d)??(d.y!=0&&spot&&spot.Step!=null?me.Next(i,Vector2.left)??me.Next(i,Vector2.right):null);
                    if(n&&!seen.ContainsKey(n)){seen[n]=seen[e]+name;todo.Enqueue(n);}
                }
            }
            return seen;
        }
        internal static List<MenuSelectableElement> Controls=>me?me.live:new List<MenuSelectableElement>();
        // ---- the focus seen
        void Draw()
        {
            if(!at){if(frame)frame.gameObject.SetActive(false);return;}
            if(!frame||frame.parent!=page.transform)
            {
                if(frame)Destroy(frame.gameObject);frame=new GameObject("Pad focus",typeof(RectTransform)).GetComponent<RectTransform>();frame.SetParent(page.transform,false);
                frame.anchorMin=frame.anchorMax=frame.pivot=new Vector2(.5f,.5f);
                for(int i=0;i<4;i++)
                {
                    var side=new GameObject("Side",typeof(RectTransform),typeof(Image)).GetComponent<Image>();side.raycastTarget=false;var r=side.rectTransform;r.SetParent(frame,false);const float t=1.5f;
                    bool flat=i<2;r.anchorMin=new Vector2(i==3?1:0,i==1?1:0);r.anchorMax=new Vector2(i==2?0:1,i==0?0:1);r.pivot=new Vector2(.5f,.5f);r.sizeDelta=flat?new Vector2(t,t):new Vector2(t,-t);r.anchoredPosition=Vector2.zero;
                }
            }
            frame.gameObject.SetActive(true);if(frame.GetSiblingIndex()!=page.transform.childCount-1)frame.SetAsLastSibling();
            // Taken again here: the page may have moved it since the list was made.
            var b=Box(Shown(at));bool plate=at.GetComponent<PlateTarget>()||at.GetComponent<PadSpot>();float px=plate?2:4,py=plate?2:1;
            frame.position=page.transform.TransformPoint(b.center);frame.sizeDelta=new Vector2(b.width+2*px,b.height+2*py);
            var colour=new Color(1,1,1,.82f+.18f*Mathf.Sin(Time.unscaledTime*5));foreach(var side in frame.GetComponentsInChildren<Image>())side.color=colour;
        }
        void HideStock()
        {
            foreach(var box in FindObjectsOfType<MenuSelectionBox>())foreach(var g in box.GetComponentsInChildren<Graphic>(true))Hide(g);
            foreach(var top in FindObjectsOfType<MenuSelectionBoxTop>())foreach(var g in top.GetComponentsInChildren<Graphic>(true))Hide(g);
            void Hide(Graphic g){if(!g.enabled)return;g.enabled=false;if(!hidden.Contains(g))hidden.Add(g);}
        }
        void ShowStock()
        {
            // (The DJ's desk keeps the game's frame off by itself, and gives back what it took.)
            bool desk=page&&page.GetComponent<DjDesk>()&&page.isActiveAndEnabled;if(!desk)foreach(var g in hidden)if(g)g.enabled=true;hidden.Clear();
        }
        void Release()
        {
            if(!page&&hidden.Count==0&&!frame)return;
            Unwire();
            if(page)
            {
                foreach(var e in Elements(page))if(e&&e.GetComponent<PadSpot>())e.interactable=false;
                // The keyboard's walk over the page, as it is made whenever the page is.
                if(hooks&&!hooks.OwnWiring&&page.isActiveAndEnabled)page.WireVerticalNavigation();
            }
            ShowStock();if(frame)Destroy(frame.gameObject);frame=null;page=null;hooks=null;at=null;want=null;
        }
    }
    internal static class PadMenuNames
    {
        static readonly Func<MenuSelectableElement,string> ID=AccessTools.MethodDelegate<Func<MenuSelectableElement,string>>(AccessTools.PropertyGetter(typeof(MenuSelectableElement),"menuID"));
        static readonly Func<MenuPage,bool> Open=AccessTools.MethodDelegate<Func<MenuPage,bool>>(AccessTools.PropertyGetter(typeof(MenuPage),"isInteractable"));
        internal static string menuIDNow(this MenuSelectableElement e)=>ID(e);
        internal static bool isInteractableNow(this MenuPage p)=>Open(p);
    }
}
