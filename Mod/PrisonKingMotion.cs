using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

namespace StarlightCabaret
{
    // How the Mouse King moves: clips made by hand in Blender (Authoring/prison/king), run by the world's clock, and what the
    // game adds to them. From below upwards: the clip; the change from one clip to the next (the difference of the two poses runs
    // out with its own speed, never a fade); feet that stay where they stand; looks; breath and blinks; the mouth from the sound.
    // Plain sums only, no call into the engine: dpw-033-notes/mouse-king/bench runs this file without the game.
    internal static class Turns
    {
        internal static readonly Quaternion None = new Quaternion(0, 0, 0, 1);
        internal static Quaternion Back(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w);
        internal static Quaternion About(Vector3 axis, float degrees) { double a = degrees * Math.PI / 360; float s = (float)Math.Sin(a); return new Quaternion(axis.x * s, axis.y * s, axis.z * s, (float)Math.Cos(a)); }
        internal static Quaternion Yaw(float degrees) => About(new Vector3(0, 1, 0), degrees);
        internal static Quaternion Whole(Quaternion q) { float n = 1 / (float)Math.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w); return new Quaternion(q.x * n, q.y * n, q.z * n, q.w * n); }
        internal static Quaternion Between(Quaternion a, Quaternion b, float t)
        {
            float d = a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w, s = d < 0 ? -t : t, r = 1 - t;
            return Whole(new Quaternion(a.x * r + b.x * s, a.y * r + b.y * s, a.z * r + b.z * s, a.w * r + b.w * s));
        }
        /// A turn as axis times angle (radians), the short way round, and back.
        internal static Vector3 Log(Quaternion q)
        {
            if (q.w < 0) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            float s = (float)Math.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z), k = s < 1e-6f ? 2 : 2 * (float)Math.Atan2(s, q.w) / s;
            return new Vector3(q.x * k, q.y * k, q.z * k);
        }
        internal static Quaternion Exp(Vector3 v)
        {
            float a = v.magnitude;
            if (a < 1e-7f) return None;
            float s = (float)Math.Sin(a / 2) / a;
            return new Quaternion(v.x * s, v.y * s, v.z * s, (float)Math.Cos(a / 2));
        }
        internal static Quaternion FromTo(Vector3 a, Vector3 b)
        {
            a /= a.magnitude + 1e-9f; b /= b.magnitude + 1e-9f;
            var c = Vector3.Cross(a, b); float w = 1 + Vector3.Dot(a, b);
            return w < 1e-5f ? About(new Vector3(0, 1, 0), 180) : Whole(new Quaternion(c.x, c.y, c.z, w));
        }
        internal static float Ease(float t) { t = t < 0 ? 0 : t > 1 ? 1 : t; return t * t * (3 - 2 * t); }
        internal static float Within(float v, float a, float b) => v < a ? a : v > b ? b : v;
        /// The short way from one heading to another, degrees.
        internal static float Off(float from, float to) { float d = (to - from) % 360; return d > 180 ? d - 360 : d < -180 ? d + 360 : d; }
        /// Runs a difference and its speed out to nothing; half of it is gone after `half` seconds.
        internal static void Fade(ref Vector3 x, ref Vector3 v, float half, float dt)
        {
            float y = 1.3863f / half, e = (float)Math.Exp(-y * dt); var j = v + x * y;
            x = (x + j * dt) * e; v = (v - j * (y * dt)) * e;
        }
        /// Drawn towards a place without overshoot.
        internal static void Pull(ref float x, ref float v, float to, float half, float dt)
        {
            float y = 1.3863f / half, e = (float)Math.Exp(-y * dt), d = x - to, j = v + d * y;
            x = to + (d + j * dt) * e; v = (v - j * y * dt) * e;
        }
    }

    internal sealed class KingClip
    {
        internal string Name;
        internal bool Loop;
        internal float Fps, Step, Throw, LoopA, LoopB, First, Second;
        internal int Frames;
        /// Where he stands after it, seen from where he stood before.
        internal Vector3 End;
        internal Quaternion[][] Turn;
        internal Vector3[][] Place;
        internal byte[] DownL, DownR;
        internal readonly Dictionary<string, float[]> Tracks = new Dictionary<string, float[]>();
        internal readonly List<(float frame, string what, float loud)> Marks = new List<(float, string, float)>();
        /// Of a walk: where the foot's print is, seen from the middle of him (w: its heading), every frame.
        internal Vector4[][] Print;
        internal float Seconds => (Loop ? Frames : Frames - 1) / Fps;

        /// The frame at a moment of an act that lasts `whole` seconds (0: as long as the clip): its middle part runs round until it is time for the end.
        internal float Frame(double seconds, double whole = 0)
        {
            double f = Math.Max(0, seconds) * Fps;
            if (Loop) return (float)(f % Frames);
            if (LoopB > LoopA && whole > 0)
            {
                double tail = Frames - 1 - LoopB, end = whole * Fps - tail, turn = LoopB - LoopA;
                if (end <= LoopA) return (float)Math.Min(f < LoopA && f < end ? f : LoopB + Math.Max(0, f - Math.Max(0, end)), Frames - 1);
                if (f >= end) return (float)Math.Min(LoopB + (f - end), Frames - 1);
                // so many rounds as fit, a little quicker or slower, so that the last one is over just then
                if (f >= LoopA) { double span = end - LoopA, rounds = Math.Max(1, Math.Round(span / turn)); return (float)(LoopA + (f - LoopA) / span * rounds * turn % turn); }
                return (float)f;
            }
            return (float)Math.Min(f, Frames - 1);
        }
        /// A way of speaking, laid over a line: its two accents fall on the line's own, and it is over when the line is.
        internal float Said(double seconds, float a, float b, float whole)
        {
            double f = seconds * Fps; float end = whole * Fps + 8, x = Math.Max(5, a * Fps), y = Math.Max(x + 8, b * Fps); if (end < y + 14) end = y + 14;
            // a gesture may be hurried or drawn out only so far; before it he still stands, after it he stands again
            float lead = Math.Min(x, First * 1.5f), done = Math.Min(end - y, (Frames - 1 - Second) * 1.7f);
            if (f <= x) return (float)Math.Max(0, First * (1 - (x - f) / lead)); if (f <= y) return (float)(First + (Second - First) * (f - x) / (y - x));
            return (float)Math.Min(Frames - 1, Second + (Frames - 1 - Second) * (f - y) / done);
        }
        /// Of a gait: how many steps long a foot stands, and how long after it came down he is over it.
        internal float Stands, Over;
        /// Between two of the 30 samples a second along a curve through their neighbours too: straight pieces show as a fine shiver at 60 frames and more.
        internal void Sample(float frame, Quaternion[] turn, Vector3[] place)
        {
            int b = Math.Min((int)frame, Frames - 1), c = Next(b, 1), a = Next(b, -1), d = Next(c, 1); float t = frame - b, t2 = t * t, t3 = t2 * t;
            float wa = .5f * (-t3 + 2 * t2 - t), wb = .5f * (3 * t3 - 5 * t2 + 2), wc = .5f * (-3 * t3 + 4 * t2 + t), wd = .5f * (t3 - t2);
            for (int i = 0; i < turn.Length; i++)
            {
                var q = Turn[i];
                if (q.Length == 1) turn[i] = q[0];
                else
                {
                    // all four on the side of the second, or the sum would go the long way round
                    Quaternion qa = q[a], qb = q[b], qc = q[c], qd = q[d]; float sa = Same(qa, qb) * wa, sc = Same(qc, qb) * wc, sd = Same(qd, qb) * wd;
                    turn[i] = Turns.Whole(new Quaternion(qa.x * sa + qb.x * wb + qc.x * sc + qd.x * sd, qa.y * sa + qb.y * wb + qc.y * sc + qd.y * sd, qa.z * sa + qb.z * wb + qc.z * sc + qd.z * sd, qa.w * sa + qb.w * wb + qc.w * sc + qd.w * sd));
                }
                var p = Place[i]; place[i] = p.Length == 1 ? p[0] : p[a] * wa + p[b] * wb + p[c] * wc + p[d] * wd;
            }
        }
        static float Same(Quaternion a, Quaternion b) => a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w < 0 ? -1 : 1;
        int Next(int i, int by) { i += by; return Loop ? (i + Frames) % Frames : i < 0 ? 0 : i >= Frames ? Frames - 1 : i; }
        internal float Track(string name, float frame, float otherwise)
        {
            if (!Tracks.TryGetValue(name, out var v)) return otherwise;
            int a = Math.Min((int)frame, Frames - 1), b = a + 1 < Frames ? a + 1 : Loop ? 0 : a; float t = frame - a; return v[a] * (1 - t) + v[b] * t;
        }
    }

    /// The joints and all clips, as Authoring/prison/king/export.py writes them.
    internal sealed class KingMoves
    {
        internal string[] Names;
        internal int[] Up;
        internal Vector3[] At;
        internal Vector3[] Gaze = new Vector3[2], LidAxis = new Vector3[2];
        /// The last joints are the things he may hold: each hangs on nothing and is folded away while no clip shows it.
        internal int Things;
        internal readonly Dictionary<string, KingClip> Clips = new Dictionary<string, KingClip>();
        internal int this[string joint] => Array.IndexOf(Names, joint);

        internal static string Name(BinaryReader r) => Encoding.ASCII.GetString(r.ReadBytes(r.ReadByte()));
        static Vector3 V(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        /// The joints stand in the skin's file, between the pictures and the points.
        internal static KingMoves Joints(BinaryReader r, int joints)
        {
            var m = new KingMoves { Names = new string[joints], Up = new int[joints], At = new Vector3[joints] };
            for (int i = 0; i < joints; i++) { m.Names[i] = Name(r); m.Up[i] = r.ReadInt32(); m.At[i] = V(r); }
            m.Things = r.ReadInt32();
            for (int s = 0; s < 2; s++) { m.Gaze[s] = V(r); m.LidAxis[s] = V(r); }
            return m;
        }
        internal void Read(Stream file)
        {
            using var head = new BinaryReader(file, Encoding.ASCII, true);
            if (head.ReadUInt32() != 0x314D4E4B) throw new InvalidDataException("Invalid KNM1 file");
            head.ReadInt32();
            using var r = new BinaryReader(new BufferedStream(new DeflateStream(file, CompressionMode.Decompress, true), 65536));
            for (int n = r.ReadInt32(); n > 0; n--)
            {
                var c = new KingClip { Name = Name(r), Loop = r.ReadBoolean(), Fps = r.ReadSingle(), Frames = r.ReadInt32(), Step = r.ReadSingle() };
                c.Throw = r.ReadSingle(); c.LoopA = r.ReadSingle(); c.LoopB = r.ReadSingle(); c.First = r.ReadSingle(); c.Second = r.ReadSingle(); c.End = V(r); c.DownL = r.ReadBytes((c.Frames + 7) / 8); c.DownR = r.ReadBytes((c.Frames + 7) / 8);
                for (int k = r.ReadInt32(); k > 0; k--) { float f = r.ReadSingle(), loud = r.ReadSingle(); c.Marks.Add((f, Name(r), loud)); }
                c.Turn = new Quaternion[Names.Length][]; c.Place = new Vector3[Names.Length][];
                for (int i = 0; i < Names.Length; i++)
                {
                    byte kind = r.ReadByte(); var q = c.Turn[i] = new Quaternion[(kind & 1) != 0 ? c.Frames : 1]; var p = c.Place[i] = new Vector3[(kind & 2) != 0 ? c.Frames : 1];
                    for (int f = 0; f < q.Length; f++) { float x = r.ReadInt16() / 32767f, y = r.ReadInt16() / 32767f, z = r.ReadInt16() / 32767f; q[f] = Turns.Whole(new Quaternion(x, y, z, (kind & 4) != 0 ? r.ReadInt16() / 32767f : (float)Math.Sqrt(Math.Max(0, 1 - x * x - y * y - z * z)))); }
                    float unit = (kind & 8) != 0 ? 5e-5f : 2.5e-5f; for (int f = 0; f < p.Length; f++) p[f] = new Vector3(r.ReadInt16() * unit, r.ReadInt16() * unit, r.ReadInt16() * unit);
                }
                for (int k = r.ReadByte(); k > 0; k--) { string name = Name(r); var b = r.ReadBytes(c.Frames); var v = c.Tracks[name] = new float[c.Frames]; for (int f = 0; f < v.Length; f++) v[f] = b[f] / 255f; }
                if (r.ReadBoolean())
                {
                    c.Print = new[] { new Vector4[c.Frames], new Vector4[c.Frames] };
                    for (int s = 0; s < 2; s++) for (int f = 0; f < c.Frames; f++) { var p = V(r); c.Print[s][f] = new Vector4(p.x, p.y, p.z, r.ReadSingle() * 57.29578f); }
                }
                if (c.Print != null) { int down = 0; while (down < c.Frames && (c.DownL[down / 8] >> down % 8 & 1) != 0) down++; c.Stands = (down - 1) / (c.Frames * .5f); c.Over = c.Print[0][0].z / c.Step; }
                Clips[c.Name] = c;
            }
        }
    }

    /// A way on foot from one place to another, the same for everybody: how his middle goes, and every print of his feet.
    internal sealed class KingWalk
    {
        internal readonly Vector3 A, B;
        internal readonly float YawA, YawB, StepTime;
        internal readonly KingClip Gait;
        internal readonly int Steps;
        readonly int turnA, turnB, walk, odd;
        readonly float along0, along1, stride, pull;
        readonly Vector3 dirA, dirB;
        readonly float[] length = new float[65];
        const float Lateral = .054f, Stands = .069f;
        internal double Seconds => Steps * (double)StepTime;

        internal KingWalk(KingClip gait, Vector3 a, float yawA, Vector3 b, float yawB)
        {
            Gait = gait; float step = gait.Step; A = a; B = b; YawA = yawA; YawB = yawB; StepTime = gait.Frames * .5f / gait.Fps;
            var d = b - a; float straight = (float)Math.Atan2(d.x, d.z) * 57.29578f, far = (float)Math.Sqrt(d.x * d.x + d.z * d.z);
            // He leaves and arrives in a bow; what is too much of a turn for that is done on the spot, before and after.
            float o0 = Turns.Off(straight, yawA), o1 = Turns.Off(straight, yawB); bool goes = far > .05f;
            along0 = goes ? straight + Turns.Within(o0, -48, 48) : yawA; along1 = goes ? straight + Turns.Within(o1, -48, 48) : yawB;
            if (!goes) along1 = along0;
            turnA = (int)Math.Ceiling(Math.Abs(Turns.Off(yawA, along0)) / 38 - .05f); turnB = (int)Math.Ceiling(Math.Abs(Turns.Off(goes ? along1 : along0, yawB)) / 38 - .05f);
            dirA = Turns.Yaw(along0) * new Vector3(0, 0, 1); dirB = Turns.Yaw(along1) * new Vector3(0, 0, 1); pull = far * .42f;
            var last = Bow(0); for (int i = 1; i < length.Length; i++) { var p = Bow(i / 64f); length[i] = length[i - 1] + (p - last).magnitude; last = p; }
            walk = goes ? Math.Max(2, (int)Math.Round(length[64] / step + .9f)) : 0; stride = goes ? length[64] / (walk - .9f) : 0;
            Steps = turnA + walk + turnB;
            // The foot on the side he turns to goes first.
            float first = turnA > 0 ? Turns.Off(yawA, along0) : goes ? Turns.Off(along0, straight) : Turns.Off(yawA, yawB); odd = first < 0 ? 1 : 0;
        }
        Vector3 Bow(float t)
        {
            float r = 1 - t; return A * (r * r * r) + (A + dirA * pull) * (3 * r * r * t) + (B - dirB * pull) * (3 * r * t * t) + B * (t * t * t);
        }
        Vector3 Heading(float t)
        {
            float r = 1 - t; return dirA * (pull * 3 * r * r) + (B - dirB * pull - A - dirA * pull) * (6 * r * t) + dirB * (pull * 3 * t * t);
        }
        /// His middle, `u` steps after he set out.
        internal void Middle(float u, out Vector3 at, out float yaw)
        {
            u = Turns.Within(u, 0, Steps);
            if (u <= turnA && turnA > 0) { at = A; yaw = YawA + Turns.Off(YawA, along0) * Turns.Ease(u / turnA); return; }
            u -= turnA;
            if (u >= walk) { at = B; yaw = turnB == 0 ? YawB : along1 + Turns.Off(along1, YawB) * Turns.Ease((u - walk) / turnB); if (walk == 0 && turnB == 0) yaw = YawA + Turns.Off(YawA, YawB) * Turns.Ease(u); return; }
            // gathers way over the first .8 of a step, loses it over the last one
            float s = u < .8f ? u * u / 1.6f : u - .4f; if (u > walk - 1) { float e = u - (walk - 1); s -= e * e / 2; }
            s = Turns.Within(s * stride, 0, length[64]);
            int i = 1; while (i < 64 && length[i] < s) i++;
            float t = (i - 1 + (s - length[i - 1]) / Math.Max(1e-6f, length[i] - length[i - 1])) / 64; at = Bow(t); var h = Heading(t); yaw = (float)Math.Atan2(h.x, h.z) * 57.29578f;
        }
        /// The clip's frame that belongs to it (a round of `frames` is two steps).
        internal float Frame(float u, int frames) => (u + odd) * frames / 2 % frames;
        /// How the print of a foot goes: s 0 is his left. `lift` 0..1 on its way; -1 while it stands.
        internal void Foot(int s, float u, out Vector3 at, out float yaw, out float lift, out float landed)
        {
            // the left one lands at 2m - odd, the right one at 2m + 1 - odd
            float o = s - odd; int m = (int)Math.Floor((u - o) / 2); float last = m * 2 + o, next = last + 2; landed = last; Print(s, last, out at, out yaw); lift = -1;
            float swing = 2 - Gait.Stands; if (next > Steps + .01f || u < next - swing) return;
            lift = (u - (next - swing)) / swing; Print(s, next, out var to, out float y); at += (to - at) * Shift(lift); yaw += Turns.Off(yaw, y) * Turns.Ease(lift);
        }
        static float Shift(float t) => Turns.Ease(t * .94f + .06f * t * t);
        void Print(int s, float land, out Vector3 at, out float yaw)
        {
            float u = land <= 0 ? 0 : land >= Steps - 1.01f ? Steps : land + Gait.Over; bool stands = land <= 0 || land >= Steps - 1.01f;
            Middle(u, out at, out yaw); at += Turns.Yaw(yaw) * new Vector3((s == 0 ? -1 : 1) * (stands ? Stands : Lateral), 0, 0);
        }
    }

    /// What he does: a clip at a place, or a way on foot. `From` in seconds of the world's clock.
    internal sealed class KingAct
    {
        internal string Clip;
        internal double From;
        internal Vector3 At;
        internal float Yaw;
        internal KingWalk Walk;
        /// Goes over without softness: it has to be on the beat.
        internal bool Sharp;
        /// How long it lasts, seconds (0: as long as its clip); from which frame on (what comes before is left out); one that stays after it.
        internal double Lasts; internal float Skip;
        /// Of a line: when its two accents fall and how long it is. `Sits`: only the upper half of him does it, he stays on his bench.
        internal float First, Second, Whole; internal bool Sits;
        /// A note of the tune: how far into it, 0..1 (instead of the clock).
        internal Func<double, float> Beat;
    }

    internal sealed class KingMotion
    {
        internal readonly KingMoves M;
        /// The outcome, for the joints of the skin.
        internal readonly Quaternion[] Turn;
        internal readonly Vector3[] Place;
        internal Vector3 Root;
        internal float Yaw;
        /// How far each eye has gone from where the paint has it at rest, degrees.
        internal readonly float[] Strayed = new float[2];
        internal Action<string, float> Heard = (_, __) => { };
        /// The sound's own way of the mouth: open, wide, teeth.
        internal Vector3 Mouth;
        /// What his right paw shows: 0 stone, 1 scissors, 2 paper, -1 whatever the clip has.
        internal int Shown = -1; float showing; int showed; int[] show;

        readonly int n, hips, belly, waist, chest, neck, head, jaw, tongue, snout, crown;
        readonly int[] eye, lidU, lidD, corner, cheek, earA, earB, clav, thigh, shin, foot, toes;
        // the pose without what is laid over it: this frame, and the two before it
        readonly Quaternion[] raw, soft, before; readonly Vector3[] rawAt, softAt, beforeAt;
        readonly Vector3[] off, speed, offAt, speedAt; readonly float[] half;
        readonly Quaternion[] low; readonly Vector3[] lowAt; readonly bool[] lower;
        internal readonly bool[] Shows;
        readonly Foot[] feet = { new Foot(), new Foot() };
        readonly Vector3[] ends = new Vector3[2]; readonly Quaternion[] endTurns = new Quaternion[2];
        Vector3 hipsAt, hipsOff, hipsSpeed, hipsBefore, hipsTurnOff, hipsTurnSpeed; Quaternion hipsTurn, hipsTurnBefore;
        KingAct act; double last; bool begun; float marked;
        sealed class Foot { internal Vector3 At, Off, Speed, Before, TurnOff, TurnSpeed; internal Quaternion Turn = Turns.None, TurnBefore = Turns.None; }

        internal KingMotion(KingMoves m)
        {
            M = m; n = m.Names.Length; Turn = new Quaternion[n]; Place = new Vector3[n]; raw = new Quaternion[n]; soft = new Quaternion[n]; before = new Quaternion[n]; rawAt = new Vector3[n]; softAt = new Vector3[n]; beforeAt = new Vector3[n];
            off = new Vector3[n]; speed = new Vector3[n]; offAt = new Vector3[n]; speedAt = new Vector3[n]; half = new float[n]; low = new Quaternion[n]; lowAt = new Vector3[n]; lower = new bool[n]; Shows = new bool[n];
            hips = m["hips"]; belly = m["belly"]; waist = m["waist"]; chest = m["chest"]; neck = m["neck"]; head = m["head"]; jaw = m["jaw"]; tongue = m["tongue"]; snout = m["snout"]; crown = m["crown"];
            int[] P(string s) => new[] { m[s + "L"], m[s + "R"] };
            eye = P("eye"); lidU = P("lidU"); lidD = P("lidD"); corner = P("corner"); cheek = P("cheek"); earA = P("earA"); earB = P("earB"); clav = P("clav"); thigh = P("thigh"); shin = P("shin"); foot = P("foot"); toes = P("toes");
            for (int i = 0; i < n; i++)
            {
                string s = m.Names[i]; lower[i] = s == "hips" || s == "belly" || s.StartsWith("thigh") || s.StartsWith("shin") || s.StartsWith("foot") || s.StartsWith("toes") || s.StartsWith("tail"); Shows[i] = i < n - m.Things;
                // the trunk turns slowly, eyes and lids at once, the tail comes last
                half[i] = i >= n - m.Things ? .02f : s.StartsWith("eye") || s.StartsWith("lid") ? .035f : s.StartsWith("tail") ? .16f + .012f * (s[4] - '1') : s.StartsWith("ear") ? .07f : s.StartsWith("fing") || s.StartsWith("thumb") || s.StartsWith("hand") ? .075f : s.StartsWith("arm") || s.StartsWith("fore") || s.StartsWith("clav") ? .095f : s == "head" || s == "neck" ? .085f : .10f;
            }
        }

        // ---- the pose the clip has, at a moment
        void Raw(KingAct a, double now, out Vector3 root, out float yaw, out float look, out float frame, out KingClip clip)
        {
            double t = now - a.From; root = a.At; yaw = a.Yaw;
            if (a.Walk != null && t < a.Walk.Seconds)
            {
                clip = a.Walk.Gait; float u = (float)(t / a.Walk.StepTime); u = Math.Max(0, u); frame = a.Walk.Frame(u, clip.Frames); a.Walk.Middle(u, out root, out yaw); clip.Sample(frame, raw, rawAt); Legs(clip, a.Walk, u, frame, root, yaw);
            }
            else
            {
                clip = M.Clips[a.Clip]; if (a.Walk != null) { t -= a.Walk.Seconds; root = a.Walk.B; yaw = a.Walk.YawB; }
                bool says = a.Whole > 0; double over = says ? a.Whole + .3 : a.Lasts > 0 ? a.Lasts - (a.Walk?.Seconds ?? 0) : clip.Seconds - a.Skip / clip.Fps;
                if (!clip.Loop && t > over) { root += Turns.Yaw(yaw) * clip.End; t -= over; clip = M.Clips[clip.Name == "sit" || a.Sits ? "seat" : "stand"]; frame = clip.Frame(t); }
                else frame = a.Beat != null ? a.Beat(now) * clip.Frames % clip.Frames : says ? clip.Said(t, a.First, a.Second, a.Whole) : clip.Frame(t + a.Skip / clip.Fps, a.Lasts > 0 ? over + a.Skip / clip.Fps : 0);
                clip.Sample(frame, raw, rawAt); var r = Turns.Yaw(yaw);
                if (a.Sits && clip.Name != "seat") { var seat = M.Clips["seat"]; seat.Sample(seat.Frame(now), low, lowAt); for (int i = 0; i < n; i++) if (lower[i]) { raw[i] = low[i]; rawAt[i] = lowAt[i]; } }
                for (int s = 0; s < 2; s++) { Ankle(s, raw, rawAt, out var p, out var q); ends[s] = root + r * p; endTurns[s] = r * q; }
            }
            look = clip.Track("look", frame, 1);
        }
        /// An ankle as the clip has it, seen from the middle of him.
        void Ankle(int s, Quaternion[] q, Vector3[] p, out Vector3 at, out Quaternion turn)
        {
            at = M.At[hips] + p[hips]; turn = q[hips]; int up = hips;
            foreach (int i in s == 0 ? chainL ??= new[] { thigh[0], shin[0], foot[0] } : chainR ??= new[] { thigh[1], shin[1], foot[1] }) { at += turn * (M.At[i] - M.At[up] + p[i]); turn = turn * q[i]; up = i; }
        }
        int[] chainL, chainR;
        void Legs(KingClip clip, KingWalk walk, float u, float frame, Vector3 root, float yaw)
        {
            for (int s = 0; s < 2; s++)
            {
                Ankle(s, raw, rawAt, out var p, out var q); int a = (int)frame % clip.Frames, b = (a + 1) % clip.Frames; float t = frame - (int)frame; var pa = clip.Print[s][a]; var pb = clip.Print[s][b];
                // (the seam of the round lies in the middle of nothing for heights and headings; only the way back jumps, and that is not used)
                float back = Math.Abs(pb.z - pa.z) > .06f ? pa.z : pa.z + (pb.z - pa.z) * t; var print = new Vector3(pa.x + (pb.x - pa.x) * t, pa.y + (pb.y - pa.y) * t, back); float toe = pa.w + (pb.w - pa.w) * t; var r = Turns.Yaw(-toe);
                walk.Foot(s, u, out var at, out float to, out float lift, out float landed); float still = lift < 0 && landed >= walk.Steps - 1.01f ? Turns.Ease((u - landed - .15f) / .6f) : 0; var g = Turns.Yaw(to + toe * .6f * (1 - still));
                var over = r * (p - new Vector3(print.x, 0, print.z)); if (lift < 0) over.y -= print.y; over += (new Vector3(0, M.At[foot[s]].y, M.At[foot[s]].z) - over) * still; ends[s] = at + g * over; endTurns[s] = g * Turns.Between(r * q, Turns.None, still);
            }
        }

        // ---- a frame
        internal void Tick(KingAct now, double time, float dt, Vector3? toward)
        {
            dt = Turns.Within(dt, .0005f, .1f);
            bool change = begun && !ReferenceEquals(now, act), jump = !begun || time < last - .5 || time > last + 2; act = now;
            Raw(now, time - dt, out _, out _, out _, out _, out var clipBefore); var wasTurn = change && !jump ? (Quaternion[])raw.Clone() : null; var wasAt = change && !jump ? (Vector3[])rawAt.Clone() : null;
            Vector3 hb = default, eb0 = ends[0], eb1 = ends[1]; Quaternion hq = Turns.None, eq0 = endTurns[0], eq1 = endTurns[1];
            { Raw(now, time - dt, out var r0, out float y0, out _, out _, out _); var q0 = Turns.Yaw(y0); hb = r0 + q0 * (M.At[hips] + rawAt[hips]); hq = q0 * raw[hips]; }
            Raw(now, time, out var root, out float yaw, out float look, out float frame, out var clip); for (int i = n - M.Things; i < n; i++) { bool on = clip.Track(M.Names[i], (int)frame, 0) > .5f; if (on != Shows[i]) { Shows[i] = on; off[i] = speed[i] = offAt[i] = speedAt[i] = default; soft[i] = raw[i]; softAt[i] = rawAt[i]; before[i] = raw[i]; beforeAt[i] = rawAt[i]; } } var rr = Turns.Yaw(yaw); hipsAt = root + rr * (M.At[hips] + rawAt[hips]); hipsTurn = rr * raw[hips];
            // within one act the clip can change too (a walk that ends, a rise that is over)
            // (or leave out its middle, or run round where the tail has not come round yet)
            bool inner = begun && !jump && !change && (clipBefore != clip || !clip.Loop && Math.Abs(frame - frameShown) > dt * clip.Fps * 2 + 1.5f); frameShown = frame; if (inner) { wasTurn = null; }
            if (jump) { for (int i = 0; i < n; i++) { off[i] = speed[i] = offAt[i] = speedAt[i] = default; soft[i] = raw[i]; softAt[i] = rawAt[i]; } hipsOff = hipsSpeed = hipsTurnOff = hipsTurnSpeed = default; foreach (var f in feet) f.Off = f.Speed = f.TurnOff = f.TurnSpeed = default; }
            else if (change || inner)
            {
                // what he shows and how it moves, against what the new clip shows and how that moves
                for (int i = 0; i < n; i++)
                {
                    var from = Turns.Log(soft[i] * Turns.Back(change ? wasTurn[i] : raw[i])); var moving = Turns.Log(soft[i] * Turns.Back(before[i])) / prev; var there = change ? Turns.Log(raw[i] * Turns.Back(wasTurn[i])) / dt : default;
                    off[i] = from; speed[i] = Cap(moving - there, 9); offAt[i] = softAt[i] - (change ? wasAt[i] : rawAt[i]); speedAt[i] = Cap((softAt[i] - beforeAt[i]) / prev - (change ? (rawAt[i] - wasAt[i]) / dt : default), 1);
                }
                hipsOff = hipsShown - (change ? hb : hipsAt); hipsSpeed = Cap((hipsShown - hipsBefore) / prev - (change ? (hipsAt - hb) / dt : default), 1.2f); hipsTurnOff = Turns.Log(hipsTurnShown * Turns.Back(change ? hq : hipsTurn)); hipsTurnSpeed = Cap(Turns.Log(hipsTurnShown * Turns.Back(hipsTurnBefore)) / prev - (change ? Turns.Log(hipsTurn * Turns.Back(hq)) / dt : default), 7);
                for (int s = 0; s < 2; s++)
                {
                    var f = feet[s]; f.Off = f.At - (change ? s == 0 ? eb0 : eb1 : ends[s]); f.Speed = Cap((f.At - f.Before) / prev - (change ? (ends[s] - (s == 0 ? eb0 : eb1)) / dt : default), 1.2f); f.TurnOff = Turns.Log(f.Turn * Turns.Back(change ? s == 0 ? eq0 : eq1 : endTurns[s])); f.TurnSpeed = Cap(Turns.Log(f.Turn * Turns.Back(f.TurnBefore)) / prev - (change ? Turns.Log(endTurns[s] * Turns.Back(s == 0 ? eq0 : eq1)) / dt : default), 9);
                }
            }
            float quick = now.Sharp ? .35f : 1;
            for (int i = 0; i < n; i++)
            {
                before[i] = soft[i]; beforeAt[i] = softAt[i]; Turns.Fade(ref off[i], ref speed[i], half[i] * quick, dt); Turns.Fade(ref offAt[i], ref speedAt[i], half[i] * quick, dt); soft[i] = Turns.Exp(off[i]) * raw[i]; softAt[i] = rawAt[i] + offAt[i]; Turn[i] = soft[i]; Place[i] = softAt[i];
            }
            hipsBefore = hipsShown; hipsTurnBefore = hipsTurnShown; Turns.Fade(ref hipsOff, ref hipsSpeed, .10f * quick, dt); Turns.Fade(ref hipsTurnOff, ref hipsTurnSpeed, .10f * quick, dt); hipsShown = hipsAt + hipsOff; hipsTurnShown = Turns.Exp(hipsTurnOff) * hipsTurn;
            for (int s = 0; s < 2; s++) { var f = feet[s]; f.Before = f.At; f.TurnBefore = f.Turn; Turns.Fade(ref f.Off, ref f.Speed, .065f * quick, dt); Turns.Fade(ref f.TurnOff, ref f.TurnSpeed, .065f * quick, dt); f.At = ends[s] + f.Off; f.Turn = Turns.Exp(f.TurnOff) * endTurns[s]; }
            if (jump) { hipsShown = hipsBefore = hipsAt; hipsTurnShown = hipsTurnBefore = hipsTurn; for (int s = 0; s < 2; s++) { feet[s].Before = feet[s].At = ends[s]; feet[s].TurnBefore = feet[s].Turn = endTurns[s]; } for (int i = 0; i < n; i++) { before[i] = soft[i]; beforeAt[i] = softAt[i]; } }
            prev = dt; Root = root; Yaw = yaw;
            // the hips are kept in the room, the skin wants them from the root
            var ir = Turns.Yaw(-yaw); Turn[hips] = ir * hipsTurnShown; Place[hips] = ir * (hipsShown - root) - M.At[hips];
            Live(time, dt, toward, look, clip);
            for (int s = 0; s < 2; s++) { var f = feet[s]; Leg(s, ir * (f.At + new Vector3(0, Sunk(s, f.At.y - root.y, f.Turn), 0) - root), ir * f.Turn); }
            Sounds(clip, frame, jump || change || inner); last = time; begun = true;
        }
        float frameShown; Vector3 hipsShown; Quaternion hipsTurnShown = Turns.None; float prev = .016f;
        static Vector3 Cap(Vector3 v, float most) { float m = v.magnitude; return m > most ? v * (most / m) : v; }

        void Sounds(KingClip clip, float frame, bool fresh)
        {
            if (!fresh) foreach (var (f, what, loud) in clip.Marks) if (frame >= marked ? f > marked && f <= frame : f > marked || f <= frame) Heard(what, loud);
            marked = frame;
        }

        /// How far heel, ball or tip of the toes would be below the floor: nobody's foot goes through it, whatever runs into whatever.
        float Sunk(int s, float high, Quaternion turn)
        {
            var knuckle = M.At[toes[s]] - M.At[foot[s]] + Place[toes[s]]; float sole = -M.At[foot[s]].y, low = Math.Min((turn * new Vector3(0, sole, -.034f)).y, (turn * new Vector3(0, sole, knuckle.z)).y);
            return Math.Max(0, -(high + Math.Min(low, (turn * (knuckle + Turn[toes[s]] * new Vector3(0, -M.At[toes[s]].y, .036f))).y)));
        }

        // ---- feet that stay: thigh and shin are turned so that the ankle is where it has to be; a little longer if it is too far
        void Leg(int s, Vector3 at, Quaternion turn)
        {
            int a = thigh[s], b = shin[s], c = foot[s]; var top = Place[hips] + M.At[hips] + Turn[hips] * (M.At[a] - M.At[hips] + Place[a]); var qa = Turn[hips] * Turn[a]; Vector3 oa = M.At[b] - M.At[a] + Place[b], ob = M.At[c] - M.At[b] + Place[c];
            float la = oa.magnitude, lb = ob.magnitude, far = (at - top).magnitude, reach = (la + lb) * .998f; if (far > reach) { float k = far / reach; oa *= k; ob *= k; la *= k; lb *= k; Place[b] = oa - (M.At[b] - M.At[a]); Place[c] = ob - (M.At[c] - M.At[b]); }
            Vector3 u = qa * oa, w = qa * (Turn[b] * ob), axis = Vector3.Cross(u, w); if (axis.magnitude < 1e-7f) axis = Turn[hips] * new Vector3(1, 0, 0); axis /= axis.magnitude;
            float is0 = (float)Math.Acos(Turns.Within(Vector3.Dot(u, w) / (la * lb), -1, 1)), want = (float)Math.Acos(Turns.Within((far * far - la * la - lb * lb) / (2 * la * lb), -1, 1)); var bend = Turns.About(axis, (want - is0) * 57.29578f); w = bend * w; var swing = Turns.FromTo(u + w, at - top);
            var na = swing * qa; var nb = swing * bend * (qa * Turn[b]); Turn[a] = Turns.Back(Turn[hips]) * na; Turn[b] = Turns.Back(na) * nb; Turn[c] = Turns.Back(nb) * turn;
        }

        // ---- what is his own in every game: looks, blinks, breath, ears, the mouth
        float seesYaw, seesPitch, seesYawV, seesPitchV, chestYaw, chestYawV, eyeYaw, eyePitch, eyeYawV, eyePitchV, wide, blinkAt = 1, blink = -1, dartAt, dartYaw, dartPitch, twitchAt = 3, twitch = -1, breath; int twitcher; Vector3 headWas, headSpeed; readonly Vector2[] flop = new Vector2[2], flopSpeed = new Vector2[2]; double clock; bool followed;
        readonly System.Random dice = new System.Random();
        float Any(float a, float b) => a + (float)dice.NextDouble() * (b - a);
        void Live(double time, float dt, Vector3? toward, float look, KingClip clip)
        {
            clock += dt; float t = (float)clock; Vector3 up = new Vector3(0, 1, 0), right = new Vector3(1, 0, 0);
            // where they are, seen from his head as his body stands
            Vector3 h = Place[hips] + M.At[hips]; var q = Turn[hips]; int was = hips; foreach (int i in new[] { waist, chest, neck, head }) { h += q * (M.At[i] - M.At[was] + Place[i]); q = q * Turn[i]; was = i; }
            float yaw = 0, pitch = 0; bool sees = false;
            if (toward is Vector3 w)
            {
                var d = Turns.Yaw(-Yaw) * (w - Root) - h - new Vector3(0, .09f, .05f); yaw = (float)Math.Atan2(d.x, d.z) * 57.29578f; pitch = (float)Math.Atan2(d.y, Math.Sqrt(d.x * d.x + d.z * d.z)) * 57.29578f; sees = Math.Abs(yaw) < 115;
                if (!sees) yaw = pitch = 0;
            }
            if (sees != followed) { followed = sees; if (blink < 0) blink = 0; }
            // his looks wander a little even when he looks at somebody
            if (t > dartAt) { dartAt = t + Any(.7f, 2.6f); bool away = dice.Next(5) == 0; dartYaw = away ? Any(-14, 14) : Any(-2.5f, 2.5f); dartPitch = away ? Any(-7, 5) : Any(-1.5f, 1.5f); if (away) dartAt = t + Any(.35f, .8f); }
            float goYaw = Turns.Within(yaw * .82f, -58, 58) * look, goPitch = Turns.Within(pitch * .62f, -24, 20) * look;
            Turns.Pull(ref seesYaw, ref seesYawV, goYaw, .15f, dt); Turns.Pull(ref seesPitch, ref seesPitchV, goPitch, .17f, dt); Turns.Pull(ref chestYaw, ref chestYawV, Turns.Within(yaw * .22f, -16, 16) * look, .34f, dt);
            Turns.Pull(ref eyeYaw, ref eyeYawV, Turns.Within(yaw * look - seesYaw + dartYaw * look, -27, 27), .022f, dt); Turns.Pull(ref eyePitch, ref eyePitchV, Turns.Within(pitch * look - seesPitch + dartPitch * look, -17, 14), .022f, dt);
            Turn[chest] = Turns.Yaw(chestYaw) * Turn[chest]; float rest = seesYaw - chestYaw; Turn[neck] = Turns.Yaw(rest * .3f) * Turns.About(right, -seesPitch * .3f) * Turn[neck]; Turn[head] = Turns.Yaw(rest * .7f) * Turns.About(right, -seesPitch * .7f) * Turn[head];
            for (int s = 0; s < 2; s++) { Turn[eye[s]] = Turns.Yaw(eyeYaw) * Turns.About(right, -eyePitch) * Turn[eye[s]]; Strayed[s] = Turns.Log(Turn[eye[s]]).magnitude * 57.29578f; }
            // lids go with the eyes; blinks come by themselves, sometimes two
            if (blink < 0 && t > blinkAt) blink = 0; if (clip.Name == "nap" || clip.Name == "doze") blink = -1;
            float shut = 0; if (blink >= 0) { blink += dt; shut = blink < .07f ? Turns.Ease(blink / .07f) : blink < .10f ? 1 : 1 - Turns.Ease((blink - .10f) / .14f); if (blink > .25f) { blink = -1; blinkAt = t + (dice.Next(6) == 0 ? .12f : Any(1.8f, 5.5f)); } }
            for (int s = 0; s < 2; s++)
            {
                var axis = M.LidAxis[s]; float upper = Angle(Turn[lidU[s]], axis) - eyePitch * .55f, lower = Angle(Turn[lidD[s]], axis) - eyePitch * .25f; upper += (45 - upper) * shut * (upper < 45 ? 1 : 0); lower += (-9 - lower) * shut * (lower > -9 ? 1 : 0); Turn[lidU[s]] = Turns.About(axis, upper); Turn[lidD[s]] = Turns.About(axis, lower);
            }
            // breath: chest and shoulders up, belly out, slower when he sits
            breath += dt * (clip.Name == "seat" ? 1.65f : clip.Name == "walk" ? 2.6f : 1.95f); float b = (float)Math.Sin(breath + .35f * Math.Sin(breath)), calm = clip.Name == "stand" || clip.Name == "seat" ? 1 : clip.Name == "nap" ? 0 : .55f;
            Turn[chest] = Turns.About(right, -1.5f * b * calm) * Turn[chest]; Turn[head] = Turns.About(right, 1.1f * b * calm) * Turn[head]; Place[belly] += new Vector3(0, .0006f, .0021f) * (b * calm); for (int s = 0; s < 2; s++) Turn[clav[s]] = Turns.About(new Vector3(0, 0, 1), (s == 0 ? -1.6f : 1.6f) * b * calm) * Turn[clav[s]];
            // ears: swing after the head; now and then one twitches
            var place = Root + Turns.Yaw(Yaw) * h; var v = (place - headWas) / dt; if (!begun || (place - headWas).magnitude > .3f) { v = default; headSpeed = default; } var pushed = Turns.Yaw(-Yaw) * ((v - headSpeed) / Math.Max(dt, .008f)); headWas = place; headSpeed = v; pushed = Cap(pushed, 14);
            if (t > twitchAt && twitch < 0) { twitch = 0; twitcher = dice.Next(2); twitchAt = t + Any(4, 11); } float flick = 0; if (twitch >= 0) { twitch += dt; flick = (float)(Math.Sin(twitch * 34) * Math.Exp(-twitch * 9)) * 13; if (twitch > .5f) twitch = -1; }
            for (int s = 0; s < 2; s++)
            {
                for (float left = dt; left > 0; left -= .008f) { float e = Math.Min(left, .008f); flopSpeed[s] += (new Vector2(-pushed.y * 95, pushed.z * 70) - flop[s] * 420 - flopSpeed[s] * 17) * e; flop[s] += flopSpeed[s] * e; }
                float k = s == 0 ? 1 : -1, y = Turns.Within(flop[s].x, -12, 12), z = Turns.Within(flop[s].y, -10, 10), f = twitcher == s ? flick : 0; var drop = Turns.About(new Vector3(0, 0, 1), -k * y * .5f) * Turns.Yaw(-k * (z * .5f + f * .5f)); Turn[earA[s]] = drop * Turn[earA[s]]; Turn[earB[s]] = Turns.About(new Vector3(0, 0, 1), -k * y) * Turns.Yaw(-k * (z + f)) * Turn[earB[s]];
            }
            // stone, scissors, paper: two fingers and a thumb are enough for that
            show ??= new[] { M["fingAR"], M["fingBR"], M["fingCR"], M["thumbR"] }; if (Shown >= 0) showed = Shown; showing += ((Shown >= 0 ? 1 : 0) - showing) * Math.Min(1, dt * 26);
            if (showing > .01f)
            {
                Vector3 fa = showed == 0 ? new Vector3(-62, 0, 0) : showed == 1 ? new Vector3(20, 0, 30) : new Vector3(24, 0, 16), fb = showed == 0 ? new Vector3(-58, 0, 0) : new Vector3(10, 0, 0), fc = showed == 0 ? new Vector3(-58, 0, 0) : showed == 1 ? new Vector3(4, 0, -68) : new Vector3(8, 0, -40), th = showed == 2 ? new Vector3(22, 0, 40) : new Vector3(-52, 0, 0); int k = 0;
                foreach (var f in new[] { fa, fb, fc, th }) { var to = Turns.About(up, -f.z) * Turns.About(right, f.x); Turn[show[k]] = Turns.Between(Turn[show[k]], to, showing); k++; }
            }
            // the mouth, out of the sound that is being heard
            float o = Mouth.x, across = Mouth.y, teeth = Mouth.z; wide += (Math.Max(across, teeth * .7f) - wide) * Math.Min(1, dt * 24); float round = Math.Max(0, -across);
            Turn[jaw] = Turns.About(right, 17 * o + 1.5f * teeth) * Turn[jaw]; Turn[snout] = Turns.About(right, -4.5f * o) * Turn[snout]; Turn[head] = Turns.About(right, -2.5f * o) * Turn[head]; Turn[tongue] = Turns.About(right, -7 * o) * Turn[tongue];
            for (int s = 0; s < 2; s++) { float k = s == 0 ? -1 : 1; Place[corner[s]] += new Vector3(k * (.0030f * Math.Max(0, wide) - .0050f * round), 0, -.002f * Math.Max(0, wide) + .004f * round); Place[cheek[s]] += new Vector3(0, -.002f * o, 0); }
        }
        static float Angle(Quaternion q, Vector3 axis) { var v = Turns.Log(q); return Vector3.Dot(v, axis) * 57.29578f; }
    }
}
