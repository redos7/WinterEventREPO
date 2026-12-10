using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Events;
namespace StarlightCabaret
{
    // The host desk's «Лавка» tab: the stall's festive goods given free to everybody in the hall, one team or one
    // player. The world puts a gift in the same carried bag a purchase without the shelf fills (six units, keys 6–9);
    // drinks are real cups on the counter and are not given. The server checks the role, the bag room and the press.
    internal static class StallGifts
    {
        enum To{All,Team,Player}
        static To to=To.All;static int team,player,count=1;static bool picking;static string filter="";
        static readonly int[] Counts={1,3,5};
        internal static bool Supported=>NativeCabaretClient.Implements("stall_gifts");
        static JArray Players=>NativeCabaretClient.World?["players"] as JArray;
        static string Name(int actor){string name=NativeCabaretClient.NameFor(actor);return string.IsNullOrWhiteSpace(name)?"Игрок "+actor:name;}
        static int Bag(JObject festive,int actor)=>(festive?["bags"] as JArray)?.FirstOrDefault(b=>(int)b["actor"]==actor)?["counts"] is JArray a?a.Sum(x=>(int)x):0;
        static string People(int n)=>n+" "+(n%10==1&&n%100!=11?"игроку":"игрокам");
        static string Units(int n)=>n+" шт.";
        // Who a press gives to right now (the world decides again when it arrives).
        static int[] Recipients(JObject[] teams)
        {
            var here=Players?.Select(p=>(int)p["actor"]).ToArray()??Array.Empty<int>();
            if(to==To.All)return here;
            if(to==To.Player)return here.Contains(player)?new[]{player}:Array.Empty<int>();
            var members=teams.FirstOrDefault(t=>(int)t["id"]==team)?["members"] as JArray;
            return members==null?Array.Empty<int>():members.Select(m=>(int)m).Where(here.Contains).ToArray();
        }
        // «команде 2» for a team without a name, «команде «Лисы»» for a named one.
        static string TeamWord(Func<int,string> teamLabel){string t=teamLabel(team);return t.StartsWith("команда ")?"команде "+t.Substring(8):"команде «"+t+"»";}
        static string Whom(JObject[] teams,Func<int,string> teamLabel,int n)=>to==To.All?"всем в зале: "+People(n):to==To.Team?TeamWord(teamLabel)+": "+People(n):Name(player);
        internal static string Page(List<(string text,(string label,UnityAction action)[] buttons)> lines,JObject[] teams,Func<int,string> teamLabel,string confirming,Action<string,string,Action> confirmed,Action refresh,Action<string,string,Action<string>> ask,ref int pinned)
        {
            var none=Array.Empty<(string,UnityAction)>();
            if(!Supported){lines.Add(("Этот сервер ещё не умеет выдавать подарки из лавки — нужен мир 2.25",none));return "Лавка";}
            var festive=NativeCabaretClient.Festive;
            if(teams.Length==0&&to==To.Team)to=To.All;
            if(to==To.Team&&teams.All(t=>(int)t["id"]!=team))team=(int)teams[0]["id"];
            if(to==To.Player&&!(Players?.Any(p=>(int)p["actor"]==player)??false)){to=To.All;picking=false;}
            var whom=Recipients(teams);int full=whom.Count(a=>Bag(festive,a)>=6),room=whom.Length-full;
            // Who: everybody, a team (pressed again: the next team), or one player picked from the list below.
            var targets=new List<(string,UnityAction)>{("Всем",()=>{to=To.All;picking=false;refresh();})};
            if(teams.Length>0)targets.Add((to==To.Team?"Другой команде":"Команде",()=>{if(to==To.Team){var ids=teams.Select(t=>(int)t["id"]).OrderBy(x=>x).ToArray();team=ids[(Array.IndexOf(ids,team)+1)%ids.Length];}else{to=To.Team;team=team==0?(int)teams[0]["id"]:team;}picking=false;refresh();}));
            targets.Add((picking?"Отмена":"Игроку…",()=>{picking=!picking;refresh();}));
            lines.Add(("Кому: "+(picking?"выберите игрока в списке":Whom(teams,teamLabel,whom.Length))+(full>0&&!picking?" · сумка полна у "+full:""),targets.ToArray()));
            int at=Array.IndexOf(Counts,count);if(at<0){at=0;count=1;}
            lines.Add(("Каждому по "+Units(count)+" · в сумке до 6 вещей; не влезет — получат сколько влезет",new (string,UnityAction)[]{("−",()=>{count=Counts[Mathf.Max(0,Array.IndexOf(Counts,count)-1)];refresh();}),("+",()=>{count=Counts[Mathf.Min(Counts.Length-1,Array.IndexOf(Counts,count)+1)];refresh();})}));
            pinned=2;
            if(picking)
            {
                // The same search and order as the Players tab: staff first, then by name.
                lines.Add((filter.Length>0?"Поиск: «"+filter+"»":"Найти игрока по имени",filter.Length>0?new (string,UnityAction)[]{("Найти…",()=>ask("Найти игрока",filter,s=>{filter=s;refresh();})),("Сбросить",()=>{filter="";refresh();})}:new (string,UnityAction)[]{("Найти…",()=>ask("Найти игрока",filter,s=>{filter=s;refresh();}))}));pinned=3;
                int Rank(JToken p){string k=(string)p["role"]?["kind"]??"guest";return k=="host"?0:k=="operator"?1:k=="dj"?2:3;}
                var shown=(Players?.Cast<JObject>()??Enumerable.Empty<JObject>()).Where(p=>filter.Length==0||Name((int)p["actor"]).IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0)
                    .OrderBy(Rank).ThenBy(p=>Name((int)p["actor"]),StringComparer.CurrentCultureIgnoreCase).ToArray();
                if(shown.Length==0)lines.Add(("  Никого с таким именем",none));
                foreach(var p in shown){int actor=(int)p["actor"];int bag=Bag(festive,actor);lines.Add((Name(actor)+" · в сумке "+bag+" из 6",new (string,UnityAction)[]{("Выбрать",()=>{to=To.Player;player=actor;picking=false;refresh();})}));}
                return "Лавка · кому подарить";
            }
            var prices=festive?["prices"] as JArray;int kinds=Mathf.Min(FestiveShop.Names.Length,prices?.Count??0);
            string verb=to==To.All?"Выдать всем":to==To.Team?"Выдать команде":"Выдать игроку";
            for(int k=0;k<kinds;k++)
            {
                int kind=k;string name=FestiveShop.Names[k];string key="gift"+k+"|"+to+"|"+team+"|"+player+"|"+count;
                string what="выдать «"+name+"» ×"+count+" "+(to==To.All?"всем: "+whom.Length+" чел.":to==To.Team?TeamWord(teamLabel)+": "+whom.Length+" чел.":"игроку "+Name(player))+(full>0?" · у "+full+" сумка полна":"");
                lines.Add((name+" · в лавке "+(int)prices[k]+" мон. · клавиша "+(k+6),new (string,UnityAction)[]{(confirming==key?"Точно?":verb,()=>confirmed(key,what,()=>Give(kind)))}));
            }
            lines.Add(("Напитки — только с прилавка: чашки настоящие, на весь зал их не хватит",none));
            return "Лавка · подарки";
        }
        static void Give(int kind)
        {
            var command=new JObject{{"do","gift"},{"kind",kind},{"count",count},{"to",to==To.All?"all":to==To.Team?"team":"player"},{"press",UnityEngine.Random.Range(1,int.MaxValue)}};
            if(to==To.Team)command["team"]=team;if(to==To.Player)command["actor"]=player;
            NativeCabaretClient.QuestAction(new JObject{{"action","quest"},{"command",command}});
        }
        // What the host's last gift did, under the list for its ten seconds.
        internal static string Summary()
        {
            var note=(NativeCabaretClient.Festive?["gifts"] as JArray)?.LastOrDefault(n=>(int)n["by"]==CabaretNetwork.Actor);
            if(note==null||(ulong)note["until"]<=NativeCabaretClient.FestiveTick)return null;
            int kind=(int)note["kind"];string name=kind>=0&&kind<FestiveShop.Names.Length?FestiveShop.Names[kind]:"подарок";
            int given=((JArray)note["given"]).Count,full=((JArray)note["full"]).Count,shortOf=(int?)note["short"]??0;
            return "Выдано «"+name+"» по "+Units((int)note["count"])+": "+People(given)+(shortOf>0?" (у "+shortOf+" — сколько влезло)":"")+(full>0?" · сумка полна у "+full:"");
        }
        // The desk rebuilds its rows when this changes: bags filling, a gift's note, the search, the choice.
        internal static string Signature=>to+"|"+team+"|"+player+"|"+count+"|"+picking+"|"+filter+"|"+Supported+"|"+(NativeCabaretClient.Festive?["bags"]?.ToString(Newtonsoft.Json.Formatting.None).GetHashCode()??0)+"|"+(NativeCabaretClient.Festive?["gifts"] as JArray)?.Count;
        internal static string Refusal(string code)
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
