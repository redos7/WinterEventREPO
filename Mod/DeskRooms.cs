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
        // ======== «Комнаты» (host): the quest rooms and the teams on one page. Until 2.34.23 there were two: «Вечер» (the
        // rooms as cards beside the teams) and «Комнаты» (2.30: the same rooms again as live pictures, each with the
        // same commands once enlarged). Now the cards carry the live pictures. Left: the rooms as cards over their picture
        // (state in big letters, the team inside in its colour, time left as a bar, «Старт»/«Подсказка»/«Пропуск»/
        // «Соперник» on the card); right: the teams (chips to pick the one «Старт» sends or to drag onto a room, its name,
        // «В зал»/«На поезд»), the deal, the level and what ends the evening. A press on a card (not on its buttons)
        // enlarges the room: a big live picture at the left, everything about it at the right (state, team, time,
        // mistakes, hint, level, who is inside), a strip of the teams to pick who goes in, its commands and «Туда».
        // The pictures exist only while this section is open: leaving it, or closing the desk, destroys the camera and
        // frees every texture (RoomPreviews).
        sealed class Card{internal string Laid;internal RectTransform Rect;internal Image Edge,Back,Bar,Track,Progress;internal RawImage Picture;internal TextMeshProUGUI Title,State,Line,Sub;internal MenuButton Start,Hint,Skip,Rival;internal MenuButton[] Time;internal int Index=-1;internal Color Tone;}
        sealed class Chip{internal RectTransform Rect;internal Image Back,Swatch;internal MenuButton Button;internal int Team;}
        const int Columns=4,CardRows=4;const float GridX=12,GridW=462,CardGap=6,CardH=60,SideX=GridX+GridW+12,SideW=W-12-SideX;
        readonly List<Card> cards=new List<Card>();readonly List<Chip> chips=new List<Chip>(),strip=new List<Chip>();
        RectTransform grid,teamPanel,roomDetail;TextMeshProUGUI noTeams,noTeamsHint,gridCaption,teamCaption,teamLine,teamLegend,dealLine,dealCaption,goalCaption;MenuButton pagePrev,pageNext,teamName,teamHall,teamTrain,deal,boardAll,midnight,reset;
        readonly MenuButton[] levels=new MenuButton[3];DeskFader dealSize;int roomPage,team=0,size=4;string gridShape,chipShape,stripShape;float gridWheelAt;Card hoveredCard;
        static int lastTeam;static bool sizeTouched;
        /// The enlarged room (-1: the grid). Kept while the desk is closed: Esc after «Туда» opens it again on this room.
        static int roomPicked=-1;
        static readonly Color CardFree=new Color(.55f,.68f,.9f,.07f),CardFits=new Color(.45f,.92f,.55f,.13f),CardShut=new Color(.55f,.68f,.9f,.035f),
            CardBusy=new Color(1f,.74f,.25f,.15f),CardLate=new Color(1f,.38f,.30f,.20f),CardWon=new Color(.45f,.92f,.55f,.20f),Misfit=new Color(1f,.62f,.52f,1),FreeWord=new Color(.66f,.84f,.70f,1),
            ScreenBack=new Color(.02f,.025f,.04f,1),Shade=new Color(0,0,0,.52f);
        RawImage bigPicture;Image bigEdge;TextMeshProUGUI bigBlank,dTitle,dState,dTeam,dPeople,dTime,dMore,dLast,dSend,dVisit;MenuButton dBack,dPrev,dNext,dStart,dRival,dHint,dSkip,dGo,dHome;MenuButton[] dTimes;string dTimesLaid;
        readonly Dictionary<MenuButton,DeskPlate> dPlates=new Dictionary<MenuButton,DeskPlate>();string dLaid,dVisitLaid;
        RoomPreviews previews;
        int RoomCount=>((NativeCabaretClient.QuestDefs?["rooms"]) as JArray)?.Count??0;
        static int WingOf(JObject p)=>p?["wing"]!=null&&p["wing"].Type==JTokenType.Integer?(int)p["wing"]:-1;
        void BuildRooms(RectTransform root)
        {
            team=lastTeam;
            gridCaption=kit.Text("Rooms caption",root,GridX+2,Main+7,400,11,10.5f,DeskKit.Dim);
            pageNext=kit.Button(root,"→",()=>TurnRooms(1),.5f);pagePrev=kit.Button(root,"←",()=>TurnRooms(-1),.5f);
            kit.Place(pageNext,GridX+GridW-14,Main+7);kit.Place(pagePrev,GridX+GridW-44,Main+7);
            grid=DeskKit.Node("Room grid",root,GridX,Main+16,GridW,CardRows*(CardH+CardGap)-CardGap);
            BuildTeamPanel(root);
            BuildRoomDetail(root);
        }
        // ---- the right column on the grid: the teams, the deal, the level, the whole evening
        void BuildTeamPanel(RectTransform root)
        {
            var p=teamPanel=DeskKit.Node("Teams column",root,0,0,W,H);float x=SideX,w=SideW;
            DeskKit.Box("Teams panel",p,x,Main,w,Foot-Main-6,DeskKit.Panel);
            teamCaption=kit.Text("Teams caption",p,x+8,Main+9,w-16,11,10.5f,DeskKit.Dim);
            noTeams=kit.Text("No teams",p,x+8,Main+44,w-16,16,15f,DeskKit.Ink,TextAlignmentOptions.Center);noTeams.text=L.T("Команд пока нет");
            noTeamsHint=kit.Text("No teams hint",p,x+8,Main+66,w-16,12,11f,DeskKit.Dim,TextAlignmentOptions.Center);
            teamLegend=kit.Text("Team legend",p,x+8,Main+104,w-16,10,9.5f,DeskKit.Dim);
            teamLine=kit.Text("Team line",p,x+8,Main+117,w-16,12,11.5f,DeskKit.Ink);
            teamName=kit.Button(p,L.T("Имя…"),()=>{var t=Teams.FirstOrDefault(z=>(int)z["id"]==team);if(t!=null)Rename(team,(string)t["name"]);},.46f);
            teamHall=kit.Button(p,L.T("В зал"),()=>Do(new JObject{{"do","send"},{"team",team},{"place","hall"}}),.46f);
            teamTrain=kit.Button(p,L.T("На поезд"),()=>Do(new JObject{{"do","send"},{"team",team},{"place","train"}}),.46f);
            float bx=x+8;bx+=kit.Place(teamName,bx,Main+132)+10;bx+=kit.Place(teamHall,bx,Main+132)+10;kit.Place(teamTrain,bx,Main+132);
            DeskKit.Box("Split",p,x+8,Main+143,w-16,1,DeskKit.Line);
            dealCaption=kit.Text("Deal caption",p,x+8,Main+152,w-16,11,10.5f,DeskKit.Dim);dealCaption.text=L.T("РАЗДАТЬ ПО КОМАНДАМ");
            dealSize=new DeskFader(kit,p,"Deal size","",x+8,Main+161,w-16,12,0,7,()=>(size-1)/7f,f=>{size=1+Mathf.RoundToInt(f*7);sizeTouched=true;Refresh(true);},f=>L.T("по ")+(1+Mathf.RoundToInt(f*7))+L.T(" чел."),null,58);
            deal=kit.Button(p,L.T("Раздать"),()=>Confirmed("deal",L.T("раздать всех гостей заново по ")+size+(Teams.Length>0?L.T(" (нынешние команды распадутся)"):""),()=>Do(new JObject{{"do","deal"},{"size",size}})),.5f);
            // (2.37) The deal moves nobody; the train is a press of its own. A world without "teams_board" gets the teams one by one.
            boardAll=kit.Button(p,L.T("Всех на поезд"),()=>Confirmed("board",L.T("посадить в поезд все команды, кроме тех, что в комнатах"),BoardAll),.46f);
            dealLine=kit.Text("Deal line",p,x+8,Main+186,w-80,11,10.5f,DeskKit.Dim);
            kit.Text("Level caption",p,x+8,Main+204,62,11,10.5f,DeskKit.Dim).text=L.T("СЛОЖНОСТЬ");
            float lx=x+72;
            for(int i=0;i<3;i++){int l=i;levels[i]=kit.Button(p,LevelWords[i],()=>Do(new JObject{{"do","difficulty"},{"level",Levels[l]}}),.46f);lx+=kit.Place(levels[i],lx,Main+204)+9;}
            // What ends or clears the evening, apart from everything pressed every minute, in a red frame.
            DeskKit.Box("Danger",p,x+6,Main+216,w-12,Foot-Main-224,new Color(1f,.35f,.3f,.09f));
            DeskKit.Box("Danger edge",p,x+6,Main+216,2,Foot-Main-224,new Color(1f,.4f,.35f,.6f));
            goalCaption=kit.Text("Danger caption",p,x+14,Main+225,w-70,10,9.5f,new Color(1f,.66f,.56f,1));goalCaption.text=L.T("ВЕСЬ ВЕЧЕР");
            goalFader=new DeskFader(kit,p,"Midnight goal","",x+14,Main+234,w-28,11,0,59,()=>(goalWanted-1)/59f,f=>SetGoal(1+Mathf.RoundToInt(f*59)),f=>L.T("после ")+(1+Mathf.RoundToInt(f*59)),null,58);
            goalFader.Live=()=>GoalOpen;
            goalSure=kit.Button(p,"= 12",()=>{},.42f);
            midnight=kit.Button(p,L.T("Полночь"),()=>Confirmed("finale",L.T("пробить полночь — финал вечера для всех"),()=>Do(new JObject{{"do","finale"}})),.5f);
            reset=kit.Button(p,L.T("Сброс вечера"),()=>Confirmed("reset",L.T("сбросить вечер: комнаты остановятся, команды и часы обнулятся, все вернутся в зал")+(Titles.Supported?L.T("; титулы останутся"):""),()=>Do(new JObject{{"do","reset"}})),.5f);
            float dx=x+14;dx+=kit.Place(midnight,dx,Main+258)+16;kit.Place(reset,dx,Main+258);
        }
        // ---- the enlarged room: its picture at the left, its words, the team to send and its commands at the right
        void BuildRoomDetail(RectTransform root)
        {
            roomDetail=DeskKit.Node("Room preview detail",root,0,0,W,H);
            const float bw=448,bh=252,bx=GridX+(GridW-bw)/2,by=Main+16;
            bigEdge=DeskKit.Box("Big edge",roomDetail,bx-1,by-1,bw+2,bh+2,DeskKit.Line);
            DeskKit.Box("Big back",roomDetail,bx,by,bw,bh,ScreenBack);
            bigPicture=Picture("Big picture",roomDetail,bx,by,bw,bh);
            PadSpot.Make(bigPicture.rectTransform);
            bigBlank=kit.Text("Big blank",roomDetail,bx,by+bh/2,bw,16,13,DeskKit.Dim,TextAlignmentOptions.Center);
            float x=SideX,w=SideW;
            DeskKit.Box("Detail panel",roomDetail,x,Main,w,Foot-Main-6,DeskKit.Panel);
            dBack=kit.Button(roomDetail,L.T("Все комнаты"),()=>PickRoom(-1),.5f);dPrev=kit.Button(roomDetail,"←",()=>StepRoom(-1),.5f);dNext=kit.Button(roomDetail,"→",()=>StepRoom(1),.5f);
            float px=x+8;px+=kit.Place(dBack,px,Main+12)+10;px+=kit.Place(dPrev,px,Main+12)+8;kit.Place(dNext,px,Main+12);
            dTitle=kit.Text("Room title",roomDetail,x+8,Main+30,w-16,15,14,Color.white);dTitle.fontStyle=FontStyles.Bold;
            dState=kit.Text("Room state",roomDetail,x+8,Main+48,w-16,17,16,DeskKit.Dim);dState.fontStyle=FontStyles.Bold;
            dTeam=kit.Text("Room team",roomDetail,x+8,Main+66,w-16,12,11.5f,DeskKit.Ink);
            dTime=kit.Text("Room time",roomDetail,x+8,Main+80,w-16,11,10.5f,DeskKit.Ink);
            dMore=kit.Text("Room more",roomDetail,x+8,Main+93,w-16,11,10.5f,DeskKit.Dim);
            dPeople=kit.Text("Room people",roomDetail,x+8,Main+112,w-16,24,10f,DeskKit.Ink);dPeople.textWrappingMode=TextWrappingModes.Normal;dPeople.verticalAlignment=VerticalAlignmentOptions.Top;
            dLast=kit.Text("Room last",roomDetail,x+8,Main+132,w-16,10,9.5f,DeskKit.Dim);
            DeskKit.Box("Split",roomDetail,x+8,Main+142,w-16,1,DeskKit.Line);
            // Who goes in: the teams as a strip of small chips (the same pick as the chips on the grid's column).
            dSend=kit.Text("Send caption",roomDetail,x+8,Main+150,w-16,10,9.5f,DeskKit.Dim);
            DeskKit.Box("Visit split",roomDetail,x+8,Main+230,w-16,1,DeskKit.Line);
            dVisit=kit.Text("Visit note",roomDetail,x+8,Main+237,w-16,10,9.5f,DeskKit.Dim);
            dGo=kit.Button(roomDetail,L.T("Туда"),()=>{},.5f);dHome=kit.Button(roomDetail,L.T("Назад в зал"),GoHome,.5f);DeskKit.Colour(dGo,DeskKit.Gold);
            dStart=kit.Button(roomDetail,L.T("Старт"),()=>{},.5f);dRival=kit.Button(roomDetail,L.T("Соперник"),()=>{},.5f);dHint=kit.Button(roomDetail,L.T("Подсказка"),()=>{},.5f);dSkip=kit.Button(roomDetail,L.T("Пропуск"),()=>{},.5f);
            // The room's commands stand on plates, as on the DJ desk (DeskKit.DeskPlate): «Туда» is the primary one.
            foreach(var (b,look) in new[]{(dGo,DeskPlate.Kind.Primary),(dHome,DeskPlate.Kind.Plain),(dStart,DeskPlate.Kind.Primary),(dRival,DeskPlate.Kind.Primary),(dHint,DeskPlate.Kind.Plain),(dSkip,DeskPlate.Kind.Danger)})
                dPlates[b]=new DeskPlate(b,kit.Font,null,look){Height=16};
            // «+30 с», «+1 мин», «+3 мин» at the right of the state's own clock (DeskTime.cs).
            dTimes=TimeButtons(roomDetail,TimeScale);foreach(var b in dTimes)dPlates[b]=new DeskPlate(b,kit.Font){Height=14,Pad=4};
            DeskKit.Show(roomDetail,false);
        }
        /// (2.37) Every team that waits in the hall takes its seats: one press for a world that knows it, else team by team.
        static void BoardAll()
        {
            if(NativeCabaretClient.Implements("teams_board")){Do(new JObject{{"do","aboard"}});return;}
            foreach(var t in Teams)if((string)t["place"]=="hall")Do(new JObject{{"do","send"},{"team",(int)t["id"]},{"place","train"}});
        }
        RawImage Picture(string name,Transform parent,float x,float y,float w,float h)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(RawImage));go.transform.SetParent(parent,false);DeskKit.Put((RectTransform)go.transform,x,y,w,h);
            var picture=go.GetComponent<RawImage>();picture.raycastTarget=false;picture.color=Color.white;picture.enabled=false;return picture;
        }
        // ---- the midnight goal (2.25 world: «goal», «goal_suggested», «struck»): a slider; a goal at or under what is
        // solved strikes midnight at once and asks «Точно?» on the button beside it.
        DeskFader goalFader;MenuButton goalSure;int goalWanted=12,goalPending;
        static bool GoalOpen{get{var q=NativeCabaretClient.Quest;return q?["goal"]!=null&&((ulong?)q["struck"]??0)==0;}}
        void SetGoal(int rooms)
        {
            var quest=NativeCabaretClient.Quest;if(quest==null)return;rooms=Mathf.Clamp(rooms,1,60);goalWanted=rooms;
            if(rooms<=Solved(quest)){goalPending=rooms;ask.Ask("goal");confirmWhat=L.T("полночь сразу: решено уже ")+Solved(quest)+L.T(", цель ")+rooms;Refresh(true);}
            else{goalPending=0;Do(new JObject{{"do","goal"},{"rooms",rooms}});}
        }
        void TurnRooms(int step){int pages=RoomPages;if(pages<2)return;roomPage=(roomPage+step+pages)%pages;gridShape=null;Refresh(true);}
        int RoomPages{get{int n=RoomCount;return Math.Max(1,(n+Columns*CardRows-1)/(Columns*CardRows));}}
        void PickRoom(int index)
        {
            int from=roomPicked;
            roomPicked=index;if(previews!=null)previews.Selected=index;dLaid=null;dVisitLaid=null;stripShape=null;
            // Back on the grid: the page that holds the room just looked at.
            if(index>=0)roomPage=index/(Columns*CardRows);gridShape=null;
            kit.Click();Refresh(true);Wire();
            // The gamepad's focus: into the room's commands, and back onto its card.
            if(index>=0){if(from<0)PadMenu.Want(()=>roomDetail);}else PadMenu.Want(()=>cards.FirstOrDefault(c=>c.Index==from)?.Rect??(Transform)grid);
        }
        void StepRoom(int step){int n=RoomCount;if(n==0)return;PickRoom(((roomPicked<0?0:roomPicked)+step+n)%n);}
        /// The pictures stop (camera destroyed, textures freed): the section left, the desk closed or covered.
        void StopPreviews(){previews?.Release();previews=null;foreach(var c in cards)if(c.Picture){c.Picture.texture=null;c.Picture.enabled=false;}if(bigPicture){bigPicture.texture=null;bigPicture.enabled=false;}}
        /// A command on its plate: the word sits one padding in, the plate round it; returns the plate's width.
        float OnPlate(MenuButton b,float x,float y){var p=dPlates[b];float w=kit.Place(b,x+p.Pad,y);p.Fit(12f,-y);return w+2*p.Pad;}
        static bool OverButton(Card c)=>new[]{c.Start,c.Hint,c.Skip,c.Rival}.Concat(c.Time).Any(b=>b&&b.gameObject.activeSelf&&DeskKit.Over((RectTransform)b.transform));
        void FrameRooms()
        {
            FrameVisit();
            var defs=NativeCabaretClient.QuestDefs;var roomDefs=defs?["rooms"] as JArray;
            if(roomDefs==null){StopPreviews();return;}
            previews??=new RoomPreviews{Selected=roomPicked};
            var players=Players;var runs=NativeCabaretClient.Quest?["rooms"] as JArray;
            bool Occupied(int i)=>runs!=null&&i<runs.Count&&((int?)runs[i]["team"]??0)!=0||players.Any(p=>WingOf(p)==i);
            TimeKeys(roomPicked>=0?roomPicked:hoveredCard?.Index??-1);
            if(roomPicked>=0)
            {
                foreach(var p in dPlates.Values)p.Frame();
                previews.Frame(roomDefs,players,new[]{roomPicked},Occupied);
                var big=previews.Big(roomPicked);if(bigPicture.texture!=big){bigPicture.texture=big;bigPicture.enabled=big;}
                bool overBig=DeskKit.Over(bigPicture.rectTransform);DeskKit.Tint(bigEdge,overBig?DeskKit.Gold:DeskKit.Line);
                if(DeskKit.Pressed&&overBig){PickRoom(-1);return;}
                var keys=UnityEngine.InputSystem.Keyboard.current;
                if(!Typing&&SemiFunc.NoTextInputsActive()&&(Input.GetKeyDown(KeyCode.LeftArrow)||keys!=null&&keys.leftArrowKey.wasPressedThisFrame))StepRoom(-1);
                else if(!Typing&&SemiFunc.NoTextInputsActive()&&(Input.GetKeyDown(KeyCode.RightArrow)||keys!=null&&keys.rightArrowKey.wasPressedThisFrame))StepRoom(1);
                return;
            }
            dealSize.Frame();goalFader.Frame();
            previews.Frame(roomDefs,players,cards.Select(c=>c.Index).ToArray(),Occupied);
            foreach(var c in cards){var small=previews.Small(c.Index);if(c.Picture.texture!=small){c.Picture.texture=small;c.Picture.enabled=small;}}
            if(DeskKit.Over(grid)&&Time.unscaledTime>=gridWheelAt)
            {
                float wheel=Input.mouseScrollDelta.y;var mouse=UnityEngine.InputSystem.Mouse.current;if(Mathf.Abs(wheel)<.01f&&mouse!=null)wheel=mouse.scroll.ReadValue().y;
                if(Mathf.Abs(wheel)>.01f){TurnRooms(wheel>0?-1:1);gridWheelAt=Time.unscaledTime+.25f;}
            }
            if(DeskKit.Pressed&&dragged==null)foreach(var c in chips)if(c.Rect&&DeskKit.Over(c.Rect)){BeginDrag(new TeamDrag{Team=c.Team},TeamLabel(Teams,c.Team));break;}
            // A card's own area (not its buttons) enlarges the room; its edge lights up under the pointer.
            Card hover=dragLive?null:cards.FirstOrDefault(c=>c.Rect&&DeskKit.Over(c.Rect)&&!OverButton(c));
            if(hover!=hoveredCard){if(hover!=null)kit.Hover();hoveredCard=hover;foreach(var c in cards)DeskKit.Tint(c.Edge,c==hover?DeskKit.Gold:DeskKit.Line);}
            if(DeskKit.Pressed&&dragged==null&&hover!=null){PickRoom(hover.Index);return;}
            // Where a dragged team would go: the rooms it fits light up, the one under the pointer brightest.
            var over=DropOver;var drag=dragLive?dragged as TeamDrag:null;
            foreach(var c in cards)if(c.Rect)DeskKit.Tint(c.Back,c.Rect==over?new Color(1f,.84f,.42f,.30f):drag!=null&&Free(c.Index)&&Fits(c.Index,drag.Team)?new Color(1f,.84f,.42f,.13f):c.Tone);
        }
        sealed class TeamDrag{internal int Team;}
        static bool Free(int index){var runs=NativeCabaretClient.Quest?["rooms"] as JArray;return runs!=null&&index>=0&&index<runs.Count&&((int?)runs[index]["team"]??0)==0;}
        static int RunTeam(int index)=>(int?)(NativeCabaretClient.Quest?["rooms"] as JArray)?[index]?["team"]??0;
        /// A curling room whose team waits for a rival (nobody has thrown yet): the 2.25 new rooms' «team against team».
        static bool RivalOpen(int index)
        {
            var d=NativeCabaretClient.QuestDefs?["rooms"]?[index];var run=(NativeCabaretClient.Quest?["rooms"] as JArray)?[index];
            return d!=null&&run!=null&&(string)d["puzzle"]?["type"]=="curling"&&((int?)run["team"]??0)!=0&&!(run["finale"] is JObject)&&run["state"] is JObject st&&((int?)st["rival"]??0)==0&&((int?)st["delivered"]??0)==0;
        }
        static int Members(int team)=>((Teams.FirstOrDefault(t=>(int)t["id"]==team)?["members"]) as JArray)?.Count??0;
        static bool Fits(int index,int team){var d=NativeCabaretClient.QuestDefs?["rooms"]?[index];if(d==null)return false;int n=Members(team),least=(int?)d["min"]??1,most=(int?)d["max"]??0;return n>0&&n>=least&&(most==0||n<=most);}
        /// Why the picked team cannot go into a free room, said on its card ("" when it can).
        static string Misfits(int sending,int least,int most,bool playing)=>playing?L.T("выбранная команда в комнате"):sending==0?"":most>0&&sending>most?sending+L.T(" чел. — мест ")+most:sending<least?sending+L.T(" чел. — нужно ")+least:"";
        static string Seats(int least,int most)=>(most>0?(least>1?least+"–"+most:L.T("до ")+most):L.T("от ")+least)+L.T(" игроков");
        /// A room's state in a word or two and its colour, for the enlarged room.
        static (string word,Color tone) RoomWord(JObject run)
        {
            int playing=(int?)run?["team"]??0;
            if(playing!=0&&run["finale"] is JObject fin){bool won=(string)fin["outcome"]=="solved";return (won?L.T("РЕШЕНА"):L.T("НЕ УСПЕЛИ"),won?DeskKit.Go:DeskKit.Late);}
            if(playing!=0){int left=(int?)run["remaining"]??0;return (L.T("ИДЁТ ")+Clock(left),left<30?DeskKit.Late:DeskKit.Busy);}
            return (L.T("СВОБОДНА"),DeskKit.Dim);
        }
        void RefreshRooms(bool force)
        {
            var quest=NativeCabaretClient.Quest;var defs=NativeCabaretClient.QuestDefs;
            bool picked=roomPicked>=0&&quest!=null&&defs!=null;
            DeskKit.Show(grid,!picked);DeskKit.Show(teamPanel,!picked);DeskKit.Show(roomDetail,picked);
            Hint=Pad.On?picked?Pad.Word("buttonEast")+L.T(" — все комнаты · ")+Pad.Word("leftTrigger")+"/"+Pad.Word("rightTrigger")+L.T(" — соседние комнаты"):Pad.Word("buttonSouth")+L.T(" на комнате — крупно · ")+Pad.Word("leftTrigger")+"/"+Pad.Word("rightTrigger")+L.T(" — страницы"):picked&&TimeOpen((NativeCabaretClient.Quest?["rooms"] as JArray)?.ElementAtOrDefault(roomPicked) as JObject)?L.T("←/→ — соседние комнаты · Z, X, C — +30 с, +1, +3 мин"):picked?L.T("Esc — закрыть · PgUp/PgDn или ←/→ — соседние комнаты"):L.T("клик по комнате — крупно · команду можно тянуть на комнату");
            if(quest==null||defs==null){DeskKit.Say(gridCaption,L.T("Квест недоступен на этом сервере"));DeskKit.Enable(pagePrev,false);DeskKit.Enable(pageNext,false);roomPicked=-1;return;}
            var teams=Teams;var players=Players;
            if(teams.Length>0&&teams.All(t=>(int)t["id"]!=team))team=(int)teams[0]["id"];if(teams.Length==0)team=0;lastTeam=team;
            var roomDefs=(JArray)defs["rooms"];var runs=(JArray)quest["rooms"];int pages=RoomPages;roomPage=Mathf.Clamp(roomPage,0,pages-1);
            if(roomPicked>=roomDefs.Count){roomPicked=-1;picked=false;}
            int per=Columns*CardRows,first=roomPage*per,count=Math.Min(per,Math.Min(roomDefs.Count,runs.Count)-first);
            int busy=runs.Count(r=>((int?)r["team"]??0)>0),inside=players.Count(p=>WingOf(p)>=0);
            DeskKit.Enable(pagePrev,pages>1&&!picked);DeskKit.Enable(pageNext,pages>1&&!picked);
            if(picked)
            {
                var d=roomDefs[roomPicked];
                DeskKit.Say(gridCaption,L.T("КОМНАТА ")+(roomPicked+1)+L.T(" ИЗ ")+roomDefs.Count+" · "+((string)d["puzzle"]?["type"]=="voyage"?L.T("камера едет с командой"):L.T("живая картинка"))+L.T(" · клик по ней — все комнаты"));
                RefreshRoomDetail(roomDefs,runs,teams,players,quest);
                return;
            }
            DeskKit.Say(gridCaption,L.T("КОМНАТЫ · ")+roomDefs.Count+L.T(" · идут ")+busy+(inside>0?L.T(" · в комнатах ")+inside+L.T(" чел."):"")+(pages>1?L.T(" · страница ")+(roomPage+1)+L.T(" из ")+pages:""));
            string shape=first+"|"+count;
            if(force||shape!=gridShape)
            {
                bool rebuilt=shape!=gridShape;gridShape=shape;
                if(rebuilt){foreach(var c in cards)if(c.Rect)Destroy(c.Rect.gameObject);cards.Clear();hoveredCard=null;targets.RemoveAll(t=>t.rect==null||t.rect.IsChildOf(grid));
                    float cw=(GridW-(Columns-1)*CardGap)/Columns;
                    for(int i=0;i<count;i++)cards.Add(MakeCard(first+i,(i%Columns)*(cw+CardGap),(i/Columns)*(CardH+CardGap),cw));
                    Wire();}
            }
            var pickedTeam=teams.FirstOrDefault(t=>(int)t["id"]==team);int sending=((pickedTeam?["members"]) as JArray)?.Count??0;
            bool pickedPlaying=Playing(pickedTeam);
            var results=(JArray)quest["results"];
            foreach(var c in cards)
            {
                int i=c.Index;var d=roomDefs[i];var run=(JObject)runs[i];int playing=(int?)run["team"]??0;string id=(string)d["id"],name=(string)d["title"];
                int least=(int?)d["min"]??1,most=(int?)d["max"]??0;
                DeskKit.Say(c.Title,name);
                if(playing!=0&&run["finale"] is JObject fin)
                {
                    bool won=(string)fin["outcome"]=="solved";Color tone=won?DeskKit.Go:DeskKit.Late;
                    DeskKit.Say(c.State,won?L.T("ФИНАЛ · РЕШЕНО"):L.T("ФИНАЛ · ВРЕМЯ"));DeskKit.Tint(c.State,tone);DeskKit.Tint(c.Bar,DeskKit.TeamColour(playing));
                    DeskKit.Say(c.Line,TeamLabel(teams,playing));DeskKit.Tint(c.Line,DeskKit.TeamColour(playing));
                    DeskKit.Say(c.Sub,won?"+"+(int?)fin["points"]+L.T(" очк.")+((bool?)fin["record"]==true?L.T(" · рекорд!"):""):L.T("время вышло"));DeskKit.Tint(c.Sub,won?DeskKit.Gold:DeskKit.Dim);
                    c.Tone=won?CardWon:CardLate;Progress(c,0,tone);
                    DeskKit.Enable(c.Start,false);DeskKit.Enable(c.Hint,false);DeskKit.Enable(c.Skip,true);DeskKit.Enable(c.Rival,false);
                    DeskKit.Relabel(c.Skip,Sure("skip"+id,L.T("Пропуск")));
                    DeskKit.Rebind(c.Skip,()=>Confirmed("skip"+id,L.T("закончить финал «")+name+L.T("» сейчас"),()=>Do(new JObject{{"do","skip"},{"room",id}})));
                }
                else if(playing!=0)
                {
                    int left=(int?)run["remaining"]??0,limit=(int?)run["limit"]??0;Color tone=left<30?DeskKit.Late:DeskKit.Busy;
                    DeskKit.Say(c.State,L.T("ИДЁТ ")+Clock(left));DeskKit.Tint(c.State,tone);DeskKit.Tint(c.Bar,DeskKit.TeamColour(playing));
                    int rival=(int?)run["state"]?["rival"]??0;
                    int mistakes=(int?)run["mistakes"]??0;
                    DeskKit.Say(c.Line,rival!=0?Short(TeamLabel(teams,playing),9)+" vs "+Short(TeamLabel(teams,rival),9):Short(TeamLabel(teams,playing),11)+" · "+(mistakes>0?L.T("ош. ")+mistakes:Members(playing)+L.T(" чел."))+(!string.IsNullOrEmpty((string)run["hint"])?L.T(" · подск."):""));DeskKit.Tint(c.Line,DeskKit.TeamColour(playing));
                    DeskKit.Say(c.Sub,"");
                    c.Tone=left<30?CardLate:CardBusy;Progress(c,limit>0?Mathf.Clamp01(left/(float)limit):0,tone);
                    // Кёрлинг (2.25 new rooms): before the first stone a second team can be started into it as the rival.
                    bool versus=RivalOpen(i)&&team!=playing&&sending>0&&!pickedPlaying;
                    DeskKit.Enable(c.Rival,versus);if(versus){int send=team;DeskKit.Rebind(c.Rival,()=>Do(new JObject{{"do","start"},{"team",send},{"room",id}}));}
                    DeskKit.Enable(c.Start,false);DeskKit.Enable(c.Hint,!versus);DeskKit.Enable(c.Skip,true);
                    DeskKit.Rebind(c.Hint,()=>Do(new JObject{{"do","hint"},{"room",id}}));
                    DeskKit.Relabel(c.Skip,Sure("skip"+id,L.T("Пропуск")));
                    DeskKit.Rebind(c.Skip,()=>Confirmed("skip"+id,SkipWhat(name,teams,playing),()=>Do(new JObject{{"do","skip"},{"room",id}})));
                }
                else
                {
                    // Whether the picked team fits, said on the card before the press rather than refused after it.
                    string why=teams.Length==0?"":Misfits(sending,least,most,pickedPlaying);bool can=teams.Length>0&&sending>0&&why.Length==0;
                    DeskKit.Say(c.State,L.T("СВОБОДНА"));DeskKit.Tint(c.State,can?FreeWord:DeskKit.Dim);DeskKit.Tint(c.Bar,can?DeskKit.Go:DeskKit.Free);
                    DeskKit.Say(c.Line,why.Length>0?why:Seats(least,most));DeskKit.Tint(c.Line,why.Length>0&&!pickedPlaying?Misfit:DeskKit.Dim);
                    var last=results.LastOrDefault(r=>(string)r["room"]==id);
                    int people=players.Count(p=>WingOf(p)==i);
                    DeskKit.Say(c.Sub,people>0?L.T("внутри ")+people+L.T(" чел."):last!=null?Short(TeamLabel(teams,(int)last["team"]),10)+": "+OutcomeLabel(last,L.T("решили"))+" "+Clock((int)last["seconds"]):"");
                    DeskKit.Tint(c.Sub,DeskKit.Dim);
                    c.Tone=teams.Length==0?CardFree:can?CardFits:CardShut;Progress(c,-1,DeskKit.Free);
                    DeskKit.Enable(c.Start,can);DeskKit.Enable(c.Hint,false);DeskKit.Enable(c.Skip,false);DeskKit.Enable(c.Rival,false);
                    int send=team;DeskKit.Rebind(c.Start,()=>Do(new JObject{{"do","start"},{"team",send},{"room",id}}));
                }
                ShowTime(c.Time,run,id);
                if(!dragLive)DeskKit.Tint(c.Back,c.Tone);
                LayCard(c);
            }
            RefreshChips(teams,players,defs);
            int fitting=cards.Count(c=>Free(c.Index)&&Fits(c.Index,team));
            if(sending>0&&!pickedPlaying&&fitting==0&&cards.Any(c=>Free(c.Index))){DeskKit.Say(teamLegend,L.T("в ")+sending+L.T(" чел. — ни одна свободная комната на странице"));DeskKit.Tint(teamLegend,Misfit);}
            else DeskKit.Tint(teamLegend,DeskKit.Dim);
            int guests=players.Count(p=>PlayerList.Plays(PlayerList.Role(p)));
            // Until the host moves the slider, it offers the smallest size that makes no more than eight teams.
            if(!sizeTouched&&!dealSize.Dragging)size=Mathf.Clamp(Math.Max(4,(guests+7)/8),1,8);
            int made=(guests+size-1)/Math.Max(1,size);
            int roomMost=roomDefs.Select(r=>(int?)r["max"]??0).Where(m=>m>0).DefaultIfEmpty(0).Min();
            DeskKit.Say(dealLine,Num(guests,L.T("гость"),L.T("гостя"),L.T("гостей"))+" → "+Num(made,L.T("команда"),L.T("команды"),L.T("команд"))+(made>8?L.T(" · больше 8!"):roomMost>0&&size>roomMost?L.T(" · есть комнаты до ")+roomMost:""));
            DeskKit.Tint(dealLine,made>8||roomMost>0&&size>roomMost?Misfit:DeskKit.Dim);
            DeskKit.Relabel(deal,Sure("deal",L.T("Раздать")));kit.Place(deal,W-12-8-CabaretPauseMenu.Fit(deal,kit.Type)*.5f,Main+186);
            bool waits=Teams.Any(t=>(string)t["place"]=="hall");DeskKit.Show(boardAll,Teams.Length>0);DeskKit.Enable(boardAll,waits);
            DeskKit.Relabel(boardAll,Sure("board",L.T("Всех на поезд")));kit.Place(boardAll,W-12-8-CabaretPauseMenu.Fit(boardAll,kit.Type)*.46f,Main+152);
            int level=LevelOf(quest["difficulty"]);bool levelled=quest["difficulty"]!=null;
            for(int i=0;i<3;i++){DeskKit.Enable(levels[i],levelled);DeskKit.Colour(levels[i],i==level?DeskKit.Gold:new Color(.7f,.76f,.82f));}
            bool goalOpen=GoalOpen;goalFader.Visible(goalOpen);DeskKit.Enable(goalSure,goalOpen);
            DeskKit.Say(goalCaption,goalOpen?L.T("ВЕСЬ ВЕЧЕР · ПОЛНОЧЬ — РЕШЕНО ")+Solved(quest)+L.T(" ИЗ"):L.T("ВЕСЬ ВЕЧЕР"));
            if(goalOpen)
            {
                if(!goalFader.Dragging&&confirming!="goal")goalWanted=Goal(quest,defs);
                int suggested=(int?)quest["goal_suggested"]??goalWanted;
                if(confirming=="goal"){DeskKit.Relabel(goalSure,L.T("Точно?"));int g=goalPending;DeskKit.Rebind(goalSure,()=>{if(ask.Press("goal"))Do(new JObject{{"do","goal"},{"rooms",g}});Refresh(true);});}
                else{DeskKit.Relabel(goalSure,L.T("совет ")+suggested);DeskKit.Enable(goalSure,suggested!=goalWanted);DeskKit.Rebind(goalSure,()=>SetGoal(suggested));}
                kit.Place(goalSure,W-12-10-CabaretPauseMenu.Fit(goalSure,kit.Type)*.42f,Main+225);
            }
            DeskKit.Relabel(midnight,Sure("finale",L.T("Полночь")));DeskKit.Relabel(reset,Sure("reset",L.T("Сброс вечера")));
            float dx=SideX+14;dx+=kit.Place(midnight,dx,Main+258)+16;kit.Place(reset,dx,Main+258);
        }
        /// A team in a room (not in the hall or on the train) cannot be sent into another.
        static bool Playing(JObject team)=>team!=null&&((string)team["place"]??"hall")!="hall"&&(string)team["place"]!="train";
        static string SkipWhat(string room,JObject[] teams,int playing)=>L.T("пропустить «")+room+L.T("» для ")+TeamLabel(teams,playing)+L.T(" — команда выйдет без решения");
        /// The bar of time left along the card's foot (-1: none).
        static void Progress(Card c,float left,Color tone)
        {
            DeskKit.Show(c.Track,left>=0);DeskKit.Show(c.Progress,left>=0);if(left<0)return;
            float w=c.Rect.rect.width-8;c.Progress.rectTransform.sizeDelta=new Vector2(Mathf.Max(0,w*left),3);DeskKit.Tint(c.Progress,tone);
        }
        Card MakeCard(int index,float x,float y,float w)
        {
            // «Quest row»: the release probes find a room's buttons by the row's first text (the room's title).
            var c=new Card{Index=index,Tone=CardFree};c.Rect=DeskKit.Node("Quest row",grid,x,y,w,CardH);
            c.Edge=DeskKit.Box("Edge",c.Rect,-1,-1,w+2,CardH+2,DeskKit.Line);
            // The room's live picture under a shade, the card's state tint over it, the words on top.
            DeskKit.Box("Screen",c.Rect,0,0,w,CardH,ScreenBack);
            c.Picture=Picture("Quest preview",c.Rect,0,0,w,CardH);
            DeskKit.Box("Shade",c.Rect,0,0,w,CardH,Shade);
            c.Back=DeskKit.Box("Card",c.Rect,0,0,w,CardH,CardFree);c.Bar=DeskKit.Box("State",c.Rect,0,0,3,CardH,DeskKit.Free);
            c.Title=kit.Text("Title",c.Rect,8,9,w-12,12,11.5f,DeskKit.Ink);
            c.State=kit.Text("State",c.Rect,8,24,w-12,15,14.5f,DeskKit.Dim);c.State.fontStyle=FontStyles.Bold;
            c.Line=kit.Text("Line",c.Rect,8,38,w-12,11,10f,DeskKit.Dim);
            c.Sub=kit.Text("Sub",c.Rect,8,50,w-12,10,9.5f,DeskKit.Dim);
            c.Track=DeskKit.Box("Time track",c.Rect,4,CardH-4,w-8,3,new Color(1,1,1,.08f));c.Progress=DeskKit.Box("Time left",c.Rect,4,CardH-4,w-8,3,DeskKit.Busy);
            c.Start=kit.Button(c.Rect,L.T("Старт"),()=>{},.5f);c.Hint=kit.Button(c.Rect,L.T("Подсказка"),()=>{},.44f);c.Skip=kit.Button(c.Rect,L.T("Пропуск"),()=>{},.44f);c.Rival=kit.Button(c.Rect,L.T("Соперник"),()=>{},.5f);DeskKit.Colour(c.Rival,DeskKit.Gold);
            c.Time=TimeButtons(c.Rect,TimeScale);
            PadSpot.Make(c.Rect,null,new Vector2(10,9));
            int at=index;Target(c.Rect,o=>o is TeamDrag d&&(Free(at)&&Fits(at,d.Team)||RivalOpen(at)&&RunTeam(at)!=d.Team&&Members(d.Team)>0),o=>{var d=(TeamDrag)o;team=d.Team;lastTeam=team;var defs=NativeCabaretClient.QuestDefs;Do(new JObject{{"do","start"},{"team",d.Team},{"room",(string)defs["rooms"][at]["id"]}});});
            return c;
        }
        void LayCard(Card c)
        {
            var shown=new[]{c.Skip,c.Hint,c.Start,c.Rival}.Where(b=>b&&b.gameObject.activeSelf).ToArray();
            bool timed=c.Time[0].gameObject.activeSelf;string laid=(timed?"+|":"")+string.Join("|",shown.Select(DeskKit.Label));if(laid==c.Laid)return;c.Laid=laid;
            LayCardLines(c,timed);
            float w=c.Rect.rect.width,right=w-6;
            foreach(var b in shown){bool top=b==c.Start||b==c.Rival;float s=top?.5f:.44f;float bw=CabaretPauseMenu.Fit(b,kit.Type)*s;kit.Place(b,top?w-6-bw:right-bw,top?timed?18:24:timed?50:49);if(!top)right-=bw+8;}
            // The bottom words stop short of the buttons beside them.
            float used=shown.Where(b=>b!=c.Start&&b!=c.Rival).Sum(b=>CabaretPauseMenu.Fit(b,kit.Type)*.44f+8);
            c.Sub.rectTransform.sizeDelta=new Vector2(Mathf.Max(20,w-12-used),c.Sub.rectTransform.sizeDelta.y);
            var up=c.Start.gameObject.activeSelf?c.Start:c.Rival.gameObject.activeSelf?c.Rival:null;
            c.State.rectTransform.sizeDelta=new Vector2(up?w-12-CabaretPauseMenu.Fit(up,kit.Type)*.5f-4:w-12,c.State.rectTransform.sizeDelta.y);
        }
        void RefreshChips(JObject[] teams,JObject[] players,JObject defs)
        {
            float x=SideX,w=SideW;
            string shape=string.Join(",",teams.Select(t=>(int)t["id"]));
            if(shape!=chipShape)
            {
                chipShape=shape;foreach(var c in chips)if(c.Rect)Destroy(c.Rect.gameObject);chips.Clear();
                float cw=(w-16-6)/2;
                for(int i=0;i<teams.Length&&i<8;i++)
                {
                    int id=(int)teams[i]["id"];var c=new Chip{Team=id};c.Rect=DeskKit.Node("Team chip",teamPanel,x+8+(i%2)*(cw+6),Main+18+(i/2)*21,cw,18);
                    c.Back=DeskKit.Box("Chip",c.Rect,0,0,cw,18,DeskKit.PanelHi);c.Swatch=DeskKit.Box("Team colour",c.Rect,0,0,4,18,DeskKit.TeamColour(id));
                    c.Button=kit.Button(c.Rect,L.T("команда ")+id,()=>{team=id;lastTeam=id;Refresh(true);},.46f);
                    chips.Add(c);
                }
                Wire();
            }
            DeskKit.Say(teamCaption,teams.Length==0?L.T("КОМАНДЫ"):L.T("КОМАНДЫ — выберите или тяните на комнату"));
            DeskKit.Show(noTeams,teams.Length==0);DeskKit.Show(noTeamsHint,teams.Length==0);
            if(teams.Length==0){int guests=players.Count(p=>PlayerList.Plays(PlayerList.Role(p)));DeskKit.Say(noTeamsHint,guests>0?L.T("гостей в зале: ")+guests+L.T(" — раздайте их ниже ↓"):L.T("гостей в зале нет"));}
            DeskKit.Say(teamLegend,teams.Length==0?"":L.T("белые — в зале · голубые — в поезде · жёлтые — в комнате"));
            foreach(var c in chips)
            {
                var t=teams.FirstOrDefault(z=>(int)z["id"]==c.Team);if(t==null)continue;string place=(string)t["place"];
                DeskKit.Relabel(c.Button,Short(TeamLabel(teams,c.Team),13)+" · "+((JArray)t["members"]).Count);kit.Place(c.Button,8,9);
                bool chosen=c.Team==team;DeskKit.Tint(c.Back,chosen?new Color(1f,.84f,.42f,.26f):DeskKit.PanelHi);
                DeskKit.Colour(c.Button,chosen?DeskKit.Gold:PlaceColour(place));
            }
            var sel=teams.FirstOrDefault(z=>(int)z["id"]==team);
            if(sel!=null)
            {
                string place=(string)sel["place"];string where=place=="hall"?L.T("в зале"):place=="train"?L.T("в поезде"):L.T("в «")+(((JArray)defs["rooms"]).FirstOrDefault(r=>(string)r["id"]==place)?["title"]?.ToString()??place)+L.Close;
                DeskKit.Say(teamLine,TeamLabel(teams,team)+" · "+((JArray)sel["members"]).Count+L.T(" чел. · ")+where);DeskKit.Tint(teamLine,DeskKit.TeamColour(team));
            }
            else{DeskKit.Say(teamLine,teams.Length==0?"":L.T("выберите команду"));DeskKit.Tint(teamLine,DeskKit.Ink);}
            foreach(var b in new[]{teamName,teamHall,teamTrain})DeskKit.Enable(b,sel!=null);
        }
        static Color PlaceColour(string place)=>place=="hall"?DeskKit.Ink:place=="train"?DeskKit.Cold:DeskKit.Busy;
        void RefreshRoomDetail(JArray roomDefs,JArray runs,JObject[] teams,JObject[] players,JObject quest)
        {
            int i=roomPicked;var d=(JObject)roomDefs[i];var run=i<runs.Count?(JObject)runs[i]:null;int playing=(int?)run?["team"]??0;
            string id=(string)d["id"],name=(string)d["title"];int least=(int?)d["min"]??1,most=(int?)d["max"]??0;
            DeskKit.Say(dTitle,name);
            var (word,tone)=RoomWord(run);DeskKit.Say(dState,word);DeskKit.Tint(dState,tone);
            var inside=players.Where(p=>WingOf(p)==i).Select(p=>(int)p["actor"]).ToArray();
            int rival=(int?)run?["state"]?["rival"]??0;bool finale=run?["finale"] is JObject;
            if(playing!=0)
            {
                DeskKit.Say(dTeam,Short(TeamLabel(teams,playing),14)+(rival!=0?" vs "+Short(TeamLabel(teams,rival),12):" · "+Members(playing)+L.T(" чел.")));DeskKit.Tint(dTeam,DeskKit.TeamColour(playing));
                int left=(int?)run["remaining"]??0,limit=(int?)run["limit"]??(int?)d["limit"]??0,penalty=(int?)run["penalty"]??0;
                DeskKit.Say(dTime,run["finale"] is JObject fin?((string)fin["outcome"]=="solved"?"+"+(int?)fin["points"]+L.T(" очк.")+((bool?)fin["record"]==true?L.T(" · рекорд!"):""):L.T("время вышло")):L.T("прошло ")+Clock(Math.Max(0,limit-left-penalty))+L.T(" · осталось ")+Clock(left)+Added(run));
                int mistakes=(int?)run["mistakes"]??0;bool hinted=!string.IsNullOrEmpty((string)run["hint"]);
                DeskKit.Say(dMore,L.T("ошибок: ")+mistakes+" · "+(hinted?L.T("подсказка взята"):L.T("без подсказки"))+(run["level"]!=null?" · "+LevelWords[LevelOf(run["level"])]:""));DeskKit.Tint(dMore,DeskKit.Dim);
            }
            else
            {
                DeskKit.Say(dTeam,Seats(least,most));DeskKit.Tint(dTeam,DeskKit.Dim);
                DeskKit.Say(dTime,L.T("на комнату ")+Clock((int?)d["limit"]??0));DeskKit.Say(dMore,"");
            }
            DeskKit.Say(dPeople,inside.Length==0?L.T("внутри никого"):L.T("внутри: ")+string.Join(", ",inside.Select(a=>Short(Name(a),18))));
            var results=quest["results"] as JArray;var last=results?.LastOrDefault(r=>(string)r["room"]==id);
            DeskKit.Say(dLast,last!=null?L.T("последний раз: ")+Short(TeamLabel(teams,(int)last["team"]),14)+" — "+OutcomeLabel(last,L.T("решили"))+" "+Clock((int)last["seconds"])+Added(last):"");
            bool live=previews?.Big(i)!=null;
            DeskKit.Say(bigBlank,live?"":RoomPreviews.HasView(d)?L.T("снимаю…"):L.T("нет вида"));
            // Who goes in: the picked team, chosen on the strip (the same pick as the grid's chips).
            var pickedTeam=teams.FirstOrDefault(t=>(int)t["id"]==team);int sending=((pickedTeam?["members"]) as JArray)?.Count??0;bool pickedPlaying=Playing(pickedTeam);
            RefreshStrip(teams,playing,rival);
            bool canStart=playing==0&&pickedTeam!=null&&sending>0&&Misfits(sending,least,most,pickedPlaying).Length==0;
            bool versus=playing!=0&&RivalOpen(i)&&team!=playing&&sending>0&&!pickedPlaying;
            string why=playing==0&&pickedTeam!=null?Misfits(sending,least,most,pickedPlaying):"";
            DeskKit.Say(dSend,teams.Length==0?L.T("команд нет — «Раздать» на общей странице"):why.Length>0?L.T("КТО ИДЁТ · ")+why:playing!=0&&!versus?L.T("КОМАНДЫ · ")+(rival!=0?L.T("обе в игре"):L.T("в комнате ")+Short(TeamLabel(teams,playing),14)):L.T("КТО ИДЁТ — выберите команду"));
            DeskKit.Tint(dSend,why.Length>0?Misfit:DeskKit.Dim);
            DeskKit.Enable(dStart,canStart);DeskKit.Enable(dRival,versus);DeskKit.Enable(dHint,playing!=0&&!finale&&!versus);DeskKit.Enable(dSkip,playing!=0);
            if(canStart){int send=team;DeskKit.Relabel(dStart,L.T("Старт · ")+Short(TeamLabel(teams,send),12));DeskKit.Rebind(dStart,()=>Do(new JObject{{"do","start"},{"team",send},{"room",id}}));}
            if(versus){int send=team;DeskKit.Relabel(dRival,L.T("Соперник · ")+Short(TeamLabel(teams,send),10));DeskKit.Rebind(dRival,()=>Do(new JObject{{"do","start"},{"team",send},{"room",id}}));}
            if(playing!=0)
            {
                DeskKit.Rebind(dHint,()=>Do(new JObject{{"do","hint"},{"room",id}}));
                DeskKit.Relabel(dSkip,Sure("skip"+id,L.T("Пропуск")));
                DeskKit.Rebind(dSkip,finale?()=>Confirmed("skip"+id,L.T("закончить финал «")+name+L.T("» сейчас"),()=>Do(new JObject{{"do","skip"},{"room",id}})):
                    ()=>Confirmed("skip"+id,SkipWhat(name,teams,playing),()=>Do(new JObject{{"do","skip"},{"room",id}})));
            }
            string laid=string.Join("|",new[]{dStart,dRival,dHint,dSkip}.Where(b=>b.gameObject.activeSelf).Select(DeskKit.Label));
            if(laid!=dLaid){dLaid=laid;float x=SideX+8;foreach(var b in new[]{dStart,dRival,dHint,dSkip})if(b.gameObject.activeSelf)x+=OnPlate(b,x,Main+212)+8;Wire();}
            ShowTime(dTimes,run,id);
            string times=dTimes[0].gameObject.activeSelf?"on":"";
            if(times!=dTimesLaid)
            {
                dTimesLaid=times;
                if(times.Length>0){float x=SideX+SideW-8-dTimes.Sum(b=>CabaretPauseMenu.Fit(b,kit.Type)*TimeScale+2*dPlates[b].Pad)-4*(dTimes.Length-1);foreach(var b in dTimes)x+=OnPlate(b,x,Main+48)+4;}
                dState.rectTransform.sizeDelta=new Vector2(times.Length>0?78:SideW-16,dState.rectTransform.sizeDelta.y);Wire();
            }
            RefreshVisit(i,d);
        }
        /// The teams as small chips under the enlarged room: a press picks the one «Старт» sends (the grid's pick too).
        void RefreshStrip(JObject[] teams,int playing,int rival)
        {
            float x=SideX+8,w=SideW-16;const int across=4;const float gap=4,h=16;float cw=(w-(across-1)*gap)/across;
            string shape=string.Join(",",teams.Take(8).Select(t=>(int)t["id"]));
            if(shape!=stripShape)
            {
                stripShape=shape;foreach(var c in strip)if(c.Rect)Destroy(c.Rect.gameObject);strip.Clear();
                for(int n=0;n<teams.Length&&n<8;n++)
                {
                    int id=(int)teams[n]["id"];var c=new Chip{Team=id};c.Rect=DeskKit.Node("Send chip",roomDetail,x+(n%across)*(cw+gap),Main+160+(n/across)*(h+3),cw,h);
                    c.Back=DeskKit.Box("Chip",c.Rect,0,0,cw,h,DeskKit.PanelHi);c.Swatch=DeskKit.Box("Team colour",c.Rect,0,0,4,h,DeskKit.TeamColour(id));
                    c.Button=kit.Button(c.Rect,id.ToString(),()=>{team=id;lastTeam=id;dLaid=null;Refresh(true);},.42f);
                    strip.Add(c);
                }
                Wire();
            }
            foreach(var c in strip)
            {
                var t=teams.FirstOrDefault(z=>(int)z["id"]==c.Team);if(t==null)continue;bool chosen=c.Team==team,inHere=c.Team==playing||c.Team==rival;
                DeskKit.Relabel(c.Button,c.Team+" · "+((JArray)t["members"]).Count+(inHere?" ●":""));kit.Place(c.Button,7,8);
                DeskKit.Tint(c.Back,chosen?new Color(1f,.84f,.42f,.26f):DeskKit.PanelHi);
                DeskKit.Colour(c.Button,chosen?DeskKit.Gold:PlaceColour((string)t["place"]));
            }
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
            if(laid!=dVisitLaid){dVisitLaid=laid;float x=SideX+8;foreach(var b in new[]{dGo,dHome})if(b.gameObject.activeSelf)x+=OnPlate(b,x,Main+257)+8;Wire();}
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
                var d=visitWanted<RoomCount?NativeCabaretClient.QuestDefs["rooms"][visitWanted]:null;visitWanted=-1;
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
            if(NativeCabaretClient.PlayerRow(CabaretNetwork.Actor)?["wing"]?.Type==JTokenType.Integer)OwnBody.Want();
            try{OwnBody.Render(camera);}finally{QualitySettings.shadowDistance=shadows;if(view.Roofed)MoonLight.Indoors(false);camera.targetTexture=null;}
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
