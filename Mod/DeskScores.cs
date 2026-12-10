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
        DeskRows scoreRows,resultRows;TextMeshProUGUI scoreCaption,huntLine,boardLine;DeskFader hideCount;MenuButton hide,huntHint,huntStop,board,zero;int hideN=3;
        const float ScoreW=400;
        void BuildScores(RectTransform root)
        {
            scoreCaption=kit.Text("Score caption",root,14,Main+7,ScoreW,11,10.5f,DeskKit.Dim);
            scoreRows=new DeskRows(kit,root,"Scores",12,Main+16,ScoreW,13,19,11,.5f,130){Empty="Очков пока нет",Changed=Wire};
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
            resultRows=new DeskRows(kit,root,"Results",x+4,Main+101,w-8,8,16,10.5f);
            DeskKit.Box("Danger",root,x+6,Foot-40,w-12,28,new Color(1f,.35f,.3f,.08f));
            zero=kit.Button(root,"Обнулить очки",()=>Confirmed("scores","обнулить очки всех игроков",()=>Do(new JObject{{"do","scores_reset"}})),.5f);kit.Place(zero,x+14,Foot-26);
        }
        void FrameScores(){scoreRows.Frame();resultRows.Frame();hideCount.Frame();}
        void RefreshScores(bool force)
        {
            var quest=NativeCabaretClient.Quest;var defs=NativeCabaretClient.QuestDefs;if(quest==null||defs==null)return;var teams=Teams;
            bool can=defs["hunt"]!=null;var hunt=quest["hunt"] as JObject;bool running=hunt!=null&&(bool?)hunt["running"]==true;bool shown=(bool?)quest["board"]==true;
            var items=new List<DeskRows.Item>();int rank=0;
            foreach(var entry in (quest["scores"] as JArray)??new JArray())
            {
                int actor=(int)entry["actor"];rank++;string name=(string)entry["name"];if(string.IsNullOrWhiteSpace(name))name="Игрок "+actor;
                items.Add(new DeskRows.Item{Key=actor.ToString(),Text=rank+". "+name+" — "+(int)entry["points"],Tag="находок "+(int)entry["finds"]+" · комнат "+(int)entry["rooms"]+((bool?)entry["here"]==false?" · вышел":""),
                    Colour=rank<=3?DeskKit.Gold:(Color?)null,Buttons=new (string,UnityAction)[]{("−",()=>Do(new JObject{{"do","score"},{"actor",actor},{"delta",-1}})),("+",()=>Do(new JObject{{"do","score"},{"actor",actor},{"delta",1}}))}});
            }
            scoreRows.Empty=can?"Очков пока нет — их дают комнаты и находки":"Этот сервер ещё не умеет вести очки";
            scoreRows.Set(items);DeskKit.Say(scoreCaption,"ОЧКИ · "+items.Count+" игроков · «+»/«−» — поправить вручную");
            DeskKit.Say(huntLine,!can?"не поддерживается":running?QuestRooms.HuntKind(hunt).name+" · найдено "+((JArray)hunt["found"]).Count+" из "+(int)hunt["count"]+" · "+Clock((int?)hunt["remaining"]??0):"не идёт");
            DeskKit.Tint(huntLine,running?DeskKit.Gold:DeskKit.Dim);
            DeskKit.Enable(hide,can&&!running);DeskKit.Enable(huntHint,can&&running);DeskKit.Enable(huntStop,can&&running);hideCount.Visible(can&&!running);
            DeskKit.Relabel(huntStop,Sure("huntstop","Стоп"));
            DeskKit.Say(boardLine,"Очки на экране сцены: "+(shown?"показаны":"нет"));DeskKit.Enable(board,can);DeskKit.Relabel(board,shown?"Убрать":"Показать");
            float x=12+ScoreW+10,w=W-12-x;kit.Place(board,x+w-8-CabaretPauseMenu.Fit(board,kit.Type)*.5f,Main+68);
            DeskKit.Relabel(zero,Sure("scores","Обнулить очки"));DeskKit.Enable(zero,can);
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

        // ======== «Лавка» (the gift feature of 2.25, server «stall_gifts»): the stall's goods given free
        static bool ShopSupported=>NativeCabaretClient.Implements("stall_gifts");
        enum GiftTo{All,Team,Player}
        static GiftTo giftTo=GiftTo.All;static int giftTeam,giftCount=1;
        TextMeshProUGUI shopWhom,shopNote;readonly List<(MenuButton give,TextMeshProUGUI name,TextMeshProUGUI price,int kind)> goods=new List<(MenuButton,TextMeshProUGUI,TextMeshProUGUI,int)>();
        readonly MenuButton[] counts=new MenuButton[3];MenuButton toAll,toTeam,toPlayer;
        static readonly int[] Counts={1,3,5};
        void BuildShop(RectTransform root)
        {
            kit.Text("Shop caption",root,14,Main+7,400,10,9,DeskKit.Dim).text="ПОДАРКИ ИЗ ЛАВКИ — БЕСПЛАТНО, В СУМКУ (до 6 вещей)";
            float cw=(W-24-3*8)/4;
            for(int k=0;k<FestiveShop.Names.Length&&k<4;k++)
            {
                int kind=k;var card=DeskKit.Node("Quest row",root,12+k*(cw+8),Main+18,cw,90);DeskKit.Box("Card",card,0,0,cw,90,DeskKit.Panel);
                var name=kit.Text("Title",card,10,16,cw-20,14,13,DeskKit.Ink);name.text=FestiveShop.Names[k];
                var price=kit.Text("Price",card,10,34,cw-20,10,9.5f,DeskKit.Dim);
                var give=kit.Button(card,"Выдать",()=>{},.55f);kit.Place(give,10,72);
                goods.Add((give,name,price,kind));
            }
            kit.Text("Whom caption",root,14,Main+124,60,10,9,DeskKit.Dim).text="КОМУ";
            toAll=kit.Button(root,"Всем",()=>{giftTo=GiftTo.All;Refresh(true);},.5f);toTeam=kit.Button(root,"Команде",()=>{giftTo=GiftTo.Team;var ids=Teams.Select(t=>(int)t["id"]).OrderBy(i=>i).ToArray();if(ids.Length>0)giftTeam=ids[(Array.IndexOf(ids,giftTeam)+1)%ids.Length];Refresh(true);},.5f);
            toPlayer=kit.Button(root,"Игроку",()=>{giftTo=GiftTo.Player;Refresh(true);},.5f);
            float x=70;x+=kit.Place(toAll,x,Main+124)+16;x+=kit.Place(toTeam,x,Main+124)+16;kit.Place(toPlayer,x,Main+124);
            shopWhom=kit.Text("Whom",root,14,Main+142,W-28,11,11,DeskKit.Ink);
            kit.Text("Count caption",root,14,Main+164,60,10,9,DeskKit.Dim).text="ПО";
            x=70;for(int i=0;i<3;i++){int n=Counts[i];counts[i]=kit.Button(root,n+" шт.",()=>{giftCount=n;Refresh(true);},.5f);x+=kit.Place(counts[i],x,Main+164)+16;}
            shopNote=kit.Text("Gift note",root,14,Main+190,W-28,11,10,DeskKit.Go);
            kit.Text("Shop hint",root,14,Main+210,W-28,10,9,DeskKit.Dim).text="Игрока выбирают в «Людях». Напитки — только с прилавка: чашки настоящие.";
        }
        void FrameShop(){}
        int[] GiftRecipients()
        {
            var here=Players.Select(p=>(int)p["actor"]).ToArray();
            if(giftTo==GiftTo.All)return here;if(giftTo==GiftTo.Player)return here.Contains(picked)?new[]{picked}:new int[0];
            var members=Teams.FirstOrDefault(t=>(int)t["id"]==giftTeam)?["members"] as JArray;return members==null?new int[0]:members.Select(m=>(int)m).Where(here.Contains).ToArray();
        }
        void RefreshShop(bool force)
        {
            var festive=NativeCabaretClient.Festive;var prices=festive?["prices"] as JArray;var teams=Teams;
            if(teams.Length==0&&giftTo==GiftTo.Team)giftTo=GiftTo.All;if(giftTo==GiftTo.Team&&teams.All(t=>(int)t["id"]!=giftTeam))giftTeam=(int)teams[0]["id"];
            var whom=GiftRecipients();
            string to=giftTo==GiftTo.All?"всем в зале: "+whom.Length+" чел.":giftTo==GiftTo.Team?TeamLabel(teams,giftTeam)+": "+whom.Length+" чел.":picked!=0?Name(picked):"никто не выбран — выберите в «Людях»";
            DeskKit.Say(shopWhom,to);
            DeskKit.Colour(toAll,giftTo==GiftTo.All?DeskKit.Gold:DeskKit.Ink);DeskKit.Colour(toTeam,giftTo==GiftTo.Team?DeskKit.Gold:DeskKit.Ink);DeskKit.Colour(toPlayer,giftTo==GiftTo.Player?DeskKit.Gold:DeskKit.Ink);
            DeskKit.Enable(toTeam,teams.Length>0);DeskKit.Relabel(toTeam,giftTo==GiftTo.Team&&teams.Length>1?"Другой команде":"Команде");
            for(int i=0;i<3;i++)DeskKit.Colour(counts[i],Counts[i]==giftCount?DeskKit.Gold:DeskKit.Ink);
            foreach(var g in goods)
            {
                DeskKit.Say(g.price,prices!=null&&g.kind<prices.Count?"в лавке "+(int)prices[g.kind]+" мон.":"");
                string key="gift"+g.kind+"|"+giftTo+"|"+giftTeam+"|"+picked+"|"+giftCount;int kind=g.kind;
                DeskKit.Relabel(g.give,Sure(key,"Выдать"));DeskKit.Enable(g.give,whom.Length>0);
                DeskKit.Rebind(g.give,()=>Confirmed(key,"выдать «"+FestiveShop.Names[kind]+"» ×"+giftCount+" — "+to,()=>Give(kind)));
            }
            var note=(festive?["gifts"] as JArray)?.LastOrDefault(n=>(int)n["by"]==CabaretNetwork.Actor);
            if(note!=null&&(ulong)note["until"]>NativeCabaretClient.FestiveTick)
            {
                int kind=(int)note["kind"];string name=kind>=0&&kind<FestiveShop.Names.Length?FestiveShop.Names[kind]:"подарок";int full=((JArray)note["full"]).Count;
                DeskKit.Say(shopNote,"Выдано «"+name+"» по "+(int)note["count"]+" шт.: "+((JArray)note["given"]).Count+" чел."+(full>0?" · сумка полна у "+full:""));
            }
            else DeskKit.Say(shopNote,"");
        }
        void Give(int kind)
        {
            var command=new JObject{{"do","gift"},{"kind",kind},{"count",giftCount},{"to",giftTo==GiftTo.All?"all":giftTo==GiftTo.Team?"team":"player"},{"press",UnityEngine.Random.Range(1,int.MaxValue)}};
            if(giftTo==GiftTo.Team)command["team"]=giftTeam;if(giftTo==GiftTo.Player)command["actor"]=picked;
            Do(command);
        }
        static string ShopRefusal(string code)
        {
            switch(code)
            {
                case "gift_too_soon":return "Подарки — не чаще раза в секунду";
                case "nobody_to_gift":return "Некому выдать: в команде сейчас никого нет";
                case "gift_bags_full":return "Не выдано: у всех получателей сумка полна (6 из 6)";
                case "invalid_count":return "Можно выдать от 1 до 5 штук";
                case "invalid_festive":return "Такого товара в лавке нет";
                case "invalid_team":return "Такой команды нет";
                default:return null;
            }
        }
    }
}
