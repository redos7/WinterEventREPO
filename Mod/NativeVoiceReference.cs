using UnityEngine;
namespace StarlightCabaret {
 // Ordinary proximity speech used to bypass the game's mixer. Routing it through the voice bus in 2.19
 // inserted the default master (-3 dB) and voice (-3 dB) levels, without the reference-level compensation
 // already provided to the PA. Restore that dry-speech reference before the mixer, not by changing either
 // user slider. The mixer still applies master/voice volume, mute and the room's reverb normally.
 // This is NOT microphone AGC: no capture/network samples, DJ mix, PA buffer or screen audio are changed.
 internal sealed class NativeVoiceReference:MonoBehaviour {
  internal const float DefaultMixerLoss=1.9952623f; // +6 dB, the two default -3 dB buses
  internal volatile float Gain=1;
  internal volatile DjBeat Meter;
  float applied=1;
  void OnAudioFilterRead(float[] data,int channels){
   Meter?.Read(data,channels,1);
   float wanted=Gain;if(wanted==1&&applied==1)return;
   int width=channels>0?channels:1,frames=data.Length/width;if(frames==0)return;
   float step=(wanted-applied)/frames;
   // A role/bus change glides over one DSP block; never step the waveform in the middle of a syllable.
   for(int i=0;i<data.Length;i+=width){applied+=step;for(int c=0;c<width&&i+c<data.Length;c++)data[i+c]*=applied;}
   applied=wanted;
  }
 }
}
