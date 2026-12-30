using System;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        sealed partial class Midnight
        {
            const int Rate = 24000;
            AudioSource clockwork, bell, warning, orchestra, ticking;
            int heardHit, heardFinale, lastActor, lastCount;
            float duet = -100;
            bool cue;
            static readonly int[] Melody = { 0,4,7,9,7,4,2,5,9,11,7,12 };

            // Prepare PCM on a worker. The same list of timestamps drives the
            // shell breaks in the sky and the cracks in the final waltz.
            static float[][] Score()
            {
                var bell = new float[Rate*3];
                var ready = new float[Rate/3];
                var loop = new float[Rate*12];
                var finale = new float[Rate*24];
                var rng = new System.Random(3112);
                const double tau = Math.PI*2;
                double Hz(int semitones) => 261.6256*Math.Pow(2,semitones/12.0);
                void Tone(float[] a, double start, double duration, double freq, double amp, double attack = .003, double fall = 5)
                {
                    int from = (int)(start*Rate), n = Math.Min(a.Length-from,(int)(duration*Rate));
                    double gain = amp, decay = Math.Exp(-fall/(duration*Rate));
                    for (int i=0; i<n; i++)
                    {
                        double env = Math.Min(1,i/(Rate*attack))*Math.Min(1,(n-i)/(Rate*.035));
                        a[from+i] += (float)(gain*env*Math.Sin(i*(freq*tau/Rate)));
                        gain *= decay;
                    }
                }
                void Dust(float[] a, double start, double length, float level, float colour)
                {
                    int from = (int)(start*Rate), n = Math.Min(a.Length-from,(int)(length*Rate));
                    float v = 0;
                    for (int i=0; i<n; i++)
                    {
                        v += colour*((float)rng.NextDouble()*2-1-v);
                        a[from+i] += v*level*(float)Math.Exp(-6.0*i/n)*Math.Min(1,i/36f);
                    }
                }
                void Chime(float[] a, double start, double f, double level)
                {
                    Tone(a,start,2.8,f*.501,.15*level);
                    Tone(a,start,2.65,f,.28*level);
                    Tone(a,start,2.55,f*1.004,.16*level);
                    Tone(a,start,1.65,f*1.197,.072*level);
                    Tone(a,start,1.2,f*2.012,.12*level);
                    Tone(a,start,.9,f*2.73,.084*level);
                    Tone(a,start,.37,f*4.21,.088*level);
                }
                Chime(bell,0,Hz(0),1);
                Tone(ready,0,.18,Hz(19),.30);
                Tone(ready,.074,.2,Hz(24),.27);
                // A small mechanical escapement, with a celesta picking out
                // fragments of the twelve-note theme over a bed of cold air.
                Dust(loop,0,12,.047f,.045f);
                for (int i=0; i<24; i++)
                {
                    Tone(loop,i*.5,.052,i%2==0 ? 1140 : 810,.17);
                    Dust(loop,i*.5,.08,.108f,.83f);
                    if (i%2==0 && i<22) Tone(loop,i*.5,1.74,Hz(12+Melody[i/2]),.049);
                }
                int[] bass = { -12,-15,-17,-19,-12,-15,-17,-19 };
                for (int bar=0; bar<16; bar++)
                {
                    double t = bar*1.375;
                    int b = bass[bar%8];
                    for (int i=0; i<3; i++)
                    {
                        double at = t+i*1.375/3;
                        int note = Melody[(bar*3+i)%12]+(bar>=8 ? 12 : 0);
                        Tone(finale,at,1.06,Hz(note),.104,.035,2.35);
                        Tone(finale,at,.95,Hz(note)*1.004,.066,.05,2.7);
                        Tone(finale,at,.82,2*Hz(note),.05);
                        Tone(finale,at,.48,Hz(b+(i==0 ? 0 : 19)),.095,.009,3);
                        if (i==0) Tone(finale,at,1.35,Hz(b)*.5,.12,.053,2);
                        if (bar>=4) Dust(finale,at,.21,.054f,.9f);
                    }
                }
                Chime(finale,.22,Hz(-12),.68);
                Chime(finale,21.92,Hz(0),.62);
                foreach (float time in Salvo)
                {
                    Dust(finale,time-.75,.64,.066f,.52f);
                    Dust(finale,time+.064,.49,.52f,.42f);
                    Tone(finale,time+.084,.79,52+rng.Next(28),.24);
                    for (int i=0; i<18; i++) Dust(finale,time+.16+rng.NextDouble()*.88,.09,.126f,.82f);
                }
                for (int i=0; i<finale.Length; i++) finale[i] = (float)Math.Tanh(finale[i]);
                return new[] { bell, ready, loop, finale };
            }

            void MakeSounds(float[][] pcm)
            {
                AudioSource Voice(int k, string title, float volume)
                {
                    var clip = AudioClip.Create(title,pcm[k].Length,1,Rate,false);
                    made.Add(clip);
                    clip.SetData(pcm[k],0);
                    var a = room.Emitter(root,Vector3.up,10,50);
                    a.spatialBlend = 0; a.clip = clip; a.volume = volume;
                    return a;
                }
                bell = Voice(0,"Tower bells",.63f);
                warning = Voice(1,"Lift",.54f);
                clockwork = Voice(2,"Escapement",.4f);
                clockwork.loop = true;
                ticking = room.Emitter(doorGift,Vector3.up*.26f,.9f,3.6f);
                ticking.clip = clockwork.clip; ticking.volume = .48f; ticking.loop = true;
                orchestra = Voice(3,"Waltz at twelve",.71f);
            }

            void Play(int[] row, bool lift, float end, float since)
            {
                if (lift && !cue) warning.Play();
                cue = lift;
                if (row[2] != heardHit && since < .65f && row[1] is >= 1 and <= 12)
                {
                    bell.pitch = Mathf.Pow(2,Melody[row[1]-1]/12f);
                    bell.PlayOneShot(bell.clip);
                    // Two jumps can be delivered in the same room patch.
                    if (lastCount != 0 || heardHit == 0 && row[1] == 2)
                    {
                        if (row[1] > lastCount + 1 || (lastActor != row[3] && unchecked(row[2] - heardHit) < 650))
                        {
                            duet = Time.unscaledTime;
                            warning.PlayOneShot(warning.clip,.68f);
                        }
                    }
                }
                heardHit = row[2];
                lastActor = row[3]; lastCount = row[1];
                if (end < 0)
                {
                    if (!clockwork.isPlaying) clockwork.Play();
                    if (orchestra.isPlaying) orchestra.Stop();
                }
                else
                {
                    if (clockwork.isPlaying) clockwork.Stop();
                    if (row[4] != heardFinale && end < 23.95f)
                    {
                        orchestra.time = end;
                        orchestra.Play();
                    }
                }
                heardFinale = row[4];
            }
        }
    }
}
