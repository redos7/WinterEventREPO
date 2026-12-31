using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
namespace StarlightCabaret
{
    // The host's desk «Ведущий» and the operator's desk (2.25): a control panel on the stock pop-up page, made of the
    // game's own buttons, font and slider sprites (DeskKit). A bar along the top says what the evening is doing on every
    // section (rooms and their clocks, the screen with its timeline and hall volume, the light, the hall) and holds the
    // screen's play/pause; under it the sections: «Комнаты» (the rooms as cards over their live pictures, the teams as
    // chips; DeskRooms.cs), «Люди», «Сцена»
    // (the screen's queue of YouTube and Plex, the film posters, the light) and «Очки». Opened from the pause menu (Esc)
    // by a player who has the role; the server checks the role again on every command.
    internal sealed partial class QuestConsole : MonoBehaviour
    {
        internal enum Section{People,Stage,Scores,Shop,Camera,Rooms,Karaoke,History,Party,Ask,Tree}
        static readonly HarmonyLib.AccessTools.FieldRef<MenuPage,MenuPage> Under=HarmonyLib.AccessTools.FieldRefAccess<MenuPage,MenuPage>("pageUnderThisPage");
        static readonly HarmonyLib.AccessTools.FieldRef<MenuManager,MenuPage> Current=HarmonyLib.AccessTools.FieldRefAccess<MenuManager,MenuPage>("currentMenuPage");
        // Menu units: the panel takes nearly all of the menu canvas (about 720 by 405).
        const float W=700,H=396,Top=34,Bar=48,Main=Top+Bar+8,Foot=H-30;
        MenuPagePopUp popup;MenuPage page;DeskKit kit;RectTransform layer;CanvasGroup beneath;float beneathAlpha,opened;bool host;
        Section section;static Section lastHost=Section.Rooms;
        readonly Dictionary<Section,RectTransform> roots=new Dictionary<Section,RectTransform>();
        readonly List<(Section section,MenuButton button)> tabs=new List<(Section,MenuButton)>();
        TextMeshProUGUI title,hall,notice,question;MenuButton back,fireworks;
        DeskFader duration;
        static int showSeconds=HallFireworks.DefaultSeconds;
        const int DurationSteps=HallFireworks.MaxSeconds-HallFireworks.MinSeconds;
        static int SecondsAt(float f)=>HallFireworks.MinSeconds+Mathf.RoundToInt(f*DurationSteps);
        internal static QuestConsole Shown;
        internal static bool DeskOpen=>Shown&&Shown.isActiveAndEnabled;
        /// A field of the desk has the keyboard: Esc lets go of the field instead of closing the desk.
        internal static bool Typing=>DeskField.Typing!=null||Time.frameCount-DeskField.ReleasedFrame<=2;
        bool direct;
        /// `direct`: from the world by the role's key (RoleDesk): leaving the desk leaves the pause page under it as well.
        internal static void Open(string role,bool direct=false)
        {
            bool host=role=="host";if(direct)RoleDesk.Under();
            MenuManager.instance.PagePopUp(host?L.T("Ведущий"):L.T("Оператор"),Color.white,"",L.T("Назад"),false);
            var popup=MenuPagePopUp.instance;var desk=popup.gameObject.AddComponent<QuestConsole>();Shown=desk;
            desk.host=host;desk.popup=popup;desk.direct=direct;desk.section=host?lastHost:Section.Camera;
            desk.Arrange();
            var pad=PadPage.On(popup);pad.Start=desk.PadStart;pad.Back=desk.PadBack;pad.Turn=desk.Turn;
            pad.Tab=by=>{if(desk.tabs.Count<2)return;int at=desk.tabs.FindIndex(t=>t.section==desk.section);if(at<0)at=desk.tabs.FindIndex(t=>t.section==Section.Scores);desk.Show(desk.tabs[(at+by+desk.tabs.Count)%desk.tabs.Count].section);PadMenu.Want(desk.PadStart);};
            desk.Show(desk.section);
            if(direct)CabaretPauseMenu.SetAction(desk.back,L.T("Назад"),desk.Leave);
        }
        bool leaving;
        internal void Leave(){if(leaving)return;leaving=true;if(direct)MenuManager.instance.PageCloseAll();else popup.ButtonEvent();}
        /// The role's key: only while the desk itself is on top (not under a prompt of the game).
        internal void CloseTop(){if(RoleDesk.Top(page))Leave();}
        static void Do(JObject command)=>NativeCabaretClient.QuestAction(new JObject{{"action","quest"},{"command",command}});
        static void Role(string action,int actor)=>NativeCabaretClient.QuestAction(new JObject{{"action",action},{"actor",actor}});
        // ---- the frame
        void Arrange()
        {
            page=popup.GetComponent<MenuPage>();CabaretMenuPointer.OwnPage(page);
            kit=new DeskKit(page,popup.okButton,popup.bodyTextMesh.font);
            popup.bodyTextMesh.text="";popup.bodyTextMesh.raycastTarget=false;
            var panel=popup.transform.Find("Panel") as RectTransform;
            if(panel){panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,W/panel.localScale.x);panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,H/panel.localScale.y);}
            // The stock title keeps the page's name (what the probes and the game's navigation read) but is not drawn:
            // the desk writes its own, smaller, at the left of the tab line.
            var header=page.menuHeader;header.transform.localScale=Vector3.zero;
            layer=new GameObject("Host desk",typeof(RectTransform)).GetComponent<RectTransform>();layer.SetParent(popup.transform,false);
            layer.anchorMin=layer.anchorMax=layer.pivot=new Vector2(.5f,.5f);layer.sizeDelta=new Vector2(W,H);layer.anchoredPosition=Vector2.zero;
            // Children are placed from the top-left corner: the layer's pivot is moved there.
            layer.pivot=new Vector2(0,1);layer.anchoredPosition=new Vector2(-W/2,H/2);
            title=kit.Text("Desk title",layer,16,17,130,20,21,Color.white);title.font=header.font;title.text=host?L.T("ВЕДУЩИЙ"):L.T("ОПЕРАТОР");
            hall=kit.Text("Hall count",layer,W-250,17,234,15,13.5f,DeskKit.Ink,TextAlignmentOptions.Right);
            BuildTabs();
            if(host)BuildHostBar();else BuildOperatorBar();
            back=popup.okButton;back.transform.SetParent(layer,false);back.maxWidth=float.PositiveInfinity;back.transform.localScale=Vector3.one*.74f;kit.Place(back,16,Foot+14);
            float left=110;
            if(host&&HallFireworks.Supported)
            {
                fireworks=kit.Button(layer,L.T("Фейерверк"),LaunchFireworks,.63f);
                left+=kit.Place(fireworks,left,Foot+14)+30;
                if(HallFireworks.Adjustable)
                {
                    duration=new DeskFader(kit,layer,"Firework duration",L.T("Время"),left,Foot+7,184,14,47,DurationSteps,
                        ()=>(showSeconds-HallFireworks.MinSeconds)/(float)DurationSteps,
                        f=>showSeconds=SecondsAt(f),f=>SecondsAt(f)+L.T(" с"),readout:48);
                    left+=194;
                }
            }
            notice=kit.Text("Desk notice",layer,left,Foot+14,W-left-16,15,12.5f,DeskKit.Dim,TextAlignmentOptions.Right);
            // (2.34.30) What a «Точно?» will do has the whole footer beside «Назад», two lines of it (Notice).
            question=kit.Text("Desk question",layer,110,Foot+14,W-110-16,28,12,DeskKit.Gold);question.textWrappingMode=TextWrappingModes.Normal;
            question.enableAutoSizing=true;question.fontSizeMin=9.5f;question.fontSizeMax=12;question.lineSpacing=-12;DeskKit.Show(question,false);
            opened=Time.unscaledTime;
            var under=Under(page);beneath=under?under.GetComponent<CanvasGroup>():null;if(beneath){beneathAlpha=beneath.alpha;beneath.alpha=0;}
        }
        void LaunchFireworks()
        {
            if(HallFireworks.Remaining>0)return;
            var command=new JObject{{"do","fireworks"}};
            if(duration!=null&&HallFireworks.Adjustable)command["seconds"]=showSeconds;
            Do(command);
        }
        void BuildTabs()
        {
            var choices=host?new List<(Section,string)>{(Section.Rooms,L.T("Комнаты")),(Section.People,L.T("Люди")),(Section.Stage,L.T("Сцена")),(Section.Scores,L.T("Очки"))}:new List<(Section,string)>{(Section.Camera,L.T("Камеры"))};
            if(host&&ShopSupported)choices.Add((Section.Shop,L.T("Лавка")));
            if(host&&TreeSupported)choices.Add((Section.Tree,L.T("Ёлка")));
            // 2.31: the karaoke evening, on a world that has it.
            if(host&&Karaoke.Supported)choices.Add((Section.Karaoke,L.T("Караоке")));
            float x=150;
            foreach(var (s,label) in choices)
            {
                var b=kit.Button(layer,label,()=>Show(s),.62f);float bw=kit.Place(b,x,17);tabX[s]=(x,bw);x+=bw+18;tabs.Add((s,b));
            }
            // The two keys that go from section to section stand at the two ends of the line, as on the device in the hand.
            if(tabs.Count>1){for(int i=0;i<2;i++)ends[i]=EndCap(i,i==0?"Key to the left":"Key to the right",i==0?150-EndRoom:x-10);x+=EndRoom-6;SayEnds();}
            // The hall count at the right starts after the last section name.
            if(hall&&x-6>W-250)DeskKit.Put(hall.rectTransform,x-6,17-7.5f-6,W-16-(x-6),27);
        }
        const float EndSize=.6f,EndRoom=44*EndSize+7;readonly TextMeshProUGUI[] ends=new TextMeshProUGUI[2];readonly Image[] endFrame=new Image[2],endMouse=new Image[2];int endsSaid=-1;
        TextMeshProUGUI EndCap(int i,string name,float x)
        {
            // The device's own hint, 44 by 30 made a little smaller: the same frame, the same letter in the same face, the same mouse.
            const float s=EndSize;endFrame[i]=DeskKit.Box(name+" frame",layer,x,17-15*s,44*s,30*s,DeskKit.Ink);endFrame[i].sprite=EveningInk.Frame;
            endMouse[i]=DeskKit.Box(name+" mouse",layer,x+7*s,17-10.5f*s,15*s,21*s,DeskKit.Ink);endMouse[i].sprite=EveningInk.Mouse(2);
            var t=kit.Text(name,layer,x,17,44*s,30*s,23*s,DeskKit.Ink,TextAlignmentOptions.Center);t.font=EveningDevice.Face();return t;
        }
        /// As the last device used has them: Q and E, the mouse's two side buttons, the pad's bumpers.
        void SayEnds()
        {
            if(!ends[0])return;int how=Pad.On?2+(int)Pad.Kind:EveningDevice.ByMouse?1:0;if(how==endsSaid)return;endsSaid=how;
            for(int i=0;i<2;i++)
            {
                DeskKit.Say(ends[i],how>1?Pad.Word(i==0?"leftShoulder":"rightShoulder"):how==1?i==0?"4":"5":i==0?"Q":"E");
                endMouse[i].enabled=how==1;ends[i].margin=how!=1?Vector4.zero:new Vector4(20*EndSize,0,0,0);
            }
        }
        /// Q or E is down on a desk with sections: it turned the section, and its letter begins no search (RoleDesk.Held).
        internal static bool Turning
        {
            get
            {
                if(!DeskOpen||Shown.tabs.Count<2)return false;var keys=UnityEngine.InputSystem.Keyboard.current;
                return Input.GetKey(KeyCode.Q)||Input.GetKey(KeyCode.E)||keys!=null&&(keys.qKey.isPressed||keys.eKey.isPressed);
            }
        }
        readonly Dictionary<Section,(float x,float w)> tabX=new Dictionary<Section,(float,float)>();Image tabMark;
        RectTransform Root(Section s)
        {
            if(roots.TryGetValue(s,out var r)&&r)return r;
            r=DeskKit.Node(s+" section",layer,0,0,W,H);roots[s]=r;
            switch(s)
            {
                case Section.People:BuildPeople(r);break;
                case Section.Stage:BuildStage(r);break;
                case Section.Scores:BuildScores(r);break;
                case Section.Shop:BuildShop(r);break;
                case Section.Tree:BuildTree(r);break;
                case Section.Rooms:BuildRooms(r);break;
                case Section.Karaoke:BuildKaraoke(r);break;
                case Section.History:BuildHistory(r);break;
                case Section.Party:BuildParty(r);break;
                case Section.Ask:BuildAsk(r);break;
                default:BuildCamera(r);break;
            }
            return r;
        }
        /// Section names in Russian; translated when shown (the language can change while the game runs).
        static readonly Dictionary<Section,string> Names=new Dictionary<Section,string>{{Section.People,"Люди"},{Section.Ask,"Опрос и избранное"},{Section.Stage,"Сцена"},{Section.Scores,"Очки"},{Section.Shop,"Лавка"},{Section.Tree,"Большая ёлка"},{Section.Camera,"Камеры"},{Section.Karaoke,"Караоке"},{Section.History,"История очков"},{Section.Rooms,"Комнаты"},{Section.Party,"Прятки и салки"}}; // loc:keep (L.T in Show)
        internal void Show(Section s)
        {
            if(DeskField.Typing!=null)DeskField.Typing.Focus(false);
            section=s;if(host)lastHost=s;ask.Clear();Hint="";
            if(s!=Section.Rooms)StopPreviews();
            foreach(var kv in roots)if(kv.Value)DeskKit.Show(kv.Value,kv.Key==s);
            var root=Root(s);DeskKit.Show(root,true);
            var lit=s is Section.History or Section.Party or Section.Ask?Section.Scores:s;foreach(var (t,b) in tabs)DeskKit.Colour(b,t==lit?DeskKit.Gold:new Color(.7f,.76f,.82f));
            // The section's name underlined in gold: which one is open, read at a glance.
            if(tabX.TryGetValue(lit,out var at)&&tabs.Count>1){if(!tabMark)tabMark=DeskKit.Box("Tab mark",layer,0,27,10,2,DeskKit.Gold);DeskKit.Put(tabMark.rectTransform,at.x,27.5f,at.w,2);}
            page.menuHeader.text=(host?L.T("ВЕДУЩИЙ · "):L.T("ОПЕРАТОР · "))+L.T(Names[s]);
            Refresh(true);Wire();if(s is Section.History or Section.Party or Section.Ask)PadMenu.Want(PadStart);
        }
        void Wire()
        {
            page.WireVerticalNavigation();
            var box=page.GetComponentInChildren<MenuSelectionBox>(true);if(box)box.transform.SetAsLastSibling();
            if(ghost)ghost.transform.SetAsLastSibling();
        }
        // A page that is only hidden (not destroyed) must not keep the room pictures' camera and textures either.
        void OnDisable()=>StopPreviews();
        void OnDestroy(){StopPreviews();if(beneath)beneath.alpha=beneathAlpha;if(DeskField.Typing!=null)DeskField.Typing.Focus(false);if(Shown==this)Shown=null;}
        // ---- every frame
        float nextRefresh;readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();
        /// What the four-a-second rewrite costs (for the probe): count, total and worst, in milliseconds.
        internal static int RefreshCount;internal static float RefreshTotalMs,RefreshMaxMs;
        void Update()
        {
            // Covered by another page (a prompt) or no longer shown: the room pictures stop and free their textures.
            if(!popup||Current(MenuManager.instance)!=page){if(previews!=null)StopPreviews();return;}
            Keys();
            duration?.Frame();
            if(host)FrameHostBar();else FrameOperatorBar();
            switch(section)
            {
                case Section.People:FramePeople();break;
                case Section.Stage:FrameStage();break;
                case Section.Scores:FrameScores();break;
                case Section.Shop:FrameShop();break;
                case Section.Tree:FrameTree();break;
                case Section.Rooms:FrameRooms();break;
                case Section.Karaoke:FrameKaraoke();break;
                case Section.History:FrameHistory();break;
                case Section.Party:FrameParty();break;
                case Section.Ask:FrameAsk();break;
                default:FrameCamera();break;
            }
            FrameDrag();
            if(ask.Lapsed&&!DeskKit.Held){ask.Clear();Refresh(true);}
            // The words are rewritten a few times a second; while the mouse is held nothing is rebuilt under it.
            if(!DeskKit.Held&&Time.unscaledTime>=nextRefresh){nextRefresh=Time.unscaledTime+.25f;clock.Restart();Refresh(false);clock.Stop();
                float ms=(float)clock.Elapsed.TotalMilliseconds;RefreshCount++;RefreshTotalMs+=ms;if(ms>RefreshMaxMs)RefreshMaxMs=ms;}
            Notice();
        }
        void Keys()
        {
            SayEnds();if(Typing)return;
            var keys=UnityEngine.InputSystem.Keyboard.current;
            bool Down(KeyCode legacy,UnityEngine.InputSystem.Key key)=>Input.GetKeyDown(legacy)||keys!=null&&keys[key].wasPressedThisFrame;
            if(!SemiFunc.NoTextInputsActive())return;
            for(int i=0;i<tabs.Count&&i<9;i++)
                if(tabs.Count>1&&(Down(KeyCode.Alpha1+i,UnityEngine.InputSystem.Key.Digit1+i)||Down(KeyCode.Keypad1+i,UnityEngine.InputSystem.Key.Numpad1+i))&&tabs[i].section!=section){Show(tabs[i].section);return;}
            // Q and E, the mouse's two side buttons: the section before and the one after, round and round (a pad's bumpers: PadPage.Tab).
            var mouse=UnityEngine.InputSystem.Mouse.current;
            int side=tabs.Count<2?0:mouse!=null&&mouse.backButton.wasPressedThisFrame?-1:mouse!=null&&mouse.forwardButton.wasPressedThisFrame?1:0;bool byMouse=side!=0;if(tabs.Count>1&&!byMouse)side=Down(KeyCode.Q,UnityEngine.InputSystem.Key.Q)?-1:Down(KeyCode.E,UnityEngine.InputSystem.Key.E)?1:0;
            if(side!=0)
            {
                EveningDevice.ByMouse=byMouse;SayEnds();int now=tabs.FindIndex(t=>t.section==section);if(now<0)now=tabs.FindIndex(t=>t.section==Section.Scores);
                Show(tabs[(now+side+tabs.Count)%tabs.Count].section);return;
            }
            // PgUp/PgDn: the room cards, the list or the posters of the section a page on.
            int turn=Down(KeyCode.PageDown,UnityEngine.InputSystem.Key.PageDown)?1:Down(KeyCode.PageUp,UnityEngine.InputSystem.Key.PageUp)?-1:0;
            if(turn!=0)Turn(turn);
            if(tabs.Count>1&&Down(KeyCode.Tab,UnityEngine.InputSystem.Key.Tab))
            {
                bool shift=Input.GetKey(KeyCode.LeftShift)||keys!=null&&keys.leftShiftKey.isPressed;
                int at=tabs.FindIndex(t=>t.section==section);Show(tabs[(at+(shift?tabs.Count-1:1))%tabs.Count].section);
            }
        }
        // ---- the gamepad (2.34.34): where it starts on each section, what Back closes before the desk itself
        Transform PadStart()
        {
            switch(section)
            {
                case Section.Rooms:return roomPicked>=0?roomDetail:grid;
                case Section.People:return picked!=0?(assignChips.Count>0?assignChips[0].Rect:pickRoot):rosterRows.Area;
                case Section.Scores:return scoreRows.Area;
                case Section.Camera:return cameraRows.Area;
                default:return roots[section];
            }
        }
        bool PadBack()
        {
            if(ask.Asked!=null){ask.Clear();Refresh(true);return true;}
            if(section==Section.Rooms&&roomPicked>=0){PickRoom(-1);return true;}
            if(section==Section.People&&picked!=0){string was=picked.ToString();picked=0;Refresh(true);PadMenu.Want(()=>rosterRows.At(was)??rosterRows.Area);return true;}
            if(section is Section.History or Section.Party or Section.Ask){Show(Section.Scores);PadMenu.Want(PadStart);return true;}
            return false;
        }
        void Turn(int turn)
        {
            switch(section)
            {
                case Section.People:peopleRows.Scroll(turn*12);break;
                case Section.Stage:TurnFilms(turn);break;
                case Section.Karaoke:
                    if(DeskKit.Over(kAsks.Area))kAsks.Page(turn);
                    else if(kTab==1)PickSong(turn);
                    else (kTab==2?kResults:kSongs).Page(turn);
                    break;
                case Section.Scores:scoreRows.Scroll(turn*12);break;
                case Section.History:historyRows.Scroll(turn*12);break;
                case Section.Party:partyRows.Page(turn);break;
                case Section.Camera:cameraRows.Scroll(turn*12);break;
                case Section.Rooms:if(roomPicked>=0)StepRoom(turn);else TurnRooms(turn);break;
            }
        }
        void Refresh(bool force)
        {
            if(host){RefreshHostBar();MarkWishes();}else RefreshOperatorBar();
            if(fireworks)
            {
                int seconds=Mathf.CeilToInt(HallFireworks.Remaining);
                DeskKit.Relabel(fireworks,seconds>0?L.T("Салют · ")+seconds+L.T(" с"):L.T("Фейерверк"));
                DeskKit.Colour(fireworks,seconds>0?DeskKit.Dim:DeskKit.Gold);
                kit.Place(fireworks,110,Foot+14);
            }
            switch(section)
            {
                case Section.People:RefreshPeople(force);break;
                case Section.Stage:RefreshStage(force);break;
                case Section.Scores:RefreshScores(force);break;
                case Section.Shop:RefreshShop(force);break;
                case Section.Tree:RefreshTree(force);break;
                case Section.Rooms:RefreshRooms(force);break;
                case Section.Karaoke:RefreshKaraoke(force);break;
                case Section.History:RefreshHistory(force);break;
                case Section.Party:RefreshParty();break;
                case Section.Ask:RefreshAsk();break;
                default:RefreshCamera(force);break;
            }
        }
        // ---- the line at the bottom: why a command did nothing, what a «Точно?» will do, or a hint
        readonly TwoPress ask=new TwoPress();string confirming=>ask.Asked;string confirmWhat;internal string Hint="";
        /// A destructive command asks once more on the same button; the line at the bottom spells out what it will do.
        void Confirmed(string key,string what,Action action)
        {
            bool again=ask.Asking(key);if(ask.Press(key))action();else if(!again)confirmWhat=what;
            Refresh(true);
        }
        bool Asking(string key)=>ask.Asking(key);
        string Sure(string key,string label)=>ask.Asking(key)?L.T("Точно?"):label;
        void Notice()
        {
            // The question comes before anything else said here: it is what the next press will do.
            bool asking=confirming!=null;DeskKit.Show(question,asking);DeskKit.Show(notice,!asking);
            if(fireworks)DeskKit.Show(fireworks,!asking);duration?.Visible(!asking);
            if(asking){DeskKit.Say(question,L.T("Ещё раз «Точно?» — ")+confirmWhat+" ("+Mathf.CeilToInt(ask.Left)+L.T(" с)"));return;}
            float since=Time.unscaledTime-NativeCabaretClient.LastErrorAt;
            string say=NativeCabaretClient.LastErrorAt>opened&&since<5?(section==Section.Karaoke?Karaoke.Refusal(NativeCabaretClient.LastError):null)??Refusal(NativeCabaretClient.LastError):"";
            if(say.Length==0&&Time.unscaledTime<ScreenConsole.InputErrorUntil)say=ScreenConsole.InputError;
            if(say.Length==0&&duration!=null&&(duration.Dragging||DeskKit.Over(duration.Area)))
            {
                DeskKit.Say(notice,L.T("Длительность следующего салюта · 8–60 с"));
                DeskKit.Tint(notice,DeskKit.Gold);
                return;
            }
            if(say.Length==0&&fireworks&&(HallFireworks.Remaining>0||DeskKit.Over((RectTransform)fireworks.transform)))
            {
                DeskKit.Say(notice,HallFireworks.Remaining>0?(Pad.On?L.T("Смотрите вверх над сценой · ")+Pad.Word("buttonEast")+L.T(" — закрыть"):L.T("Смотрите вверх над сценой · Esc — закрыть")):L.T("Салют над сценой · ")+(duration!=null?showSeconds:HallFireworks.DefaultSeconds)+L.T(" с"));
                DeskKit.Tint(notice,DeskKit.Gold);
                return;
            }
            Color tone=DeskKit.Hot;
            if(say.Length==0){say=Hint.Length>0?Hint:Idle();tone=DeskKit.Dim;}
            DeskKit.Say(notice,say);DeskKit.Tint(notice,tone);
        }
        static string PadIdle(bool tabbed)=>(tabbed?Pad.Word("leftShoulder")+"/"+Pad.Word("rightShoulder")+L.T(" — разделы · "):"")+Pad.Word("leftTrigger")+"/"+Pad.Word("rightTrigger")+L.T(" — страницы · ")+Pad.Word("buttonEast")+L.T(" — закрыть");
        string Idle()=>Pad.On&&!dragLive?PadIdle(tabs.Count>1):duration!=null&&!dragLive?L.T("Tab — разделы · PgUp/PgDn — страницы · Esc — закрыть"):dragLive?L.T("Отпустите над карточкой комнаты или командой"):tabs.Count>1?"1–"+tabs.Count+L.T(" или Tab — разделы · колесо, PgUp/PgDn — страницы · Esc — закрыть"):L.T("колесо, PgUp/PgDn — список · Esc — закрыть");
        // ---- dragging a team chip onto a room, a player onto a team
        object dragged;string dragLabel;Vector2 dragFrom;bool dragLive;TextMeshProUGUI ghost;
        readonly List<(RectTransform rect,Func<object,bool> accepts,Action<object> drop)> targets=new List<(RectTransform,Func<object,bool>,Action<object>)>();
        internal void Target(RectTransform rect,Func<object,bool> accepts,Action<object> drop)=>targets.Add((rect,accepts,drop));
        internal void BeginDrag(object payload,string label){dragged=payload;dragLabel=label;dragFrom=DeskKit.Local(layer);dragLive=false;}
        /// The target under the pointer that takes what is dragged (null: none).
        internal RectTransform DropOver=>dragLive?targets.FirstOrDefault(t=>t.rect&&t.rect.gameObject.activeInHierarchy&&DeskKit.Over(t.rect)&&t.accepts(dragged)).rect:null;
        internal bool DraggingNow=>dragLive;internal object DraggedNow=>dragLive?dragged:null;
        void FrameDrag()
        {
            if(dragged==null){if(ghost)DeskKit.Show(ghost,false);return;}
            var at=DeskKit.Local(layer);
            if(DeskKit.Held)
            {
                if(!dragLive&&(at-dragFrom).magnitude>6){dragLive=true;kit.Tick();}
                if(dragLive)
                {
                    if(!ghost){ghost=kit.Text("Drag ghost",layer,0,0,220,14,12,DeskKit.Gold);ghost.fontStyle=FontStyles.Bold;}
                    DeskKit.Show(ghost,true);ghost.transform.SetAsLastSibling();DeskKit.Say(ghost,"→ "+dragLabel);
                    ghost.rectTransform.anchoredPosition=new Vector2(at.x+10,at.y+6);
                }
                return;
            }
            var over=targets.FirstOrDefault(t=>t.rect&&t.rect.gameObject.activeInHierarchy&&DeskKit.Over(t.rect)&&t.accepts(dragged));
            if(dragLive&&over.rect){kit.Click();over.drop(dragged);}
            dragged=null;dragLive=false;if(ghost)DeskKit.Show(ghost,false);
        }
        // ---- words
        internal static string Refusal(string code)
        {
            if(BarWorld.Refusal(code) is {} bar)return bar;
            switch(code)
            {
                case "team_too_small":return L.T("В команде слишком мало игроков для этой комнаты");
                case "team_too_large":return L.T("Команда не помещается в эту комнату");
                case "empty_team":return L.T("В этой команде никого нет");
                case "room_busy":return L.T("Комната занята");
                case "team_is_playing":return L.T("Команда сейчас в комнате");
                case "train_full":return L.T("В поезде не хватает мест");
                case "no_free_team":return L.T("Нет команд, которые можно посадить в поезд");
                case "train_away":return L.T("Поезд не на перроне — дождитесь его");
                case "voyage_running":return L.T("Идёт «Ночной рейс» — поезд занят");
                case "hunt_running":return L.T("Поиск уже идёт");
                case "hunt_changed":return L.T("Поиск уже изменился");
                case "hunt_idle":return L.T("Поиск сейчас не идёт");
                case "party_running":return L.T("Сначала завершите прятки или салки");
                case "party_mode":return L.T("Выберите игру");
                case "party_seconds":return L.T("Проверьте длительность раунда");
                case "party_signup":return L.T("Запись на игру закрыта");
                case "party_players":return L.T("Проверьте число участников и свободные места");
                case "party_ineligible":return L.T("Для игры нужно быть на ногах в усадьбе");
                case "party_catch":return L.T("Сейчас нельзя ловить этого игрока");
                case "party_miss":return L.T("Подойдите ближе и посмотрите на игрока");
                case "no_hiding_places":return L.T("Сейчас некуда прятать — попробуйте ещё раз");
                case "too_many_teams":return L.T("Получается больше восьми команд — увеличьте размер");
                case "fireworks_duration":return L.T("Выберите от 8 до 60 секунд");
                case "fireworks_running":return L.T("Салют уже идёт");
                case "new_year_soon":return L.T("До Нового года меньше двух минут: ёлка зажжётся сама");
                case "tree_busy":return L.T("Ёлку уже зажигают");
                case "host_required":return L.T("Нужна роль ведущего");
                case "coins_none":return L.T("У игрока нет монет — забирать нечего");
                case "coins_wallet_full":return L.T("Кошелёк полон (999 монет)");
                case "coins_too_fast":return L.T("Монеты — не так часто: подождите пару секунд");
                case "invalid_coins":return L.T("Монет за раз: до 100 игроку, до 10 каждому всем");
                case "title_too_long":return L.T("Титул — до 24 знаков");
                case "title_too_fast":return L.T("Титулы — не так часто: подождите несколько секунд");
                case "invalid_title":return L.T("В титуле нет знаков, которые можно показать");
                case "operator_required":return L.T("Нужна роль оператора");
                case "target_not_joined":case "not_joined":return L.T("Игрок уже вышел");
                default:return VisitRefusal(code)??JailRefusal(code)??TimeRefusal(code)??HallLightScenes.Refusal(code)??ScreenConsole.Refusal(code)??ShopRefusal(code)??L.T("Сервер отказал: ")+code;
            }
        }
        static string Clock(int seconds)=>(Math.Max(0,seconds)/60)+":"+(Math.Max(0,seconds)%60).ToString("00");
        static string Name(int actor){string name=NativeCabaretClient.NameFor(actor);name=string.IsNullOrWhiteSpace(name)?L.T("Игрок ")+actor:name;return name.Replace('\n',' ').Replace('\r',' ').Replace('\t',' ');}
        /// «1 гость», «3 гостя», «43 гостя», «11 гостей»: n and the word in the form Russian wants after it.
        static string Num(int n,string one,string few,string many){int t=Math.Abs(n)%100,u=t%10;return n+" "+(t>10&&t<20?many:u==1?one:u>=2&&u<=4?few:many);}
        static string Short(string text,int most)=>text==null?"":text.Length<=most?text:text.Substring(0,most-1)+"…";
        static bool Matches(string name,string filter)=>filter.Length==0||(name??"").IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0;
        // The evening's level, in the order the segments show it; a server without levels says nothing of it.
        static readonly string[] Levels={"easy","normal","hard"};
        static readonly string[] LevelWords={L.T("лёгкий"),L.T("обычный"),L.T("сложный")};
        static int LevelOf(JToken level){int at=Array.IndexOf(Levels,(string)level);return at<0?1:at;}
        static string LevelTag(JToken level)=>level==null||LevelOf(level)==1?"":" · "+LevelWords[LevelOf(level)];
        static JObject[] Teams=>(NativeCabaretClient.Quest?["teams"] as JArray)?.Cast<JObject>().ToArray()??new JObject[0];
        static JObject[] Players=>(NativeCabaretClient.World?["players"] as JArray)?.Cast<JObject>().ToArray()??new JObject[0];
        static int TeamOf(JObject[] teams,int actor){foreach(var t in teams)if(((JArray)t["members"]).Any(m=>(int)m==actor))return (int)t["id"];return 0;}
        static string TeamLabel(JObject[] teams,int id){string name=(string)teams.FirstOrDefault(t=>(int)t["id"]==id)?["name"];return string.IsNullOrEmpty(name)?L.T("команда ")+id:name;}
        static string RoomTitle(JToken wing){if(Prison.Title(wing) is string mine)return mine;var defs=NativeCabaretClient.QuestDefs;var rooms=defs?["rooms"] as JArray;return rooms!=null&&wing!=null&&wing.Type==JTokenType.Integer&&(int)wing>=0&&(int)wing<rooms.Count?(string)rooms[(int)wing]["title"]:null;}
        // The game's own text prompt, on top of this page; confirming returns here (a team's name, an exact time).
        internal static void Ask(string title,string current,Action<string> done,string confirm=null,int most=40)
        {
            confirm??=L.T("Найти");
            MenuManager.instance.PagePopUpTextInput(title,null,Color.white,title,null,current??"",confirm,null,false,most,true,text=>done((text??"").Trim()),null);
            var prompt=MenuPagePopUpTextInput.instance;if(!prompt||!prompt.backButton)return;
            foreach(var localizer in prompt.backButton.GetComponentsInChildren<LocalizationChangedEvent>(true))DestroyImmediate(localizer);
            prompt.backButton.buttonTextString=L.T("Назад");prompt.backButton.GetComponentInChildren<TextMeshProUGUI>(true).text=L.T("Назад");
        }
        static void Rename(int team,string current)=>Ask(L.T("Название команды ")+team,current,text=>Do(new JObject{{"do","rename"},{"team",team},{"name",text}}),L.T("Готово"),24);
        /// For the probe: the section, its texts and buttons, and any two buttons that overlap.
        internal static string Describe()
        {
            var d=Shown;if(!d)return "closed";
            var buttons=d.layer.GetComponentsInChildren<MenuButton>().Where(b=>b.isActiveAndEnabled).ToArray();
            Rect Of(RectTransform r){var c=new Vector3[4];r.GetWorldCorners(c);var a=d.layer.InverseTransformPoint(c[0]);var b=d.layer.InverseTransformPoint(c[2]);return Rect.MinMaxRect(a.x,a.y,b.x,b.y);}
            var boxes=buttons.Select(b=>(name:b.buttonTextString,rect:Of((RectTransform)b.transform))).ToList();int overlaps=0;var said=new List<string>();
            for(int i=0;i<boxes.Count;i++)for(int j=i+1;j<boxes.Count;j++){var a=boxes[i].rect;var b=boxes[j].rect;var o=Rect.MinMaxRect(Mathf.Max(a.xMin,b.xMin),Mathf.Max(a.yMin,b.yMin),Mathf.Min(a.xMax,b.xMax),Mathf.Min(a.yMax,b.yMax));
                if(o.width>1&&o.height>1){overlaps++;if(said.Count<4)said.Add(boxes[i].name+"×"+boxes[j].name);}}
            int cut=d.layer.GetComponentsInChildren<TextMeshProUGUI>().Count(t=>{if(!t.isActiveAndEnabled||t.text.Length==0)return false;t.ForceMeshUpdate();return t.isTextTruncated;});
            return d.section+" buttons "+buttons.Length+" overlaps "+overlaps+(said.Count>0?" ("+string.Join(", ",said)+")":"")+" cut texts "+cut;
        }
    }
}
