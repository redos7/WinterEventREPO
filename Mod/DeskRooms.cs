using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace StarlightCabaret
{
    internal sealed partial class QuestConsole
    {
        // ======== «Комнаты» (2.30, host only): every quest room at once, a wall of small live pictures with the room's
        // name, state and people on each; a press on one enlarges it (a bigger picture, who is inside, the time, the
        // mistakes and hint, and the room's own commands from «Вечер»). The pictures exist only while this section is
        // open: leaving it, or closing the desk, destroys the camera and frees every texture (RoomPreviews).
        sealed class RoomView{internal int Index=-1;internal RectTransform Rect;internal Image Edge,Bar;internal RawImage Picture;internal TextMeshProUGUI Title,State,Count,Blank;}
        const int ViewColumns=6,ViewRows=4;const float ViewGap=6,ViewW=105,ViewH=59,ViewsX=12+(W-24-(ViewColumns*ViewW+(ViewColumns-1)*ViewGap))/2;
        readonly List<RoomView> roomViews=new List<RoomView>();RectTransform viewGrid,roomDetail;TextMeshProUGUI viewsCaption;MenuButton viewsPrev,viewsNext;int viewPage;string viewShape;static int roomPicked=-1;RoomView hoveredView;
        RawImage bigPicture;Image bigEdge;TextMeshProUGUI bigBlank,dTitle,dState,dTeam,dPeople,dTime,dMore,dLast,dView;MenuButton dBack,dPrev,dNext,dStart,dHint,dSkip,dGo,dHome;readonly Dictionary<MenuButton,DeskPlate> dPlates=new Dictionary<MenuButton,DeskPlate>();TextMeshProUGUI dVisit;string dLaid,dVisitLaid;
        RoomPreviews previews;
        int RoomCount=>((NativeCabaretClient.QuestDefs?["rooms"]) as JArray)?.Count??0;
        int ViewPages=>Math.Max(1,(RoomCount+ViewColumns*ViewRows-1)/(ViewColumns*ViewRows));
        static int WingOf(JObject p)=>p?["wing"]!=null&&p["wing"].Type==JTokenType.Integer?(int)p["wing"]:-1;
        void BuildRooms(RectTransform root)
        {
            viewsCaption=kit.Text("Rooms caption",root,14,Main+7,460,11,10.5f,DeskKit.Dim);
            viewsNext=kit.Button(root,"→",()=>TurnViews(1),.5f);viewsPrev=kit.Button(root,"←",()=>TurnViews(-1),.5f);
            kit.Place(viewsNext,W-26,Main+7);kit.Place(viewsPrev,W-56,Main+7);
            viewGrid=DeskKit.Node("Room previews",root,ViewsX,Main+16,ViewColumns*ViewW+(ViewColumns-1)*ViewGap,ViewRows*ViewH+(ViewRows-1)*ViewGap);
            // The enlarged room: its picture at the left, its words and commands at the right.
            roomDetail=DeskKit.Node("Room preview detail",root,0,0,W,H);
            const float bx=12,by=Main+2,bw=432,bh=243;
            bigEdge=DeskKit.Box("Big edge",roomDetail,bx-1,by-1,bw+2,bh+2,DeskKit.Line);
            DeskKit.Box("Big back",roomDetail,bx,by,bw,bh,new Color(.02f,.025f,.04f,1));
            bigPicture=Picture("Big picture",roomDetail,bx,by,bw,bh);
            bigBlank=kit.Text("Big blank",roomDetail,bx,by+bh/2,bw,16,13,DeskKit.Dim,TextAlignmentOptions.Center);
            dView=kit.Text("View note",roomDetail,bx,by+bh+11,bw,11,9.5f,DeskKit.Dim);
            float x=bx+bw+12,w=W-12-x;
            DeskKit.Box("Detail panel",roomDetail,x,Main,w,Foot-Main-6,DeskKit.Panel);
            dBack=kit.Button(roomDetail,L.T("Все комнаты"),()=>PickRoom(-1),.5f);dPrev=kit.Button(roomDetail,"←",()=>StepRoom(-1),.5f);dNext=kit.Button(roomDetail,"→",()=>StepRoom(1),.5f);
            float px=x+8;px+=kit.Place(dBack,px,Main+12)+10;px+=kit.Place(dPrev,px,Main+12)+8;kit.Place(dNext,px,Main+12);
            dTitle=kit.Text("Room title",roomDetail,x+8,Main+34,w-16,16,15,Color.white);dTitle.fontStyle=FontStyles.Bold;
            dState=kit.Text("Room state",roomDetail,x+8,Main+54,w-16,18,17,DeskKit.Dim);dState.fontStyle=FontStyles.Bold;
            dTeam=kit.Text("Room team",roomDetail,x+8,Main+74,w-16,13,12,DeskKit.Ink);
            dTime=kit.Text("Room time",roomDetail,x+8,Main+90,w-16,12,11,DeskKit.Ink);
            dMore=kit.Text("Room more",roomDetail,x+8,Main+105,w-16,12,11,DeskKit.Dim);
            dPeople=kit.Text("Room people",roomDetail,x+8,Main+148,w-16,64,10.5f,DeskKit.Ink);dPeople.textWrappingMode=TextWrappingModes.Normal;dPeople.verticalAlignment=VerticalAlignmentOptions.Top;
            dLast=kit.Text("Room last",roomDetail,x+8,Main+192,w-16,11,10,DeskKit.Dim);
            DeskKit.Box("Split",roomDetail,x+8,Main+204,w-16,1,DeskKit.Line);
            // «Туда» (2.30): only here, on the enlarged room, never on the grid where a stray click could take the host away.
            DeskKit.Box("Visit split",roomDetail,x+8,Main+234,w-16,1,DeskKit.Line);
            dVisit=kit.Text("Visit note",roomDetail,x+8,Main+239,w-16,10,9.5f,DeskKit.Dim);
            dGo=kit.Button(roomDetail,L.T("Туда"),()=>{},.5f);dHome=kit.Button(roomDetail,L.T("Назад в зал"),GoHome,.5f);DeskKit.Colour(dGo,DeskKit.Gold);
            dStart=kit.Button(roomDetail,L.T("Старт"),()=>{},.5f);dHint=kit.Button(roomDetail,L.T("Подсказка"),()=>{},.5f);dSkip=kit.Button(roomDetail,L.T("Пропуск"),()=>{},.5f);
            // The room's commands stand on plates, as on the DJ desk (DeskKit.DeskPlate): «Туда» is the primary one.
            foreach(var (b,look) in new[]{(dGo,DeskPlate.Kind.Primary),(dHome,DeskPlate.Kind.Plain),(dStart,DeskPlate.Kind.Plain),(dHint,DeskPlate.Kind.Plain),(dSkip,DeskPlate.Kind.Danger)})
                dPlates[b]=new DeskPlate(b,kit.Font,null,look){Height=16};
            DeskKit.Show(roomDetail,false);
        }
        RawImage Picture(string name,Transform parent,float x,float y,float w,float h)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(RawImage));go.transform.SetParent(parent,false);DeskKit.Put((RectTransform)go.transform,x,y,w,h);
            var picture=go.GetComponent<RawImage>();picture.raycastTarget=false;picture.color=Color.white;picture.enabled=false;return picture;
        }
        // ---- «Туда»: the host walks into the room (on foot, seen by the team; no part of its run) and back (host_visit.rs)
        static bool VisitSupported=>NativeCabaretClient.World?["host_visit"]!=null;
        static int Visiting{get{var v=StageRoles.Mine?["role"]?["visit"];return v!=null&&v.Type==JTokenType.Integer?(int)v:-1;}}
        /// The room asked for and when (the desk closes once the world has the host there, the view turned to the board).
        static int visitWanted=-1;static float visitAsked;static bool homeWanted;
        void RefreshVisit(int i,JObject d)
        {
            bool can=VisitSupported,voyage=(string)d["puzzle"]?["type"]=="voyage";int here=Visiting;
            DeskKit.Enable(dGo,can&&!voyage&&here!=i);DeskKit.Enable(dHome,can&&here>=0);
            if(can&&!voyage&&here!=i){string id=(string)d["id"];int at=i;DeskKit.Rebind(dGo,()=>{visitWanted=at;visitAsked=Time.unscaledTime;homeWanted=false;Do(new JObject{{"do","visit"},{"room",id}});});}
            DeskKit.Say(dVisit,!can?L.T("этот сервер не пускает ведущего в комнаты"):voyage?L.T("ночной рейс — это поезд: туда не перенести"):here==i?L.T("вы здесь · команда вас видит, но вы не в её составе"):here>=0?L.T("вы сейчас в другой комнате"):L.T("пройти в комнату и посмотреть · очки, время и места не тронет"));
            DeskKit.Tint(dVisit,here==i?DeskKit.Gold:DeskKit.Dim);
            string laid=DeskKit.Label(dGo)+dGo.gameObject.activeSelf+dHome.gameObject.activeSelf;
            if(laid!=dVisitLaid){dVisitLaid=laid;float x=456+8;foreach(var b in new[]{dGo,dHome})if(b.gameObject.activeSelf)x+=OnPlate(b,x,Main+259)+8;Wire();}
        }
        void GoHome(){homeWanted=true;visitWanted=-1;visitAsked=Time.unscaledTime;Do(new JObject{{"do","back"}});}
        /// The world has moved the host (into the asked room, or back): the desk gets out of the way, and in a room the
        /// view turns to its board. Esc opens the desk again on this room, with «Назад в зал» at hand.
        void FrameVisit()
        {
            if(visitWanted<0&&!homeWanted)return;
            if(Time.unscaledTime-visitAsked>6){visitWanted=-1;homeWanted=false;return;}
            int here=Visiting;
            if(homeWanted&&here<0){homeWanted=false;MenuManager.instance.PageCloseAll();return;}
            if(visitWanted>=0&&here==visitWanted)
            {
                var d=NativeCabaretClient.QuestDefs?["rooms"]?[visitWanted];visitWanted=-1;
                if(d?["board"] is JArray b&&b.Count>=3&&StageRoles.Mine?["position"] is JArray p&&p.Count==3&&CameraAim.Instance)
                {
                    var to=new Vector3((float)b[0]-(float)p[0],0,(float)b[2]-(float)p[2]);
                    if(to.sqrMagnitude>.01f)CameraAim.Instance.SetPlayerAim(Quaternion.LookRotation(to.normalized,Vector3.up),true);
                }
                MenuManager.instance.PageCloseAll();
            }
        }
        internal static string VisitRefusal(string code)
        {
            switch(code)
            {
                case "visit_voyage":return L.T("Ночной рейс — это поезд: туда не перенести");
                case "visit_no_room":return L.T("В комнате сейчас нет свободного места у входа");
                case "not_visiting":return L.T("Вы и так не в комнате");
                case "visiting":return L.T("Вы в гостях у команды: трогать комнату нельзя");
                default:return null;
            }
        }
        void TurnViews(int step){int pages=ViewPages;if(pages<2)return;viewPage=(viewPage+step+pages)%pages;viewShape=null;Refresh(true);}
        void PickRoom(int index){roomPicked=index;if(previews!=null)previews.Selected=index;dLaid=null;kit.Click();Refresh(true);Wire();}
        void StepRoom(int step){int n=RoomCount;if(n==0)return;PickRoom(((roomPicked<0?0:roomPicked)+step+n)%n);}
        /// The pictures stop (camera destroyed, textures freed): the section left, the desk closed or covered.
        void StopPreviews(){previews?.Release();previews=null;foreach(var t in roomViews)if(t.Picture){t.Picture.texture=null;t.Picture.enabled=false;}if(bigPicture){bigPicture.texture=null;bigPicture.enabled=false;}}
        /// A command on its plate: the word sits one padding in, the plate round it; returns the plate's width.
        float OnPlate(MenuButton b,float x,float y){var p=dPlates[b];float w=kit.Place(b,x+p.Pad,y);p.Fit(12f,-y);return w+2*p.Pad;}
        void FrameRooms()
        {
            FrameVisit();
            if(roomPicked>=0)foreach(var p in dPlates.Values)p.Frame();
            var defs=NativeCabaretClient.QuestDefs;var roomDefs=defs?["rooms"] as JArray;
            if(roomDefs==null){StopPreviews();return;}
            previews??=new RoomPreviews{Selected=roomPicked};
            var players=Players;var runs=NativeCabaretClient.Quest?["rooms"] as JArray;
            bool Occupied(int i)=>runs!=null&&i<runs.Count&&((int?)runs[i]["team"]??0)!=0||players.Any(p=>WingOf(p)==i);
            if(roomPicked>=0)
            {
                previews.Frame(roomDefs,players,new[]{roomPicked},Occupied);
                var big=previews.Big(roomPicked);if(bigPicture.texture!=big){bigPicture.texture=big;bigPicture.enabled=big;}
                bool overBig=DeskKit.Over(bigPicture.rectTransform);DeskKit.Tint(bigEdge,overBig?DeskKit.Gold:DeskKit.Line);
                if(DeskKit.Pressed&&overBig){PickRoom(-1);return;}
                var keys=UnityEngine.InputSystem.Keyboard.current;
                if(!Typing&&SemiFunc.NoTextInputsActive()&&(Input.GetKeyDown(KeyCode.LeftArrow)||keys!=null&&keys.leftArrowKey.wasPressedThisFrame))StepRoom(-1);
                else if(!Typing&&SemiFunc.NoTextInputsActive()&&(Input.GetKeyDown(KeyCode.RightArrow)||keys!=null&&keys.rightArrowKey.wasPressedThisFrame))StepRoom(1);
                return;
            }
            previews.Frame(roomDefs,players,roomViews.Select(t=>t.Index).ToArray(),Occupied);
            RoomView over=null;
            foreach(var t in roomViews)
            {
                var small=previews.Small(t.Index);if(t.Picture.texture!=small){t.Picture.texture=small;t.Picture.enabled=small;}
                if(DeskKit.Over(t.Rect))over=t;
            }
            if(over!=hoveredView){if(over!=null)kit.Hover();hoveredView=over;foreach(var t in roomViews)DeskKit.Tint(t.Edge,t==over?DeskKit.Gold:DeskKit.Line);}
            if(DeskKit.Pressed&&over!=null&&dragged==null)PickRoom(over.Index);
            if(DeskKit.Over(viewGrid)&&Time.unscaledTime>=gridWheelAt)
            {
                float wheel=Input.mouseScrollDelta.y;var mouse=UnityEngine.InputSystem.Mouse.current;if(Mathf.Abs(wheel)<.01f&&mouse!=null)wheel=mouse.scroll.ReadValue().y;
                if(Mathf.Abs(wheel)>.01f){TurnViews(wheel>0?-1:1);gridWheelAt=Time.unscaledTime+.25f;}
            }
        }
        RoomView MakeView(int index,float x,float y)
        {
            // «Quest preview»: the name the probe counts roomViews by.
            var t=new RoomView{Index=index};t.Rect=DeskKit.Node("Quest preview",viewGrid,x,y,ViewW,ViewH);
            t.Edge=DeskKit.Box("Edge",t.Rect,-1,-1,ViewW+2,ViewH+2,DeskKit.Line);
            DeskKit.Box("Back",t.Rect,0,0,ViewW,ViewH,new Color(.02f,.025f,.04f,1));
            t.Picture=Picture("Picture",t.Rect,0,0,ViewW,ViewH);
            t.Blank=kit.Text("Blank",t.Rect,0,ViewH/2,ViewW,12,9.5f,DeskKit.Dim,TextAlignmentOptions.Center);
            // The words sit on dark bands over the picture, top and bottom, like a monitor wall's captions.
            DeskKit.Box("Top band",t.Rect,0,0,ViewW,13,new Color(0,0,0,.62f));DeskKit.Box("Foot band",t.Rect,0,ViewH-13,ViewW,13,new Color(0,0,0,.66f));
            t.Bar=DeskKit.Box("Team",t.Rect,0,0,3,ViewH,DeskKit.Free);
            t.Title=kit.Text("Title",t.Rect,6,6.5f,ViewW-9,11,9.5f,DeskKit.Ink);
            t.State=kit.Text("State",t.Rect,6,ViewH-6.5f,ViewW-40,11,9.5f,DeskKit.Dim);t.State.fontStyle=FontStyles.Bold;
            t.Count=kit.Text("People",t.Rect,ViewW-44,ViewH-6.5f,41,11,9.5f,DeskKit.Ink,TextAlignmentOptions.Right);
            return t;
        }
        /// A room's state in a word or two and its colour (the card's words on «Вечер», shortened for a tile).
        static (string word,Color tone) RoomWord(JObject run,bool tile)
        {
            int playing=(int?)run?["team"]??0;
            if(playing!=0&&run["finale"] is JObject fin){bool won=(string)fin["outcome"]=="solved";return (won?L.T("РЕШЕНА"):L.T("НЕ УСПЕЛИ"),won?DeskKit.Go:DeskKit.Late);}
            if(playing!=0){int left=(int?)run["remaining"]??0;return (L.T("ИДЁТ ")+Clock(left),left<30?DeskKit.Late:DeskKit.Busy);}
            return (L.T("СВОБОДНА"),tile?new Color(.66f,.84f,.70f,1):DeskKit.Dim);
        }
        void RefreshRooms(bool force)
        {
            var quest=NativeCabaretClient.Quest;var defs=NativeCabaretClient.QuestDefs;var roomDefs=defs?["rooms"] as JArray;
            DeskKit.Show(viewGrid,roomPicked<0);DeskKit.Show(roomDetail,roomPicked>=0);DeskKit.Show(viewsCaption,roomPicked<0);
            Hint=roomPicked<0?L.T("клик по комнате — крупно · картинки идут, только пока открыт этот раздел"):L.T("Esc — закрыть · PgUp/PgDn или ←/→ — соседние комнаты");
            if(roomDefs==null){DeskKit.Say(viewsCaption,L.T("Квест недоступен на этом сервере"));DeskKit.Enable(viewsPrev,false);DeskKit.Enable(viewsNext,false);roomPicked=-1;return;}
            if(roomPicked>=roomDefs.Count)roomPicked=-1;
            var runs=quest?["rooms"] as JArray;var teams=Teams;var players=Players;
            int pages=ViewPages;viewPage=Mathf.Clamp(viewPage,0,pages-1);int per=ViewColumns*ViewRows,first=viewPage*per,count=Math.Min(per,roomDefs.Count-first);
            int busy=runs?.Count(r=>((int?)r["team"]??0)>0)??0,inside=players.Count(p=>WingOf(p)>=0);
            DeskKit.Say(viewsCaption,L.T("КОМНАТЫ · ")+roomDefs.Count+L.T(" · идут ")+busy+L.T(" · в комнатах ")+inside+L.T(" чел.")+(pages>1?L.T(" · страница ")+(viewPage+1)+L.T(" из ")+pages:""));
            DeskKit.Enable(viewsPrev,pages>1&&roomPicked<0);DeskKit.Enable(viewsNext,pages>1&&roomPicked<0);
            string shape=first+"|"+count;
            if(shape!=viewShape)
            {
                viewShape=shape;foreach(var t in roomViews)if(t.Rect)Destroy(t.Rect.gameObject);roomViews.Clear();hoveredView=null;
                for(int i=0;i<count;i++)roomViews.Add(MakeView(first+i,(i%ViewColumns)*(ViewW+ViewGap),(i/ViewColumns)*(ViewH+ViewGap)));
                Wire();
            }
            foreach(var t in roomViews)
            {
                var d=roomDefs[t.Index];var run=runs!=null&&t.Index<runs.Count?(JObject)runs[t.Index]:null;int playing=(int?)run?["team"]??0;
                int people=players.Count(p=>WingOf(p)==t.Index);
                DeskKit.Say(t.Title,(string)d["title"]);
                var (word,tone)=RoomWord(run,true);DeskKit.Say(t.State,word);DeskKit.Tint(t.State,tone);
                DeskKit.Say(t.Count,people>0?people+L.T(" чел."):"");
                // The state takes the whole foot when nobody is inside (a «RUNNING 12:34» is wider than «ИДЁТ»).
                float stateW=people>0?ViewW-48:ViewW-9;if(Mathf.Abs(t.State.rectTransform.sizeDelta.x-stateW)>.5f)t.State.rectTransform.sizeDelta=new Vector2(stateW,t.State.rectTransform.sizeDelta.y);DeskKit.Tint(t.Count,playing!=0?DeskKit.TeamColour(playing):DeskKit.Ink);
                DeskKit.Tint(t.Bar,playing!=0?DeskKit.TeamColour(playing):new Color(0,0,0,0));
                DeskKit.Say(t.Blank,t.Picture.enabled?"":RoomPreviews.HasView(d)?L.T("снимаю…"):L.T("нет вида"));
            }
            if(roomPicked>=0)RefreshRoomDetail(roomDefs,runs,teams,players,quest);
        }
        void RefreshRoomDetail(JArray roomDefs,JArray runs,JObject[] teams,JObject[] players,JObject quest)
        {
            int i=roomPicked;var d=(JObject)roomDefs[i];var run=runs!=null&&i<runs.Count?(JObject)runs[i]:null;int playing=(int?)run?["team"]??0;
            string id=(string)d["id"],name=(string)d["title"];int least=(int?)d["min"]??1,most=(int?)d["max"]??0;
            DeskKit.Say(dTitle,name+"  "+(i+1)+"/"+roomDefs.Count);
            var (word,tone)=RoomWord(run,false);DeskKit.Say(dState,word);DeskKit.Tint(dState,tone);
            var inside=players.Where(p=>WingOf(p)==i).Select(p=>(int)p["actor"]).ToArray();
            int rival=(int?)run?["state"]?["rival"]??0;
            if(playing!=0)
            {
                DeskKit.Say(dTeam,TeamLabel(teams,playing)+(rival!=0?L.T(" · соперник: ")+TeamLabel(teams,rival):"")+" · "+Members(playing)+L.T(" чел."));DeskKit.Tint(dTeam,DeskKit.TeamColour(playing));
                int left=(int?)run["remaining"]??0,limit=(int?)run["limit"]??(int?)d["limit"]??0,penalty=(int?)run["penalty"]??0;
                DeskKit.Say(dTime,run["finale"] is JObject fin?((string)fin["outcome"]=="solved"?"+"+(int?)fin["points"]+L.T(" очк.")+((bool?)fin["record"]==true?L.T(" · рекорд!"):""):L.T("время вышло")):L.T("прошло ")+Clock(Math.Max(0,limit-left-penalty))+L.T(" · осталось ")+Clock(left));
                int mistakes=(int?)run["mistakes"]??0;bool hinted=!string.IsNullOrEmpty((string)run["hint"]);
                DeskKit.Say(dMore,L.T("ошибок: ")+mistakes+" · "+(hinted?L.T("подсказка взята"):L.T("без подсказки"))+(run["level"]!=null?" · "+LevelWords[LevelOf(run["level"])]:""));
            }
            else
            {
                DeskKit.Say(dTeam,Seats(least,most));DeskKit.Tint(dTeam,DeskKit.Dim);
                DeskKit.Say(dTime,L.T("на комнату ")+Clock((int?)d["limit"]??0));DeskKit.Say(dMore,"");
            }
            DeskKit.Say(dPeople,inside.Length==0?L.T("внутри никого"):L.T("внутри: ")+string.Join(", ",inside.Select(a=>Short(Name(a),18))));
            var results=quest?["results"] as JArray;var last=results?.LastOrDefault(r=>(string)r["room"]==id);
            DeskKit.Say(dLast,last!=null?L.T("последний раз: ")+Short(TeamLabel(teams,(int)last["team"]),14)+" — "+OutcomeLabel(last,L.T("решили"))+" "+Clock((int)last["seconds"]):"");
            bool live=previews?.Big(i)!=null;
            DeskKit.Say(bigBlank,live?"":RoomPreviews.HasView(d)?L.T("снимаю…"):L.T("нет вида"));
            DeskKit.Say(dView,(string)d["puzzle"]?["type"]=="voyage"?L.T("камера едет с командой · клик по картинке — все комнаты · ←/→ — соседние"):L.T("живая картинка · клик по ней — все комнаты · ←/→ — соседние"));
            // The room's own commands, the same as its card on «Вечер»: start the team picked there, a hint, a skip.
            var picked=teams.FirstOrDefault(t=>(int)t["id"]==lastTeam);int sending=((picked?["members"]) as JArray)?.Count??0;
            bool pickedPlaying=picked!=null&&((string)picked["place"]??"hall")!="hall"&&(string)picked["place"]!="train";
            bool canStart=playing==0&&quest!=null&&picked!=null&&sending>0&&Misfits(sending,least,most,pickedPlaying).Length==0;
            DeskKit.Enable(dStart,canStart);DeskKit.Enable(dHint,playing!=0&&!(run["finale"] is JObject));DeskKit.Enable(dSkip,playing!=0);
            if(canStart){int send=lastTeam;DeskKit.Relabel(dStart,L.T("Старт · ")+Short(TeamLabel(teams,send),12));DeskKit.Rebind(dStart,()=>Do(new JObject{{"do","start"},{"team",send},{"room",id}}));}
            if(playing!=0)
            {
                DeskKit.Rebind(dHint,()=>Do(new JObject{{"do","hint"},{"room",id}}));
                DeskKit.Relabel(dSkip,Sure("skip"+id,L.T("Пропуск")));
                DeskKit.Rebind(dSkip,run["finale"] is JObject?()=>Confirmed("skip"+id,L.T("закончить финал «")+name+L.T("» сейчас"),()=>Do(new JObject{{"do","skip"},{"room",id}})):
                    ()=>Confirmed("skip"+id,L.T("пропустить «")+name+L.T("» для ")+TeamLabel(teams,playing)+L.T(" — команда выйдет без решения"),()=>Do(new JObject{{"do","skip"},{"room",id}})));
            }
            if(playing==0&&!canStart&&picked!=null&&quest!=null){string why=Misfits(sending,least,most,pickedPlaying);if(why.Length>0)DeskKit.Say(dMore,why);}
            string laid=string.Join("|",new[]{dStart,dHint,dSkip}.Where(b=>b.gameObject.activeSelf).Select(DeskKit.Label));
            if(laid!=dLaid){dLaid=laid;float x=456+8;foreach(var b in new[]{dStart,dHint,dSkip})if(b.gameObject.activeSelf)x+=OnPlate(b,x,Main+220)+8;Wire();}
            RefreshVisit(i,d);
        }
    }

    /// The pictures of the host's «Комнаты» section (2.30). ONE camera, moved from room to room, renders into small
    /// textures (256×144, one per room on the page) in turn, at most one room a frame and no more often than its cost
    /// allows (about 6 % of the time at most): a room with people or a team in it every 1.2 s, an empty one every 12 s,
    /// the enlarged room (640×360) five times a second and nothing else meanwhile. Cheap settings: no post-processing
    /// (none is attached), no shadows (shadow distance 0 for the render), no HDR/MSAA/occlusion culling, a far plane
    /// just past the room, the sky skipped (VenueSky treats it as a preview camera). The wing draws itself for any
    /// camera inside it (QuestWing's per-camera cull), so the room is drawn for the render and hidden again for the hall.
    /// Release() destroys the camera and the textures; nothing of it runs while the section is closed.
    internal sealed class RoomPreviews
    {
        internal const int SmallW=256,SmallH=144,BigW=640,BigH=360;
        const float BusyEvery=1.2f,EmptyEvery=12f,BigEvery=.2f,Budget=.06f;
        Camera camera;readonly Dictionary<int,RenderTexture> small=new Dictionary<int,RenderTexture>();RenderTexture big;int bigRoom=-1;
        readonly Dictionary<int,float> shot=new Dictionary<int,float>();float bigShot=-10,due;float cost=1.5f;
        internal int Selected=-1;
        // For the probe: what is alive now and what the renders have cost since the game started.
        internal static int Cameras,Textures,Renders;internal static double RenderMs;internal static RoomPreviews Live;
        internal RoomPreviews(){Live=this;}
        internal Texture Small(int i)=>small.TryGetValue(i,out var t)&&shot.ContainsKey(i)?t:null;
        internal Texture Big(int i)=>bigRoom==i&&big&&bigShot>0?big:null;
        internal static bool HasView(JToken def)=>def?["center"] is JArray c&&c.Count==3;
        static Vector3 V(JToken a)=>new Vector3((float)a[0],(float)a[1],(float)a[2]);
        internal void Frame(JArray defs,JObject[] players,IList<int> wanted,Func<int,bool> occupied)
        {
            float now=Time.unscaledTime;if(now<due)return;
            int room=-1;bool large=false;
            if(Selected>=0){if(bigRoom!=Selected||now-bigShot>=BigEvery){room=Selected;large=true;}}
            else
            {
                float worst=0;
                foreach(int i in wanted)
                {
                    if(i<0||i>=defs.Count||!HasView(defs[i]))continue;
                    float late=shot.TryGetValue(i,out var at)?now-at-(occupied(i)?BusyEvery:EmptyEvery):1000-i;
                    if(late>worst){worst=late;room=i;}
                }
            }
            if(room<0||!HasView(defs[room]))return;
            var pose=Pose((JObject)defs[room],room,players);
            RenderTexture target;
            if(large){if(bigRoom!=room)bigShot=-10;bigRoom=room;target=big??=Texture("Room preview big",BigW,BigH);}
            else{if(!small.TryGetValue(room,out target)){target=Texture("Room preview "+room,SmallW,SmallH);small[room]=target;}}
            var clock=System.Diagnostics.Stopwatch.StartNew();
            Render(pose,target);
            clock.Stop();float ms=(float)clock.Elapsed.TotalMilliseconds;cost=Mathf.Lerp(cost,ms,.2f);Renders++;RenderMs+=ms;
            if(large)bigShot=now;else shot[room]=now;
            // The next render waits until this one's cost is a small share of the time: a slow PC gets fewer pictures.
            due=now+Mathf.Max(1/50f,cost/1000f/Budget);
        }
        static RenderTexture Texture(string name,int w,int h)
        {
            // No alpha channel where the GPU allows it: the picture is shown by a UI image, which would use the alpha
            // the room's shaders happened to write.
            var format=SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGB565)?RenderTextureFormat.RGB565:RenderTextureFormat.ARGB32;
            var rt=new RenderTexture(w,h,16,format){name=name,antiAliasing=1,useMipMap=false,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};rt.Create();Textures++;return rt;
        }
        internal struct View{internal Vector3 At;internal Quaternion Turn;internal float Far,Fov;internal bool Roofed;}
        /// A fixed eye in the room: high in the corner farthest from its board, looking between the board and the middle,
        /// so that the puzzle and the people in front of it are in the picture. The night run (voyage) is the train:
        /// its eye rides behind the first of the team on board.
        internal static View Pose(JObject def,int index,JObject[] players)
        {
            var centre=V(def["center"]);var size=def["size"] is JArray s&&s.Count==3?V(s):new Vector3(8,4,8);
            if((string)def["puzzle"]?["type"]=="loom")
            {
                // Keep all four operators and the finished cloth in the same shot.
                var at=centre+new Vector3(0,3.05f,-4.55f);
                return new View{At=at,Turn=Quaternion.LookRotation(centre+new Vector3(0,1.92f,1.8f)-at),Far=18,Fov=76,Roofed=true};
            }
            if((string)def["puzzle"]?["type"]=="voyage")
            {
                var p=players.FirstOrDefault(x=>x?["wing"]!=null&&x["wing"].Type==JTokenType.Integer&&(int)x["wing"]==index&&x["position"] is JArray);
                if(p!=null){var body=V(p["position"]);var turn=Quaternion.Euler(0,(float?)p["yaw"]??0,0);var eye=body+turn*new Vector3(0,2.3f,-3.2f);
                    return new View{At=eye,Turn=Quaternion.LookRotation(body+Vector3.up*.9f-eye),Far=40,Fov=70,Roofed=false};}
            }
            var board=def["board"] is JArray b&&b.Count>=3?new Vector3((float)b[0],(float)b[1],(float)b[2]):centre+Vector3.up*2;
            float hx=Mathf.Max(.5f,size.x/2-.45f),hz=Mathf.Max(.5f,size.z/2-.45f);Vector3 best=centre;float far=-1;
            foreach(var corner in new[]{new Vector3(-hx,0,-hz),new Vector3(hx,0,-hz),new Vector3(-hx,0,hz),new Vector3(hx,0,hz)})
            {
                var at=centre+corner;float d=new Vector2(at.x-board.x,at.z-board.z).sqrMagnitude;if(d>far){far=d;best=at;}
            }
            // Under the ceiling beams (a 4 m room's beams hang at about 3.5 m), above the heads.
            best.y=centre.y+Mathf.Clamp(size.y-.9f,2f,3.1f);
            var look=Vector3.Lerp(new Vector3(centre.x,centre.y+1f,centre.z),new Vector3(board.x,centre.y+Mathf.Min(board.y-centre.y,1.6f),board.z),.4f);
            return new View{At=best,Turn=Quaternion.LookRotation(look-best),Far=size.magnitude+2f,Fov=size.x>14||size.z>14?82:76,Roofed=QuestWing.Contains(best)};
        }
        void Render(View view,RenderTexture target)
        {
            if(!camera)
            {
                var go=new GameObject("Desk room preview camera");UnityEngine.Object.DontDestroyOnLoad(go);
                camera=go.AddComponent<Camera>();camera.enabled=false;Cameras++;
                camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.02f,.025f,.04f,1);camera.allowHDR=false;camera.allowMSAA=false;
                camera.useOcclusionCulling=false;camera.renderingPath=RenderingPath.Forward;camera.depthTextureMode=DepthTextureMode.None;camera.nearClipPlane=.05f;
            }
            var main=Camera.main;camera.cullingMask=(main?main.cullingMask:~0)&~(1<<5);
            camera.transform.SetPositionAndRotation(view.At,view.Turn);camera.fieldOfView=view.Fov;camera.farClipPlane=view.Far;camera.targetTexture=target;camera.aspect=16f/9;
            float shadows=QualitySettings.shadowDistance;QualitySettings.shadowDistance=0;if(view.Roofed)MoonLight.Indoors(true);
            try{camera.Render();}finally{QualitySettings.shadowDistance=shadows;if(view.Roofed)MoonLight.Indoors(false);camera.targetTexture=null;}
        }
        internal void Release()
        {
            if(camera){UnityEngine.Object.Destroy(camera.gameObject);Cameras--;}camera=null;
            foreach(var t in small.Values)Free(t);small.Clear();shot.Clear();Free(big);big=null;bigRoom=-1;
            if(Live==this)Live=null;
        }
        static void Free(RenderTexture t){if(!t)return;t.Release();UnityEngine.Object.Destroy(t);Textures--;}
        /// For the probe: each room's picture shrunk to 16×9, its mean brightness and a fingerprint (to see it change).
        internal string Sample()
        {
            var parts=new List<string>();var tmp=RenderTexture.GetTemporary(16,9,0,RenderTextureFormat.ARGB32);var read=new Texture2D(16,9,TextureFormat.RGBA32,false);var was=RenderTexture.active;
            try
            {
                foreach(var kv in small.OrderBy(k=>k.Key).Select(k=>(k.Key,k.Value)).Concat(big&&bigRoom>=0?new[]{(-1-bigRoom,big)}:new (int,RenderTexture)[0]))
                {
                    if(kv.Item1>=0&&!shot.ContainsKey(kv.Item1))continue;
                    Graphics.Blit(kv.Item2,tmp);RenderTexture.active=tmp;read.ReadPixels(new Rect(0,0,16,9),0,0);read.Apply(false);
                    var px=read.GetPixels32();float lum=0;uint hash=2166136261;
                    foreach(var c in px){lum+=(.3f*c.r+.59f*c.g+.11f*c.b)/255f;hash=(hash^(uint)(c.r>>3|(c.g>>3)<<5|(c.b>>3)<<10))*16777619;}
                    parts.Add((kv.Item1>=0?kv.Item1.ToString():"big"+(-1-kv.Item1))+":"+(lum/px.Length).ToString("F3")+":"+hash.ToString("x8"));
                }
            }
            finally{RenderTexture.active=was;RenderTexture.ReleaseTemporary(tmp);UnityEngine.Object.Destroy(read);}
            return string.Join(" ",parts);
        }
    }
}
