using Newtonsoft.Json.Linq;
using Photon.Voice;
using Photon.Voice.Unity;
using UnityEngine;
namespace StarlightCabaret {
 // The hall's sound system (2.18). An amplified voice is decoded once into one Photon playback buffer, the front left
 // loudspeaker's; every other loudspeaker in the hall and the sound carried over the estate play that same clip in
 // step with it (one decode, one buffer, many outs: they cannot drift apart). No second capture or uplink, and nothing
 // exists while the voice is not amplified (2.17 kept two buffers for every remote voice, amplified or not).
 internal sealed class StagePA:MonoBehaviour {
  sealed class PALogger:Photon.Voice.ILogger {public Photon.Voice.LogLevel Level=>Photon.Voice.LogLevel.Error;public void Log(Photon.Voice.LogLevel level,string fmt,params object[] args){Debug.LogWarning("[Cabaret PA] "+string.Format(fmt,args));}}
  // Venue-local acoustic centres. The front pair stands on the stage, the surrounds hang at the bronze band on the
  // side posts and the back wall. The surrounds sound 11-30 ms after the front, the right side later than the left:
  // the first arrival keeps the voice on the stage (a cinema delays its surrounds for the same reason), the two ears
  // get different mixtures (the room sounds wide, not one mono point between two speakers), and the spacings are
  // uneven so that the small combs the copies make do not line up into one ringing tone.
  internal static readonly (string name,Vector3 at,float gain,int delay)[] Hall={
   ("front left",new Vector3(-3.8f,1.1f,4.5f),.62f,0),("front right",new Vector3(3.8f,1.1f,4.5f),.62f,0),
   ("side left",new Vector3(-6.96f,2.8f,0),.42f,11),("side right",new Vector3(6.96f,2.8f,0),.42f,16),
   ("side left back",new Vector3(-6.96f,2.8f,-3.66f),.42f,19),("side right back",new Vector3(6.96f,2.8f,-3.66f),.42f,24),
   ("rear left",new Vector3(-4.4f,2.8f,-7.08f),.40f,27),("rear right",new Vector3(4.4f,2.8f,-7.08f),.40f,30)};
  /// Where a wall cabinet faces: into the room.
  internal static Vector3 Facing(Vector3 at)=>Mathf.Abs(at.x)>6?new Vector3(-Mathf.Sign(at.x),0,0):Vector3.forward;
  /// The surround delays (the probe compares them off and other sets); how often a speaker had to be put back in step.
  internal static bool Delays=true;internal static int[] DelayOverride=null;internal static int Resyncs;
  AudioSource avatar;float gain=1,idle,tone=8000;RemoteVoiceLink link;volatile UnityAudioOut output;
  AudioSource[] outs;float[] level;int[] slips;AudioEchoFilter[] delays;AudioLowPassFilter directTone,airTone,slapTone;
  int Direct=>Hall.Length;int Air=>Hall.Length+1;int Slap=>Hall.Length+2;
  /// How much of this voice I am to hear: my own setting for the player times the host's for everybody.
  internal float Trim=1;
  internal void Bind(int actor,AudioSource source){avatar=source;gain=source.volume;}
  AudioSource Create(string label,Vector3 local,bool estate){var go=new GameObject(label);go.transform.SetParent(transform,false);go.transform.position=CabaretPlugin.Origin+local;var a=go.AddComponent<AudioSource>();a.outputAudioMixerGroup=avatar.outputAudioMixerGroup;a.spatialBlend=1;a.dopplerLevel=0;a.priority=255;a.playOnAwake=false;a.volume=0;
   // Out of doors the distance law is this class's own (Estate); in the hall the cabinets fall off gently with distance.
   if(estate){a.rolloffMode=AudioRolloffMode.Custom;a.SetCustomCurve(AudioSourceCurveType.CustomRolloff,AnimationCurve.Constant(0,1,1));a.maxDistance=500;}
   else{a.rolloffMode=AudioRolloffMode.Linear;a.minDistance=4;a.maxDistance=24;}
   return a;}
  // Decoder thread. The buffer copies the frame.
  void FrameDecoded(FrameOut<float> frame){var o=output;if(o==null)return;o.Push(frame.Buf);if(frame.EndOfStream)o.Flush();}
  void Open(Speaker speaker){
   if(link!=speaker.RemoteVoice){if(link!=null)link.FloatFrameDecoded-=FrameDecoded;link=speaker.RemoteVoice;link.FloatFrameDecoded+=FrameDecoded;}
   int n=Hall.Length+3;outs=new AudioSource[n];level=new float[n];slips=new int[n];delays=new AudioEchoFilter[n];
   for(int i=0;i<Hall.Length;i++)outs[i]=Create("Cabaret PA "+Hall[i].name,Hall[i].at,false);
   outs[Direct]=Create("Estate PA direct",Vector3.zero,true);outs[Air]=Create("Estate PA air",Vector3.zero,true);outs[Slap]=Create("Estate PA echo",Vector3.zero,true);
   var info=link.VoiceInfo;var o=new UnityAudioOut(outs[0],speaker.PlayDelayConfig,new PALogger(),"cabaret-pa",false);o.Start(info.SamplingRate,info.Channels,info.FrameDurationSamples);
   for(int i=1;i<n;i++){outs[i].clip=outs[0].clip;outs[i].loop=true;outs[i].timeSamples=outs[0].timeSamples;outs[i].Play();}
   for(int i=0;i<Hall.Length;i++)if(Hall[i].delay>0){var d=delays[i]=outs[i].gameObject.AddComponent<AudioEchoFilter>();d.delay=Hall[i].delay;d.decayRatio=0;d.wetMix=1;d.dryMix=0;d.enabled=Delays;}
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
   output=o;Debug.Log("[Starlight Cabaret] Hall PA on: "+n+" loudspeakers from one buffer of "+outs[0].clip.samples+" samples");
  }
  void Close(){var o=output;output=null;for(int i=1;i<outs.Length;i++)if(outs[i])outs[i].Stop();o.Stop();foreach(var a in outs)if(a)Destroy(a.gameObject);outs=null;Debug.Log("[Starlight Cabaret] Hall PA off");}
  // Every speaker reads the front left's clip at its playing position. Two readings a mixer block apart differ for a
  // frame; a speaker still out of step three frames running is put back.
  void Keep(){var master=outs[0];if(!master.isPlaying)return;int at=master.timeSamples;
   for(int i=1;i<outs.Length;i++){var a=outs[i];if(!a.isPlaying){a.timeSamples=at;a.Play();continue;}if(a.timeSamples==at){slips[i]=0;continue;}if(++slips[i]<3)continue;a.timeSamples=master.timeSamples;slips[i]=0;Resyncs++;}}
  void Level(int i,float want){level[i]=Mathf.Lerp(level[i],want,1-Mathf.Exp(-Time.unscaledDeltaTime/.12f));if(want<=0&&level[i]<.001f)level[i]=0;outs[i].volume=level[i];outs[i].priority=level[i]>0?16:255;}
  internal void Frame(int actor){if(!avatar)return;var speaker=GetComponent<Speaker>();
   bool stage=StageRoles.Amplified(actor),active=(stage||StageRoles.OnAir(actor))&&!avatar.mute;float heard=Mathf.Clamp01(gain*Trim);
   var ears=Ears();var p=ears?ears.position-CabaretPlugin.Origin:new Vector3(0,1.6f,0);float inside=Inside(p);
   // Whoever holds the stage is also heard from where they stand, a little, in the hall; a room on the air is too far to be.
   avatar.volume=stage?heard*.35f*inside:heard;
   idle=active?0:idle+Time.unscaledDeltaTime;
   if(output==null){if(!active||speaker.RemoteVoice==null)return;Open(speaker);}
   else if(idle>6){Close();return;}
   output.Service();Keep();
   float programme=active?heard*(stage?1f:.75f):0,outside=(1-inside)*(InWing()?0:1);
   for(int i=0;i<Hall.Length;i++){outs[i].transform.position=CabaretPlugin.Origin+Hall[i].at;Level(i,programme*Hall[i].gain*inside);
    if(delays[i]){int want=DelayOverride!=null?DelayOverride[i]:Hall[i].delay;bool on=Delays&&want>0;if(delays[i].enabled!=on)delays[i].enabled=on;if(on&&Mathf.Abs(delays[i].delay-want)>.5f)delays[i].delay=want;}}
   Estate(p,out var from,out float direct,out float air,out float slap,out float cutoff,out float spread);
   Level(Direct,programme*direct*outside);Level(Air,programme*air*outside);Level(Slap,programme*slap*outside);
   outs[Direct].transform.position=outs[Air].transform.position=CabaretPlugin.Origin+from;outs[Direct].spread=spread;
   // The slap-back comes from beyond the listener, away from the building.
   var away=p-from;away.y=0;outs[Slap].transform.position=CabaretPlugin.Origin+p+(away.sqrMagnitude>.01f?away.normalized:Vector3.back)*25+Vector3.up*2;
   tone=Mathf.Exp(Mathf.Lerp(Mathf.Log(tone),Mathf.Log(cutoff),1-Mathf.Exp(-Time.unscaledDeltaTime/.25f)));directTone.cutoffFrequency=tone;airTone.cutoffFrequency=Mathf.Max(220,tone*.55f);slapTone.cutoffFrequency=Mathf.Max(220,tone*.7f);
  }
  static Transform Ears(){var follow=AudioListenerFollow.instance;if(follow)return follow.transform;var cam=Camera.main;return cam?cam.transform:null;}
  static float Smooth(float a,float b,float x){float t=Mathf.Clamp01((x-a)/(b-a));return t*t*(3-2*t);}
  /// 1 inside the conservatory, 0 outside; across the back door the change takes a metre.
  internal static float Inside(Vector3 p)=>Smooth(7.5f,7f,Mathf.Abs(p.x))*Smooth(7.9f,6.7f,Mathf.Abs(p.z))*Smooth(7.3f,6.7f,p.y);
  static bool InWing(){var wing=StageRoles.Mine?["wing"];return wing!=null&&wing.Type==JTokenType.Integer;}
  static readonly Vector3 HallDoor=new Vector3(0,1.6f,-7.45f),YardDoor=new Vector3(0,1.6f,-14f);
  // Out of doors the hall is heard two ways: through its back door, the lobby behind it and the lobby's door to the
  // courtyard (bright, loudest in front of that door), and through the conservatory glass (dull, quieter). Each
  // falls off with the length of its way, about 4.5 dB a doubling, and loses its top the further it goes; the
  // listener hears the louder way more (energy-weighted). The estate's answer falls off more slowly, so far away it
  // is more echo than music, as a building's music is heard across a garden; there is none in the lobby, and the
  // slap-back needs room to come back from. 1.7 makes the open door as loud as the hall just inside it (measured).
  internal static void Estate(Vector3 p,out Vector3 from,out float direct,out float air,out float slap,out float cutoff,out float spread){
   float doorWay,open;Vector3 door;
   if(Mathf.Abs(p.x)<5&&p.z<-7.45f&&p.z>-14f){doorWay=Vector3.Distance(p,HallDoor);door=HallDoor;open=1;}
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
 }
}
