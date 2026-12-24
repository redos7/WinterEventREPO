using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace StarlightCabaret
{
    /// (2.31, owner: «история любых начислений баллов игроков и откуда они») The world's score ledger as this client
    /// knows it. The snapshot's `ledger` = {seq, first, tail: the newest lines, page: older lines somebody asked for};
    /// a line is [seq, at (unix s), tick, actor, name, team, delta, total, kind, detail, by, solved]. Lines are kept by
    /// seq, so a tail or page told again changes nothing; only a new `ledger` object (a patch sets the key anew) is
    /// read. Older lines come a page at a time: `{"do":"ledger","before":seq,"name":...}` (the host anybody's, a guest
    /// only their own — the world enforces it). A world without it has no `ledger`: everything here stays hidden.
    internal static class ScoreLedger
    {
        internal struct Line{internal long Seq,At,Tick;internal int Actor,Team,Delta,Total,Solved;internal string Name,Kind,Detail,By;}
        const int Cap=5000;
        static readonly SortedDictionary<long,Line> lines=new SortedDictionary<long,Line>();
        static JToken seen;static string room;
        /// What each filter (a name, or "" for everybody) still has to fetch: the oldest seq asked before, and whether
        /// the world said there is more.
        static readonly Dictionary<string,(long before,bool more,float at)> asked=new Dictionary<string,(long,bool,float)>();
        internal static bool Supported=>NativeCabaretClient.World?["ledger"] is JObject;
        internal static long Seq,First;internal static int Version;
        internal static void Pull()
        {
            var world=NativeCabaretClient.World;if(!(world?["ledger"] is JObject l)){if(world==null&&lines.Count>0){lines.Clear();asked.Clear();room=null;Version++;}return;}
            if(ReferenceEquals(l,seen))return;seen=l;
            string here=(string)world["room"]??"";long seq=(long?)l["seq"]??0;
            // Another server or room, or a world that starts its count again: forget what was known.
            if(here!=room||(lines.Count>0&&lines.Keys.Last()>seq)){lines.Clear();asked.Clear();room=here;}
            Seq=seq;First=(long?)l["first"]??0;
            Take(l["tail"] as JArray);
            if(l["page"] is JObject page&&(int?)page["for"]==Karaoke.Me)
            {
                var rows=page["rows"] as JArray;string name=(string)page["name"]??"";long low=rows!=null&&rows.Count>0?rows.Min(r=>(long?)r[0]??0):(long?)page["before"]??0;
                Take(rows);asked[name]=(low,(bool?)page["more"]==true,Time.unscaledTime);
            }
            while(lines.Count>Cap)lines.Remove(lines.Keys.First());
            Version++;
        }
        static void Take(JArray rows)
        {
            if(rows==null)return;
            foreach(var t in rows.OfType<JArray>())
            {
                if(t.Count<11)continue;
                var line=new Line{Seq=(long?)t[0]??0,At=(long?)t[1]??0,Tick=(long?)t[2]??0,Actor=(int?)t[3]??0,Name=(string)t[4]??"",Team=(int?)t[5]??0,Delta=(int?)t[6]??0,Total=(int?)t[7]??0,
                    Kind=(string)t[8]??"",Detail=(string)t[9]??"",By=(string)t[10]??"",Solved=t.Count>11?(int?)t[11]??0:0};
                if(line.Seq>0)lines[line.Seq]=line;
            }
        }
        /// Newest first.
        internal static IEnumerable<Line> Newest(Func<Line,bool> where)=>lines.Values.Reverse().Where(where);
        /// Whether older lines of this filter may still be fetched (nothing asked yet: the world keeps older ones than ours).
        internal static bool MoreOf(string name)
        {
            if(asked.TryGetValue(name??"",out var a))return a.more;
            long oldest=lines.Count>0?lines.Keys.First():long.MaxValue;return First>0&&oldest>First;
        }
        internal static bool Waiting(string name)=>asked.TryGetValue(name??"",out var a)&&a.at<0&&Time.unscaledTime+a.at<3f;
        /// Ask for the page before the oldest line of this filter known here.
        internal static void Older(string name)
        {
            name=name??"";if(!Supported)return;
            long before=asked.TryGetValue(name,out var a)?a.before:0;
            var known=lines.Values.Where(l=>name.Length==0||l.Name==name).Select(l=>l.Seq).DefaultIfEmpty(0).Min();
            if(known>0&&(before==0||known<before))before=known;
            asked[name]=(before,true,-Time.unscaledTime);
            NativeCabaretClient.QuestAction(new JObject{{"action","quest"},{"command",new JObject{{"do","ledger"},{"before",before},{"name",name}}}});
        }
        /// The source's mark: a colour for each kind (the rows' swatch).
        internal static Color KindColour(string kind)=>kind=="quest"?new Color(.45f,.78f,1f):kind=="hunt"?new Color(.55f,.9f,.55f):kind=="party"?new Color(.42f,.92f,.88f):kind=="karaoke"?new Color(.95f,.55f,.9f):kind=="host"||kind=="title"?DeskKit.Gold:kind=="coins"?new Color(1f,.72f,.25f):kind=="reset"?new Color(1f,.42f,.36f):new Color(.62f,.64f,.68f);
        internal static readonly string[] Kinds={"quest","hunt","party","karaoke","host","reset"};
        internal static string When(long at){if(at<=0)return "--:--";try{return DateTimeOffset.FromUnixTimeSeconds(at).ToLocalTime().ToString("HH:mm:ss");}catch{return "--:--";}}
        internal static string Delta(int d)=>(d>0?"+":d<0?"−":"±")+Math.Abs(d);
        /// A line's change and what it made: points, or (2.34, kind "coins") coins of the wallet.
        internal static bool IsCoins(Line l)=>l.Kind=="coins";
        /// A title given or taken (player_titles.rs): no points in it.
        internal static bool IsTitle(Line l)=>l.Kind=="title";
        static string TitleSaid(string detail){int at=detail.LastIndexOf(" #",StringComparison.Ordinal);return at>0&&at==detail.Length-3&&char.IsDigit(detail[at+2])?detail.Substring(0,at):detail;}
        internal static string Change(Line l)=>IsTitle(l)?"":IsCoins(l)?Delta(l.Delta)+L.T(" мон."):Delta(l.Delta);
        internal static string Made(Line l)=>IsCoins(l)?MapCoins.Count(l.Total):l.Total.ToString();
        internal static Color DeltaColour(int d)=>d>0?DeskKit.Go:d<0?new Color(1f,.48f,.42f):DeskKit.Ink;
        /// Where it came from, in words: «Комната «Сейф» · Ёлки», «Ведущий Анна: +5», «Караоке «Song» · голосов 7».
        internal static string Source(Line l)
        {
            switch(l.Kind)
            {
                case "quest":return L.T("Комната «")+l.Detail+L.Close+(l.By.Length>0?" · "+l.By:"");
                case "hunt":return L.T("Находка на усадьбе");
                case "party":return PartyGame.Title(l.Detail);
                case "karaoke":return L.T("Караоке «")+l.Detail+L.Close+(l.By.Length>0&&l.By!="0"?L.T(" · голосов ")+l.By:"");
                case "host":return L.T("Ведущий ")+l.By+": "+(l.Detail.StartsWith("=")?L.T("задал ")+l.Detail.Substring(1):l.Detail.Replace("-","−"));
                case "reset":return (l.Detail=="room_reset"?L.T("Сброс мира"):l.Detail=="scores_records"?L.T("Сброс очков и рекордов"):L.T("Сброс очков"))+(l.By.Length>0&&l.Detail!="room_reset"?" · "+l.By:"");
                case "restore":return L.T("Очки из сохранения вечера");
                // (2.34) The wallet by the host's hand (host_coins.rs): delta and total are coins, not points.
                case "coins":return L.T("Ведущий ")+l.By+": "+(l.Delta>0?L.T("монеты "):L.T("забрал монеты "))+Delta(l.Delta)+(l.Detail.EndsWith(" all")?L.T(" · всем"):"");
                case "title":return L.T("Ведущий ")+l.By+": "+(l.Detail.Length>0?L.T("титул «")+TitleSaid(l.Detail)+L.Close:L.T("снял титул"));
                default:return l.Kind+" "+l.Detail;
            }
        }
    }
}
