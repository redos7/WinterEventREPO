using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    // How the guests' fireworks are heard. The flash is there at once, its sound comes later the farther off it is; the air takes
    // the edge from it, walls and the hall's glass most of the rest, and the house front answers the loud ones. A few voices for
    // all: of a crowded sky the loudest are heard, and under a roof everything steps back behind the stage and the guests' talk.
    internal static class SaluteSound
    {
        const float Speed = 335, Near = 90, Far = 140; const int Voices = 22, Sky = 36;
        /// The front of the hall that throws a report back, over its door.
        static readonly Vector3 House = new Vector3(0, 4, 8.5f);
        internal sealed class Ear { internal readonly HashSet<int> Played = new HashSet<int>(); internal readonly Dictionary<SaluteLoop, AudioSource> Loops = new Dictionary<SaluteLoop, AudioSource>(); internal bool Met; }
        sealed class Voice { internal AudioSource Source; internal AudioLowPassFilter Dull; internal float Level, Until; internal bool Echo; internal TreeLoud Raised; /** What flies is heard where it flies (RED, 31 Dec): its way, when it began, how far off it was a moment ago. */ internal System.Func<float, Vector3> Way; internal float Began, Pitch, Off; /** Made ahead, for nobody yet: as if it were not there. */ internal bool Kept; }
        static readonly List<Voice> voices = new List<Voice>(); static Transform root; static Vector3 ear; static float roofed, frame = -1;
        internal static int Heard;

        internal static float Gain(float far) { float g = Mathf.Min(1, 34 / (8 + far)), k = Mathf.Clamp01((far - Near) / (Far - Near)); return g * (1 - k * k * (3 - 2 * k)); }
        /// 1 in the hall, its lobby, the bar and the rooms: what is left there is a third, and dull.
        static void Listen(GoodsStage stage)
        {
            if (frame == Time.frameCount) return; frame = Time.frameCount; if (!root) { root = new GameObject("Voices of the fireworks").transform; root.SetParent(stage.transform, false); voices.Clear(); }
            var ears = StagePA.Ears(); if (ears) ear = ears.position; var hall = ear - CabaretPlugin.Origin; float inside = Mathf.Max(StagePA.Inside(hall), StagePA.InLobby(hall) || StagePA.InWing() ? 1 : Bar.Indoors(hall)); roofed = Mathf.Lerp(roofed, inside, 1 - Mathf.Exp(-8 * Time.unscaledDeltaTime));
            foreach (var v in voices) if (v.Source.isPlaying) Tune(v);
        }
        static void Fly(Voice v)
        {
            float t = Time.unscaledTime - v.Began; var at = v.Way(Mathf.Max(0, t)); if (float.IsNaN(at.x + at.y + at.z)) return; v.Source.transform.position = at;
            // It passes by: a little higher while it comes, a little lower while it goes.
            float off = (at - ear).magnitude, dt = Time.unscaledDeltaTime; if (v.Off > 0 && dt > .001f && dt < .2f) { float to = Mathf.Clamp(1 - .7f * (off - v.Off) / dt / Speed, .92f, 1.08f); v.Source.pitch = Mathf.Lerp(v.Source.pitch, v.Pitch * to, 1 - Mathf.Exp(-9 * dt)); } v.Off = off;
        }
        static void Tune(Voice v) { if (v.Way != null) Fly(v); float far = (v.Source.transform.position - ear).magnitude; v.Source.volume = Mathf.Min(1, v.Level * Gain(far) * (1 - .68f * roofed)); v.Dull.cutoffFrequency = Mathf.Lerp(v.Echo ? 1500 : 17500 / (1 + far * .019f), 950, roofed); }
        static Voice Free(float worth, int most = Voices)
        {
            int used = 0; Voice kept = null; foreach (var v in voices) if (v.Kept) kept ??= v; else { used++; if (!v.Source.isPlaying && Time.unscaledTime > v.Until) return v; }
            if (used < most) { if (kept == null) return Make(); kept.Kept = false; return kept; }
            Voice least = null; foreach (var v in voices) if (!v.Kept && v.Source.volume < worth && (least == null || v.Source.volume < least.Source.volume)) least = v; return least;
        }
        static Voice Make() { var go = new GameObject("Firework voice"); go.transform.SetParent(root, false); var s = go.AddMapSound(); s.playOnAwake = false; s.spatialBlend = 1; s.dopplerLevel = 0; s.rolloffMode = AudioRolloffMode.Custom; s.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0, 1, 1)); s.maxDistance = 500; s.priority = 72; var v = new Voice { Source = s, Dull = go.AddComponent<AudioLowPassFilter>() }; v.Dull.lowpassResonanceQ = 1; voices.Add(v); return v; }
        /// One voice more for the New Year's sky, made ahead (each is a source with two filters, and with the last chord a dozen were wanted at once). False: there are enough.
        internal static bool Ahead(GoodsStage stage) { Listen(stage); if (voices.Count >= Sky) return false; var v = Make(); v.Raised = v.Source.gameObject.AddComponent<TreeLoud>(); v.Kept = true; return true; }
        static void Play(GoodsStage stage, string clip, Vector3 at, float level, float pitch, float wait, bool echo, float way, System.Func<float, Vector3> path = null, float raise = 1)
        {
            var c = stage.Clip(clip); if (!c || wait < -1.6f) return; float worth = level * Gain(way); if (worth < .012f) return; var v = Free(worth, raise > 1 ? Sky : Voices); if (v == null) return; v.Source.Stop(); if (raise != 1 && !v.Raised) v.Raised = v.Source.gameObject.AddComponent<TreeLoud>(); if (v.Raised) v.Raised.Gain = raise; v.Source.ignoreListenerVolume = raise > 1; v.Source.priority = raise > 1 ? 40 : 72; v.Source.transform.position = at; v.Source.clip = c; v.Source.pitch = v.Pitch = pitch; v.Way = path; v.Off = 0; v.Began = Time.unscaledTime + wait; v.Level = echo ? level * Gain(way) / Mathf.Max(.05f, Gain((at - ear).magnitude)) : level; v.Echo = echo; v.Source.spread = way < 25 ? 20 : 50; v.Until = Time.unscaledTime + Mathf.Max(0, wait) + .05f; Tune(v); v.Source.PlayDelayed(Mathf.Max(0, wait)); Heard++; // (After a hitch rather a little late than never.)
        }
        static bool Loud(string clip) => clip is "salute_boom" or "salute_pop" or "salute_thump" or "salute_volley" or "salute_crackle" or "salute_ball";

        /// Once a frame for one firework: `since` its match, `loud` how much of it (it dies with the host's switch).
        /// `raise`: over the great tree's piece and past the bow everything else makes to it (the New Year's sky).
        internal static void Follow(GoodsStage stage, SaluteLook look, Ear mine, float since, float loud, float raise = 1) => Follow(stage, look.Cues, look.Loops, mine, since, loud, raise);
        internal static void Follow(GoodsStage stage, List<SaluteCue> cues, List<SaluteLoop> loops, Ear mine, float since, float loud, float raise = 1)
        {
            Listen(stage);
            // Who comes in the middle does not hear what is over.
            if (!mine.Met) { mine.Met = true; for (int i = 0; i < cues.Count; i++) if (cues[i].At < since - .25f) mine.Played.Add(i); }
            for (int i = 0; i < cues.Count; i++)
            {
                var c = cues[i]; if (since < c.At || !mine.Played.Add(i) || loud < .3f) continue; float far = (c.From - ear).magnitude; Play(stage, c.Clip, c.From, c.Level, c.Pitch, far / Speed - (since - c.At), false, far, c.Way, raise);
                if (Loud(c.Clip) && roofed < .5f) { var house = CabaretPlugin.Origin + House; float way = (c.From - house).magnitude + (house - ear).magnitude; if (way > far + 6) Play(stage, c.Clip, house, c.Level * .30f, c.Pitch * .98f, way / Speed - (since - c.At), true, way); }
            }
            if (loops != null) foreach (var l in loops)
            {
                var (at, level, pitch) = l.Now(since); float far = (at - ear).magnitude, volume = Mathf.Min(1, level * loud * Gain(far) * (1 - .68f * roofed)); mine.Loops.TryGetValue(l, out var s);
                if (volume < .004f) { if (s && s.isPlaying) s.Stop(); continue; }
                if (!s) { s = new GameObject("Firework loop").AddMapSound(); s.transform.SetParent(root, false); s.playOnAwake = false; s.loop = true; s.spatialBlend = 1; s.dopplerLevel = .4f; s.rolloffMode = AudioRolloffMode.Custom; s.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0, 1, 1)); s.maxDistance = 500; s.priority = 96; s.gameObject.AddComponent<AudioLowPassFilter>(); mine.Loops[l] = s; }
                s.transform.position = at; s.volume = volume; s.pitch = pitch; s.GetComponent<AudioLowPassFilter>().cutoffFrequency = Mathf.Lerp(17500 / (1 + far * .019f), 950, roofed);
                // All hear the same beat of the wings: it follows the room's clock.
                if (!s.isPlaying) { s.clip = stage.Clip(l.Clip); if (!s.clip) continue; s.timeSamples = (int)(Mathf.Repeat(since, s.clip.length) * s.clip.frequency) % s.clip.samples; s.Play(); }
            }
        }
        internal static void Leave(Ear mine) { foreach (var s in mine.Loops.Values) if (s) Object.Destroy(s.gameObject); mine.Loops.Clear(); }
        /// The New Year's sky is called off: its last reports do not hang over a silent yard.
        internal static void HushRaised() { foreach (var v in voices) if (v.Source && v.Source.isPlaying && v.Source.ignoreListenerVolume) v.Source.Stop(); }
        internal static void Hush() { foreach (var v in voices) if (v.Source) v.Source.Stop(); }
    }
}
