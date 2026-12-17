using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Events;
namespace StarlightCabaret {
 // The stage screen's commands for the host's desk (QuestConsole «Сцена», 2.25): YouTube links from the clipboard into
 // the queue, the video on the stage screen (show, pause, seek, next, take off), the hall's volume. The server checks
 // the role and every value again.
 internal static class ScreenConsole {
  static void Do(JObject command)=>NativeCabaretClient.QuestAction(new JObject{{"action","screen"},{"command",command}});
  internal static string Clock(double seconds){int s=Math.Max(0,(int)seconds);return s>=3600?(s/3600)+":"+(s/60%60).ToString("00")+":"+(s%60).ToString("00"):(s/60)+":"+(s%60).ToString("00");}
  /// The link in the clipboard goes to the server as it is: the server takes the video's id out of it or refuses.
  internal static void Paste(){string link=(GUIUtility.systemCopyBuffer??"").Trim();if(link.Length>300)link=link.Substring(0,300);LastPaste=link;Do(new JObject{{"do","add"},{"link",link}});}
  internal static string LastPaste="";
  internal static JObject Play=>NativeCabaretClient.World?["screen_play"] as JObject;
  /// Where the video on the screen is now, from the world's playhead and this client's clock.
  internal static double Position(JObject play){if(play==null)return 0;double at=(double?)play["at"]??0;ulong tick=(ulong?)play["tick"]??0;double ticks=NativeProps.TickNow();
   if((bool?)play["playing"]!=true||(bool?)play["waiting"]==true||ticks<tick)return at;return Math.Min((double?)play["duration"]??0,at+(ticks-tick)/(double)NativeCabaretClient.TickHz);}
  internal static string Why(string error){
   switch(error){
    case "plex_unavailable":return L.T("файл фильма недоступен на NAS");
    case "plex_unsupported":return L.T("Dolby Vision profile 5 пока не поддерживается");
    case "live":return L.T("прямые трансляции не показываем");
    case "upcoming":return L.T("трансляция ещё не началась");
    case "age_restricted":return L.T("видео 18+, без входа в аккаунт не открыть");
    case "private":return L.T("видео скрыто владельцем");
    case "members_only":return L.T("только для спонсоров канала");
    case "geo_blocked":return L.T("недоступно в стране сервера");
    case "unavailable":return L.T("видео недоступно или удалено");
    case "too_long":return L.T("длиннее 60 минут");
    case "no_formats":return L.T("нет подходящего качества");
    case "download_failed":return L.T("не удалось скачать");
    case "convert_failed":return L.T("не удалось перекодировать");
    case "no_space":return L.T("на сервере кончилось место");
    case "timeout":return L.T("YouTube не ответил вовремя");
    default:return L.T("не удалось подготовить");
   }
  }
  internal static void Seek(float seconds){if(CanControl&&OnScreen)Do(new JObject{{"do","seek"},{"seconds",seconds}});}
  internal static void SeekTo(double seconds,int item){if(CanControl&&Play!=null&&(int?)Play["item"]==item)Do(new JObject{{"do","seek_to"},{"at",seconds},{"item",item}});}
  internal static bool ParseTime(string text,out double seconds){
   seconds=0;var parts=(text??"").Trim().Split(':');if(parts.Length<1||parts.Length>3)return false;
   for(int i=0;i<parts.Length;i++){if(!int.TryParse(parts[i],out int n)||n<0||(i>0&&n>=60))return false;seconds=seconds*60+n;}
   return !double.IsInfinity(seconds);
  }
  internal static void PromptTime(){
   var p=Play;if(p==null)return;int item=(int)p["item"];double duration=(double?)p["duration"]??0;
   MenuManager.instance.PagePopUpTextInput(L.T("Перейти к времени"),null,Color.white,L.T("Время: мм:сс или ч:мм:сс (до ")+Clock(duration)+")",null,Clock(Position(p)),L.T("Перейти"),null,false,12,true,text=>{
    if(ParseTime(text,out double at)&&at<duration)SeekTo(at,item);
    else {InputError=L.T("Введите время от 0:00 до ")+Clock(Math.Max(0,duration-1));InputErrorUntil=Time.unscaledTime+6;}
   },null);
  }
  internal static string InputError;internal static float InputErrorUntil;
  internal static bool OnScreen=>Play!=null;
  /// Something in the queue that «Показать первое» could put on (not refused, of this page's kind).
  internal static bool HasShowable(bool film){var queue=NativeCabaretClient.World?["screen"]?["queue"] as JArray;return queue!=null&&queue.Any(q=>(string)q["state"]!="error"&&(((string)q["source"]=="plex")==film));}
  internal static bool CanControl=>(string)StageRoles.Mine?["role"]?["kind"]=="host";
  internal static void Next()=>Do(new JObject{{"do","next"}});
  internal static void Stop()=>Do(new JObject{{"do","stop"}});
  /// The server's refusals of the screen's commands, in words; null for anything else.
  internal static string Refusal(string code){
   switch(code){
    case "invalid_link":return L.T("Это не ссылка на видео YouTube");
    case "already_queued":return L.T("Это видео уже в очереди");
    case "queue_full":return L.T("В очереди уже 20 видео");
    case "video_error":return L.T("Это видео показать нельзя");
    case "no_video":return L.T("На экране ничего нет");
    case "no_next_video":return L.T("Дальше в очереди ничего нет");
    case "unknown_film":return L.T("Фильм больше не доступен в медиатеке Plex");
    case "unknown_item":return L.T("Этого видео уже нет в очереди");
    case "screen_operator":return L.T("На экране трансляция оператора — её снимает оператор");
    case "screen_video":return L.T("На экране видео ведущего — его снимает ведущий");
    case "invalid_seek":case "invalid_volume":return L.T("Сервер не принял команду");
    default:return null;
   }
  }
 }
}
