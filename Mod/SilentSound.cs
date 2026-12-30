using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace StarlightCabaret
{
    /// The pianist. Written for this and worked out here note by note, strings and all: no recording and nobody else's tune.
    internal static class SilentPiano
    {
        internal const int Rate = 32000;
        const float Tau = Mathf.PI * 2;
        /// One stroke: a few partials a little sharp of true, the high ones gone first, two strings that beat, and the hammer.
        static void Strike(float[] to, float when, int key, float force, float hold, bool round)
        {
            float hz = 440 * Mathf.Pow(2, (key - 69) / 12f), life = Mathf.Clamp(3.2f - (key - 40) * .035f, .7f, 3.4f); int from = (int)(when * Rate), n = (int)(Mathf.Min(life * 1.5f, hold + .35f) * Rate); uint s = (uint)(key * 7919 + from);
            for (int h = 1; h <= 7; h++)
            {
                float f = hz * h * Mathf.Sqrt(1 + .0004f * h * h); if (f > Rate * .42f) break;
                float a = force * .30f * Mathf.Pow(h, -1.25f) * (h == 7 ? .2f : 1) * Mathf.Exp(-(1 - force) * h * .22f), fall = (1.1f + .55f * h) / life, w1 = Tau * f / Rate, w2 = w1 * 1.0011f, p = h * 1.3f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate, env = Mathf.Min(1, t * 420) * Mathf.Exp(-t * fall) * (t > hold ? Mathf.Exp(-(t - hold) * 16) : 1); int at = from + i; if (at >= to.Length) { if (!round) break; at %= to.Length; }
                    to[at] += a * env * (.6f * Mathf.Sin(w1 * i + p) + .4f * Mathf.Sin(w2 * i));
                }
            }
            for (int i = 0; i < Rate / 60 && from + i < to.Length; i++) { s = s * 1664525 + 1013904223; to[from + i] += force * .035f * ((s >> 16) / 32768f - 1) * (1 - i * 60f / Rate); }
        }
        static readonly int[][] chords = { new[] { 48, 60, 64, 67 }, new[] { 45, 60, 64, 69 }, new[] { 50, 62, 65, 69 }, new[] { 43, 59, 62, 65 }, new[] { 53, 60, 65, 69 }, new[] { 52, 59, 62, 68 }, new[] { 41, 60, 65, 68 }, new[] { 47, 59, 63, 66 } };
        /// The film's own forty seconds: a waltz to walk to, hurry for the hat, a hush for the lamp, the train, the rose, and the wait.
        internal static float[] Film(bool happy)
        {
            var d = new float[Rate * 40]; const float beat = 40f / 96; // 96 beats: 32 bars of three
            int[] way = happy ? new[] { 0, 4, 0, 3, 0, 1, 2, 3, 4, 6, 0, 1, 2, 3, 0, 0, 0, 4, 0, 3, 1, 5, 1, 2, 4, 6, 0, 1, 2, 3, 0, 0 } : new[] { 0, 1, 2, 3, 0, 4, 2, 7, 5, 7, 5, 1, 1, 6, 6, 5, 7, 5, 7, 5, 7, 3, 3, 4, 1, 2, 6, 0, 2, 3, 0, 3 };
            int[] tune = { 76, 0, 79, 77, 76, 74, 72, 0, 76, 74, 0, 71, 72, 76, 79, 84, 0, 81, 79, 77, 74, 77, 74, 71 }; int[] tune2 = { 79, 0, 76, 81, 79, 77, 76, 0, 72, 74, 76, 77, 79, 0, 84, 83, 81, 79, 77, 76, 74, 72, 0, 0 };
            for (int bar = 0; bar < 32; bar++)
            {
                var c = chords[way[bar]]; float t = bar * 3 * beat; bool fast = !happy && (bar >= 6 && bar < 11 || bar >= 17 && bar < 22), soft = !happy && bar >= 12 && bar < 16;
                Strike(d, t, c[0] - 12, soft ? .34f : .56f, beat * .9f, true);
                for (int b = 1; b < 3; b++) for (int k = 1; k < 4; k++) Strike(d, t + b * beat + .006f * k, c[k], soft ? .16f : .27f, beat * .45f, true);
                if (fast) for (int q = 0; q < 12; q++) { int key = c[1 + q % 3] + 12 + (q / 3 % 2) * 12 + (bar >= 17 ? -12 : 0); Strike(d, t + q * beat * .25f, key, .30f + .05f * (q % 3), beat * .25f, true); }
                else for (int b = 0; b < 3; b++)
                    {
                        int key = (bar / 8 % 2 == 0 ? tune : tune2)[(bar % 8) * 3 + b]; if (key == 0) continue; if (!happy && (way[bar] == 5 || way[bar] == 7) && key % 12 == 0) key--;
                        Strike(d, t + b * beat + (b == 1 ? .018f : 0), key + (soft ? 12 : 0), soft ? .24f : .46f, beat * 1.05f, true);
                    }
            }
            return Level(d, .62f);
        }
        /// A rag for somebody on the run: eight bars, no slower and no faster than it is played.
        internal static float[] Rag()
        {
            const float beat = .30f; var d = new float[(int)(Rate * beat * 32)]; int[] way = { 0, 0, 4, 0, 2, 3, 0, 3 };
            int[] tune = { 76, 79, 0, 76, 0, 79, 84, 0, 83, 84, 0, 79, 0, 76, 72, 0, 81, 84, 0, 81, 0, 77, 81, 0, 79, 76, 0, 72, 0, 76, 79, 0, 77, 81, 0, 77, 0, 74, 77, 0, 74, 77, 0, 71, 0, 74, 79, 0, 76, 72, 0, 76, 0, 79, 84, 0, 74, 77, 79, 71, 0, 74, 79, 0 };
            for (int bar = 0; bar < 8; bar++)
            {
                var c = chords[way[bar]]; float t = bar * 4 * beat;
                for (int b = 0; b < 4; b++) if (b % 2 == 0) Strike(d, t + b * beat, c[0] - (b == 2 ? 5 : 12), .5f, beat * .8f, true); else for (int k = 1; k < 4; k++) Strike(d, t + b * beat, c[k], .26f, beat * .4f, true);
                for (int q = 0; q < 8; q++) if (tune[bar * 8 + q] is int key && key != 0) Strike(d, t + q * beat * .5f, key, .44f, beat * .7f, true);
            }
            return Level(d, .6f);
        }
        static float[] Level(float[] d, float most) { float top = 0; foreach (float x in d) top = Mathf.Max(top, Mathf.Abs(x)); float k = most / Mathf.Max(top, .001f); for (int i = 0; i < d.Length; i++) d[i] *= k; return d; }
        /// A projector: the claw takes a frame, eighteen a second, over the hum of its motor.
        internal static float[] Projector()
        {
            var d = new float[Rate * 2]; uint s = 3; float a = 0;
            for (int i = 0; i < d.Length; i++) { float t = i / (float)Rate, q = t * 18 % 1 / 18; s = s * 1664525 + 1013904223; a += (((s >> 16) / 32768f - 1) - a) * .35f; d[i] = a * (.50f * Mathf.Exp(-q * 260) + .16f * Mathf.Exp(-Mathf.Abs(q - .024f) * 420) + .02f) + .02f * Mathf.Sin(Tau * 50 * t) + .012f * Mathf.Sin(Tau * 100 * t); }
            return Level(d, .5f);
        }
        internal static float[] ClickOnce()
        {
            var d = new float[(int)(Rate * 1.1f)]; uint s = 9; float a = 0;
            for (int i = 0; i < d.Length; i++) { float t = i / (float)Rate, v = 0; for (int k = 0; k < 9; k++) { float q = t - .018f - k * (.05f + .006f * k); if (q > 0) v += Mathf.Exp(-q * 300) * Mathf.Exp(-k * .33f); } s = s * 1664525 + 1013904223; a += (((s >> 16) / 32768f - 1) - a) * .4f; d[i] = a * v; }
            return Level(d, .6f);
        }
        static float[] Splice()
        {
            var d = new float[Rate];
            Strike(d, 0, 72, .38f, .21f, false);
            Strike(d, .076f, 79, .32f, .25f, false);
            Strike(d, .163f, 84, .27f, .4f, false);
            return Level(d, .48f);
        }
        /// A hall that claps: a few hundred pairs of hands, each in its own time.
        internal static float[] Clapping()
        {
            var d = new float[Rate * 7]; var dice = new System.Random(25);
            for (int who = 0; who < 46; who++)
            {
                float every = .19f + .11f * (float)dice.NextDouble(), t = .35f * (float)dice.NextDouble(), stop = 4.2f + 2.6f * (float)dice.NextDouble(), pitch = .10f + .22f * (float)dice.NextDouble(), loud = .4f + .6f * (float)dice.NextDouble(); uint s = (uint)(who * 977 + 5);
                for (; t < stop; t += every * (.92f + .16f * (float)dice.NextDouble())) { int from = (int)(t * Rate); float a = 0, b = 0; for (int i = 0; i < Rate / 28 && from + i < d.Length; i++) { s = s * 1664525 + 1013904223; float x = (s >> 16) / 32768f - 1; a += (x - a) * (pitch + .25f); b += (a - b) * pitch * .4f; d[from + i] += (a - b) * loud * Mathf.Exp(-i / (Rate * .0055f)) * Mathf.Clamp01((stop - t) * .8f); } }
            }
            return Level(d, .7f);
        }
        static readonly Dictionary<string, Task<float[]>> work = new();
        static readonly Dictionary<string, AudioClip> clips = new();
        /// Worked out on another thread when it is first wanted; null until then.
        internal static AudioClip Clip(string name)
        {
            if (clips.TryGetValue(name, out var c) && c) return c;
            if (!work.TryGetValue(name, out var t)) work[name] = t = Task.Run(() => name switch { "film" => Film(false), "end" => Film(true), "rag" => Rag(), "reel" => Projector(), "click" => ClickOnce(), "splice" => Splice(), _ => Clapping() });
            if (!t.IsCompleted || t.IsFaulted) return null;
            c = AudioClip.Create("Silent " + name, t.Result.Length, 1, Rate, false); c.SetData(t.Result, 0); clips[name] = c; work.Remove(name); return c;
        }
    }

    internal sealed partial class Places
    {
        sealed partial class Film
        {
            AudioSource piano, reel, once; bool clapped = true; int clappedFor;
            AudioSource Source(string name, bool around, float reach, MapBus bus) { var s = new GameObject(name).AddMapSound(bus); s.transform.SetParent(room.transform, false); s.playOnAwake = false; s.dopplerLevel = 0; s.spatialBlend = around ? 0 : 1; s.minDistance = 2; s.maxDistance = reach; s.rolloffMode = AudioRolloffMode.Linear; return s; }
            AudioSource shutter, flourish;
            int beatLeft;
            void BuildMusic()
            {
                piano = Source("Pianist", true, 60, MapBus.Music);
                reel = Source("Projector", true, 60, MapBus.Effects);
                shutter = Source("Projector shutter", true, 60, MapBus.Effects);
                flourish = Source("Repair flourish", true, 60, MapBus.Music);
                piano.loop = reel.loop = true;
                piano.volume = reel.volume = 0;
                made.Add(piano.gameObject); made.Add(reel.gameObject); made.Add(shutter.gameObject); made.Add(flourish.gameObject);
                SilentPiano.Clip("film"); SilentPiano.Clip("end"); SilentPiano.Clip("reel"); SilentPiano.Clip("clap");
                SilentPiano.Clip("click"); SilentPiano.Clip("splice");
            }
            // The shutter is heard from every seat. A late arrival joins the current second,
            // without playing the missed ones or restarting the projector.
            void Gate(float pitch)
            {
                var clip = SilentPiano.Clip("click");
                if (!clip) return;
                shutter.pitch = pitch;
                shutter.PlayOneShot(clip, pitch > 1 ? .19f : .49f);
            }
            void Countdown()
            {
                int left = Mathf.CeilToInt(holdLeft);
                if (beatLeft > left) Gate(1.9f - .15f * left);
                beatLeft = left;
            }
            void Mended()
            {
                var clip = SilentPiano.Clip("splice");
                if (clip && flourish) flourish.PlayOneShot(clip, .38f);
            }
            void Music()
            {
                if (!piano) return;
                float dt = Time.unscaledDeltaTime; bool bright = ending || coloured; var want = SilentPiano.Clip(bright ? "end" : "film"); var hum = SilentPiano.Clip("reel");
                if (hum && reel.clip != hum) { reel.clip = hum; reel.Play(); }
                reel.volume = Mathf.MoveTowards(reel.volume, Inside ? .16f : 0, dt * .5f);
                if (want && piano.clip != want) { piano.volume = Mathf.MoveTowards(piano.volume, 0, dt * 1.6f); if (piano.volume <= .001f) { piano.clip = want; piano.time = bright ? 0 : at % piano.clip.length; piano.Play(); } return; }
                piano.volume = Mathf.MoveTowards(piano.volume, Inside && want ? .50f : 0, dt * .5f);
                // It follows the picture; a small difference is let be.
                if (want && !bright && piano.isPlaying && Mathf.Abs(Mathf.DeltaAngle(piano.time * 9, at * 9)) / 9 > .22f) piano.time = Mathf.Min(at, want.length - .05f);
            }
            void Click(Vector3 where) { var c = SilentPiano.Clip("click"); if (!once) once = Source("Projector's click", false, 14, MapBus.Effects); once.maxDistance = 14; once.transform.position = where; if (c) { once.clip = c; once.volume = .55f; once.Play(); } }
            /// On the stage and before it, for those who come out and for whoever stands there; not over somebody's film.
            void Applause(Vector3 body, float over)
            {
                if (lying || Inside) SilentPiano.Clip("click");
                int stamp = Told(9); if (stamp != clappedFor) { clappedFor = stamp; clapped = stamp == 0 || over > 3; }
                if (clapped || Inside) return;
                if (Told(1) == 0 && over > .6f && !ScreenFree()) { clapped = true; return; }
                var c = SilentPiano.Clip("clap"); if (!c) return; clapped = true; if (over > 5) return;
                if (!once) once = Source("Projector's click", false, 14, MapBus.Effects); once.maxDistance = 22; once.transform.position = CabaretPlugin.Origin + new Vector3(0, 1.6f, 0); once.clip = c; once.volume = .6f; once.Play();
            }
            static bool ScreenFree() => !ScreenVideo.OnScreen && ((int?)NativeCabaretClient.World?["stage_roles"]?["broadcast"] ?? 0) == 0;
            void ClearMusic() { piano = reel = shutter = flourish = null; beatLeft = 0; }
        }
    }
}
