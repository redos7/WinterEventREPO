using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // The sounds of the height: a thin wind, the light's own breath, a note under every step that climbs with the road,
        // and the estate far below, soft.
        sealed partial class Road
        {
            const int Rate = 22050;
            Task<Dictionary<string, float[]>> scoring;
            readonly Dictionary<string, AudioClip> score = new();
            readonly AudioSource[] voices = new AudioSource[12];
            AudioSource wind, breath, sail, glass;
            int nextVoice;
            int heardStrike;   // the room's clock, whole: a float does not hold every one of its stamps

            static Dictionary<string, float[]> Compose()
            {
                var all = new Dictionary<string, float[]>(); const float Tau = Mathf.PI * 2;
                float[] Clip(float seconds, Func<float, int, float> f) { var d = new float[(int)(seconds * Rate)]; for (int i = 0; i < d.Length; i++) d[i] = f(i / (float)Rate, i); return d; }
                float[] Loop(float[] d, float seconds) { int n = (int)(seconds * Rate), keep = d.Length - n; var r = new float[keep]; for (int i = 0; i < keep; i++) { r[i] = d[i]; if (i < n) { float k = i / (float)n; r[i] = d[i] * Mathf.Sqrt(k) + d[keep + i] * Mathf.Sqrt(1 - k); } } return r; }
                float Noise(ref uint s) { s = s * 1664525 + 1013904223; return (s >> 16) / 32768f - 1; }
                uint s1 = 11; float a1 = 0, b1 = 0, c1 = 0;
                all["wind"] = Loop(Clip(15, (t, i) => { float gust = .5f + .3f * Mathf.Sin(t * .53f) * Mathf.Sin(t * .19f + 1) + .2f * Mathf.Sin(t * 1.1f + .6f * Mathf.Sin(t * .4f)); a1 += (Noise(ref s1) - a1) * (.03f + .05f * gust); b1 += (a1 - b1) * .004f; c1 += (a1 - b1 - c1) * .35f; return c1 * (.7f + 1.7f * gust); }), 2);
                // Fifths that lean on one another, very slowly.
                float[] breathHz = { 146.8f, 220f, 293.7f, 440f, 587.3f };
                all["breath"] = Loop(Clip(20, (t, i) =>
                {
                    float sum = 0;
                    for (int k = 0; k < breathHz.Length; k++) { float swell = .5f + .5f * Mathf.Sin(Tau * t / (7.1f + 1.7f * k) + k * 1.9f); sum += swell * swell * (Mathf.Sin(Tau * breathHz[k] * t + .6f * Mathf.Sin(t * (.9f + k * .3f))) + .4f * Mathf.Sin(Tau * breathHz[k] * 1.004f * t)) / (1.5f + k * .8f); }
                    return sum * .16f;
                }), 3);
                all["step"] = Clip(2.4f, (t, i) => { float env = Mathf.Clamp01(t * 90); return env * (.34f * Mathf.Exp(-t * 2.3f) * Mathf.Sin(Tau * 440 * t) + .17f * Mathf.Exp(-t * 3.6f) * Mathf.Sin(Tau * 1318.5f * t) + .09f * Mathf.Exp(-t * 6) * Mathf.Sin(Tau * 2435 * t) + .05f * Mathf.Exp(-t * 11) * Mathf.Sin(Tau * 3950 * t)); });
                int[] notes = { 0, 7, 12, 4, 14, 19, 9, 16, 24, 21, 28 };
                var shimmerPhase = Array.ConvertAll(notes, n => Tau * 523.3f * Mathf.Pow(2, n / 12f));
                all["shimmer"] = Clip(4.5f, (t, i) => { float sum = 0; for (int k = 0; k < shimmerPhase.Length; k++) { float z = k * .13f + .05f * Mathf.Sin(k * 5), q = t - z; if (q > 0) sum += Mathf.Clamp01(q * 60) * Mathf.Exp(-q * 2.2f) * Mathf.Sin(shimmerPhase[k] * q) * .11f; } return sum; });
                uint s2 = 5; float a2 = 0;
                all["open"] = Clip(1.1f, (t, i) => { a2 += (Noise(ref s2) - a2) * Mathf.Lerp(.30f, .05f, t); return a2 * 1.1f * Mathf.Clamp01(t * 14) * Mathf.Exp(-t * 4.2f) + .22f * Mathf.Exp(-t * 5) * Mathf.Sin(Tau * (110 * t - 22 * t * t)); });
                uint s3 = 9; float a3 = 0, b3 = 0;
                all["sail"] = Loop(Clip(7, (t, i) => { a3 += (Noise(ref s3) - a3) * .12f; b3 += (a3 - b3) * .01f; return (a3 - b3) * (.7f + .3f * Mathf.Sin(t * 4.1f + Mathf.Sin(t * 1.7f))); }), 1);
                // The foot meets the snow: one low bell, soft, and the light runs away over the snow. (Partials of a bell; nothing sudden.)
                uint s4 = 21; float a4 = 0;
                float[] touchHz = { 98f, 196f, 233.1f, 293.7f, 392f, 588f }, level = { .30f, .34f, .13f, .13f, .10f, .06f };
                all["touch"] = Clip(5, (t, i) => { float sum = 0; for (int k = 0; k < touchHz.Length; k++) sum += level[k] * Mathf.Exp(-t * (.7f + .34f * k)) * Mathf.Sin(Tau * touchHz[k] * t + .3f * Mathf.Sin(t * 3)); a4 += (Noise(ref s4) - a4) * .10f; return Mathf.Clamp01(t * 26) * sum * .8f + a4 * .55f * Mathf.Clamp01(t * 9) * Mathf.Exp(-t * 2.4f); });
                // A landing: snow gives way, and the chord one has been walking on comes to rest.
                uint s5 = 31; float a5 = 0, b5 = 0;
                float[] landHz = { 146.8f, 220f, 293.7f, 370f, 440f };
                all["land"] = Clip(3.2f, (t, i) => { a5 += (Noise(ref s5) - a5) * .22f; b5 += (a5 - b5) * .02f; float sum = 0; for (int k = 0; k < landHz.Length; k++) { float q = t - .05f * k; if (q > 0) sum += Mathf.Clamp01(q * 40) * Mathf.Exp(-q * (1.5f + .3f * k)) * Mathf.Sin(Tau * landHz[k] * q) * .11f; } return (a5 - b5) * .8f * Mathf.Clamp01(t * 60) * Mathf.Exp(-t * 9) + sum; });
                // The hall: glasses rubbed with a wet finger, each coming and going in its own time.
                float[] glassHz = { 293.7f, 440f, 554.4f, 659.3f, 880f, 1108.7f };
                all["glass"] = Loop(Clip(23, (t, i) => { float sum = 0; for (int k = 0; k < glassHz.Length; k++) { float swell = Mathf.Max(0, Mathf.Sin(Tau * t / (5.3f + 2.1f * k) + k * 2.3f)); swell *= swell; sum += swell * (Mathf.Sin(Tau * glassHz[k] * t + .5f * Mathf.Sin(Tau * 4.7f * t + k)) + .22f * Mathf.Sin(Tau * glassHz[k] * 2.003f * t)) / (1.6f + k * .75f); } return sum * .15f; }), 3);
                all["bells"] = Clip(1.9f, (t, i) => { float sum = 0; for (int k = 0; k < 9; k++) { float q = t - k * .125f - .02f * Mathf.Sin(k * 7); if (q > 0) sum += Mathf.Clamp01(q * 220) * Mathf.Exp(-q * 13) * (Mathf.Sin(Tau * (2960 + 90 * (k * 5 % 4)) * q) + .6f * Mathf.Sin(Tau * (4420 + 130 * (k * 3 % 5)) * q)) * (.16f - .011f * k); } return sum; });
                // Its rising from the floor: a chord that grows and is let go.
                float[] riseHz = { 146.8f, 220f, 293.7f, 370f, 440f, 587.3f, 880f };
                all["rise"] = Clip(8, (t, i) => { float env = Mathf.SmoothStep(0, 1, t / 4.5f) * (1 - Mathf.SmoothStep(0, 1, (t - 5) / 3)), sum = 0; for (int k = 0; k < riseHz.Length; k++) sum += Mathf.Clamp01(t * 1.4f - k * .55f) * (Mathf.Sin(Tau * riseHz[k] * t + .8f * Mathf.Sin(t * (1.1f + .2f * k))) + .5f * Mathf.Sin(Tau * riseHz[k] * 1.005f * t)) / (2 + k * .6f); return env * sum * .22f; });
                return all;
            }

            void Score()
            {
                scoring ??= Task.Run(Compose);
                if (score.Count > 0 || !scoring.IsCompleted || scoring.IsFaulted || !root) return;
                foreach (var pair in scoring.Result) { var c = AudioClip.Create("High " + pair.Key, pair.Value.Length, 1, Rate, false); c.SetData(pair.Value, 0); made.Add(c); score[pair.Key] = c; }
                AudioSource Voice(string name, float reach, bool around)
                {
                    var s = new GameObject(name).AddMapSound(); s.transform.SetParent(root, false);
                    s.playOnAwake = false; s.spatialBlend = around ? 0 : 1; s.dopplerLevel = 0; s.minDistance = 2; s.maxDistance = reach; s.rolloffMode = AudioRolloffMode.Linear; return s;
                }
                AudioSource Bed(string clip) { var s = Voice("High " + clip, 60, true); s.clip = score[clip]; s.loop = true; s.volume = 0; return s; }
                wind = Bed("wind"); breath = Bed("breath"); sail = Bed("sail"); glass = Bed("glass");
                for (int i = 0; i < voices.Length; i++) voices[i] = Voice("High sound", 34, false);
            }
            void Say(string clip, Vector3 world, float volume, float pitch = 1, bool around = false, float reach = 34)
            {
                if (!score.TryGetValue(clip, out var c)) return;
                var s = voices[nextVoice++ % voices.Length]; if (!s) return;
                s.Stop(); s.clip = c; s.transform.position = world; s.spatialBlend = around ? 0 : 1; s.maxDistance = reach; s.volume = volume; s.pitch = pitch; s.Play();
            }
            void Listen()
            {
                Score(); if (!wind) return;
                float k = 1 - Mathf.Exp(-1.3f * Time.unscaledDeltaTime), high = 0, falling = 0, hall = 0;
                if (Inside)
                {
                    var at = Local(PlayerController.instance.rb.position); high = Mathf.Clamp01((at.y - 2) / 24); hall = Mathf.Clamp01(1.6f - (at - (Vector3)Plan.Pads[1]).magnitude / 12);
                    if (walkers.TryGetValue(CabaretNetwork.Actor, out var me)) falling = me.Canopy;
                }
                void Bed(AudioSource s, float v) { s.volume = Mathf.Lerp(s.volume, v, k); if (v > 0 && !s.isPlaying) s.Play(); else if (v <= 0 && s.volume < .002f && s.isPlaying) s.Stop(); }
                // (Between the walls of the hall the wind is a little farther off.)
                Bed(wind, Inside ? (.05f + .19f * high) * (1 - .45f * hall) : 0); Bed(breath, Inside ? (.10f + .06f * high) * (1 - .35f * hall) : 0); Bed(glass, Inside ? .20f * hall : 0); Bed(sail, Inside ? .20f * falling : 0);
                // The strike: the sheet over the trees answers.
                float struck = Struck;
                if (struck < 1.2f && Stamp(0) != heardStrike)
                {
                    heardStrike = Stamp(0); var sky = CabaretPlugin.Origin + (Vector3)Plan.Samples[14] + Vector3.up * 7;
                    Say("shimmer", sky, Down ? .85f : .38f, Down ? 1 : .75f, false, 60);
                }
            }
            static readonly int[] Scale = { 0, 2, 4, 7, 9 };
            static float Note(int k) => Mathf.Pow(2, (Scale[(k % 5 + 5) % 5] + 12 * Mathf.FloorToInt(k / 5f)) / 12f);
            // Higher with the road, and never quite the same tune twice.
            // (On a cloud they are muffled.)
            void StepNote(Vector3 feet, bool own) => Say("step", CabaretPlugin.Origin + feet, (own ? .26f : .20f) * ((feet - (Vector3)Plan.Pads[0]).magnitude < 6.6f ? .55f : 1), .5f * Note(Mathf.Clamp(Mathf.FloorToInt(feet.y / 5.2f), 0, 7) + Mathf.FloorToInt(Mathf.PerlinNoise(feet.x * .6f, feet.z * .6f) * 4.5f)));
            void StarNote(Vector3 at, int k) => Say("step", at, .55f, Note(k % 8));
            void LineSound(int n) { Say("shimmer", CabaretPlugin.Origin + (Vector3)Plan.Pads[1] + Vector3.up * 2, .5f + .05f * n, .75f + .07f * n); }
            // The seven lines ring together, low and then high, as their stars leave the floor.
            void RiseSound() { var ear = CabaretPlugin.Origin + Local(PlayerController.instance.rb.position); Say("shimmer", ear, .75f, .5f, true); Say("shimmer", ear, .5f, 1, true); Say("rise", ear, .8f, 1, true); }
            void TouchSound() => Say("touch", CabaretPlugin.Origin + (Vector3)Plan.Samples[0] + Vector3.up, .85f, 1, false, 60);
            void LandSound() => Say("land", CabaretPlugin.Origin + Local(PlayerController.instance.rb.position), .5f, 1, true);
            void OpenSound() => Say("open", CabaretPlugin.Origin + Local(PlayerController.instance.rb.position), .4f, 1, true);
            void ClearSound() { score.Clear(); wind = breath = sail = glass = null; Array.Clear(voices, 0, voices.Length); }
        }
    }
}
