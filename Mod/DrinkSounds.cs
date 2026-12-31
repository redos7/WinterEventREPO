using System;
using System.Collections.Generic;
using UnityEngine;
namespace StarlightCabaret
{
    // What one hears of a drink that runs: hundreds of small bubbles closing under the surface, each a short falling tone, over
    // a little hiss. Louder with the flow; into a cup the tone climbs as the cup fills (the air above the drink gets shorter);
    // onto a floor or a table it is flatter and duller. Out of a cup nearly tipped over it glugs: air goes in as drink goes out.
    internal sealed class DrinkSounds : IDisposable
    {
        sealed class Voice { internal AudioSource Run,Glug;internal int Source=-1;internal float Heard,Loud,Pitch=1,NextGlug; }
        readonly Voice[] voices=new Voice[3];readonly Transform parent;readonly AudioClip run,pop;readonly AudioClip[] glugs;AudioSource popped;
        internal DrinkSounds(Transform parent,List<UnityEngine.Object> owned)
        {
            this.parent=parent;run=Clip("Running drink",Stream(1.9f,7),owned);glugs=new AudioClip[3];
            pop=Clip("Cork",Popping(77),owned);
            for(int i=0;i<glugs.Length;i++)glugs[i]=Clip("Glug "+i,Glug(31+i),owned);
        }
        const int Rate=32000;
        static AudioClip Clip(string name,float[] wave,List<UnityEngine.Object> owned)
        {
            float peak=1e-6f;foreach(float x in wave)peak=Mathf.Max(peak,Mathf.Abs(x));for(int i=0;i<wave.Length;i++)wave[i]*=.7f/peak;
            var clip=AudioClip.Create(name,wave.Length,1,Rate,false);clip.SetData(wave,0);owned.Add(clip);return clip;
        }
        // Laid round a ring, so that its end runs into its beginning.
        static float[] Stream(float seconds,int seed)
        {
            int n=(int)(seconds*Rate);var w=new float[n];var random=new System.Random(seed);float R(float a,float b)=>a+(float)random.NextDouble()*(b-a);
            for(int k=0;k<(int)(seconds*150);k++)
            {
                // Small bubbles are many, high and short; the few big ones are low and carry it.
                float size=Mathf.Pow(R(0,1),2.2f),f=Mathf.Lerp(2600,420,size),length=Mathf.Lerp(.006f,.034f,size),loud=Mathf.Lerp(.12f,.8f,size)*R(.5f,1),rise=R(.02f,.25f);
                int from=random.Next(n),count=(int)(length*5*Rate);double phase=0;
                for(int i=0;i<count;i++){float t=i/(float)Rate;phase+=2*Math.PI*f*(1+rise*t/length)/Rate;w[(from+i)%n]+=loud*Mathf.Min(1,t/.0012f)*Mathf.Exp(-t/length)*(float)Math.Sin(phase);}
            }
            float low=0,lower=0;for(int pass=0;pass<2;pass++)for(int i=0;i<n;i++){float white=(float)random.NextDouble()*2-1;low+=(white-low)*.42f;lower+=(low-lower)*.06f;if(pass==1)w[i]+=(low-lower)*.10f;}
            return w;
        }
        // A cork: a hollow knock of the neck, a crack of air, and the hiss that follows it.
        static float[] Popping(int seed)
        {
            var random=new System.Random(seed);int n=(int)(1.3f*Rate);var w=new float[n];double phase=0;float low=0,high=0;
            for(int i=0;i<n;i++)
            {
                float t=i/(float)Rate,white=(float)random.NextDouble()*2-1;phase+=2*Math.PI*(520*Math.Exp(-t*26)+190)/Rate;low+=(white-low)*.55f;high+=(low-high)*.12f;
                w[i]=(float)Math.Sin(phase)*Mathf.Min(1,t/.0008f)*Mathf.Exp(-t*34)*1.1f+white*Mathf.Exp(-t*160)*.9f+(low-high)*.20f*Mathf.Min(1,t/.03f)*Mathf.Exp(-t*3.6f);
            }
            return w;
        }
        internal void Pop(Vector3 at,float shaken)
        {
            if(!popped){popped=new GameObject("Cork").AddMapSound();popped.transform.SetParent(parent,true);popped.playOnAwake=false;popped.spatialBlend=1;popped.minDistance=2;popped.maxDistance=22;popped.rolloffMode=AudioRolloffMode.Linear;}
            popped.transform.position=at;popped.pitch=UnityEngine.Random.Range(.94f,1.06f);popped.PlayOneShot(pop,.6f+.35f*shaken);
        }
        static float[] Glug(int seed)
        {
            var random=new System.Random(seed);int n=(int)(.19f*Rate);var w=new float[n];double phase=0;float f0=210+(float)random.NextDouble()*70;
            for(int i=0;i<n;i++){float t=i/(float)Rate,k=t/.19f;phase+=2*Math.PI*(f0+190*k*k)/Rate;w[i]=(float)(Math.Sin(phase)+.35*Math.Sin(2*phase+.4))*Mathf.Min(1,t/.012f)*Mathf.Pow(1-k,1.6f);}
            return w;
        }
        /// This frame so much (m³ a second) comes out of a cup here. `into` is how full the cup is that it runs into, or less than nothing.
        internal void Hear(int source,Vector3 at,float flow,float into,bool glugs)
        {
            Voice v=null;foreach(var o in voices)if(o!=null&&o.Source==source)v=o;
            if(v==null)for(int i=0;i<voices.Length&&v==null;i++)if(voices[i]==null||voices[i].Loud<.004f)v=voices[i]??=Make();
            if(v==null||!v.Run)return;
            v.Source=source;v.Heard=Time.time;v.Run.transform.position=at;
            // From a trickle (3 ml a second) to a cup turned over (half a litre and more).
            float loud=Mathf.Clamp01(Mathf.InverseLerp(Mathf.Log(3e-6f),Mathf.Log(6e-4f),Mathf.Log(Mathf.Max(flow,1e-7f))));
            v.Loud=Mathf.Lerp(v.Loud,.10f+.55f*loud,1-Mathf.Exp(-Time.deltaTime*14));
            float pitch=into>=0?.82f+.62f*Mathf.Clamp01(into)*Mathf.Clamp01(into)+.1f*into:.72f+.12f*loud;v.Pitch=Mathf.Lerp(v.Pitch,pitch,1-Mathf.Exp(-Time.deltaTime*6));
            if(glugs&&loud>.45f&&Time.time>v.NextGlug)
            {
                v.NextGlug=Time.time+UnityEngine.Random.Range(.16f,.27f);v.Glug.transform.position=at;v.Glug.pitch=UnityEngine.Random.Range(.86f,1.12f);
                v.Glug.PlayOneShot(this.glugs[UnityEngine.Random.Range(0,this.glugs.Length)],.35f*loud);
            }
        }
        Voice Make()
        {
            AudioSource One(string name){var s=new GameObject(name).AddMapSound();s.transform.SetParent(parent,true);s.playOnAwake=false;s.spatialBlend=1;s.minDistance=.8f;s.maxDistance=11;s.rolloffMode=AudioRolloffMode.Linear;return s;}
            var v=new Voice{Run=One("Running drink"),Glug=One("Glug")};v.Run.clip=run;v.Run.loop=true;return v;
        }
        internal void Frame()
        {
            foreach(var v in voices)
            {
                if(v==null||!v.Run)continue;
                if(Time.time-v.Heard>.06f)v.Loud*=Mathf.Exp(-Time.deltaTime*11);
                bool on=v.Loud>.004f;if(on&&!v.Run.isPlaying){v.Run.time=UnityEngine.Random.value*run.length*.9f;v.Run.Play();}else if(!on&&v.Run.isPlaying){v.Run.Stop();v.Source=-1;}
                v.Run.volume=v.Loud;v.Run.pitch=v.Pitch;
            }
        }
        public void Dispose(){if(popped)UnityEngine.Object.Destroy(popped.gameObject);foreach(var v in voices){if(v==null)continue;if(v.Run)UnityEngine.Object.Destroy(v.Run.gameObject);if(v.Glug)UnityEngine.Object.Destroy(v.Glug.gameObject);}}
    }
}
