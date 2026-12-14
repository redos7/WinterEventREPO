using System;
using Newtonsoft.Json.Linq;
using Photon.Voice;
using Photon.Voice.Unity;
using UnityEngine;
namespace StarlightCabaret {
 // The hall's sound system (2.18). An amplified voice is decoded once, processed once (Chain) and kept in one Photon
 // playback buffer, the front left loudspeaker's; every other loudspeaker in the hall and the sound carried over the
 // estate play that same clip in step with it (one decode, one buffer, many outs: they cannot drift apart). No second
 // capture or uplink, and nothing exists while the voice is not amplified (2.17 kept two buffers for every remote
 // voice, amplified or not). The room it plays into is HallAcoustics'.
 internal sealed class StagePA:MonoBehaviour {
  sealed class PALogger:Photon.Voice.ILogger {public Photon.Voice.LogLevel Level=>Photon.Voice.LogLevel.Error;public void Log(Photon.Voice.LogLevel level,string fmt,params object[] args){Debug.LogWarning("[Cabaret PA] "+string.Format(fmt,args));}}
  // Venue-local acoustic centres, as a concert hall's system. The mains stand either side of the stage on their
  // subwoofers; two small front fills on the stage lip give the front tables the stage's middle (the mains are wide of
  // them); the surrounds hang at the bronze band on the side posts and the back wall and sound 11-30 ms after the
  // front, the right side later than the left: the first arrival keeps the voice on the stage (a theatre delays its
  // under-balcony and rear fills for the same reason), the two ears get different mixtures (the room sounds wide, not
  // one point between two speakers), and the spacings are uneven so that the small combs the copies make do not line
  // up into one ringing tone. Whole milliseconds: Unity's echo filter takes no fraction (29.98 reads back as 29).
  internal static readonly (string name,Vector3 at,float gain,float delay)[] Hall={
   ("front left",new Vector3(-4.26f,1.62f,4.22f),.62f,0),("front right",new Vector3(4.26f,1.62f,4.22f),.62f,0),
   ("fill left",new Vector3(-1.6f,.8f,3.95f),.10f,0),("fill right",new Vector3(1.6f,.8f,3.95f),.10f,0),
   ("side left",new Vector3(-6.96f,2.8f,0),.42f,11),("side right",new Vector3(6.96f,2.8f,0),.42f,16),
   ("side left back",new Vector3(-6.96f,2.8f,-3.66f),.42f,19),("side right back",new Vector3(6.96f,2.8f,-3.66f),.42f,24),
   ("rear left",new Vector3(-4.4f,2.8f,-7.08f),.50f,27),("rear right",new Vector3(4.4f,2.8f,-7.08f),.50f,30)};
  /// The subwoofers' sound: one low-passed out. The boxes stand under the mains, but below 110 Hz nobody hears where
  /// bass comes from, so it sounds from the middle of the hall and reaches every seat alike: from the stage it made
  /// the front tables' bass 4-5 dB heavier than the back's (measured).
  internal static readonly Vector3 SubAt=new Vector3(0,.3f,0);internal static float SubGain=.35f;
  /// The PA's level over the game's sliders: since the PA goes through the voice mixer group, the default master and
  /// voice settings (-3 dB each) took 6 dB off 2.17's level and the hall's reverberation gave about 2 back; +3 dB on
  /// the processed signal puts it back for every loudspeaker alike, in the hall and out of doors (a source's volume
  /// stops at 1, and the estate's outs at the open door were already there). Measured, no clipping at the loudest seat.
  internal static float Lift=1.41f;
  /// Where a wall cabinet faces: into the room.
  internal static Vector3 Facing(Vector3 at)=>Mathf.Abs(at.x)>6?new Vector3(-Mathf.Sign(at.x),0,0):Vector3.forward;
  /// The surround delays (the probe compares them off and other sets); how often a speaker had to be put back in step.
  internal static bool Delays=true;internal static int[] DelayOverride=null;internal static int Resyncs;internal static int ProfileOverride;
  NativeVoiceReference voiceReference;
  AudioSource avatar;float gain=1,idle,tone=8000;RemoteVoiceLink link;volatile UnityAudioOut output;volatile bool music;readonly Chain chain=new Chain();float[] work=new float[0];
  // delaySet: what each delay filter was last told; it is told again only when that changes (setting a delay restarts
  // the filter's line, and its reading back need not match a fraction of a millisecond).
  AudioSource[] outs;float[] level;int[] slips;AudioEchoFilter[] delays;float[] delaySet;AudioLowPassFilter directTone,airTone,slapTone;
  int Sub=>Hall.Length;int Direct=>Hall.Length+1;int Air=>Hall.Length+2;int Slap=>Hall.Length+3;
  /// How much of this voice I am to hear: my own setting for the player times the host's for everybody.
  internal float Trim=1;
  /// The processing's meters (the probe reads them).
  internal Chain Processing=>chain;
  internal DjBeat Beat=>voiceReference.Meter;
  internal void Bind(int actor,AudioSource source){avatar=source;gain=source.volume;voiceReference=source.gameObject.AddComponent<NativeVoiceReference>();source.SetCustomCurve(AudioSourceCurveType.CustomRolloff,RoomLaw);}
  AudioSource Create(string label,Vector3 local,bool estate,float near=4,float far=24){var go=new GameObject(label);go.transform.SetParent(transform,false);go.transform.position=CabaretPlugin.Origin+local;var a=go.AddComponent<AudioSource>();a.outputAudioMixerGroup=avatar.outputAudioMixerGroup;a.spatialBlend=1;a.dopplerLevel=0;a.priority=255;a.playOnAwake=false;a.volume=0;
   // Out of doors the distance law is this class's own (Estate); in the hall the cabinets fall off gently with distance.
   if(estate){a.rolloffMode=AudioRolloffMode.Custom;a.SetCustomCurve(AudioSourceCurveType.CustomRolloff,AnimationCurve.Constant(0,1,1));a.maxDistance=500;}
   else{a.rolloffMode=AudioRolloffMode.Linear;a.minDistance=near;a.maxDistance=far;}
   return a;}
  // Decoder thread. The buffer copies the frame.
  void FrameDecoded(FrameOut<float> frame){var o=output;if(o==null)return;var buf=frame.Buf;if(work.Length!=buf.Length)work=new float[buf.Length];chain.Run(buf,work,channels,rate,music);o.Push(work);if(frame.EndOfStream)o.Flush();}
  int channels=1,rate=48000;
  void Open(Speaker speaker){
   if(link!=speaker.RemoteVoice){if(link!=null)link.FloatFrameDecoded-=FrameDecoded;link=speaker.RemoteVoice;link.FloatFrameDecoded+=FrameDecoded;}
   int n=Hall.Length+4;outs=new AudioSource[n];level=new float[n];slips=new int[n];delays=new AudioEchoFilter[n];delaySet=new float[n];
   // The fills throw only to the first tables (Unity's sources have no direction: anything more is only the front louder).
   for(int i=0;i<Hall.Length;i++)outs[i]=Hall[i].name.StartsWith("fill")?Create("Cabaret PA "+Hall[i].name,Hall[i].at,false,1.5f,7):Create("Cabaret PA "+Hall[i].name,Hall[i].at,false);
   outs[Sub]=Create("Cabaret PA sub",SubAt,false,9,30);outs[Sub].spatialBlend=.5f;var low=outs[Sub].gameObject.AddComponent<AudioLowPassFilter>();low.cutoffFrequency=110;low.lowpassResonanceQ=1;
   outs[Direct]=Create("Estate PA direct",Vector3.zero,true);outs[Air]=Create("Estate PA air",Vector3.zero,true);outs[Slap]=Create("Estate PA echo",Vector3.zero,true);
   var info=link.VoiceInfo;channels=Mathf.Max(1,info.Channels);rate=info.SamplingRate;chain.Reset();
   var o=new UnityAudioOut(outs[0],speaker.PlayDelayConfig,new PALogger(),"cabaret-pa",false);o.Start(info.SamplingRate,info.Channels,info.FrameDurationSamples);
   for(int i=1;i<n;i++){outs[i].clip=outs[0].clip;outs[i].loop=true;outs[i].timeSamples=outs[0].timeSamples;outs[i].Play();}
   for(int i=0;i<Hall.Length;i++)if(Hall[i].delay>0){var d=delays[i]=outs[i].gameObject.AddComponent<AudioEchoFilter>();d.delay=delaySet[i]=Hall[i].delay;d.decayRatio=0;d.wetMix=1;d.dryMix=0;d.enabled=Delays;}
   // Out of doors: what comes through the doors and the glass, muffled with distance (Estate), and the estate's answer
   // to it. The answer is a dark diffuse tail with the near walls' early reflections, half spread round the listener
   // (air), and one slap-back 120 ms late from the buildings and trees on the far side of the listener (echo).
   directTone=outs[Direct].gameObject.AddComponent<AudioLowPassFilter>();directTone.cutoffFrequency=tone;
   airTone=outs[Air].gameObject.AddComponent<AudioLowPassFilter>();airTone.cutoffFrequency=tone*.55f;
   var room=outs[Air].gameObject.AddComponent<AudioReverbFilter>();room.reverbPreset=AudioReverbPreset.User;room.dryLevel=-10000;room.room=0;room.roomHF=-1200;room.roomLF=0;
   room.decayTime=1.6f;room.decayHFRatio=.45f;room.reflectionsLevel=-200;room.reflectionsDelay=.06f;room.reverbLevel=-400;room.reverbDelay=.05f;room.hfReference=2500;room.lfReference=250;room.diffusion=80;room.density=80;
   outs[Air].spatialBlend=.5f;outs[Air].spread=180;
   var late=outs[Slap].gameObject.AddComponent<AudioEchoFilter>();late.delay=120;late.decayRatio=0;late.wetMix=1;late.dryMix=0;
   slapTone=outs[Slap].gameObject.AddComponent<AudioLowPassFilter>();slapTone.cutoffFrequency=tone*.7f;outs[Slap].spread=60;
   output=o;Debug.Log("[Starlight Cabaret] Hall PA on: "+n+" loudspeakers from one buffer of "+outs[0].clip.samples+" samples, "+(music?"music":"speech")+" processing; delays set "+delaySet[Hall.Length-1].ToString("F3")+" ms, read back "+delays[Hall.Length-1].delay.ToString("F3"));
  }
  void Close(){var o=output;output=null;for(int i=1;i<outs.Length;i++)if(outs[i])outs[i].Stop();o.Stop();foreach(var a in outs)if(a)Destroy(a.gameObject);outs=null;Debug.Log("[Starlight Cabaret] Hall PA off");}
  // Every speaker reads the front left's clip at its playing position. Two readings a mixer block apart differ for a
  // frame; a speaker still out of step three frames running is put back. A bigger difference is the front left's
  // buffer jumping to keep its delay and is followed at once: at 15 frames a second three frames are 200 ms of every
  // loudspeaker playing a different moment (heard as a doubled voice, and the hall's measurements fall apart).
  void Keep(){var master=outs[0];if(!master.isPlaying)return;int at=master.timeSamples,len=master.clip?master.clip.samples:0;
   for(int i=1;i<outs.Length;i++){var a=outs[i];if(!a.isPlaying){a.timeSamples=at;a.Play();continue;}int d=Mathf.Abs(a.timeSamples-at);if(len>0)d=Mathf.Min(d,len-d);
    if(d==0){slips[i]=0;continue;}if(d<=2048&&++slips[i]<3)continue;a.timeSamples=master.timeSamples;slips[i]=0;Resyncs++;}}
  void Level(int i,float want){level[i]=Mathf.Lerp(level[i],want,1-Mathf.Exp(-Time.unscaledDeltaTime/.12f));if(want<=0&&level[i]<.001f)level[i]=0;outs[i].volume=level[i];outs[i].priority=level[i]>0?16:255;}
  internal void Frame(int actor){if(!avatar)return;var speaker=GetComponent<Speaker>();
   bool stage=StageRoles.Amplified(actor),active=(stage||StageRoles.OnAir(actor))&&!avatar.mute;float heard=Mathf.Clamp01(gain*Trim);
   var ears=Ears();var p=ears?ears.position-CabaretPlugin.Origin:new Vector3(0,1.6f,0);float inside=Inside(p);
   // Whoever holds the stage is also heard from where they stand, a little, in the hall; a room on the air is too far to be.
   avatar.volume=stage?heard*.35f*inside:heard;
   // Keep proximity conversations at their pre-2.19 distance law. The new hall curve combined with
   // mixer attenuation made ordinary players 6-10 dB quieter at normal conversation distances.
   // Only the stage performer's quiet direct voice keeps the hall curve; their PA remains unchanged.
   if(voiceReference)voiceReference.Gain=!stage&&avatar.outputAudioMixerGroup?NativeVoiceReference.DefaultMixerLoss:1;
   var law=stage&&inside>.5f?AudioRolloffMode.Custom:AudioRolloffMode.Linear;if(avatar.rolloffMode!=law)avatar.rolloffMode=law;
   idle=active?0:idle+Time.unscaledDeltaTime;
   // The DJ's music is processed as music; the host and a room on the air as speech (the probe can ask for either).
   music=ProfileOverride!=0?ProfileOverride==2:(string)StageRoles.Player(actor)?["role"]?["kind"]=="dj";
   // Tap the avatar's playback at the listener, after network buffering.
   // On older servers the desk position and DJ role are the available cues.
   bool playing=music&&stage&&active;
   if(playing&&DjDeck.ServerShowsTrack){
    var track=NativeCabaretClient.World["stage_roles"]["dj_track"] as JObject;
    playing=(int?)track?["actor"]==actor&&((int?)track?["decks"]??0)!=0;
   }
   if(!playing)voiceReference.Meter=null;
   else if(voiceReference.Meter==null)voiceReference.Meter=new DjBeat(AudioSettings.outputSampleRate);
   if(output==null){if(!active||speaker.RemoteVoice==null)return;Open(speaker);}
   else if(idle>6){Close();return;}
   output.Service();Keep();
   float programme=active?heard*(stage?1f:.75f):0,outside=(1-inside)*(InWing()?0:1);
   for(int i=0;i<Hall.Length;i++){outs[i].transform.position=CabaretPlugin.Origin+Hall[i].at;Level(i,programme*Hall[i].gain*inside);
    if(delays[i]){float want=DelayOverride!=null?DelayOverride[i]:Hall[i].delay;bool on=Delays&&want>0;if(delays[i].enabled!=on)delays[i].enabled=on;if(on&&delaySet[i]!=want)delays[i].delay=delaySet[i]=want;}}
   outs[Sub].transform.position=CabaretPlugin.Origin+SubAt;Level(Sub,programme*SubGain*inside);
   Estate(p,out var from,out float direct,out float air,out float slap,out float cutoff,out float spread);
   // Out of doors the law above is the level (Lift, on the signal, puts back what the volumes leave out). 2.18 stopped
   // it at a volume of 1, which near the back door held the whole way from the door into the lobby (the DJ is at about
   // 1.4 there: the door and the glass both carry, so the lobby stays as loud as the doorway, measured).
   Level(Direct,programme*direct*outside/Lift);Level(Air,programme*air*outside/Lift);Level(Slap,programme*slap*outside/Lift);
   outs[Direct].transform.position=outs[Air].transform.position=CabaretPlugin.Origin+from;outs[Direct].spread=spread;
   // The slap-back comes from beyond the listener, away from the building.
   var away=p-from;away.y=0;outs[Slap].transform.position=CabaretPlugin.Origin+p+(away.sqrMagnitude>.01f?away.normalized:Vector3.back)*25+Vector3.up*2;
   tone=Mathf.Exp(Mathf.Lerp(Mathf.Log(tone),Mathf.Log(cutoff),1-Mathf.Exp(-Time.unscaledDeltaTime/.25f)));directTone.cutoffFrequency=tone;airTone.cutoffFrequency=Mathf.Max(220,tone*.55f);slapTone.cutoffFrequency=Mathf.Max(220,tone*.7f);
  }
  // A voice in the hall: full up to 2 m, then 3 dB less each doubling of the distance (a room's direct sound falls 6 dB
  // a doubling, its reverberation not at all; between the two), 9 dB down at 16 m and gone at the old 28 m. 2.17's
  // straight line lost only 2.4 dB from 1.5 to 8 m: a voice across the hall was as loud as the neighbour's.
  internal static readonly AnimationCurve RoomLaw=MakeLaw();
  static float Law(float d)=>d<=2?1:d<=16?Mathf.Sqrt(2/d):Mathf.Sqrt(2/16f)*(28-d)/12;
  static AnimationCurve MakeLaw(){var keys=new Keyframe[29];for(int i=0;i<keys.Length;i++){float d=i,x=d/28,h=.01f;float slope=(Law(Mathf.Min(28,d+h))-Law(Mathf.Max(0,d-h)))/(Mathf.Min(28,d+h)-Mathf.Max(0,d-h))*28;keys[i]=new Keyframe(x,Law(d),slope,slope);}return new AnimationCurve(keys);}
  internal static Transform Ears(){var follow=AudioListenerFollow.instance;if(follow)return follow.transform;var cam=Camera.main;return cam?cam.transform:null;}
  static float Smooth(float a,float b,float x){float t=Mathf.Clamp01((x-a)/(b-a));return t*t*(3-2*t);}
  /// 1 inside the conservatory, 0 outside; across the back door the change takes a metre.
  internal static float Inside(Vector3 p)=>Smooth(7.5f,7f,Mathf.Abs(p.x))*Smooth(7.9f,6.7f,Mathf.Abs(p.z))*Smooth(7.3f,6.7f,p.y);
  /// The lobby between the hall's back door and the courtyard's door.
  internal static bool InLobby(Vector3 p)=>Mathf.Abs(p.x)<5&&p.z<-7.45f&&p.z>-14f&&p.y<6;
  internal static bool InWing(){var wing=StageRoles.Mine?["wing"];return wing!=null&&wing.Type==JTokenType.Integer;}
  static readonly Vector3 HallDoor=new Vector3(0,1.6f,-7.45f),YardDoor=new Vector3(0,1.6f,-14f);
  // Out of doors the hall is heard two ways: through its back door, the lobby behind it and the lobby's door to the
  // courtyard (bright, loudest in front of that door), and through the conservatory glass (dull, quieter). Each
  // falls off with the length of its way, about 4.5 dB a doubling, and loses its top the further it goes; the
  // listener hears the louder way more (energy-weighted). The estate's answer falls off more slowly, so far away it
  // is more echo than music, as a building's music is heard across a garden; there is none in the lobby, and the
  // slap-back needs room to come back from. 1.7 makes the open door as loud as the hall just inside it (measured).
  internal static void Estate(Vector3 p,out Vector3 from,out float direct,out float air,out float slap,out float cutoff,out float spread){
   float doorWay,open;Vector3 door;
   if(InLobby(p)){doorWay=Vector3.Distance(p,HallDoor);door=HallDoor;open=1;}
   else{var away=p-YardDoor;float beyond=away.magnitude;doorWay=6.55f+beyond;door=Vector3.Lerp(HallDoor,YardDoor,Smooth(1,6,beyond));open=Mathf.Lerp(.2f,1,Smooth(-.2f,.6f,-away.z/Mathf.Max(.01f,beyond)));}
   var pane=new Vector3(Mathf.Clamp(p.x,-7.45f,7.45f),Mathf.Clamp(p.y,0,6.9f),Mathf.Clamp(p.z,-7.45f,7.45f));float glassWay=Vector3.Distance(p,pane);
   float d=open*Fall(doorWay),g=.4f*Fall(glassWay),e=Mathf.Max(d*d+g*g,1e-8f);
   direct=1.7f*Mathf.Sqrt(e);from=(door*d*d+pane*g*g)/e;
   cutoff=Mathf.Exp((d*d*Mathf.Log(Top(9000*(.35f+.65f*open),doorWay))+g*g*Mathf.Log(Top(1700,glassWay)))/e);
   float near=Mathf.Min(doorWay,glassWay);air=1.7f*.38f*Mathf.Pow(2.5f/Mathf.Max(near,2.5f),.3f)*Smooth(1.5f,8,near);slap=.35f*direct*Smooth(4,12,near);spread=110*(1-Smooth(3,25,near));
  }
  static float Fall(float way)=>Mathf.Pow(2.5f/Mathf.Max(way,2.5f),.75f);
  static float Top(float hz,float way)=>Mathf.Max(280,hz*Mathf.Pow(2.5f/Mathf.Max(way,2.5f),.7f));
  void OnDestroy(){if(link!=null)link.FloatFrameDecoded-=FrameDecoded;link=null;var o=output;output=null;o?.Stop();}

  // The PA's processing for one voice, on the decoder thread, once, before the loudspeakers' shared buffer. Speech: a
  // high-pass at 95 Hz (24 dB an octave: handling, breath and wind rumble, which the room would only boom with), a
  // little less low-mid (2 dB at 280 Hz, where the hall's own warmth builds up) and a little more presence (2.5 dB at
  // 3.2 kHz, the consonants). Music (the DJ): only a 28 Hz high-pass. Then a slow leveller that follows turns, not
  // syllables (about 3 s to come up, under 1 s to come down: a quiet microphone and a loud one end up near the same
  // level, never more than 12 dB up or 10 down for speech, 10 up or 8 down for music, and nothing is raised while nobody
  // speaks), a compressor (an even level inside a phrase), a peak limiter at 0.69 and the PA's lift (+3 dB, Lift), so
  // peaks end at 0.97: the loudspeakers' copies add up at some seats (by up to 2.4 times at the back), and nothing may
  // clip there. Detectors run on 1 ms blocks.
  internal sealed class Chain {
   struct Biquad {public float b0,b1,b2,a1,a2,z1,z2;
    public float Run(float x){float y=b0*x+z1;z1=b1*x-a1*y+z2;z2=b2*x-a2*y;return y;}
    public static Biquad HighPass(float fs,float f,float q){double w=2*Math.PI*f/fs,c=Math.Cos(w),al=Math.Sin(w)/(2*q),a0=1+al;return new Biquad{b0=(float)((1+c)/2/a0),b1=(float)(-(1+c)/a0),b2=(float)((1+c)/2/a0),a1=(float)(-2*c/a0),a2=(float)((1-al)/a0)};}
    public static Biquad Peak(float fs,float f,float q,float db){double w=2*Math.PI*f/fs,c=Math.Cos(w),al=Math.Sin(w)/(2*q),A=Math.Pow(10,db/40),a0=1+al/A;return new Biquad{b0=(float)((1+al*A)/a0),b1=(float)(-2*c/a0),b2=(float)((1-al*A)/a0),a1=(float)(-2*c/a0),a2=(float)((1-al/A)/a0)};}}
   /// Off: only the filters (the probe measures the room with a constant-level sweep).
   internal static bool Dynamics=true;
   readonly Biquad[,] eq=new Biquad[2,4];int stages;bool asMusic,ready;float fs;
   double levelMs,levelDb,compEnv=-90,limit=1,gainNow=1;
   // Meters for the probe: since the last Take, in and out.
   internal double InSquares,OutSquares;internal float InPeak,OutPeak;internal long Count;internal float Leveller=>(float)levelDb;
   internal void Reset(){ready=false;}
   void Setup(bool music,float rate){asMusic=music;fs=rate;ready=true;levelMs=0;levelDb=0;compEnv=-90;limit=1;gainNow=1;
    for(int c=0;c<2;c++){if(music){eq[c,0]=Biquad.HighPass(fs,28,.7071f);stages=1;}
     else{eq[c,0]=Biquad.HighPass(fs,95,.5412f);eq[c,1]=Biquad.HighPass(fs,95,1.3066f);eq[c,2]=Biquad.Peak(fs,280,1,-2);eq[c,3]=Biquad.Peak(fs,3200,.9f,2.5f);stages=4;}}}
   internal void Run(float[] src,float[] dst,int channels,int rate,bool music){
    if(!ready||music!=asMusic||rate!=fs)Setup(music,rate);channels=Mathf.Clamp(channels,1,2);
    // music: target -17 dBFS, +10/-8 dB, slower down; speech: -20 dBFS, +12/-10 dB
    float target=asMusic?-17:-20,up=asMusic?10:12,down=asMusic?8:10,gate=asMusic?-50:-48,threshold=asMusic?-12:-16,ratio=asMusic?1.8f:3,knee=asMusic?8:6,makeup=asMusic?1:3,ceiling=.69f;
    int block=Mathf.Max(1,(int)(fs/1000))*channels;double rise=1-Math.Exp(-.001/3),fall=1-Math.Exp(-.001/(asMusic?1.5:.6)),slow=1-Math.Exp(-.001/.4),att=1-Math.Exp(-.001/.005),rel=1-Math.Exp(-.001/.12),back=1-Math.Exp(-1/(.06*fs));
    for(int s=0;s<src.Length;s+=block){int e=Math.Min(src.Length,s+block);double sq=0;
     for(int i=s;i<e;i++){float x=src[i];int c=channels==2?(i&1):0;for(int k=0;k<stages;k++)x=eq[c,k].Run(x);dst[i]=x;sq+=x*x;float a=Math.Abs(src[i]);if(a>InPeak)InPeak=a;InSquares+=src[i]*src[i];}
     double ms=sq/Math.Max(1,e-s);float g=1;
     if(Dynamics){
      // leveller: the mean square over 0.4 s against the target, moved slowly; held while it is quiet
      levelMs+=(ms-levelMs)*slow;double l=10*Math.Log10(levelMs+1e-12);
      if(l>gate){double want=Math.Max(-down,Math.Min(up,target-l));levelDb+=(want-levelDb)*(want>levelDb?rise:fall);}
      // compressor on the levelled signal: a 5 ms attack, 120 ms release envelope in dB, soft knee
      double inDb=10*Math.Log10(ms+1e-12)+levelDb;compEnv+=(inDb-compEnv)*(inDb>compEnv?att:rel);double over=compEnv-threshold,cut;
      if(over<=-knee/2)cut=0;else if(over>=knee/2)cut=over*(1-1/ratio);else cut=(1-1/ratio)*(over+knee/2)*(over+knee/2)/(2*knee);
      g=(float)Math.Pow(10,(levelDb-cut+makeup)/20);}
     // the gain glides across the block; the limiter takes any peak that would pass the ceiling at once and lets go in 60 ms
     double from=gainNow,step=(g-from)/Math.Max(1,e-s);
     for(int i=s;i<e;i++){double y=dst[i]*(from+=step);if(Dynamics){double a=Math.Abs(y)*limit;if(a>ceiling)limit=ceiling/Math.Abs(y);y*=limit;limit+=(1-limit)*back;}
      float v=(float)Math.Max(-.98,Math.Min(.98,y*Lift));dst[i]=v;float m=Math.Abs(v);if(m>OutPeak)OutPeak=m;OutSquares+=v*(double)v;}
     gainNow=g;Count+=e-s;}}
   /// Mean square in and out, and the peaks, since the last call (dBFS); the probe's view of the levels.
   internal string Take(){double n=Math.Max(1,Count);string r="in "+(10*Math.Log10(InSquares/n+1e-12)).ToString("F1")+" dBFS (peak "+InPeak.ToString("F2")+") out "+(10*Math.Log10(OutSquares/n+1e-12)).ToString("F1")+" dBFS (peak "+OutPeak.ToString("F2")+"), leveller "+levelDb.ToString("F1")+" dB";InSquares=OutSquares=0;InPeak=OutPeak=0;Count=0;return r;}
  }
 }
}
