using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
namespace StarlightCabaret
{
    internal sealed partial class QuestConsole
    {
        // ======== «Очки»: the table, the hunt, the board on the stage screen, the rooms just played
        DeskRows scoreRows,resultRows,markRows;TextMeshProUGUI marksCaption;TextMeshProUGUI scoreCaption,huntLine,boardLine;DeskFader hideCount;MenuButton hide,huntHint,huntStop,board,zero,zeroRecords,zeroAlltime,petards,setScore;DeskField scoreField;int scoreActor;string scoreTyped="";readonly List<MenuButton> fightButtons=new List<MenuButton>();TextMeshProUGUI fightLine,petardLine;int hideN=3;
        const float ScoreW=400;
        void BuildScores(RectTransform root)
        {
            scoreCaption=kit.Text("Score caption",root,14,Main+7,ScoreW,11,10.5f,DeskKit.Dim);
            scoreRows=new DeskRows(kit,root,"Scores",12,Main+16,ScoreW,9,19,11,.5f,130){Empty="Очков пока нет",Changed=Wire};
            // An exact value (2.25 int, quests' {"do":"score_set"}): «=» on a row picks the player, type the points, «Задать».
            scoreField=new DeskField(kit,root,"Score value","= на строке, затем число",12,Main+188,150,13,4,v=>{scoreTyped=v;Refresh(true);});
            setScore=kit.Button(root,"Задать",()=>{if(scoreActor!=0&&int.TryParse(scoreTyped,out int n)&&n>=0&&n<=9999){Do(new JObject{{"do","score_set"},{"actor",scoreActor},{"points",n}});scoreTyped="";scoreField.Set("");scoreActor=0;Refresh(true);}},.44f);kit.Place(setScore,170,Main+189);
            // «Меткий стрелок» (2.25, red/225-hit: the world's `snow.marks` = hits by thrower this room): the best five.
            marksCaption=kit.Text("Marks caption",root,14,Main+202,ScoreW,11,10.5f,DeskKit.Dim);
            markRows=new DeskRows(kit,root,"Marks",12,Main+211,ScoreW,3,18,11,.5f,70,2){Empty="нет данных: этот сервер не считает попадания снежками"};
            float x=12+ScoreW+10,w=W-12-x;
            DeskKit.Box("Hunt panel",root,x,Main,w,Foot-Main-6,DeskKit.Panel);
            kit.Text("Hunt caption",root,x+8,Main+9,w-16,11,10.5f,DeskKit.Dim).text="ПОИСК ПРЕДМЕТОВ ПО УСАДЬБЕ";
            huntLine=kit.Text("Hunt line",root,x+8,Main+24,w-16,12,12,DeskKit.Ink);
            hideCount=new DeskFader(kit,root,"Hide count","",x+8,Main+35,w-90,12,0,7,()=>(hideN-1)/7f,f=>{hideN=1+Mathf.RoundToInt(f*7);Refresh(true);},f=>(1+Mathf.RoundToInt(f*7))+" шт.",null,40);
            hide=kit.Button(root,"Спрятать",()=>Do(new JObject{{"do","hunt"},{"count",hideN}}),.5f);kit.Place(hide,x+w-72,Main+41);
            huntHint=kit.Button(root,"Подсказка",()=>Do(new JObject{{"do","hunt_hint"}}),.5f);
            huntStop=kit.Button(root,"Стоп",()=>Confirmed("huntstop","остановить поиск предметов",()=>Do(new JObject{{"do","hunt_stop"}})),.5f);
            float bx=x+8;bx+=kit.Place(huntHint,bx,Main+41)+14;kit.Place(huntStop,bx,Main+41);
            DeskKit.Box("Split",root,x+8,Main+56,w-16,1,DeskKit.Line);
            boardLine=kit.Text("Board line",root,x+8,Main+68,w-90,12,11,DeskKit.Ink);
            board=kit.Button(root,"Показать",()=>Do(new JObject{{"do","board"},{"show",!((bool?)NativeCabaretClient.Quest?["board"]==true)}}),.5f);
            DeskKit.Box("Split",root,x+8,Main+82,w-16,1,DeskKit.Line);
            kit.Text("Results caption",root,x+8,Main+92,w-16,11,10.5f,DeskKit.Dim).text="РЕКОРДЫ И ПОСЛЕДНИЕ КОМНАТЫ";
            resultRows=new DeskRows(kit,root,"Results",x+4,Main+101,w-8,4,16,10.5f);
            // The evening's rough fun, switched by the host (2.25): how hard snowballs knock people down (red/225-hit,
            // SnowFight.Set = {"action":"quest","command":{"do":"snow_fight","level":0..3}}, state snow.fight; players only) and the firecrackers (red/225-petards,
            // {"action":"petards_allow","allow":b}, state festive.petards.off). Each is shown greyed on a world without it.
            DeskKit.Box("Split",root,x+8,Main+170,w-16,1,DeskKit.Line);
            kit.Text("Fun caption",root,x+8,Main+178,w-16,11,10.5f,DeskKit.Dim).text="ЗАБАВЫ ВЕЧЕРА";
            fightLine=kit.Text("Fight line",root,x+8,Main+194,w-16,12,11,DeskKit.Ink);
            float fx=x+100;string[] levels={"нет","редко","обычно","часто"};
            for(int i=0;i<4;i++){int level=i;var b=kit.Button(root,levels[i],()=>SnowFight.Set(level),.44f);fx+=kit.Place(b,fx,Main+200)+10;fightButtons.Add(b);}
            petardLine=kit.Text("Petard line",root,x+8,Main+214,w-100,12,11,DeskKit.Ink);
            petards=kit.Button(root,"Запретить",()=>{bool off=(bool?)NativeCabaretClient.Festive?["petards"]?["off"]==true;NativeCabaretClient.QuestAction(new JObject{{"action","petards_allow"},{"allow",off}});},.44f);
            DeskKit.Box("Danger",root,x+6,Foot-40,w-12,28,new Color(1f,.35f,.3f,.08f));
            // Three scopes (2.25, owner): points only; points and every record; only the all-time records (points and the evening's records stay).
            zero=kit.Button(root,"Сбросить очки",()=>Confirmed("scores","обнулить очки всех игроков (рекорды останутся)",()=>Do(new JObject{{"do","scores_reset"}})),.44f);
            zeroRecords=kit.Button(root,"Очки и рекорды",()=>Confirmed("scoresrec","обнулить очки и все рекорды комнат, вечера и за всё время",()=>Do(new JObject{{"do","scores_reset"},{"records",true}})),.44f);
            zeroAlltime=kit.Button(root,"Рекорды за всё время",()=>Confirmed("alltime","сбросить только рекорды за всё время (очки и рекорды вечера останутся)",()=>Do(new JObject{{"do","alltime_reset"}})),.44f);
            float zx=x+14;zx+=kit.Place(zero,zx,Foot-26)+12;zx+=kit.Place(zeroRecords,zx,Foot-26)+12;kit.Place(zeroAlltime,zx,Foot-26);
        }
        void FrameScores(){scoreRows.Frame();scoreField.Frame();markRows.Frame();resultRows.Frame();hideCount.Frame();}
        void RefreshScores(bool force)
        {
            var quest=NativeCabaretClient.Quest;var defs=NativeCabaretClient.QuestDefs;if(quest==null||defs==null)return;var teams=Teams;
            bool can=defs["hunt"]!=null;var hunt=quest["hunt"] as JObject;bool running=hunt!=null&&(bool?)hunt["running"]==true;bool shown=(bool?)quest["board"]==true;
            var items=new List<DeskRows.Item>();int rank=0;
            foreach(var entry in (quest["scores"] as JArray)??new JArray())
            {
                int actor=(int)entry["actor"];rank++;string name=(string)entry["name"];if(string.IsNullOrWhiteSpace(name))name="Игрок "+actor;
                items.Add(new DeskRows.Item{Key=actor.ToString(),Text=rank+". "+name+" — "+(int)entry["points"],Tag="находок "+(int)entry["finds"]+" · комнат "+(int)entry["rooms"]+((bool?)entry["here"]==false?" · вышел":""),
                    Colour=rank<=3?DeskKit.Gold:(Color?)null,Buttons=new (string,UnityAction)[]{("−",()=>Do(new JObject{{"do","score"},{"actor",actor},{"delta",-1}})),("+",()=>Do(new JObject{{"do","score"},{"actor",actor},{"delta",1}})),("=",()=>{scoreActor=actor;scoreField.Set("");scoreTyped="";scoreField.Focus(true);Refresh(true);})},Selected=actor==scoreActor});
            }
            scoreRows.Empty=can?"Очков пока нет — их дают комнаты и находки":"Этот сервер ещё не умеет вести очки";
            scoreRows.Set(items);DeskKit.Say(scoreCaption,"ОЧКИ · "+items.Count+" игроков · «+»/«−» — поправить вручную");
            DeskKit.Say(huntLine,!can?"не поддерживается":running?QuestRooms.HuntKind(hunt).name+" · найдено "+((JArray)hunt["found"]).Count+" из "+(int)hunt["count"]+" · "+Clock((int?)hunt["remaining"]??0):"не идёт");
            DeskKit.Tint(huntLine,running?DeskKit.Gold:DeskKit.Dim);
            DeskKit.Enable(hide,can&&!running);DeskKit.Enable(huntHint,can&&running);DeskKit.Enable(huntStop,can&&running);hideCount.Visible(can&&!running);
            DeskKit.Relabel(huntStop,Sure("huntstop","Стоп"));
            bool covered=shown&&(ScreenVideo.OnScreen||((int?)NativeCabaretClient.World?["stage_roles"]?["broadcast"]??0)>0);
            DeskKit.Say(boardLine,"Очки на экране сцены: "+(!shown?"нет":covered?"ждут, пока идёт видео":"показаны"));DeskKit.Tint(boardLine,covered?DeskKit.Busy:DeskKit.Ink);DeskKit.Enable(board,can);DeskKit.Relabel(board,shown?"Убрать":"Показать");
            float x=12+ScoreW+10,w=W-12-x;kit.Place(board,x+w-8-CabaretPauseMenu.Fit(board,kit.Type)*.5f,Main+68);
            RefreshMarks(teams);RefreshFun(x,w);
            DeskKit.Relabel(zero,Sure("scores","Сбросить очки"));DeskKit.Enable(zero,can);
            DeskKit.Relabel(zeroRecords,Sure("scoresrec","Очки и рекорды"));DeskKit.Show(zeroRecords,quest["records"]!=null);
            DeskKit.Relabel(zeroAlltime,Sure("alltime","Рекорды за всё время"));DeskKit.Show(zeroAlltime,quest["alltime"]!=null);
            bool editing=can&&scoreActor!=0;scoreField.Area.gameObject.SetActive(editing);DeskKit.Show(setScore,editing);
            DeskKit.Enable(setScore,editing&&int.TryParse(scoreTyped,out int typedN)&&typedN>=0&&typedN<=9999);
            if(editing)DeskKit.Say(scoreCaption,"ОЧКИ · задать "+Name(scoreActor)+": введите 0–9999 и «Задать»");
            var results=new List<DeskRows.Item>();var rooms=(JArray)defs["rooms"];
            foreach(var r in ((quest["results"] as JArray)??new JArray()).Reverse().Take(24))
                results.Add(new DeskRows.Item{Text=TeamLabel(teams,(int)r["team"])+" · "+(rooms.FirstOrDefault(x2=>(string)x2["id"]==(string)r["room"])?["title"])+" · "+((string)r["outcome"]=="solved"?"решено":(string)r["outcome"]=="timeout"?"время":"пропуск")+" · "+Clock((int)r["seconds"])+LevelTag(r["level"]),
                    Colour=(string)r["outcome"]=="solved"?DeskKit.Go:(Color?)null});
            // Room records (2.25 world): the evening's best of each room, the all-time one beside it when it is another.
            if(quest["records"] is JObject records&&records.Count>0)
            {
                var ever=quest["alltime"] as JObject;
                string Line(JObject x)=>(string.IsNullOrWhiteSpace((string)x["name"])?"команда "+(int?)x["team"]:(string)x["name"])+" · "+Clock((int)x["seconds"])+LevelTag(x["level"])+((int?)x["mistakes"]==0?" · без ошибок":"");
                foreach(var room in rooms){string id=(string)room["id"];if(!(records[id] is JObject r))continue;var all=ever?[id] as JObject;
                    results.Insert(0,new DeskRows.Item{Text="Рекорд «"+(string)room["title"]+"»: "+Line(r)+(all!=null&&!JToken.DeepEquals(all,r)?" (всех времён: "+Line(all)+")":""),Colour=DeskKit.Gold});}
            }
            resultRows.Empty="Ещё никто не играл";resultRows.Set(results);
        }
        /// The evening's snowball hits by thrower (null: the world does not count them).
        internal static List<(int actor,int hits)> Marks()
        {
            if(!(NativeCabaretClient.World?["snow"]?["marks"] is JObject marks))return null;var list=new List<(int,int)>();
            foreach(var p in marks.Properties())if(int.TryParse(p.Name,out int actor)&&p.Value.Type==JTokenType.Integer&&(int)p.Value>0)list.Add((actor,(int)p.Value));
            return list.OrderByDescending(m=>m.Item2).ThenBy(m=>Name(m.Item1),StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        void RefreshFun(float x,float w)
        {
            int? fight=(int?)NativeCabaretClient.World?["snow"]?["fight"];DeskKit.Say(fightLine,fight!=null?"Снежки сбивают:":"Снежки: нет на сервере");DeskKit.Tint(fightLine,fight!=null?DeskKit.Ink:DeskKit.Dim);
            for(int i=0;i<fightButtons.Count;i++){DeskKit.Show(fightButtons[i],fight!=null);DeskKit.Colour(fightButtons[i],fight==i?DeskKit.Gold:DeskKit.Ink);}
            var petard=NativeCabaretClient.Festive?["petards"];bool? off=(bool?)petard?["off"];
            DeskKit.Say(petardLine,off==null?"Петарды: нет на этом сервере":off==true?"Петарды: запрещены на этот вечер":"Петарды: разрешены");
            DeskKit.Tint(petardLine,off==null?DeskKit.Dim:off==true?Misfit:DeskKit.Ink);
            DeskKit.Show(petards,off!=null);DeskKit.Relabel(petards,off==true?"Разрешить":"Запретить");kit.Place(petards,x+w-8-CabaretPauseMenu.Fit(petards,kit.Type)*.44f,Main+220);
        }
        void RefreshMarks(JObject[] teams)
        {
            var marks=Marks();var items=new List<DeskRows.Item>();int rank=0;var downs=NativeCabaretClient.World?["snow"]?["downs"] as JObject;
            if(marks!=null)foreach(var (actor,hits) in marks.Take(5))
            {
                rank++;int team=TeamOf(teams,actor);
                items.Add(new DeskRows.Item{Key=actor.ToString(),Text=rank+". "+Name(actor),Tag=hits+(hits%10==1&&hits%100!=11?" попадание":hits%10>=2&&hits%10<=4&&(hits%100<12||hits%100>14)?" попадания":" попаданий")+((int?)downs?[actor.ToString()] is int d&&d>0?" · с ног "+d:""),Swatch=DeskKit.TeamColour(team),Colour=rank==1?DeskKit.Gold:(Color?)null});
            }
            markRows.Empty=marks==null?"нет данных: этот сервер не считает попадания снежками":"пока никто ни в кого не попал";
            markRows.Set(items);
            DeskKit.Say(marksCaption,"МЕТКИЙ СТРЕЛОК"+(marks!=null?" · всего попаданий "+marks.Sum(m=>m.hits)+" · бросали "+marks.Count+" · на табло сцены — своей страницей":""));
        }
    }
}
