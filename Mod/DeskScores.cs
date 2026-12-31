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
        // Curling records a non-winning side as "timeout" even for a match
        // played to the last stone. The award survives after the rink resets.
        static string OutcomeLabel(JToken result,string solved)
        {
            string outcome=(string)result["outcome"];
            if(outcome=="skipped")return L.T("пропуск");
            if((string)result["room"]=="curling" && result["points"]?.Type==JTokenType.Integer)
                return (int)result["points"]+L.T(" очк.");
            return outcome=="solved"?solved:L.T("время");
        }

        // ======== «Очки»: the table, the hunt, the board on the stage screen, the rooms just played
        DeskRows scoreRows,resultRows,markRows;TextMeshProUGUI marksCaption;TextMeshProUGUI scoreCaption,huntLine,boardLine;DeskFader hideCount;MenuButton scoreHistory,hide,huntHint,huntStop,huntClear,board,zero,zeroRecords,zeroAlltime,petards,saluteSwitch,cardSwitch,setScore;DeskField scoreField;int scoreActor;string scoreTyped="";readonly List<MenuButton> fightButtons=new List<MenuButton>();TextMeshProUGUI fightLine,petardLine,saluteLine,cardLine;int hideN=3;
        const float ScoreW=400;
        void BuildScores(RectTransform root)
        {
            scoreCaption=kit.Text("Score caption",root,14,Main+7,ScoreW,11,10.5f,DeskKit.Dim);
            scoreRows=new DeskRows(kit,root,"Scores",12,Main+16,ScoreW,9,19,11,.5f,130){Empty=L.T("Очков пока нет"),Changed=Wire};
            // An exact value (2.25 int, quests' {"do":"score_set"}): «=» on a row picks the player, type the points, «Задать».
            scoreField=new DeskField(kit,root,"Score value",L.T("= на строке, затем число"),12,Main+188,150,13,4,v=>{scoreTyped=v;Refresh(true);});
            setScore=kit.Button(root,L.T("Задать"),()=>{if(scoreActor!=0&&int.TryParse(scoreTyped,out int n)&&n>=0&&n<=9999){Do(new JObject{{"do","score_set"},{"actor",scoreActor},{"points",n}});scoreTyped="";scoreField.Set("");scoreActor=0;Refresh(true);}},.44f);kit.Place(setScore,170,Main+189);
            // (2.31) The score ledger: every change of points and where from (DeskHistory.cs); a click on a player's line opens theirs.
            scoreHistory=kit.Button(root,L.T("История очков"),()=>OpenHistory(""),.44f);
            // «Меткий стрелок» (2.25, red/225-hit: the world's `snow.marks` = hits by thrower this room): the best five.
            marksCaption=kit.Text("Marks caption",root,14,Main+202,ScoreW,11,10.5f,DeskKit.Dim);
            markRows=new DeskRows(kit,root,"Marks",12,Main+211,ScoreW,3,18,11,.5f,70,2){Empty=L.T("нет данных: этот сервер не считает попадания снежками")};
            float x=12+ScoreW+10,w=W-12-x;
            DeskKit.Box("Hunt panel",root,x,Main,w,Foot-Main-6,DeskKit.Panel);
            kit.Text("Hunt caption",root,x+8,Main+9,w-16,11,10.5f,DeskKit.Dim).text=L.T("ПОИСК ПРЕДМЕТОВ ПО УСАДЬБЕ");
            huntLine=kit.Text("Hunt line",root,x+8,Main+24,w-16,12,12,DeskKit.Ink);
            hideCount=new DeskFader(kit,root,"Hide count","",x+8,Main+35,w-90,12,0,7,()=>(hideN-1)/7f,f=>{hideN=1+Mathf.RoundToInt(f*7);Refresh(true);},f=>(1+Mathf.RoundToInt(f*7))+L.T(" шт."),null,40);
            hide=kit.Button(root,L.T("Спрятать"),()=>Do(new JObject{{"do","hunt"},{"count",hideN}}),.5f);kit.Place(hide,x+w-72,Main+41);
            huntHint=kit.Button(root,L.T("Подсказка"),()=>Do(new JObject{{"do","hunt_hint"}}),.5f);
            huntStop=kit.Button(root,L.T("Стоп"),()=>Confirmed("huntstop",L.T("остановить поиск предметов"),()=>Do(new JObject{{"do","hunt_stop"}})),.5f);
            huntClear=kit.Button(root,L.T("Убрать всё"),ClearHunt,.46f);
            DeskKit.Colour(huntClear,DeskKit.Hot);
            float bx=x+8;bx+=kit.Place(huntHint,bx,Main+41)+14;kit.Place(huntStop,bx,Main+41);
            DeskKit.Box("Split",root,x+8,Main+56,w-16,1,DeskKit.Line);
            boardLine=kit.Text("Board line",root,x+8,Main+68,w-90,12,11,DeskKit.Ink);
            board=kit.Button(root,L.T("Показать"),()=>Do(new JObject{{"do","board"},{"show",Wanted.Not("board",(bool?)NativeCabaretClient.Quest?["board"]==true)}}),.5f);
            DeskKit.Box("Split",root,x+8,Main+82,w-16,1,DeskKit.Line);
            kit.Text("Results caption",root,x+8,Main+92,w-16,11,10.5f,DeskKit.Dim).text=L.T("РЕКОРДЫ И ПОСЛЕДНИЕ КОМНАТЫ");
            resultRows=new DeskRows(kit,root,"Results",x+4,Main+101,w-8,4,16,10.5f);
            // The evening's rough fun, switched by the host (2.25): how hard snowballs knock people down (red/225-hit,
            // SnowFight.Set = {"action":"quest","command":{"do":"snow_fight","level":0..3}}, state snow.fight; players only) and the firecrackers (red/225-petards,
            // FestiveShop.PetardsAllow = festive_use kind 4 enable/disable, state festive.petards.off). Each is shown greyed on a world without it.
            DeskKit.Box("Split",root,x+8,Main+170,w-16,1,DeskKit.Line);
            kit.Text("Fun caption",root,x+8,Main+177,118,11,10.5f,DeskKit.Dim).text=L.T("ЗАБАВЫ ВЕЧЕРА");
            partyOpen=kit.Button(root,L.T("Прятки и салки"),()=>Show(Section.Party),.46f);
            kit.Place(partyOpen,x+w-8-CabaretPauseMenu.Fit(partyOpen,kit.Type)*.46f,Main+177);
            askOpen=kit.Button(root,L.T("Опрос и избранное"),()=>Show(Section.Ask),.46f);
            kit.Place(askOpen,x+w-8-CabaretPauseMenu.Fit(partyOpen,kit.Type)*.46f-14-CabaretPauseMenu.Fit(askOpen,kit.Type)*.46f,Main+177);
            fightLine=kit.Text("Fight line",root,x+8,Main+190,w-16,12,11,DeskKit.Ink);
            float fx=x+100;string[] levels={L.T("нет"),L.T("редко"),L.T("обычно"),L.T("часто")};
            for(int i=0;i<4;i++){int level=i;var b=kit.Button(root,levels[i],()=>SnowFight.Set(level),.44f);fx+=kit.Place(b,fx,Main+196)+10;fightButtons.Add(b);}
            petardLine=kit.Text("Petard line",root,x+8,Main+205,w-100,12,11,DeskKit.Ink);
            petards=kit.Button(root,L.T("Запретить"),()=>{bool off=(bool?)NativeCabaretClient.Festive?["petards"]?["off"]==true;FestiveShop.PetardsAllow(!Wanted.Not("petards",!off));},.44f);
            // And the guests' own fireworks (Server/src/goods_salute.rs): one switch for all that burns with powder.
            saluteLine=kit.Text("Salute line",root,x+8,Main+217,w-100,12,11,DeskKit.Ink);saluteSwitch=kit.Button(root,L.T("Запретить"),()=>SaluteTime.Allow(Wanted.Not("salutes",SaluteTime.Allowed)),.44f);
            // The stall's postcards (their words are the guests' own): off for the evening, or on again.
            cardLine=kit.Text("Postcard line",root,x+8,Main+229,w-100,12,11,DeskKit.Ink);cardSwitch=kit.Button(root,L.T("Запретить"),()=>PostcardKind.Allow(Wanted.Not("postcards",PostcardKind.Allowed)),.44f);
            DeskKit.Box("Danger",root,x+6,Foot-40,w-12,28,new Color(1f,.35f,.3f,.08f));
            // Three scopes (2.25, owner): points only; points and every record; only the all-time records (points and the evening's records stay).
            zero=kit.Button(root,L.T("Сбросить очки"),()=>Confirmed("scores",L.T("обнулить очки всех игроков (рекорды останутся)"),()=>Do(new JObject{{"do","scores_reset"}})),.44f);
            zeroRecords=kit.Button(root,L.T("Очки и рекорды"),()=>Confirmed("scoresrec",L.T("обнулить очки и все рекорды комнат, вечера и за всё время"),()=>Do(new JObject{{"do","scores_reset"},{"records",true}})),.44f);
            zeroAlltime=kit.Button(root,L.T("Рекорды за всё время"),()=>Confirmed("alltime",L.T("сбросить только рекорды за всё время (очки и рекорды вечера останутся)"),()=>Do(new JObject{{"do","alltime_reset"}})),.44f);
            float zx=x+14;zx+=kit.Place(zero,zx,Foot-26)+12;zx+=kit.Place(zeroRecords,zx,Foot-26)+12;kit.Place(zeroAlltime,zx,Foot-26);
        }
        void ClearHunt()
        {
            var hunt=NativeCabaretClient.Quest?["hunt"] as JObject;
            if(hunt==null||!host)return;
            uint round=(uint)hunt["round"];
            Confirmed("huntclear"+round,L.T("убрать предметы и подсказки, оставить очки"),
                ()=>Do(new JObject{{"do","hunt_clear"},{"round",round}}));
        }
        void FrameScores(){scoreRows.Frame();scoreField.Frame();markRows.Frame();resultRows.Frame();hideCount.Frame();}
        void RefreshScores(bool force)
        {
            var quest=NativeCabaretClient.Quest;var defs=NativeCabaretClient.QuestDefs;if(quest==null||defs==null)return;var teams=Teams;
            bool can=defs["hunt"]!=null;var hunt=quest["hunt"] as JObject;bool running=hunt!=null&&(bool?)hunt["running"]==true;bool shown=(bool?)quest["board"]==true;
            var items=new List<DeskRows.Item>();int rank=0;
            foreach(var entry in (quest["scores"] as JArray)??new JArray())
            {
                int actor=(int)entry["actor"];rank++;string name=(string)entry["name"];if(string.IsNullOrWhiteSpace(name))name=L.T("Игрок ")+actor;
                items.Add(new DeskRows.Item{Key=actor.ToString(),Text=rank+". "+name+" — "+(int)entry["points"],Title=Titles.Of(actor,(string)entry["name"]),Tag=L.T("находок ")+(int)entry["finds"]+L.T(" · комнат ")+(int)entry["rooms"]+((bool?)entry["here"]==false?L.T(" · вышел"):""),
                    Select=ScoreLedger.Supported?()=>OpenHistory(name):(System.Action)null,Colour=rank<=3?DeskKit.Gold:(Color?)null,Buttons=new (string,UnityAction)[]{("−",()=>Do(new JObject{{"do","score"},{"actor",actor},{"delta",-1}})),("+",()=>Do(new JObject{{"do","score"},{"actor",actor},{"delta",1}})),("=",()=>{scoreActor=actor;scoreField.Set("");scoreTyped="";scoreField.Focus(true);Refresh(true);})},Selected=actor==scoreActor});
            }
            scoreRows.Empty=can?L.T("Очков пока нет — их дают комнаты и находки"):L.T("Этот сервер ещё не умеет вести очки");
            scoreRows.Set(items);DeskKit.Say(scoreCaption,L.T("ОЧКИ · ")+items.Count+L.T(" игроков · «+»/«−» — поправить вручную"));
            DeskKit.Say(huntLine,!can?L.T("не поддерживается"):running?QuestRooms.HuntKind(hunt).name+L.T(" · найдено ")+((JArray)hunt["found"]).Count+L.T(" из ")+(int)hunt["count"]+" · "+Clock((int?)hunt["remaining"]??0):L.T("не идёт"));
            DeskKit.Tint(huntLine,running?DeskKit.Gold:DeskKit.Dim);
            DeskKit.Enable(hide,can&&!running&&!PartyBusy);DeskKit.Enable(huntHint,can&&running);DeskKit.Enable(huntStop,can&&running);hideCount.Visible(can&&!running&&!PartyBusy);
            if(PartyBusy)DeskKit.Say(huntLine,L.T("Поиск недоступен во время игры"));
            DeskKit.Relabel(huntStop,Sure("huntstop",L.T("Стоп")));
            bool clear=host&&hunt!=null&&(bool?)defs["hunt"]?["clear"]==true;
            DeskKit.Enable(huntClear,clear);
            float labelWidth=W-12-(12+ScoreW+10)-16;
            if(clear&&!running)labelWidth-=84;
            huntLine.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,labelWidth);
            if(clear)
            {
                DeskKit.Relabel(huntClear,Sure("huntclear"+(uint)hunt["round"],L.T("Убрать всё")));
                kit.Place(huntClear,W-20-CabaretPauseMenu.Fit(huntClear,kit.Type)*.46f,Main+(running?41:24));
                if(!running)DeskKit.Say(huntLine,L.T("Поиск окончен: найдено ")+((JArray)hunt["found"]).Count+L.T(" из ")+(int)hunt["count"]);
            }
            bool covered=shown&&(ScreenVideo.OnScreen||((int?)NativeCabaretClient.World?["stage_roles"]?["broadcast"]??0)>0);
            DeskKit.Say(boardLine,L.T("Очки на экране сцены: ")+(!shown?L.T("нет"):covered?L.T("ждут, пока идёт видео"):L.T("показаны")));DeskKit.Tint(boardLine,covered?DeskKit.Busy:DeskKit.Ink);DeskKit.Enable(board,can);DeskKit.Relabel(board,shown?L.T("Убрать"):L.T("Показать"));
            float x=12+ScoreW+10,w=W-12-x;kit.Place(board,x+w-8-CabaretPauseMenu.Fit(board,kit.Type)*.5f,Main+68);
            RefreshMarks(teams);RefreshFun(x,w);
            DeskKit.Relabel(zero,Sure("scores",L.T("Сбросить очки")));DeskKit.Enable(zero,can);
            DeskKit.Relabel(zeroRecords,Sure("scoresrec",L.T("Очки и рекорды")));DeskKit.Show(zeroRecords,quest["records"]!=null);
            DeskKit.Relabel(zeroAlltime,Sure("alltime",L.T("Рекорды за всё время")));DeskKit.Show(zeroAlltime,quest["alltime"]!=null);
            DeskKit.Enable(scoreHistory,ScoreLedger.Supported&&scoreActor==0);kit.Place(scoreHistory,12+ScoreW-CabaretPauseMenu.Fit(scoreHistory,kit.Type)*.44f,Main+189);
            bool editing=can&&scoreActor!=0;scoreField.Area.gameObject.SetActive(editing);DeskKit.Show(setScore,editing);
            DeskKit.Enable(setScore,editing&&int.TryParse(scoreTyped,out int typedN)&&typedN>=0&&typedN<=9999);
            if(editing)DeskKit.Say(scoreCaption,L.T("ОЧКИ · задать ")+Name(scoreActor)+L.T(": введите 0–9999 и «Задать»"));
            var results=new List<DeskRows.Item>();var rooms=(JArray)defs["rooms"];
            foreach(var r in ((quest["results"] as JArray)??new JArray()).Reverse().Take(24))
                results.Add(new DeskRows.Item{Text=TeamLabel(teams,(int)r["team"])+" · "+(rooms.FirstOrDefault(x2=>(string)x2["id"]==(string)r["room"])?["title"])+" · "+OutcomeLabel(r,L.T("решено"))+" · "+Clock((int)r["seconds"])+Added(r)+LevelTag(r["level"]),
                    Colour=(string)r["outcome"]=="solved"?DeskKit.Go:(Color?)null});
            // Room records (2.25 world): the evening's best of each room, the all-time one beside it when it is another.
            if(quest["records"] is JObject records&&records.Count>0)
            {
                var ever=quest["alltime"] as JObject;
                string Line(JObject x)=>(string.IsNullOrWhiteSpace((string)x["name"])?L.T("команда ")+(int?)x["team"]:(string)x["name"])+" · "+Clock((int)x["seconds"])+LevelTag(x["level"])+((int?)x["mistakes"]==0?L.T(" · без ошибок"):"");
                foreach(var room in rooms){string id=(string)room["id"];if(!(records[id] is JObject r))continue;var all=ever?[id] as JObject;
                    results.Insert(0,new DeskRows.Item{Text=L.T("Рекорд «")+(string)room["title"]+L.Close+": "+Line(r)+(all!=null&&!JToken.DeepEquals(all,r)?L.T(" (всех времён: ")+Line(all)+")":""),Colour=DeskKit.Gold});}
            }
            resultRows.Empty=L.T("Ещё никто не играл");resultRows.Set(results);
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
            DeskKit.Enable(askOpen,EveningAsk.Supported);DeskKit.Colour(askOpen,EveningAsk.Poll!=null&&!EveningAsk.Over?DeskKit.Go:DeskKit.Gold);
            DeskKit.Enable(partyOpen,PartySupported);
            DeskKit.Colour(partyOpen,PartyBusy?DeskKit.Go:DeskKit.Gold);
            int? fight=(int?)NativeCabaretClient.World?["snow"]?["fight"];DeskKit.Say(fightLine,fight!=null?L.T("Снежки сбивают:"):L.T("Снежки: нет на сервере"));DeskKit.Tint(fightLine,fight!=null?DeskKit.Ink:DeskKit.Dim);
            for(int i=0;i<fightButtons.Count;i++){DeskKit.Show(fightButtons[i],fight!=null);DeskKit.Colour(fightButtons[i],fight==i?DeskKit.Gold:DeskKit.Ink);}
            var petard=NativeCabaretClient.Festive?["petards"];bool? off=(bool?)petard?["off"];
            DeskKit.Say(petardLine,off==null?L.T("Петарды: нет на этом сервере"):off==true?L.T("Петарды: запрещены на этот вечер"):L.T("Петарды: разрешены"));
            DeskKit.Tint(petardLine,off==null?DeskKit.Dim:off==true?Misfit:DeskKit.Ink);
            DeskKit.Show(petards,off!=null);DeskKit.Relabel(petards,off==true?L.T("Разрешить"):L.T("Запретить"));kit.Place(petards,x+w-8-CabaretPauseMenu.Fit(petards,kit.Type)*.44f,Main+207);
            bool sky=SaluteTime.Allowed;DeskKit.Show(saluteLine,SaluteTime.Known);DeskKit.Say(saluteLine,sky?L.T("Фейерверки гостей: разрешены"):L.T("Фейерверки гостей: запрещены"));DeskKit.Tint(saluteLine,sky?DeskKit.Ink:Misfit);
            DeskKit.Show(saluteSwitch,SaluteTime.Known);DeskKit.Relabel(saluteSwitch,sky?L.T("Запретить"):L.T("Разрешить"));kit.Place(saluteSwitch,x+w-8-CabaretPauseMenu.Fit(saluteSwitch,kit.Type)*.44f,Main+219);
            bool known=PostcardKind.Known,allowed=PostcardKind.Allowed;DeskKit.Show(cardLine,known);DeskKit.Say(cardLine,allowed?L.T("Открытки из лавки: разрешены"):L.T("Открытки из лавки: запрещены на этот вечер"));DeskKit.Tint(cardLine,allowed?DeskKit.Ink:Misfit);
            DeskKit.Show(cardSwitch,known);DeskKit.Relabel(cardSwitch,allowed?L.T("Запретить"):L.T("Разрешить"));kit.Place(cardSwitch,x+w-8-CabaretPauseMenu.Fit(cardSwitch,kit.Type)*.44f,Main+231);
        }
        void RefreshMarks(JObject[] teams)
        {
            var marks=Marks();var items=new List<DeskRows.Item>();int rank=0;var downs=NativeCabaretClient.World?["snow"]?["downs"] as JObject;
            if(marks!=null)foreach(var (actor,hits) in marks.Take(5))
            {
                rank++;int team=TeamOf(teams,actor);
                items.Add(new DeskRows.Item{Key=actor.ToString(),Text=rank+". "+Name(actor),Title=Titles.Of(actor),Tag=hits+(hits%10==1&&hits%100!=11?L.T(" попадание"):hits%10>=2&&hits%10<=4&&(hits%100<12||hits%100>14)?L.T(" попадания"):L.T(" попаданий"))+((int?)downs?[actor.ToString()] is int d&&d>0?L.T(" · с ног ")+d:""),Swatch=DeskKit.TeamColour(team),Colour=rank==1?DeskKit.Gold:(Color?)null});
            }
            markRows.Empty=marks==null?L.T("нет данных: этот сервер не считает попадания снежками"):L.T("пока никто ни в кого не попал");
            markRows.Set(items);
            DeskKit.Say(marksCaption,L.T("МЕТКИЙ СТРЕЛОК")+(marks!=null?L.T(" · всего попаданий ")+marks.Sum(m=>m.hits)+L.T(" · бросали ")+marks.Count+L.T(" · на табло сцены — своей страницей"):""));
        }
    }
}
