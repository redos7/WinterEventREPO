using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // A summer night made of arithmetic: crickets, frogs, water, leaves, seven notes. Whatever sounds on the estate
        // comes through the water, low and far off.
        sealed partial class Water
        {
            const int Rate = 22050;
            Task<Dictionary<string, float[]>> scoring;
            readonly Dictionary<string, AudioClip> score = new();
            readonly AudioSource[] voices = new AudioSource[10];
            AudioSource crickets, crickets2, leaves, lap;
            int nextVoice;
            readonly List<(AudioLowPassFilter low, AudioSource source)> under = new();
            readonly List<AudioSource> quiet = new();
            float listenAt;

            static Dictionary<string, float[]> Compose()
            {
                var all = new Dictionary<string, float[]>(); const float Tau = Mathf.PI * 2;
                float[] Clip(float seconds, Func<float, int, float> f) { var d = new float[(int)(seconds * Rate)]; for (int i = 0; i < d.Length; i++) d[i] = f(i / (float)Rate, i); return d; }
                // A loop's end runs into its beginning.
                float[] Loop(float[] d, float seconds) { int n = (int)(seconds * Rate), keep = d.Length - n; var r = new float[keep]; for (int i = 0; i < keep; i++) { r[i] = d[i]; if (i < n) { float k = i / (float)n; r[i] = d[i] * Mathf.Sqrt(k) + d[keep + i] * Mathf.Sqrt(1 - k); } } return r; }
                float Noise(ref uint s) { s = s * 1664525 + 1013904223; return (s >> 16) / 32768f - 1; }
                float[] Night(uint seed, (float hz, float rate, float gain, float phase, float rest)[] who, float seconds)
                {
                    return Loop(Clip(seconds + 1, (t, i) =>
                    {
                        float sum = 0;
                        foreach (var w in who)
                        {
                            float u = t * w.rate + w.phase, beat = u - Mathf.Floor(u); if (Mathf.Sin(u * w.rest + w.phase * 5) < -.35f) continue; // a rest now and then
                            float pulse = beat * 4; int k = (int)pulse; if (k > 2) continue; float q = pulse - k, env = Mathf.Sin(q * Mathf.PI); env *= env;
                            sum += w.gain * env * (Mathf.Sin(Tau * w.hz * t) + .22f * Mathf.Sin(Tau * w.hz * 2.01f * t));
                        }
                        return sum * .3f;
                    }), 1);
                }
                all["crickets"] = Night(3, new[] { (4180f, 2.3f, .50f, .1f, .13f), (4420f, 2.71f, .34f, .6f, .11f), (3890f, 1.93f, .28f, .3f, .17f) }, 11);
                all["crickets2"] = Night(8, new[] { (4650f, 3.1f, .30f, .2f, .15f), (4050f, 2.17f, .36f, .8f, .09f), (5150f, 7.3f, .12f, .5f, .07f) }, 13);
                uint s1 = 7; float a1 = 0, b1 = 0;
                all["leaves"] = Loop(Clip(13, (t, i) => { a1 += (Noise(ref s1) - a1) * .22f; b1 += (a1 - b1) * .02f; float gust = .5f + .5f * Mathf.Sin(t * .61f) * Mathf.Sin(t * .23f + 1); return (a1 - b1) * (.25f + .75f * gust * gust); }), 2);
                uint s2 = 21; float a2 = 0;
                all["lap"] = Loop(Clip(10, (t, i) => { a2 += (Noise(ref s2) - a2) * .035f; float w = Mathf.Max(0, Mathf.Sin(t * 1.9f + .7f * Mathf.Sin(t * .7f))); return a2 * 2.6f * w * w + .10f * w * w * Mathf.Sin(Tau * (330 + 90 * Mathf.Sin(t * 3.1f)) * t) * Mathf.Max(0, Mathf.Sin(t * 13)); }), 2);
                all["step"] = Clip(.42f, (t, i) => Mathf.Exp(-t * 13) * .5f * Mathf.Sin(Tau * (410 * t + 260 * t * t * 2)) + Mathf.Exp(-Mathf.Abs(t - .07f) * 46) * .22f * Mathf.Sin(Tau * 1150 * t));
                all["plop"] = Clip(.6f, (t, i) => Mathf.Exp(-t * 9) * .7f * Mathf.Sin(Tau * (190 * t + 330 * t * t)) + Mathf.Exp(-Mathf.Abs(t - .11f) * 34) * .25f * Mathf.Sin(Tau * 760 * t));
                all["frog"] = Clip(.62f, (t, i) => { float env = Mathf.Clamp01(t * 26) * Mathf.Exp(-Mathf.Max(0, t - .34f) * 13), rasp = Mathf.Pow(.5f + .5f * Mathf.Sin(Tau * 37 * t), 3); return env * rasp * .55f * (Mathf.Sin(Tau * (610 + 120 * t) * t) + .6f * Mathf.Sin(Tau * (1180 + 160 * t) * t)); });
                uint s3 = 5; float a3 = 0, b3 = 0;
                float[] Rush(float seconds, bool down) => Clip(seconds, (t, i) =>
                {
                    float u = t / seconds, open = down ? Mathf.Lerp(.30f, .012f, Mathf.Sqrt(u)) : Mathf.Lerp(.012f, .22f, u * u); a3 += (Noise(ref s3) - a3) * open; b3 += (a3 - b3) * .004f;
                    float env = Mathf.Sin(Mathf.PI * Mathf.Pow(u, down ? .45f : .8f)), bubbles = 0;
                    for (int k = 0; k < 9; k++) { float z = .12f + k * .085f * seconds, q = t - z; if (q > 0 && q < .16f) bubbles += Mathf.Exp(-q * 24) * Mathf.Sin(Tau * (300 + 57 * (k * 5 % 7) + 1500 * q) * q) * .16f; }
                    return Mathf.Clamp((a3 - b3) * 2.1f * env + bubbles + .16f * env * Mathf.Sin(Tau * 58 * t), -1, 1);
                });
                all["dive"] = Rush(2.4f, true); all["rise"] = Rush(1.9f, false);
                all["note"] = Clip(3.4f, (t, i) => { float e = Mathf.Exp(-t * 1.5f) * Mathf.Clamp01(t * 90); return .34f * e * (Mathf.Sin(Tau * 523.25f * t + .8f * Mathf.Exp(-t * 5) * Mathf.Sin(Tau * 1467 * t)) + .3f * Mathf.Exp(-t * 2) * Mathf.Sin(Tau * 1046.5f * t) + .18f * Mathf.Sin(Tau * 261.6f * t)); });
                return all;
            }

            void Score()
            {
                scoring ??= Task.Run(Compose);
                if (score.Count > 0 || !scoring.IsCompleted || scoring.IsFaulted || !root) return;
                foreach (var pair in scoring.Result) { var c = AudioClip.Create("Summer " + pair.Key, pair.Value.Length, 1, Rate, false); c.SetData(pair.Value, 0); made.Add(c); score[pair.Key] = c; }
                AudioSource Voice(string name, float reach, bool around)
                {
                    var s = new GameObject(name).AddMapSound(); s.transform.SetParent(room.transform, false); made.Add(s.gameObject);
                    s.playOnAwake = false; s.spatialBlend = around ? 0 : 1; s.dopplerLevel = 0; s.minDistance = 1.2f; s.maxDistance = reach; s.rolloffMode = AudioRolloffMode.Linear; return s;
                }
                AudioSource Bed(string clip, float pan) { var s = Voice("Summer " + clip, 60, true); s.clip = score[clip]; s.loop = true; s.panStereo = pan; s.volume = 0; return s; }
                crickets = Bed("crickets", -.45f); crickets2 = Bed("crickets2", .5f); leaves = Bed("leaves", .1f);
                lap = Voice("Water at the bank", 11, false); lap.clip = score["lap"]; lap.loop = true; lap.volume = 0;
                for (int i = 0; i < voices.Length; i++) voices[i] = Voice("Summer sound", 26, false);
            }
            void Say(string clip, Vector3 at, float volume, float pitch = 1, bool around = false)
            {
                if (!score.TryGetValue(clip, out var c)) return;
                var s = voices[nextVoice++ % voices.Length]; if (!s) return;
                s.Stop(); s.clip = c; s.transform.position = at; s.spatialBlend = around ? 0 : 1; s.volume = volume; s.pitch = pitch; s.Play();
            }

            void Listen()
            {
                Score(); if (!crickets) return;
                float k = 1 - Mathf.Exp(-1.6f * Time.unscaledDeltaTime), here = Inside ? 1 - .8f * dark : 0;
                void Bed(AudioSource s, float v) { s.volume = Mathf.Lerp(s.volume, v, k); if (v > 0 && !s.isPlaying) s.Play(); else if (v <= 0 && s.volume < .002f && s.isPlaying) s.Stop(); }
                float shore = Mathf.Clamp01((new Vector2(ownAt.x / 7.9f, ownAt.z / 4.8f).magnitude - .5f) * 1.3f);
                Bed(crickets, here * (.055f + .06f * shore)); Bed(crickets2, here * (.04f + .06f * shore)); Bed(leaves, here * .16f);
                if (Inside) { var q = new Vector2(ownAt.x / 7.6f, ownAt.z / 4.5f); q = q.sqrMagnitude > .01f ? q.normalized : Vector2.up; lap.transform.position = World(new Vector3(q.x * 7.6f, .1f, q.y * 4.5f)); }
                Bed(lap, here * .32f);
                if (!Inside || Time.unscaledTime < listenAt) return;
                listenAt = Time.unscaledTime + 2.5f;
                // Whatever has begun to sound above since.
                foreach (var s in room.transform.root.GetComponentsInChildren<AudioSource>(false))
                {
                    if (!s.isPlaying || s.name.StartsWith("Summer ") || s.name == "Water at the bank" || s.GetComponentInParent<NativeGuestView>() || s.GetComponent<AudioLowPassFilter>() || quiet.Contains(s)) continue;
                    // The snow's own wind is not heard down here at all.
                    if (s.loop && s.spatialBlend < .3f && s.clip && (s.clip.name.IndexOf("wind", StringComparison.OrdinalIgnoreCase) >= 0 || s.clip.name.IndexOf("snow", StringComparison.OrdinalIgnoreCase) >= 0)) { if (!s.mute) { s.mute = true; quiet.Add(s); } continue; }
                    var f = s.gameObject.AddComponent<AudioLowPassFilter>(); f.cutoffFrequency = 520; f.lowpassResonanceQ = 1.1f; under.Add((f, s));
                }
            }
            void Surface()
            {
                foreach (var (f, _) in under) if (f) Destroy(f);
                under.Clear();
                foreach (var s in quiet) if (s) s.mute = false;
                quiet.Clear(); listenAt = 0;
            }

            Vector3 Ear => Camera.main ? Camera.main.transform.position : CabaretPlugin.Origin + WaterAt;
            void DiveSound(bool down) => Say("dive", Ear, down ? .55f : .42f, down ? 1 : 1.18f, true);
            void RiseSound(bool below) => Say("rise", Ear, .5f, below ? 1 : 1.1f, true);
            void StepSound(Vector3 at, bool own) => Say("step", at, own ? .20f : .14f, UnityEngine.Random.Range(.88f, 1.16f));
            static readonly float[] Seven = { 1, 1.125f, 1.25f, 1.5f, 1.6875f, 2, 2.25f };
            void RingSound(Vector3 at, int k) => Say("note", at, .75f, Seven[((k % 7) + 7) % 7]);
            void FrogSound(Vector3 at, bool splash) { if (splash) Say("plop", at, .34f, UnityEngine.Random.Range(.9f, 1.1f)); else Say("frog", at, .30f, UnityEngine.Random.Range(.86f, 1.2f)); }
            void TwinSound() => Say("note", CabaretPlugin.Origin + WaterAt, .28f, .75f);
            void ClearSound() { Surface(); score.Clear(); crickets = crickets2 = leaves = lap = null; Array.Clear(voices, 0, voices.Length); }

            /// A voice from the other side of the ice: it comes through the water where its owner stands.
            internal bool Through(Vector3 head) => ready && Below(head) != Inside && (Inside ? (head - CabaretPlugin.Origin - WaterAt).sqrMagnitude < 14 * 14 : NativeCabaretClient.InDoorway == false);
        }
    }
}
