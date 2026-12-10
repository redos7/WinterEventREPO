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
        TextMeshProUGUI barRooms,barRoomsSmall,barScreen,barLight,barLightSmall;MenuButton barPlay;DeskFader barTimeline,barVolume;RectTransform barRoomsArea,barLightArea;
        void BuildHostBar()
        {
            DeskKit.Box("Top bar",layer,12,Top,W-24,Bar,DeskKit.Panel);
            barRoomsArea=DeskKit.Node("Bar rooms",layer,12,Top,226,Bar);
            kit.Text("Caption",barRoomsArea,10,9,100,10,9.5f,DeskKit.Dim).text="КОМНАТЫ";
            barRooms=kit.Text("Rooms",barRoomsArea,10,24,210,13,13,DeskKit.Ink);
            barRoomsSmall=kit.Text("Rooms small",barRoomsArea,10,39,210,11,10.5f,DeskKit.Dim);
            DeskKit.Box("Split",layer,242,Top+6,1,Bar-12,DeskKit.Line);
            var screen=DeskKit.Node("Bar screen",layer,246,Top,330,Bar);
            kit.Text("Caption",screen,8,10,40,10,9.5f,DeskKit.Dim).text="ЭКРАН";
            barScreen=kit.Text("Screen",screen,48,10,222,13,12,DeskKit.Ink);
            barPlay=kit.Button(screen,"Пауза",()=>PlayPause(),.5f);
            barTimeline=new DeskFader(kit,screen,"Bar timeline","",8,24,214,13,0,0,()=>{var p=ScreenConsole.Play;double d=(double?)p?["duration"]??0;return d>0?(float)(ScreenConsole.Position(p)/d):0;},
                f=>{var p=ScreenConsole.Play;if(p==null)return;double d=(double?)p["duration"]??0;ScreenConsole.SeekTo(f*Math.Max(0,d-1),(int)p["item"]);},
                f=>{var p=ScreenConsole.Play;double d=(double?)p?["duration"]??0;return p==null?"экран свободен":ScreenConsole.Clock(f*d)+" / "+ScreenConsole.Clock(d);});
            barTimeline.Live=()=>ScreenConsole.CanControl&&ScreenConsole.Play!=null;
            barVolume=new DeskFader(kit,screen,"Bar volume","",228,24,96,13,0,20,()=>Volume/100f,f=>SetVolume(f),f=>"звук "+Mathf.RoundToInt(f*100)+"%");
            barVolume.Live=()=>ScreenConsole.CanControl&&NativeCabaretClient.World?["screen"]!=null;
            DeskKit.Box("Split",layer,580,Top+6,1,Bar-12,DeskKit.Line);
            barLightArea=DeskKit.Node("Bar light",layer,584,Top,104,Bar);
            kit.Text("Caption",barLightArea,8,9,90,10,9.5f,DeskKit.Dim).text="СВЕТ";
            barLight=kit.Text("Light",barLightArea,8,24,94,13,13,DeskKit.Ink);
            barLightSmall=kit.Text("Light small",barLightArea,8,39,94,11,10.5f,DeskKit.Dim);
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
            DeskKit.Say(hall,"в зале "+players.Length+(teams.Length>0&&loose>0?" · без команды "+loose:"")+(guests!=players.Length?" · гостей "+guests:""));
            if(quest!=null&&defs!=null)
            {
                var running=((JArray)quest["rooms"]).Where(r=>((int?)r["team"]??0)>0).ToArray();
                int nearest=running.Length>0?running.Min(r=>(int?)r["remaining"]??0):0;
                DeskKit.Say(barRooms,running.Length>0?"идут "+running.Length+" · ближайшая "+Clock(nearest):"все свободны");
                DeskKit.Tint(barRooms,running.Length>0?(nearest<30?DeskKit.Late:DeskKit.Gold):DeskKit.Ink);
                string hunt=quest["hunt"] is JObject h&&(bool?)h["running"]==true?" · поиск "+((JArray)h["found"]).Count+"/"+(int)h["count"]:"";
                DeskKit.Say(barRoomsSmall,(quest["solved"]!=null?"решено ":"часы ")+Solved(quest)+" из "+Goal(quest,defs)+(quest["difficulty"]!=null?" · "+LevelWords[LevelOf(quest["difficulty"])]:"")+hunt);
            }
            else{DeskKit.Say(barRooms,"квест недоступен");DeskKit.Say(barRoomsSmall,"этот сервер не ведёт вечер");}
            var play=ScreenConsole.Play;int shown=(int?)world?["stage_roles"]?["broadcast"]??0;
            if(play!=null)
            {
                bool run=(bool?)play["playing"]==true,wait=(bool?)play["waiting"]==true;string t=(string)play["title"];
                DeskKit.Say(barScreen,(string.IsNullOrWhiteSpace(t)?"видео":t)+(!run?" · пауза":wait?" · загрузка":""));DeskKit.Tint(barScreen,run?DeskKit.Gold:DeskKit.Ink);
                DeskKit.Enable(barPlay,true);DeskKit.Relabel(barPlay,run?"Пауза":"Пуск");
            }
            else
            {
                bool queued=ScreenConsole.HasShowable(false)||ScreenConsole.HasShowable(true);
                DeskKit.Say(barScreen,shown>0?"эфир оператора: "+Short(Name(shown),22):queued?"свободен · в очереди есть что показать":"свободен");DeskKit.Tint(barScreen,shown>0?DeskKit.Hot:DeskKit.Dim);
                DeskKit.Enable(barPlay,queued&&shown==0&&ScreenConsole.CanControl);DeskKit.Relabel(barPlay,"Показать");
            }
            kit.Place(barPlay,322-CabaretPauseMenu.Fit(barPlay,kit.Type)*.5f,10);barTimeline.Visible(play!=null);
            if(HallLightScenes.Supported)
            {
                int at=Array.IndexOf(HallLightScenes.Ids,HallLightScenes.Scene);
                DeskKit.Say(barLight,at>=0?HallLightScenes.Names[at]:"—");DeskKit.Say(barLightSmall,"яркость "+HallLightScenes.Brightness+"%"+(HallLightScenes.ScreenAuto?" · авто":""));
            }
            else{DeskKit.Say(barLight,"—");DeskKit.Say(barLightSmall,"не управляется");}
        }

        // ======== «Вечер»: the rooms as cards, the teams as chips
        sealed class Card{internal string Laid;internal RectTransform Rect;internal Image Back,Bar;internal TextMeshProUGUI Title,State,Sub;internal MenuButton Start,Hint,Skip;internal int Index=-1;}
        sealed class Chip{internal RectTransform Rect;internal Image Back;internal MenuButton Button;internal int Team;}
        const int Columns=4,CardRows=4;const float GridX=12,GridW=462,CardGap=6,CardH=58;
        readonly List<Card> cards=new List<Card>();readonly List<Chip> chips=new List<Chip>();
        RectTransform grid;TextMeshProUGUI gridCaption,teamCaption,teamLine,teamLegend,dealLine;MenuButton pagePrev,pageNext,teamName,teamHall,teamTrain,deal,midnight,reset;
        readonly MenuButton[] levels=new MenuButton[3];DeskFader dealSize;int roomPage,team=0,size=4;string gridShape,chipShape;float gridWheelAt;
        static int lastTeam;
        void BuildEvening(RectTransform root)
        {
            team=lastTeam;
            gridCaption=kit.Text("Rooms caption",root,GridX+2,Main+7,240,10,9,DeskKit.Dim);
            pageNext=kit.Button(root,"→",()=>TurnRooms(1),.5f);pagePrev=kit.Button(root,"←",()=>TurnRooms(-1),.5f);
            kit.Place(pageNext,GridX+GridW-14,Main+7);kit.Place(pagePrev,GridX+GridW-44,Main+7);
            grid=DeskKit.Node("Room grid",root,GridX,Main+18,GridW,CardRows*(CardH+CardGap)-CardGap);
            // The teams: chips to pick the one «Старт» sends, or to drag onto a room.
            float x=GridX+GridW+12,w=W-12-x;
            DeskKit.Box("Teams panel",root,x,Main,w,Foot-Main-6,DeskKit.Panel);
            teamCaption=kit.Text("Teams caption",root,x+8,Main+9,w-16,10,9,DeskKit.Dim);
            teamLine=kit.Text("Team line",root,x+8,Main+112,w-16,11,10,DeskKit.Ink);
            teamLegend=kit.Text("Team legend",root,x+8,Main+102,w-16,9,8,DeskKit.Dim);
            teamName=kit.Button(root,"Имя…",()=>{var t=Teams.FirstOrDefault(z=>(int)z["id"]==team);if(t!=null)Rename(team,(string)t["name"]);},.46f);
            teamHall=kit.Button(root,"В зал",()=>Do(new JObject{{"do","send"},{"team",team},{"place","hall"}}),.46f);
            teamTrain=kit.Button(root,"На поезд",()=>Do(new JObject{{"do","send"},{"team",team},{"place","train"}}),.46f);
            float bx=x+8;bx+=kit.Place(teamName,bx,Main+128)+10;bx+=kit.Place(teamHall,bx,Main+128)+10;kit.Place(teamTrain,bx,Main+128);
            DeskKit.Box("Split",root,x+8,Main+142,w-16,1,DeskKit.Line);
            kit.Text("Deal caption",root,x+8,Main+152,w-16,10,9,DeskKit.Dim).text="РАЗДАТЬ ГОСТЕЙ ПО КОМАНДАМ";
            dealSize=new DeskFader(kit,root,"Deal size","",x+8,Main+160,w-80,14,0,7,()=>(size-1)/7f,f=>{size=1+Mathf.RoundToInt(f*7);Refresh(true);},f=>"по "+(1+Mathf.RoundToInt(f*7))+" в команде");
            deal=kit.Button(root,"Раздать",()=>Confirmed("deal","раздать всех гостей заново по "+size+(Teams.Length>0?" (нынешние команды распадутся)":""),()=>Do(new JObject{{"do","deal"},{"size",size}})),.5f);
            kit.Place(deal,x+w-66,Main+167);
            dealLine=kit.Text("Deal line",root,x+8,Main+184,w-16,10,9,DeskKit.Dim);
            kit.Text("Level caption",root,x+8,Main+202,60,10,9,DeskKit.Dim).text="СЛОЖНОСТЬ";
            float lx=x+70;
            for(int i=0;i<3;i++){int l=i;levels[i]=kit.Button(root,LevelWords[i],()=>Do(new JObject{{"do","difficulty"},{"level",Levels[l]}}),.46f);lx+=kit.Place(levels[i],lx,Main+202)+10;}
            // What ends or clears the evening, apart from everything pressed every minute, in a red frame.
            DeskKit.Box("Danger",root,x+6,Main+218,w-12,Foot-Main-226,new Color(1f,.35f,.3f,.08f));
            kit.Text("Danger caption",root,x+12,Main+227,w-24,9,8,new Color(1f,.6f,.5f,.9f)).text="ВЕСЬ ВЕЧЕР";
            goalFader=new DeskFader(kit,root,"Midnight goal","",x+12,Main+234-1,w-24-74,13,0,59,()=>(goalWanted-1)/59f,f=>SetGoal(1+Mathf.RoundToInt(f*59)),f=>"полночь после "+(1+Mathf.RoundToInt(f*59)));
            goalFader.Live=()=>GoalOpen;
            goalSure=kit.Button(root,"= 12",()=>{},.46f);
            midnight=kit.Button(root,"Полночь",()=>Confirmed("finale","пробить полночь — финал вечера для всех",()=>Do(new JObject{{"do","finale"}})),.5f);
            reset=kit.Button(root,"Сброс вечера",()=>Confirmed("reset","сбросить вечер: комнаты остановятся, команды и часы обнулятся, все вернутся в зал",()=>Do(new JObject{{"do","reset"}})),.5f);
            float dx=x+12;dx+=kit.Place(midnight,dx,Main+258)+16;kit.Place(reset,dx,Main+258);
        }
        // ---- the midnight goal (2.25 world: «goal», «goal_suggested», «struck»): a slider; a goal at or under what is
        // solved strikes midnight at once and asks «Точно?» on the button beside it.
        DeskFader goalFader;MenuButton goalSure;int goalWanted=12,goalPending;
        static bool GoalOpen{get{var q=NativeCabaretClient.Quest;return q?["goal"]!=null&&((ulong?)q["struck"]??0)==0;}}
        void SetGoal(int rooms)
        {
            var quest=NativeCabaretClient.Quest;if(quest==null)return;rooms=Mathf.Clamp(rooms,1,60);goalWanted=rooms;
            if(rooms<=Solved(quest)){goalPending=rooms;confirming="goal";confirmWhat="полночь сразу: решено уже "+Solved(quest)+", цель "+rooms;confirmUntil=Time.unscaledTime+4;Refresh(true);}
            else{goalPending=0;Do(new JObject{{"do","goal"},{"rooms",rooms}});}
        }
        void TurnRooms(int step){int pages=RoomPages;if(pages<2)return;roomPage=(roomPage+step+pages)%pages;gridShape=null;Refresh(true);}
        int RoomPages{get{int n=((NativeCabaretClient.QuestDefs?["rooms"] as JArray)?.Count??0);return Math.Max(1,(n+Columns*CardRows-1)/(Columns*CardRows));}}
        void FrameEvening()
        {
            dealSize.Frame();
            if(DeskKit.Over(grid)&&Time.unscaledTime>=gridWheelAt)
            {
                float wheel=Input.mouseScrollDelta.y;var mouse=UnityEngine.InputSystem.Mouse.current;if(Mathf.Abs(wheel)<.01f&&mouse!=null)wheel=mouse.scroll.ReadValue().y;
                if(Mathf.Abs(wheel)>.01f){TurnRooms(wheel>0?-1:1);gridWheelAt=Time.unscaledTime+.25f;}
            }
            if(DeskKit.Pressed&&dragged==null)foreach(var c in chips)if(c.Rect&&DeskKit.Over(c.Rect)){BeginDrag(new TeamDrag{Team=c.Team},TeamLabel(Teams,c.Team));break;}
            // Where a dragged team would go: the free rooms light up, the one under the pointer brightest.
            var over=DropOver;
            foreach(var c in cards)if(c.Rect)DeskKit.Tint(c.Back,c.Rect==over?new Color(1f,.84f,.42f,.22f):dragLive&&dragged is TeamDrag&&Free(c.Index)?new Color(1f,.84f,.42f,.09f):DeskKit.Panel);
        }
        sealed class TeamDrag{internal int Team;}
        static bool Free(int index){var runs=NativeCabaretClient.Quest?["rooms"] as JArray;return runs!=null&&index>=0&&index<runs.Count&&((int?)runs[index]["team"]??0)==0;}
        void RefreshEvening(bool force)
        {
            var quest=NativeCabaretClient.Quest;var defs=NativeCabaretClient.QuestDefs;
            if(quest==null||defs==null){DeskKit.Say(gridCaption,"Квест недоступен на этом сервере");return;}
            var teams=Teams;var players=Players;
            if(teams.Length>0&&teams.All(t=>(int)t["id"]!=team))team=(int)teams[0]["id"];if(teams.Length==0)team=0;lastTeam=team;
            var roomDefs=(JArray)defs["rooms"];var runs=(JArray)quest["rooms"];int pages=RoomPages;roomPage=Mathf.Clamp(roomPage,0,pages-1);
            int per=Columns*CardRows,first=roomPage*per,count=Math.Min(per,Math.Min(roomDefs.Count,runs.Count)-first);
            DeskKit.Say(gridCaption,"КОМНАТЫ · "+roomDefs.Count+(pages>1?" · страница "+(roomPage+1)+" из "+pages+" (колесо или стрелки)":""));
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
            int sending=((teams.FirstOrDefault(t=>(int)t["id"]==team)?["members"]) as JArray)?.Count??0;int misfit=0,fits=0;
            var results=(JArray)quest["results"];
            bool anyFits=cards.Any(c=>{var d=roomDefs[c.Index];int least=(int?)d["min"]??1,most=(int?)d["max"]??0;return ((int?)runs[c.Index]["team"]??0)==0&&sending>=least&&(most==0||sending<=most);});
            foreach(var c in cards)
            {
                int i=c.Index;var d=roomDefs[i];var run=(JObject)runs[i];int playing=(int?)run["team"]??0;string id=(string)d["id"],name=(string)d["title"];
                int least=(int?)d["min"]??1,most=(int?)d["max"]??0;
                DeskKit.Say(c.Title,name);
                if(playing!=0&&run["finale"] is JObject fin)
                {
                    bool won=(string)fin["outcome"]=="solved";Color tone=won?DeskKit.Go:DeskKit.Late;
                    DeskKit.Say(c.State,TeamLabel(teams,playing)+" · финал");DeskKit.Tint(c.State,tone);DeskKit.Tint(c.Bar,tone);
                    DeskKit.Say(c.Sub,won?"+"+(int?)fin["points"]+((bool?)fin["record"]==true?" · рекорд!":""):"время вышло");
                    DeskKit.Enable(c.Start,false);DeskKit.Enable(c.Hint,false);DeskKit.Enable(c.Skip,true);
                    DeskKit.Relabel(c.Skip,Sure("skip"+id,"Пропуск"));
                    DeskKit.Rebind(c.Skip,()=>Confirmed("skip"+id,"закончить финал «"+name+"» сейчас",()=>Do(new JObject{{"do","skip"},{"room",id}})));
                }
                else if(playing!=0)
                {
                    int left=(int?)run["remaining"]??0;Color tone=left<30?DeskKit.Late:DeskKit.Busy;
                    DeskKit.Say(c.State,TeamLabel(teams,playing)+" · "+Clock(left));DeskKit.Tint(c.State,tone);DeskKit.Tint(c.Bar,tone);
                    DeskKit.Say(c.Sub,"ошибок "+((int?)run["mistakes"]??0)+LevelTag(run["level"])+(!string.IsNullOrEmpty((string)run["hint"])?" · подсказка дана":""));
                    DeskKit.Enable(c.Start,false);DeskKit.Enable(c.Hint,true);DeskKit.Enable(c.Skip,true);
                    DeskKit.Rebind(c.Hint,()=>Do(new JObject{{"do","hint"},{"room",id}}));
                    DeskKit.Relabel(c.Skip,Sure("skip"+id,"Пропуск"));
                    DeskKit.Rebind(c.Skip,()=>Confirmed("skip"+id,"пропустить «"+name+"» для "+TeamLabel(teams,playing)+" — команда выйдет без решения",()=>Do(new JObject{{"do","skip"},{"room",id}})));
                }
                else
                {
                    // Whether the picked team fits, said before the press rather than refused after it.
                    string fit=sending==0?"":most>0&&sending>most?"не войдёт: в команде "+sending+", мест "+most:sending<least?"мало: в команде "+sending+", нужно "+least:"";
                    DeskKit.Say(c.State,"свободна · "+(most>0?(least>1?least+"–"+most:"до "+most):"от "+least)+" игр.");DeskKit.Tint(c.State,fit.Length>0&&anyFits?new Color(1f,.6f,.5f,1):DeskKit.Dim);DeskKit.Tint(c.Bar,DeskKit.Free);
                    var last=results.LastOrDefault(r=>(string)r["room"]==id);
                    DeskKit.Say(c.Sub,last!=null?"было: "+Short(TeamLabel(teams,(int)last["team"]),12)+" · "+((string)last["outcome"]=="solved"?"решили":(string)last["outcome"]=="timeout"?"время":"пропуск")+" "+Clock((int)last["seconds"]):"");
                    DeskKit.Tint(c.Sub,DeskKit.Dim);if(fit.Length>0)misfit++;else fits++;
                    DeskKit.Colour(c.Start,fit.Length>0?new Color(.5f,.52f,.56f):new Color(.7f,.76f,.82f));
                    DeskKit.Enable(c.Start,true);DeskKit.Enable(c.Hint,false);DeskKit.Enable(c.Skip,false);
                    int send=team;DeskKit.Rebind(c.Start,()=>Do(new JObject{{"do","start"},{"team",send},{"room",id}}));
                }
                LayCard(c);
            }
            RefreshChips(teams,players,defs);
            // Said once, beside the picked team, instead of on every card.
            if(sending>0&&misfit>0){DeskKit.Say(teamLegend,"в "+sending+" чел. "+(fits==0?"не войдёт ни в одну комнату на странице":"войдёт не везде: красные — нет"));DeskKit.Tint(teamLegend,new Color(1f,.6f,.5f,1));}
            else DeskKit.Tint(teamLegend,DeskKit.Dim);
            int guests=players.Count(p=>((string)p["role"]?["kind"]??"guest")=="guest"),made=(guests+size-1)/Math.Max(1,size);
            int roomMost=roomDefs.Select(r=>(int?)r["max"]??0).Where(m=>m>0).DefaultIfEmpty(0).Min();
            DeskKit.Say(dealLine,guests+" гостей → "+made+" команд"+(made>8?" · больше 8, не выйдет":roomMost>0&&size>roomMost?" · в комнаты до "+roomMost:""));
            DeskKit.Tint(dealLine,made>8||roomMost>0&&size>roomMost?new Color(1f,.6f,.5f,1):DeskKit.Dim);
            DeskKit.Relabel(deal,Sure("deal","Раздать"));kit.Place(deal,W-12-66,Main+167);
            int level=LevelOf(quest["difficulty"]);bool levelled=quest["difficulty"]!=null;
            for(int i=0;i<3;i++){DeskKit.Enable(levels[i],levelled);DeskKit.Colour(levels[i],i==level?DeskKit.Gold:new Color(.7f,.76f,.82f));}
            bool goalOpen=GoalOpen;goalFader.Visible(goalOpen);DeskKit.Enable(goalSure,goalOpen);
            if(goalOpen)
            {
                if(!goalFader.Dragging&&confirming!="goal")goalWanted=Goal(quest,defs);
                int suggested=(int?)quest["goal_suggested"]??goalWanted;
                if(confirming=="goal"){DeskKit.Relabel(goalSure,"Точно?");int g=goalPending;DeskKit.Rebind(goalSure,()=>{confirming=null;Do(new JObject{{"do","goal"},{"rooms",g}});});}
                else{DeskKit.Relabel(goalSure,"= "+suggested);DeskKit.Enable(goalSure,suggested!=goalWanted);DeskKit.Rebind(goalSure,()=>SetGoal(suggested));}
                kit.Place(goalSure,W-12-6-CabaretPauseMenu.Fit(goalSure,kit.Type)*.46f-6,Main+240);
            }
            DeskKit.Relabel(midnight,Sure("finale","Полночь"));DeskKit.Relabel(reset,Sure("reset","Сброс вечера"));
            float dx=GridX+GridW+24;dx+=kit.Place(midnight,dx,Main+258)+16;kit.Place(reset,dx,Main+258);
        }
        Card MakeCard(int index,float x,float y,float w)
        {
            // «Quest row»: the release probes find a room's buttons by the row's first text (the room's title).
            var c=new Card{Index=index};c.Rect=DeskKit.Node("Quest row",grid,x,y,w,CardH);
            c.Back=DeskKit.Box("Card",c.Rect,0,0,w,CardH,DeskKit.Panel);c.Bar=DeskKit.Box("State",c.Rect,0,0,3,CardH,DeskKit.Free);
            c.Title=kit.Text("Title",c.Rect,9,10,w-14,12,12,DeskKit.Ink);
            c.State=kit.Text("State",c.Rect,9,24,w-14,11,10,DeskKit.Dim);
            c.Sub=kit.Text("Sub",c.Rect,9,36,w-14,10,8.5f,DeskKit.Dim);
            c.Start=kit.Button(c.Rect,"Старт",()=>{},.46f);c.Hint=kit.Button(c.Rect,"Подсказка",()=>{},.46f);c.Skip=kit.Button(c.Rect,"Пропуск",()=>{},.46f);
            int at=index;Target(c.Rect,o=>o is TeamDrag&&Free(at),o=>{var d=(TeamDrag)o;team=d.Team;lastTeam=team;var defs=NativeCabaretClient.QuestDefs;Do(new JObject{{"do","start"},{"team",d.Team},{"room",(string)defs["rooms"][at]["id"]}});});
            return c;
        }
        void LayCard(Card c)
        {
            string laid=string.Join("|",new[]{c.Skip,c.Hint,c.Start}.Where(b=>b&&b.gameObject.activeSelf).Select(DeskKit.Label));if(laid==c.Laid)return;c.Laid=laid;
            float w=c.Rect.rect.width,right=w-6;
            foreach(var b in new[]{c.Skip,c.Hint,c.Start})if(b&&b.gameObject.activeSelf){float bw=CabaretPauseMenu.Fit(b,kit.Type)*.46f;kit.Place(b,right-bw,CardH-9);right-=bw+10;}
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
                    c.Back=DeskKit.Box("Chip",c.Rect,0,0,cw,18,DeskKit.PanelHi);
                    c.Button=kit.Button(c.Rect,"команда "+id,()=>{team=id;lastTeam=id;Refresh(true);},.46f);
                    chips.Add(c);
                }
                Wire();
            }
            DeskKit.Say(teamCaption,teams.Length==0?"КОМАНД НЕТ — РАЗДАЙТЕ ГОСТЕЙ НИЖЕ":"КОМАНДЫ · «Старт» отправит выбранную · тяните на комнату");
            DeskKit.Say(teamLegend,teams.Length==0?"":"белые — в зале · голубые — в поезде · жёлтые — в комнате");
            foreach(var c in chips)
            {
                var t=teams.FirstOrDefault(z=>(int)z["id"]==c.Team);if(t==null)continue;string place=(string)t["place"];
                DeskKit.Relabel(c.Button,Short(TeamLabel(teams,c.Team),13)+" · "+((JArray)t["members"]).Count);kit.Place(c.Button,6,9);
                bool picked=c.Team==team;DeskKit.Tint(c.Back,picked?new Color(1f,.84f,.42f,.24f):DeskKit.PanelHi);
                DeskKit.Colour(c.Button,picked?DeskKit.Gold:place=="hall"?DeskKit.Ink:place=="train"?DeskKit.Cold:DeskKit.Busy);
            }
            var sel=teams.FirstOrDefault(z=>(int)z["id"]==team);
            if(sel!=null)
            {
                string place=(string)sel["place"];string where=place=="hall"?"в зале":place=="train"?"в поезде":"в «"+(((JArray)defs["rooms"]).FirstOrDefault(r=>(string)r["id"]==place)?["title"]?.ToString()??place)+"»";
                DeskKit.Say(teamLine,TeamLabel(teams,team)+" · "+((JArray)sel["members"]).Count+" чел. · "+where);
            }
            else DeskKit.Say(teamLine,teams.Length==0?"":"выберите команду");
            foreach(var b in new[]{teamName,teamHall,teamTrain})DeskKit.Enable(b,sel!=null);
        }
    }
}
