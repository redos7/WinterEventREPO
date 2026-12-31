using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    /// How she goes. The numbers are the same in Server/src/fox_ways.rs: change them together.
    internal sealed class FoxGait
    {
        internal string Name;
        /// Metres a stride at Speed, the part of it a foot stands, how high it is lifted, half the width of her track.
        internal float Stride, Duty, Lift, Track, Speed, Push, Sink;
        /// Where in the stride each foot comes down: fore left, fore right, hind left, hind right.
        internal float[] Beat;
        internal static readonly FoxGait
            Walk = new FoxGait { Name = "walk", Stride = .47f, Duty = .60f, Lift = .040f, Track = .030f, Speed = .8f, Push = 1.6f, Beat = new[] { .25f, .75f, 0, .5f } },
            // One line of prints: a trotting fox puts the hind foot where the fore foot stood.
            Trot = new FoxGait { Name = "trot", Stride = .74f, Duty = .37f, Lift = .058f, Track = .014f, Speed = 1.9f, Push = 2.6f, Beat = new[] { .5f, 0, 0, .5f } },
            Run = new FoxGait { Name = "run", Stride = 1.75f, Duty = .15f, Lift = .11f, Track = .040f, Speed = 5.2f, Push = 6.5f, Beat = new[] { .56f, .44f, 0, .10f } },
            // Through deep snow: off with both hind feet, over the top, in with both fore feet.
            Bound = new FoxGait { Name = "bound", Stride = 1.05f, Duty = .25f, Lift = .15f, Track = .046f, Speed = 2.5f, Push = 5f, Sink = .055f, Beat = new[] { .53f, .48f, 0, .045f } },
            Slink = new FoxGait { Name = "slink", Stride = .42f, Duty = .64f, Lift = .034f, Track = .034f, Speed = .7f, Push = 1.6f, Beat = new[] { .25f, .75f, 0, .5f } },
            Stalk = new FoxGait { Name = "stalk", Stride = .38f, Duty = .74f, Lift = .062f, Track = .028f, Speed = .32f, Push = .9f, Beat = new[] { .25f, .75f, 0, .5f } };
        static readonly FoxGait[] all = { Walk, Trot, Run, Bound, Slink, Stalk };
        internal static FoxGait Of(string act) { foreach (var g in all) if (g.Name == act) return g; return null; }
        internal float StrideAt(float v) => Stride * (.45f + .55f * Mathf.Min(1.2f, v / Speed));
    }

    /// One foot on the ground: from On to Off (seconds of the way) at At, pointing along Yaw.
    internal struct Footfall { internal float On, Off, Yaw; internal Vector3 At; }

    /// A way over the ground: a line with rounded corners, one speed curve, and the places where the feet come down.
    /// Everything follows from the plan, so it is the same for everybody and for somebody who comes in the middle.
    internal sealed class FoxWay
    {
        const int Corner = 8;
        internal const float Fore = .226f, Hind = -.226f;
        readonly Vector2[] line; readonly float[] mark;
        internal readonly float Length, Seconds;
        internal readonly FoxGait Gait;
        readonly float v0, v, v1, push, t0, t1, d0, d1;
        readonly float phase0; readonly float[] phase;
        const int Steps = 96;
        internal readonly List<Footfall>[] Feet = { new List<Footfall>(), new List<Footfall>(), new List<Footfall>(), new List<Footfall>() };

        internal FoxWay(IList<Vector2> points, FoxGait gait, float enter, float cruise, float leave, float phase0)
        {
            Gait = gait; this.phase0 = phase0;
            var l = new List<Vector2>();
            for (int i = 0; i < points.Count; i++)
            {
                if (i == 0 || i == points.Count - 1) { l.Add(points[i]); continue; }
                Vector2 a = points[i - 1] - points[i], b = points[i + 1] - points[i]; float r = Mathf.Min(.9f, .46f * Mathf.Min(a.magnitude, b.magnitude));
                if (r < .02f) { l.Add(points[i]); continue; }
                var from = points[i] + a * (r / a.magnitude); var to = points[i] + b * (r / b.magnitude);
                for (int k = 0; k <= Corner; k++) { float u = k / (float)Corner; l.Add(from * ((1 - u) * (1 - u)) + points[i] * (2 * u * (1 - u)) + to * (u * u)); }
            }
            line = l.ToArray(); mark = new float[line.Length];
            for (int i = 1; i < line.Length; i++) mark[i] = mark[i - 1] + (line[i] - line[i - 1]).magnitude;
            Length = mark[mark.Length - 1];
            push = gait.Push; v0 = enter; v1 = leave;
            // As fast as it gets on this length.
            v = Mathf.Max(Mathf.Min(cruise, Mathf.Sqrt(Mathf.Max(.0001f, (2 * push * Length + v0 * v0 + v1 * v1) * .5f))), .05f);
            t0 = Mathf.Abs(v - v0) / push; t1 = Mathf.Abs(v - v1) / push; d0 = (v0 + v) * .5f * t0; d1 = (v + v1) * .5f * t1;
            Seconds = t0 + t1 + Mathf.Max(0, Length - d0 - d1) / v;
            phase = new float[Steps + 1]; phase[0] = phase0; float h = Seconds / Steps;
            for (int i = 0; i < Steps; i++) { float at = SpeedAt((i + .5f) * h); phase[i + 1] = phase[i] + at / gait.StrideAt(at) * h; }
            for (int leg = 0; leg < 4; leg++) Steps4(leg);
        }
        /// When she has come so far.
        internal float Reach(float s)
        {
            if (s <= 0) return 0; if (s >= Length) return v1 < .05f ? Seconds : Seconds + (s - Length) / v1; float a = 0, b = Seconds; for (int i = 0; i < 22; i++) { float m = (a + b) * .5f; if (Gone(m) < s) a = m; else b = m; } return b;
        }
        /// How far a foot may stay behind (or ahead of) its own place under her before it has to go.
        internal float Trail => Gait == FoxGait.Run || Gait == FoxGait.Bound ? .19f : .5f * Gait.Duty * Gait.Stride + .025f;

        internal float SpeedAt(float t)
        {
            if (t <= 0) return v0; if (t >= Seconds) return v1;
            if (t < t0) return Mathf.Lerp(v0, v, t / t0); if (t > Seconds - t1) return Mathf.Lerp(v1, v, (Seconds - t) / t1); return v;
        }
        /// How far she has come after so many seconds.
        internal float Gone(float t)
        {
            t = Mathf.Clamp(t, 0, Seconds);
            if (t < t0) return (v0 + SpeedAt(t)) * .5f * t;
            float rest = Seconds - t; if (rest < t1) return Length - (v1 + SpeedAt(t)) * .5f * rest;
            return Mathf.Min(Length, d0 + (t - t0) * v);
        }
        /// Strides done.
        internal float Phase(float t)
        {
            float x = Mathf.Clamp01(t / Mathf.Max(1e-4f, Seconds)) * Steps; int i = Mathf.Min(Steps - 1, (int)x); return Mathf.Lerp(phase[i], phase[i + 1], x - i);
        }
        float When(float strides)
        {
            if (strides <= phase[0]) return 0;
            // Beyond the end she would go on as she goes: the next plan takes over, and if it is late no leg is left behind.
            if (strides >= phase[Steps]) return v1 < .05f ? float.PositiveInfinity : Seconds + (strides - phase[Steps]) * Gait.StrideAt(v1) / v1;
            int a = 0, b = Steps; while (b - a > 1) { int m = (a + b) / 2; if (phase[m] <= strides) a = m; else b = m; }
            float d = phase[b] - phase[a]; return (a + (d > 1e-7f ? (strides - phase[a]) / d : 0)) * Seconds / Steps;
        }

        internal Vector2 At(float s)
        {
            if (line.Length == 1) return line[0];
            if (s <= 0) return line[0] + Ahead(0) * s;
            if (s >= Length) return line[line.Length - 1] + Ahead(line.Length - 2) * (s - Length);
            int a = 0, b = mark.Length - 1; while (b - a > 1) { int m = (a + b) / 2; if (mark[m] <= s) a = m; else b = m; }
            return Vector2.Lerp(line[a], line[b], (s - mark[a]) / Mathf.Max(1e-6f, mark[b] - mark[a]));
        }
        Vector2 Ahead(int i) { for (; i < line.Length - 1; i++) { var d = line[i + 1] - line[i]; if (d.sqrMagnitude > 1e-8f) return d / d.magnitude; } for (i = line.Length - 2; i >= 0; i--) { var d = line[i + 1] - line[i]; if (d.sqrMagnitude > 1e-8f) return d / d.magnitude; } return new Vector2(0, 1); }
        /// Which way it runs there, in degrees (0 = +Z, 90 = +X).
        internal float Yaw(float s) { var d = At(s + .07f) - At(s - .07f); return Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg; }

        void Steps4(int leg)
        {
            var list = Feet[leg]; float beat = Gait.Beat[leg], along = leg < 2 ? Fore : Hind, side = leg % 2 == 0 ? -1 : 1; float first = phase[0], last = phase[Steps];
            // No two steps are quite alike.
            float Odd(float s, int n) { unchecked { uint x = (uint)(Mathf.RoundToInt(s * 50) * 73856093 ^ (leg * 4 + n) * 19349663 ^ Mathf.RoundToInt(line[0].x * 40) * 83492791); x ^= x >> 13; x *= 1274126177u; x ^= x >> 16; return (x & 1023) / 511.5f - 1; } }
            Vector3 Put(float s, float wide) { if (s > .05f && s < Length - .05f) { wide += .0055f * Odd(s, 1); s += .009f * Odd(s, 2); } var p = At(s + along); float yaw = Yaw(s + along) * Mathf.Deg2Rad; return new Vector3(p.x + Mathf.Cos(yaw) * wide * side, 0, p.y - Mathf.Sin(yaw) * wide * side); }
            for (int k = Mathf.FloorToInt(first - beat - Gait.Duty); k < last - beat + 2; k++)
            {
                float down = k + beat, up = down + Gait.Duty, mid = down + Gait.Duty * .5f; if (up <= first) continue;
                bool start = down < first; float on = start ? -1 : When(down), off = When(up);
                if (v0 < .05f && down < first + .55f * (1 - Gait.Duty)) continue;   // she stands: her feet are where they are, and take their first step when there is time for it
                bool stop = v1 < .05f; if (!stop && down > last + 1.2f) break;
                bool end = stop && (mid >= last || float.IsPositiveInfinity(on));
                float s = end ? Length : mid < first ? (mid - first) * Gait.StrideAt(v0) : mid > last ? Length + (mid - last) * Gait.StrideAt(v1) : Gone(When(mid));
                if (float.IsPositiveInfinity(on)) on = Mathf.Max(Seconds - .02f, list.Count > 0 ? list[list.Count - 1].Off + .14f : 0) + .05f;
                float wide = end ? Mathf.Lerp(Gait.Track, leg < 2 ? .050f : .072f, .8f) : Gait.Track;
                list.Add(new Footfall { On = on, Off = end ? float.PositiveInfinity : off, At = Put(s, wide), Yaw = Yaw(s + along) }); if (end) break;
            }
        }
    }
}
