using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // How the great tree of the estate is grown: from numbers alone, the same on every computer, so that a place on a bough is one
    // number for everybody (bulbs, ornaments, the guests' own baubles). Metres from the middle of its foot, up is up.
    //
    // A bough is a line (Bough.At) that everything on it follows: needles, snow, bulbs, ornaments. What bends it (wind, the weight of
    // something hung just now, snow that slid off) is one number a bough and moves a point by the square of how far out it sits;
    // GreatTree.cginc and Bough.Bent say the same thing.
    internal static class GreatTreeForm
    {
        internal const float Tall = 16f, Low = 2.5f, Lead = 1.1f;
        /// How far the lowest boughs reach: the one size of the tree, from the plan the world reads too (Authoring/GreatTree/solid.py).
        internal static readonly float Wide = GreatTreeStand.Size("wide");
        internal const int Whorls = 27;

        internal sealed class Bough
        {
            internal int Number, Whorl; internal float Turn, Root, Reach, Rise, Sag, Lift, Phase; internal bool Inner; internal Vector3 Out, Side;
            /// The point a share t (0 trunk, 1 tip) along it, at rest.
            internal Vector3 At(float t) => Out * (.06f + Reach * t) + Vector3.up * (Root + Rise * t - Sag * t * t + Lift * t * t * t * t);
            internal Vector3 Way(float t) => (At(Mathf.Min(1.02f, t + .02f)) - At(t - .02f)).normalized;
            /// How far a point there sinks when the bough's end gives way by `give` metres.
            internal static float Bent(float t, float give) => give * t * t;
        }

        /// How far the tips stand from the trunk at a height.
        internal static float Envelope(float y) => y >= Tall ? .04f : Wide * Mathf.Pow(Mathf.Clamp01(1 - (y - Low * .72f) / (Tall - Low * .72f)), 1.06f) + .05f;

        static List<Bough> boughs;
        internal static List<Bough> Boughs => boughs ??= Grow();
        static List<Bough> Grow()
        {
            var list = new List<Bough>(); var chance = new System.Random(20261231); float R(float a, float b) => a + (float)chance.NextDouble() * (b - a);
            float turn = 0;
            for (int w = 0; w < Whorls; w++)
            {
                // Whorls stand closer together towards the top, as the years there were shorter boughs ago.
                float u = w / (Whorls - 1f), y = Low + (Tall - Lead - Low) * (1 - Mathf.Pow(1 - u, 1.22f)); turn += 2.39996f + R(-.2f, .2f);
                for (int layer = 0; layer < 2; layer++)
                {
                    float reach = Envelope(y) * (layer == 0 ? 1 : .62f); int count = Mathf.Max(layer == 0 ? 5 : 4, Mathf.RoundToInt(Mathf.PI * 2 * reach * (layer == 0 ? Mathf.Lerp(.86f, .62f, u) : .84f) / Mathf.Lerp(1.12f, .42f, u)));
                    for (int k = 0; k < count; k++)
                    {
                        float a = turn + (k + layer * .5f + R(-.17f, .17f)) * Mathf.PI * 2 / count, far = reach * R(.88f, 1.06f), old = 1 - u;
                        var b = new Bough { Number = list.Count, Whorl = w, Turn = a, Root = y + layer * .20f + R(-.10f, .10f), Reach = far, Inner = layer == 1, Phase = R(0, 1), Out = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) }; b.Side = new Vector3(-b.Out.z, 0, b.Out.x);
                        // Where the basket on the rope comes up from the stage the lowest boughs are missing.
                        if (b.Root < 4.6f && Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, GreatTreeStand.Size("hoist"))) < 15) continue;
                        // Old boughs go out level and hang, their tips bent under the snow; young ones still reach for the light.
                        b.Rise = far * Mathf.Lerp(.15f, .70f, Mathf.Pow(u, 1.4f)); b.Sag = far * Mathf.Lerp(.215f, Mathf.Lerp(.33f, .30f, u), Mathf.SmoothStep(0, 1, u / .16f)) * R(.86f, 1.16f); /* (the lowest hang less: under their fringe one walks upright, on the stage and in the ring round it) */ b.Lift = far * Mathf.Lerp(.08f, .03f, u) * R(.4f, 1.3f); list.Add(b);
                    }
                }
            }
            // The skirt: short old boughs under the lowest whorl that hang down to the presents, over them only; whoever walks on the stage walks outside of it.
            for (int k = 0; k < 34; k++)
            {
                int ring = k % 3; float a = k * 2.39996f + R(-.1f, .1f), far = new[] { 2.15f, 1.85f, 1.45f }[ring] * R(.90f, 1.06f); var b = new Bough { Number = list.Count, Whorl = 0, Turn = a, Root = new[] { 2.25f, 1.90f, 1.55f }[ring] + R(-.08f, .08f), Reach = far, Inner = true, Phase = R(0, 1), Out = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) }; b.Side = new Vector3(-b.Out.z, 0, b.Out.x); b.Rise = far * .10f; b.Sag = far * R(.34f, .44f); b.Lift = far * .06f; list.Add(b);
            }
            return list;
        }

        // ---- needles
        /// Everything one drawn part needs; filled over several frames.
        internal sealed class Part
        {
            internal readonly List<Vector3> V = new(), N = new(), Anchor = new(); internal readonly List<Vector4> G = new(), U = new(), Rank = new(); internal readonly List<Color32> C = new(); internal readonly List<int> T = new();
        }
        /// One card of the needle sheet: from `at` along `way`, its face to `up`. `t`: where on the bough it sits.
        struct Card { internal Vector3 At, Way, Up; internal float Long, Broad, Bow, T, Deep, Rank; internal int Cell, Bough; internal byte Hue, Snow; }

        /// The cards in the order they are given up with distance: a drawn prefix of them is the whole tree, only coarser.
        static List<Card> Cards()
        {
            var cards = new List<Card>(); var chance = new System.Random(4127); float R(float a, float b) => a + (float)chance.NextDouble() * (b - a);
            void Put(Bough b, float t, Vector3 at, Vector3 way, Vector3 up, float length, float broad, float bow, int cell, float deep, float rank) =>
                cards.Add(new Card { At = at, Way = way.normalized, Up = up.normalized, Long = length, Broad = broad, Bow = bow, T = t, Cell = cell, Deep = deep, Rank = rank, Bough = b?.Number ?? -1, Hue = (byte)chance.Next(256), Snow = (byte)chance.Next(256) });
            foreach (var b in Boughs)
            {
                float step = Mathf.Lerp(b.Inner ? .150f : .105f, .080f, b.Whorl / (Whorls - 1f)), first = b.Inner ? .16f : .30f; int n = Mathf.Max(3, Mathf.RoundToInt(b.Reach * (1 - first) / step));
                for (int k = 0; k < n; k++)
                {
                    float t = first + (1 - first) * (k + R(.1f, .9f)) / n; var at = b.At(t); var way = b.Way(t); var up = Vector3.Cross(b.Side, way); if (up.y < 0) up = -up;
                    // Side branches: the longest in the middle of the bough, shorter to the tip, all hanging a little; nearer the trunk it is darker.
                    float size = Mathf.Min(1.02f, .29f + b.Reach * .175f) * Mathf.Lerp(1, .52f, Mathf.Pow(t, 2.2f)) * R(.84f, 1.12f), deep = Mathf.Clamp01(1.25f - t * 1.1f) * (b.Inner ? 1 : .8f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        var d = way * R(.62f, .92f) + b.Side * (s * R(.75f, 1.05f)) - Vector3.up * R(.06f, .26f); Put(b, t, at, d, up + b.Side * (s * R(.05f, .4f)), size, size * .74f, R(.05f, .16f), chance.Next(4), deep, R(0, 1));
                    }
                    if (k % 2 == 0) Put(b, t, at + up * .02f, way + up * R(.12f, .32f) + b.Side * R(-.4f, .4f), up, size * .72f, size * .50f, .06f, chance.Next(4), deep * .8f, R(.2f, 1));
                    // Combs of twigs that hang from the bough: what gives a spruce its weight, seen from below.
                    if (!b.Inner && t < .93f && k % 2 == 1 && !(b.Whorl < 3 && t > .55f)) Put(b, t, at, Vector3.down + way * .22f + b.Side * R(-.3f, .3f), b.Out + b.Side * R(-.9f, .9f), size * R(.60f, .98f), size * .74f, .02f, 6, Mathf.Min(1, deep + .16f), R(.1f, 1));
                }
                for (int k = -1; k <= 1; k++) { var way = b.Way(1); Put(b, 1, b.At(.985f), way + b.Side * (k * .52f) + Vector3.up * .04f, Vector3.up + b.Out * .1f, Mathf.Min(.60f, .20f + b.Reach * .11f), .24f, .05f, k == 0 ? 4 : chance.Next(2) + 4, .05f, k == 0 ? 0 : R(0, .7f)); }
                // The inside: old dark twigs round the trunk, so that the sky never shows through the middle.
                if (!b.Inner) for (int k = 0; k < 3; k++) { float t = R(.10f, .42f); Put(b, t, b.At(t), b.Way(t) + b.Side * R(-.9f, .9f) + Vector3.up * R(-.6f, .4f), Vector3.up + b.Side * R(-1, 1), R(.5f, .8f) * Mathf.Min(1, .35f + b.Reach * .2f), .55f * Mathf.Min(1, .35f + b.Reach * .2f), .04f, 7, 1, R(.15f, 1)); }
            }
            // The dark heart: a curtain of old twigs round the trunk, so that nowhere, least of all below, one looks through to what stands behind the tree.
            for (float y = Low + .1f; y < Tall - 2; y += .42f) { float r = Envelope(y) * .40f; int n = Mathf.Max(4, Mathf.RoundToInt(r * 9)); for (int k = 0; k < n; k++) { float a = (k + R(0, 1)) * Mathf.PI * 2 / n; var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var x = new Vector3(-o.z, 0, o.x); float l = Mathf.Min(1.15f, .45f + r * .5f); Put(null, .3f, o * (r * R(.8f, 1.1f)) + Vector3.up * y, Vector3.down * .9f + x * R(-.7f, .7f) + o * R(.1f, .5f), o + x * R(-.3f, .3f), l, l * .8f, .02f, chance.Next(4), 1, R(0, .8f)); } }
            // The leader and its last small ring.
            for (int k = 0; k < 7; k++) { float a = k * 2.4f; var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); Put(null, 0, Vector3.up * (Tall - Lead + .06f + k * .085f), o * R(.35f, .6f) + Vector3.up, o, .50f, .22f, .03f, 4 + k % 2, .1f, 0); }
            cards.Sort((x, y) => x.Rank.CompareTo(y.Rank)); return cards;
        }

        internal static int CardCount;
        /// Grown a stretch a frame. Vertex: place, normal, tangent; uv0 the sheet and the share along the bough and its number;
        /// uv1 where the card is fastened and its rank; colour: how deep inside, hue, snow, how far along the card.
        internal static IEnumerator Needles(Part p, int aFrame = 900)
        {
            var cards = Cards(); CardCount = cards.Count; yield return null; const int bends = 2;
            for (int c = 0; c < cards.Count; c++)
            {
                var k = cards[c]; var side = Vector3.Cross(k.Up, k.Way).normalized; var up = Vector3.Cross(k.Way, side).normalized; int start = p.V.Count; float u0 = (k.Cell % 4) * .25f, v0 = k.Cell < 4 ? .5f : 0, rank = (c + .5f) / cards.Count;
                for (int i = 0; i <= bends; i++)
                {
                    // Bowed down along its length, and folded a little along its spine: seen edge-on it still has a body.
                    float s = i / (float)bends; var mid = k.At + k.Way * (k.Long * s) - Vector3.up * (k.Bow * s * s); var n = (up + k.Way * (k.Bow * 2 * s / Mathf.Max(.2f, k.Long))).normalized;
                    for (int j = -1; j <= 1; j += 2)
                    {
                        p.V.Add(mid + side * (j * k.Broad * .5f) - up * (k.Broad * .10f)); p.N.Add((n + side * (j * .42f)).normalized); p.G.Add(new Vector4(side.x, side.y, side.z, -1));
                        p.U.Add(new Vector4(u0 + (j * .5f + .5f) * .25f, v0 + s * .5f, k.T, k.Bough)); p.Rank.Add(new Vector4(k.At.x, k.At.y, k.At.z, rank)); p.C.Add(new Color32((byte)(k.Deep * 255), k.Hue, k.Snow, (byte)(s * 255)));
                    }
                }
                for (int i = 0; i < bends; i++) { int a = start + i * 2; p.T.Add(a); p.T.Add(a + 2); p.T.Add(a + 1); p.T.Add(a + 1); p.T.Add(a + 2); p.T.Add(a + 3); }
                if (c % aFrame == aFrame - 1) yield return null;
            }
        }
        /// The first so many cards alone, the tree in its coarsest shape: what the moon's shadow is thrown by.
        internal static Part Head(Part p, int cards)
        {
            var h = new Part(); int v = Mathf.Min(p.V.Count, cards * 6), t = Mathf.Min(p.T.Count, cards * 12); h.V.AddRange(p.V.GetRange(0, v)); h.N.AddRange(p.N.GetRange(0, v)); h.G.AddRange(p.G.GetRange(0, v)); h.U.AddRange(p.U.GetRange(0, v)); h.Rank.AddRange(p.Rank.GetRange(0, v)); h.C.AddRange(p.C.GetRange(0, v)); h.T.AddRange(p.T.GetRange(0, t)); return h;
        }
        internal static Mesh Bake(Part p, string name)
        {
            var m = new Mesh { name = name, indexFormat = p.V.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(p.V); m.SetNormals(p.N); m.SetTangents(p.G); m.SetUVs(0, p.U); m.SetUVs(1, p.Rank); m.SetColors(p.C); m.SetTriangles(p.T, 0, false); m.bounds = new Bounds(Vector3.up * (Tall * .5f), new Vector3(Wide * 2.6f, Tall * 1.15f, Wide * 2.6f)); return m;
        }

        // ---- wood
        /// The trunk and the bare wood of the boughs, as far as one can look in from below.
        internal static IEnumerator Wood(Part p)
        {
            void Tube(Func<float, Vector3> at, Func<float, float> thick, int rings, int sides, float number, Func<float, float> share)
            {
                int start = p.V.Count; var was = (at(.01f) - at(0)).normalized; var x = Vector3.Cross(was, Mathf.Abs(was.y) > .9f ? Vector3.right : Vector3.up).normalized;
                for (int r = 0; r <= rings; r++)
                {
                    float s = r / (float)rings; var way = (at(Mathf.Min(1, s + .01f)) - at(Mathf.Max(0, s - .01f))).normalized; x = (x - way * Vector3.Dot(x, way)).normalized; var y = Vector3.Cross(way, x);
                    for (int k = 0; k <= sides; k++) { float a = k * Mathf.PI * 2 / sides; var o = x * Mathf.Cos(a) + y * Mathf.Sin(a); p.V.Add(at(s) + o * thick(s)); p.N.Add(o); p.G.Add(new Vector4(way.x, way.y, way.z, 1)); p.U.Add(new Vector4(k / (float)sides, s * rings, share(s), number)); p.Rank.Add(new Vector4(at(s).x, at(s).y, at(s).z, 0)); p.C.Add(new Color32((byte)(255 * Mathf.Clamp01(1.1f - share(s))), 128, 128, 0)); }
                }
                for (int r = 0; r < rings; r++) for (int k = 0; k < sides; k++) { int a = start + r * (sides + 1) + k, b = a + sides + 1; p.T.Add(a); p.T.Add(a + 1); p.T.Add(b); p.T.Add(a + 1); p.T.Add(b + 1); p.T.Add(b); }
            }
            // It spreads where it stands, leans a hand's breadth, and is never quite round.
            Tube(s => new Vector3(.05f * Mathf.Sin(s * 5), s * (Tall - .5f), .05f * Mathf.Sin(s * 3.7f + 1)), s => Mathf.Lerp(.27f, .022f, Mathf.Pow(s, .85f)) + .17f * Mathf.Exp(-s * 26), 34, 14, -1, s => 0); yield return null;
            // Snow that lies: a long pillow on the outer half of every bough, smaller ones on its side branches, thick at the tip that bends under it.
            var luck = new System.Random(77); float L(float a, float b) => a + (float)luck.NextDouble() * (b - a);
            void Pillow(Bough b, Func<float, Vector3> at, float wide, float high, int rings, float number, Func<float, float> share)
            {
                int start = p.V.Count; const int across = 6; var mid = at(.5f); for (int r = 0; r <= rings; r++)
                {
                    float s = r / (float)rings; var c = at(s); var way = (at(Mathf.Min(1, s + .05f)) - at(Mathf.Max(0, s - .05f))).normalized; var x = Vector3.Cross(Vector3.up, way).normalized; var y = Vector3.Cross(way, x); float full = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(.04f + s * .92f)), .55f) * (.78f + .44f * GreatTreeLook.GreatHash(number * 3.1f + r * 7.7f));
                    for (int k = 0; k <= across; k++) { float w = k / (float)across * 2 - 1, dome = Mathf.Sqrt(Mathf.Max(0, 1 - w * w)), ragged = 1 + .30f * (GreatTreeLook.GreatHash(number * 5 + r * 13 + k * 3.7f) - .5f); var at_ = c + x * (w * wide * full * ragged) + y * (high * full * dome - .014f - .05f * w * w * wide * 4); p.V.Add(at_); p.N.Add((x * w * .9f + y * (.35f + dome)).normalized); p.G.Add(new Vector4(way.x, way.y, way.z, 1)); p.U.Add(new Vector4(w, s, share(s), number)); p.Rank.Add(new Vector4(mid.x, mid.y, mid.z, 0)); p.C.Add(new Color32(0, 128, 128, 255)); }
                }
                for (int r = 0; r < rings; r++) for (int k = 0; k < across; k++) { int a = start + r * (across + 1) + k, c = a + across + 1; p.T.Add(a); p.T.Add(c); p.T.Add(a + 1); p.T.Add(a + 1); p.T.Add(c); p.T.Add(c + 1); }
            }
            int laid = 0; foreach (var b in Boughs)
            {
                if (b.Inner || b.Reach < .35f) continue; float from = L(.60f, .80f), to = L(.99f, 1.05f), wide = (.052f + .020f * b.Reach) * L(.75f, 1.30f); Pillow(b, s => b.At(Mathf.Lerp(from, to, s)) + Vector3.up * .035f, wide, .044f + .017f * b.Reach, 6, b.Number, s => Mathf.Lerp(from, to, s));
                if (b.Reach > 1.2f) for (int k = -1; k <= 1; k += 2) { if (L(0, 1) < .20f) continue; float t = L(.62f, .90f), l = L(.24f, .40f) * Mathf.Min(1, b.Reach * .4f); var root = b.At(t) + b.Side * (k * .07f); var way = (b.Way(t) * .7f + b.Side * (k * .9f) - Vector3.up * .22f).normalized; Pillow(b, s => root + way * (l * (.25f + s)) + Vector3.up * .02f, wide * .62f, .022f + .010f * b.Reach, 4, b.Number, s => t); }
                if (++laid % 40 == 0) yield return null;
            }
            int n = 0; foreach (var b in Boughs) { Tube(s => b.At(s * .94f), s => Mathf.Lerp(.016f + b.Reach * .0115f, .005f, Mathf.Pow(s, .7f)), b.Inner ? 5 : 8, 5, b.Number, s => s * .94f); if (++n % 40 == 0) yield return null; }
        }

        // ---- places on the boughs
        /// Something hangs there: on which bough, how far out, how far under it, and where that is at rest.
        internal struct Seat { internal int Bough; internal float T; internal Vector3 At, Out; }
        static Seat[] seats;
        internal const int SeatCount = 400;
        /// The four hundred places for ornaments, evenly over the outside from the lowest boughs to under the star; never renumber: evenings are kept by them.
        internal static Seat[] Seats => seats ??= Places(SeatCount, .80f, 1.2f, .37f);
        /// n places, evenly spread by area: a golden spiral on the outline, each given to the bough that passes nearest and is not yet full.
        internal static Seat[] Places(int n, float inFrom, float top, float shift)
        {
            var found = new Seat[n]; var load = new int[Boughs.Count]; float low = Low * .72f;
            for (int k = 0; k < n; k++)
            {
                float u = (k + shift) / n, y = low + (Tall - top - low) * (1 - Mathf.Sqrt(1 - u * .985f)), a = k * 2.39996323f + shift * 7; var want = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * Envelope(y) + Vector3.up * y; float best = float.MaxValue; var s = new Seat();
                foreach (var b in Boughs)
                {
                    if (b.Inner || Mathf.Abs(b.Root - y) > 2.6f) continue;
                    for (int q = 0; q < 4; q++) { float t = inFrom + (.985f - inFrom) * (q + .5f) / 4; var at = b.At(t); float d = (at - want).sqrMagnitude + load[b.Number] * .09f; if (d < best) { best = d; s = new Seat { Bough = b.Number, T = t, At = at, Out = b.Out }; } }
                }
                load[s.Bough]++; found[k] = s;
            }
            return found;
        }
    }
}
