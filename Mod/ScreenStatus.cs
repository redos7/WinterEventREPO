using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace StarlightCabaret
{
    /// What is happening to the video on the stage screen, in words (2.34.78): the server's work on it (screen_work: looking
    /// up, downloading, converting, waiting for the next try), the players who do not have it yet (screen_net) and this
    /// client's own line. The hall's screen, the hosts' desk and the notices all say it from here. An older world has
    /// neither key: then everything reads as it did.
    internal static class ScreenStatus
    {
        static JObject Screen=>NativeCabaretClient.World?["screen"] as JObject;
        static JObject Net=>NativeCabaretClient.World?["screen_net"] as JObject;
        /// The world takes reports, a forced start and tries again.
        internal static bool Supported=>Screen?["wait"]!=null;
        /// A start waits for the players (the hosts' setting).
        internal static bool Waits=>(bool?)Screen?["wait"]!=false;
        internal static JObject Work(int item)=>(NativeCabaretClient.World?["screen_work"] as JArray)?.OfType<JObject>().FirstOrDefault(w=>(int?)w["item"]==item);
        /// The room waits for players before the start (the video itself is there).
        internal static bool Gate{get{var p=ScreenConsole.Play;return p!=null&&(bool?)p["waiting"]==true&&p["gate"]!=null&&p["gate"].Type==JTokenType.Integer;}}
        internal static int GateLeft{get{if(!Gate)return 0;double left=((double)ScreenConsole.Play["gate"]-NativeProps.TickNow())/NativeCabaretClient.TickHz;return Mathf.Clamp(Mathf.CeilToInt((float)left),0,60);}}
        /// The singer of the karaoke song on the screen, while the start waits for them; 0: nobody.
        internal static int Singer=>Net?["singer"]!=null&&Net["singer"].Type==JTokenType.Integer?(int)Net["singer"]:0;

        // ---- the server's side
        /// «скачивает 40 % (запасной путь)», «не вышло: … · снова через 5 с»: what the server does with a video; "" when it is ready.
        internal static string Doing(JObject work)
        {
            if(work==null)return "";
            string phase=(string)work["phase"]??"",last=(string)work["last"]??"";int tries=(int?)work["tries"]??0;int? pct=(int?)work["pct"],next=(int?)work["next"];
            string via=(string)work["via"]=="spare"?L.T(" · запасной путь"):"";
            string again=tries>0?" · "+L.T("попытка ")+(tries+1)+(last.Length>0?" ("+ScreenConsole.Why(last)+")":""):"";
            switch(phase)
            {
                case "lookup":return L.T("ищем видео")+again;
                case "download":return L.T("скачиваем")+(pct.HasValue?" "+pct+"%":"")+via+again;
                case "convert":return L.T("готовим к показу")+again;
                case "wait":return (last.Length>0?ScreenConsole.Why(last):L.T("не вышло"))+(next>0?L.T(" · снова через ")+next+L.T(" с"):"");
                case "queued":return L.T("ждёт своей очереди");
                default:return "";
            }
        }
        /// A refusal no other try will change: advice for the host.
        internal static string Advice(string error)
        {
            switch(error)
            {
                case "age_restricted":case "private":case "members_only":case "login_required":case "geo_blocked":case "unavailable":return L.T("найдите другую загрузку этого видео");
                case "live":case "upcoming":case "too_long":return L.T("выберите другое видео");
                case "site_refused":case "bot_check":case "stalled":case "unreachable":case "timeout":case "download_failed":case "failed":return L.T("попробуйте ещё раз или другую загрузку");
                default:return "";
            }
        }

        // ---- the players' side
        internal struct Behind{internal int Actor,Pct,Secs;internal string Why;}
        internal static Behind[] Late
        {
            get
            {
                if(!(Net?["behind"] is JArray rows))return new Behind[0];
                return rows.OfType<JArray>().Where(r=>r.Count>=4).Select(r=>new Behind{Actor=(int)r[0],Pct=(int)r[1],Why=(string)r[2]??"",Secs=(int)r[3]}).ToArray();
            }
        }
        internal static int[] Old=>(Net?["old"] as JArray)?.Select(a=>(int)a).ToArray()??new int[0];
        internal static string Name(int actor)=>(string)StageRoles.Player(actor)?["name"]??("#"+actor);
        /// Why one player has no picture, short.
        internal static string Reason(Behind b)
        {
            switch(b.Why)
            {
                case "slow":return L.T("медленная связь")+" "+b.Pct+"%";
                case "no_server":return L.T("нет связи с сервером видео");
                case "busy":return L.T("игра занята");
                case "picture":return L.T("картинка не открывается");
                default:return L.T("загружает")+" "+b.Pct+"%";
            }
        }
        internal static string Names(IEnumerable<int> actors,int most=4){var all=actors.ToArray();return string.Join(", ",all.Take(most).Select(a=>PlayerList.Short(Name(a),16)))+(all.Length>most?L.T(" и ещё ")+(all.Length-most):"");}
        /// Everybody who does not have it, each with a reason: the hosts' line. `silent`: and whose mod does not say (nobody waits
        /// for those).
        internal static string Everyone(int most=99,bool silent=true)
        {
            var late=Late;var old=Old;
            var say=late.OrderByDescending(b=>b.Secs).Take(most).Select(b=>PlayerList.Short(Name(b.Actor),16)+" — "+Reason(b)).ToList();
            if(late.Length>most)say.Add(L.T("и ещё ")+(late.Length-most));
            if(silent&&old.Length>0)say.Add(L.T("старый мод, не сообщают: ")+Names(old,3));
            return string.Join("; ",say);
        }

        // ---- the hosts are told
        static int item=-1;static readonly HashSet<int> told=new HashSet<int>();static bool toldError,toldSpare,toldSinger;static float next;static string sent;
        /// Twice a second from ScreenVideo: a notice for a host when somebody has been without the video for ten seconds, when it
        /// cannot be had, and once an evening that the spare way is used up.
        internal static void Tick()
        {
            if(Time.unscaledTime<next)return;next=Time.unscaledTime+.5f;
            var play=ScreenConsole.Play;int now=(int?)play?["item"]??-1;
            if(now!=item){item=now;told.Clear();toldError=toldSinger=false;}
            if(!Supported||!ScreenConsole.CanControl)return;
            bool spare=(bool?)Screen["spare_used"]==true;if(spare&&!toldSpare)Say(L.T("Запасной путь к YouTube на сегодня исчерпан — видео идут обычным"),null,4);toldSpare=spare;
            if(play==null)return;
            string error=Error(now);
            if(error!=null&&!toldError){toldError=true;string advice=Advice(error);Say(L.T("Видео не загрузить: "),ScreenConsole.Why(error)+(advice.Length>0?" — "+advice:""),6);return;}
            if(Gate&&Singer!=0&&GateLeft==0&&!toldSinger){toldSinger=true;Say(L.T("Песня ждёт певца: "),Name(Singer)+L.T(" · «Запустить сейчас» — в «Сцене»"),6,NoticeIcon.Wait);return;}
            var stuck=Late.Where(b=>b.Secs>=10&&told.Add(b.Actor)).ToArray();
            if(stuck.Length==1)Say(Name(stuck[0].Actor),L.T(": видео не грузится — ").TrimStart(':',' ')+Reason(stuck[0]),5);
            else if(stuck.Length>1)Say(L.T("Видео не грузится: "),Names(stuck.Select(b=>b.Actor)),5);
        }
        internal static string Error(int which){var q=(Screen?["queue"] as JArray)?.FirstOrDefault(i=>(int?)i["item"]==which);return (string)q?["state"]=="error"?(string)q["error"]??"failed":null;}
        static void Say(string title,string detail,float seconds,NoticeIcon icon=NoticeIcon.Trouble)
        {
            title=title.TrimEnd(':',' ');sent=detail==null?title:title+": "+detail;Debug.Log("[Starlight Cabaret] Screen notice: "+sent);
            NoticeCards.Show(icon,title,detail,icon==NoticeIcon.Wait?NoticeSound.News:NoticeSound.Trouble,seconds:seconds);
        }
        /// The last notice (the probe reads it).
        internal static string LastSaid=>sent??"";

        // ---- the commands
        static void Do(JObject command)=>NativeCabaretClient.QuestAction(new JObject{{"action","screen"},{"command",command}});
        internal static void Force()=>Do(new JObject{{"do","force"}});
        internal static void Wait(bool on)=>Do(new JObject{{"do","wait"},{"on",on}});
        internal static void Again(int which)=>Do(new JObject{{"do","again"},{"item",which}});
    }
}
