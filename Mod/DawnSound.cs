using System;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        sealed partial class Dawn
        {
            const int Rate = 22050;
            AudioSource air, call;
            readonly AudioSource[] notes = new AudioSource[5];

            // One phrase, first played by the five flowers, then answered by the bird.
            // Generate once on the loading worker. No oscillators run during play.
            static float[][] Compose()
            {
                var samples = new[] { new float[Rate*16], new float[Rate*3], new float[Rate*14] };
                var wave = new double[8192];
                var bow = new double[wave.Length];
                for (int i = 0; i < wave.Length; i++)
                {
                    double angle = 2*Math.PI*i/wave.Length;
                    wave[i] = Math.Sin(angle);
                    for (int n = 1; n <= 14; n++)
                        bow[i] += Math.Sin(n*angle + .24*n*n)*(1-n/15d)/n;
                }
                double Sin(double cycles) => wave[(int)(cycles*wave.Length) & (wave.Length-1)];
                double StringWave(double cycles) => bow[(int)(cycles*bow.Length) & (bow.Length-1)];
                uint seed = 105;
                double RandomSample()
                {
                    seed = unchecked(seed*1664525 + 1013904223);
                    return (seed >> 8) / 8388608d - 1;
                }
                double Window(double t, double length, double attack, double release)
                {
                    double u = Math.Min(1, Math.Min(t/attack, (length-t)/release));
                    return u*u*(3-2*u);
                }

                // A soft mallet, a slowly beating pair of partials and a short glassy edge.
                void Bell(int clip, double start, double hz, double level, double decay = 1.9)
                {
                    var buffer = samples[clip];
                    int at = (int)(start*Rate);
                    double ring = 1, shine = 1, fade = Math.Exp(-decay/Rate), dull = Math.Exp(-4d/Rate);
                    for (int i = at; i < buffer.Length && ring > .0005; i++)
                    {
                        double t = (i-at)/(double)Rate, x = hz*t;
                        buffer[i] += (float)(level*Math.Min(1,t*78)*ring*(Sin(x)
                            + .28*Sin(x*2.004) + .13*Sin(x*1.997)
                            + shine*(.24*Sin(x*3.015) + .095*Sin(x*5.26))));
                        ring *= fade; shine *= dull;
                    }
                }

                // Bowed notes drift independently. The flute has a breathy attack,
                // a small scoop up to pitch and vibrato that blooms on held notes.
                void Voice(int clip, double start, double length, double hz, double level, bool flute = false)
                {
                    var buffer = samples[clip];
                    int at = (int)(start*Rate), stop = Math.Min(buffer.Length, at + (int)(length*Rate));
                    double scoop = flute ? .046 : 0, relax = Math.Exp(-42d/Rate);
                    double phase = 0, breath = 0, vibrato = 4.8 + RandomSample()*.52;
                    for (int i = at; i < stop; i++)
                    {
                        double t = (i-at)/(double)Rate;
                        double env = Window(t, length, flute ? .077 : length*.39, flute ? .18 : length*.53);
                        double wobble = Sin(t*vibrato)*Math.Min(1,t*3);
                        phase += hz/Rate*(1 - scoop + .003*wobble);
                        scoop *= relax;
                        double tone = Sin(phase);
                        if (flute)
                        {
                            breath += .42*(RandomSample()-breath);
                            tone += .18*Sin(2*phase) + .084*Sin(3*phase) + breath*(.146 + 8*scoop);
                        }
                        else
                        {
                            double upper = phase*1.003 + .13*Sin(t*.68);
                            double lower = phase*.997 + .11*Sin(t*1.13);
                            tone = .26*tone + .37*StringWave(phase)
                                + .26*StringWave(upper) + .26*StringWave(lower);
                        }
                        buffer[i] += (float)(level*env*tone*(1+.046*wobble));
                    }
                }

                // Filtered gusts and many brief, brighter leaf sounds. Wrap the long
                // gust across the loop seam so the wind never falls silent there.
                void Rustle(int clip, double start, double length, double level, double colour)
                {
                    var buffer = samples[clip];
                    double high = 0, low = 0;
                    int at = (int)(start*Rate);
                    for (int i = 0; i < length*Rate; i++)
                    {
                        double t = i/(double)Rate;
                        high += colour*(RandomSample()-high);
                        low += colour*.25*(high-low);
                        double env = Window(t, length, length*.45, length*.55);
                        buffer[(at+i)%buffer.Length] += (float)(level*env*(high-low));
                    }
                }
                for (int i = 0; i < 6; i++) Rustle(0, i*16d/6, 5.9, .218 + .095*RandomSample(), .078);
                for (int i = 0; i < 54; i++)
                    Rustle(0, 8 + 8*RandomSample(), .33 + .28*RandomSample(), .035 + .023*RandomSample(), .45);
                const double D = 293.66, E = 329.63, Fs = 369.99, G = 392, A = 440, B = 493.88;
                Voice(0, .25, 5, A, .046);
                Voice(0, 3.2, 4.7, 2*D, .036);
                Voice(0, 7.3, 4.1, Fs, .05);
                Voice(0, 10.8, 4.8, E, .034);
                Bell(0, 2.4, 2*B, .055);
                Bell(0, 2.69, 2*A, .044);
                Bell(0, 9.55, 2*D, .053);
                Bell(0, 10.02, 2*Fs, .043);

                // A distant reply among the leaves, in the same key as the flowers.
                void Chirp(double start, double length, double baseHz, double level)
                {
                    double x = 0;
                    int at = (int)(start*Rate);
                    for (int i = 0; i < length*Rate; i++)
                    {
                        double u = i/(length*Rate);
                        x += baseHz/Rate*(1 + .12*Sin(u*.74) - .07*u);
                        samples[0][at+i] += (float)(level*Window(u,1,.18,.49)*(Sin(x) + .14*Sin(x*2)));
                    }
                }
                Chirp(5.53, .21, 4*Fs, .023);
                Chirp(5.79, .14, 4*A, .016);
                Chirp(5.96, .19, 4*E, .015);
                Chirp(12.95, .24, 4*D, .018);
                Chirp(13.24, .2, 4*Fs, .014);

                for (int i = 0; i < samples[0].Length; i++) samples[0][i] *= 1.55f;

                Bell(1, 0, D, .43);
                Bell(1, .064, 2*D, .123, 2.9);
                Bell(1, .132, 4*D, .058, 3.6);
                Voice(1, .08, 1.6, D, .084);

                // D – Bm7 – Gmaj7 – Asus – D. Ease off before the reward lands at 12 s.
                void Strings(double start, double length, double bass, double middle, double top, double level)
                {
                    Voice(2, start, length, bass, level);
                    Voice(2, start+.082, length-.082, middle, level*.82);
                    Voice(2, start+.17, length-.17, top, level*.65);
                    Voice(2, start+.24, length-.24, bass*2, level*.37);
                }
                Strings(0, 4.1, D/2, A/2, Fs, .114);
                Strings(2.55, 4.3, B/4, Fs/2, D, .153);
                Strings(5.43, 4.47, G/2, D, Fs, .156);
                Strings(8.45, 3.44, A/2, E, D*2, .175);
                Strings(11.68, 2.29, D/2, A/2, Fs, .15);
                double[] flowers = { D, E, Fs, A, B };
                for (int i = 0; i < flowers.Length; i++) Bell(2, i*.295, 2*flowers[i], .126);
                void Flute(double start, double length, double hz) => Voice(2, start, length, hz, .119, true);
                Flute(1.51, .36, A);
                Flute(1.76, .32, B);
                Flute(1.98, 1.12, 2*D);
                Flute(3.31, .72, B);
                Flute(3.95, .56, A);
                Flute(4.41, 1.08, Fs);
                Bell(2, 5.26, 2*D, .11);
                Bell(2, 5.56, 2*A, .09);
                Flute(6.05, .51, G);
                Flute(6.45, .42, A);
                Flute(6.77, 1.28, B);
                Flute(8.13, .51, 2*D);
                Flute(8.54, 1.03, 2*E);
                Flute(9.45, .73, 2*D);
                Flute(10.07, .41, B);
                Flute(10.38, 1.1, A);
                // Shorter, brighter echoes mark the change of direction in flight.
                Bell(2, 3.12, 2*Fs, .062);
                Bell(2, 3.45, 2*B, .043);
                Bell(2, 3.68, 4*D, .029);
                Bell(2, 7.33, 2*G, .066);
                Bell(2, 7.62, 2*B, .05);
                Bell(2, 7.88, 4*D, .048);
                Bell(2, 8.07, 4*G, .019);
                Bell(2, 9.94, 2*E, .073);
                Bell(2, 10.21, 2*A, .062);
                Bell(2, 10.49, 2*B, .049);
                Bell(2, 10.81, 4*E, .039);
                Rustle(2, .3, 1.65, .13, .25);
                Rustle(2, 3.59, 1.66, .36, .102);
                Rustle(2, 9.19, 2.19, .25, .135);
                Bell(2, 12, D*2, .28, 2.18);
                Bell(2, 12.046, A*2, .132, 2.43);
                Bell(2, 12.105, D*4, .102, 2.77);
                Bell(2, 12.222, Fs*4, .061, 3.35);
                Voice(2, 11.88, 2.07, D/4, .094);
                Voice(2, 12.08, 1.84, D*2, .055);

                // A small diffuse tail. Staggered, damped reflections avoid a
                // metallic echo on the flute. Keep the wind loop untouched.
                void Reflection(float[] b, int delay, float gain)
                {
                    float tail = 0;
                    for (int i = delay; i < b.Length; i++)
                    {
                        tail += .64f*(b[i-delay]-tail);
                        b[i] += tail*gain;
                    }
                }
                for (int clip = 1; clip <= 2; clip++)
                {
                    var b = samples[clip];
                    Reflection(b, 683, .178f);
                    Reflection(b, 1031, .154f);
                    Reflection(b, 1741, .147f);
                    Reflection(b, 2311, -.126f);
                    Reflection(b, 3217, .112f);
                    Reflection(b, 4561, -.094f);
                    int fade = Rate / 5;
                    for (int i = 0; i < fade; i++) b[b.Length-1-i] *= i/(float)fade;
                }
                return samples;
            }
            void Voices(float[][] samples)
            {
                AudioClip Clip(int i, string name)
                {
                    var clip = AudioClip.Create(name, samples[i].Length, 1, Rate, false);
                    made.Add(clip); clip.SetData(samples[i],0); return clip;
                }
                air = room.Emitter(root, Vector3.zero, 1, 40); air.spatialBlend = 0;
                air.loop = true; air.volume = 0; air.clip = Clip(0, "Reeds of the high garden");
                call = room.Emitter(root, new Vector3(0,28,0), 10, 64);
                call.clip = Clip(2, "First sun"); call.volume = .66f;
                var note = Clip(1, "Enamel bell");
                int[] steps = { 0,2,4,7,9 };
                for (int i = 0; i < 5; i++)
                {
                    notes[i] = room.Emitter(root, buds[i], 3, 32); notes[i].clip = note;
                    notes[i].pitch = Mathf.Pow(2, steps[i]/12f);
                    notes[i].volume = .53f;
                }
            }
            void Note(int i, Vector3 p) { notes[i].transform.localPosition = p; notes[i].Play(); }
            void Sound(float age, int stamp)
            {
                if (!air.isPlaying) { air.volume = 0; air.Play(); }
                air.volume = Mathf.MoveTowards(air.volume, age >= 0 && age < 13 ? .17f : .35f, Time.unscaledDeltaTime*.35f);
                if ((stamp != heardDawn || lastMarks < 0) && age >= 0 && age < call.clip.length-.1f)
                { call.time = age; call.Play(); }
                heardDawn = stamp;
            }
        }
    }
}
