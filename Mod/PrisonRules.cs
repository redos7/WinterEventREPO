using System;
using System.Collections.Generic;
using System.Linq;

namespace StarlightCabaret
{
    /// The prison's times and counts, without Unity (ci/prison-tests).
    internal static class PrisonRules
    {
        internal const float NoteGap = .6f;
        internal enum Blow { None, Short, Full, Clean }

        internal static float Left(ulong until, double now, float hz) => (float)Math.Max(0, (until - now) / hz);
        internal static string Clock(float left)
        {
            int s = (int)Math.Ceiling(Math.Max(0, left));
            return s / 60 + ":" + (s % 60).ToString("00");
        }
        /// Seconds of the sentence just worked off. `told` and `tells`: the serial of the news of being sent here, before and now.
        internal static int Cut(ulong before, ulong after, uint told, uint tells, float hz)
            => told != tells || after >= before ? 0 : (int)Math.Round((before - after) / hz);
        /// Which knock of a tune sounds now (-1: none) and for how long it has.
        internal static int Note(double now, ulong from, int notes, float hz, out float into)
        {
            into = 0;
            if (from == 0 || now < from) return -1;
            float age = (float)((now - from) / hz);
            int note = (int)(age / NoteGap + 1e-4f);
            if (note >= notes) return -1;
            into = age - note * NoteGap;
            return note;
        }
        internal static float Way(double now, ulong from, ulong until)
            => until <= from ? 1 : (float)Math.Clamp((now - from) / (until - from), 0, 1);

        /// The cart's line, one leg after the other (Server/src/prison_cart.rs, RailLeg).
        internal sealed class Rail
        {
            readonly List<(bool arc, float a, float b, float c, float d, float e, float length)> legs = new List<(bool, float, float, float, float, float, float)>();
            internal float Length { get; private set; }
            internal void Line(float x0, float z0, float x1, float z1) { float l = MathF.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0)); legs.Add((false, x0, z0, (x1 - x0) / l, (z1 - z0) / l, 0, l)); Length += l; }
            internal void Arc(float x, float z, float r, float from, float to) { float l = r * MathF.Abs(to - from) * MathF.PI / 180; legs.Add((true, x, z, r, from * MathF.PI / 180, Math.Sign(to - from), l)); Length += l; }
            /// The place `s` metres in and the way the line runs there, x and z.
            internal void At(float s, out (float x, float z) at, out (float x, float z) way)
            {
                float left = Math.Max(0, s); at = way = default;
                for (int i = 0; i < legs.Count; i++)
                {
                    var (arc, a, b, c, d, e, l) = legs[i];
                    if (left > l && i + 1 < legs.Count) { left -= l; continue; }
                    left = Math.Min(left, l);
                    if (!arc) { at = (a + c * left, b + d * left); way = (c, d); }
                    else { float u = d + e * left / c; at = (a + c * MathF.Cos(u), b + c * MathF.Sin(u)); way = (-MathF.Sin(u) * e, MathF.Cos(u) * e); }
                    return;
                }
            }
        }
        /// How the cart goes since the server last said so (prison_cart.rs, Cart::at): 0 rolling from the speed V to To, 1 home
        /// from the hoist, 2 up in it, 3 drawn in by its chain.
        internal struct Ride
        {
            internal int Kind; internal ulong From, Until; internal float S, V, To;
            internal bool Same(Ride o) => Kind == o.Kind && From == o.From && Until == o.Until && S == o.S && V == o.V && To == o.To;
            internal (float s, float v) At(double now, float hz)
            {
                float t = (float)(Math.Max(0, now - From) / hz);
                if (Kind == 0)
                {
                    float a = Math.Sign(To - V) * (Math.Abs(To) > Math.Abs(V) || To * V < 0 ? 2.6f : .8f), reach = To == V ? 0 : (To - V) / a, u = Math.Min(t, reach);
                    return (S + V * u + .5f * a * u * u + To * (t - u), t < reach ? V + a * t : To);
                }
                if (Kind != 1 && Kind != 3) return (S, 0);
                float whole = Math.Max(1, Until - From) / hz, k = Math.Min(t / whole, 1);
                return (S + (To - S) * k * k * (3 - 2 * k), (To - S) * 6 * k * (1 - k) / whole);
            }
        }

        /// The use key as a pick: held it rises, let go it falls; held on past the top it falls by itself and rises again, a blow
        /// every two beats. Let go right at the top the blow is clean. Keeps inside the server's own limits (.55 s and .9 s).
        internal sealed class Swing
        {
            internal const double Gap = .62, Rest = .32, Rise = .64, Stay = .24, Early = .05, Late = .17;
            double last = -9, since = -1;
            bool falls;
            internal float Raised { get; private set; }
            /// How long it has been up at the top (below 0: not yet).
            internal double Top { get; private set; } = -1;
            internal Blow Step(bool held, double now)
            {
                if (held || since >= 0)
                {
                    if (since < 0) since = now;
                    double up = now - Math.Max(since, last + Rest);
                    Raised = (float)Math.Clamp(up / Rise, 0, 1);
                    Top = up - Rise;
                }
                if (held)
                {
                    falls = false;
                    return Top >= Stay ? Fall(Blow.Full, now, now) : Blow.None;
                }
                if (since >= 0) { since = -1; falls = true; }
                if (!falls || now - last < Gap) return Blow.None;
                return Fall(Top >= -Early && Top <= Late ? Blow.Clean : Raised >= .999f ? Blow.Full : Blow.Short, now, -1);
            }
            Blow Fall(Blow blow, double now, double again) { falls = false; Raised = 0; Top = -1; last = now; since = again; return blow; }
            internal void Drop() { since = -1; falls = false; Raised = 0; Top = -1; }
        }

        /// Where the next glint shows on a digging place, metres from its middle: near enough for a small turn of the head, far
        /// enough to be another place, sooner to the side than up or down. `chance`: 0..1.
        internal static (float x, float y) Glint(float x, float y, Func<double> chance)
        {
            const float Wide = .60f, Tall = .46f, Up = .06f;
            for (int i = 0; i < 16; i++)
            {
                double way = chance() * Math.PI * 2, far = .26 + .26 * chance();
                float a = x + (float)(Math.Cos(way) * far), b = y + (float)(Math.Sin(way) * far * .8);
                float u = a / Wide, v = (b - Up) / Tall;
                if (u * u + v * v <= 1) return (a, b);
            }
            return (x > 0 ? x * .2f - .28f : x * .2f + .28f, Up + (y - Up) * .3f);
        }
        /// The step of the scale (0..7) a glint sounds, by how many in a row it is: up the scale, then little phrases at its top.
        internal static int Step(int row) => row <= 0 ? 0 : row <= 8 ? row - 1 : Phrase[(row - 9) % Phrase.Length];
        static readonly int[] Phrase = { 5, 6, 7, 4, 5, 7, 6, 7 };

        /// The room's events as each is told of several times: every one once. What was going on before the first look is left out.
        internal sealed class Serials
        {
            long seen = -1;
            internal IEnumerable<uint> Fresh(IEnumerable<uint> told)
            {
                var all = told.ToArray();
                uint newest = all.Length > 0 ? all.Max() : 0;
                if (seen < 0) { seen = newest; return Array.Empty<uint>(); }
                if (all.Length == 0) return all;
                if (newest < seen) seen = 0;
                var fresh = all.Where(s => s > seen).ToArray();
                seen = newest;
                return fresh;
            }
            /// Nothing in the list that has not been told (asked every frame, so without a copy of it).
            internal bool Old(int count, uint newest) => seen >= 0 && (count == 0 || newest == seen);
            internal void Forget() => seen = -1;
        }
    }
}
