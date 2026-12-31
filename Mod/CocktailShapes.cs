using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    // The bar's ten glasses, what is put into them and how each drink looks: all of it arithmetic, no model in the package. The studio
    // (Authoring/Cocktails) compiles this same file, so what is judged there is what the game draws. Metres, the foot's middle at nought.

    /// A mesh being made, sheet by sheet.
    internal sealed class ShapeKit
    {
        readonly List<Vector3> at = new List<Vector3>(), normal = new List<Vector3>(); readonly List<Vector2> uv = new List<Vector2>(); readonly List<int> faces = new List<int>();
        /// A sheet of points; its front is where `along the first index` × `along the second` looks. `closed`: the last column is the first again.
        internal void Sheet(Vector3[,] p, Func<int, int, Vector2> paint, bool closed)
        {
            int rows = p.GetLength(0), cols = p.GetLength(1), first = at.Count;
            for (int j = 0; j < rows; j++) for (int i = 0; i < cols; i++)
            {
                var up = p[Mathf.Min(j + 1, rows - 1), i] - p[Mathf.Max(j - 1, 0), i];
                int l = closed ? (i - 1 + cols - 1) % (cols - 1) : Mathf.Max(i - 1, 0), r = closed ? (i + 1) % (cols - 1) : Mathf.Min(i + 1, cols - 1); if (closed && i == cols - 1) { l = cols - 2; r = 1; }
                var n = Vector3.Cross(up * 1000, (p[j, r] - p[j, l]) * 1000); at.Add(p[j, i]); normal.Add(n.sqrMagnitude > 1e-9f ? n.normalized : Vector3.up); uv.Add(paint(j, i));
            }
            for (int j = 0; j + 1 < rows; j++) for (int i = 0; i + 1 < cols; i++) { int a = first + j * cols + i, b = a + 1, c = a + cols, d = c + 1; faces.AddRange(new[] { a, c, b, b, c, d }); }
        }
        /// Seen from both sides (leaves, paper).
        internal void Leaf(Vector3[,] p, Func<int, int, Vector2> paint)
        {
            Sheet(p, paint, false); int rows = p.GetLength(0), cols = p.GetLength(1); var back = new Vector3[rows, cols];
            for (int j = 0; j < rows; j++) for (int i = 0; i < cols; i++) back[j, i] = p[rows - 1 - j, i]; Sheet(back, (j, i) => paint(rows - 1 - j, i), false);
        }
        /// Turned about the axis, outward for an outline that runs upward. x: height, y: radius.
        internal void Turn(Vector2[] line, int sides, float part, Func<float, float, float> bump = null)
        {
            var p = new Vector3[line.Length, sides + 1]; var run = new float[line.Length]; for (int j = 1; j < line.Length; j++) run[j] = run[j - 1] + (line[j] - line[j - 1]).magnitude;
            for (int j = 0; j < line.Length; j++) for (int i = 0; i <= sides; i++) { float a = i % sides * Mathf.PI * 2 / sides, r = line[j].y + (bump?.Invoke(a, line[j].x) ?? 0); p[j, i] = new Vector3(Mathf.Cos(a) * r, line[j].x, Mathf.Sin(a) * r); }
            Sheet(p, (j, i) => new Vector2(part, run[j]), true);
        }
        /// A tube along a way, `thick(0..1)` its radius.
        internal void Tube(Vector3[] way, Func<float, float> thick, int sides = 8)
        {
            var p = new Vector3[way.Length, sides + 1]; var side = Vector3.zero;
            for (int j = 0; j < way.Length; j++)
            {
                var t = (way[Mathf.Min(j + 1, way.Length - 1)] - way[Mathf.Max(j - 1, 0)]).normalized; side = j == 0 ? Vector3.Cross(t, Mathf.Abs(t.y) > .9f ? Vector3.right : Vector3.up).normalized : Vector3.ProjectOnPlane(side, t).normalized; var other = Vector3.Cross(t, side);
                for (int i = 0; i <= sides; i++) { float a = i % sides * Mathf.PI * 2 / sides; p[j, i] = way[j] + (side * Mathf.Cos(a) - other * Mathf.Sin(a)) * thick(j / (way.Length - 1f)); }
            }
            Sheet(p, (j, i) => new Vector2(0, j / (way.Length - 1f)), true);
        }
        /// A flat outline round its middle with a rounded edge, standing in the x-y plane.
        internal void Slab(int points, Func<float, float> radius, float thick)
        {
            float[] z = { 0, 0, .10f, .30f, .70f, .90f, 1, 1 }, k = { .001f, .86f, .955f, 1, 1, .955f, .86f, .001f }; var p = new Vector3[8, points + 1];
            for (int j = 0; j < 8; j++) for (int i = 0; i <= points; i++) { float a = i % points * Mathf.PI * 2 / points, r = radius(a) * k[j]; p[j, i] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, (.5f - z[j]) * thick); }
            float most = 0; for (int i = 0; i < points; i++) most = Mathf.Max(most, radius(i * Mathf.PI * 2 / points)); Sheet(p, (j, i) => new Vector2(.5f + p[j, i].x / most * .49f, .5f + p[j, i].y / most * .49f), true);
        }
        internal Mesh Done(string name)
        {
            var m = new Mesh { name = name }; if (at.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(at); m.SetNormals(normal); m.SetUVs(0, uv); m.SetTriangles(faces, 0); m.RecalculateBounds(); m.RecalculateTangents(); return m;
        }
        /// A curve through the points without bumps of its own.
        internal static Vector2[] Smooth(Vector2[] p, int n)
        {
            int k = p.Length; var d = new float[k]; for (int i = 1; i < k; i++) d[i] = d[i - 1] + (p[i] - p[i - 1]).magnitude; var s = new Vector2[k - 1]; for (int i = 0; i + 1 < k; i++) s[i] = (p[i + 1] - p[i]) / (d[i + 1] - d[i]);
            var m = new Vector2[k]; m[0] = s[0]; m[k - 1] = s[k - 2];
            for (int i = 1; i + 1 < k; i++) { float h0 = d[i] - d[i - 1], h1 = d[i + 1] - d[i]; var v = (s[i - 1] * h1 + s[i] * h0) / (h0 + h1); if (s[i - 1].x * s[i].x <= 0) v.x = 0; if (s[i - 1].y * s[i].y <= 0) v.y = 0; m[i] = v; }
            var o = new Vector2[n]; int at = 0;
            for (int j = 0; j < n; j++)
            {
                float t = d[k - 1] * j / (n - 1); while (at < k - 2 && t > d[at + 1]) at++; float h = d[at + 1] - d[at], u = Mathf.Clamp01((t - d[at]) / h), u2 = u * u, u3 = u2 * u;
                o[j] = (2 * u3 - 3 * u2 + 1) * p[at] + (u3 - 2 * u2 + u) * h * m[at] + (3 * u2 - 2 * u3) * p[at + 1] + (u3 - u2) * h * m[at + 1];
            }
            return o;
        }
    }

    internal sealed class GlassShape
    {
        internal readonly string Name; internal readonly float Level, Bottom, Top, Widest, Outer; internal readonly float[] Inner = new float[33];
        readonly Vector2[] outline, hollow; readonly Func<float, float, float> bump;
        /// Solid: seen into from above only (copper, the boot): its body is drawn as an ordinary thing, the shader gets the lid alone.
        internal readonly bool Solid;
        GlassShape(string name, float level, float[] line, float[] inside, Func<float, float, float> bump = null, bool solid = false)
        {
            Name = name; Level = level; outline = Pairs(line); hollow = Pairs(inside); this.bump = bump; Solid = solid; Bottom = hollow[0].x; Top = hollow[hollow.Length - 1].x;
            var fine = ShapeKit.Smooth(hollow, 400); for (int i = 0; i < 33; i++) Inner[i] = At(fine, Mathf.Lerp(Bottom, Top, i / 32f)); foreach (var r in Inner) Widest = Mathf.Max(Widest, r); foreach (var q in outline) Outer = Mathf.Max(Outer, q.y);
        }
        /// So much larger than its outline a glass is drawn, and so large it is for the world.
        internal const float Drawn = 1.25f;
        /// The inner wall from the bottom up, height and radius in turn, as LiquidShape.Kind has it.
        internal float[] Wall(float size) { var o = new float[hollow.Length * 2]; for (int i = 0; i < hollow.Length; i++) { o[i * 2] = hollow[i].x * size; o[i * 2 + 1] = hollow[i].y * size; } return o; }
        /// Its foot to its rim, and its widest: the cylinder it is for the world.
        internal (float half, float radius) Body(float size) => (outline[outline.Length - 1].x * size / 2, Outer * size);
        static Vector2[] Pairs(float[] f) { var o = new Vector2[f.Length / 2]; for (int i = 0; i < o.Length; i++) o[i] = new Vector2(f[i * 2], f[i * 2 + 1]) * .001f; return o; }
        static float At(Vector2[] line, float y) { for (int i = 1; i < line.Length; i++) if (line[i].x >= y) { float w = line[i].x - line[i - 1].x; return w < 1e-7f ? line[i].y : Mathf.Lerp(line[i - 1].y, line[i].y, (y - line[i - 1].x) / w); } return line[line.Length - 1].y; }
        float[] volume;
        /// How high the drink stands when so much of a full one (0 to 1) is left.
        internal float LevelAt(float part)
        {
            const int n = 200; if (volume == null) { volume = new float[n + 1]; for (int i = 1; i <= n; i++) { float f = (i - .5f) / n * (Level - Bottom) / (Top - Bottom) * 32; int k = Mathf.Min((int)f, 31); float r = Mathf.Lerp(Inner[k], Inner[k + 1], f - k); volume[i] = volume[i - 1] + r * r; } }
            float want = Mathf.Clamp01(part) * volume[n]; int at = 1; while (at < n && volume[at] < want) at++; float w = volume[at] - volume[at - 1]; return Mathf.Lerp(Bottom, Level, (at - 1 + (w > 0 ? (want - volume[at - 1]) / w : 1)) / n);
        }
        internal float OuterAt(float y) => At(ShapeKit.Smooth(outline, 200), y);

        // Outlines in millimetres: height, radius, from the foot's middle outward and up; the hollow from its deepest point to the rim.
        static float Facets(float a, float y) { float q = Mathf.Repeat(a * 12 / (2 * Mathf.PI) + .5f, 1) - .5f, flat = (Mathf.Cos(Mathf.PI / 12) / Mathf.Cos(q * 2 * Mathf.PI / 12) - 1) * .040f; return flat * Mathf.Clamp01((y - .006f) / .006f) * Mathf.Clamp01((.056f - y) / .010f); }
        /// The toe of the boot, and its heel.
        static float Boot(float a, float y) { float front = Mathf.Max(0, Mathf.Cos(a)), low = Mathf.Clamp01((.044f - y) / .030f); low = low * low * (3 - 2 * low); float sole = y < .006f ? .94f : 1; return (.046f * Mathf.Pow(front, 3.2f) * low * sole) - (y > .003f && y < .010f ? .0012f : 0); }
        /// A face cut into the ice: brow, eyes, nose, a mouth with teeth; two bands of rope.
        static float Tiki(float a, float y)
        {
            float x = Mathf.Repeat(a + Mathf.PI / 2 + Mathf.PI, 2 * Mathf.PI) - Mathf.PI, h = y * 1000, d = 0; float Hole(float cx, float cy, float rx, float ry) { float q = (x - cx) * (x - cx) / (rx * rx) + (h - cy) * (h - cy) / (ry * ry); return Mathf.Clamp01((1.25f - q) * 2.2f); }
            d -= .0062f * Mathf.Max(Hole(-.42f, 82, .24f, 9), Hole(.42f, 82, .24f, 9)); d += .0026f * Mathf.Max(Hole(-.42f, 81, .10f, 3.6f), Hole(.42f, 81, .10f, 3.6f)); d += .0034f * Hole(0, 97, .86f, 3.4f) + .0042f * Hole(0, 68, .15f, 11);
            float mouth = Hole(0, 42, .62f, 9); d -= .0050f * mouth; d += .0034f * mouth * Mathf.Clamp01(Mathf.Cos(x * 21) * 3) * Mathf.Clamp01((Mathf.Abs(h - 42) - 2.2f) * .8f);
            foreach (float band in new[] { 14f, 113f }) d += .0014f * Mathf.Clamp01(1.4f - Mathf.Abs(h - band) / 3) * (.7f + .3f * Mathf.Sin(a * 24 + h)); return d;
        }
        internal static readonly GlassShape[] All =
        {
            new GlassShape("Coupe", .1385f, new float[] { 0, .2f, 0, 34, 1.2f, 36.5f, 3, 33, 6.5f, 15, 12, 6.6f, 22, 4.6f, 60, 3.8f, 88, 4.4f, 96, 7.2f, 100.5f, 15, 106, 26, 113, 36.8f, 122, 44.8f, 134, 49, 148, 50.2f }, new float[] { 100, 0, 101, 10.5f, 105, 20.5f, 112, 32.5f, 121.5f, 42.5f, 134, 47.4f, 148.8f, 48.9f }),
            new GlassShape("Highball", .1290f, new float[] { 0, .2f, 0, 28.5f, 1.6f, 30.6f, 10, 31.4f, 60, 32.2f, 151, 33.7f }, new float[] { 12, 0, 12.3f, 23.5f, 14.5f, 27.5f, 20, 29, 60, 30.2f, 151.8f, 32.2f }),
            new GlassShape("Flute", .1980f, new float[] { 0, .2f, 0, 32, 1.2f, 34.5f, 3, 31, 6.5f, 12, 12, 5.5f, 22, 4.2f, 78, 4, 88, 6.5f, 100, 13.5f, 125, 21.5f, 160, 25.2f, 200, 24.8f, 225, 23.6f }, new float[] { 92, 0, 93.5f, 5, 100, 10.5f, 125, 19.6f, 160, 23.5f, 200, 23.2f, 225.8f, 22.1f }),
            new GlassShape("Punch cup", .0500f, new float[] { 0, .2f, 0, 22, 1.5f, 24, 4, 23.5f, 10, 30, 25, 41.5f, 45, 45.5f, 72, 46.2f }, new float[] { 8.5f, 0, 9, 14, 13, 24.5f, 25, 38.5f, 45, 43, 72.8f, 44 }),
            new GlassShape("Nick and nora", .1400f, new float[] { 0, .2f, 0, 32.5f, 1.2f, 35, 3, 31.5f, 6.5f, 13.5f, 12, 6, 22, 4.2f, 70, 3.8f, 82, 5.5f, 89, 12.5f, 97, 22.5f, 112, 30.5f, 130, 32.5f, 155, 31.8f }, new float[] { 86, 0, 87, 7, 91, 13.5f, 98, 20.5f, 112, 28.4f, 130, 30.8f, 155.8f, 30.4f }),
            new GlassShape("Hurricane", .1740f, new float[] { 0, .2f, 0, 34.5f, 1.5f, 37, 3.5f, 33.5f, 8, 15, 14, 8.5f, 22, 9.5f, 32, 20, 50, 33.5f, 75, 37.5f, 105, 32.5f, 135, 27.5f, 165, 30, 205, 36.5f }, new float[] { 26, 0, 27, 8, 34, 18.5f, 51, 31.2f, 75, 35.3f, 105, 30.4f, 135, 25.4f, 165, 28, 205.8f, 34.8f }),
            new GlassShape("Tumbler", .0640f, new float[] { 0, .2f, 0, 35, 1.8f, 38.2f, 10, 39.8f, 50, 41.4f, 88, 43 }, new float[] { 13.5f, 0, 13.8f, 28.5f, 16.5f, 34, 23, 36.6f, 50, 38.5f, 88.8f, 40.9f }, Facets),
            new GlassShape("Copper mug", .0760f, new float[] { 0, .2f, 0, 34, 2, 36.5f, 10, 38.5f, 45, 41.5f, 85, 40.5f }, new float[] { 4, 0, 4.5f, 30, 10, 36.5f, 45, 39.7f, 85.8f, 38.8f }, (a, y) => -.0013f * Mathf.Max(0, Mathf.Sin(a * 11 + 2 * Mathf.Sin(y * 130)) * Mathf.Sin(y * 260 + 2 * Mathf.Sin(a * 4))), true),
            new GlassShape("Glass boot", .1220f, new float[] { 0, .2f, 0, 25, 2, 27, 8, 26.5f, 12, 27.5f, 40, 27, 62, 25.5f, 95, 28, 138, 32.5f }, new float[] { 8, 0, 8.5f, 20, 14, 25, 40, 25, 62, 23.6f, 95, 26, 138.8f, 30.8f }, Boot, true),
            new GlassShape("Tiki of ice", .1060f, new float[] { 0, .2f, 0, 33, 3, 37, 30, 39.5f, 70, 40.5f, 110, 38.5f, 125, 37 }, new float[] { 16, 0, 16.5f, 24, 22, 28.5f, 70, 30.5f, 125.8f, 29 }, Tiki),
            new GlassShape("Round mug", .0600f, new float[] { 0, .2f, 0, 23, 1.5f, 26, 5, 30, 16, 38.5f, 32, 43, 48, 42.5f, 62, 39.8f, 76, 38.8f }, new float[] { 5.5f, 0, 6, 16, 10, 26, 18, 35, 32, 40.2f, 48, 39.8f, 62, 37.2f, 76.8f, 36.6f }),
            new GlassShape("Sling", .1600f, new float[] { 0, .2f, 0, 27, 1.2f, 29.5f, 3.5f, 26, 8, 10.5f, 13, 7.5f, 18, 11, 27, 19, 46, 24, 90, 26.5f, 140, 28.5f, 186, 30.5f }, new float[] { 21, 0, 22, 7.5f, 29, 16.5f, 47, 21.8f, 90, 24.5f, 140, 26.5f, 186.8f, 28.8f }),
        };

        /// The glass as one closed body: outer wall, rim, and a lid over the opening (uv.x = 1).
        internal Mesh Body(int sides, int rows)
        {
            var k = new ShapeKit(); var line = ShapeKit.Smooth(outline, rows); if (!Solid) { k.Turn(line, sides, 0, bump); Rim(k, line, sides); } Lid(k, sides);
            if (Name == "Punch cup") Handle(k, .0425f, .014f, .058f, .0032f, .020f); if (Name == "Round mug") Handle(k, .0400f, .017f, .062f, .0036f, .021f); return k.Done(Name);
        }
        /// The outside, the rim and the inner wall of one that light does not go through.
        internal Mesh Shell(int sides, int rows)
        {
            var k = new ShapeKit(); var line = ShapeKit.Smooth(outline, rows); k.Turn(line, sides, 0, bump); Rim(k, line, sides); var wall = ShapeKit.Smooth(hollow, 24); Array.Reverse(wall); k.Turn(wall, sides, 0);
            if (Name == "Copper mug") Handle(k, .0395f, .016f, .072f, .0036f, .027f); return k.Done(Name + " shell");
        }
        void Rim(ShapeKit k, Vector2[] line, int sides) { float r0 = line[line.Length - 1].y, r1 = hollow[hollow.Length - 1].y, y = line[line.Length - 1].x, half = (r0 - r1) / 2; var o = new Vector2[8]; for (int i = 0; i < 8; i++) { float q = i * Mathf.PI / 7; o[i] = new Vector2(y + Mathf.Sin(q) * half * 1.1f, r1 + half + Mathf.Cos(q) * half); } k.Turn(o, sides, 0); }
        void Lid(ShapeKit k, int sides) { var o = new Vector2[5]; for (int i = 0; i < 5; i++) o[i] = new Vector2(Top - .0002f, hollow[hollow.Length - 1].y * new[] { 1, .75f, .5f, .25f, .002f }[i]); k.Turn(o, sides, 1); }
        static void Handle(ShapeKit k, float at, float low, float high, float thick, float reach) { var way = new Vector3[22]; for (int i = 0; i < 22; i++) { float q = i / 21f * Mathf.PI; way[i] = new Vector3(at + Mathf.Pow(Mathf.Max(0, Mathf.Sin(q)), .7f) * reach - .0015f, Mathf.Lerp(low, high, .5f - .5f * Mathf.Cos(q)), 0); } k.Tube(way, t => thick * (1 + .35f * Mathf.Abs(t * 2 - 1)), 10); }

        /// The body of the flame on the foam: two hulls, one in the other. uv.y: way run from its foot.
        internal Mesh Flame()
        {
            var k = new ShapeKit(); float y = Level + .0085f, r = hollow[hollow.Length - 1].y * .70f;
            foreach (float s in new[] { 1, .58f }) k.Turn(ShapeKit.Smooth(new[] { new Vector2(y, r * s), new Vector2(y + .010f, r * s * 1.02f), new Vector2(y + .024f, r * s * .74f), new Vector2(y + .040f * (1.25f - .25f * s), r * s * .36f), new Vector2(y + .054f * (1.3f - .3f * s), .0008f) }, 22), 40, 0); return k.Done(Name + " flame");
        }
        /// Mist of dry ice: three sheets from the drink over the rim and down onto the counter. uv: which sheet, way run (m).
        internal Mesh Mist(int sides)
        {
            var k = new ShapeKit(); float[] off = { .0020f, .0055f, .0105f }; float rim = hollow[hollow.Length - 1].y;
            for (int s = 0; s < 3; s++)
            {
                float o = off[s]; var p = new List<Vector2> { new Vector2(Level + o * .6f, .002f), new Vector2(Level + o, rim * .6f), new Vector2(Level + .004f + o, rim * .90f), new Vector2(Top - .004f + o * .6f, rim - .0035f), new Vector2(Top + .003f + o * .7f, (rim + Outer) / 2) };
                for (int i = 0; i < 9; i++) { float y = Mathf.Lerp(Top - .004f, .016f, i / 8f); p.Add(new Vector2(y, OuterAt(y) + .0015f + o)); }
                p.Add(new Vector2(.0085f + o * .5f, Outer + .013f + o)); p.Add(new Vector2(.0040f + o * .55f, Outer + .034f + o)); p.Add(new Vector2(.0030f + o * .45f, Outer + .072f)); p.Add(new Vector2(.0022f + o * .3f, Outer + .125f)); k.Turn(ShapeKit.Smooth(p.ToArray(), 90), sides, s / 2f);
            }
            return k.Done(Name + " mist");
        }
    }

    /// What stands in, on and beside the drink.
    internal static class Garnish
    {
        internal static Mesh Starfruit() { var k = new ShapeKit(); k.Slab(120, a => .0245f * (.52f + .48f * Mathf.Pow(Mathf.Abs(Mathf.Repeat(a * 5 / (2 * Mathf.PI), 1) - .5f) * 2, 1.25f)), .0048f); return k.Done("Starfruit"); }
        /// A snowflake of six arms, each with two pairs of twigs.
        internal static Mesh Flake()
        {
            var k = new ShapeKit(); for (int arm = 0; arm < 6; arm++) { var way = Quaternion.Euler(0, 0, arm * 60) * Vector3.up; k.Tube(new[] { Vector3.zero, way * .010f, way * .021f }, t => .0013f * (1.1f - .5f * t), 6);
                foreach (float at in new[] { .009f, .015f }) foreach (int s in new[] { -1, 1 }) { var from = way * at; k.Tube(new[] { from, from + Quaternion.Euler(0, 0, s * 55) * way * (.0095f - at * .3f) }, t => .0010f * (1 - .4f * t), 6); } } return k.Done("Flake");
        }
        /// A clock's minute hand of gilded brass: long, with a ring and a slender tip.
        internal static Mesh Hand()
        {
            var k = new ShapeKit(); k.Tube(new[] { new Vector3(0, 0, 0), new Vector3(0, .10f, 0), new Vector3(0, .196f, 0) }, t => .0013f - .0003f * t, 8); var ring = new Vector3[25]; for (int i = 0; i < 25; i++) { float a = i * Mathf.PI / 12; ring[i] = new Vector3(Mathf.Sin(a) * .0085f, .2045f - Mathf.Cos(a) * .0085f, 0); } k.Tube(ring, t => .0015f, 8);
            k.Tube(new[] { new Vector3(0, .213f, 0), new Vector3(0, .222f, 0), new Vector3(0, .252f, 0) }, t => t < .4f ? .0030f : .0030f * (1 - t) + .0001f, 8); k.Tube(new[] { new Vector3(0, -.004f, 0), new Vector3(0, .001f, 0), new Vector3(0, .006f, 0) }, t => .0036f * Mathf.Sin(Mathf.PI * Mathf.Clamp(t, .08f, .92f)), 10); return k.Done("Clock hand");
        }
        internal static Mesh LilyPad() { var k = new ShapeKit(); var p = new Vector3[12, 49]; for (int j = 0; j < 12; j++) for (int i = 0; i < 49; i++) { float r = Mathf.Max(j / 11f, .02f), a = .16f + i / 48f * (2 * Mathf.PI - .32f), w = Mathf.Sin(9 * a); p[j, i] = new Vector3(Mathf.Cos(a) * .015f * r * (1 + .03f * w * r), .0011f * r * r * r * r + .0004f * w * r * r, Mathf.Sin(a) * .015f * r * (1 + .03f * w * r)); } k.Leaf(p, (j, i) => new Vector2(j / 11f, i / 48f)); return k.Done("Lily pad"); }
        internal static Mesh LilyFlower()
        {
            var k = new ShapeKit(); int[] n = { 8, 7, 5 }; float[] lean = { .55f, .95f, 1.25f }, lengths = { .0088f, .0078f, .0060f };
            for (int ring = 0; ring < 3; ring++) for (int q = 0; q < n[ring]; q++) { var turn = Quaternion.Euler(0, -360f * (q + ring * .5f) / n[ring], 0); var p = new Vector3[8, 7]; for (int j = 0; j < 8; j++) for (int i = 0; i < 7; i++) { float s = j / 7f, t = i / 3f - 1, wide = .0021f * Mathf.Pow(Mathf.Sin(Mathf.Clamp01(s * .92f + .08f) * Mathf.PI) + 1e-4f, .7f); p[j, i] = turn * new Vector3(.0004f + s * lengths[ring] * Mathf.Cos(lean[ring]), .0010f + s * lengths[ring] * Mathf.Sin(lean[ring]) - .0016f * s * s + .0010f * t * t * Mathf.Sin(s * Mathf.PI), t * wide); } k.Leaf(p, (j, i) => new Vector2(j / 7f, i / 6f)); } return k.Done("Lily flower");
        }
        /// Peel cut in a ribbon and twisted, rind outward.
        internal static Mesh Twist()
        {
            var k = new ShapeKit(); var p = new Vector3[70, 5]; for (int j = 0; j < 70; j++) { float t = j / 69f, a = t * Mathf.PI * 2 * 2.6f, r = .0085f - .003f * t; var mid = new Vector3(Mathf.Cos(a) * r, .044f * t, Mathf.Sin(a) * r); var across = (Vector3.up * .8f + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * .5f * Mathf.Sin(a * .5f)).normalized * .0036f * Mathf.Sin(Mathf.PI * Mathf.Clamp(t, .04f, .96f)); for (int i = 0; i < 5; i++) p[j, i] = mid + across * (i / 2f - 1); } k.Leaf(p, (j, i) => new Vector2(i / 4f, j / 69f)); return k.Done("Twist");
        }
        /// Ice knocked small, heaped over the rim.
        internal static Mesh Crushed(float reach, int many)
        {
            var k = new ShapeKit(); var rnd = new System.Random(12); float R() => (float)rnd.NextDouble();
            for (int n = 0; n < many; n++)
            {
                // A splinter: a box whose corners are knocked about, every face flat by itself.
                float d = Mathf.Sqrt(R()) * reach, a = R() * 6.283f, size = .0042f + .0042f * R(); var at = new Vector3(Mathf.Cos(a) * d, .011f * (1 - d * d / (reach * reach)) + .003f * R(), Mathf.Sin(a) * d); var turn = Quaternion.Euler(R() * 360, R() * 360, R() * 360);
                var c = new Vector3[8]; for (int i = 0; i < 8; i++) c[i] = at + turn * new Vector3(((i & 1) * 2 - 1) * size * (.55f + .5f * R()), ((i >> 1 & 1) * 2 - 1) * size * (.40f + .45f * R()), ((i >> 2 & 1) * 2 - 1) * size * (.55f + .5f * R()));
                foreach (var f in new[] { new[] { 0, 2, 1, 3 }, new[] { 4, 5, 6, 7 }, new[] { 0, 1, 4, 5 }, new[] { 2, 6, 3, 7 }, new[] { 0, 4, 2, 6 }, new[] { 1, 3, 5, 7 } }) k.Sheet(new[,] { { c[f[0]], c[f[1]] }, { c[f[2]], c[f[3]] } }, (j, i) => new Vector2(i, j), false);
            } return k.Done("Crushed ice");
        }
        internal static Mesh Band(float y, float r, float thick) { var k = new ShapeKit(); var way = new Vector3[41]; for (int i = 0; i < 41; i++) { float a = i % 40 * Mathf.PI / 20; way[i] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); } k.Tube(way, t => thick, 8); return k.Done("Band"); }
        internal static Mesh Mint() { var k = new ShapeKit(); for (int n = 0; n < 7; n++) { float size = n < 4 ? .017f : .010f; var turn = Quaternion.Euler(0, n * 97, 0) * Quaternion.Euler(0, 0, n < 4 ? 18 : 52); var p = new Vector3[9, 7]; for (int j = 0; j < 9; j++) for (int i = 0; i < 7; i++) { float s = j / 8f, t = i / 3f - 1, wide = size * .40f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp(s * .95f + .04f, 0, 1)), .8f) * (1 + .06f * Mathf.Sin(s * 40)); p[j, i] = turn * new Vector3(s * size, .002f * Mathf.Sin(s * 3) + .0016f * Mathf.Abs(t) - .004f * s * s + n * .0006f, t * wide); } k.Leaf(p, (j, i) => new Vector2(j / 8f, i / 6f)); } return k.Done("Mint"); }
        /// A marshmallow, plump as a pillow: four soft corners, thickest in the middle.
        internal static Mesh Pillow()
        {
            var k = new ShapeKit(); var p = new Vector3[17, 41]; for (int j = 0; j < 17; j++) for (int i = 0; i < 41; i++)
            {
                float up = (j / 16f - .5f) * Mathf.PI, a = i % 40 * Mathf.PI / 20, r = Mathf.Pow(Mathf.Max(Mathf.Cos(up), .0001f), .55f), x = Mathf.Cos(a), z = Mathf.Sin(a), square = Mathf.Pow(x * x * x * x + z * z * z * z, -.25f), corner = Mathf.Pow(Mathf.Abs(2 * x * z), 3);
                p[j, i] = new Vector3(.0150f * x * square * r, .0064f * Mathf.Sin(up) * (1 - .45f * corner * r), .0108f * z * square * r);
            }
            k.Sheet(p, (j, i) => new Vector2(i / 40f, j / 16f), true); return k.Done("Pillow");
        }
        /// Two closed eyes, lashes and all, to lie on the foam.
        internal static Mesh Eyes()
        {
            var k = new ShapeKit(); foreach (int s in new[] { -1, 1 })
            {
                Vector3 At(float t) => new(s * .0125f + t * .0068f, 0, -.0050f * (1 - t * t)); k.Tube(new[] { At(-1), At(-.5f), At(0), At(.5f), At(1) }, t => .00085f, 6);
                foreach (float t in new[] { -.75f, 0, .75f }) { var from = At(t); k.Tube(new[] { from, from + new Vector3(t * .0014f, 0, -.0026f) }, q => .00065f * (1 - .5f * q), 6); }
            } return k.Done("Eyes");
        }
        /// A very small alarm clock: the drum, two bells with their hammer, two feet; its face and its hands are pieces of their own.
        internal static Mesh Alarm()
        {
            var k = new ShapeKit(); k.Slab(48, a => .0118f, .0070f); foreach (int s in new[] { -1, 1 })
            {
                var way = Quaternion.Euler(0, 0, -s * 33) * Vector3.up; k.Tube(new[] { way * .0112f, way * .0128f, way * .0146f, way * .0160f, way * .0166f }, t => t < .1f ? .0008f : .0050f * Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow((t - .1f) / .92f, 2))), 14);
                var leg = Quaternion.Euler(0, 0, s * 150) * Vector3.up; k.Tube(new[] { leg * .0105f, leg * .0150f }, t => .0011f, 8);
            }
            k.Tube(new[] { new Vector3(0, .0112f, 0), new Vector3(0, .0158f, 0) }, t => .0008f, 6); k.Tube(new[] { new Vector3(-.0022f, .0160f, 0), new Vector3(0, .0163f, 0), new Vector3(.0022f, .0160f, 0) }, t => .0012f, 8); return k.Done("Alarm clock");
        }
        internal static Mesh AlarmFace() { var k = new ShapeKit(); k.Slab(48, a => .0098f, .0078f); return k.Done("Alarm face"); }
        internal static Mesh AlarmHands() { var k = new ShapeKit(); foreach (float z in new[] { -.0041f, .0041f }) { k.Tube(new[] { new Vector3(0, 0, z), new Vector3(0, .0072f, z) }, t => .0006f, 6); k.Tube(new[] { new Vector3(0, 0, z), new Vector3(z > 0 ? .0040f : -.0040f, .0024f, z) }, t => .0008f, 6); } return k.Done("Alarm hands"); }
        /// A petal of a rose: a shallow shell, its lip rolled outward.
        internal static Mesh Petal()
        {
            var k = new ShapeKit(); var p = new Vector3[11, 13]; for (int j = 0; j < 11; j++) for (int i = 0; i < 13; i++) { float s = j / 10f, t = i / 6f - 1, wide = .0135f * Mathf.Pow(Mathf.Sin(Mathf.PI * (.10f + .72f * s)), .8f); p[j, i] = new Vector3(t * wide, .0052f * t * t * (1 - .3f * s) + .0050f * s * s - .0040f * Mathf.Pow(s, 6), .0250f * s - .0125f); } k.Leaf(p, (j, i) => new Vector2(i / 12f, j / 10f)); return k.Done("Petal");
        }
        internal static Mesh Stick(float length, float thick) { var k = new ShapeKit(); k.Tube(new[] { Vector3.zero, Vector3.up * length * .5f, Vector3.up * length }, t => thick, 8); return k.Done("Stick"); }
        /// Paper stretched over eight ribs. uv.x: which field, uv.y: middle to edge.
        internal static Mesh Umbrella() { var k = new ShapeKit(); var p = new Vector3[8, 49]; for (int j = 0; j < 8; j++) for (int i = 0; i < 49; i++) { float r = Mathf.Max(j / 7f, .02f), a = i / 48f * 2 * Mathf.PI, sag = Mathf.Abs(Mathf.Sin(a * 4)); p[j, i] = new Vector3(Mathf.Cos(a) * .026f * r * (1 - .05f * sag * r), -.013f * r * r - .0016f * sag * r, Mathf.Sin(a) * .026f * r * (1 - .05f * sag * r)); } k.Leaf(p, (j, i) => new Vector2(i / 48f, j / 7f)); return k.Done("Umbrella"); }
        /// Grains of sugar round a rim.
        internal static Mesh Sugar(float y, float r) { var k = new ShapeKit(); var rnd = new System.Random(5); float R() => (float)rnd.NextDouble(); for (int n = 0; n < 420; n++) { float a = R() * 6.283f, s = .0005f + .0005f * R(); var at = new Vector3(Mathf.Cos(a) * (r + .0010f * (R() - .3f)), y - .0045f * R() * R() + .0006f, Mathf.Sin(a) * (r + .0010f * (R() - .3f))); var turn = Quaternion.Euler(R() * 360, R() * 360, 0); var p = new Vector3[3, 5]; for (int j = 0; j < 3; j++) for (int i = 0; i < 5; i++) { float q = i % 4 * Mathf.PI / 2; p[j, i] = at + turn * new Vector3(j == 1 ? Mathf.Cos(q) * s : Mathf.Cos(q) * s * .05f, (j - 1) * s, j == 1 ? Mathf.Sin(q) * s : Mathf.Sin(q) * s * .05f); } k.Sheet(p, (j, i) => Vector2.zero, true); } return k.Done("Sugar"); }
    }

    /// What garnish has on its skin, painted by rule: 96 by 96, multiplied with the colour of its part. Null: one colour is enough.
    internal static class GarnishPaint
    {
        internal const int Size = 96;
        static float Grain(int x, int y) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ h >> 13) * 1274126177; return ((h ^ h >> 16) & 1023) / 1023f; } }
        static float Soft(float u, float v, float cells) { u *= cells; v *= cells; int i = (int)Math.Floor(u), j = (int)Math.Floor(v); float f = u - i, g = v - j; f = f * f * (3 - 2 * f); g = g * g * (3 - 2 * g); return Mathf.Lerp(Mathf.Lerp(Grain(i, j), Grain(i + 1, j), f), Mathf.Lerp(Grain(i, j + 1), Grain(i + 1, j + 1), f), g); }
        static float Step(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }
        static Color Mix(Color a, Color b, float t) { t = Mathf.Clamp01(t); return new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t); }
        internal static Color[] Of(string name)
        {
            Func<float, float, Color> at = name switch { "Starfruit" => Starfruit, "Lily pad" => Pad, "Lily flower" => Petal, "Twist" => Peel, "Mint" => Mint, "Umbrella" => Paper, _ => null }; if (at == null) return null;
            var o = new Color[Size * Size]; for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++) o[y * Size + x] = at((x + .5f) / Size, (y + .5f) / Size); return o;
        }
        /// Flesh with light in it, a vein to each of the five tips, seeds round the middle, a waxy green edge.
        static Color Starfruit(float u, float v)
        {
            float x = (u - .5f) / .49f, y = (v - .5f) / .49f, r = Mathf.Sqrt(x * x + y * y), a = (float)Math.Atan2(y, x), turn = Mathf.Repeat(a * 5 / (2 * Mathf.PI) + 1, 1), ray = Mathf.Abs(turn - .5f) * 2; float edge = .52f + .48f * Mathf.Pow(ray, 1.25f), k = r / edge;
            var c = Mix(new Color(1, .97f, .62f), new Color(.97f, .86f, .30f), Step(.15f, .75f, k)); c = Mix(c, new Color(.66f, .70f, .16f), Step(.84f, .97f, k)); float side = Mathf.Abs(Mathf.Sin((turn < .5f ? turn : 1 - turn) * 2 * Mathf.PI / 5)) * r;
            c = Mix(c, new Color(1, 1, .86f), (1 - Step(.006f, .030f, side)) * Step(.10f, .25f, k) * .8f); c = Mix(c, new Color(1, 1, .84f), .30f * Soft(u, v, 34)); float sx = r - .27f, sy = Mathf.Abs(turn - .5f) * r * 1.2566f; float seed = sx * sx / (.075f * .075f) + sy * sy / (.030f * .030f); return Mix(c, new Color(.42f, .24f, .08f), 1 - Step(.75f, 1.25f, seed));
        }
        static Color Pad(float r, float a) { float vein = Mathf.Abs(Mathf.Repeat(a * 13, 1) - .5f) * 2; var c = Mix(new Color(1.0f, 1.0f, .62f), new Color(.62f, .92f, .60f), Step(0, .8f, r)); c = Mix(c, new Color(1.5f, 1.45f, .95f), (1 - Step(.02f, .16f + .10f * r, 1 - vein)) * .55f); return Mix(c, new Color(1.3f, .55f, .55f), Step(.93f, 1, r) * .6f); }
        static Color Petal(float s, float t) { var c = Mix(new Color(1, .86f, .40f), new Color(1, 1, 1), Step(.05f, .32f, s)); return Mix(c, new Color(1, .72f, .82f), Step(.62f, 1, s) * .55f + .10f * Mathf.Abs(Mathf.Sin(t * 34))); }
        /// Rind on one half, the white of the peel along its rims.
        static Color Peel(float u, float v) { float pith = Step(.36f, .50f, Mathf.Abs(u - .5f)); float pore = Step(.62f, .80f, Soft(u * .4f, v * 2.4f, 40)); return Mix(Mix(new Color(1, 1, 1), new Color(.80f, .72f, .60f), pore * .7f), new Color(1, 1.9f, 9), pith * .75f); }
        static Color Mint(float s, float t) { float mid = Mathf.Abs(t - .5f), vein = Mathf.Abs(Mathf.Repeat(s * 7 - mid * 5, 1) - .5f) * 2; var c = Mix(new Color(.86f, .94f, .80f), new Color(1.25f, 1.15f, 1.05f), Soft(s, t, 9)); c = Mix(c, new Color(1.9f, 1.55f, 1.5f), (1 - Step(.010f, .040f, mid)) * .7f); return Mix(c, new Color(1.6f, 1.35f, 1.25f), Step(.80f, .97f, vein) * .45f); }
        /// Paper in eight fields, every other one lighter, a painted ring of flowers, the ribs shining through.
        static Color Paper(float a, float r) { float f = a * 8, rib = Mathf.Abs(Mathf.Repeat(f + .5f, 1) - .5f); var c = ((int)f & 1) == 0 ? new Color(1, 1, 1) : new Color(1.02f, 2.6f, 2.1f); float fx = (Mathf.Repeat(f, 1) - .5f) * r * 1.6f, fy = r - .66f, d = Mathf.Sqrt(fx * fx + fy * fy), petals = .085f + .035f * Mathf.Cos(5 * (float)Math.Atan2(fy, fx)); if (d < petals) c = d < .028f ? new Color(1.05f, 2.7f, .9f) : new Color(1.05f, 3.0f, 2.3f); if (d < petals && ((int)f & 1) == 1 && d >= .028f) c = new Color(.95f, .55f, .75f); c = Mix(c, new Color(.45f, .35f, .30f), 1 - Step(.02f, .05f, rib)); return Mix(c, new Color(1.05f, 2.5f, 1.0f), Step(.93f, .97f, r)); }
    }

    /// What belongs to each of the ten besides its glass and its drink. Studio and game put the same parts at the same places.
    internal static class CocktailDress
    {
        internal delegate void Part(string name, Func<Mesh> mesh, Color colour, float smooth, float metal, Color glow, Vector3 at, Quaternion turn, float size);
        internal static void Put(int kind, Part part)
        {
            var g = CocktailLook.Glass(kind); var none = Quaternion.identity; var dark = Color.black;
            switch (kind)
            {
                                case CocktailLook.Aurora: part("Starfruit", Garnish.Starfruit, new Color(.93f, .86f, .22f), .72f, 0, new Color(.10f, .095f, .012f), new Vector3(.0315f, .1560f, -.004f), Quaternion.Euler(0, 12, -9), 1); break;
                case CocktailLook.Midnight: part("Clock hand", Garnish.Hand, new Color(.86f, .62f, .24f), .86f, 1, dark, new Vector3(-.006f, .0985f, .002f), Quaternion.Euler(4, 0, -6.5f), 1); break;
                case CocktailLook.SnowQueen: part("Flake", Garnish.Flake, new Color(.80f, .92f, 1), .90f, 0, new Color(.10f, .17f, .24f), new Vector3(.0300f, .1600f, -.004f), Quaternion.Euler(0, 14, 8), 1); break;
                case CocktailLook.Firebird: part("Sparkler", () => Garnish.Stick(.115f, .0011f), new Color(.30f, .30f, .32f), .5f, .8f, dark, new Vector3(.016f, .150f, .004f), Quaternion.Euler(0, 0, -11), 1); part("Red sugar", () => Garnish.Sugar(g.Top, .0358f), new Color(.92f, .20f, .10f), .8f, 0, dark, Vector3.zero, none, 1); break;
                case CocktailLook.Fog: var lily = new Vector3(.006f, g.Level + .0006f, -.008f); part("Lily pad", Garnish.LilyPad, new Color(.10f, .36f, .11f), .55f, 0, dark, lily, Quaternion.Euler(0, 205, 0), 1); part("Lily flower", Garnish.LilyFlower, new Color(.96f, .93f, .95f), .35f, 0, new Color(.13f, .11f, .13f), lily + new Vector3(.002f, .0005f, 0), none, 1.15f); break;
                case CocktailLook.Jazz: part("Copper mug", () => g.Shell(56, 40), new Color(.95f, .53f, .32f), .74f, 1, new Color(.045f, .018f, .008f), Vector3.zero, none, 1); part("Crushed ice", () => Garnish.Crushed(.0305f, 60), new Color(.90f, .96f, 1), .95f, 0, new Color(.23f, .27f, .31f), new Vector3(0, g.Level + .001f, 0), none, 1);
                    part("Twist", Garnish.Twist, new Color(1, .45f, .05f), .55f, 0, dark, new Vector3(.016f, g.Level + .010f, -.012f), Quaternion.Euler(12, 40, -16), 1); part("Mint", Garnish.Mint, new Color(.13f, .46f, .16f), .45f, 0, dark, new Vector3(-.012f, g.Level + .016f, -.004f), none, 1); break;
                case CocktailLook.MoonMilk: part("Glass boot", () => g.Shell(56, 52), new Color(.72f, .045f, .075f), .95f, 0, new Color(.085f, .004f, .008f), Vector3.zero, Quaternion.Euler(0, -20, 0), 1); part("Boot band", () => Garnish.Band(.1355f, .0335f, .0016f), new Color(.92f, .68f, .28f), .86f, 1, new Color(.03f, .02f, .006f), Vector3.zero, none, 1); part("Boot bow", () => Garnish.Starfruit(), new Color(.92f, .70f, .30f), .84f, 1, new Color(.03f, .02f, .006f), new Vector3(-.0115f, .112f, -.0282f), Quaternion.Euler(0, 22, 0), .36f); break;
                case CocktailLook.FiveMinutes: float foam = g.Level + .0078f; part("Pillow", Garnish.Pillow, new Color(1, .93f, .95f), .25f, 0, new Color(.20f, .17f, .20f), new Vector3(.006f, foam + .0030f, .0135f), Quaternion.Euler(-10, 16, 5), 1); part("Eyes", Garnish.Eyes, new Color(.20f, .10f, .24f), .2f, 0, dark, new Vector3(-.002f, foam, -.0095f), none, 1);
                    var stands = new Vector3(-.0290f, g.Top + .0115f, -.0225f); var turned = Quaternion.Euler(0, 24, 6); part("Alarm clock", Garnish.Alarm, new Color(.95f, .68f, .30f), .84f, .6f, new Color(.10f, .065f, .02f), stands, turned, 1); part("Alarm face", Garnish.AlarmFace, new Color(1, .97f, .88f), .4f, 0, new Color(.34f, .32f, .27f), stands, turned, 1); part("Alarm hands", Garnish.AlarmHands, new Color(.10f, .08f, .12f), .3f, 0, dark, stands, turned, 1); break;
                case CocktailLook.Pleasant: float rim = g.Inner[32] + .0009f; part("Neon rim", () => Garnish.Band(g.Top + .0012f, rim, .0013f), new Color(1, .36f, .70f), .6f, 0, new Color(1.5f, .16f, .70f), Vector3.zero, none, 1); part("Pink sugar", () => Garnish.Sugar(g.Top - .0008f, rim + .0012f), new Color(1, .62f, .80f), .8f, 0, new Color(.34f, .05f, .18f), Vector3.zero, none, 1);
                    part("Rose petal", Garnish.Petal, new Color(.84f, .04f, .16f), .35f, 0, new Color(.13f, .004f, .03f), new Vector3(.004f, g.Level + .0024f, -.003f), Quaternion.Euler(4, 32, 6), 1); break;
                case CocktailLook.Surprise: part("Umbrella stick", () => Garnish.Stick(.10f, .0009f), new Color(.80f, .62f, .38f), .3f, 0, dark, new Vector3(.010f, .085f, -.004f), Quaternion.Euler(-8, 0, -24), 1); part("Umbrella", Garnish.Umbrella, new Color(.95f, .32f, .42f), .25f, 0, dark, new Vector3(.0505f, .176f, -.0170f), Quaternion.Euler(-8, 0, -24), 1); break;
            }
        }
        /// Where the sparkler burns, in the glass's own measure.
        internal static readonly Vector3 Spark = new Vector3(.0382f, .263f, .004f);
    }

    /// How each of the twelve looks: the numbers the shader gets. The kinds are the world's (Server/src/bar.rs), 60 to 71.
    internal static class CocktailLook
    {
        internal const int First = 60, Count = 12, Star = 60, Aurora = 61, Midnight = 62, SnowFire = 63, SnowQueen = 64, Firebird = 65, Fog = 66, Jazz = 67, MoonMilk = 68, Surprise = 69, FiveMinutes = 70, Pleasant = 71;
        internal static GlassShape Glass(int kind) => GlassShape.All[Mathf.Clamp(kind - First, 0, Count - 1)];
        static void Set(Material m, Color low, float dl, Color mid, float dm, Color high, float dh, Vector4 glow, Vector4 state)
        { low.a = dl; mid.a = dm; high.a = dh; m.SetColor("_Low", low); m.SetColor("_Mid", mid); m.SetColor("_High", high); m.SetVector("_Glow", glow); m.SetVector("_State", state); }
        /// `own`: the look of its own that the world drew for it (0 to 255); `stars`: how well it was made (0 to 3); `stood`: seconds since.
        internal static void Paint(Material m, int kind, int own, int stars, float stood)
        {
            var g = Glass(kind); m.SetVector("_Hollow", new Vector4(g.Bottom, g.Top, g.Widest, g.Outer)); m.SetFloatArray("_Inner", g.Inner); m.SetVector("_Plane", new Vector4(0, 1, 0, g.Level)); m.SetVector("_Ice", Vector4.zero); m.SetVector("_Glitter", new Vector4(0, 1, 0, 1)); m.SetVector("_Foam", Vector4.zero); m.SetColor("_Glass", new Color(.97f, .99f, 1));
            // (Well made it is fuller; a plain one is still a good one.)
            float full = .82f + .06f * stars, seed = 1 + own * .37f;
            switch (kind)
            {
                case Star: Set(m, new Color(.62f, .84f, 1), 3, new Color(.76f, .92f, 1), 2.2f, new Color(.90f, .98f, 1), 1.6f, new Vector4(.10f, .22f, .38f, 0) * full, new Vector4(0, .10f, .13f, seed)); m.SetVector("_Ice", new Vector4(1, .0215f, .95f * full, -.0145f)); m.SetColor("_IceGlow", new Color(.62f, .88f, 1.05f)); m.SetVector("_Glitter", new Vector4(.20f, 1, 0, 1)); break;
                case Aurora: Set(m, new Color(.36f, .12f, .92f), 34, new Color(.10f, .42f, .86f), 26, new Color(.16f, .98f, .52f), 24, new Vector4(46 * full, 46 * full, 46 * full, .70f), new Vector4(0, .04f, 0, seed)); m.SetVector("_Glitter", new Vector4(.05f, .8f, 0, 1)); break;
                case Midnight: Set(m, new Color(.02f, .03f, .20f), 95, new Color(.03f, .07f, .42f), 80, new Color(.08f, .16f, .66f), 60, new Vector4(12, 13, 16, .24f), new Vector4(0, .55f, 0, seed)); m.SetVector("_Glitter", new Vector4(.20f, 1.9f, 1, 1.6f)); break;
                case SnowFire: Set(m, new Color(.80f, .90f, 1), 60, new Color(.88f, .95f, 1), 70, new Color(.95f, .98f, 1), 80, new Vector4(9, 13, 20, .30f), new Vector4(0, 0, .06f, seed)); m.SetVector("_Foam", new Vector4(.0085f, 0, seed, .30f)); m.SetVector("_Glitter", new Vector4(.08f, .7f, 0, .5f)); break;
                case SnowQueen: Set(m, new Color(.35f, .62f, .95f), 22, new Color(.55f, .80f, 1), 18, new Color(.80f, .94f, 1), 14, new Vector4(9, 13, 20, .32f), new Vector4(0, .04f, Mathf.Lerp(.45f, .95f, Mathf.Clamp01(stood / 45)), seed)); m.SetVector("_Glitter", new Vector4(.14f, .8f, 0, .7f)); break;
                case Firebird: Set(m, new Color(.92f, .05f, .03f), 46, new Color(1, .36f, .04f), 30, new Color(1, .78f, .16f), 20, new Vector4(5.5f, 4.6f, 4, .22f), new Vector4(0, .10f, 0, seed)); m.SetVector("_Glitter", new Vector4(.10f, 1, 1, 2)); break;
                case Fog: Set(m, new Color(.05f, .42f, .46f), 40, new Color(.10f, .66f, .52f), 32, new Color(.34f, .90f, .62f), 26, new Vector4(20, 20, 20, .34f), new Vector4(0, .35f, 0, seed)); m.SetVector("_Glitter", new Vector4(.05f, .8f, .6f, .5f)); break;
                case Jazz: Set(m, new Color(1, .34f, .02f), 60, new Color(1, .45f, .04f), 50, new Color(1, .60f, .10f), 40, new Vector4(2.4f, 2.4f, 2.4f, .10f), new Vector4(0, .30f, 0, seed)); break;
                case MoonMilk: Set(m, new Color(.93f, .92f, .98f), 160, new Color(.96f, .95f, 1), 160, new Color(1, .99f, 1), 160, new Vector4(1.2f, 1.2f, 1.6f, .05f), new Vector4(0, 0, 0, seed)); m.SetVector("_Foam", new Vector4(.0060f, 1 + own % 3, seed, .20f)); break;
                case FiveMinutes: Set(m, new Color(1, .66f, .16f), 70, new Color(.88f, .82f, 1), 72, new Color(.93f, .89f, 1), 80, new Vector4(13, 11.5f, 16, .34f), new Vector4(0, 0, 0, seed)); m.SetVector("_Foam", new Vector4(.0075f, 0, seed, 1.05f)); break;
                case Pleasant: Set(m, new Color(.66f, .01f, .06f), 44, new Color(.98f, .16f, .38f), 26, new Color(1, .52f, .76f), 17, new Vector4(11, 9, 11, .36f), new Vector4(0, .22f, 0, seed)); m.SetVector("_Glitter", new Vector4(.09f, 1, 0, 1.2f)); break;
                default:
                    float h = own / 255f; Color a = Color.HSVToRGB(h, .85f, .95f), b = Color.HSVToRGB(Mathf.Repeat(h + .14f, 1), .70f, 1), c = Color.HSVToRGB(Mathf.Repeat(h + .30f, 1), .55f, 1);
                    Set(m, a, 34, b, 28, c, 22, new Vector4(13 * full, 13 * full, 13 * full, .45f), new Vector4(0, .15f, .12f, seed)); m.SetVector("_Glitter", new Vector4(.12f, 1, own % 2, 1)); m.SetColor("_Glass", new Color(.80f, .91f, .97f)); break;
            }
        }
    }
}
