using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace StarlightCabaret
{
    /// (2.30) What the players' list shows for each player, the own ping report and the words for a kick (owner, 17 Dec:
    /// «счёт всегда отображается для всех в списках игроков … добавь туда пинг и кнопка кика для ведущего»).
    /// Everything here is read from the world's state; a world without "ping"/"kick" (implemented) gets «—» and no reason.
    internal static class PlayerList
    {
        // ---- ping: the own Photon round trip (client <-> adapter, the transport's smoothed RTT of reliable commands),
        // reported every 3 s to a world that publishes it (`implemented` "ping"); the world smooths and rate-limits again.
        internal const float PingEvery=3f;internal const int PingGood=80,PingFair=150;
        static float nextPing;
        internal static void Tick(int roundTrip)
        {
            Watch(StageRoles.Player(CabaretNetwork.Actor));
            if(!NativeCabaretClient.Active||!NativeCabaretClient.Implements("ping")||roundTrip<=0||Time.unscaledTime<nextPing)return;
            var mine=StageRoles.Mine;if(mine==null||(bool?)mine["removed"]==true)return;
            nextPing=Time.unscaledTime+PingEvery;
            var command=new JObject{{"do","ping"},{"ms",roundTrip}};
            if(NativeCabaretClient.Implements("packet_loss") && PacketLoss.Permille is int loss)command["loss"]=loss;
            if(NativeCabaretClient.World?["mod"]!=null)command["mod"]=ModVersion.Own;
            NativeCabaretClient.AnyAction(new JObject{{"action","quest"},{"command",command}});
        }
        internal static int? Ping(JObject row)=>NativeCabaretClient.Implements("ping")&&row?["ping"] is JValue v&&v.Type==JTokenType.Integer?(int?)(int)v:null;
        internal static string PingText(JObject row)
        {
            if(!NativeCabaretClient.Implements("ping"))return "—";var ms=Ping(row);return ms==null?"…":ms+L.T(" мс");
        }
        internal static Color PingColour(JObject row)
        {
            var ms=Ping(row);return ms==null?DeskKit.Free:ms<PingGood?DeskKit.Go:ms<PingFair?DeskKit.Busy:DeskKit.Late;
        }
        internal static int? Loss(JObject row) => NativeCabaretClient.Implements("packet_loss") &&
            row?["loss"]?.Type==JTokenType.Integer && (int)row["loss"] is >=0 and <=1000 ? (int?)row["loss"] : null;
        internal static string LossText(int? loss) => loss.HasValue ? (loss.Value*.1f).ToString("0.#")+"%" : "—";
        internal static Color LossColour(int? loss) => !loss.HasValue ? DeskKit.Free :
            loss<10 ? DeskKit.Go : loss<50 ? DeskKit.Busy : DeskKit.Late;
        // ---- the score: the world's quest scores by actor (guests always have a line; staff only once they earned something).
        internal static int? Points(int actor)
        {
            var scores=NativeCabaretClient.Quest?["scores"] as JArray;if(scores==null)return null;
            foreach(var e in scores)if((int?)e["actor"]==actor)return (int?)e["points"]??0;
            return null;
        }
        internal static string Role(JObject row)=>(string)row?["role"]?["kind"]??"guest";
        /// Plays the evening's rooms and games (the world's StageRole::plays): the jury and the bartender do, the rest of the staff does not.
        internal static bool Plays(string kind)=>kind is "guest" or "jury" or "bartender";
        internal static Color RoleColour(string kind) => kind switch
        {
            "host" => DeskKit.Gold,
            "dj" => new Color(.4f,.88f,.82f),
            "operator" => new Color(.57f,.76f,1),
            "jury" => new Color(.80f,.68f,1),
            "bartender" => new Color(1,.62f,.36f),
            _ => DeskKit.Dim
        };
        internal static string DisplayName(int actor, string name)
        {
            var text = new System.Text.StringBuilder();
            foreach (char c in name ?? "")
            {
                if (char.IsControl(c) || (c >= '\u202a' && c <= '\u202e') || (c >= '\u2066' && c <= '\u2069')) continue;
                text.Append(c);
                if (text.Length >= 64 && !char.IsHighSurrogate(c)) break;
            }
            string display = text.ToString().Trim();
            return display.Length == 0 ? "#" + actor : display;
        }
        internal static int Rank(string kind)=>kind=="host"?0:kind=="dj"?1:kind=="operator"?2:kind=="jury"?3:kind=="bartender"?4:5;
        internal static JObject[] Teams=>(NativeCabaretClient.Quest?["teams"] as JArray)?.Cast<JObject>().ToArray()??new JObject[0];
        internal static int TeamOf(JObject[] teams,int actor){foreach(var t in teams)if(((t["members"] as JArray)??new JArray()).Any(m=>(int)m==actor))return (int)t["id"];return 0;}
        internal static string TeamLabel(JObject[] teams,int id){string name=(string)teams.FirstOrDefault(t=>(int)t["id"]==id)?["name"];return string.IsNullOrEmpty(name)?L.T("команда ")+id:name;}
        static string RoomTitle(JToken wing){if(Prison.Title(wing) is string mine)return mine;var rooms=NativeCabaretClient.QuestDefs?["rooms"] as JArray;return rooms!=null&&wing!=null&&wing.Type==JTokenType.Integer&&(int)wing>=0&&(int)wing<rooms.Count?(string)rooms[(int)wing]["title"]:null;}
        internal static string RoomName(JToken wing)=>RoomTitle(wing);
        internal static string Short(string text,int most)=>text==null?"":text.Length<=most?text:text.Substring(0,most-1)+"…";
        /// Where somebody is: a quest room's title, the train, outdoors, or the hall (the world's own 15 x 15 m round the origin).
        internal static string Where(JObject row)
        {
            if(PartyGame.Concealed((int?)row?["actor"]??0))return "";
            if(row==null)return "";string room=RoomTitle(row["wing"]);if(room!=null)return L.Open+Short(room,16)+L.Close;
            if((bool?)row["riding"]==true)return PrisonEscape.Runs((int?)row["actor"]??0)?"":L.T("поезд");
            var at=row["position"] as JArray;if(at==null||at.Count<3)return "";
            var o=NativeCabaretClient.World?["map"]?["origin"] as JArray;float ox=o!=null&&o.Count>=3?(float)o[0]:0,oz=o!=null&&o.Count>=3?(float)o[2]:0;
            return Mathf.Abs((float)at[0]-ox)<=7.5f&&Mathf.Abs((float)at[2]-oz)<=7.5f?L.T("зал"):L.T("вне зала");
        }
        // ---- the kick: reasons the host picks (sent as a code, said in the reader's own language; anything else as typed)
        internal static readonly string[] Reasons={"","noise","disrupt","abuse"};
        internal static string ReasonText(string code)=>code=="noise"?L.T("шумит в микрофон"):code=="disrupt"?L.T("мешает другим"):code=="abuse"?L.T("оскорбления"):code==""||code==null?L.T("без причины"):code;
        internal static void Kick(int actor,string reason)
        {
            var command=new JObject{{"do","remove"},{"actor",actor}};
            if(NativeCabaretClient.Implements("kick")&&!string.IsNullOrEmpty(reason))command["reason"]=reason;
            NativeCabaretClient.QuestAction(new JObject{{"action","quest"},{"command",command}});
        }
        // What the one removed reads on the way back to the menu: the own row said `removed` (+ reason) or the adapter said
        // so (event 181), or the world refused a join inside the block («removed_recently:<minutes>»).
        static float removedAt=-100;static string removedReason;static bool removedBlock;
        internal static void Watch(JObject own)
        {
            if(own==null||(bool?)own["removed"]!=true)return;
            if(removedAt<Time.unscaledTime-30)removedAt=Time.unscaledTime;removedReason=(string)own["removed_reason"]??removedReason;removedBlock=NativeCabaretClient.Implements("kick");
        }
        internal static void Refused(string error)
        {
            if(error!=null&&error.StartsWith("The host has removed you",StringComparison.Ordinal)&&removedAt<Time.unscaledTime-30){removedAt=Time.unscaledTime;removedReason=null;removedBlock=NativeCabaretClient.Implements("kick");}
        }
        static float blockedUntil=-1;static string blockedRoom;
        internal static string KickMessage(bool joining)
        {
            string error=NativeCabaretClient.LastError;
            if(error!=null&&error.StartsWith("removed_recently:",StringComparison.Ordinal)&&NativeCabaretClient.LastErrorAt>Time.unscaledTime-30)
            {
                int.TryParse(error.Substring(17),out int minutes);
                return L.T("Ведущий недавно удалил вас из этой комнаты. Вернуться можно через ")+Math.Max(1,minutes)+L.T(" мин.");
            }
            // The adapter lets a refused join go at once: its words may not arrive. Kicked here a moment ago, it is that.
            if(joining&&Time.unscaledTime<blockedUntil&&blockedRoom==NativeCabaretClient.RoomKey)
                return L.T("Ведущий недавно удалил вас из этой комнаты. Вернуться можно через ")+Mathf.CeilToInt((blockedUntil-Time.unscaledTime)/60f)+L.T(" мин.");
            if(removedAt<Time.unscaledTime-30)return null;
            removedAt=-100;if(removedBlock){blockedUntil=Time.unscaledTime+300;blockedRoom=NativeCabaretClient.RoomKey;}
            return L.T("Ведущий удалил вас из комнаты")+(removedBlock?L.T(". Причина: ")+ReasonText(removedReason):"")+
                (removedBlock?L.T(". Вернуться можно через 5 минут."):".");
        }
    }
}
