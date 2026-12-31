using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Video;
namespace StarlightCabaret {
 // The stage screen's video (2.19): what the world has on the screen (screen_play), shown and heard by this client
 // in step with everybody. The world gives one playhead (a position at a server tick); this client works out where it
 // is now from its estimate of the server's clock (NativeProps.TickNow) and plays from there:
 //  - the sound is the clock: decoded here (ScreenDecoder) into one ring clip that every loudspeaker of the hall's PA
 //    plays (the same layout, processing and estate carry as the DJ's music, StagePA), written a quarter second ahead
 //    of what is playing. When it drifts from the playhead by more than 30 ms it is nudged back by playing up to 0.4 %
 //    faster or slower; by more than a quarter second (a seek, a stall, a late start) it starts again at the playhead;
 //  - the picture follows the same playhead: two VideoPlayers take turns, one playing a segment while the other has the
 //    next one prepared, and the screen shows whichever has the current frame (the curtains open; "Видео загружается…"
 //    until the first frame).
 // A client that cannot keep up only shows the video later or in silence; it never holds anybody else while it plays. Before
 // the start the room waits a little for those who are still loading (2.34.78: Report, ScreenStatus).
 internal sealed class ScreenVideo:MonoBehaviour {
  internal static ScreenVideo Instance;
  /// A video has the stage screen (its picture, or the loading card until the first frame).
  internal static bool OnScreen;
  /// The frame for the stage screen, or null while there is none yet.
  internal static Texture Picture;
  /// It runs, its sound too, and there is still no picture (a slow line gets the sound first; a picture that does not open): the words
  /// of a song come up all the same, and the card makes room for them. True till the picture is up.
  internal static bool Blind{get;private set;}
  float ranAt=-1;
  void See(){if(!running)ranAt=-1;else if(ranAt<0)ranAt=Time.unscaledTime;if(Picture==null)Blind=ranAt>=0&&Time.unscaledTime-ranAt>1.2f;else if(StageVeil.Has("video"))Blind=false;}
  /// The last frame of what was on before (StageVeil lets it go dark), or null.
  internal static RenderTexture Last;
  // What the probe reads.
  internal static string State="off";internal static double Media,Target,ErrorMs,Drift;internal static int Item,Frames,Switches,Resyncs,Seeks;
  internal static float FirstFrameAt=-1,ShownAt=-1,SwitchGapMs,SwitchGapMax,DriftMax;internal static long Bytes;internal static int Underruns,DecoderRestarts;internal static string FetchError="";
  internal static float LevelNow;internal static bool Ready;
  const int Rate=48000;
  Transform stage;/// The ways to the segments, with what is known of them: kept from one video to the next.
  static readonly ScreenNet net=new ScreenNet();ScreenStream stream;string streamKey,streamBase;ScreenDecoder decoder;string cache;int item=-1;double seg=2,duration;bool running;
  // ---- the card on the screen while the picture loads, and the operator's note
  StageCard card;TextMeshPro corner;
  internal void Bind(Transform stageRoot){stage=stageRoot;Instance=this;cache=Path.Combine(Application.temporaryCachePath,"StarlightCabaret-screen");try{if(Directory.Exists(cache))Directory.Delete(cache,true);}catch{}}
  void Update(){
   var world=NativeCabaretClient.Viewing?NativeCabaretClient.World:null;var play=world?["screen_play"] as JObject;
   ScreenStatus.Tick();ScreenWishes.Tick();Warm();
   if(play==null||!(play["have"] is JArray)){Off();Able();return;}
   int it=(int)play["item"];string baseUrl=(string)play["base"]??"",key=(string)play["key"]??"";seg=(double?)play["seg"]??2;duration=(double?)play["duration"]??0;
   if(it!=item||key!=streamKey||baseUrl!=streamBase){
    if(Time.unscaledTime-begunLogAt>1){begunLogAt=Time.unscaledTime;Debug.Log("[Starlight Cabaret] Screen: item "+it+" "+key+" from "+baseUrl+" (was "+item+" "+streamKey+"; "+GetInstanceID()+", begun "+(++begun)+")");}
    net.Use(((play["bases"] as JArray)?.Select(b=>(string)b)??new string[0]).Concat(new[]{baseUrl}));
    Begin(it,baseUrl,key,(bool?)play["small"]==true);}
   OnScreen=true;
   bool playing=(bool?)play["playing"]==true,waiting=(bool?)play["waiting"]==true;ulong tick=(ulong?)play["tick"]??0;double at=(double?)play["at"]??0;
   double ticks=NativeProps.TickNow();
   running=playing&&!waiting&&ticks>=0&&ticks>=tick;
   double target=running?at+(ticks-tick)/(double)NativeCabaretClient.TickHz:at;if(duration>0)target=Math.Min(target,duration);
   // (2.31) Karaoke: everybody but the singer plays the song this much later (the singer's voice path), picture and sound.
   target=Math.Max(0,target-Karaoke.ScreenDelay(it));Target=target;
   State=!playing?"paused":waiting?"waiting":!running?"starting":"playing";
   // Fetch from the playhead on: 20 s ahead (10 segments: a line that is silent that long is not noticed), the pictures only where the screen can be seen.
   var have=((JArray)play["have"]).Select(r=>new[]{(int)r[0],(int)r[1]}).ToArray();int k=(int)Math.Floor(target/seg);
   if(stream!=null&&stream.Base.Length>0)stream.Want(have,k,k+10,!StagePA.InWing(),duration>0?(int)Math.Ceiling(duration/seg-.001):int.MaxValue);
   float volume=Mathf.Clamp01(((int?)play["volume"]??80)/100f);
   Sound(target,running,volume);
   Listen(target,volume);
   // The picture follows the sound (the clock) once it runs: the frame for the sample the PA mixes now.
   Pictures(running&&synced?Media:target,running,!playing);
   See();Card(play,it,waiting,running);
   if(stream!=null){Bytes=stream.Bytes;FetchError=stream.Failures>2?stream.LastError:"";}
   if(decoder!=null){Underruns=decoder.Missing;DecoderRestarts=decoder.Restarts;}
   if(ScreenStatus.Supported)Report(it,k,have,waiting);else Word(it);
   Trouble();
  }
  // The letters of the titles that wait in the queue, made ahead a few a frame: at the first card that needs them they held the game up.
  readonly HashSet<string> warmed=new HashSet<string>();float warmAt;
  void Warm(){
   if(Time.unscaledTime<warmAt)return;warmAt=Time.unscaledTime+1.5f;var world=NativeCabaretClient.World;if(world==null||!stage)return;
   foreach(var row in ((world["screen"]?["queue"] as JArray)??new JArray()).Concat((world["karaoke"]?["songs"] as JArray)??new JArray())){
    string title=(string)row["title"];if(string.IsNullOrWhiteSpace(title)||!warmed.Add(title))continue;StartCoroutine(FestiveLettering.WarmLetters(Treatment.Marquee,title));return;}
  }
  void Begin(int it,string baseUrl,string key,bool small){
   bool another=it!=item;End();item=it;Item=it;streamKey=key;streamBase=baseUrl;
   if(key.Length>0&&baseUrl.Length>0){stream=new ScreenStream(net,baseUrl,key,seg,cache,small);decoder=new ScreenDecoder(stream);HallMusic.VideoBegin(stream,seg,duration);}
   // (The same video getting its segments' address once the server knows it is not another video.)
   if(another){Frames=0;Resyncs=0;ResetStats();FirstFrameAt=-1;ShownAt=Time.unscaledTime;sentItem=-1;saidItem=-1;}
   worseSince=-1;
   synced=false;
  }
  float begunLogAt=-10;int begun;
  void Keep(){
   if(!Picture)return;if(!Last){Last=StageScreen.Sheet("Stage screen last frame",0,1,true);Last.Create();}
   Graphics.Blit(Picture,Last);}
  void End(){
   Keep();
   stream?.Dispose();stream=null;decoder?.Dispose();decoder=null;HallMusic.VideoEnd();
   for(int i=0;i<2;i++){if(players[i])players[i].Stop();loaded[i]=-1;rolling[i]=holding[i]=false;}
   showing=-1;Picture=null;lastK=-1;lastFrame=-1;ranAt=-1;Blind=false;
  }
  void Off(){
   if(item>=0||OnScreen){End();item=-1;streamKey=streamBase=null;Debug.Log("[Starlight Cabaret] Screen: off");}
   OnScreen=false;State="off";running=false;FirstFrameAt=-1;Item=-1;
   if(outs!=null)Sound(0,false,0);
   if(card!=null){card.Show(StageVeil.Has("card"));card.Tick();}if(corner)DeskKit.Show(corner,false);
  }
  void OnDestroy(){End();card?.Dispose();card=null;if(outs!=null)foreach(var a in outs)if(a)Destroy(a.gameObject);if(ring)Destroy(ring);for(int i=0;i<2;i++)if(textures[i]){textures[i].Release();Destroy(textures[i]);}if(Last){Last.Release();Destroy(Last);Last=null;}if(Instance==this){Instance=null;OnScreen=false;Picture=null;}}

  // ---- the sound: a ring clip written ahead of the PA's play position
  // Written half a second ahead of the PA's play position (a game frame held up that long does not run it dry).
  const int Ring=Rate*2,Ahead=Rate/2,Lead=Rate/20;
  AudioClip ring;AudioSource[] outs;float[] level;int[] slips;AudioEchoFilter[] delays;EstateSpeaker estate;
  readonly StagePA.Chain chain=new StagePA.Chain();float[] media=new float[Rate],mono=new float[Rate],processed=new float[Rate];
  int lastPos;long wraps,written;double writeMedia;bool synced;float gain;
  int Sub=>StagePA.Hall.Length;int Direct=>StagePA.Hall.Length+1;
  AudioSource Create(string label,Vector3 local,bool estate,float near=4,float far=24){
   var go=new GameObject(label);go.transform.SetParent(transform,false);go.transform.position=CabaretPlugin.Origin+local;var a=go.AddMapSound(MapBus.Voice);
   a.spatialBlend=1;a.dopplerLevel=0;a.priority=255;a.playOnAwake=false;a.volume=0;a.clip=ring;a.loop=true;
   if(estate){a.rolloffMode=AudioRolloffMode.Custom;a.SetCustomCurve(AudioSourceCurveType.CustomRolloff,AnimationCurve.Constant(0,1,1));a.maxDistance=500;}
   else{a.rolloffMode=AudioRolloffMode.Linear;a.minDistance=near;a.maxDistance=far;}
   return a;}
  void Open(){
   ring=AudioClip.Create("Stage screen sound",Ring,1,Rate,false);ring.SetData(new float[Ring],0);
   var hall=StagePA.Hall;int n=hall.Length+2;outs=new AudioSource[n];level=new float[n];slips=new int[n];delays=new AudioEchoFilter[n];
   for(int i=0;i<hall.Length;i++)outs[i]=hall[i].name.StartsWith("fill")?Create("Screen PA "+hall[i].name,hall[i].at,false,1.5f,7):Create("Screen PA "+hall[i].name,hall[i].at,false);
   outs[Sub]=Create("Screen PA sub",StagePA.SubAt,false,9,30);outs[Sub].spatialBlend=.5f;var low=outs[Sub].gameObject.AddComponent<AudioLowPassFilter>();low.cutoffFrequency=110;low.lowpassResonanceQ=1;
   outs[Direct]=Create("Screen estate direct",Vector3.zero,true);estate=outs[Direct].gameObject.AddComponent<EstateSpeaker>();
   for(int i=0;i<hall.Length;i++)if(hall[i].delay>0){var d=delays[i]=outs[i].gameObject.AddComponent<AudioEchoFilter>();d.delay=hall[i].delay;d.decayRatio=0;d.wetMix=1;d.dryMix=0;}
   foreach(var a in outs)a.Play();lastPos=0;wraps=0;written=0;synced=false;
   Debug.Log("[Starlight Cabaret] Screen PA on: "+n+" loudspeakers from one ring of "+Ring+" samples");
  }
  long Played(){var master=outs[0];int pos=master.timeSamples;if(pos<lastPos)wraps++;lastPos=pos;return wraps*Ring+pos;}
  void Level(int i,float want){level[i]=Mathf.Lerp(level[i],want,1-Mathf.Exp(-Time.unscaledDeltaTime/.12f));if(want<=0&&level[i]<.001f)level[i]=0;outs[i].volume=level[i];outs[i].priority=i==0?8:level[i]>0?16:255;}
  void Sound(double target,bool run,float volume){
   if(outs==null){if(!run)return;Open();}
   StagePA.Keep(outs,slips);long played=Played();
   // Not running (paused, held, nobody on the screen): the outs fall silent; when it runs again it starts afresh.
   if(!run||decoder==null){synced=false;Write(played,null,1,0);Speakers(0);ErrorMs=0;Media=target;return;}
   double now=writeMedia-(written-played);ErrorMs=synced?(now/Rate-target)*1000:0;Media=synced?now/Rate:target;
   // Too far off (a start, a seek, a stall, the game's frame held up past what was written): again at the playhead.
   if(!synced||written<played||Math.Abs(ErrorMs)>250){written=played+Lead;writeMedia=target*Rate+Lead;gain=0;ring.SetData(new float[Ring],0);synced=true;Resyncs++;ErrorMs=0;}
   // Nudged back to the playhead: at most 0.4 % faster or slower (8 cents: not heard), nothing inside 30 ms.
   double ratio=1;if(Math.Abs(ErrorMs)>30)ratio=1-Math.Max(-.004,Math.Min(.004,ErrorMs*.0001));
   Write(played,decoder,ratio,volume);Speakers(volume);
  }
  void Write(long played,ScreenDecoder from,double ratio,float volume){
   int n=(int)Math.Min(Rate/2,played+Ahead-written);if(n<=0)return;
   if(from==null){Array.Clear(processed,0,n);}
   else{
    long first=(long)Math.Floor(writeMedia);int count=(int)Math.Ceiling(n*ratio)+2;if(count>media.Length)count=media.Length;
    from.Read(first,media,0,count);double x=writeMedia-first;
    for(int i=0;i<n;i++,x+=ratio){int j=(int)x;float f=(float)(x-j);mono[i]=j+1<count?media[j]*(1-f)+media[j+1]*f:0;}
    writeMedia+=n*ratio;
    // The PA's music processing (as the DJ's: StagePA.Chain), then the host's volume, faded in after a start.
    float[] src=new float[n];Array.Copy(mono,src,n);var dst=new float[n];chain.Run(src,dst,1,Rate,true);
    float peak=0;for(int i=0;i<n;i++){gain=Mathf.Min(1,gain+1f/(Rate*.03f));processed[i]=dst[i]*gain;peak=Mathf.Max(peak,Mathf.Abs(dst[i]));}
    LevelNow=peak;}
   int at=(int)(written%Ring),first2=Math.Min(n,Ring-at);
   var a=new float[first2];Array.Copy(processed,0,a,0,first2);ring.SetData(a,at);
   if(n>first2){var b=new float[n-first2];Array.Copy(processed,first2,b,0,n-first2);ring.SetData(b,0);}
   written+=n;}
  // The lights' ear (2.35, HallEar): the same sound as the file has it, before the PA's processing and the host's volume, followed
  // ahead of the playhead from the moment the first segment is here, so that the beat is held when the picture starts.
  void Listen(double target,float volume){double at=running&&synced?Media:target;HallEar.At(at);HallMusic.VideoAt(at,running&&synced,volume>.001f);}
  void Speakers(float volume){
   var ears=StagePA.Ears();var p=ears?ears.position-CabaretPlugin.Origin:new Vector3(0,1.6f,0);float inside=StagePA.Inside(p),outside=(1-inside)*(StagePA.InWing()?0:1);
   float programme=volume;var hall=StagePA.Hall;
   for(int i=0;i<hall.Length;i++){outs[i].transform.position=CabaretPlugin.Origin+hall[i].at;Level(i,programme*hall[i].gain*inside);}
   outs[Sub].transform.position=CabaretPlugin.Origin+StagePA.SubAt;Level(Sub,programme*StagePA.SubGain*inside);
   Level(Direct,estate.Set(p,outs[Direct],programme*outside));
  }
  /// The PA's level at a listener: the loudest out's volume times how near it is (the probe compares a seat with outdoors).
  internal static float Heard(){var self=Instance;if(!self||self.outs==null)return 0;return self.level.Max();}

  // ---- the picture: two players taking turns over the segments, following the sound's clock. The next segment waits
  // prepared and holding its first frame (rolled to it and paused), so the screen changes over to it on the game frame
  // its time comes, already showing that frame; the playing one follows the clock through its external reference.
  readonly VideoPlayer[] players=new VideoPlayer[2];readonly RenderTexture[] textures=new RenderTexture[2];readonly int[] loaded={-1,-1};readonly float[] startedAt=new float[2],rolledAt=new float[2];
  // Rolling: played to reach a frame and be paused on it; holding: paused on that frame, ready.
  readonly bool[] rolling=new bool[2],holding=new bool[2],backed=new bool[2];
  int showing=-1;
  /// The playing player keeps to the sound's clock by its external reference (false: by seeking when it drifts).
  internal static bool External=true;
  // What the probe reads: how long each frame of the video stayed up inside a segment and at a changeover, and how far
  // behind the sound's clock each frame came up (ms; negative: ahead), over the last few hundred frames.
  internal static int Primes,PrimeMisses;internal static float SeamP50,SeamMax,InnerP50,AvP50,AvP90,AvMin;
  static readonly System.Collections.Generic.List<float> inner=new System.Collections.Generic.List<float>(),seams=new System.Collections.Generic.List<float>(),av=new System.Collections.Generic.List<float>();
  long lastFrame=-1;int lastK=-1;float lastFrameAt,statsAt;
  internal static void ResetStats(){inner.Clear();seams.Clear();av.Clear();SeamP50=SeamMax=InnerP50=AvP50=AvP90=AvMin=0;Primes=PrimeMisses=0;SwitchGapMax=0;DriftMax=0;Seeks=0;Switches=0;}
  VideoPlayer Player(int i){
   if(players[i])return players[i];
   textures[i]=StageScreen.Sheet("Stage screen video "+i,0,1,false);textures[i].Create();
   var go=new GameObject("Stage screen video player "+i);go.transform.SetParent(transform,false);var vp=go.AddComponent<VideoPlayer>();
   vp.playOnAwake=false;vp.source=VideoSource.Url;vp.renderMode=VideoRenderMode.RenderTexture;vp.targetTexture=textures[i];vp.aspectRatio=VideoAspectRatio.FitInside;
   vp.audioOutputMode=VideoAudioOutputMode.None;vp.isLooping=false;vp.skipOnDrop=true;vp.waitForFirstFrame=true;vp.timeUpdateMode=VideoTimeUpdateMode.UnscaledGameTime;
   vp.timeReference=External?VideoTimeReference.ExternalTime:VideoTimeReference.InternalTime;
   vp.errorReceived+=(p,message)=>Debug.LogWarning("[Starlight Cabaret] Screen video "+i+": "+message);
   return players[i]=vp;}
  void Load(int i,int k,string file){var vp=Player(i);vp.Stop();vp.url=file;loaded[i]=k;rolling[i]=holding[i]=backed[i]=false;vp.Prepare();}
  static void Reference(VideoPlayer vp,double off){if(External)vp.externalReferenceTime=Math.Max(0,off);}
  void Show(int i){
   if(showing==i)return;int old=showing;showing=i;Picture=textures[i];
   // The one that was up has done its part: stopped, free for the segment after next.
   if(old>=0&&loaded[old]!=loaded[i]){players[old].Stop();loaded[old]=-1;rolling[old]=holding[old]=false;}
   if(old>=0)Switches++;
   if(FirstFrameAt<0){FirstFrameAt=Time.unscaledTime-ShownAt;Debug.Log("[Starlight Cabaret] Screen: first frame "+FirstFrameAt.ToString("F1")+" s after it came on the screen");}}
  /// Play player i up to the frame at `at` seconds into its segment and hold it there, paused (true once it does).
  bool Roll(int i,double at){
   var vp=players[i];if(!vp||!vp.isPrepared)return false;if(holding[i])return true;
   if(!rolling[i]){if(at>.05)vp.time=at;Reference(vp,at);vp.Play();rolling[i]=true;rolledAt[i]=Time.unscaledTime;return false;}
   if(vp.frame<0){if(Time.unscaledTime-rolledAt[i]>3){rolling[i]=false;PrimeMisses++;}return false;}
   if(vp.isPlaying)vp.Pause();
   // It ran on past the frame before the pause took: back to that frame (once), else it holds where it is.
   long want=(long)Math.Floor(at*Math.Max(1,vp.frameRate)+1e-6);
   if(vp.frame>want&&!backed[i]){vp.frame=want;backed[i]=true;return false;}
   if(vp.frame>want&&Time.unscaledTime-rolledAt[i]<.6f)return false;
   if(vp.frame!=want)PrimeMisses++;
   holding[i]=true;rolling[i]=false;Primes++;return true;}
  void Pictures(double v,bool run,bool paused){
   if(stream==null)return;
   v=Math.Max(0,v);int k=(int)Math.Floor(v/seg);double off=v-k*seg;
   int a=loaded[0]==k?0:loaded[1]==k?1:-1;
   if(a<0){string file=stream.Picture(k);if(file!=null){a=showing==0?1:0;Load(a,k,file);}}
   // Not running: nothing plays on (the one on the screen from before a seek holds its frame).
   if(!run&&showing>=0&&showing!=a&&players[showing].isPlaying)players[showing].Pause();
   if(a>=0&&players[a].isPrepared){
    var vp=players[a];
    if(run){
     if(!vp.isPlaying){
      // From its held first frame at its segment's start: up at once. Anywhere else (a start, a seek): from there.
      bool fromHeld=holding[a]&&off<.3;
      if(!fromHeld&&off>.05)vp.time=off;
      Reference(vp,off);vp.Play();holding[a]=rolling[a]=false;startedAt[a]=Time.unscaledTime;
      if(fromHeld&&showing>=0&&loaded[showing]==k-1){float gap=(float)(off*1000);SwitchGapMs=gap;SwitchGapMax=Mathf.Max(SwitchGapMax,gap);}}
     else{
      Reference(vp,off);
      // Kept to the clock: by the reference (it skips or holds frames), and by a seek if it is still far off.
      if(vp.frame>=0&&Time.unscaledTime-startedAt[a]>.4f){double d=vp.frame/(double)Math.Max(1,vp.frameRate)-off;Drift=d;
       if(off<seg-.3)DriftMax=Mathf.Max(DriftMax,(float)Math.Abs(d));
       if(Math.Abs(d)>(External?.25:.12)&&off<seg-.3){vp.time=off;Seeks++;startedAt[a]=Time.unscaledTime;}}}
     if(showing!=a&&vp.frame>=0)Show(a);
    }
    // Paused by the host: the frame where it stands (after a seek, rolled to it); held for everybody: the frame up.
    else if(paused){if(vp.isPlaying)vp.Pause();else if(showing!=a&&Roll(a,off))Show(a);}
    else if(vp.isPlaying)vp.Pause();
   }
   // The other player gets the next segment ready, holding its first frame.
   if(run&&a>=0&&showing==a){int b=1-a,n=k+1;if(duration<=0||n*seg<duration-.01){if(loaded[b]!=n){string file=stream.Picture(n);if(file!=null)Load(b,n,file);}else Roll(b,0);}}
   Measure(v,run);
  }
  static void Add(System.Collections.Generic.List<float> list,float x){list.Add(x);if(list.Count>600)list.RemoveRange(0,100);}
  static float Pct(System.Collections.Generic.List<float> list,float p){if(list.Count==0)return 0;var s=list.ToArray();Array.Sort(s);return s[Mathf.Clamp((int)(p*(s.Length-1)+.5f),0,s.Length-1)];}
  /// Each new frame on the screen: how long the one before stayed up, and how far behind the clock it came.
  void Measure(double v,bool run){
   if(!run||showing<0||!players[showing]){lastK=-1;lastFrame=-1;return;}
   var vp=players[showing];long f=vp.frame;int kk=loaded[showing];if(f<0||kk<0||kk==lastK&&f==lastFrame)return;
   float now=Time.unscaledTime;
   if(lastK>=0){float dt=(now-lastFrameAt)*1000;if(kk==lastK+1)Add(seams,dt);else if(kk==lastK&&f>lastFrame)Add(inner,dt);}
   if(vp.isPlaying)Add(av,(float)((v-(kk*seg+f/(double)Math.Max(1,vp.frameRate)))*1000));
   lastK=kk;lastFrame=f;lastFrameAt=now;Frames++;
   if(now-statsAt>1){statsAt=now;SeamP50=Pct(seams,.5f);SeamMax=seams.Count>0?seams.Max():0;InnerP50=Pct(inner,.5f);AvP50=Pct(av,.5f);AvP90=Pct(av,.9f);AvMin=Pct(av,0);}
  }
  internal static string PictureReport()=>"seams "+seams.Count+" p50 "+Pct(seams,.5f).ToString("F0")+" max "+(seams.Count>0?seams.Max():0).ToString("F0")+" ms; frames inside p50 "+Pct(inner,.5f).ToString("F0")+" p90 "+Pct(inner,.9f).ToString("F0")+" ms; picture behind the sound p10 "+Pct(av,.1f).ToString("F0")+" p50 "+Pct(av,.5f).ToString("F0")+" p90 "+Pct(av,.9f).ToString("F0")+" ms ("+av.Count+" frames); held first frames "+Primes+", misses "+PrimeMisses+", seeks "+Seeks;

  // ---- the card on the screen until the first frame: what the server does with the video, what this client still loads,
  // whom the room waits for; "загрузка" in a corner while everybody waits inside a video
  // (One card from the choice to the first frame. It speaks of the video that comes on, never of the one before, and says only
  // what does not change every moment.)
  float cardNext,cardShare;int cardItem=-1;
  void Words(JObject play,int it,bool waiting,bool running){
   if(cardItem!=it){cardItem=it;cardShare=0;card.Fresh();}
   var song=Karaoke.RunSong;bool sung=song!=null&&(int?)song["item"]==it;
   string heading=sung?L.T("Караоке"):L.T("Сейчас на экране"),name=sung?Karaoke.Title(song):(string)play["title"]??"",doing=L.T("Готовим к показу"),below="";
   // (2.37) A link's own picture and title from the first moment on; what goes well is said in one calm line.
   string source=(string)play["source"];bool link=source=="youtube"||source=="vk";if(link&&!sung){name=ScreenWishes.Line(name);if(name.Length==0)name=ScreenWishes.Nameless(source);}
   bool failed=ScreenStatus.Supported&&ScreenStatus.Error(it)!=null;card.Still(link&&!failed&&(bool?)play["poster"]==true?VideoPosters.Get((string)play["id"]):null);
   string Loading(){int part=Mathf.RoundToInt(cardShare*20)*5;return L.T("Загружаем…")+(part>0?" "+Mathf.Min(part,99)+" %":"");}
   var after=ScreenConsole.NextItem;if(after>0&&!sung){string next=(string)(NativeCabaretClient.World?["screen"]?["queue"] as JArray)?.FirstOrDefault(q=>(int)q["item"]==after)?["title"];if(!string.IsNullOrWhiteSpace(next))below=L.T("Дальше: ")+next;}
   string error=ScreenStatus.Supported?ScreenStatus.Error(it):null;
   if(error!=null){card.Say(L.T("Не получилось"),name,ScreenConsole.Why(error),-1,below,false);return;}
   int here=stream?.Percent(3)??0;bool works=true;string hint=Mine();
   if(ScreenStatus.Supported&&ScreenStatus.Gate&&here>=100){
    // (The video is here; the room waits for somebody.)
    works=false;var late=ScreenStatus.Late.Select(b=>b.Actor).Where(a=>a!=CabaretNetwork.Actor).ToArray();
    doing=ScreenStatus.Singer!=0&&ScreenStatus.Singer!=CabaretNetwork.Actor?L.T("Ждём певца: ")+ScreenStatus.Name(ScreenStatus.Singer):late.Length>0?L.T("Ждём: ")+ScreenStatus.Names(late):L.T("Сейчас начнём");cardShare=1;}
   else if(waiting&&!ScreenStatus.Gate){
    var work=ScreenStatus.Work(it);string server=ScreenStatus.Doing(work);if(server.Length>0)doing=char.ToUpper(server[0])+server.Substring(1);
    if((string)work?["phase"]=="download")cardShare=Mathf.Max(cardShare,.7f*((int?)work["pct"]??0)/100);
    if(link&&((int?)work?["tries"]??0)==0&&(string)work?["phase"]!="wait")doing=Loading();}
   else{
    // (Its own share of the way: all of it when the server had the video ready.)
    float from=cardShare>=.7f?.7f:0;cardShare=Mathf.Max(cardShare,from+(1-from)*here/100f);
    if(sung&&here>=100&&hint.Length==0)doing=L.T("Поёт ")+(string)Karaoke.Run?["name"];else if(link&&here<100)doing=Loading();else if(here>0&&here<100)doing+=" · "+here+" %";works=here<100;}
   if(hint.Length>0&&here<100)below=hint;
   card.Say(heading,name,doing,cardShare,below,works);
  }
  /// What is wrong with this client's own line, for its player.
  string Mine()=>net.Dead?L.T("Нет связи с сервером видео — пробуем другие пути"):stream!=null&&stream.Small?L.T("Медленная связь — сначала звук, потом картинка попроще"):"";
  void Card(JObject play,int it,bool waiting,bool running){
   if(!stage)return;card??=new StageCard(stage,"Stage screen loading card");
   bool full=StageVeil.Has("card");card.Show(full);
   if(full){
    // (Its words stay as they are while it goes dark.)
    bool under=Blind&&Karaoke.Notes!=null&&!double.IsNaN(Karaoke.VideoTime);
    if(Picture==null&&StageVeil.Now=="card "+it&&(Time.unscaledTime>=cardNext||cardItem!=it)){
     cardNext=Time.unscaledTime+.25f;if(under)card.Say(L.T("Картинка ещё загружается"),Mine());else Words(play,it,waiting,running);}
    card.Tick(under||ScreenStatus.Supported&&ScreenStatus.Error(it)!=null);}
   // Everybody waits inside a video: a word in its corner.
   bool small=waiting&&Picture!=null&&StageVeil.Has("video");
   if(small&&!corner){
    var go=new GameObject("Stage screen corner");go.transform.SetParent(stage,false);go.transform.localPosition=new Vector3(-StageScreen.Free+.85f,StageScreen.Middle-StageScreen.High/2+.3f,7.145f);corner=go.AddComponent<TextMeshPro>();
    var face=StageScreen.Face;if(face)corner.font=face;corner.rectTransform.sizeDelta=new Vector2(1.7f,.4f);corner.fontSize=.26f/StageScreen.Capital(corner.font);corner.color=new Color(1f,.82f,.42f);corner.alignment=TextAlignmentOptions.Left;corner.textWrappingMode=TextWrappingModes.NoWrap;corner.text=L.T("Загрузка…");}
   if(corner){DeskKit.Show(corner,small);if(small)StageVeil.Dim(corner);}
  }

  // ---- this client's report to a world of 2.34.78: how much of the next seconds is here, whether that is enough, and why not.
  // Said when it changes, at most once a second; a client the world lists as silent says it is there.
  int saidItem=-1,saidPct=-1;bool saidOk;string saidWhy="";float saidAt=-10,ableAt=-10,worseSince=-1,okSince=-1,frame=.02f;
  static bool Behind(string list){var net=NativeCabaretClient.World?["screen_net"]?[list] as JArray;int me=CabaretNetwork.Actor;return net!=null&&net.Any(x=>(x.Type==JTokenType.Array?(int)x[0]:(int)x)==me);}
  int ableAs=-1;
  void Able(){
   // Once after each arrival, and now and then in case the world has started afresh.
   int me=CabaretNetwork.Actor;if(!ScreenStatus.Supported||me<=0||me==ableAs&&Time.unscaledTime-ableAt<90)return;ableAs=me;ableAt=Time.unscaledTime;
   NativeCabaretClient.QuestAction(new JObject{{"action","screen"},{"command",new JObject{{"do","able"}}}});}
  void Report(int it,int k,int[][] have,bool waiting){
   float now=Time.unscaledTime;frame=Mathf.Lerp(frame,Time.unscaledDeltaTime,.05f);
   if(stream==null){if(Behind("old")&&now-ableAt>10)ableAs=-1;Able();return;}
   // Nothing to say while the server itself has not made the first seconds.
   int last=duration>0?(int)Math.Ceiling(duration/seg-.001)-1:int.MaxValue;bool made=true;for(int n=k;n<=Math.Min(k+2,last);n++)made&=stream.Made(n);
   if(!made&&waiting)return;
   int pct=stream.Percent(3);bool wing=StagePA.InWing(),opened=wing;for(int i=0;i<2;i++)opened|=loaded[i]==k&&players[i]&&players[i].isPrepared;
   // Before the start: the first seconds are here and the first picture opens. Once it runs: in step, with its sound and picture.
   bool ok=!running?pct>=100&&opened:synced&&Math.Abs(ErrorMs)<300&&stream.SoundOf(k)!=null&&(wing||showing>=0&&loaded[showing]>=k-1);
   // (A hitch of a moment is nobody's news.)
   if(ok)worseSince=-1;else if(worseSince<0)worseSince=now;if(!ok&&saidOk&&saidItem==it&&now-worseSince<1.5f)return;Ready=ok;
   string why=ok?"":net.Dead?"no_server":frame>.12f?"busy":pct>=100?"picture":stream.Small||net.Rate>0&&now-worseSince>4?"slow":"loading";
   bool news=it!=saidItem||ok!=saidOk||!ok&&(why!=saidWhy||Math.Abs(pct-saidPct)>=10)||ok&&now-saidAt>4&&Behind("behind");
   if(!news||now-saidAt<(ok!=saidOk||it!=saidItem?.3f:1))return;
   saidItem=it;saidOk=ok;saidPct=pct;saidWhy=why;saidAt=now;
   NativeCabaretClient.QuestAction(new JObject{{"action","screen"},{"command",new JObject{{"do","load"},{"item",it},{"pct",pct},{"ok",ok},{"why",why}}}});}
  // ---- the player's own hint: the picture has not come for a good while though the room has it
  float hintAt=-100;internal static string Hinted="";internal static int Retries;
  void Trouble(){
   if(!running||!ScreenStatus.Supported||worseSince<0||Time.unscaledTime-worseSince<8||StagePA.InWing()){Hinted="";return;}
   if(Input.GetKeyDown(KeyCode.U)&&SemiFunc.NoTextInputsActive()){Retry();return;}
   if(Time.unscaledTime-hintAt<12)return;hintAt=Time.unscaledTime;
   string why=net.Dead?L.T("нет связи с сервером видео"):stream!=null&&stream.Percent(3)>=100?L.T("картинка не открывается"):L.T("связь слишком медленная");
   string title=L.T("Видео у вас не грузится: "),rest=why+L.T(" · U — попробовать ещё раз")+(net.Dead?L.T(" · в России может помочь WARP"):"");
   // (It comes back every twelve seconds: only the first one rings.)
   var sound=Hinted.Length==0?NoticeSound.Trouble:NoticeSound.None;Hinted=title+rest;
   NoticeCards.Show(NoticeIcon.Trouble,title.TrimEnd(':',' '),rest,sound,"video",5f);}
  /// Everything from the start for this client: the ways are asked afresh, the players opened again.
  internal void Retry(){Retries++;hintAt=Time.unscaledTime;net.Forget();streamKey=null;Debug.Log("[Starlight Cabaret] Screen: tried again by the player; "+net.Report());}
  internal static string NetReport()=>net.Report();

  // ---- the word to the world: playing in step or not (the host's console counts it)
  int sentItem=-1;bool sentOk;float sentAt=-10;
  void Word(int it){
   bool ok=running&&synced&&Math.Abs(ErrorMs)<300&&(StagePA.InWing()||showing>=0);Ready=ok;
   if(!running&&sentItem==it)return;
   bool lost=stream!=null&&stream.Failures>=8;if(!ok&&!lost)return;
   if(sentItem==it&&sentOk==ok)return;if(Time.unscaledTime-sentAt<3)return;
   sentItem=it;sentOk=ok;sentAt=Time.unscaledTime;
   NativeCabaretClient.QuestAction(new JObject{{"action","screen"},{"command",new JObject{{"do","ready"},{"item",it},{"ok",ok}}}});
  }
 }
}
