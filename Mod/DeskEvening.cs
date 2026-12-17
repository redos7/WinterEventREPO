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
        // ======== the bar along the top (host): the rooms, the screen, the light, the hall — on every section
        TextMeshProUGUI barQueue,barRooms,barRoomsSmall,barScreen,barLight,barLightSmall;MenuButton barPlay;DeskFader barTimeline,barVolume;RectTransform barRoomsArea,barLightArea;
        void BuildHostBar()
        {
            // A band of its own under the section names: a brighter panel with a line beneath it, so it never reads as part
            // of the section below.
            DeskKit.Box("Top bar",layer,12,Top,W-24,Bar,new Color(.55f,.68f,.9f,.10f));
            DeskKit.Box("Top bar line",layer,12,Top+Bar,W-24,1.5f,new Color(1f,.84f,.42f,.35f));
            barRoomsArea=DeskKit.Node("Bar rooms",layer,12,Top,226,Bar);
            kit.Text("Caption",barRoomsArea,10,10,100,12,11.5f,DeskKit.Dim).text=L.T("КОМНАТЫ");
            barRooms=kit.Text("Rooms",barRoomsArea,10,26,212,15,15,DeskKit.Ink);barRooms.fontStyle=FontStyles.Bold;
            barRoomsSmall=kit.Text("Rooms small",barRoomsArea,10,41,212,12,12,DeskKit.Dim);
            DeskKit.Box("Split",layer,242,Top+6,1,Bar-12,DeskKit.Line);
            var screen=DeskKit.Node("Bar screen",layer,246,Top,330,Bar);
            kit.Text("Caption",screen,8,10,44,12,11.5f,DeskKit.Dim).text=L.T("ЭКРАН");
            barScreen=kit.Text("Screen",screen,52,10,214,13,13,DeskKit.Ink);
            barPlay=kit.Button(screen,L.T("Пауза"),()=>PlayPause(),.5f);
            barTimeline=new DeskFader(kit,screen,"Bar timeline","",8,26,196,12,0,0,()=>{var p=ScreenConsole.Play;double d=(double?)p?["duration"]??0;return d>0?(float)(ScreenConsole.Position(p)/d):0;},
                f=>{var p=ScreenConsole.Play;if(p==null)return;double d=(double?)p["duration"]??0;ScreenConsole.SeekTo(f*Math.Max(0,d-1),(int)p["item"]);},
                f=>{var p=ScreenConsole.Play;double d=(double?)p?["duration"]??0;return p==null?"":ScreenConsole.Clock(f*d)+" / "+ScreenConsole.Clock(d);},null,72);
            barTimeline.Live=()=>ScreenConsole.CanControl&&ScreenConsole.Play!=null;
            // The hall's volume: a slider like every other level (never buttons), its value beside it.
            barQueue=kit.Text("Queue",screen,8,32,196,12,11.5f,DeskKit.Dim);
            barVolume=new DeskFader(kit,screen,"Bar volume",L.T("звук"),212,26,114,12,30,20,()=>Volume/100f,f=>SetVolume(f),f=>Mathf.RoundToInt(f*100)+"%",null,34);
            barVolume.Live=()=>ScreenConsole.CanControl&&NativeCabaretClient.World?["screen"]!=null;
            DeskKit.Box("Split",layer,580,Top+6,1,Bar-12,DeskKit.Line);
            barLightArea=DeskKit.Node("Bar light",layer,584,Top,104,Bar);
            kit.Text("Caption",barLightArea,8,10,90,12,11.5f,DeskKit.Dim).text=L.T("СВЕТ");
            barLight=kit.Text("Light",barLightArea,8,26,94,15,15,DeskKit.Ink);barLight.fontStyle=FontStyles.Bold;
            barLightSmall=kit.Text("Light small",barLightArea,8,41,94,12,12,DeskKit.Dim);
        }
        // Rooms solved toward midnight and how many strike it: the host's goal on a 2.25 world, the clock of 12 before.
        static int Solved(JObject quest)=>(int?)quest["solved"]??(int?)quest["minutes"]??0;
        static int Goal(JObject quest,JObject defs)=>(int?)quest["goal"]??(int?)defs?["goal"]??12;
        static int Volume=>(int?)NativeCabaretClient.World?["screen"]?["volume"]??80;
        static void SetVolume(float f)=>ScreenDo(new JObject{{"do","volume"},{"percent",Mathf.Clamp(Mathf.RoundToInt(f*100),0,100)}});
        static void ScreenDo(JObject command)=>NativeCabaretClient.QuestAction(new JObject{{"action","screen"},{"command",command}});
        static void PlayPause(){var p=ScreenConsole.Play;if(p==null){ScreenConsole.Next();return;}ScreenDo(new JObject{{"do",(bool?)p["playing"]==true?"pause":"resume"}});}
        void FrameHostBar()
        {
            barTimeline.Frame();barVolume.Frame();
            if(DeskKit.Pressed&&!dragLive)
            {
                if(DeskKit.Over(barRoomsArea)&&section!=Section.Evening){kit.Click();Show(Section.Evening);}
                else if(DeskKit.Over(barLightArea)&&section!=Section.Stage){kit.Click();Show(Section.Stage);}
            }
        }
        void RefreshHostBar()
        {
            var quest=NativeCabaretClient.Quest;var defs=NativeCabaretClient.QuestDefs;var world=NativeCabaretClient.World;
            var players=Players;var teams=Teams;
            int guests=players.Count(p=>((string)p["role"]?["kind"]??"guest")=="guest"),loose=players.Count(p=>((string)p["role"]?["kind"]??"guest")=="guest"&&TeamOf(teams,(int)p["actor"])==0);
            DeskKit.Say(hall,L.T("в зале ")+players.Length+(teams.Length>0&&loose>0?L.T(" · без команды ")+loose:"")+(guests!=players.Length?L.T(" · гостей ")+guests:""));
            if(quest!=null&&defs!=null)
            {
                var running=((JArray)quest["rooms"]).Where(r=>((int?)r["team"]??0)>0).ToArray();
                int nearest=running.Length>0?running.Min(r=>(int?)r["remaining"]??0):0;
                DeskKit.Say(barRooms,running.Length>0?L.T("идут ")+running.Length+L.T(" · ближайшая ")+Clock(nearest):L.T("все свободны"));
                DeskKit.Tint(barRooms,running.Length>0?(nearest<30?DeskKit.Late:DeskKit.Gold):DeskKit.Ink);
                string hunt=quest["hunt"] is JObject h&&(bool?)h["running"]==true?L.T(" · поиск ")+((JArray)h["found"]).Count+"/"+(int)h["count"]:"";
                DeskKit.Say(barRoomsSmall,(quest["solved"]!=null?L.T("решено "):L.T("часы "))+Solved(quest)+L.T(" из ")+Goal(quest,defs)+(quest["difficulty"]!=null?" · "+LevelWords[LevelOf(quest["difficulty"])]:"")+hunt);
            }
            else{DeskKit.Say(barRooms,L.T("квест недоступен"));DeskKit.Say(barRoomsSmall,L.T("этот сервер не ведёт вечер"));}
            var play=ScreenConsole.Play;int shown=(int?)world?["stage_roles"]?["broadcast"]??0;
            if(play!=null)
            {
                bool run=(bool?)play["playing"]==true,wait=(bool?)play["waiting"]==true;string t=(string)play["title"];
                DeskKit.Say(barScreen,(string.IsNullOrWhiteSpace(t)?L.T("видео"):t)+(!run?L.T(" · пауза"):wait?L.T(" · загрузка"):""));DeskKit.Tint(barScreen,run?DeskKit.Gold:DeskKit.Ink);
                DeskKit.Enable(barPlay,true);DeskKit.Relabel(barPlay,run?L.T("Пауза"):L.T("Пуск"));
            }
            else
            {
                bool queued=ScreenConsole.HasShowable(false)||ScreenConsole.HasShowable(true);
                DeskKit.Say(barScreen,shown>0?L.T("эфир оператора: ")+Short(Name(shown),22):queued?L.T("свободен · в очереди есть"):L.T("свободен"));DeskKit.Tint(barScreen,shown>0?DeskKit.Hot:DeskKit.Dim);
                DeskKit.Enable(barPlay,queued&&shown==0&&ScreenConsole.CanControl);DeskKit.Relabel(barPlay,L.T("Показать"));
            }
            kit.Place(barPlay,326-CabaretPauseMenu.Fit(barPlay,kit.Type)*.5f,10);barTimeline.Visible(play!=null);DeskKit.Show(barQueue,play==null);
            if(play==null){int waiting=((NativeCabaretClient.World?["screen"]?["queue"]) as JArray)?.Count??0;DeskKit.Say(barQueue,waiting>0?L.T("в очереди ")+waiting+L.T(" — «Показать» запустит"):L.T("очередь пуста — видео и фильмы в «Сцене»"));}
            if(HallLightScenes.Supported)
            {
                int at=Array.IndexOf(HallLightScenes.Ids,HallLightScenes.Scene);
                DeskKit.Say(barLight,at>=0?HallLightScenes.Names[at]:"—");DeskKit.Say(barLightSmall,L.T("яркость ")+HallLightScenes.Brightness+"%"+(HallLightScenes.ScreenAuto?L.T(" · авто"):""));
            }
            else{DeskKit.Say(barLight,"—");DeskKit.Say(barLightSmall,L.T("не управляется"));}
        }

        // ======== «Вечер»: the rooms as cards, the teams as chips
        // A card says its state in big letters (СВОБОДНА / ИДЁТ 3:12 / ФИНАЛ), is tinted by it, carries the team inside
        // in its colour and a bar of the time left; «Старт» is on it only when the picked team can go in, and when it
        // cannot the card itself says why.
        sealed class Card{internal string Laid;internal RectTransform Rect;internal Image Back,Bar,Track,Progress;internal TextMeshProUGUI Title,State,Line,Sub;internal MenuButton Start,Hint,Skip,Rival;internal int Index=-1;internal Color Tone;}
        sealed class Chip{internal RectTransform Rect;internal Image Back,Swatch;internal MenuButton Button;internal int Team;}
        const int Columns=4,CardRows=4;const float GridX=12,GridW=462,CardGap=6,CardH=60;
        readonly List<Card> cards=new List<Card>();readonly List<Chip> chips=new List<Chip>();
        RectTransform grid;TextMeshProUGUI noTeams,noTeamsHint,gridCaption,teamCaption,teamLine,teamLegend,dealLine,dealCaption,goalCaption;MenuButton pagePrev,pageNext,teamName,teamHall,teamTrain,deal,midnight,reset;
        readonly MenuButton[] levels=new MenuButton[3];DeskFader dealSize;int roomPage,team=0,size=4;string gridShape,chipShape;float gridWheelAt;
        static int lastTeam;static bool sizeTouched;
        static readonly Color CardFree=new Color(.55f,.68f,.9f,.07f),CardFits=new Color(.45f,.92f,.55f,.10f),CardShut=new Color(.55f,.68f,.9f,.035f),
            CardBusy=new Color(1f,.74f,.25f,.13f),CardLate=new Color(1f,.38f,.30f,.18f),CardWon=new Color(.45f,.92f,.55f,.18f),Misfit=new Color(1f,.62f,.52f,1),FreeWord=new Color(.66f,.84f,.70f,1);
        void BuildEvening(RectTransform root)
        {
            team=lastTeam;
            gridCaption=kit.Text("Rooms caption",root,GridX+2,Main+7,300,11,10.5f,DeskKit.Dim);
            pageNext=kit.Button(root,"→",()=>TurnRooms(1),.5f);pagePrev=kit.Button(root,"←",()=>TurnRooms(-1),.5f);
            kit.Place(pageNext,GridX+GridW-14,Main+7);kit.Place(pagePrev,GridX+GridW-44,Main+7);
            grid=DeskKit.Node("Room grid",root,GridX,Main+16,GridW,CardRows*(CardH+CardGap)-CardGap);
            // The teams: chips to pick the one «Старт» sends, or to drag onto a room.
            float x=GridX+GridW+12,w=W-12-x;
            DeskKit.Box("Teams panel",root,x,Main,w,Foot-Main-6,DeskKit.Panel);
            teamCaption=kit.Text("Teams caption",root,x+8,Main+9,w-16,11,10.5f,DeskKit.Dim);
            noTeams=kit.Text("No teams",root,x+8,Main+44,w-16,16,15f,DeskKit.Ink,TextAlignmentOptions.Center);noTeams.text=L.T("Команд пока нет");
            noTeamsHint=kit.Text("No teams hint",root,x+8,Main+66,w-16,12,11f,DeskKit.Dim,TextAlignmentOptions.Center);
            teamLegend=kit.Text("Team legend",root,x+8,Main+104,w-16,10,9.5f,DeskKit.Dim);
            teamLine=kit.Text("Team line",root,x+8,Main+117,w-16,12,11.5f,DeskKit.Ink);
            teamName=kit.Button(root,L.T("Имя…"),()=>{var t=Teams.FirstOrDefault(z=>(int)z["id"]==team);if(t!=null)Rename(team,(string)t["name"]);},.46f);
            teamHall=kit.Button(root,L.T("В зал"),()=>Do(new JObject{{"do","send"},{"team",team},{"place","hall"}}),.46f);
            teamTrain=kit.Button(root,L.T("На поезд"),()=>Do(new JObject{{"do","send"},{"team",team},{"place","train"}}),.46f);
            float bx=x+8;bx+=kit.Place(teamName,bx,Main+132)+10;bx+=kit.Place(teamHall,bx,Main+132)+10;kit.Place(teamTrain,bx,Main+132);
            DeskKit.Box("Split",root,x+8,Main+143,w-16,1,DeskKit.Line);
            dealCaption=kit.Text("Deal caption",root,x+8,Main+152,w-16,11,10.5f,DeskKit.Dim);dealCaption.text=L.T("РАЗДАТЬ ГОСТЕЙ ПО КОМАНДАМ");
            dealSize=new DeskFader(kit,root,"Deal size","",x+8,Main+161,w-16,12,0,7,()=>(size-1)/7f,f=>{size=1+Mathf.RoundToInt(f*7);sizeTouched=true;Refresh(true);},f=>L.T("по ")+(1+Mathf.RoundToInt(f*7))+L.T(" чел."),null,58);
            deal=kit.Button(root,L.T("Раздать"),()=>Confirmed("deal",L.T("раздать всех гостей заново по ")+size+(Teams.Length>0?L.T(" (нынешние команды распадутся)"):""),()=>Do(new JObject{{"do","deal"},{"size",size}})),.5f);
            dealLine=kit.Text("Deal line",root,x+8,Main+186,w-80,11,10.5f,DeskKit.Dim);
            kit.Text("Level caption",root,x+8,Main+204,62,11,10.5f,DeskKit.Dim).text=L.T("СЛОЖНОСТЬ");
            float lx=x+72;
            for(int i=0;i<3;i++){int l=i;levels[i]=kit.Button(root,LevelWords[i],()=>Do(new JObject{{"do","difficulty"},{"level",Levels[l]}}),.46f);lx+=kit.Place(levels[i],lx,Main+204)+9;}
            // What ends or clears the evening, apart from everything pressed every minute, in a red frame.
            DeskKit.Box("Danger",root,x+6,Main+216,w-12,Foot-Main-224,new Color(1f,.35f,.3f,.09f));
            DeskKit.Box("Danger edge",root,x+6,Main+216,2,Foot-Main-224,new Color(1f,.4f,.35f,.6f));
            goalCaption=kit.Text("Danger caption",root,x+14,Main+225,w-70,10,9.5f,new Color(1f,.66f,.56f,1));goalCaption.text=L.T("ВЕСЬ ВЕЧЕР");
            goalFader=new DeskFader(kit,root,"Midnight goal","",x+14,Main+234,w-28,11,0,59,()=>(goalWanted-1)/59f,f=>SetGoal(1+Mathf.RoundToInt(f*59)),f=>L.T("после ")+(1+Mathf.RoundToInt(f*59)),null,58);
            goalFader.Live=()=>GoalOpen;
            goalSure=kit.Button(root,"= 12",()=>{},.42f);
            midnight=kit.Button(root,L.T("Полночь"),()=>Confirmed("finale",L.T("пробить полночь — финал вечера для всех"),()=>Do(new JObject{{"do","finale"}})),.5f);
            reset=kit.Button(root,L.T("Сброс вечера"),()=>Confirmed("reset",L.T("сбросить вечер: комнаты остановятся, команды и часы обнулятся, все вернутся в зал"),()=>Do(new JObject{{"do","reset"}})),.5f);
            float dx=x+14;dx+=kit.Place(midnight,dx,Main+258)+16;kit.Place(reset,dx,Main+258);
        }
        // ---- the midnight goal (2.25 world: «goal», «goal_suggested», «struck»): a slider; a goal at or under what is
        // solved strikes midnight at once and asks «Точно?» on the button beside it.
        DeskFader goalFader;MenuButton goalSure;int goalWanted=12,goalPending;
        static bool GoalOpen{get{var q=NativeCabaretClient.Quest;return q?["goal"]!=null&&((ulong?)q["struck"]??0)==0;}}
        void SetGoal(int rooms)
        {
            var quest=NativeCabaretClient.Quest;if(quest==null)return;rooms=Mathf.Clamp(rooms,1,60);goalWanted=rooms;
            if(rooms<=Solved(quest)){goalPending=rooms;confirming="goal";confirmWhat=L.T("полночь сразу: решено уже ")+Solved(quest)+L.T(", цель ")+rooms;confirmUntil=Time.unscaledTime+4;Refresh(true);}
            else{goalPending=0;Do(new JObject{{"do","goal"},{"rooms",rooms}});}
        }
        void TurnRooms(int step){int pages=RoomPages;if(pages<2)return;roomPage=(roomPage+step+pages)%pages;gridShape=null;Refresh(true);}
        int RoomPages{get{int n=((NativeCabaretClient.QuestDefs?["rooms"] as JArray)?.Count??0);return Math.Max(1,(n+Columns*CardRows-1)/(Columns*CardRows));}}
        void FrameEvening()
        {
            dealSize.Frame();goalFader.Frame();
            if(DeskKit.Over(grid)&&Time.unscaledTime>=gridWheelAt)
            {
                float wheel=Input.mouseScrollDelta.y;var mouse=UnityEngine.InputSystem.Mouse.current;if(Mathf.Abs(wheel)<.01f&&mouse!=null)wheel=mouse.scroll.ReadValue().y;
                if(Mathf.Abs(wheel)>.01f){TurnRooms(wheel>0?-1:1);gridWheelAt=Time.unscaledTime+.25f;}
            }
            if(DeskKit.Pressed&&dragged==null)foreach(var c in chips)if(c.Rect&&DeskKit.Over(c.Rect)){BeginDrag(new TeamDrag{Team=c.Team},TeamLabel(Teams,c.Team));break;}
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
        void RefreshEvening(bool force)
        {
            var quest=NativeCabaretClient.Quest;var defs=NativeCabaretClient.QuestDefs;
            if(quest==null||defs==null){DeskKit.Say(gridCaption,L.T("Квест недоступен на этом сервере"));return;}
            var teams=Teams;var players=Players;
            if(teams.Length>0&&teams.All(t=>(int)t["id"]!=team))team=(int)teams[0]["id"];if(teams.Length==0)team=0;lastTeam=team;
            var roomDefs=(JArray)defs["rooms"];var runs=(JArray)quest["rooms"];int pages=RoomPages;roomPage=Mathf.Clamp(roomPage,0,pages-1);
            int per=Columns*CardRows,first=roomPage*per,count=Math.Min(per,Math.Min(roomDefs.Count,runs.Count)-first);
            int busy=runs.Count(r=>((int?)r["team"]??0)>0);
            DeskKit.Say(gridCaption,L.T("КОМНАТЫ · ")+roomDefs.Count+L.T(" · идут ")+busy+(pages>1?L.T(" · страница ")+(roomPage+1)+L.T(" из ")+pages:""));
            DeskKit.Enable(pagePrev,pages>1);DeskKit.Enable(pageNext,pages>1);
            string shape=first+"|"+count;
            if(force||shape!=gridShape)
            {
                bool rebuilt=shape!=gridShape;gridShape=shape;
                if(rebuilt){foreach(var c in cards)if(c.Rect)Destroy(c.Rect.gameObject);cards.Clear();targets.RemoveAll(t=>t.rect==null||t.rect.IsChildOf(grid));
                    float cw=(GridW-(Columns-1)*CardGap)/Columns;
                    for(int i=0;i<count;i++)cards.Add(MakeCard(first+i,(i%Columns)*(cw+CardGap),(i/Columns)*(CardH+CardGap),cw));
                    Wire();}
            }
            var picked=teams.FirstOrDefault(t=>(int)t["id"]==team);int sending=((picked?["members"]) as JArray)?.Count??0;
            bool pickedPlaying=picked!=null&&((string)picked["place"]??"hall")!="hall"&&(string)picked["place"]!="train";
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
                    DeskKit.Rebind(c.Skip,()=>Confirmed("skip"+id,L.T("пропустить «")+name+L.T("» для ")+TeamLabel(teams,playing)+L.T(" — команда выйдет без решения"),()=>Do(new JObject{{"do","skip"},{"room",id}})));
                }
                else
                {
                    // Whether the picked team fits, said on the card before the press rather than refused after it.
                    string why=teams.Length==0?"":Misfits(sending,least,most,pickedPlaying);bool can=teams.Length>0&&sending>0&&why.Length==0;
                    DeskKit.Say(c.State,L.T("СВОБОДНА"));DeskKit.Tint(c.State,can?FreeWord:DeskKit.Dim);DeskKit.Tint(c.Bar,can?DeskKit.Go:DeskKit.Free);
                    DeskKit.Say(c.Line,why.Length>0?why:Seats(least,most));DeskKit.Tint(c.Line,why.Length>0&&!pickedPlaying?Misfit:DeskKit.Dim);
                    var last=results.LastOrDefault(r=>(string)r["room"]==id);
                    DeskKit.Say(c.Sub,last!=null?Short(TeamLabel(teams,(int)last["team"]),10)+": "+((string)last["outcome"]=="solved"?L.T("решили"):(string)last["outcome"]=="timeout"?L.T("время"):L.T("пропуск"))+" "+Clock((int)last["seconds"]):"");
                    DeskKit.Tint(c.Sub,DeskKit.Dim);
                    c.Tone=teams.Length==0?CardFree:can?CardFits:CardShut;Progress(c,-1,DeskKit.Free);
                    DeskKit.Enable(c.Start,can);DeskKit.Enable(c.Hint,false);DeskKit.Enable(c.Skip,false);DeskKit.Enable(c.Rival,false);
                    int send=team;DeskKit.Rebind(c.Start,()=>Do(new JObject{{"do","start"},{"team",send},{"room",id}}));
                }
                if(!dragLive)DeskKit.Tint(c.Back,c.Tone);
                LayCard(c);
            }
            RefreshChips(teams,players,defs);
            int fitting=cards.Count(c=>Free(c.Index)&&Fits(c.Index,team));
            if(sending>0&&!pickedPlaying&&fitting==0&&cards.Any(c=>Free(c.Index))){DeskKit.Say(teamLegend,L.T("в ")+sending+L.T(" чел. — ни одна свободная комната на странице"));DeskKit.Tint(teamLegend,Misfit);}
            else DeskKit.Tint(teamLegend,DeskKit.Dim);
            int guests=players.Count(p=>((string)p["role"]?["kind"]??"guest")=="guest");
            // Until the host moves the slider, it offers the smallest size that makes no more than eight teams.
            if(!sizeTouched&&!dealSize.Dragging)size=Mathf.Clamp(Math.Max(4,(guests+7)/8),1,8);
            int made=(guests+size-1)/Math.Max(1,size);
            int roomMost=roomDefs.Select(r=>(int?)r["max"]??0).Where(m=>m>0).DefaultIfEmpty(0).Min();
            DeskKit.Say(dealLine,Num(guests,L.T("гость"),L.T("гостя"),L.T("гостей"))+" → "+Num(made,L.T("команда"),L.T("команды"),L.T("команд"))+(made>8?L.T(" · больше 8!"):roomMost>0&&size>roomMost?L.T(" · есть комнаты до ")+roomMost:""));
            DeskKit.Tint(dealLine,made>8||roomMost>0&&size>roomMost?Misfit:DeskKit.Dim);
            DeskKit.Relabel(deal,Sure("deal",L.T("Раздать")));kit.Place(deal,W-12-8-CabaretPauseMenu.Fit(deal,kit.Type)*.5f,Main+186);
            int level=LevelOf(quest["difficulty"]);bool levelled=quest["difficulty"]!=null;
            for(int i=0;i<3;i++){DeskKit.Enable(levels[i],levelled);DeskKit.Colour(levels[i],i==level?DeskKit.Gold:new Color(.7f,.76f,.82f));}
            bool goalOpen=GoalOpen;goalFader.Visible(goalOpen);DeskKit.Enable(goalSure,goalOpen);
            DeskKit.Say(goalCaption,goalOpen?L.T("ВЕСЬ ВЕЧЕР · ПОЛНОЧЬ — РЕШЕНО ")+Solved(quest)+L.T(" ИЗ"):L.T("ВЕСЬ ВЕЧЕР"));
            if(goalOpen)
            {
                if(!goalFader.Dragging&&confirming!="goal")goalWanted=Goal(quest,defs);
                int suggested=(int?)quest["goal_suggested"]??goalWanted;
                if(confirming=="goal"){DeskKit.Relabel(goalSure,L.T("Точно?"));int g=goalPending;DeskKit.Rebind(goalSure,()=>{confirming=null;Do(new JObject{{"do","goal"},{"rooms",g}});});}
                else{DeskKit.Relabel(goalSure,L.T("совет ")+suggested);DeskKit.Enable(goalSure,suggested!=goalWanted);DeskKit.Rebind(goalSure,()=>SetGoal(suggested));}
                kit.Place(goalSure,W-12-10-CabaretPauseMenu.Fit(goalSure,kit.Type)*.42f,Main+225);
            }
            DeskKit.Relabel(midnight,Sure("finale",L.T("Полночь")));DeskKit.Relabel(reset,Sure("reset",L.T("Сброс вечера")));
            float dx=GridX+GridW+26;dx+=kit.Place(midnight,dx,Main+258)+16;kit.Place(reset,dx,Main+258);
        }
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
            c.Back=DeskKit.Box("Card",c.Rect,0,0,w,CardH,CardFree);c.Bar=DeskKit.Box("State",c.Rect,0,0,3,CardH,DeskKit.Free);
            c.Title=kit.Text("Title",c.Rect,8,9,w-12,12,11.5f,DeskKit.Ink);
            c.State=kit.Text("State",c.Rect,8,24,w-12,15,14.5f,DeskKit.Dim);c.State.fontStyle=FontStyles.Bold;
            c.Line=kit.Text("Line",c.Rect,8,38,w-12,11,10f,DeskKit.Dim);
            c.Sub=kit.Text("Sub",c.Rect,8,50,w-12,10,9.5f,DeskKit.Dim);
            c.Track=DeskKit.Box("Time track",c.Rect,4,CardH-4,w-8,3,new Color(1,1,1,.08f));c.Progress=DeskKit.Box("Time left",c.Rect,4,CardH-4,w-8,3,DeskKit.Busy);
            c.Start=kit.Button(c.Rect,L.T("Старт"),()=>{},.5f);c.Hint=kit.Button(c.Rect,L.T("Подсказка"),()=>{},.44f);c.Skip=kit.Button(c.Rect,L.T("Пропуск"),()=>{},.44f);c.Rival=kit.Button(c.Rect,L.T("Соперник"),()=>{},.5f);DeskKit.Colour(c.Rival,DeskKit.Gold);
            int at=index;Target(c.Rect,o=>o is TeamDrag d&&(Free(at)&&Fits(at,d.Team)||RivalOpen(at)&&RunTeam(at)!=d.Team&&Members(d.Team)>0),o=>{var d=(TeamDrag)o;team=d.Team;lastTeam=team;var defs=NativeCabaretClient.QuestDefs;Do(new JObject{{"do","start"},{"team",d.Team},{"room",(string)defs["rooms"][at]["id"]}});});
            return c;
        }
        void LayCard(Card c)
        {
            var shown=new[]{c.Skip,c.Hint,c.Start,c.Rival}.Where(b=>b&&b.gameObject.activeSelf).ToArray();
            string laid=string.Join("|",shown.Select(DeskKit.Label));if(laid==c.Laid)return;c.Laid=laid;
            float w=c.Rect.rect.width,right=w-6;
            foreach(var b in shown){float s=b==c.Start?.5f:.44f;float bw=CabaretPauseMenu.Fit(b,kit.Type)*s;bool top=b==c.Start||b==c.Rival;if(b==c.Rival)s=.5f;bw=CabaretPauseMenu.Fit(b,kit.Type)*s;kit.Place(b,top?w-6-bw:right-bw,top?24:49);if(!top)right-=bw+8;}
            // The bottom words stop short of the buttons beside them.
            float used=shown.Where(b=>b!=c.Start&&b!=c.Rival).Sum(b=>CabaretPauseMenu.Fit(b,kit.Type)*.44f+8);
            c.Sub.rectTransform.sizeDelta=new Vector2(Mathf.Max(20,w-12-used),c.Sub.rectTransform.sizeDelta.y);
            var up=c.Start.gameObject.activeSelf?c.Start:c.Rival.gameObject.activeSelf?c.Rival:null;
            c.State.rectTransform.sizeDelta=new Vector2(up?w-12-CabaretPauseMenu.Fit(up,kit.Type)*.5f-4:w-12,c.State.rectTransform.sizeDelta.y);
        }
        void RefreshChips(JObject[] teams,JObject[] players,JObject defs)
        {
            float x=GridX+GridW+12,w=W-12-x;
            string shape=string.Join(",",teams.Select(t=>(int)t["id"]));
            if(shape!=chipShape)
            {
                chipShape=shape;foreach(var c in chips)if(c.Rect)Destroy(c.Rect.gameObject);chips.Clear();
                float cw=(w-16-6)/2;
                for(int i=0;i<teams.Length&&i<8;i++)
                {
                    int id=(int)teams[i]["id"];var c=new Chip{Team=id};c.Rect=DeskKit.Node("Team chip",roots[Section.Evening],x+8+(i%2)*(cw+6),Main+18+(i/2)*21,cw,18);
                    c.Back=DeskKit.Box("Chip",c.Rect,0,0,cw,18,DeskKit.PanelHi);c.Swatch=DeskKit.Box("Team colour",c.Rect,0,0,4,18,DeskKit.TeamColour(id));
                    c.Button=kit.Button(c.Rect,L.T("команда ")+id,()=>{team=id;lastTeam=id;Refresh(true);},.46f);
                    chips.Add(c);
                }
                Wire();
            }
            DeskKit.Say(teamCaption,teams.Length==0?L.T("КОМАНДЫ"):L.T("КОМАНДЫ — выберите или тяните на комнату"));
            DeskKit.Show(noTeams,teams.Length==0);DeskKit.Show(noTeamsHint,teams.Length==0);
            if(teams.Length==0){int guests=Players.Count(p=>((string)p["role"]?["kind"]??"guest")=="guest");DeskKit.Say(noTeamsHint,guests>0?L.T("гостей в зале: ")+guests+L.T(" — раздайте их ниже ↓"):L.T("гостей в зале нет"));}
            DeskKit.Say(teamLegend,teams.Length==0?"":L.T("белые — в зале · голубые — в поезде · жёлтые — в комнате"));
            foreach(var c in chips)
            {
                var t=teams.FirstOrDefault(z=>(int)z["id"]==c.Team);if(t==null)continue;string place=(string)t["place"];
                DeskKit.Relabel(c.Button,Short(TeamLabel(teams,c.Team),13)+" · "+((JArray)t["members"]).Count);kit.Place(c.Button,8,9);
                bool picked=c.Team==team;DeskKit.Tint(c.Back,picked?new Color(1f,.84f,.42f,.26f):DeskKit.PanelHi);
                DeskKit.Colour(c.Button,picked?DeskKit.Gold:place=="hall"?DeskKit.Ink:place=="train"?DeskKit.Cold:DeskKit.Busy);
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
    }
}
