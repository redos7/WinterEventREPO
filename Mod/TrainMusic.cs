using System.Collections;
using UnityEngine;
namespace StarlightCabaret
{
    // Background music for the carriages: a small original music-box waltz,
    // written here as notes and synthesised when the level loads. Sixteen bars
    // in D at 96 beats a minute is exactly thirty seconds, and the tails of the
    // last notes are folded onto the first bar so the loop has no seam.
    internal sealed class TrainMusic : MonoBehaviour
    {
        const int Hz=22050;const float Beat=.625f;const int Bars=16;
        // (midi note, beats) per bar; the melody.
        static readonly float[][] Melody=
        {
            new float[]{78,1,81,1,86,1},new float[]{85,.5f,86,.5f,81,1,78,1},new float[]{79,1,83,1,86,1},new float[]{85,1,81,1,76,1},
            new float[]{74,1,78,1,83,1},new float[]{81,.5f,83,.5f,79,1,74,1},new float[]{76,1,81,1,85,1},new float[]{86,2,81,1},
            new float[]{83,1,79,1,83,1},new float[]{81,1,78,1,74,1},new float[]{79,.5f,78,.5f,76,1,71,1},new float[]{73,1,76,1,81,1},
            new float[]{83,1,86,1,90,1},new float[]{88,.5f,86,.5f,83,1,79,1},new float[]{81,1,85,1,88,1},new float[]{86,3},
        };
        // Bass note and the two chord tones answered on beats two and three.
        static readonly int[][] Harmony=
        {
            new[]{50,62,66},new[]{50,57,66},new[]{43,59,62},new[]{45,57,61},new[]{47,59,62},new[]{43,55,62},new[]{45,61,64},new[]{50,57,62},
            new[]{43,59,62},new[]{42,57,62},new[]{40,55,59},new[]{45,57,61},new[]{47,59,66},new[]{43,59,62},new[]{45,55,61},new[]{50,57,62},
        };
        AudioSource source;
        void Awake()
        {
            source=gameObject.AddComponent<AudioSource>();source.playOnAwake=false;source.loop=true;source.spatialBlend=1;source.volume=.3f;
            source.rolloffMode=AudioRolloffMode.Linear;source.minDistance=4;source.maxDistance=30;source.dopplerLevel=0;
            StartCoroutine(Compose());
        }
        static void Note(float[] samples,float start,float midi,float gain,float ring)
        {
            // A struck comb tooth: a pure fundamental, an octave that dies sooner and a faint high partial for the pluck.
            float f=440f*Mathf.Pow(2,(midi-69)/12f);int from=(int)(start*Hz),count=(int)(ring*4*Hz);
            for(int i=0;i<count;i++)
            {
                float t=(float)i/Hz,attack=Mathf.Min(1,t*400);
                float v=Mathf.Sin(2*Mathf.PI*f*t)*Mathf.Exp(-t/ring)+.32f*Mathf.Sin(2*Mathf.PI*2*f*t)*Mathf.Exp(-t/(ring*.5f))+.14f*Mathf.Sin(2*Mathf.PI*4.02f*f*t)*Mathf.Exp(-t/(ring*.18f));
                samples[(from+i)%samples.Length]+=v*attack*gain;
            }
        }
        IEnumerator Compose()
        {
            var samples=new float[(int)(Bars*3*Beat*Hz)];
            for(int bar=0;bar<Bars;bar++)
            {
                float at=bar*3*Beat,beat=0;var line=Melody[bar];
                for(int i=0;i<line.Length;i+=2){Note(samples,at+beat*Beat,line[i],.30f,.55f);beat+=line[i+1];}
                var chord=Harmony[bar];
                Note(samples,at,chord[0],.34f,.9f);Note(samples,at+Beat,chord[1],.13f,.5f);Note(samples,at+2*Beat,chord[2],.13f,.5f);
                yield return null; // a bar a frame: no hitch while the level settles
            }
            // A little room: two short echoes, wrapped like everything else.
            var wet=new float[samples.Length];
            foreach(var (delay,gain) in new[]{(.113f,.22f),(.187f,.15f),(.31f,.08f)})
            {
                int d=(int)(delay*Hz);
                for(int i=0;i<samples.Length;i++)wet[(i+d)%samples.Length]+=samples[i]*gain;
                yield return null;
            }
            float peak=0;for(int i=0;i<samples.Length;i++){samples[i]+=wet[i];peak=Mathf.Max(peak,Mathf.Abs(samples[i]));}
            if(peak>0)for(int i=0;i<samples.Length;i++)samples[i]*=.5f/peak;
            var clip=AudioClip.Create("Carriage music box waltz",samples.Length,1,Hz,false);clip.SetData(samples,0);
            source.clip=clip;source.Play();
        }
        void OnDestroy(){if(source&&source.clip)Destroy(source.clip);}
    }
}
