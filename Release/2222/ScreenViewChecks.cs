using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Net;using HarmonyLib;using UnityEngine;using Newtonsoft.Json.Linq;using Photon.Realtime;using ExitGames.Client.Photon;
// The stage screen's video in the real game (mod 2.19): `--outdoor-check screen --arrive=0,0.55,-2`. The harness runs
// the screen fetcher beside the world (a made-up flash-and-click source as youtu.be/SyncCheck01, YouTube for the rest)
// and hands the probe the role control. The game is the host and works the screen through the console's own calls
// (the clipboard and ScreenConsole). Three SDK guests of its own follow the world's playhead as any client does (one
// joins late); the game's sound is taken from its AudioListener with every other sound muted.
//  1. sync: a link that is not YouTube is refused; the flash-and-click video: picture and sound together (the click
//     heard vs the flash shown), the picture's seams between segments, drift;
//  2. YouTube (a Blender trailer): the first frame within 15 s of «Показать», the loading card, the picture from a
//     hall seat and the stage, the PA's level at a seat and far outside, every client's playhead within 0.3 s of the
//     world's (a late joiner too, which also fetches its segment), seek ±10 s, pause (RED_SCREEN_PAUSE s, 600 by
//     default) and resume, the operator's R refused while the video is on, the next video, off the screen, then the
//     operator's picture and the host's video refused while it is on.
static class ScreenViewChecks {
 static object owner;static int stage,me;static float began,at;static string control;
 static string Dir=>"Z:/Users/server/dpw-033-notes/screen219";
 static object F(object o,string n)=>AccessTools.Field(o.GetType(),n).GetValue(o);
 static JObject State=>(JObject)F(owner,"state");
 static Type Video=>Types.By("StarlightCabaret.ScreenVideo");
 static T V<T>(string field)=>(T)AccessTools.Field(Video,field).GetValue(null);
 static string Media=>V<double>("Media").ToString("F2");
 static readonly List<string> failed=new List<string>();static readonly List<string> numbers=new List<string>();
 static void Check(bool ok,string why){if(!ok)throw new Exception("SCREEN CHECK "+why);Debug.Log("SCREEN PASS "+why);}
 static void Judge(bool ok,string why){if(ok)Debug.Log("SCREEN PASS "+why);else{Debug.Log("SCREEN FAIL "+why);failed.Add(why);}}
 static void Number(string what){numbers.Add(what);Debug.Log("SCREEN NUMBER "+what);}
 static void Next(){stage++;at=Time.realtimeSinceStartup;}
 static void Grant(int id,string role){string file=Path.Combine(control,"inbox",Guid.NewGuid()+".json");File.WriteAllText(file+".tmp",new JObject{{"action","role"},{"room",NativeViewProbe.ProbeRoom},{"app","99515094-45b7-4c98-ab70-a448c548c83d"},{"version","v0.5.4.net3.native1"},{"actor",id},{"role",role}}.ToString());File.Move(file+".tmp",file);}
 static void Host(JObject command)=>AccessTools.Method(Types.By("StarlightCabaret.NativeCabaretClient"),"QuestAction").Invoke(null,new object[]{new JObject{{"action","screen"},{"command",command}}});
 static void Paste(string link){GUIUtility.systemCopyBuffer=link;AccessTools.Method(Types.By("StarlightCabaret.ScreenConsole"),"Paste").Invoke(null,null);}
 static string LastError=>(string)AccessTools.Property(Types.By("StarlightCabaret.NativeCabaretClient"),"LastError")?.GetValue(null)??(string)AccessTools.Field(Types.By("StarlightCabaret.NativeCabaretClient"),"LastError")?.GetValue(null);
 static float LastErrorAt=>(float)(AccessTools.Property(Types.By("StarlightCabaret.NativeCabaretClient"),"LastErrorAt")?.GetValue(null)??AccessTools.Field(Types.By("StarlightCabaret.NativeCabaretClient"),"LastErrorAt").GetValue(null));
 static JObject Play=>State?["screen_play"] as JObject;
 static JArray Queue=>State?["screen"]?["queue"] as JArray;
 static int ItemOf(string id)=>(int?)Queue?.FirstOrDefault(q=>(string)q["id"]==id)?["item"]??0;
 static string StateOf(string id)=>(string)Queue?.FirstOrDefault(q=>(string)q["id"]==id)?["state"];
 // ---- where the camera and the ears are put
 static readonly Vector3 SeatShot=new Vector3(1.6f,1.6f,-3f),Seat=new Vector3(0,1.6f,-1.5f),Stage=new Vector3(-2.5f,1.9f,6.2f),ScreenAt=new Vector3(0,2.48f,7.18f),Far=new Vector3(0,1.4f,-50);
 static Transform root;static AudioListener ears;static AudioSource[] all=new AudioSource[0];static float nextScan;
 static void Hold(){if(Time.realtimeSinceStartup>nextScan){nextScan=Time.realtimeSinceStartup+.5f;all=UnityEngine.Object.FindObjectsOfType<AudioSource>();}
  foreach(var a in all){if(!a)continue;bool screen=a.name.StartsWith("Screen PA ")||a.name.StartsWith("Screen estate ");a.mute=!screen;}}
 static Vector3 earsAt=Seat;
 static void Ears(){if(ears&&root){ears.transform.position=root.TransformPoint(earsAt);ears.transform.rotation=root.rotation;}}
 static void Shot(string name,Vector3 from,Vector3 to){var cam=Camera.main;if(!cam||!root)return;var pos=cam.transform.position;var rot=cam.transform.rotation;var oldTarget=cam.targetTexture;var old=RenderTexture.active;var rt=new RenderTexture(1280,720,24);var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);
  try{cam.transform.position=root.TransformPoint(from);cam.transform.LookAt(root.TransformPoint(to));cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();File.WriteAllBytes(Dir+"/"+name+".png",tex.EncodeToPNG());Debug.Log("SCREEN SHOT "+name+" media "+Media);}
  finally{cam.targetTexture=oldTarget;RenderTexture.active=old;cam.transform.SetPositionAndRotation(pos,rot);UnityEngine.Object.Destroy(rt);UnityEngine.Object.Destroy(tex);}}
 // ---- the picture's brightness (the flash) and the sound's clicks
 static RenderTexture small;static Texture2D smallRead;
 static float Brightness(){var pic=V<Texture>("Picture");if(!pic)return -1;if(!small){small=new RenderTexture(16,9,0);smallRead=new Texture2D(16,9,TextureFormat.RGB24,false);}
  var old=RenderTexture.active;Graphics.Blit(pic,small);RenderTexture.active=small;smallRead.ReadPixels(new Rect(0,0,16,9),0,0);smallRead.Apply();RenderTexture.active=old;var px=smallRead.GetPixels32();return (float)px.Average(c=>(c.r+c.g+c.b)/3.0)/255f;}
 static readonly List<(float time,long written)> tapClock=new List<(float,long)>();
 static readonly List<float> flashes=new List<float>();static readonly List<double> flashMedia=new List<double>();static float lastBright;
 static float TimeOfSample(long sample){for(int i=tapClock.Count-1;i>0;i--){var a=tapClock[i-1];var b=tapClock[i];if(a.written<=sample&&sample<=b.written)return a.time+(b.time-a.time)*(sample-a.written)/Math.Max(1f,b.written-a.written);}return -1;}
 static List<float> Clicks(long from,long to){var found=new List<float>();int ch=SoundTap.Channels;long last=-1;float floor=0;
  for(long k=from;k<to;k+=ch){float x=Math.Abs(SoundTap.Ring[k&SoundTap.Mask]);floor=floor*.999f+x*.001f;if(x>.05f&&x>floor*8&&(last<0||k-last>AudioSettings.outputSampleRate*ch/2)){last=k;float t=TimeOfSample(k);if(t>0)found.Add(t);}}return found;}
 static double Rms(float seconds){int ch=SoundTap.Channels,n=(int)(seconds*AudioSettings.outputSampleRate)*ch;long start=SoundTap.Written-n;double s=0;for(long k=start;k<SoundTap.Written;k++){float x=SoundTap.Ring[k&SoundTap.Mask];s+=x*x;}return 10*Math.Log10(s/Math.Max(1,n)+1e-12);}
 // ---- the run
 static ScreenGuest a,b,late;static float shownAt,firstAt,mark;static double before,levelSeat,levelFar,levelQuiet;static int syncItem,trailerItem,nextItem;static long tapFrom;static int pauseSeconds=600;
 const string Trailer="HOfdboHvshg",Second="UXqq0ZvbOnk",Sync="SyncCheck01";
 static readonly List<double> agree=new List<double>();static double madeAt;static int steadyFrom;
 static string Report()=>(string)AccessTools.Method(Video,"PictureReport").Invoke(null,null);
 // How far the video is made without a gap from the playhead, seconds (the world's runs of segments).
 static double Made(){var p=Play;if(p==null)return 0;double seg=(double?)p["seg"]??0,at=V<double>("Target");foreach(var r in (JArray)p["have"]){double a=(int)r[0]*seg,b=(int)r[1]*seg;if(a<=at&&at<b)return b;}return at;}
 internal static void Begin(object instance){owner=instance;began=at=Time.realtimeSinceStartup;me=((LoadBalancingClient)F(owner,"client")).LocalPlayer.ActorNumber;var args=Environment.GetCommandLineArgs();control=args[Array.IndexOf(args,"--red-role-control")+1];Directory.CreateDirectory(Dir);
  if(int.TryParse(Environment.GetEnvironmentVariable("RED_SCREEN_PAUSE")??"",out int p))pauseSeconds=p;
  AccessTools.Field(Types.By("StarlightCabaret.StagePA+Chain"),"Dynamics")?.SetValue(null,true);}
 // Each guest's view of the playhead against what the game plays; the worst of them.
 static double Spread(string what){double worst=0;var mine=V<double>("Media");foreach(var g in new[]{a,b,late}){if(g==null||!g.Ready)continue;double d=Math.Abs(g.Playhead()-mine);worst=Math.Max(worst,d);}agree.Add(worst);Debug.Log("SCREEN AGREE "+what+": game "+mine.ToString("F3")+" (target "+V<double>("Target").ToString("F3")+", sound "+V<double>("ErrorMs").ToString("F0")+" ms off it, "+V<string>("State")+")"+" guests "+string.Join(" ",new[]{a,b,late}.Where(g=>g!=null&&g.Ready).Select(g=>g.Playhead().ToString("F3")))+" worst "+(worst*1000).ToString("F0")+" ms");return worst;}
 internal static void Frame(){
  if(owner==null||OutdoorViewChecks.Done)return;
  string plex=Environment.GetEnvironmentVariable("RED_SCREEN_PLEX");if(!string.IsNullOrEmpty(plex)){PlexFrame(plex);return;}
  if(owner==null||OutdoorViewChecks.Done)return;a?.Service();b?.Service();late?.Service();
  float age=Time.realtimeSinceStartup-at,all=Time.realtimeSinceStartup-began;if(all>pauseSeconds+560)throw new Exception("SCREEN timed out at stage "+stage+" (media "+Media+", state "+V<string>("State")+")");
  if(ears){Hold();Ears();tapClock.Add((Time.realtimeSinceStartup,SoundTap.Written));if(tapClock.Count>20000)tapClock.RemoveRange(0,10000);}
  var state=State;if(state==null)return;
  switch(stage){
   case 0:if(age<5)return;
    var hall=F(AccessTools.Field(Types.By("StarlightCabaret.CabaretPlugin"),"Active").GetValue(null),"hall");root=((GameObject)F(hall,"Root")).transform;
    ears=UnityEngine.Object.FindObjectsOfType<AudioListener>().First(l=>l.isActiveAndEnabled);var follow=ears.GetComponent<AudioListenerFollow>();if(follow)follow.enabled=false;ears.gameObject.AddComponent<SoundTap>();
    a=new ScreenGuest("screen-guest-a");b=new ScreenGuest("screen-guest-b");Grant(me,"host");Next();break;
   case 1:if(age<3)return;Check((string)StageRoles()?["kind"]=="host","the game is the host");
    Paste("https://vimeo.com/76979871");Next();break;
   case 2:if(age<1.5f)return;Judge(LastError=="invalid_link"&&LastErrorAt>at-2,"a link that is not YouTube is refused (invalid_link; the console says why)");
    Paste("https://youtu.be/"+Sync+"?si=test");Next();break;
   case 3:if(StateOf(Sync)!="ready"){if(age>40)throw new Exception("SCREEN sync source never ready: "+StateOf(Sync));return;}
    syncItem=ItemOf(Sync);Host(new JObject{{"do","show"},{"item",syncItem}});shownAt=Time.realtimeSinceStartup;tapFrom=SoundTap.Written;Next();break;
   case 4:{// the flash-and-click video plays; watch the picture every frame
    float bright=Brightness();double media=V<double>("Media");
    if(bright>=0&&bright>.5f&&lastBright<.3f&&V<string>("State")=="playing"){flashes.Add(Time.realtimeSinceStartup);flashMedia.Add(media);}
    if(bright>=0)lastBright=bright;
    if(firstAt==0&&V<float>("FirstFrameAt")>=0){firstAt=Time.realtimeSinceStartup;Number("sync clip first frame "+V<float>("FirstFrameAt").ToString("F1")+" s after «Показать»");}
    if(Play==null&&age>8||age>60){
     var clicks=Clicks(tapFrom,SoundTap.Written);var pairs=flashes.Select(f=>(f,c:clicks.Count>0?clicks.OrderBy(c=>Math.Abs(c-f)).First():-99f)).Where(p=>Math.Abs(p.c-p.f)<.4f).ToList();
     var offsets=pairs.Select(p=>(p.c-p.f)*1000).ToList();
     Debug.Log("SCREEN SYNC flashes "+flashes.Count+" clicks "+clicks.Count+" pairs "+pairs.Count+" offsets(ms) "+string.Join(" ",offsets.Select(o=>o.ToString("F0")))+" flash media "+string.Join(" ",flashMedia.Select(m=>m.ToString("F3"))));
     Judge(flashes.Count>=12,"the flashes are on the screen ("+flashes.Count+" of 20)");
     Judge(pairs.Count>=10,"each flash has its click in the hall's sound ("+pairs.Count+" pairs, "+clicks.Count+" clicks)");
     if(offsets.Count>0){double mean=offsets.Average(),worst=offsets.Max(o=>Math.Abs(o));Number("A/V: click heard - flash shown mean "+mean.ToString("F0")+" ms, worst "+worst.ToString("F0")+" ms");Judge(Math.Abs(mean)<=60&&worst<=100,"picture and sound together (mean "+mean.ToString("F0")+" ms, worst "+worst.ToString("F0")+" ms)");}
     var frac=flashMedia.Select(m=>(m-Math.Round(m))*1000).ToList();if(frac.Count>0)Number("flash shown at media +"+frac.Average().ToString("F0")+" ms from its second (the picture's lag behind the sound clock, by frames)");
     Number("sync clip picture: "+Report()+"; drift max "+(V<float>("DriftMax")*1000).ToString("F0")+" ms; sound resyncs "+V<int>("Resyncs")+", missing samples "+V<int>("Underruns")+", decoder restarts "+V<int>("DecoderRestarts"));
     Judge(V<float>("SeamP50")<=V<float>("InnerP50")+45&&V<float>("SeamMax")<=250,"the picture goes from segment to segment without holding a frame (seam p50 "+V<float>("SeamP50").ToString("F0")+" ms vs "+V<float>("InnerP50").ToString("F0")+" ms inside, worst "+V<float>("SeamMax").ToString("F0")+" ms)");
     Judge(V<int>("Resyncs")<=1&&V<int>("DecoderRestarts")<=1,"the sound ran as one stream across the segments (resyncs "+V<int>("Resyncs")+", decoder restarts "+V<int>("DecoderRestarts")+")");
     if(Play!=null)Host(new JObject{{"do","stop"}});
     if(Environment.GetEnvironmentVariable("RED_SCREEN_SYNC_ONLY")=="1"){
      if(failed.Count>0)throw new Exception("SCREEN SYNC: "+string.Join("; ",failed));
      a.Leave();b.Leave();Debug.Log("SCREEN SYNC CHECKS COMPLETE");OutdoorViewChecks.Done=true;return;
     }
     Paste("https://www.youtube.com/watch?v="+Trailer);Next();}
    break;}
   case 5:// the trailer: shown as soon as its facts are in
    if(StateOf(Trailer)=="error")throw new Exception("SCREEN trailer refused by the fetcher: "+Queue?.FirstOrDefault(q=>(string)q["id"]==Trailer)?["error"]);
    if(StateOf(Trailer)==null){if(age>10)throw new Exception("SCREEN trailer not queued: "+LastError);return;}
    trailerItem=ItemOf(Trailer);Host(new JObject{{"do","show"},{"item",trailerItem}});shownAt=Time.realtimeSinceStartup;firstAt=0;Next();break;
   case 6:
    if(age>1.2f&&mark==0){mark=1;Shot("1-loading-card-from-seat",SeatShot,ScreenAt);Judge(V<bool>("OnScreen")&&!V<Texture>("Picture"),"before its first frame the screen says «Видео загружается…»");}
    if(V<int>("Item")!=trailerItem||V<float>("FirstFrameAt")<0){if(age>40)throw new Exception("SCREEN no first frame of the trailer in 40 s (state "+V<string>("State")+", fetch "+V<string>("FetchError")+")");return;}
    {float first=Time.realtimeSinceStartup-shownAt;Number("trailer: first frame "+first.ToString("F1")+" s after «Показать» (link pasted "+(shownAt-at).ToString("F1")+" s before)");Judge(first<=15,"the first frame within 15 s of «Показать» ("+first.ToString("F1")+" s)");}
    mark=0;stage=30;at=Time.realtimeSinceStartup;break;
   case 30:if(age<2)return;// a seek beyond what is made: the fetcher starts its encoder there, everybody waits, then plays
    before=V<double>("Media");madeAt=Made();Host(new JObject{{"do","seek"},{"seconds",30}});stage=31;at=Time.realtimeSinceStartup;break;
   case 31:{double want=before+30;bool there=V<string>("State")=="playing"&&Math.Abs(V<double>("Target")-want)<1.5&&Math.Abs(V<double>("Media")-V<double>("Target"))<.1&&V<int>("Frames")>0;
    if(!there){if(age>30)throw new Exception("SCREEN seek +30 not reached: media "+Media+" target "+V<double>("Target").ToString("F2")+" state "+V<string>("State"));return;}
    Number("seek +30 s from "+before.ToString("F1")+" s, beyond what was made ("+madeAt.ToString("F0")+" s): playing in step again after "+(age*1000).ToString("F0")+" ms");Judge(age<=15,"a seek beyond what is made plays again within 15 s ("+age.ToString("F1")+" s)");
    Shot("5-after-seek-beyond",SeatShot,ScreenAt);before=V<double>("Media");Host(new JObject{{"do","seek"},{"seconds",-30}});stage=32;at=Time.realtimeSinceStartup;break;}
   case 32:{double want=Math.Max(0,before-30);bool there=V<string>("State")=="playing"&&Math.Abs(V<double>("Target")-want)<1.5&&Math.Abs(V<double>("Media")-V<double>("Target"))<.1;
    if(!there){if(age>15)throw new Exception("SCREEN seek -30 not reached: media "+Media+" target "+V<double>("Target").ToString("F2"));return;}
    Number("seek -30 s back into what is made: in step again after "+(age*1000).ToString("F0")+" ms");stage=7;at=Time.realtimeSinceStartup;steadyFrom=V<int>("Underruns");break;}
   case 7:if(age<4)return;// playing: pictures, levels, everybody's playhead
    Judge(V<string>("State")=="playing"&&V<bool>("Ready"),"the trailer plays in step on the game client");
    Judge(Spread("playing")<.3,"two clients' playheads within 0.3 s of the game's");levelSeat=Rms(1.5f);
    Shot("2-trailer-from-seat",SeatShot,ScreenAt);Shot("3-trailer-from-stage",Stage,ScreenAt+new Vector3(0,-.3f,0));Shot("4-trailer-from-back",new Vector3(0,1.8f,-6.5f),ScreenAt);
    Next();break;
   case 8:if(age<.5f)return;earsAt=Far;Next();break;
   case 9:if(age<2.5f)return;levelFar=Rms(1.5f);earsAt=Seat;Number("PA level of the video: hall seat "+levelSeat.ToString("F1")+" dBFS, 50 m outside "+levelFar.ToString("F1")+" dBFS");
    Judge(levelSeat>-40&&levelSeat<-6,"the hall hears the video through the PA ("+levelSeat.ToString("F1")+" dBFS)");Judge(levelFar<levelSeat-10&&levelFar>-90,"outside it is heard, muffled and far quieter ("+levelFar.ToString("F1")+" dBFS)");
    late=new ScreenGuest("screen-guest-late");Next();break;
   case 10:if(!late.Ready){if(age>20)throw new Exception("SCREEN late joiner never got the screen");return;}
    if(age<3)return;
    Judge(Spread("late joiner")<.3,"a late joiner's playhead within 0.3 s of the game's");
    {var got=late.Fetch();Judge(got.ok,"the late joiner fetches the segment at the playhead ("+got.what+")");}
    Number("trailer picture: "+Report()+"; sound samples missing in steady play "+(V<int>("Underruns")-steadyFrom)+", resyncs "+V<int>("Resyncs"));
    Judge(V<int>("Underruns")-steadyFrom==0,"the sound never ran dry in steady play ("+(V<int>("Underruns")-steadyFrom)+" samples missing)");
    before=V<double>("Media");Host(new JObject{{"do","seek"},{"seconds",10}});mark=Time.realtimeSinceStartup;Next();break;
   case 11:{// seek +10 s: the game plays from there, in step
    double want=before+10;bool there=V<string>("State")=="playing"&&Math.Abs(V<double>("Target")-want)<1.5&&Math.Abs(V<double>("Media")-V<double>("Target"))<.1;
    if(!there){if(age>12)throw new Exception("SCREEN seek +10 not reached: media "+Media+" target "+V<double>("Target").ToString("F2")+" want about "+want.ToString("F2"));return;}
    Number("seek +10 s: in step again after "+(age*1000).ToString("F0")+" ms");Judge(Spread("after +10")<.3,"after +10 s everybody is at the same place");
    before=V<double>("Media");Host(new JObject{{"do","seek"},{"seconds",-10}});mark=Time.realtimeSinceStartup;Next();break;}
   case 12:{double want=before-10;bool there=V<string>("State")=="playing"&&Math.Abs(V<double>("Target")-want)<1.5&&Math.Abs(V<double>("Media")-V<double>("Target"))<.1;
    if(!there){if(age>12)throw new Exception("SCREEN seek -10 not reached: media "+Media+" target "+V<double>("Target").ToString("F2")+" want about "+want.ToString("F2"));return;}
    Number("seek -10 s: in step again after "+(age*1000).ToString("F0")+" ms");Shot("5-after-seek-back",SeatShot,ScreenAt);
    Host(new JObject{{"do","pause"}});Next();break;}
   case 13:if(age<2)return;before=V<double>("Media");Judge(V<string>("State")=="paused","pause reaches the game client");Next();break;
   case 14:if(age<Math.Max(3,pauseSeconds))return;
    Judge(Math.Abs(V<double>("Media")-before)<.05&&Math.Abs(a.Playhead()-before)<.3,"paused "+pauseSeconds+" s: the picture and everybody's playhead held ("+Media+")");
    Shot("6-paused-"+pauseSeconds+"s",SeatShot,ScreenAt);
    Host(new JObject{{"do","resume"}});mark=Time.realtimeSinceStartup;Next();break;
   case 15:{bool on=V<string>("State")=="playing"&&V<double>("Media")>before+.2&&Math.Abs(V<double>("ErrorMs"))<100;
    if(!on){if(age>10)throw new Exception("SCREEN no resume after the pause: "+V<string>("State")+" media "+Media);return;}
    Number("resume after "+pauseSeconds+" s of pause: playing in step after "+(age*1000).ToString("F0")+" ms");Judge(Spread("after the pause")<.3,"after the pause everybody is together");
    // The operator's R while the video is on: refused.
    Grant(a.Actor,"operator");Next();break;}
   case 16:if(age<2.5f)return;a.Act("role_broadcast");Next();break;
   case 17:if(age<1.5f)return;Judge(a.LastError=="screen_video"&&((int?)state["stage_roles"]?["broadcast"]??0)==0,"the operator's R is refused while the video is on ("+a.LastError+")");
    Paste("https://youtu.be/"+Second);Next();break;
   case 18:if(StateOf(Second)!="ready"){if(age>30)throw new Exception("SCREEN second video not ready: "+StateOf(Second));return;}
    nextItem=ItemOf(Second);Host(new JObject{{"do","next"}});shownAt=Time.realtimeSinceStartup;Next();break;
   case 19:if(V<int>("Item")!=nextItem||V<float>("FirstFrameAt")<0){if(age>30)throw new Exception("SCREEN «Следующее» did not reach the game: item "+V<int>("Item")+" of "+nextItem);return;}
    Number("«Следующее»: the next video's first frame after "+(Time.realtimeSinceStartup-shownAt).ToString("F1")+" s");stage=40;at=Time.realtimeSinceStartup;break;
   case 40:if(age<2)return;// a long video: a seek far beyond what is made (its download may still be coming)
    before=V<double>("Media");madeAt=Made();Host(new JObject{{"do","seek"},{"seconds",120}});stage=41;at=Time.realtimeSinceStartup;break;
   case 41:{double want=before+120;bool there=V<string>("State")=="playing"&&Math.Abs(V<double>("Target")-want)<1.5&&Math.Abs(V<double>("Media")-V<double>("Target"))<.1&&V<int>("Frames")>0;
    if(!there){if(age>40)throw new Exception("SCREEN seek +120 not reached: media "+Media+" target "+V<double>("Target").ToString("F2")+" state "+V<string>("State"));return;}
    Number("seek +120 s from "+before.ToString("F1")+" s, beyond what was made ("+madeAt.ToString("F0")+" s): playing in step again after "+(age*1000).ToString("F0")+" ms");Judge(madeAt<before+100,"the seek went beyond what was made");Judge(age<=20,"a seek beyond what is made plays again within 20 s ("+age.ToString("F1")+" s)");
    stage=42;at=Time.realtimeSinceStartup;break;}
   case 42:if(age<5)return;
    Judge(Spread("next video")<.3,"the next video plays in step for everybody");Shot("7-next-video",SeatShot,ScreenAt);Number("next video picture: "+Report()+"; sound samples missing "+V<int>("Underruns")+", resyncs "+V<int>("Resyncs"));
    Host(new JObject{{"do","stop"}});stage=20;at=Time.realtimeSinceStartup;break;
   case 20:if(age<2)return;Judge(V<string>("State")=="off"&&!V<bool>("OnScreen")&&Play==null,"«Снять с экрана» takes it off everywhere");
    Shot("8-off",SeatShot,ScreenAt);a.Act("role_broadcast");Next();break;
   case 21:if(age<1.5f)return;Judge(((int?)state["stage_roles"]?["broadcast"]??0)==a.Actor,"with the screen free the operator's picture goes on");
    Host(new JObject{{"do","show"},{"item",trailerItem}});Next();break;
   case 22:if(age<1.5f)return;Judge(LastError=="screen_operator"&&Play==null,"the host's video is refused while the operator's picture is on ("+LastError+")");
    a.Act("role_broadcast");Next();break;
   case 23:if(age<1.5f)return;
    Number("bytes fetched by the game "+V<long>("Bytes")/1024+" kB; worst playhead spread over the run "+(agree.Count>0?agree.Max()*1000:0).ToString("F0")+" ms");
    a.Leave();b.Leave();late.Leave();
    File.WriteAllText(Dir+"/numbers.txt",string.Join("\n",numbers)+"\n"+(failed.Count>0?"FAILED: "+string.Join("; ",failed):"all verdicts passed")+"\n");
    if(failed.Count>0)throw new Exception("SCREEN CHECK "+failed.Count+" verdicts failed: "+string.Join("; ",failed));Debug.Log("SCREEN CHECKS COMPLETE");OutdoorViewChecks.Done=true;break;
  }
 }
 static int plexFrames;static float plexLevel;static double plexAt;
 static void PlexFrame(string id){
  float age=Time.realtimeSinceStartup-at;if(Time.realtimeSinceStartup-began>200)throw new Exception("PLEX timeout stage "+stage);
  if(State==null)return;
  if(ears){Hold();Ears();}
  switch(stage){
   case 0:
    if(age<5)return;
    var hall=F(AccessTools.Field(Types.By("StarlightCabaret.CabaretPlugin"),"Active").GetValue(null),"hall");root=((GameObject)F(hall,"Root")).transform;
    ears=UnityEngine.Object.FindObjectsOfType<AudioListener>().First(l=>l.isActiveAndEnabled);var follow=ears.GetComponent<AudioListenerFollow>();if(follow)follow.enabled=false;
    Grant(me,"host");Next();break;
   case 1:
    if(age<3)return;Check((string)StageRoles()?["kind"]=="host","Plex client is host");
    if(State["screen"]?["films"]?[id]==null){if(age>30)throw new Exception("PLEX catalog missing");return;}
    Check(true,"Plex movie visible in room catalog");MenuManager.instance.PageOpen(MenuPageIndex.Escape);stage=10;at=Time.realtimeSinceStartup;break;
   case 2:
    if(StateOf(id)=="error")throw new Exception("PLEX preparation refused");if(StateOf(id)!="ready")return;
    Host(new JObject{{"do","show"},{"item",ItemOf(id)}});shownAt=Time.realtimeSinceStartup;Next();break;
   case 3:
    if(V<float>("FirstFrameAt")<0)return;
    Check(V<float>("FirstFrameAt")<30,"Plex first frame within 30 seconds");Check((string)Play["source"]=="plex","Plex owns screen");
    Host(new JObject{{"do","seek"},{"seconds",120}});Next();break;
   case 4:
    if(V<string>("State")!="playing"||V<double>("Media")<120)return;
    plexFrames=V<int>("Frames");plexLevel=0;Next();break;
   case 5:
    plexLevel=Mathf.Max(plexLevel,V<float>("LevelNow"));if(age<12)return;
    Check(V<int>("Frames")>plexFrames+50,"Plex movie frames advance");Check(plexLevel>.005f&&((float)AccessTools.Method(Video,"Heard").Invoke(null,null))>0,"Plex decoded audio reaches hall PA");
    Shot("plex220-playing",SeatShot,ScreenAt);Host(new JObject{{"do","pause"}});Next();break;
   case 6:
    if(age<2)return;plexAt=V<double>("Media");Next();break;
   case 7:
    if(age<4)return;Check(Math.Abs(V<double>("Media")-plexAt)<.05,"Plex pause holds playhead");Host(new JObject{{"do","resume"}});Next();break;
   case 8:
    if(age<5)return;Check(V<double>("Media")>plexAt+1,"Plex resumes moving playback");Host(new JObject{{"do","stop"}});Next();break;
   case 9:
    if(age<2)return;Check(!V<bool>("OnScreen"),"Plex stop frees screen");Grant(me,"operator");stage=14;at=Time.realtimeSinceStartup;break;
   case 10:
    if(age<1)return;AccessTools.Method(Types.By("StarlightCabaret.QuestConsole"),"Open").Invoke(null,new object[]{"host"});Next();break;
   case 11:{
    if(age<1)return;var buttons=MenuPagePopUp.instance.GetComponentsInChildren<MenuButton>(false);var film=buttons.FirstOrDefault(b=>b.GetComponentInChildren<TMPro.TextMeshProUGUI>().text=="Фильмы");Check(film,"host console has Films tab");Check(buttons.Any(b=>b.GetComponentInChildren<TMPro.TextMeshProUGUI>().text=="Экран"),"host retains YouTube screen tab");film.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();Next();break;}
   case 12:
    if(age<8)return;var posters=MenuPagePopUp.instance.GetComponentsInChildren<UnityEngine.UI.RawImage>(false).Where(x=>x.name=="Film poster").ToArray();Check(posters.Length>0&&posters.All(x=>x.texture&&x.texture.width>20),"film poster decoded beside title");Check(MenuPagePopUp.instance.GetComponent<MenuPage>().menuHeader.text.Contains("Фильмы · Plex"),"host Films page opens Plex library");ScreenCapture.CaptureScreenshot(Dir+"/plex221-host-films.png");Next();break;
   case 13:
    if(age<1)return;MenuManager.instance.PageCloseAll();Host(new JObject{{"do","film"},{"id",id}});stage=2;at=Time.realtimeSinceStartup;break;
   case 14:
    if(age<3)return;Host(new JObject{{"do","film"},{"id",id}});MenuManager.instance.PageOpen(MenuPageIndex.Escape);Next();break;
   case 15:
    if(age<1)return;Check(LastError=="host_required","operator cannot queue Plex movies");AccessTools.Method(Types.By("StarlightCabaret.QuestConsole"),"Open").Invoke(null,new object[]{"operator"});Next();break;
   case 16:
    if(age<1)return;Check(!MenuPagePopUp.instance.GetComponentsInChildren<MenuButton>(false).Any(b=>b.GetComponentInChildren<TMPro.TextMeshProUGUI>().text=="Фильмы"),"operator has no Films tab");MenuManager.instance.PageCloseAll();Debug.Log("PLEX CHECKS COMPLETE");OutdoorViewChecks.Done=true;break;
  }
 }

 static JToken StageRoles()=>State?["players"]?.FirstOrDefault(p=>(int)p["actor"]==me)?["role"];
}
// A client that follows the world's playhead as any client does (snapshots, patches and the motion frames' ticks),
// without the game: it says where the video is now by its own clock.
class ScreenGuest:IConnectionCallbacks,IMatchmakingCallbacks,IOnEventCallback {
 readonly LoadBalancingClient c=new LoadBalancingClient(ConnectionProtocol.Udp);JObject play;string screenBase;bool joined;
 double clock,clockAt;bool clocked;
 internal string LastError="";internal int Actor=>c.LocalPlayer?.ActorNumber??0;internal bool Ready=>joined&&clocked&&play!=null;
 internal ScreenGuest(string name){c.AddCallbackTarget(this);c.NickName=name;c.AuthValues=new AuthenticationValues();c.ConnectUsingSettings(new AppSettings{AppIdRealtime="99515094-45b7-4c98-ab70-a448c548c83d",AppVersion="v0.5.4.net3.native1",UseNameServer=false,Server="127.0.0.1",Port=NativeViewProbe.ProbePort+1,Protocol=ConnectionProtocol.Udp});}
 internal void Service(){c.Service();}
 internal void Leave(){try{c.Disconnect();}catch{}}
 internal void Act(string action)=>c.OpRaiseEvent(180,new JObject{{"op","action"},{"value",new JObject{{"action",action}}}}.ToString(),new RaiseEventOptions{Receivers=ReceiverGroup.All},SendOptions.SendReliable);
 // The same estimate as the mod's (NativeProps.Clock): arrival less the tick, at its quickest.
 void Clock(ulong tick){double now=Time.realtimeSinceStartupAsDouble,seen=now-tick/50.0,crept=clock+(now-clockAt)*.003;clock=!clocked||seen<crept?seen:crept;clockAt=now;clocked=true;}
 double TickNow(){double now=Time.realtimeSinceStartupAsDouble;return (now-(clock+(now-clockAt)*.003))*50;}
 internal double Playhead(){var p=play;if(p==null)return -1;double at=(double)p["at"];ulong tick=(ulong)p["tick"];double ticks=TickNow();if((bool)p["playing"]!=true||(bool)p["waiting"]==true||ticks<tick)return at;return Math.Min((double)p["duration"],at+(ticks-tick)/50.0);}
 internal (bool ok,string what) Fetch(){var p=play;if(p==null)return (false,"nothing on the screen");int k=(int)Math.Floor(Playhead()/(double)p["seg"]);string url=(string)p["base"]+(string)p["key"]+"/v"+k.ToString("D5")+".webm";
  try{var t=DateTime.UtcNow;var r=(HttpWebRequest)WebRequest.Create(url);r.Timeout=5000;using(var resp=(HttpWebResponse)r.GetResponse())using(var s=resp.GetResponseStream()){var buf=new byte[65536];long n=0;int got;while((got=s.Read(buf,0,buf.Length))>0)n+=got;return (resp.StatusCode==HttpStatusCode.OK&&n>1000,"segment "+k+", "+n/1024+" kB in "+(DateTime.UtcNow-t).TotalMilliseconds.ToString("F0")+" ms");}}
  catch(Exception e){return (false,url+": "+e.Message);}}
 public void OnEvent(EventData e){
  if(e.Sender!=0)return;
  if(e.Code==185&&e.CustomData is byte[] m&&m.Length>=37){Clock(BitConverter.ToUInt64(m,12));return;}
  if(e.Code==181&&e.CustomData is string error){try{LastError=(string)JObject.Parse(error)["error"];}catch{}return;}
  if((e.Code==189||e.Code==190)&&e.CustomData is byte[] packed){try{var j=JObject.Parse(System.Text.Encoding.UTF8.GetString(packed));
    if(e.Code==190){play=j["screen_play"] as JObject;joined=true;}else if(j["set"] is JObject set&&set.ContainsKey("screen_play"))play=set["screen_play"] as JObject;}catch{}}
 }
 public void OnConnected(){}public void OnConnectedToMaster()=>c.OpJoinRoom(new EnterRoomParams{RoomName=NativeViewProbe.ProbeRoom});
 public void OnJoinedRoom(){var p=c.CurrentRoom.CustomProperties;var hello=new JObject{{"op","hello"},{"protocol",1},{"map_sha256",(string)p["native_map_sha256"]},{"motor",2},{"motion",3},{"patch",true}};c.OpRaiseEvent(180,hello.ToString(),new RaiseEventOptions{Receivers=ReceiverGroup.All},SendOptions.SendReliable);}
 public void OnDisconnected(DisconnectCause cause){}public void OnRegionListReceived(RegionHandler h){}public void OnCustomAuthenticationResponse(Dictionary<string,object> d){}public void OnCustomAuthenticationFailed(string e){}
 public void OnCreatedRoom(){}public void OnCreateRoomFailed(short code,string e){}public void OnJoinRoomFailed(short code,string e){Debug.Log("SCREEN guest join failed "+code+" "+e);}public void OnJoinRandomFailed(short code,string e){}public void OnLeftRoom(){}public void OnFriendListUpdate(List<FriendInfo> f){}
}
