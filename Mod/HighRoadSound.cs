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
            AudioSource wind, breath, sail;
            int nextVoice;
            float heardStrike = -1;

            static Dictionary<string, float[]> Compose()
            {
                var all = new Dictionary<string, float[]>(); const float Tau = Mathf.PI * 2;
                float[] Clip(float seconds, Func<float, int, float> f) { var d = new float[(int)(seconds * Rate)]; for (int i = 0; i < d.Length; i++) d[i] = f(i / (float)Rate, i); return d; }
                float[] Loop(float[] d, float seconds) { int n = (int)(seconds * Rate), keep = d.Length - n; var r = new float[keep]; for (int i = 0; i < keep; i++) { r[i] = d[i]; if (i < n) { float k = i / (float)n; r[i] = d[i] * Mathf.Sqrt(k) + d[keep + i] * Mathf.Sqrt(1 - k); } } return r; }
                float Noise(ref uint s) { s = s * 1664525 + 1013904223; return (s >> 16) / 32768f - 1; }
                uint s1 = 11; float a1 = 0, b1 = 0, c1 = 0;
                all["wind"] = Loop(Clip(15, (t, i) => { float gust = .5f + .3f * Mathf.Sin(t * .53f) * Mathf.Sin(t * .19f + 1) + .2f * Mathf.Sin(t * 1.1f + .6f * Mathf.Sin(t * .4f)); a1 += (Noise(ref s1) - a1) * (.03f + .05f * gust); b1 += (a1 - b1) * .004f; c1 += (a1 - b1 - c1) * .35f; return c1 * (.7f + 1.7f * gust); }), 2);
                // Fifths that lean on one another, very slowly.
                all["breath"] = Loop(Clip(20, (t, i) =>
                {
                    float sum = 0; float[] hz = { 146.8f, 220f, 293.7f, 440f, 587.3f };
                    for (int k = 0; k < hz.Length; k++) { float swell = .5f + .5f * Mathf.Sin(Tau * t / (7.1f + 1.7f * k) + k * 1.9f); sum += swell * swell * (Mathf.Sin(Tau * hz[k] * t + .6f * Mathf.Sin(t * (.9f + k * .3f))) + .4f * Mathf.Sin(Tau * hz[k] * 1.004f * t)) / (1.5f + k * .8f); }
                    return sum * .16f;
                }), 3);
                all["step"] = Clip(2.4f, (t, i) => { float env = Mathf.Clamp01(t * 90); return env * (.34f * Mathf.Exp(-t * 2.3f) * Mathf.Sin(Tau * 440 * t) + .17f * Mathf.Exp(-t * 3.6f) * Mathf.Sin(Tau * 1318.5f * t) + .09f * Mathf.Exp(-t * 6) * Mathf.Sin(Tau * 2435 * t) + .05f * Mathf.Exp(-t * 11) * Mathf.Sin(Tau * 3950 * t)); });
                all["shimmer"] = Clip(4.5f, (t, i) => { float sum = 0; for (int k = 0; k < 11; k++) { float z = k * .13f + .05f * Mathf.Sin(k * 5), q = t - z; if (q > 0) sum += Mathf.Clamp01(q * 60) * Mathf.Exp(-q * 2.2f) * Mathf.Sin(Tau * 523.3f * Mathf.Pow(2, new[] { 0, 7, 12, 4, 14, 19, 9, 16, 24, 21, 28 }[k] / 12f) * q) * .11f; } return sum; });
                uint s2 = 5; float a2 = 0;
                all["open"] = Clip(1.1f, (t, i) => { a2 += (Noise(ref s2) - a2) * Mathf.Lerp(.30f, .05f, t); return a2 * 1.1f * Mathf.Clamp01(t * 14) * Mathf.Exp(-t * 4.2f) + .22f * Mathf.Exp(-t * 5) * Mathf.Sin(Tau * (110 * t - 22 * t * t)); });
                uint s3 = 9; float a3 = 0, b3 = 0;
                all["sail"] = Loop(Clip(7, (t, i) => { a3 += (Noise(ref s3) - a3) * .12f; b3 += (a3 - b3) * .01f; return (a3 - b3) * (.7f + .3f * Mathf.Sin(t * 4.1f + Mathf.Sin(t * 1.7f))); }), 1);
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
                wind = Bed("wind"); breath = Bed("breath"); sail = Bed("sail");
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
                float k = 1 - Mathf.Exp(-1.3f * Time.unscaledDeltaTime), high = 0, falling = 0;
                if (Inside)
                {
                    high = Mathf.Clamp01((Local(PlayerController.instance.rb.position).y - 2) / 24);
                    if (walkers.TryGetValue(CabaretNetwork.Actor, out var me)) falling = me.Canopy;
                }
                void Bed(AudioSource s, float v) { s.volume = Mathf.Lerp(s.volume, v, k); if (v > 0 && !s.isPlaying) s.Play(); else if (v <= 0 && s.volume < .002f && s.isPlaying) s.Stop(); }
                Bed(wind, Inside ? .05f + .17f * high : 0); Bed(breath, Inside ? .10f + .06f * high : 0); Bed(sail, Inside ? .20f * falling : 0);
                // The strike: the sheet over the trees answers.
                float struck = Struck;
                if (struck < 1.2f && Stamp(0) != (int)heardStrike)
                {
                    heardStrike = Stamp(0); var at = CabaretPlugin.Origin + (Vector3)Plan.Samples[14] + Vector3.up * 7;
                    Say("shimmer", at, Down ? .85f : .38f, Down ? 1 : .75f, false, 60);
                }
            }
            static readonly int[] Scale = { 0, 2, 4, 7, 9 };
            static float Note(int k) => Mathf.Pow(2, (Scale[(k % 5 + 5) % 5] + 12 * Mathf.FloorToInt(k / 5f)) / 12f);
            // Higher with the road, and never quite the same tune twice.
            void StepNote(Vector3 feet, bool own) => Say("step", CabaretPlugin.Origin + feet, own ? .26f : .20f, .5f * Note(Mathf.Clamp(Mathf.FloorToInt(feet.y / 5.2f), 0, 7) + Mathf.FloorToInt(Mathf.PerlinNoise(feet.x * .6f, feet.z * .6f) * 4.5f)));
            void StarNote(Vector3 at, int k) => Say("step", at, .55f, Note(k % 8));
            void LineSound(int n) { Say("shimmer", CabaretPlugin.Origin + (Vector3)Plan.Pads[1] + Vector3.up * 2, .5f + .05f * n, .75f + .07f * n); }
            // The seven lines ring together, low and then high, as their stars leave the floor.
            void RiseSound() { var ear = CabaretPlugin.Origin + Local(PlayerController.instance.rb.position); Say("shimmer", ear, .75f, .5f, true); Say("shimmer", ear, .5f, 1, true); Say("step", ear, .5f, .5f, true); Say("step", ear, .4f, .75f, true); }
            void OpenSound() => Say("open", CabaretPlugin.Origin + Local(PlayerController.instance.rb.position), .4f, 1, true);
            void ClearSound() { score.Clear(); wind = breath = sail = null; Array.Clear(voices, 0, voices.Length); }
        }
    }
}
