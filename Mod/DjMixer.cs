using System;
using System.Diagnostics;
using Photon.Voice;
using UnityEngine;
using Debug=UnityEngine.Debug;

namespace StarlightCabaret
{
    // The DJ desk's sound (2.19): two decks, the crossfader, the microphone over the music and a limiter, mixed here
    // into the one stream the DJ's voice sends: 48 kHz stereo, one Opus encode at the music bitrate, as a track alone
    // went out in 2.18. Up to 2.18 a track replaced the microphone; now the DJ talks over the music and the music
    // steps back while they do (ducking). It all runs on the main thread: Unity reads a clip (GetData) nowhere else.
    // The mix keeps its own clock (a stopwatch), so the decks play on whether or not the voice is taking the sound.
    internal sealed class DjMixer
    {
        internal const int Rate=48000,Block=960; // 20 ms, the voice's frame
        internal const float Ceiling=.891f;       // -1 dBFS: room for the codec's own overshoot
        internal static DjMixer Live;
        internal readonly DjBeat Beat = new DjBeat(Rate);
        internal sealed class Deck
        {
            internal AudioClip Clip;internal double Position;internal bool Playing,Ended;internal double CuePoint;internal float Peak;
            float[] read=new float[0];
            internal float Length=>Clip?Clip.length:0;
            internal double Seconds{get=>Clip?Position/Clip.frequency:0;set{if(Clip)Position=Math.Max(0,Math.Min(value*Clip.frequency,Clip.samples-1));Ended=false;}}
            /// Adds n frames of this deck, resampled to 48 kHz stereo and times gain, into mix (interleaved), and moves on.
            internal void Render(float[] mix,int n,float gain)
            {
                Peak=0;if(!Clip||!Playing)return;
                int ch=Clip.channels,total=Clip.samples;double step=Clip.frequency/(double)Rate;
                long first=(long)Math.Floor(Position)-1;int need=(int)Math.Ceiling(n*step)+4;
                if(read.Length!=need*ch)read=new float[need*ch];
                // GetData wraps round past the end and cannot begin before 0: what lies outside the track is silence.
                long from=Math.Max(0,first),to=Math.Min(total,first+need);
                if(to<=from)Array.Clear(read,0,read.Length);
                else if(from==first&&to==first+need)Clip.GetData(read,(int)from);
                else{Array.Clear(read,0,read.Length);var part=new float[(int)(to-from)*ch];Clip.GetData(part,(int)from);Array.Copy(part,0,read,(int)(from-first)*ch,part.Length);}
                float pk=0;
                for(int i=0;i<n;i++)
                {
                    double p=Position+i*step-first;int k=(int)p;float t=(float)(p-k);
                    for(int c=0;c<2;c++)
                    {
                        int s=c<ch?c:0;float v=Hermite(read[(k-1)*ch+s],read[k*ch+s],read[(k+1)*ch+s],read[(k+2)*ch+s],t);
                        float a=v<0?-v:v;if(a>pk)pk=a;mix[i*2+c]+=v*gain;
                    }
                }
                Peak=pk;Position+=n*step;
                if(Position>=total){Position=total;Playing=false;Ended=true;}
            }
            // 4-point Hermite: a track at 44.1 kHz comes out at 48 without the dull top of a straight line between samples.
            static float Hermite(float y0,float y1,float y2,float y3,float t){float c1=.5f*(y2-y0),c2=y0-2.5f*y1+2f*y2-.5f*y3,c3=.5f*(y3-y0)+1.5f*(y1-y2);return ((c3*t+c2)*t+c1)*t+y1;}
        }
        internal readonly Deck A=new Deck(),B=new Deck();
        internal Deck this[int i]=>i==0?A:B;
        // The desk's controls, 0..1. Music and microphone have the sliders' square law (half way is -12 dB);
        // the microphone's slider goes to +12 dB, as a quiet microphone needs it.
        internal float Fader,MusicLevel=.8f,MicLevel=.5f,DuckDb=12;internal bool MicOn=true;
        /// Whether the game lets the microphone through now (not muted, push-to-talk held when that is the setting).
        internal bool MicAllowed=true;
        internal static float MusicGain(float level)=>level*level;
        internal static float MicGain(float level)=>4*level*level;
        /// The crossfader's law: constant power, so a mix in the middle is as loud as either deck alone.
        internal static float FaderGain(int deck,float fader)=>deck==0?Mathf.Cos(fader*Mathf.PI/2):Mathf.Sin(fader*Mathf.PI/2);
        // ---- meters (of the last block), for the desk and the booth
        internal float OutPeak,OutRms,MicPeak,MusicPeak,Reduction=1,Ducked=1;internal float ClippedAt=-100;internal bool Talking;
        /// (2.30) A host is speaking over the hall's speakers (set every frame by DjDeck.Tick from what this client hears):
        /// the music goes down as for the DJ's own microphone, by the same depth, with the same hold and return. One envelope
        /// for both, so the DJ and a host speaking together duck it once. HostDucking: the music is down for a host now.
        internal volatile bool HostTalking;internal bool HostDucking;
        internal long Blocks,Sent,MicUnderruns;
        /// Something to send: a deck playing or the microphone open.
        internal bool Busy=>A.Playing||B.Playing||MicOn&&MicAllowed&&mic.Running;
        internal bool Playing=>A.Playing||B.Playing;

        readonly Stopwatch clock=Stopwatch.StartNew();double produced;
        readonly float[] mix=new float[Block*2],micBlock=new float[Block],outBlock=new float[Block*2];
        internal float[] LastBlock=>outBlock;
        internal void Pump()
        {
            mic.Poll();
            double due=clock.ElapsedTicks*(double)Rate/Stopwatch.Frequency;
            // After a long stall (a loading screen) the lost time is not sent as one burst: it is skipped.
            if(due-produced>Rate/2)produced=due-Block;
            while(due-produced>=Block){RenderBlock();produced+=Block;}
        }

        // ---- the microphone, under the decks
        readonly DjMic mic=new DjMic();
        float micTried=-10;
        /// The desk's microphone on this device; started again if the device was taken from it (the recorder lets go
        /// of its own microphone a moment after the desk's source takes over).
        internal void MicDevice(string device){if((mic.Device!=device||!mic.Recording)&&Time.unscaledTime-micTried>1){micTried=Time.unscaledTime;mic.Start(device);}}
        internal void MicStop()=>mic.Stop();
        internal bool HasMicrophone=>mic.Running;
        /// One block of the microphone (mono, 48 kHz). False when there is none. The probe stands a voice in here.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static bool MicInput(DjMixer mixer,float[] into)=>mixer.mic.Take(into);

        float micEnv,micGainNow,holdLeft,hostHold,limitGain=1;
        readonly float[] want=new float[Block+LookAhead+1];readonly float[] delayL=new float[LookAhead],delayR=new float[LookAhead];
        const int LookAhead=48; // 1 ms: the limiter sees a peak coming
        void RenderBlock()
        {
            float music=MusicGain(MusicLevel);
            bool open=MicOn&&MicAllowed&&MicInput(this,micBlock);
            // Nothing playing and the microphone shut and faded: silence, without the work (the desk runs all evening).
            if(!A.Playing&&!B.Playing&&!open&&micGainNow<1e-4f&&limitGain>.9999f)
            {
                Array.Clear(outBlock,0,outBlock.Length);Array.Clear(delayL,0,LookAhead);Array.Clear(delayR,0,LookAhead);for(int i=0;i<want.Length;i++)want[i]=1;
                A.Peak=B.Peak=0;OutPeak=OutRms=MicPeak=MusicPeak=0;Reduction=1;Ducked=1;holdLeft=0;hostHold=0;micEnv=0;Talking=false;HostDucking=false;micGainNow=0;Blocks++;Send();return;
            }
            Array.Clear(mix,0,mix.Length);
            A.Render(mix,Block,FaderGain(0,Fader));B.Render(mix,Block,FaderGain(1,Fader));
            // Take the cue before the microphone, ducking and limiter.
            Beat.Read(mix, 2, music);
            MusicPeak=Math.Max(A.Peak*FaderGain(0,Fader),B.Peak*FaderGain(1,Fader))*music;
            if(!open)Array.Clear(micBlock,0,Block);
            float micTarget=open?MicGain(MicLevel):0,duckTo=Mathf.Pow(10,-DuckDb/20);
            // Time constants per sample: the microphone's switch 10 ms; the speech follower 5 ms up and 120 ms down;
            // the music goes down in 40 ms when the DJ starts to speak and comes back over 400 ms, 350 ms after they stop.
            const float micRamp=1-0.99792f,envUp=1-.99584f,envDown=1-.99983f,duckDown=1-.99948f,duckUp=1-.99995f,hold=.35f*Rate;
            const float threshold=.02f; // -34 dBFS after the microphone's gain: speech, not breath or a far room
            float peakIn=0,peakOut=0,peakMic=0,lowest=1;double squares=0;bool talking=false,host=HostTalking;
            for(int i=0;i<Block;i++)
            {
                micGainNow+=(micTarget-micGainNow)*micRamp;
                float m=micBlock[i]*micGainNow,am=m<0?-m:m;if(am>peakMic)peakMic=am;
                micEnv+=(am-micEnv)*(am>micEnv?envUp:envDown);
                if(micEnv>threshold){holdLeft=hold;talking=true;}else if(holdLeft>0)holdLeft--;
                if(host)hostHold=hold;else if(hostHold>0)hostHold--;
                float duckTarget=holdLeft>0||hostHold>0?duckTo:1;Ducked+=(duckTarget-Ducked)*(duckTarget<Ducked?duckDown:duckUp);
                float g=music*Ducked,l=mix[i*2]*g+m,r=mix[i*2+1]*g+m;mix[i*2]=l;mix[i*2+1]=r;
                float al=l<0?-l:l,ar=r<0?-r:r,pk=al>ar?al:ar;if(pk>peakIn)peakIn=pk;
                want[LookAhead+i]=pk>Ceiling?Ceiling/pk:1;
            }
            Talking=talking||holdLeft>0;HostDucking=host||hostHold>0;
            // The limiter: a peak is seen a millisecond before it goes out (the signal is delayed by that much), the gain
            // is down within it (0.2 ms), and comes back over 150 ms. A hard stop at the ceiling catches what is left.
            const float atk=.099f,rel=1-.99986f;
            for(int i=0;i<Block;i++)
            {
                float w=1;for(int j=i;j<=i+LookAhead;j++)if(want[j]<w)w=want[j];
                limitGain+=(w-limitGain)*(w<limitGain?atk:rel);if(limitGain<lowest)lowest=limitGain;
                float l=i<LookAhead?delayL[i]:mix[(i-LookAhead)*2],r=i<LookAhead?delayR[i]:mix[(i-LookAhead)*2+1];
                l*=limitGain;r*=limitGain;if(l>Ceiling)l=Ceiling;else if(l<-Ceiling)l=-Ceiling;if(r>Ceiling)r=Ceiling;else if(r<-Ceiling)r=-Ceiling;
                outBlock[i*2]=l;outBlock[i*2+1]=r;float a=Math.Max(l<0?-l:l,r<0?-r:r);if(a>peakOut)peakOut=a;squares+=l*l+r*r;
            }
            for(int i=0;i<LookAhead;i++){delayL[i]=mix[(Block-LookAhead+i)*2];delayR[i]=mix[(Block-LookAhead+i)*2+1];}
            // The gains wanted for the samples still in the delay line come first in the next block's window.
            Array.Copy(want,Block,want,0,LookAhead);
            OutPeak=peakOut;OutRms=(float)Math.Sqrt(squares/(Block*2));MicPeak=peakMic;Reduction=lowest;
            if(peakIn>1)ClippedAt=Time.unscaledTime;
            Blocks++;Send();
        }

        // ---- the voice takes the mix (DjVoiceSource is the recorder's source while the DJ is at the desk)
        Action<float[]> sink;ObjectFactory<float[],int> buffers;object sinkOwner;
        internal static void Attach(object owner,Action<float[]> callback,ObjectFactory<float[],int> factory){var m=Live;if(m==null)return;m.sinkOwner=owner;m.sink=callback;m.buffers=factory;}
        internal static void Detach(object owner){var m=Live;if(m!=null&&m.sinkOwner==owner){m.sink=null;m.buffers=null;m.sinkOwner=null;}}
        internal bool Attached=>sink!=null;
        void Send()
        {
            if(sink==null)return;
            try{var buf=buffers!=null?buffers.New(outBlock.Length):new float[outBlock.Length];if(buf.Length!=outBlock.Length)buf=new float[outBlock.Length];Array.Copy(outBlock,buf,outBlock.Length);sink(buf);Sent++;}
            catch(Exception e){Debug.LogWarning("[Starlight Cabaret] DJ mix: the voice refused a block: "+e.GetType().Name);sink=null;}
        }
        internal void Dispose(){mic.Stop();sink=null;if(Live==this)Live=null;}
    }

    /// The recorder's source while the DJ is at the desk: the mix, pushed from the main thread a block at a time.
    internal sealed class DjVoiceSource:IAudioPusher<float>
    {
        public int SamplingRate=>DjMixer.Rate;public int Channels=>2;public string Error=>null;
        public void SetCallback(Action<float[]> callback,ObjectFactory<float[],int> bufferFactory)=>DjMixer.Attach(this,callback,bufferFactory);
        public void Dispose()=>DjMixer.Detach(this);
    }

    /// The DJ's microphone, read from Unity's microphone into a short queue at 48 kHz mono. Read in steps of 10 ms so
    /// one buffer serves every read; at most 80 ms waits, so the voice is never late on the music.
    internal sealed class DjMic
    {
        internal string Device{get;private set;}
        AudioClip clip;int last,frequency;double phase;float previous;
        readonly float[] chunk=new float[480],queue=new float[DjMixer.Rate];int head,count;bool primed;
        internal bool Running=>clip;
        internal bool Recording=>clip&&Microphone.IsRecording(Named);
        string Named=>string.IsNullOrEmpty(Device)||Array.IndexOf(Microphone.devices,Device)<0?null:Device;
        internal void Start(string device)
        {
            Stop();Device=device;if(Microphone.devices.Length==0)return;
            string name=string.IsNullOrEmpty(device)||Array.IndexOf(Microphone.devices,device)<0?null:device;
            Microphone.GetDeviceCaps(name,out int min,out int max);frequency=min==0&&max==0?DjMixer.Rate:Mathf.Clamp(DjMixer.Rate,min,max);
            clip=Microphone.Start(name,true,1,frequency);last=0;count=0;primed=false;Device=device;
            if(clip)Debug.Log("[Starlight Cabaret] DJ desk microphone: "+(name??"default")+" at "+frequency+" Hz, "+clip.channels+" ch");
        }
        internal void Stop(){if(clip){string name=string.IsNullOrEmpty(Device)||Array.IndexOf(Microphone.devices,Device)<0?null:Device;Microphone.End(name);UnityEngine.Object.Destroy(clip);}clip=null;count=0;}
        internal void Poll()
        {
            if(!clip)return;string name=string.IsNullOrEmpty(Device)||Array.IndexOf(Microphone.devices,Device)<0?null:Device;
            int pos=Microphone.GetPosition(name),total=clip.samples,ch=clip.channels;if(pos<0)return;
            float[] data=chunk;int step=chunk.Length/ch;
            while((pos-last+total)%total>=step)
            {
                clip.GetData(data,last);last=(last+step)%total;
                // The device's rate to 48 kHz (a straight line is enough for a voice).
                double ratio=frequency/(double)DjMixer.Rate;
                for(int i=0;i<step;i++){float v=data[i*ch];while(phase<1){Push(previous+(v-previous)*(float)phase);phase+=ratio;}phase-=1;previous=v;}
            }
        }
        void Push(float v){if(count==queue.Length){head=(head+1)%queue.Length;count--;}queue[(head+count)%queue.Length]=v;count++;}
        internal bool Take(float[] into)
        {
            if(!clip)return false;int n=into.Length;
            // Start a little behind (30 ms) so the reads, a frame apart, find it ready; never more than 80 ms behind.
            if(!primed){if(count<n*3/2){Array.Clear(into,0,n);return true;}primed=true;}
            while(count>n*4){head=(head+1)%queue.Length;count--;}
            int got=Math.Min(n,count);for(int i=0;i<got;i++)into[i]=queue[(head+i)%queue.Length];head=(head+got)%queue.Length;count-=got;
            if(got<n){Array.Clear(into,got,n-got);primed=false;if(DjMixer.Live!=null)DjMixer.Live.MicUnderruns++;}
            return true;
        }
    }
}
