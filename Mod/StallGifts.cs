using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Events;
namespace StarlightCabaret
{
    // The host's «Лавка» gifts: the stall's four goods and six drinks, free, to everybody in the hall (staff too),
    // one team or one player. Since 2.25 a gift lands in the recipient's own stock inventory, slots 1–3 (the game's
    // keys 1–2–3): one press gives one, or as many as fit up to three; a player with no free slot is skipped and
    // counted. The world checks the role, the free slots and the press (Server/src/festive_gifts.rs).
    // DATA + COMMANDS first (any desk calls these); Page() at the end is the thin view for the 2.24 desk's 8th tab.
    internal static class StallGifts
    {
        internal enum To{All,Team,Player}
        internal static To Target=To.All;internal static int Team,Player;
        /// One press gives 1 (false) or as many as fit, up to 3 (true).
        internal static bool Fill;
        internal static int Count=>Fill?3:1;
        internal static bool Supported=>FestiveShop.GiftSlots;
        internal readonly struct Good{internal readonly int Kind,Price;internal readonly string Name;internal bool Drink=>Kind>=FestiveShop.GiftDrink&&Kind<Goods.First;internal Good(int kind,string name,int price){Kind=kind;Name=name;Price=price;}}
        /// Everything the stall gives: the four goods, then the six drinks (a cup costs one coin at the counter).
        internal static Good[] Catalog()
        {
            var prices=NativeCabaretClient.Festive?["prices"] as JArray;var list=new List<Good>();
            // (2.25 int: the stall's 5th good, firecrackers, is not giftable: the world's gift kind 4 is the first drink.)
            for(int k=0;k<FestiveShop.Names.Length&&k<FestiveShop.GiftDrink;k++)list.Add(new Good(k,FestiveShop.Names[k],prices!=null&&k<prices.Count?(int)prices[k]:0));
            for(int d=0;d<CabaretDrinks.Russian.Length&&d<6;d++)list.Add(new Good(FestiveShop.GiftDrink+d,CabaretDrinks.Russian[d],1));
            foreach(var k in Goods.OnSale)list.Add(new Good(k.Kind,k.Name,Goods.Price(k.Kind)));
            return list.ToArray();
        }
        static JArray Players=>NativeCabaretClient.World?["players"] as JArray;
        internal static string Name(int actor){string name=NativeCabaretClient.NameFor(actor);return string.IsNullOrWhiteSpace(name)?L.T("Игрок ")+actor:name;}
        internal static string People(int n)=>L.N(n,L.T("игроку|игрокам|игрокам"));
        /// A name that has quotation marks of its own does not get a second pair round them.
        internal static string Once(string said)=>said.Replace("««","«").Replace("»»","»").Replace("\"\"","\"");
        internal static int FreeSlots(int actor)=>FestiveShop.FreeSlots(NativeCabaretClient.Festive,actor);
        /// Who a press gives to right now (the world decides again when it arrives).
        internal static int[] Recipients(JObject[] teams)
        {
            var here=Players?.Select(p=>(int)p["actor"]).ToArray()??Array.Empty<int>();
            if(Target==To.All)return here;
            if(Target==To.Player)return here.Contains(Player)?new[]{Player}:Array.Empty<int>();
            var members=teams.FirstOrDefault(t=>(int)t["id"]==Team)?["members"] as JArray;
            return members==null?Array.Empty<int>():members.Select(m=>(int)m).Where(here.Contains).ToArray();
        }
        /// Whom a gift of this kind passes by (sparklers nobody: they go into the bag past the slots).
        internal static int NoRoom(int[] whom,int kind)=>FestiveShop.GiftFits(kind,0)?0:whom.Count(a=>FreeSlots(a)==0);
        /// Keeps the choice valid as teams and players come and go.
        internal static void Settle(JObject[] teams)
        {
            if(teams.Length==0&&Target==To.Team)Target=To.All;
            if(Target==To.Team&&teams.All(t=>(int)t["id"]!=Team))Team=(int)teams[0]["id"];
            if(Target==To.Player&&!(Players?.Any(p=>(int)p["actor"]==Player)??false))Target=To.All;
        }
        // «команде 2» for a team without a name, «команде «Лисы»» for a named one.
        static string TeamWord(Func<int,string> teamLabel){string t=teamLabel(Team);string w=L.T("команда ");return t.StartsWith(w)?L.T("команде ")+t.Substring(w.Length):L.T("команде «")+t+(L.Ru?L.Close:"”");}
        internal static string Whom(Func<int,string> teamLabel,int n)=>Target==To.All?L.T("всем в зале: ")+People(n):Target==To.Team?TeamWord(teamLabel)+": "+People(n):Name(Player);
        internal static string Amount=>Fill?FestiveShop.Older?L.T("сколько влезет, до 3"):L.T("по 3"):L.T("по 1");
        /// The «Точно?» line: what this press will do.
        internal static string Preview(int kind,JObject[] teams,Func<int,string> teamLabel)
        {
            var whom=Recipients(teams);int none=NoRoom(whom,kind);
            return Once(L.T("выдать «")+FestiveShop.GiftName(kind)+L.Close)+" "+Amount+" "+(Target==To.Player?L.T("игроку ")+Name(Player):Whom(teamLabel,whom.Length))+(none>0?L.T(" · нет места у ")+none:"");
        }
        internal static void Give(int kind)
        {
            var command=new JObject{{"do","gift"},{"kind",kind},{"count",Count},{"to",Target==To.All?"all":Target==To.Team?"team":"player"},{"press",UnityEngine.Random.Range(1,int.MaxValue)}};
            if(Target==To.Team)command["team"]=Team;if(Target==To.Player)command["actor"]=Player;
            NativeCabaretClient.QuestAction(new JObject{{"action","quest"},{"command",command}});
        }
        /// What the host's last gift did, for its ten seconds: «Выдано «Хлопушка»: 40 игрокам · нет места у 3».
        internal static string Summary()
        {
            var note=(NativeCabaretClient.Festive?["gifts"] as JArray)?.LastOrDefault(n=>(int)n["by"]==CabaretNetwork.Actor);
            if(note==null||(ulong)note["until"]<=NativeCabaretClient.FestiveTick)return null;
            int given=((JArray)note["given"]).Count,full=((JArray)note["full"]).Count,shortOf=(int?)note["short"]??0;
            return L.T("Выдано «")+FestiveShop.GiftName((int)note["kind"])+L.Close+((int)note["count"]>1?L.T(" (до 3)"):"")+": "+People(given)+(shortOf>0?L.T(" (у ")+shortOf+L.T(" — сколько влезло)"):"")+(full>0?L.T(" · нет места у ")+full:"");
        }
        /// The desk rebuilds its rows when this changes: slots filling, a gift's note, the choice.
        internal static string Signature(string extra)=>Target+"|"+Team+"|"+Player+"|"+Fill+"|"+extra+"|"+Supported+"|"+
            (NativeCabaretClient.Festive?["gift_slots"]?.ToString(Newtonsoft.Json.Formatting.None).GetHashCode()??0)+"|"+
            (NativeCabaretClient.Festive?["items"] as JArray)?.Count(i=>((int?)i["owner"]??0)!=0)+"|"+(NativeCabaretClient.Festive?["gifts"] as JArray)?.Count;
        internal static string Refusal(string code)
        {
            switch(code)
            {
                case "gift_too_soon":return L.T("Подарки — не чаще раза в секунду");
                case "nobody_to_gift":return L.T("Некому выдать: в команде сейчас никого нет");
                case "gift_slots_full":return L.T("Не выдано: у всех получателей заняты все 3 слота инвентаря");
                case "gift_bags_full":return L.T("Не выдано: у всех получателей сумка полна");
                case "invalid_count":return L.T("Можно выдать 1 или сколько влезет до 3");
                case "invalid_festive":return L.T("Такого в лавке нет");
                case "invalid_team":return L.T("Такой команды нет");
                default:return null;
            }
        }

        // ---- the view on the 2.24 desk's «Лавка» tab
        static bool picking;static string filter="";
        internal static string Signature()=>Signature(picking+"|"+filter);
        internal static string Page(List<(string text,(string label,UnityAction action)[] buttons)> lines,JObject[] teams,Func<int,string> teamLabel,string confirming,Action<string,string,Action> confirmed,Action refresh,Action<string,string,Action<string>> ask,ref int pinned)
        {
            var none=Array.Empty<(string,UnityAction)>();
            if(!Supported){lines.Add((L.T("Этот сервер ещё не умеет выдавать подарки в инвентарь — нужен мир 2.25"),none));return L.T("Лавка");}
            Settle(teams);if(Target==To.All&&!(Players?.Any()??false))picking=false;
            var whom=Recipients(teams);int full=NoRoom(whom,0);
            var targets=new List<(string,UnityAction)>{(L.T("Всем"),()=>{Target=To.All;picking=false;refresh();})};
            if(teams.Length>0)targets.Add((Target==To.Team?L.T("Другой команде"):L.T("Команде"),()=>{if(Target==To.Team){var ids=teams.Select(t=>(int)t["id"]).OrderBy(x=>x).ToArray();Team=ids[(Array.IndexOf(ids,Team)+1)%ids.Length];}else{Target=To.Team;Team=Team==0?(int)teams[0]["id"]:Team;}picking=false;refresh();}));
            targets.Add((picking?L.T("Отмена"):L.T("Игроку…"),()=>{picking=!picking;refresh();}));
            lines.Add((L.T("Кому: ")+(picking?L.T("выберите игрока в списке"):Whom(teamLabel,whom.Length))+(full>0&&!picking?L.T(" · нет места у ")+full:""),targets.ToArray()));
            lines.Add((L.T("Сколько: ")+Amount+(FestiveShop.Older?L.T(" · подарок ложится в свободный слот инвентаря (1–3); у кого все 3 заняты — пропуск"):L.T(" · подарок ложится в инвентарь к каждому")),
                new (string,UnityAction)[]{("×1",()=>{Fill=false;refresh();}),(FestiveShop.Older?L.T("До 3"):"×3",()=>{Fill=true;refresh();})}));
            pinned=2;
            if(picking)
            {
                // The same search and order as the Players tab: staff first, then by name.
                lines.Add((filter.Length>0?L.T("Поиск: «")+filter+L.Close:L.T("Найти игрока по имени"),filter.Length>0?new (string,UnityAction)[]{(L.T("Найти…"),()=>ask(L.T("Найти игрока"),filter,s=>{filter=s;refresh();})),(L.T("Сбросить"),()=>{filter="";refresh();})}:new (string,UnityAction)[]{(L.T("Найти…"),()=>ask(L.T("Найти игрока"),filter,s=>{filter=s;refresh();}))}));pinned=3;
                int Rank(JToken p){string k=(string)p["role"]?["kind"]??"guest";return k=="host"?0:k=="operator"?1:k=="dj"?2:k=="jury"?3:k=="bartender"?4:5;}
                var shown=(Players?.Cast<JObject>()??Enumerable.Empty<JObject>()).Where(p=>filter.Length==0||Name((int)p["actor"]).IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0)
                    .OrderBy(Rank).ThenBy(p=>Name((int)p["actor"]),StringComparer.CurrentCultureIgnoreCase).ToArray();
                if(shown.Length==0)lines.Add((L.T("  Никого с таким именем"),none));
                foreach(var p in shown){int actor=(int)p["actor"];lines.Add((Name(actor)+(FestiveShop.Older?L.T(" · свободно слотов: ")+FreeSlots(actor)+L.T(" из 3"):""),new (string,UnityAction)[]{(L.T("Выбрать"),()=>{Target=To.Player;Player=actor;picking=false;refresh();})}));}
                return L.T("Лавка · кому подарить");
            }
            string verb=Target==To.All?L.T("Выдать всем"):Target==To.Team?L.T("Выдать команде"):L.T("Выдать игроку");
            foreach(var g in Catalog())
            {
                int kind=g.Kind;string key="gift"+kind+"|"+Target+"|"+Team+"|"+Player+"|"+Fill;
                lines.Add(((g.Drink?L.T("Напиток: "):"")+g.Name+L.T(" · в лавке ")+g.Price+L.T(" мон."),new (string,UnityAction)[]{(confirming==key?L.T("Точно?"):verb,()=>confirmed(key,Preview(kind,teams,teamLabel),()=>Give(kind)))}));
            }
            return L.T("Лавка · подарки");
        }
    }
}
