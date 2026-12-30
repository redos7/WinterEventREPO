using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // The Mouse King's voice: recorded lines out of king-voice-<language>.bin (Authoring/prison/king/voice.py), with the way of
    // the mouth and the two loud words of each. It comes out of his mouth and goes with him, through the game's mixer as every
    // sound of the mine does, so the mine's own reverb is on it; what is his alone is set here: more room and less voice with
    // the distance, dull from behind, a stone niche about him, nothing of all that out in the snow.
    internal sealed class KingVoice
    {
        internal sealed class Sound
        {
            internal int Samples, MouthAt, Mouths, DataAt;
            internal float First, Second, Whole;
            internal AudioClip Clip;
            /// Unpacked on a worker as soon as one knows that he will say it.
            internal volatile float[] Raw; internal bool Asked;
        }
        readonly Dictionary<string, Sound> sounds = new Dictionary<string, Sound>();
        byte[] data; int rate;
        /// Text in both languages, how it is said, and 1 for a whisper, 2 for a shout.
        internal static Dictionary<int, (string ru, string en, string way, int force)> Lines;

        // ---- reading: no Unity objects, for a worker
        internal static KingVoice Read(bool russian)
        {
            var v = new KingVoice(); byte[] All(string name) { using var s = typeof(KingVoice).Assembly.GetManifestResourceStream(name) ?? throw new InvalidDataException("Missing " + name); var b = new byte[s.Length]; int at = 0; while (at < b.Length) at += s.Read(b, at, b.Length - at); return b; }
            if (Lines == null) Lines = JObject.Parse(Encoding.UTF8.GetString(All("Prison.kinglines"))).Properties().ToDictionary(p => int.Parse(p.Name), p => ((string)p.Value[0], (string)p.Value[1], (string)p.Value[2], (int)p.Value[3]));
            v.data = All("Prison.kingvoice." + (russian ? "ru" : "en")); using var r = new BinaryReader(new MemoryStream(v.data));
            if (r.ReadUInt32() != 0x31564E4B) throw new InvalidDataException("Invalid KNV1 file");
            v.rate = r.ReadInt32(); var order = new List<Sound>();
            for (int n = r.ReadInt32(); n > 0; n--) { string name = Encoding.ASCII.GetString(r.ReadBytes(r.ReadByte())); var s = new Sound { Samples = r.ReadInt32(), First = r.ReadSingle(), Second = r.ReadSingle(), Mouths = r.ReadInt32() }; s.Whole = s.Samples / (float)v.rate; v.sounds[name] = s; order.Add(s); }
            int at = (int)r.BaseStream.Position; foreach (var s in order) { s.MouthAt = at; at += s.Mouths * 3; } foreach (var s in order) { s.DataAt = at; at += (s.Samples + 1) / 2; }
            // what he does without words comes with a movement, not with a line: it cannot be asked for beforehand, so it is ready
            foreach (var one in v.sounds) if (one.Key.IndexOf('-') > 0) one.Value.Raw = v.Unpack(one.Value);
            return v;
        }
        internal Sound Of(string name) => sounds.TryGetValue(name, out var s) ? s : null;
        internal Sound Any(string kind) { var of = sounds.Keys.Where(k => k.StartsWith(kind + "-", StringComparison.Ordinal)).ToArray(); return of.Length == 0 ? Of(kind) : sounds[of[UnityEngine.Random.Range(0, of.Length)]]; }
        internal Vector3 Mouth(Sound s, float seconds)
        {
            float k = seconds * 60; int i = (int)k; if (seconds < 0 || i + 1 >= s.Mouths) return Vector3.zero; float t = k - i; int a = s.MouthAt + i * 3;
            float M(int o) => data[a + o] * (1 - t) + data[a + 3 + o] * t; return new Vector3(M(0) / 255, (M(1) - 128) / 127, M(2) / 255);
        }

        static readonly int[] Steps = { 7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97, 107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307, 337, 371, 408, 449, 494, 544, 598, 658, 724, 796, 876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871, 5358, 5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767 };
        static readonly int[] Turns_ = { -1, -1, -1, -1, 2, 4, 6, 8 };
        /// Asked for: a worker unpacks it (160,000 samples are nothing for a frame to wait for). True as soon as it can be played.
        internal bool Ready(Sound s)
        {
            if (s == null || s.Clip || s.Raw != null) return true;
            if (!s.Asked) { s.Asked = true; System.Threading.Tasks.Task.Run(() => s.Raw = Unpack(s)); }
            return false;
        }
        float[] Unpack(Sound s)
        {
            var x = new float[s.Samples]; int p = 0, i = 0;
            for (int n = 0; n < x.Length; n++)
            {
                int c = data[s.DataAt + (n >> 1)] >> ((n & 1) * 4) & 15, st = Steps[i], e = st >> 3; if ((c & 4) != 0) e += st; if ((c & 2) != 0) e += st >> 1; if ((c & 1) != 0) e += st >> 2;
                p = (c & 8) != 0 ? Math.Max(p - e, -32768) : Math.Min(p + e, 32767); i = Math.Min(Math.Max(i + Turns_[c & 7], 0), 88); x[n] = p / 32768f;
            }
            return x;
        }
        /// Ready to be played; kept, there are not many he says in an evening.
        internal AudioClip Clip(Sound s, List<Object> owned)
        {
            if (s.Clip) return s.Clip;
            var x = s.Raw ?? Unpack(s); s.Raw = null;
            s.Clip = AudioClip.Create("Mouse King", x.Length, 1, rate, false); s.Clip.SetData(x, 0); owned.Add(s.Clip); return s.Clip;
        }
    }

    /// Where it comes out: one source in his mouth.
    internal sealed class KingThroat
    {
        readonly AudioSource source; readonly AudioLowPassFilter dull; readonly AudioEchoFilter niche; readonly AudioReverbFilter room;
        readonly KingVoice voice; readonly List<Object> owned;
        KingVoice.Sound now, then; float gap, level = 1, muffled = 22000; int force;
        internal bool Speaks => source && source.isPlaying;
        /// A line, not a snore: for this the work tune makes a little room.
        internal bool Tells { get; private set; }
        internal KingThroat(Transform jaw, KingVoice voice, List<Object> owned)
        {
            this.voice = voice; this.owned = owned; source = new GameObject("King's voice").AddMapSound(); source.transform.SetParent(jaw, false); source.transform.localPosition = new Vector3(0, -.015f, .10f);
            source.playOnAwake = false; source.spatialBlend = 1; source.spread = 14; source.dopplerLevel = 0; source.rolloffMode = AudioRolloffMode.Custom; source.maxDistance = 24;
            // near him it fades as in a room; far off the mine carries it on. Heard in the game (work/voicecheck.py): at 4 m he has to
            // stand clear of the picks, 5 dB above the mine at rest was not enough
            source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, new AnimationCurve(new Keyframe(0, 1), new Keyframe(.06f, 1), new Keyframe(.17f, .86f), new Keyframe(.42f, .42f), new Keyframe(.75f, .15f), new Keyframe(1, 0)));
            dull = source.gameObject.AddComponent<AudioLowPassFilter>(); dull.cutoffFrequency = 22000; dull.lowpassResonanceQ = .8f;
            niche = source.gameObject.AddComponent<AudioEchoFilter>(); niche.delay = 17; niche.decayRatio = .12f; niche.dryMix = 1; niche.wetMix = 0;
            room = source.gameObject.AddComponent<AudioReverbFilter>(); room.reverbPreset = AudioReverbPreset.User; room.dryLevel = 0; room.room = -10000; room.roomHF = -700; room.roomLF = -100; room.decayTime = 1.3f; room.decayHFRatio = .55f; room.reflectionsLevel = -600; room.reflectionsDelay = .012f; room.reverbLevel = -200; room.reverbDelay = .02f; room.diffusion = 100; room.density = 100; room.hfReference = 4200; room.lfReference = 220;
        }
        /// `late`: how long ago it began. What the way here took is not skipped, or every line would lose its first syllable; only who
        /// has just come in falls into the middle of it. `after`: another one that follows it.
        internal bool Say(string what, float late, int force, string after = null)
        {
            // a line that was never recorded in this language is read; he says something to it all the same, in no language at all
            var s = voice.Of(what) ?? voice.Any(what) ?? (what.All(char.IsDigit) ? voice.Any("chuckle") : null); if (s == null || late > s.Whole - .15f) return false;
            Tells = char.IsDigit(what[0]); now = s; then = after == null ? null : voice.Of(after); gap = .15f; this.force = force; source.clip = voice.Clip(s, owned); source.pitch = 1; source.Play(); if (late > .6f) source.time = late; return true;
        }
        internal void Stop() { if (source) source.Stop(); now = then = null; }
        /// `ear` and `mouth` in the world; `facing` where he looks; `own`: a player beside him speaks. -> the way of the mouth.
        internal Vector3 Tick(Vector3 ear, bool hidden, bool outside, bool inCell, float full, bool own, float dt)
        {
            if (now != null && !source.isPlaying)
            {
                if (then != null) { gap -= dt; if (gap <= 0) { now = then; then = null; source.clip = voice.Clip(now, owned); source.Play(); } }
                else now = null;
            }
            var to = ear - source.transform.position; float far = to.magnitude, front = far < .01f ? 1 : Vector3.Dot(source.transform.forward, to / far), back = Mathf.Clamp01(.45f - front) / 1.45f;
            // a whisper is for whoever stands before him, a shout for everybody
            float reach = force == 1 ? Mathf.InverseLerp(4.5f, 1.6f, far) : 1, want = (force == 1 ? .75f * reach : force == 2 ? 1 : .97f) * (1 - .35f * back) * (hidden ? .7f : 1) * (own ? .6f : 1) * (outside ? .8f : 1);
            level = Mathf.MoveTowards(level, want, dt * 3); source.volume = level;
            float open = Mathf.Lerp(22000, 3400, Mathf.Sqrt(back)); if (hidden) open = Mathf.Min(open, 1300); if (full > 0) open = Mathf.Min(open, Mathf.Lerp(22000, 2600, full)); open = Mathf.Min(open, Mathf.Lerp(22000, 7000, Mathf.InverseLerp(4, 14, far)));
            muffled = Mathf.Exp(Mathf.MoveTowards(Mathf.Log(muffled), Mathf.Log(open), dt * 9)); dull.cutoffFrequency = muffled;
            niche.wetMix = inCell && !outside ? .16f : 0;
            // at arm's length his voice, from the coal wall more room than voice
            float echo = outside ? 0 : Mathf.InverseLerp(1.5f, 11, far); room.room = outside ? -10000 : Mathf.Lerp(-3200, -500, Mathf.Sqrt(echo)); room.dryLevel = Mathf.Lerp(0, -700, echo);
            return now != null && source.isPlaying ? voice.Mouth(now, source.timeSamples / (float)source.clip.frequency) : Vector3.zero;
        }
    }
}
