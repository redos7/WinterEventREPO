using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Events;
namespace StarlightCabaret {
 // The host's page «Экран» in the control desk (QuestConsole, 2.19): YouTube links from the clipboard into the queue,
 // the video on the stage screen (show, pause, −10/+10 s, next, take off), the hall's volume for it and how many
 // players play it in step. The server checks the role and every value again.
 internal static class ScreenConsole {
  static void Do(JObject command)=>NativeCabaretClient.QuestAction(new JObject{{"action","screen"},{"command",command}});
  internal static string Clock(double seconds){int s=Math.Max(0,(int)seconds);return s>=3600?(s/3600)+":"+(s/60%60).ToString("00")+":"+(s%60).ToString("00"):(s/60)+":"+(s%60).ToString("00");}
  /// The link in the clipboard goes to the server as it is: the server takes the video's id out of it or refuses.
  internal static void Paste(){string link=(GUIUtility.systemCopyBuffer??"").Trim();if(link.Length>300)link=link.Substring(0,300);LastPaste=link;Do(new JObject{{"do","add"},{"link",link}});}
  internal static string LastPaste="";
  static string filmFilter="";static int filmPage;
  internal static JObject Play=>NativeCabaretClient.World?["screen_play"] as JObject;
  internal static string Signature(JObject world)=>world==null?"":world["screen"]?.ToString(Newtonsoft.Json.Formatting.None)+"|"+world["screen_ready"]?.ToString(Newtonsoft.Json.Formatting.None)+"|"+((world["screen_play"] as JObject)?["playing"])+((world["screen_play"] as JObject)?["waiting"])+((world["screen_play"] as JObject)?["item"])+"|"+world["stage_roles"]?["broadcast"]+"|"+filmPage+"|"+filmFilter;
  /// Where the video on the screen is now, from the world's playhead and this client's clock.
  internal static double Position(JObject play){if(play==null)return 0;double at=(double?)play["at"]??0;ulong tick=(ulong?)play["tick"]??0;double ticks=NativeProps.TickNow();
   if((bool?)play["playing"]!=true||(bool?)play["waiting"]==true||ticks<tick)return at;return Math.Min((double?)play["duration"]??0,at+(ticks-tick)/(double)NativeCabaretClient.TickHz);}
  static string Why(string error){
   switch(error){
    case "plex_unavailable":return "файл фильма недоступен на NAS";
    case "plex_unsupported":return "Dolby Vision profile 5 пока не поддерживается";
    case "live":return "прямые трансляции не показываем";
    case "upcoming":return "трансляция ещё не началась";
    case "age_restricted":return "видео 18+, без входа в аккаунт не открыть";
    case "private":return "видео скрыто владельцем";
    case "members_only":return "только для спонсоров канала";
    case "geo_blocked":return "недоступно в стране сервера";
    case "unavailable":return "видео недоступно или удалено";
    case "too_long":return "длиннее 60 минут";
    case "no_formats":return "нет подходящего качества";
    case "download_failed":return "не удалось скачать";
    case "convert_failed":return "не удалось перекодировать";
    case "no_space":return "на сервере кончилось место";
    case "timeout":return "YouTube не ответил вовремя";
    default:return "не удалось подготовить";
   }
  }
  /// The page's rows; `live` is the row whose words change by the second (rewritten in place).
  internal static string Fill(List<(string text,(string label,UnityAction action)[] buttons)> lines,out int liveRow,out Func<string> liveText,bool film=false){
   var world=NativeCabaretClient.World;var screen=world?["screen"] as JObject;var play=Play;var ready=world?["screen_ready"] as JObject;liveRow=-1;liveText=null;
   if(screen==null){lines.Add(("Этот сервер ещё не умеет показывать видео",Array.Empty<(string,UnityAction)>()));return "Экран";}
   var queue=(JArray)screen["queue"];int volume=(int?)screen["volume"]??80;int shown=(int?)world["stage_roles"]?["broadcast"]??0;
   bool own=(string)StageRoles.Mine?["role"]?["kind"]=="host";
   if(play!=null){
    bool playing=(bool?)play["playing"]==true,waiting=(bool?)play["waiting"]==true;double duration=(double?)play["duration"]??0;string title=(string)play["title"];if(string.IsNullOrWhiteSpace(title))title="видео";
    liveRow=lines.Count;
    liveText=()=>{var p=Play;if(p==null)return "Экран свободен";bool run=(bool?)p["playing"]==true,wait=(bool?)p["waiting"]==true;
     string state=!run?"пауза":wait?(Position(p)<.01?"загружается":"ждём загрузку"):"идёт";
     return title+" · "+Clock(Position(p))+" / "+Clock(duration)+" · "+state;};
    lines.Add((liveText(),Array.Empty<(string,UnityAction)>()));
    lines.Add(("@screen-timeline",Array.Empty<(string,UnityAction)>()));
    lines.Add(("Перемотка",new (string,UnityAction)[]{("−1 мин",()=>Seek(-60)),("−10 с",()=>Seek(-10)),(playing?"Пауза":"Продолжить",()=>Do(new JObject{{"do",playing?"pause":"resume"}})),("+10 с",()=>Seek(10)),("+1 мин",()=>Seek(60)),("К времени…",PromptTime)}));
    int n=(int?)ready?["ready"]??0,m=(int?)ready?["players"]??0,failed=(int?)ready?["failed"]??0;
    lines.Add(("Готово у "+n+" из "+m+(failed>0?" · не грузится у "+failed:"")+" · громкость в зале "+volume+"%",new (string,UnityAction)[]{("Тише",()=>Do(new JObject{{"do","volume"},{"percent",Mathf.Max(0,volume-10)}})),("Громче",()=>Do(new JObject{{"do","volume"},{"percent",Mathf.Min(100,volume+10)}})),("Следующее",Next)}));
   }
   else lines.Add((shown>0?"Экран сцены: трансляция оператора":"Экран сцены свободен · громкость в зале "+volume+"%",shown>0?Array.Empty<(string,UnityAction)>():new (string,UnityAction)[]{("Тише",()=>Do(new JObject{{"do","volume"},{"percent",Mathf.Max(0,volume-10)}})),("Громче",()=>Do(new JObject{{"do","volume"},{"percent",Mathf.Min(100,volume+10)}}))}));
   if(!film)lines.Add(("YouTube · скопируйте ссылку и вставьте её сюда",new (string,UnityAction)[]{("Вставить ссылку",Paste)}));

   if((bool?)screen["fetcher"]!=true)lines.Add(("  Сервер видео не отвечает — ссылки подождут его",Array.Empty<(string,UnityAction)>()));
   if(queue.Count==0)lines.Add(("  Очередь пуста",Array.Empty<(string,UnityAction)>()));
   int current=(int?)play?["item"]??0;
   for(int i=0;i<queue.Count;i++){
    var q=(JObject)queue[i];int item=(int)q["item"];string state=(string)q["state"];string title=(string)q["title"];if(string.IsNullOrWhiteSpace(title))title=(string)q["source"]=="plex"?((string)screen["films"]?[(string)q["id"]]??"Фильм Plex"):"youtu.be/"+(string)q["id"];
    double duration=(double?)q["duration"]??0;int made=(int?)q["made"]??0;
    string tail=state=="error"?" · нельзя: "+Why((string)q["error"]):state=="preparing"?" · узнаю…":(string)q["source"]=="plex"?" · поток по запросу":made>=100?" · готово":" · готовится "+made+"%";
    var buttons=new List<(string,UnityAction)>();
    if(own&&state!="error"&&item!=current&&((string)q["source"]=="plex")==film)buttons.Add(("Показать",()=>Do(new JObject{{"do","show"},{"item",item}})));
    if(((string)q["source"]=="plex")==film)buttons.Add(("Убрать",()=>Do(new JObject{{"do","remove"},{"item",item}})));
    lines.Add(((item==current?"▶ ":"")+(i+1)+". "+title+(duration>0?" · "+Clock(duration):"")+tail,buttons.ToArray()));
   }
   if(!own){for(int j=0;j<Math.Min(4,lines.Count);j++)lines[j]=(lines[j].text,Array.Empty<(string,UnityAction)>());}
   if(film){
    var films=screen["films"] as JObject;
    lines.Add(("Plex · медиатека"+(filmFilter.Length>0?" · «"+filmFilter+"»":""),new (string,UnityAction)[]{("Найти…",()=>QuestConsole.Ask("Найти фильм",filmFilter,text=>{filmFilter=text.Length>100?text.Substring(0,100):text;filmPage=0;})),("Из буфера",()=>{filmFilter=(GUIUtility.systemCopyBuffer??"").Trim();if(filmFilter.Length>100)filmFilter=filmFilter.Substring(0,100);filmPage=0;}),("Сбросить",()=>{filmFilter="";filmPage=0;})}));
    var matches=films?.Properties().Where(f=>((string)f.Value).IndexOf(filmFilter,StringComparison.OrdinalIgnoreCase)>=0).OrderBy(f=>(string)f.Value).ToArray();
    if(matches==null||matches.Length==0)lines.Add((films==null||!films.HasValues?"Plex пока недоступен · проверьте подключение на сервере":"По этому названию фильмов нет",Array.Empty<(string,UnityAction)>()));
    else {
     int pages=(matches.Length+3)/4;filmPage=Mathf.Clamp(filmPage,0,pages-1);
     lines.Add(("Фильмы · "+(filmPage+1)+" / "+pages+" · всего "+matches.Length,pages>10?new (string,UnityAction)[]{("−10",()=>filmPage=Math.Max(0,filmPage-10)),("←",()=>filmPage=Math.Max(0,filmPage-1)),("→",()=>filmPage=Math.Min(pages-1,filmPage+1)),("+10",()=>filmPage=Math.Min(pages-1,filmPage+10))}:new (string,UnityAction)[]{("←",()=>filmPage=Math.Max(0,filmPage-1)),("→",()=>filmPage=Math.Min(pages-1,filmPage+1))}));
     foreach(var f in matches.Skip(filmPage*4).Take(4)) {
      string id=f.Name,title=(string)f.Value;
      lines.Add((title,new (string,UnityAction)[]{("В очередь",()=>Do(new JObject{{"do","film"},{"id",id}}))}));
     }
    }
   }
   return film?"Фильмы · Plex":"Экран · YouTube";
  }
  internal static void Seek(float seconds){if(CanControl&&OnScreen)Do(new JObject{{"do","seek"},{"seconds",seconds}});}
  internal static void SeekTo(double seconds,int item){if(CanControl&&Play!=null&&(int?)Play["item"]==item)Do(new JObject{{"do","seek_to"},{"at",seconds},{"item",item}});}
  internal static bool ParseTime(string text,out double seconds){
   seconds=0;var parts=(text??"").Trim().Split(':');if(parts.Length<1||parts.Length>3)return false;
   for(int i=0;i<parts.Length;i++){if(!int.TryParse(parts[i],out int n)||n<0||(i>0&&n>=60))return false;seconds=seconds*60+n;}
   return !double.IsInfinity(seconds);
  }
  static void PromptTime(){
   var p=Play;if(p==null)return;int item=(int)p["item"];double duration=(double?)p["duration"]??0;
   MenuManager.instance.PagePopUpTextInput("Перейти к времени",null,Color.white,"Время: мм:сс или ч:мм:сс (до "+Clock(duration)+")",null,Clock(Position(p)),"Перейти",null,false,12,true,text=>{
    if(ParseTime(text,out double at)&&at<duration)SeekTo(at,item);
    else {InputError="Введите время от 0:00 до "+Clock(Math.Max(0,duration-1));InputErrorUntil=Time.unscaledTime+6;}
   },null);
  }
  internal static string InputError;internal static float InputErrorUntil;
  internal static string Poster(string title){
   var screen=NativeCabaretClient.World?["screen"] as JObject;
   var films=screen?["films"] as JObject;
   var id=films?.Properties().FirstOrDefault(f=>(string)f.Value==title)?.Name;
   string root=(string)screen?["poster_base"];
   if(id==null||id.Length!=14||!id.StartsWith("plex")||!id.Skip(4).All(char.IsDigit)||string.IsNullOrEmpty(root))return null;
   return root+id+"-v1/poster.jpg";
  }
  internal static bool OnScreen=>Play!=null;
  /// Something in the queue that «Показать первое» could put on (not refused, of this page's kind).
  internal static bool HasShowable(bool film){var queue=NativeCabaretClient.World?["screen"]?["queue"] as JArray;return queue!=null&&queue.Any(q=>(string)q["state"]!="error"&&(((string)q["source"]=="plex")==film));}
  internal static bool CanControl=>(string)StageRoles.Mine?["role"]?["kind"]=="host";
  internal static void Next()=>Do(new JObject{{"do","next"}});
  internal static void Stop()=>Do(new JObject{{"do","stop"}});
  /// The server's refusals of the screen's commands, in words; null for anything else.
  internal static string Refusal(string code){
   switch(code){
    case "invalid_link":return "Это не ссылка на видео YouTube";
    case "already_queued":return "Это видео уже в очереди";
    case "queue_full":return "В очереди уже 20 видео";
    case "video_error":return "Это видео показать нельзя";
    case "no_video":return "На экране ничего нет";
    case "no_next_video":return "Дальше в очереди ничего нет";
    case "unknown_film":return "Фильм больше не доступен в медиатеке Plex";
    case "unknown_item":return "Этого видео уже нет в очереди";
    case "screen_operator":return "На экране трансляция оператора — её снимает оператор";
    case "screen_video":return "На экране видео ведущего — его снимает ведущий";
    case "invalid_seek":case "invalid_volume":return "Сервер не принял команду";
    default:return null;
   }
  }
 }
}
