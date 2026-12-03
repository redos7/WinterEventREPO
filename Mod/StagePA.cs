using Photon.Voice;
using Photon.Voice.Unity;
using UnityEngine;
namespace StarlightCabaret {
 // Fan out the existing decoded Photon voice through its maintained playback
 // buffers. No second capture, extra uplink, or avatar-output feedback loop.
 internal sealed class StagePA:MonoBehaviour {
  AudioSource avatar,left,right;UnityAudioOut leftOut,rightOut;RemoteVoiceLink link;float gain=1;
  sealed class PALogger:Photon.Voice.ILogger {public Photon.Voice.LogLevel Level=>Photon.Voice.LogLevel.Error;public void Log(Photon.Voice.LogLevel level,string fmt,params object[] args){Debug.LogWarning("[Cabaret PA] "+string.Format(fmt,args));}}
  /// How much of this voice I am to hear: my own setting for the player times the host's for everybody.
  internal float Trim=1;
  internal void Bind(int actor,AudioSource source){avatar=source;gain=source.volume;}
  AudioSource Create(string label,Vector3 local){var go=new GameObject(label);go.transform.SetParent(transform,false);go.transform.position=CabaretPlugin.Origin+local;var a=go.AddComponent<AudioSource>();a.outputAudioMixerGroup=avatar.outputAudioMixerGroup;a.spatialBlend=1;a.minDistance=4;a.maxDistance=24;a.rolloffMode=AudioRolloffMode.Linear;a.dopplerLevel=0;a.priority=16;a.playOnAwake=false;a.volume=0;return a;}
  void FrameDecoded(FrameOut<float> frame){leftOut?.Push(frame.Buf);rightOut?.Push(frame.Buf);if(frame.EndOfStream){leftOut?.Flush();rightOut?.Flush();}}
  internal void Frame(int actor){if(!avatar)return;var speaker=GetComponent<Speaker>();if(link==null&&speaker.RemoteVoice!=null){
    left=Create("Cabaret PA left",new Vector3(-3.8f,1.1f,4.5f));right=Create("Cabaret PA right",new Vector3(3.8f,1.1f,4.5f));
    leftOut=new UnityAudioOut(left,speaker.PlayDelayConfig,new PALogger(),"cabaret-left",false);rightOut=new UnityAudioOut(right,speaker.PlayDelayConfig,new PALogger(),"cabaret-right",false);
    link=speaker.RemoteVoice;var info=link.VoiceInfo;leftOut.Start(info.SamplingRate,info.Channels,info.FrameDurationSamples);rightOut.Start(info.SamplingRate,info.Channels,info.FrameDurationSamples);link.FloatFrameDecoded+=FrameDecoded;
   }
   if(link==null)return;leftOut.Service();rightOut.Service();bool stage=StageRoles.Amplified(actor),active=stage||StageRoles.OnAir(actor);float hall=0;
   if(Camera.main){var p=Camera.main.transform.position-CabaretPlugin.Origin;hall=Mathf.Clamp01((6.7f-Mathf.Abs(p.x))*2)*Mathf.Clamp01((8.2f-Mathf.Abs(p.z))*2)*Mathf.Clamp01((5.7f-p.y)*2);}
   // Whoever holds the stage is also heard from where they stand, a little; a room on the air is too far to be.
   float heard=Mathf.Clamp01(gain*Trim);left.volume=right.volume=active&&!avatar.mute?heard*(stage?.8f:.6f)*hall:0;avatar.volume=stage?heard*.35f:heard;
   left.transform.position=CabaretPlugin.Origin+new Vector3(-3.8f,1.1f,4.5f);right.transform.position=CabaretPlugin.Origin+new Vector3(3.8f,1.1f,4.5f);
  }
  void OnDestroy(){if(link!=null)link.FloatFrameDecoded-=FrameDecoded;leftOut?.Stop();rightOut?.Stop();link=null;}
 }
}
