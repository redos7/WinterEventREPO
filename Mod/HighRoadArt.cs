using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The shapes of the high road, worked out from its plan and from nothing else, so that they can be looked at outside the
    // game as well (Authoring/HighRoad). Places are in the map's own metres.
    internal static class HighRoadArt
    {
        internal sealed class Form
        {
            internal readonly List<Vector3> V = new(), N = new(); internal readonly List<Color> C = new();
            internal readonly List<Vector2> U = new(), W = new(); internal readonly List<int> T = new();
            internal int Add(Vector3 v, Vector3 n, Color c, Vector2 u, Vector2 w) { V.Add(v); N.Add(n); C.Add(c); U.Add(u); W.Add(w); return V.Count - 1; }
            internal void Quad(int a, int b, int c, int d) { T.Add(a); T.Add(b); T.Add(c); T.Add(c); T.Add(b); T.Add(d); }
            internal void Clear() { V.Clear(); N.Clear(); C.Clear(); U.Clear(); W.Clear(); T.Clear(); }
            internal void Into(Mesh m)
            {
                m.Clear(); m.indexFormat = V.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                m.SetVertices(V); m.SetNormals(N); m.SetColors(C); m.SetUVs(0, U); m.SetUVs(1, W); m.SetTriangles(T, 0); m.RecalculateBounds();
            }
            string name = ""; float room;
            internal Form Named(string called, float about = 0) { name = called; room = about; return this; }
            /// (On the game's own thread; all else here may be worked out beside it.)
            internal Mesh Built() { var m = new Mesh { name = name }; Into(m); if (room > 0) { var b = m.bounds; b.Expand(room); m.bounds = b; } return m; }
        }
        internal const int FrostSize = 512;
        /// Everything at once, for a thread of its own.
        internal sealed class All
        {
            internal readonly Form Sheet, Hems, Greats, Vale, Cloud, Deer, Hall, Floor, Star, Canopy, Threads; internal readonly List<Heap> Heaps = new(); internal readonly List<int> Tops; internal readonly byte[] Grain, Frost;
            internal All(Vector4[] road, Vector4[] pads)
            {
                float gate = Gate(road, pads[1]); Sheet = HighRoadArt.Sheet(road, pads); Hems = HighRoadArt.Hems(road); Greats = HighRoadArt.Greats(pads[1], gate); Vale = HighRoadArt.Vale(new Vector3(0, 0, -9));
                Cloud = HighRoadArt.Cloud(pads, road, 1, Heaps, out int tops); Tops = Cloud.T.GetRange(0, tops); Deer = HighRoadArt.Deer(); Hall = HighRoadArt.Hall(pads[1], gate); Floor = HighRoadArt.Floor(8.4f); Star = HighRoadArt.Star();
                Canopy = HighRoadArt.Canopy(); Threads = HighRoadArt.Threads(); Grain = HighRoadArt.Grain(); Frost = HighRoadArt.FrostTile(FrostSize);
            }
        }
        /// Which way the road comes into the hall.
        internal static float Gate(Vector4[] road, Vector4 hall) => Mathf.Atan2(road[^1].x - hall.x, road[^1].z - hall.z);
        static float Smooth(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }
        static Color Tint(float h, float s, float v, float a) { var q = Color.HSVToRGB(Mathf.Repeat(h, 1), s, v); q.a = a; return q; }

        /// To the right of the road at one of its samples.
        internal static Vector3 Side(Vector4[] s, int i)
        {
            int a = i > 0 && s[i - 1].w > 0 ? i - 1 : i, b = i + 1 < s.Length && s[i + 1].w > 0 ? i + 1 : i;
            var d = (Vector3)s[b] - (Vector3)s[a]; d.y = 0; d.Normalize();
            return new Vector3(d.z, 0, -d.x);
        }

        // ---- the road
        internal static Form Sheet(Vector4[] s, Vector4[] pads)
        {
            var f = new Form(); int first = 0; const int Across = 9;
            // Onto a cloud and onto the ice it runs out softly.
            float Lies(int i) { float best = 1; foreach (var p in pads) if (p.w > 3 && Mathf.Abs(p.y - s[i].y) < 1.2f) best = Mathf.Min(best, Smooth(p.w - 1.9f, p.w - .5f, new Vector2(p.x - s[i].x, p.z - s[i].z).magnitude)); return best; }
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i].w == 0) { first = i + 1; continue; }
                var right = Side(s, i); int k = f.V.Count; float lies = Lies(i);
                for (int j = 0; j < Across; j++) { float x = (j / (Across - 1f) * 2 - 1) * 1.12f; f.Add((Vector3)s[i] + right * (x * s[i].w) - Vector3.up * .015f, right, Color.white, new Vector2(x, i * .5f), new Vector2(s[i].w, lies)); }
                if (i > first) for (int j = 0; j < Across - 1; j++) f.Quad(k - Across + j, k + j, k - Across + j + 1, k + j + 1);
            }
            return f.Named("High road sheet", 26);
        }
        /// Low curtains along both sides, never both for long, and a fringe that hangs from its edges, so that it has a body from beside and from below.
        internal static Form Hems(Vector4[] s)
        {
            var f = new Form();
            foreach (int hand in new[] { -1, 1 })
            {
                float There(int i) => i < 0 || i >= s.Length || s[i].w == 0 ? 0 : Smooth(.40f, .60f, Mathf.PerlinNoise(i * .5f * .055f + (hand > 0 ? 31.7f : 3.1f), .5f));
                for (int kind = 0; kind < 2; kind++)
                {
                    int last = -1; const int Up = 5;
                    for (int i = 0; i < s.Length; i++)
                    {
                        // An end of the road takes its curtains along, softly.
                        float end = 1; for (int q = 1; q < 10; q++) if (i - q < 0 || i + q >= s.Length || s[Mathf.Max(i - q, 0)].w == 0 || s[Mathf.Min(i + q, s.Length - 1)].w == 0) { end = (q - 1) / 9f; break; }
                        float there = (kind == 0 ? There(i) : 1) * end;
                        if (s[i].w == 0 || there <= .001f && (kind == 0 || end <= 0)) { last = -1; continue; }
                        var right = Side(s, i); var at = (Vector3)s[i] + right * (s[i].w * hand * (kind == 0 ? 1.0f : .93f)); int k = f.V.Count; float tall = kind == 0 ? Mathf.Lerp(.5f, 3.1f, there) : -1.15f;
                        for (int j = 0; j < Up; j++)
                        {
                            float h = j / (Up - 1f); var p = at + Vector3.up * (tall * h) + right * (hand * h * (kind == 0 ? .30f : -.35f));
                            f.Add(p, right, Color.white, new Vector2(h, i * .5f + (hand > 0 ? 400 : 0) + kind * 900), new Vector2(there * (kind == 0 ? 1 : .62f), i * .5f));
                        }
                        if (last >= 0) for (int j = 0; j < Up - 1; j++) f.Quad(last + j, k + j, last + j + 1, k + j + 1);
                        last = k;
                    }
                }
            }
            return f.Named("High road curtains", 26);
        }

        // ---- the great curtains: far about the estate, one near the climb, and a crown over the hall. All of them come out of nothing and end in nothing.
        internal static Form Greats(Vector4 hall, float gate)
        {
            var f = new Form(); int number = 0;
            void Hang(Vector3[] by, float tall, float power, Func<float, Vector3, Vector3> lean = null)
            {
                number++; int spans = by.Length - 1, steps = spans * 12, last = -1; const int Up = 8; float along = 0; var before = by[0];
                Vector3 At(float u)
                {
                    int k = Mathf.Min((int)u, spans - 1); float t = u - k; Vector3 a = by[Mathf.Max(k - 1, 0)], b = by[k], c = by[k + 1], d = by[Mathf.Min(k + 2, spans)];
                    return .5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t);
                }
                for (int i = 0; i <= steps; i++)
                {
                    float u = i / (float)steps; var p = At(u * spans); var q = At(Mathf.Min(u * spans + .02f, spans)) - At(Mathf.Max(u * spans - .02f, 0)); q.y = 0; q.Normalize(); var n = new Vector3(q.z, 0, -q.x);
                    p += n * (2.2f * Mathf.Sin(u * 31 + number * 2) + 1.1f * Mathf.Sin(u * 57 + number));
                    along += (p - before).magnitude; before = p;
                    float end = Smooth(0, .26f, u) * Smooth(0, .26f, 1 - u), alive = .35f + .65f * Smooth(.25f, .6f, Mathf.PerlinNoise(u * 6.3f + number * 7, .3f)), high = tall * (.55f + .45f * end);
                    int k = f.V.Count;
                    for (int j = 0; j < Up; j++) { float h = j / (Up - 1f); h *= h * .4f + .6f; var r = p + Vector3.up * (high * h); if (lean != null) r = lean(h, r); f.Add(r, n, Color.white, new Vector2(h, along + 700 * number), new Vector2(end * alive * power, along)); }
                    if (last >= 0) for (int j = 0; j < Up - 1; j++) f.Quad(last + j, k + j, last + j + 1, k + j + 1);
                    last = k;
                }
                // Which way each fold really faces: seen along itself a fold has to melt away.
                int all = steps + 1, start = f.V.Count - all * Up; for (int i = 0; i < all; i++) { var q = f.V[start + Mathf.Min(i + 1, steps) * Up] - f.V[start + Mathf.Max(i - 1, 0) * Up]; q.y = 0; q.Normalize(); for (int j = 0; j < Up; j++) f.N[start + i * Up + j] = new Vector3(q.z, 0, -q.x); }
            }
            Vector3 V(float x, float y, float z) => new(x, y, z);
            Hang(new[] { V(-66, 22, 14), V(-44, 20, 40), V(-14, 25, 56), V(12, 20, 50), V(38, 25, 62), V(62, 21, 44), V(80, 24, 20) }, 40, 1.05f);
            Hang(new[] { V(74, 20, 34), V(58, 16, 4), V(68, 21, -26), V(58, 18, -54), V(74, 23, -84) }, 36, .8f);
            Hang(new[] { V(62, 22, -92), V(34, 19, -104), V(6, 24, -96), V(-24, 19, -108), V(-52, 23, -92), V(-72, 20, -64) }, 40, .9f);
            Hang(new[] { V(-58, 20, -84), V(-70, 17, -48), V(-58, 22, -16), V(-72, 19, 14), V(-60, 23, 38) }, 38, .9f);
            // Close by the climb, on its outer side: this one goes past.
            Hang(new[] { V(30, 9, -74), V(31, 11, -52), V(28, 15, -30), V(33, 17, -8), V(25, 21, 16), V(6, 23, 27), V(-14, 25, 24) }, 24, .85f);
            // The crown: two folds of it stand about the hall and lean together high over it.
            var middle = (Vector3)hall;
            for (int ring = 0; ring < 2; ring++)
            {
                var by = new Vector3[9]; float wide = ring == 0 ? 21 : 14.5f, from = ring == 0 ? 48 : 118, to = ring == 0 ? 330 : 400;
                for (int i = 0; i < by.Length; i++) { float a = gate + Mathf.Deg2Rad * Mathf.Lerp(from, to, i / (by.Length - 1f)); by[i] = middle + V(Mathf.Sin(a) * wide, (ring == 0 ? 3.5f : 12) + 1.8f * Mathf.Sin(i * 1.7f), Mathf.Cos(a) * wide); }
                Hang(by, ring == 0 ? 34 : 26, ring == 0 ? 1.1f : .8f, (h, p) => { var o = p - middle; float k = Mathf.Lerp(1, .34f, h * h); return middle + V(o.x * k, o.y, o.z * k); });
            }
            return f.Named("Great curtains", 12);
        }

        // ---- the valley: ranges behind ranges in a sea of cloud. In the order it is painted: sky's foot, far range .. near, the sea.
        internal static Form Vale(Vector3 middle)
        {
            var f = new Form(); var random = new System.Random(77); float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var haze = new Color(.150f, .190f, .300f);
            Vector3 On(float a, float r, float y) => middle + new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r);
            const int Round = 96;
            {
                var rows = new (float y, float a)[] { (-70, 1), (-6, 1), (14, .95f), (34, .62f), (62, .22f), (100, 0) };
                for (int i = 0; i <= Round; i++) foreach (var (y, a) in rows) { var c = haze; c.a = a; f.Add(On(i * 2 * Mathf.PI / Round, 372, y), Vector3.up, c, Vector2.zero, new Vector2(1, 0)); }
                for (int i = 0; i < Round; i++) for (int j = 0; j < rows.Length - 1; j++) { int a = i * rows.Length + j, b = a + rows.Length; f.Quad(a, b, a + 1, b + 1); }
            }
            foreach (var (far, tall, veil, seed, count) in new[] { (350f, 58f, .72f, 3f, 150), (268f, 44f, .50f, 19f, 130), (196f, 30f, .26f, 41f, 110), (138f, 15f, .08f, 67f, 96) })
            {
                float Peak(float a)
                {
                    float x = Mathf.Sin(a) * 2.2f + seed, y = Mathf.Cos(a) * 2.2f + seed, n = 1 - Mathf.Abs(2 * Mathf.PerlinNoise(x * 1.3f, y * 1.3f) - 1), m = 1 - Mathf.Abs(2 * Mathf.PerlinNoise(x * 4.1f + 5, y * 4.1f) - 1);
                    return tall * (.16f + .74f * n * n + .26f * m * m);
                }
                // Cut like the estate's own mountains: flat faces, snow above, rock below.
                var rows = new List<Vector3[]>(); const int Down = 5;
                for (int j = 0; j < Down; j++)
                {
                    var row = new Vector3[count + 1]; float u = j / (Down - 1f);
                    for (int i = 0; i < count; i++) { float a = (i + (j == 0 ? 0 : R(-.32f, .32f)) + (j % 2) * .5f) * 2 * Mathf.PI / count, top = Peak(i * 2 * Mathf.PI / count); row[i] = On(a, far - u * tall * .75f + (j == 0 ? 0 : R(-1, 1) * tall * .08f), Mathf.Lerp(top, -8, Mathf.Pow(u, .8f) + (j == 0 || j == Down - 1 ? 0 : R(-.05f, .05f)))); }
                    row[count] = row[0]; rows.Add(row);
                }
                void Face(Vector3 a, Vector3 b, Vector3 c)
                {
                    var n = Vector3.Cross(b - a, c - a).normalized; if (Vector3.Dot(n, middle + Vector3.up * 40 - a) < 0) n = -n;
                    var m = (a + b + c) / 3; float lit = Mathf.Clamp01(Vector3.Dot(n, new Vector3(-.30f, .55f, .78f)) * .75f + .30f), snow = Smooth(.18f, .42f, m.y / tall + .22f * n.y - .05f + R(-.05f, .05f));
                    var rock = Color.Lerp(new Color(.050f, .065f, .125f), new Color(.105f, .135f, .235f), lit); var white = Color.Lerp(new Color(.17f, .22f, .38f), new Color(.60f, .70f, .92f), lit);
                    var c0 = Color.Lerp(Color.Lerp(rock, white, snow), haze, veil);
                    foreach (var p in new[] { a, b, c }) { var q = Color.Lerp(c0, haze, .65f * Smooth(tall * .30f, 0, p.y)); q.a = 1; f.T.Add(f.Add(p, n, q, Vector2.zero, Vector2.zero)); }
                }
                for (int j = 0; j < Down - 1; j++) for (int i = 0; i < count; i++) { var a = rows[j]; var b = rows[j + 1]; if (j % 2 == 0) { Face(a[i], a[i + 1], b[i]); Face(a[i + 1], b[i + 1], b[i]); } else { Face(a[i], a[i + 1], b[i + 1]); Face(a[i], b[i + 1], b[i]); } }
            }
            float[] reach = { 70, 75, 80, 86, 92, 98, 105, 113, 122, 133, 146, 162, 182, 208, 242, 285, 335, 392 };
            for (int layer = 0; layer < 4; layer++)
            {
                int k = f.V.Count;
                for (int i = 0; i <= Round; i++) foreach (float r in reach) f.Add(On(i * 2 * Mathf.PI / Round, r, 1.2f), Vector3.up, new Color(1, 1, 1, Smooth(70, layer == 0 ? 80 : 108, r) * (layer == 0 ? 1 : .55f)), Vector2.zero, new Vector2(2 + layer, 0));
                for (int i = 0; i < Round; i++) for (int j = 0; j < reach.Length - 1; j++) { int a = k + i * reach.Length + j, b = a + reach.Length; f.Quad(a, b, a + 1, b + 1); }
            }
            return f.Named("Valley", 20);
        }

        // ---- clouds: heaps that face the eye. Their order is set anew as the eye moves (Sorted).
        internal struct Heap { internal Vector3 At; internal int First; internal float Far; }
        internal static Form Cloud(Vector4[] pads, Vector4[] road, int hall, List<Heap> heaps, out int tops)
        {
            var f = new Form(); var random = new System.Random(41); float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            // The level tops first; they always lie under the heaps.
            for (int n = 0; n < pads.Length; n++)
            {
                if (n == hall) continue; var pad = pads[n]; int c0 = f.Add((Vector3)pad - Vector3.up * .02f, Vector3.up, Color.white, Vector2.zero, new Vector2(0, -1));
                for (int i = 0; i <= 40; i++) { float a = i * Mathf.PI / 20; f.Add((Vector3)pad + new Vector3(Mathf.Sin(a) * (pad.w + .7f), -.02f, Mathf.Cos(a) * (pad.w + .7f)), Vector3.up, Color.white, new Vector2(1, 0), new Vector2(0, -1)); if (i > 0) { f.T.Add(c0); f.T.Add(c0 + i); f.T.Add(c0 + i + 1); } }
            }
            tops = f.T.Count;
            foreach (var pad in pads)
            {
                bool ice = pad.w > 8; float w = pad.w, big = Mathf.Lerp(.55f, 1.15f, w / 8); var middle = (Vector3)pad;
                float Road(Vector3 at)
                {
                    float best = 99; foreach (var q in road) if (q.w > 0 && Mathf.Abs(q.y - pad.y) < 2.2f) best = Mathf.Min(best, new Vector2(q.x - at.x, q.z - at.z).magnitude);
                    // (Over a cloud the way goes straight from where the road ends to where it begins again.)
                    for (int i = 1; i < road.Length - 1; i++) if (road[i].w == 0) { Vector2 p = new(road[i - 1].x, road[i - 1].z), d = new Vector2(road[i + 1].x, road[i + 1].z) - p, o = new Vector2(at.x, at.z) - p; if (Mathf.Abs(road[i - 1].y - pad.y) < 2.2f) best = Mathf.Min(best, (o - d * Mathf.Clamp01(Vector2.Dot(o, d) / Mathf.Max(d.sqrMagnitude, .01f))).magnitude); }
                    return best;
                }
                void Put(Vector3 at, float half)
                {
                    // (Under the ice nothing of it may come up through the floor, however it is turned to the eye.)
                    if (ice) at.y = Mathf.Min(at.y, pad.y - .86f * half - .06f);
                    var o = at - middle; var n = new Vector3(o.x / w, (o.y + .9f) / (1.4f * big), o.z / w).normalized; float number = R(0, 1); int k = f.V.Count;
                    for (int i = 0; i < 4; i++) f.Add(at, n, Color.white, new Vector2(i % 3 == 0 ? -1 : 1, i < 2 ? -1 : 1), new Vector2(half, number));
                    heaps.Add(new Heap { At = at, First = k });
                }
                Vector3 Ring(float a, float r, float y) => middle + new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r);
                // The body under it, narrower the deeper.
                foreach (var (r, y, size, count) in new[] { (.95f, -.95f, 1.75f, 3.6f), (.62f, -1.5f, 2.2f, 2.0f), (.80f, -2.2f, 2.1f, 2.4f), (.45f, -3.2f, 2.2f, 1.4f), (.62f, -3.4f, 1.7f, 1.4f), (.22f, -4.3f, 1.7f, .7f) })
                    for (int i = 0, m = Mathf.Max(3, Mathf.RoundToInt(w * count)); i < m; i++) Put(Ring(2 * Mathf.PI * (i + R(-.35f, .35f)) / m, w * r * R(.88f, 1.10f), y * big + R(-.35f, .35f)), size * big * R(.8f, 1.2f));
                // Its rim: heaped up where nobody passes, low where the road comes in and goes out.
                for (int row = 0; row < 2; row++) for (int i = 0, m = Mathf.RoundToInt(w * 3.6f); i < m; i++)
                {
                    float a = 2 * Mathf.PI * (i + .5f * row + R(-.3f, .3f)) / m; var at = Ring(a, w + .45f + .55f * row, 0); float open = Smooth(1.9f, 4.2f, Road(at)), half = R(.75f, 1.35f) * big;
                    at.y += ice ? -.98f * half - .22f : Mathf.Lerp(-.85f * half, R(-.35f, .22f), open); Put(at, half);
                }
                if (!ice && w > 3)
                    // Knolls on it, away from the way over it, and thin mist low about the feet.
                    for (int i = 0; i < 64; i++) { var at = Ring(R(0, 6.28f), w * Mathf.Sqrt(R(.06f, .98f)), 0); float free = Road(at); if (free < 1.5f) continue; float half = R(.40f, .85f) * (free > 3.2f ? 1.45f : .8f); at.y += -(free > 3.2f ? .30f : .52f) * half; Put(at, half); }
            }
            return f.Named("High clouds", 6);
        }
        /// The heaps from the farthest to the nearest.
        internal static void Sorted(List<Heap> heaps, List<int> into, List<int> tops, Vector3 eye)
        {
            for (int i = 0; i < heaps.Count; i++) { var h = heaps[i]; h.Far = (h.At - eye).sqrMagnitude; heaps[i] = h; }
            heaps.Sort((a, b) => b.Far.CompareTo(a.Far)); into.Clear(); into.AddRange(tops);
            foreach (var h in heaps) { int k = h.First; into.Add(k); into.Add(k + 2); into.Add(k + 1); into.Add(k); into.Add(k + 3); into.Add(k + 2); }
        }

        // ---- a reindeer, looking along +z, its hoofs at nought and its back at 1.4
        internal static Form Deer()
        {
            var f = new Form(); const int Around = 9;
            Color coat = new(.42f, .52f, .80f, .05f), pale = new(.86f, .93f, 1f, .16f), horn = new(1f, .84f, .52f, .95f), hoof = new(.34f, .43f, .70f, .05f);
            void Tube(Vector3[] by, Vector2[] thick, Color a, Color b, float part, Func<Vector3, float> low = null)
            {
                int first = f.V.Count, rows = by.Length;
                for (int i = 0; i < rows; i++)
                {
                    var d = (by[Mathf.Min(i + 1, rows - 1)] - by[Mathf.Max(i - 1, 0)]).normalized; var x = Vector3.Cross(Mathf.Abs(d.y) > .9f ? Vector3.forward : Vector3.up, d).normalized; var y = Vector3.Cross(d, x);
                    for (int j = 0; j < Around; j++)
                    {
                        float q = j * 2 * Mathf.PI / Around; var o = x * (Mathf.Cos(q) * thick[i].x) + y * (Mathf.Sin(q) * thick[i].y); var p = by[i] + o; var n = (x * (Mathf.Cos(q) / Mathf.Max(thick[i].x, .001f)) + y * (Mathf.Sin(q) / Mathf.Max(thick[i].y, .001f))).normalized;
                        if (i == 0) n = (n - d).normalized; else if (i == rows - 1) n = (n + d).normalized;
                        f.Add(p, n, Color.Lerp(a, b, i / (rows - 1f)), new Vector2(part, low == null ? 0 : low(p)), Vector2.zero);
                    }
                }
                void Tri(int a0, int b0, int c0) { var n = f.N[a0] + f.N[b0] + f.N[c0]; if (Vector3.Dot(Vector3.Cross(f.V[b0] - f.V[a0], f.V[c0] - f.V[a0]), n) < 0) (b0, c0) = (c0, b0); f.T.Add(a0); f.T.Add(b0); f.T.Add(c0); }
                for (int i = 0; i < rows - 1; i++) for (int j = 0; j < Around; j++) { int p = first + i * Around + j, q = first + i * Around + (j + 1) % Around; Tri(p, q, p + Around); Tri(q, q + Around, p + Around); }
                for (int j = 1; j < Around - 1; j++) { Tri(first, first + j, first + j + 1); int e = first + (rows - 1) * Around; Tri(e, e + j, e + j + 1); }
            }
            Vector3 V(float x, float y, float z) => new(x, y, z); Vector2 S(float x, float y) => new(x, y);
            Tube(new[] { V(0, 1.16f, -.74f), V(0, 1.17f, -.64f), V(0, 1.14f, -.40f), V(0, 1.10f, -.05f), V(0, 1.10f, .25f), V(0, 1.14f, .46f), V(0, 1.18f, .60f) }, new[] { S(.05f, .07f), S(.17f, .20f), S(.215f, .245f), S(.215f, .235f), S(.22f, .26f), S(.18f, .24f), S(.07f, .10f) }, coat, Color.Lerp(coat, pale, .35f), 0);
            Tube(new[] { V(0, 1.10f, .44f), V(0, 1.26f, .56f), V(0, 1.44f, .68f), V(0, 1.60f, .77f), V(0, 1.70f, .80f) }, new[] { S(.15f, .20f), S(.135f, .19f), S(.105f, .15f), S(.085f, .11f), S(.06f, .07f) }, pale, pale, 5);
            Tube(new[] { V(0, 1.72f, .72f), V(0, 1.71f, .80f), V(0, 1.66f, .92f), V(0, 1.59f, 1.06f), V(0, 1.555f, 1.14f), V(0, 1.55f, 1.17f) }, new[] { S(.05f, .06f), S(.088f, .10f), S(.078f, .088f), S(.052f, .058f), S(.046f, .048f), S(.02f, .02f) }, coat, Color.Lerp(coat, pale, .6f), 5);
            Tube(new[] { V(0, 1.24f, -.70f), V(0, 1.20f, -.82f), V(0, 1.10f, -.88f) }, new[] { S(.05f, .05f), S(.055f, .045f), S(.012f, .012f) }, pale, pale, 6);
            foreach (int h in new[] { -1, 1 })
            {
                Tube(new[] { V(.05f * h, 1.76f, .75f), V(.13f * h, 1.80f, .70f), V(.21f * h, 1.80f, .66f) }, new[] { S(.018f, .03f), S(.02f, .045f), S(.006f, .008f) }, coat, pale, 5);
                Vector3[] beam = { V(.035f * h, 1.78f, .77f), V(.10f * h, 1.94f, .68f), V(.22f * h, 2.12f, .60f), V(.29f * h, 2.32f, .64f), V(.27f * h, 2.52f, .76f), V(.22f * h, 2.62f, .86f) };
                Tube(new[] { V(.060f * h, 1.690f, .885f), V(.078f * h, 1.692f, .893f), V(.086f * h, 1.693f, .897f) }, new[] { S(.014f, .016f), S(.015f, .017f), S(.004f, .005f) }, new Color(.02f, .03f, .06f, 0), new Color(.55f, .75f, 1, .35f), 5);
                Tube(beam, new[] { S(.021f, .021f), S(.019f, .019f), S(.017f, .017f), S(.015f, .015f), S(.011f, .011f), S(.004f, .004f) }, horn, horn, 5);
                foreach (var (from, to) in new[] { (beam[1], V(.09f * h, 1.98f, .92f)), (beam[2], V(.27f * h, 2.20f, .42f)), (beam[3], V(.42f * h, 2.50f, .58f)), (beam[4], V(.38f * h, 2.70f, .72f)) })
                    Tube(new[] { from, Vector3.Lerp(from, to, .55f) + Vector3.up * -.015f, to }, new[] { S(.014f, .014f), S(.012f, .012f), S(.003f, .003f) }, horn, horn, 5);
                for (int back = 0; back < 2; back++)
                {
                    float z = back == 0 ? .44f : -.46f, k = back == 0 ? .0f : -.07f; float Low(Vector3 p) => Mathf.Clamp01((.63f - p.y) / .63f);
                    Tube(new[] { V(.10f * h, 1.14f, z), V(.125f * h, .98f, z + .01f), V(.12f * h, .80f, z + .01f + k * .4f), V(.115f * h, .63f, z + k), V(.115f * h, .58f, z + k), V(.112f * h, .34f, z + k * .6f), V(.112f * h, .11f, z + k * .4f), V(.112f * h, .09f, z + k * .4f + .02f), V(.112f * h, 0, z + k * .4f + .045f) },
                        new[] { S(.075f, .11f), back == 0 ? S(.085f, .115f) : S(.095f, .15f), back == 0 ? S(.06f, .075f) : S(.065f, .09f), S(.042f, .048f), S(.038f, .042f), S(.028f, .030f), S(.030f, .032f), S(.036f, .042f), S(.045f, .055f) }, coat, hoof, 1 + back * 2 + (h > 0 ? 1 : 0), Low);
                }
            }
            return f.Named("Reindeer of night air", 1.5f);
        }

        // ---- the hall: eleven bays of cut ice round a floor. The bay over the road is open, the five opposite are glazed with frost, between
        // them low rails, so that the estate is in the picture from everywhere. `gate`: which way the road comes in.
        internal const int Bays = 11; internal const float Wall = 8.35f, Eaves = 3.75f, Ring = 8.9f;
        internal static Form Hall(Vector4 pad, float gate)
        {
            var f = new Form(); var middle = (Vector3)pad; float bay = 2 * Mathf.PI / Bays; var random = new System.Random(9); float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            Vector3 On(float a, float r, float y) => middle + new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r);
            // A bar of cut ice: `sides` flat faces along a path, thick[i] at each of its points.
            void Bar(Vector3[] by, float[] thick, int sides, Vector3 toward, Func<float, Color> paint, float twist = 0, float flat = 1)
            {
                int n = by.Length; var rows = new Vector3[n][];
                for (int i = 0; i < n; i++)
                {
                    var d = (by[Mathf.Min(i + 1, n - 1)] - by[Mathf.Max(i - 1, 0)]).normalized; var x = Vector3.ProjectOnPlane(toward, d).normalized; var y = Vector3.Cross(d, x); rows[i] = new Vector3[sides];
                    for (int j = 0; j < sides; j++) { float q = 2 * Mathf.PI * (j + .5f) / sides + twist * i / (n - 1f); rows[i][j] = by[i] + (x * (Mathf.Cos(q) * flat) + y * Mathf.Sin(q)) * thick[i]; }
                }
                for (int i = 0; i < n - 1; i++) for (int j = 0; j < sides; j++)
                {
                    int l = (j + 1) % sides; Vector3 a = rows[i][j], b = rows[i][l], c = rows[i + 1][j], d = rows[i + 1][l]; var m = Vector3.Cross(b - a, c - a); if (m.sqrMagnitude < 1e-10f) m = Vector3.Cross(b - c, d - c); m.Normalize();
                    var o = (a + b + c + d) / 4 - (by[i] + by[i + 1]) / 2; if (Vector3.Dot(m, o) < 0) m = -m; Color p = paint(i / (n - 1f)), q = paint((i + 1) / (n - 1f));
                    f.Quad(f.Add(a, m, p, new Vector2(-1, -1), Vector2.zero), f.Add(b, m, p, new Vector2(1, -1), Vector2.zero), f.Add(c, m, q, new Vector2(-1, 1), Vector2.zero), f.Add(d, m, q, new Vector2(1, 1), Vector2.zero));
                }
            }
            void Crystal(Vector3 foot, float r, float tall, Vector3 lean, float hue, float glow)
            {
                var up = (Vector3.up + lean).normalized; var turn = new Vector3(Mathf.Sin(foot.x * 9), 0, Mathf.Cos(foot.x * 9));
                Bar(new[] { foot - up * .5f, foot + up * tall, foot + up * (tall + r * 2.3f) }, new[] { r * .92f, r, .002f }, 6, turn, u => Tint(hue + .06f * u, .55f - .2f * u, 1, glow * (1 - .8f * u) + (u > .9f ? .35f : 0)));
            }
            bool Glazed(int k) => k >= 3 && k <= 7;
            for (int k = 0; k < Bays; k++)
            {
                float a = gate + (k + .5f) * bay; var o = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); float hue = .47f + .10f * (.5f + .5f * Mathf.Cos(k * 2 * Mathf.PI / Bays));
                // A column: plinth, turned shaft, a head that opens like a flower.
                Bar(new[] { On(a, Wall, -.30f), On(a, Wall, .26f), On(a, Wall, .40f), On(a, Wall, .62f), On(a, Wall, 3.05f), On(a, Wall, 3.40f), On(a, Wall, Eaves - .06f), On(a, Wall, Eaves + .08f) }, new[] { .44f, .42f, .25f, .185f, .145f, .20f, .36f, .28f }, 6, o, u => Tint(hue, .50f, 1, u < .3f ? .75f - u : .14f + .32f * u), 1.6f);
                // Its rib, up and over to the ring.
                var rib = new Vector3[15]; var thick = new float[15];
                for (int i = 0; i < 15; i++) { float u = i / 14f, w = 1 - u; rib[i] = On(a, w * w * Wall + 2 * w * u * 7.9f + u * u * 1.7f, w * w * Eaves + 2 * w * u * 7.6f + u * u * Ring); thick[i] = Mathf.Lerp(.155f, .085f, u); }
                Bar(rib, thick, 4, o, u => Tint(hue + .12f * u, .42f, 1, .16f + .34f * u), 0, 1.35f);
                // An arch from this column to the next.
                float mid = gate + (k + 1) * bay; int next = (k + 1) % Bays; bool glass = Glazed(next); float half = bay * .5f, apex = glass ? 5.75f : next == 0 ? 6.0f : 5.35f;
                float Arch(float u) => Eaves - .25f + (apex - Eaves + .25f) * Mathf.Pow(Mathf.Max(0, 1 - Mathf.Pow(Mathf.Abs(u), 1.75f)), .62f);
                float Shell(float y) { float best = Wall; for (int i = 1; i < 15; i++) if (rib[i].y - middle.y >= y) { float q = Mathf.InverseLerp(rib[i - 1].y - middle.y, rib[i].y - middle.y, y); best = Mathf.Lerp(new Vector2(rib[i - 1].x - middle.x, rib[i - 1].z - middle.z).magnitude, new Vector2(rib[i].x - middle.x, rib[i].z - middle.z).magnitude, Mathf.Clamp01(q)); break; } return y < Eaves ? Wall : best; }
                Vector3 In(float u, float y) => On(mid + u * half, Shell(y) - .02f, y);
                var arch = new Vector3[17]; var at = new float[17]; for (int i = 0; i < 17; i++) { float u = i / 8f - 1; arch[i] = In(u, Arch(u)); at[i] = .085f; }
                var m0 = new Vector3(Mathf.Sin(mid), 0, Mathf.Cos(mid)); Bar(arch, at, 4, m0, u => Tint(hue + .05f, .42f, 1, .34f), 0, 1.4f);
                if (glass)
                {
                    // Frost behind the bars, and in the bars two lights and a flower of snow over them; the middle bay is one great light.
                    const int Wide = 12, Tall = 9; int k0 = f.V.Count; bool great = next == 5; float shift = next * .29f;
                    for (int i = 0; i <= Wide; i++) { float u = i / (float)Wide * 2 - 1; for (int j = 0; j <= Tall; j++) { float v = j / (float)Tall, y = Mathf.Lerp(.05f, Arch(u * .98f), v); f.Add(In(u * .98f, y) + m0 * .05f, -m0, new Color(1, 1, 1, Mathf.Lerp(1, .72f, v)), new Vector2(shift + u * .40f, y * .172f), new Vector2(1, 0)); } }
                    for (int i = 0; i < Wide; i++) for (int j = 0; j < Tall; j++) { int q = k0 + i * (Tall + 1) + j; f.Quad(q, q + Tall + 1, q + 1, q + Tall + 2); }
                    Func<float, Color> thin = _ => Tint(hue + .04f, .38f, 1, .30f); float rose = great ? 4.35f : 4.30f, wide = great ? .74f : .56f;
                    var circle = new Vector3[19]; var ct = new float[19]; for (int i = 0; i < 19; i++) { float q = i * Mathf.PI / 9; circle[i] = In(Mathf.Sin(q) * wide / (half * Wall), rose + Mathf.Cos(q) * wide); ct[i] = .045f; } Bar(circle, ct, 4, m0, thin);
                    for (int arm = 0; arm < 6; arm++)
                    {
                        float q = arm * Mathf.PI / 3; Vector3 P(float r, float s) => In((Mathf.Sin(q) * r + Mathf.Cos(q) * s) / (half * Wall), rose + Mathf.Cos(q) * r - Mathf.Sin(q) * s);
                        Bar(new[] { P(.03f, 0), P(wide * .93f, 0) }, new[] { .034f, .024f }, 4, m0, _ => Tint(hue, .25f, 1, .55f));
                        foreach (float z in new[] { .42f, .66f }) foreach (int h in new[] { -1, 1 }) Bar(new[] { P(wide * z, 0), P(wide * (z + .20f), h * wide * .19f) }, new[] { .022f, .012f }, 4, m0, _ => Tint(hue, .25f, 1, .5f));
                    }
                    if (!great)
                        foreach (int h in new[] { -1, 1 }) { var p = new Vector3[11]; var pt = new float[11]; for (int i = 0; i < 11; i++) { float u = i / 5f - 1; p[i] = In(h * .5f + u * .5f, 2.55f + 1.05f * Mathf.Pow(Mathf.Max(0, 1 - Mathf.Pow(Mathf.Abs(u), 1.7f)), .6f)); pt[i] = .045f; } Bar(p, pt, 4, m0, thin); if (h < 0) Bar(new[] { In(0, .1f), In(0, 2.56f) }, new[] { .055f, .045f }, 4, m0, thin); }
                }
                else if (next != 0)
                    // A low rail of little crystals: over it lies the estate.
                    for (int i = 0; i < 7; i++) { float u = (i - 3) / 3.6f; Crystal(On(mid + u * half, Wall + .08f, 0), .085f + .03f * (i % 2), .22f + .20f * (i % 2) + .10f * Mathf.Abs(u), m0 * .06f, .49f + .02f * i, .8f); }
            }
            // Two hoops tie the ribs, the upper one carries the crown.
            foreach (var (r, y, w) in new[] { (6.35f, 6.93f, .055f), (1.7f, Ring, .13f) }) { var p = new Vector3[Bays * 2 + 1]; var pt = new float[p.Length]; for (int i = 0; i < p.Length; i++) { p[i] = On(gate + (i * .5f + .5f) * bay, r, y); pt[i] = w; } Bar(p, pt, 4, Vector3.up, _ => Tint(.55f, .4f, 1, .42f)); }
            for (int k = 0; k < Bays; k++) { float a = gate + (k + .5f) * bay; var o = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); Crystal(On(a, 1.75f, Ring + .30f), .13f, k % 2 == 0 ? 2.1f : 1.25f, o * .26f, .52f + .02f * (k % 3), .55f); }
            // Where it froze out of the cloud: bursts of great crystals behind the glazed bays, highest in the middle.
            for (int k = 0; k < 13; k++)
            {
                float off = Mathf.Lerp(74, 286, k / 12f) * Mathf.Deg2Rad, a = gate + off, high = Mathf.Pow(Mathf.Clamp01(1 - Mathf.Abs(off - Mathf.PI) / 2.1f), .8f); var o = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); var s = new Vector3(o.z, 0, -o.x);
                for (int i = 0; i < 4; i++) Crystal(On(a, 9.75f + R(-.25f, .7f), -.5f) + s * R(-.9f, .9f), R(.17f, .34f) * (.75f + .5f * high), (i == 0 ? 1 : R(.30f, .75f)) * (1.0f + 4.9f * high), o * R(.16f, .46f) + s * R(-.30f, .30f), .50f + .16f * (float)random.NextDouble(), .85f);
            }
            // The kerb of the floor, open at the gate.
            var kerb = new Vector3[57]; var kt = new float[57]; for (int i = 0; i < 57; i++) { kerb[i] = On(gate + Mathf.Lerp(.20f, 2 * Mathf.PI - .20f, i / 56f), 8.42f, .02f); kt[i] = .13f; } Bar(kerb, kt, 6, Vector3.up, _ => Tint(.50f, .5f, 1, .55f));
            return f.Named("Hall of ice");
        }
        internal static Form Floor(float wide)
        {
            var f = new Form(); int c = f.Add(Vector3.zero, Vector3.up, Color.white, Vector2.zero, Vector2.zero);
            for (int i = 0; i <= 64; i++) { float a = i * Mathf.PI / 32; var p = new Vector3(Mathf.Sin(a) * wide, 0, Mathf.Cos(a) * wide); f.Add(p, Vector3.up, Color.white, new Vector2(p.x, p.z), Vector2.zero); if (i > 0) { f.T.Add(c); f.T.Add(c + i); f.T.Add(c + i + 1); } }
            return f.Named("Floor of the hall");
        }
        /// The star that hangs under the crown: fourteen points round a small heart.
        internal static Form Star()
        {
            var f = new Form();
            var ways = new List<(Vector3 d, float l)>(); foreach (var d in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back }) ways.Add((d, d == Vector3.down ? 1.55f : 1.0f));
            for (int i = 0; i < 8; i++) ways.Add((new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1).normalized, .58f));
            foreach (var (d, l) in ways)
            {
                var x = Vector3.Cross(d, Mathf.Abs(d.y) > .9f ? Vector3.right : Vector3.up).normalized; var y = Vector3.Cross(d, x); const float B = .21f;
                for (int i = 0; i < 4; i++)
                {
                    float p = i * Mathf.PI / 2, q = p + Mathf.PI / 2; Vector3 a = d * .16f + (x * Mathf.Cos(p) + y * Mathf.Sin(p)) * B, b = d * .16f + (x * Mathf.Cos(q) + y * Mathf.Sin(q)) * B, c = d * l; var n = Vector3.Cross(b - a, c - a).normalized; if (Vector3.Dot(n, a + b) < 0) n = -n; var tint = Tint(.13f, .30f, 1, .75f);
                    f.T.Add(f.Add(a, n, tint, new Vector2(-1, 0), Vector2.zero)); f.T.Add(f.Add(b, n, tint, new Vector2(1, 0), Vector2.zero)); f.T.Add(f.Add(c, n, tint, new Vector2(0, 1), Vector2.zero));
                }
            }
            return f.Named("Star of the hall");
        }

        // ---- the canopy: petals, a loose hem, streamers above it and fine threads to whoever hangs from it (its nought is their shoulders)
        internal const int Petals = 12; const float Wide = 3.0f, Hem = 1.12f, Top = 1.6f;
        internal static Form Canopy()
        {
            var f = new Form(); const int Across = 5, Up = 9;
            Vector3 On(float round, float h)
            {
                float yaw = round * 2 * Mathf.PI / Petals, a = h * Mathf.PI * .5f, puff = 1 + .07f * Mathf.Sin(Mathf.Repeat(round, 1) * Mathf.PI) * h, lift = .16f * Mathf.Sin(Mathf.Repeat(round, 1) * Mathf.PI) * h * h * h;
                return new Vector3(Mathf.Sin(yaw) * Mathf.Sin(a) * Wide * puff, Hem + Mathf.Cos(a) * Top + lift, Mathf.Cos(yaw) * Mathf.Sin(a) * Wide * puff);
            }
            Color Of(float round, float loose) => Tint(.40f + .34f * Mathf.Abs(round / Petals * 2 - 1), .55f, 1, loose);
            for (int p = 0; p < Petals; p++)
            {
                int k = f.V.Count;
                for (int y = 0; y <= Up; y++) for (int x = 0; x <= Across; x++) { float u = x / (float)Across, h = y / (float)Up; var v = On(p + u * .9999f, h); f.Add(v, (v - Vector3.up * (Hem - .3f)).normalized, Of(p + u, h * h * h), new Vector2(p + u, h), Vector2.zero); }
                for (int y = 0; y < Up; y++) for (int x = 0; x < Across; x++) { int a = k + y * (Across + 1) + x; f.Quad(a, a + Across + 1, a + 1, a + Across + 2); }
                if (p % 2 == 1) continue;
                // A streamer: the air it falls through carries it upward.
                var root = On(p, 1); var o = new Vector3(root.x, 0, root.z).normalized; var s = new Vector3(o.z, 0, -o.x); int q = f.V.Count;
                for (int i = 0; i <= 8; i++) { float h = i / 8f, w = .11f * (1 - .7f * h); var at = root + o * (.55f * Mathf.Sin(h * 1.4f)) + Vector3.up * (1.9f * h * h + .1f * h); foreach (int e in new[] { -1, 1 }) f.Add(at + s * (w * e), o, Of(p, .4f + h), new Vector2(p + .5f * e * .3f, 1.002f + h), Vector2.zero); if (i > 0) f.Quad(q + 2 * i - 2, q + 2 * i, q + 2 * i - 1, q + 2 * i + 1); }
            }
            return f.Named("Canopy of light", 1);
        }
        internal static Form Threads()
        {
            var f = new Form();
            for (int p = 0; p < Petals; p++)
            {
                float yaw = p * 2 * Mathf.PI / Petals; var o = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)); var s = new Vector3(o.z, 0, -o.x); int k = f.V.Count;
                for (int i = 0; i <= 8; i++)
                {
                    // Bright at the silk, nothing before the eyes; it hangs a little.
                    float u = i / 8f; var at = Vector3.Lerp(o * Wide + Vector3.up * Hem, o * .30f + Vector3.up * .05f, u) + o * (.20f * Mathf.Sin(u * Mathf.PI)); float w = Mathf.Lerp(.014f, .005f, u); var tint = Tint(.40f + .34f * Mathf.Abs(p / (float)Petals * 2 - 1), .4f, 1, .42f * Smooth(.8f, .1f, u));
                    foreach (int e in new[] { -1, 1 }) f.Add(at + s * (w * e), o, tint, new Vector2(e, u * 3), new Vector2(6, p)); if (i > 0) f.Quad(k + 2 * i - 2, k + 2 * i, k + 2 * i - 1, k + 2 * i + 1);
                }
            }
            return f.Named("Threads of light", .5f);
        }

        // ---- drawing with light (HighThread)
        internal static void Line(Form f, Vector3 a, Vector3 b, Vector3 across, float half, Color tint, float kind = 0, float number = -1)
        {
            float l = (b - a).magnitude; int k = f.V.Count; var n = Vector3.up;
            for (int i = 0; i < 2; i++) foreach (int e in new[] { -1, 1 }) f.Add((i == 0 ? a : b) + across * (half * e), n, tint, new Vector2(e, i * l), new Vector2(kind, number < 0 ? l : number));
            f.Quad(k, k + 2, k + 1, k + 3);
        }
        internal static void Mark(Form f, Vector3 at, Vector3 x, Vector3 y, float half, Color tint, float kind, float number)
        {
            int k = f.V.Count; for (int i = 0; i < 4; i++) { float u = i % 2 * 2 - 1, v = i / 2 * 2 - 1; f.Add(at + (x * u + y * v) * half, Vector3.up, tint, new Vector2(u, v), new Vector2(kind, number)); }
            f.Quad(k, k + 2, k + 1, k + 3);
        }
        /// One of the seven arms of the crystal in the middle of the floor: one for every line of the figure.
        internal static void Petal(Form f, Vector3 middle, int n, Color tint)
        {
            float a = n * 2 * Mathf.PI / 7; var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); var s = new Vector3(d.z, 0, -d.x); int k = f.V.Count;
            for (int i = 0; i < 2; i++) foreach (int e in new[] { -1, 1 }) f.Add(middle + d * (i == 0 ? .30f : 1.82f) + s * (e * .92f), Vector3.up, tint, new Vector2(e, i), new Vector2(5, n));
            f.Quad(k, k + 2, k + 1, k + 3);
        }

        // ---- two small tiles
        /// Value noise, one lattice point a texel's group: the tile repeats every 64.
        internal static byte[] Grain()
        {
            var random = new System.Random(5); var lattice = new float[64 * 64]; for (int i = 0; i < lattice.Length; i++) lattice[i] = (float)random.NextDouble();
            var px = new byte[256 * 256]; float L(int a, int b) => lattice[(b & 63) * 64 + (a & 63)];
            for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++)
            {
                float fx = x / 4f, fy = y / 4f; int ix = (int)fx, iy = (int)fy; fx -= ix; fy -= iy; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
                px[y * 256 + x] = (byte)(255 * Mathf.Lerp(Mathf.Lerp(L(ix, iy), L(ix + 1, iy), fx), Mathf.Lerp(L(ix, iy + 1), L(ix + 1, iy + 1), fx), fy));
            }
            return px;
        }
        /// Frost as it grows on a window: feathers that branch and branch again. Repeats every way.
        internal static byte[] FrostTile(int size)
        {
            var ink = new float[size * size]; var random = new System.Random(23); float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            void Dot(float x, float y, float r, float power)
            {
                int n = Mathf.CeilToInt(r * 2.2f); int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
                for (int j = -n; j <= n; j++) for (int i = -n; i <= n; i++) { float dx = cx + i - x, dy = cy + j - y, v = power * Mathf.Exp(-(dx * dx + dy * dy) / (r * r)); int q = ((cy + j) % size + size) % size * size + ((cx + i) % size + size) % size; if (ink[q] < v) ink[q] = v; }
            }
            void Feather(float x, float y, float way, float length, float r, int depth)
            {
                float bend = R(-.004f, .004f) * (3 - depth); int step = 0;
                for (float s = 0; s < length; s += 1.1f, step++)
                {
                    float left = 1 - s / length; x += Mathf.Cos(way) * 1.1f; y += Mathf.Sin(way) * 1.1f; way += bend; Dot(x, y, Mathf.Max(.62f, r * left), (depth == 0 ? 1 : depth == 1 ? .80f : .52f) * (.35f + .65f * left));
                    if (depth < 2 && step % (depth == 0 ? 7 : 5) == 3) foreach (int h in new[] { -1, 1 }) Feather(x, y, way + h * 1.02f, length * (depth == 0 ? .36f : .30f) * left * R(.7f, 1.15f), r * .6f, depth + 1);
                }
            }
            for (int i = 0; i < 15; i++) { float a = R(0, 6.28f), x = R(0, size), y = R(0, size); int arms = i % 3 == 0 ? 6 : 1; for (int k = 0; k < arms; k++) Feather(x, y, a + k * Mathf.PI / 3, size * (arms == 6 ? R(.14f, .20f) : R(.30f, .46f)), size / 280f, 0); }
            var px = new byte[size * size]; for (int i = 0; i < px.Length; i++) px[i] = (byte)(255 * Mathf.Clamp01(ink[i])); return px;
        }
    }
}
