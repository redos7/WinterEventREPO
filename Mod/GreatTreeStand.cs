using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // What the great tree stands on and what it bears on its top: a round stage of old oak with brass, a low rail with velvet
    // ropes, a ring of lanterns, presents in wrapped paper, and the star. One mesh and one material (TreeSolid.shader): the
    // colour's fourth number says what a face is made of. Metres from the middle of the tree's foot, the stage's top is y = 0.
    internal static class GreatTreeStand
    {
        internal const float High = .42f, RailTall = .62f, StepHigh = .14f; internal const int Gates = 4; internal static readonly float StepDeep = Size("step"), Edge = Size("edge"); internal static readonly float Radius = Size("radius"), Rail = Size("rail"); internal static readonly int Posts = (int)Size("posts"), Boards = Mathf.RoundToInt(Radius * 9.5f);
        /// One of the plan's sizes.
        internal static float Size(string name) => (float)Plan[name];
        internal const byte Oak = 0, Brass = 40, Velvet = 80, Paper = 120, Satin = 160, Snow = 200, Glass = 240;

        internal sealed class Shape
        {
            internal readonly List<Vector3> V = new(), N = new(); internal readonly List<Vector4> U = new(); internal readonly List<Color32> C = new(); internal readonly List<int> T = new();
            /// `u`: metres along the grain and across it; what it is drawn with besides (paper: pattern, second colour).
            internal int Add(Vector3 p, Vector3 n, Vector4 u, Color c, byte of) { V.Add(p); N.Add(n); U.Add(u); Color32 q = c; q.a = of; C.Add(q); return V.Count - 1; }
            internal void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color paint, byte of, float along, float across, float z = 0, float w = 0)
            {
                var n = Vector3.Cross(b - a, d - a).normalized; int i = Add(a, n, new Vector4(0, 0, z, w), paint, of); Add(b, n, new Vector4(along, 0, z, w), paint, of); Add(c, n, new Vector4(along, across, z, w), paint, of); Add(d, n, new Vector4(0, across, z, w), paint, of); T.Add(i); T.Add(i + 1); T.Add(i + 2); T.Add(i); T.Add(i + 2); T.Add(i + 3);
            }
            /// A box with its edges broken, so that brass, varnish and paper catch the light there.
            internal void Box(Vector3 at, Quaternion q, Vector3 half, float edge, Color paint, byte of, float z = 0, float w = 0)
            {
                Vector3 P(float x, float y, float s) => at + q * new Vector3(x, y, s); var h = half; float e = Mathf.Min(edge, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * .5f);
                for (int axis = 0; axis < 3; axis++) for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 X = axis == 0 ? Vector3.up : axis == 1 ? Vector3.forward : Vector3.right, Y = axis == 0 ? Vector3.forward : axis == 1 ? Vector3.right : Vector3.up, Z = axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward;
                    float hx = Mathf.Abs(Vector3.Dot(X, h)), hy = Mathf.Abs(Vector3.Dot(Y, h)), hz = Mathf.Abs(Vector3.Dot(Z, h)); Vector3 C3(float a, float b, float c) { var l = X * a + Y * b + Z * c; return P(l.x, l.y, l.z); }
                    float a1 = hx - e, b1 = hy - e; if (side > 0) Quad(C3(-a1, -b1, hz), C3(a1, -b1, hz), C3(a1, b1, hz), C3(-a1, b1, hz), paint, of, 2 * a1, 2 * b1, z, w); else Quad(C3(-a1, b1, -hz), C3(a1, b1, -hz), C3(a1, -b1, -hz), C3(-a1, -b1, -hz), paint, of, 2 * a1, 2 * b1, z, w);
                    // Each edge once: between this face and the next axis's.
                    for (int other = -1; other <= 1; other += 2) { var p0 = C3(-a1, other * b1, side * hz); var p1 = C3(a1, other * b1, side * hz); var p2 = C3(a1, other * hy, side * (hz - e)); var p3 = C3(-a1, other * hy, side * (hz - e)); if (side * other > 0) Quad(p0, p1, p2, p3, paint, of, 2 * a1, e, z, w); else Quad(p3, p2, p1, p0, paint, of, 2 * a1, e, z, w); }
                }
            }
            /// Something turned: (radius, height) from below upwards round `up`.
            internal void Turned(Vector3 at, Quaternion q, int sides, Color paint, byte of, params (float r, float y)[] line)
            {
                int start = V.Count; for (int k = 0; k < line.Length; k++)
                {
                    var a = line[Mathf.Max(0, k - 1)]; var b = line[Mathf.Min(line.Length - 1, k + 1)]; var slope = new Vector2(b.y - a.y, a.r - b.r).normalized; if (slope == Vector2.zero) slope = Vector2.right;
                    for (int s = 0; s <= sides; s++) { float w = s * Mathf.PI * 2 / sides; var o = new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w)); Add(at + q * (o * line[k].r + Vector3.up * line[k].y), q * (o * slope.x + Vector3.up * slope.y), new Vector4(line[k].y, w * .1f, 0, 0), paint, of); }
                }
                for (int k = 0; k + 1 < line.Length; k++) for (int s = 0; s < sides; s++) { int i = start + k * (sides + 1) + s, j = i + sides + 1; T.Add(i); T.Add(j); T.Add(i + 1); T.Add(i + 1); T.Add(j); T.Add(j + 1); }
            }
            /// A round cord along points.
            internal void Cord(Vector3[] p, float r, int sides, Color paint, byte of)
            {
                int start = V.Count; float run = 0; for (int k = 0; k < p.Length; k++) { var way = (p[Mathf.Min(p.Length - 1, k + 1)] - p[Mathf.Max(0, k - 1)]).normalized; var x = Vector3.Cross(way, Vector3.up).normalized; if (x == Vector3.zero) x = Vector3.right; var y = Vector3.Cross(x, way); if (k > 0) run += (p[k] - p[k - 1]).magnitude; for (int s = 0; s <= sides; s++) { float w = s * Mathf.PI * 2 / sides; var o = x * Mathf.Cos(w) + y * Mathf.Sin(w); Add(p[k] + o * r, o, new Vector4(run, w * r, 0, 0), paint, of); } }
                for (int k = 0; k + 1 < p.Length; k++) for (int s = 0; s < sides; s++) { int i = start + k * (sides + 1) + s, j = i + sides + 1; T.Add(i); T.Add(i + 1); T.Add(j); T.Add(i + 1); T.Add(j + 1); T.Add(j); }
            }
            /// (uv1 and uv2 say on which bough something hangs. They must be there and empty for what stands: a missing channel is not read as nothing.)
            internal Mesh Bake(string name) { var m = new Mesh { name = name, indexFormat = V.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(V); m.SetNormals(N); m.SetUVs(0, U); m.SetUVs(1, new Vector4[V.Count]); m.SetUVs(2, new Vector2[V.Count]); m.SetColors(C); m.SetTriangles(T, 0); m.RecalculateBounds(); return m; }
        }

        static readonly Color oak = new Color(.36f, .215f, .115f), brass = new Color(.86f, .60f, .24f), red = new Color(.46f, .025f, .040f), white = new Color(.80f, .86f, .95f), flame = new Color(1f, .62f, .24f);
        static float Hash(float p) => GreatTreeLook.GreatHash(p);
        /// True where one walks up: four gates, and the landing of the basket on the rope.
        internal static bool Gate(float a) { float q = Mathf.Repeat(a / (Mathf.PI / 2) + .5f, 1) - .5f; return Mathf.Abs(q) * (Mathf.PI / 2) * Rail < .82f || Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, Size("hoist"))) * Mathf.Deg2Rad * Rail < .80f; }

        internal static IEnumerator Build(Shape s)
        {
            // The floor: two rings of boards round the trunk's collar, no two of one colour, a dark joint between them.
            float[] rings = { .50f, Radius * .395f, Radius * .695f, Radius - .10f };
            for (int r = 0; r + 1 < rings.Length; r++)
            {
                int n = new[] { 14, Boards * 13 / 20, Boards }[r]; for (int k = 0; k < n; k++)
                {
                    float a = (k + .5f + r * .31f) * Mathf.PI * 2 / n, half = Mathf.PI / n; float gap = .006f; Vector3 P(float rad, float off, float y) { float w = a + off * (half - gap / rad); return new Vector3(Mathf.Cos(w) * rad, y, Mathf.Sin(w) * rad); }
                    var paint = oak * (.74f + .42f * Hash(k * 3.7f + r * 41)); float up = .004f * Hash(k * 9.1f + r); s.Quad(P(rings[r] + .006f, -1, up), P(rings[r] + .006f, 1, up), P(rings[r + 1] - .006f, 1, up), P(rings[r + 1] - .006f, -1, up), paint, Oak, half * 2 * rings[r + 1], rings[r + 1] - rings[r], 1, Hash(k + r * 77));
                }
                yield return null;
            }
            s.Turned(Vector3.down * .02f, Quaternion.identity, 64, oak * .12f, Oak, (Radius - .02f, 0), (.40f, 0));                                                                  // what one sees through the joints
            foreach (float r in new[] { rings[1], rings[2] }) s.Turned(Vector3.zero, Quaternion.identity, 72, brass, Brass, (r + .035f, .001f), (r + .028f, .0075f), (r - .028f, .0075f), (r - .035f, .001f));
            // Its side: a skirt of upright boards between two mouldings, a band of brass, snow blown up against it.
            for (int k = 0; k < 96; k++) { float a = k * Mathf.PI * 2 / 96, b = (k + .965f) * Mathf.PI * 2 / 96, r = Radius - .05f; var p = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r); var q = new Vector3(Mathf.Cos(b) * r, 0, Mathf.Sin(b) * r); s.Quad(q + Vector3.down * High, p + Vector3.down * High, p + Vector3.down * .05f, q + Vector3.down * .05f, oak * (.58f + .3f * Hash(k * 1.9f)), Oak, .33f, High, 0, Hash(k * 5.5f)); }
            s.Turned(Vector3.zero, Quaternion.identity, 96, oak * .95f, Oak, (Radius - .06f, -.075f), (Radius + .015f, -.070f), (Radius + .035f, -.035f), (Radius + .015f, -.004f), (Radius - .11f, 0));
            s.Turned(Vector3.zero, Quaternion.identity, 96, brass, Brass, (Radius - .045f, -.170f), (Radius - .020f, -.165f), (Radius - .020f, -.115f), (Radius - .045f, -.110f));
            // Two steps that run all the way round, of boards laid across, their noses bound in brass: nothing juts out into the square.
            for (int k = 0; k < 2; k++)
            {
                float top = -High + StepHigh * (2 - k), inner = Radius + StepDeep * k - .02f, outer = Radius + StepDeep * (k + 1); int n = 44 + k * 4; for (int i = 0; i < n; i++)
                {
                    float a = i * Mathf.PI * 2 / n, b = (i + .985f) * Mathf.PI * 2 / n; Vector3 P(float w, float r, float y) => new Vector3(Mathf.Cos(w) * r, y, Mathf.Sin(w) * r); var paint = oak * (.70f + .34f * Hash(i * 2.9f + k * 31));
                    s.Quad(P(a, inner, top), P(b, inner, top), P(b, outer, top), P(a, outer, top), paint, Oak, .6f, StepDeep, 0, Hash(i + k * 9)); s.Quad(P(b, outer - .012f, top - StepHigh), P(a, outer - .012f, top - StepHigh), P(a, outer - .012f, top), P(b, outer - .012f, top), paint * .72f, Oak, .6f, StepHigh, 0, Hash(i * 3 + k));
                }
                s.Turned(Vector3.zero, Quaternion.identity, 88, brass, Brass, (outer - .014f, top - .026f), (outer + .004f, top - .022f), (outer + .004f, top + .001f), (outer - .030f, top + .004f)); yield return null;
            }
            // The rail: turned posts with brass caps, velvet ropes that sag between them, a lantern on every second.
            for (int k = 0; k < Posts; k++)
            {
                float a = (k + .5f) * Mathf.PI * 2 / Posts; Vector3 At(float w, float y) => new Vector3(Mathf.Cos(w) * Rail, y, Mathf.Sin(w) * Rail); if (Gate(a)) continue;
                s.Turned(At(a, 0), Quaternion.identity, 12, oak * .82f, Oak, (.062f, 0), (.062f, .05f), (.040f, .075f), (.048f, .18f), (.034f, .30f), (.044f, .44f), (.036f, RailTall - .08f), (.052f, RailTall - .05f)); s.Turned(At(a, RailTall - .05f), Quaternion.identity, 14, brass, Brass, (.056f, 0), (.060f, .014f), (.044f, .024f), (.022f, .034f), (.040f, .058f), (.042f, .080f), (.028f, .100f), (0, .108f));
                float b = (k + 1.5f) * Mathf.PI * 2 / Posts; if (!Gate(b) && !Gate((a + b) / 2)) { var rope = new Vector3[11]; for (int q = 0; q < 11; q++) { float t = q / 10f; rope[q] = At(Mathf.Lerp(a, b, t), RailTall - .09f - .17f * 4 * t * (1 - t)); } s.Cord(rope, .024f, 8, red, Velvet); foreach (var end in new[] { rope[0], rope[10] }) s.Turned(end + Vector3.down * .03f, Quaternion.identity, 10, brass, Brass, (.020f, 0), (.032f, .012f), (.032f, .045f), (.020f, .058f)); }
                if (k % 2 == 0) Lantern(s, At(a, RailTall + .055f), 1.35f);
            }
            yield return null;
            // A collar of red velvet round the foot of the trunk, in folds.
            { const int folds = 72; int start = s.V.Count; for (int r = 0; r < 4; r++) for (int k = 0; k <= folds; k++) { float a = k * Mathf.PI * 2 / folds, wave = Mathf.Sin(a * 12), rad = new[] { .42f, .74f, 1.10f, 1.34f }[r] + wave * .028f * r, y = new[] { .40f, .24f, .075f, .014f }[r] + (1 + wave) * .012f * r; var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); s.Add(o * rad + Vector3.up * y, (o * (.55f + .25f * Mathf.Cos(a * 12)) + Vector3.up).normalized, new Vector4(a, r * .4f, 0, 0), red, Velvet); } for (int r = 0; r < 3; r++) for (int k = 0; k < folds; k++) { int i = start + r * (folds + 1) + k, j = i + folds + 1; s.T.Add(i); s.T.Add(i + 1); s.T.Add(j); s.T.Add(i + 1); s.T.Add(j + 1); s.T.Add(j); } }
            // Presents: a wide ring of them, large ones to sit on, small ones leaning against those.
            // (In the game they are a mesh of their own, one can open them: GreatTreePresents.cs.)
            if (!PresentsApart) foreach (var p in Presents()) Present(s, p); yield return null;
            GreatTreeOrnaments.Heaps(s); yield return null;
            Wall(s); Rim(s); yield return null;
        }

        /// The plan's `rim`, in degrees: but no post in the bench that was carried to the rim (the plan has one there).
        static IEnumerable<float> RimPosts()
        {
            float r = Edge + Size("clear") + .22f; foreach (var w in Plan["rim"]) { float a = (float)w * Mathf.Deg2Rad; var at = new Vector2((float)Plan["at"][0] + Mathf.Cos(a) * r, (float)Plan["at"][2] + Mathf.Sin(a) * r); bool free = true; foreach (var m in Plan["moved"]) if ((string)m[0] == "Grounds Bench" && (new Vector2((float)m[3], (float)m[4]) - at).sqrMagnitude < 1.2f * 1.2f) free = false; if (free) yield return (float)w; }
        }
        /// Lanterns on low posts round the open part of the rim, and jars of light in the snow along the ways that lead here.
        static void Rim(Shape s)
        {
            float r = Edge + Size("clear") + .22f; foreach (float w in RimPosts()) { float a = w * Mathf.Deg2Rad; var at = new Vector3(Mathf.Cos(a) * r, -High, Mathf.Sin(a) * r); s.Turned(at, Quaternion.identity, 10, oak * .85f, Oak, (.095f, 0), (.095f, .10f), (.060f, .14f), (.055f, .80f), (.075f, .84f), (.075f, .90f)); s.Turned(at + Vector3.up * .46f, Quaternion.identity, 12, brass, Brass, (.058f, 0), (.068f, .008f), (.068f, .040f), (.058f, .048f)); Lantern(s, at + Vector3.up * .90f); s.Turned(at, Quaternion.identity, 12, white, Snow, (.30f, -.01f), (.20f, .05f), (.10f, .085f), (.05f, .10f)); }
            foreach (var w in Plan["lights"]) { var at = new Vector3((float)w[0], -High, (float)w[1]); s.Turned(at, Quaternion.identity, 10, flame, Glass, (.050f, .03f), (.062f, .08f), (.058f, .15f), (.040f, .17f)); s.Turned(at, Quaternion.identity, 10, brass, Brass, (.044f, .165f), (.050f, .172f), (.050f, .19f), (.030f, .20f), (0, .202f)); s.Turned(at, Quaternion.identity, 12, white, Snow, (.17f, -.01f), (.12f, .035f), (.066f, .055f), (.055f, .03f)); }
        }
        /// The bank's snow is cut in small triangles along the round, and its ragged edge would hang out between the logs and in front of them:
        /// where the wall stands it ends in the middle of the logs. True for a corner that was drawn back.
        internal static bool Behind(ref Vector3 at)
        {
            float x = at.x - (float)Plan["at"][0], z = at.z - (float)Plan["at"][2], far = Mathf.Sqrt(x * x + z * z), logs = Edge + Size("clear") + .12f; if (far >= logs || far < 1) return false;
            int k = (int)(Mathf.Repeat(Mathf.Atan2(z, x) * Mathf.Rad2Deg, 360) / 5); bool wall = false; foreach (var w in Plan["wall"]) if ((int)w[0] == k) { wall = true; break; }
            if (!wall) return false; at.x += x / far * (logs - far); at.z += z / far * (logs - far); return true;
        }
        /// The railway's bank is held back from the square by a wall of upright logs, as high as the snow behind it, with a beam and a pillow of snow
        /// on top and a lantern on every third post. (The plan's `wall`: which five degrees, and how high over the plain.)
        static void Wall(Shape s)
        {
            float r = Edge + Size("clear"); var pine = new Color(.30f, .185f, .105f); foreach (var w in Plan["wall"])
            {
                int k = (int)w[0]; float top = (float)w[1] - High; bool arches = k * 5 >= 210 && k * 5 < 305; /* behind it the arcade of the train's tunnel opens to the tree: nothing of ours stands in its arches */ for (int q = 0; q < 6; q++)
                {
                    float a = (k * 5 + (q + .5f) * 5 / 6f) * Mathf.Deg2Rad, up = top + .07f * (Hash(k * 6 + q) - .5f), thick = .062f + .008f * Hash(k * 3.1f + q); var at = new Vector3(Mathf.Cos(a) * (r + .12f), 0, Mathf.Sin(a) * (r + .12f)); s.Turned(at, Quaternion.identity, 8, pine * (.72f + .5f * Hash(k * 11 + q * 1.7f)), Oak, (thick, -High - .05f), (thick * 1.03f, -High + .5f), (thick * .97f, up - .05f), (thick * .72f, up), (0, up + .012f));
                    if (!arches) s.Turned(at + new Vector3(0, up + .004f, 0), Quaternion.identity, 8, white, Snow, (thick * 1.5f, -.030f), (thick * 1.35f, .020f), (thick * .7f, .055f), (0, .065f));
                }
                var p = new Vector3[4]; for (int q = 0; q < 4; q++) { float a = (k * 5 + q * 5 / 3f) * Mathf.Deg2Rad; p[q] = new Vector3(Mathf.Cos(a) * (r + .045f), top - .20f, Mathf.Sin(a) * (r + .045f)); } s.Cord(p, .035f, 6, pine * 1.15f, Oak); if (top > .7f) { for (int q = 0; q < 4; q++) p[q].y = -High + .42f; s.Cord(p, .035f, 6, pine * 1.05f, Oak); }
                if (k % 3 == 0 && top > .5f && !arches) { float a = k * 5 * Mathf.Deg2Rad; var at = new Vector3(Mathf.Cos(a) * (r + .10f), 0, Mathf.Sin(a) * (r + .10f)); s.Turned(at, Quaternion.identity, 10, pine * .9f, Oak, (.085f, -High), (.085f, top + .10f), (.070f, top + .13f)); Lantern(s, at + Vector3.up * (top + .13f)); }
            }
        }

        /// Where the flames of all those lanterns are, and how large each is.
        internal static IEnumerable<(Vector3 At, float Big)> Lit()
        {
            for (int k = 0; k < Posts; k += 2) { float a = (k + .5f) * Mathf.PI * 2 / Posts; if (!Gate(a)) yield return (new Vector3(Mathf.Cos(a) * Rail, RailTall + .055f + .125f * 1.35f, Mathf.Sin(a) * Rail), 1.2f); }
            float r = Edge + Size("clear") + .22f; foreach (float w in RimPosts()) { float a = w * Mathf.Deg2Rad; yield return (new Vector3(Mathf.Cos(a) * r, -High + 1.025f, Mathf.Sin(a) * r), 1); } foreach (var w in Plan["lights"]) yield return (new Vector3((float)w[0], -High + .11f, (float)w[1]), .7f);
        }

        internal static bool PresentsApart;
        internal struct Gift { internal Vector3 At, Half; internal float Turn; internal int Paper, Seed; }
        static Newtonsoft.Json.Linq.JObject plan;
        /// Where it stands and what of it is solid (Server/data/great_tree.json, written by Authoring/GreatTree/solid.py): the world has the same file.
        internal static Newtonsoft.Json.Linq.JObject Plan { get { if (plan == null) { using var s = GreatTreeLook.Open("plan.json"); using var r = new System.IO.StreamReader(s); plan = Newtonsoft.Json.Linq.JObject.Parse(r.ReadToEnd()); } return plan; } }
        /// Where the presents lie; the eight large ones are boxes of that plan too.
        internal static List<Gift> Presents() { var list = new List<Gift>(); foreach (var p in Plan["presents"]) { float F(int k) => (float)p[k]; list.Add(new Gift { At = new Vector3(F(0), F(1), F(2)), Half = new Vector3(F(3), F(4), F(5)), Turn = F(6), Paper = (int)p[7], Seed = (int)p[8] }); } return list; }
        internal static readonly (Color ground, Color print, Color band)[] Papers = { (new Color(.52f, .030f, .045f), new Color(.92f, .72f, .36f), new Color(.92f, .68f, .28f)), (new Color(.045f, .20f, .125f), new Color(.90f, .88f, .80f), new Color(.70f, .05f, .06f)), (new Color(.86f, .80f, .68f), new Color(.62f, .06f, .07f), new Color(.60f, .04f, .06f)), (new Color(.055f, .115f, .30f), new Color(.86f, .90f, .98f), new Color(.80f, .84f, .92f)), (new Color(.78f, .53f, .20f), new Color(.98f, .92f, .78f), new Color(.10f, .28f, .17f)) };
        internal static float Pack(Color print) => Mathf.Floor(print.r * 7) * 64 + Mathf.Floor(print.g * 7) * 8 + Mathf.Floor(print.b * 7);
        internal static void Present(Shape s, Gift g)
        {
            var (ground, print, band) = Papers[g.Paper]; var q = Quaternion.Euler(0, g.Turn, 0); float pack = Pack(print); s.Box(g.At, q, g.Half, .008f, ground, Paper, g.Paper + .5f, pack);
            // Two satin bands a hair over the paper, and a bow of six loops with two tails.
            float w = Mathf.Min(g.Half.x, g.Half.z) * .17f; s.Box(g.At, q, new Vector3(w, g.Half.y + .003f, g.Half.z + .003f), .003f, band, Satin); s.Box(g.At, q, new Vector3(g.Half.x + .003f, g.Half.y + .003f, w), .003f, band, Satin); Bow(s, g.At + Vector3.up * (g.Half.y + .004f), q, g.Half, band, g.Seed);
        }
        internal static void Bow(Shape s, Vector3 top, Quaternion q, Vector3 half, Color band, int seed)
        {
            float w = Mathf.Min(half.x, half.z) * .17f, size = Mathf.Min(half.x, half.z) * .72f;
            for (int k = 0; k < 6; k++)
            {
                var turn = q * Quaternion.Euler(0, k * 60 + 12 * Hash(seed + k), 0); const int parts = 8; float wide = w * 1.05f; Vector3 before = default;
                for (int i = 0; i <= parts; i++) { float t = i / (float)parts, a = t * Mathf.PI; var p = top + turn * new Vector3(0, size * .62f * Mathf.Sin(a) * (.55f + .45f * t), size * (.98f * Mathf.Sin(a * .5f) * (1 - t * t * .93f))); if (i > 0) { var x = turn * Vector3.right * (wide * (.45f + .55f * Mathf.Sin(a * .9f + .15f))); s.Quad(before - x, p - x, p + x, before + x, band, Satin, .1f, wide * 2); s.Quad(before + x, p + x, p - x, before - x, band * .8f, Satin, .1f, wide * 2); } before = p; }
            }
            s.Turned(top + Vector3.up * .004f, q, 10, band, Satin, (w * .8f, 0), (w * .9f, w * .5f), (w * .5f, w), (0, w * 1.1f));
        }
        static void Lantern(Shape s, Vector3 at, float big = 1)
        {
            int from = s.V.Count; // Six panes under a pagoda of brass; the panes glow by themselves (TreeSolid), the light on the yard is the tree's own lamps.
            s.Turned(at, Quaternion.identity, 6, brass, Brass, (.02f, 0), (.092f, .012f), (.096f, .030f), (.080f, .040f)); s.Turned(at + Vector3.up * .040f, Quaternion.identity, 6, flame, Glass, (.070f, 0), (.086f, .10f), (.080f, .165f)); s.Turned(at + Vector3.up * .205f, Quaternion.identity, 6, brass, Brass, (.112f, -.006f), (.106f, .010f), (.060f, .050f), (.030f, .078f), (.026f, .100f), (.036f, .114f), (.014f, .132f), (0, .138f));
            for (int k = 0; k < 6; k++) { float a = k * Mathf.PI / 3; Vector3 O(float r, float y) => at + new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); s.Cord(new[] { O(.073f, .038f), O(.089f, .140f), O(.083f, .206f) }, .0055f, 5, brass, Brass); } s.Turned(at + Vector3.up * .29f, Quaternion.identity, 6, white, Snow, (.080f, -.052f), (.060f, -.012f), (.034f, .008f), (0, .016f));
            if (big != 1) for (int k = from; k < s.V.Count; k++) s.V[k] = at + (s.V[k] - at) * big;
        }

        // ---- the great lever
        /// It stands on the stage by the southern gate, where the way from the platform comes up; room for five pairs of hands.
        internal static readonly Vector3 LeverAt = new Vector3((float)Plan["lever"][0], 0, (float)Plan["lever"][1]); internal const float LeverUp = -34, LeverDown = 58;
        internal static Mesh LeverFoot()
        {
            var s = new Shape(); s.Box(new Vector3(0, .05f, 0), Quaternion.identity, new Vector3(.34f, .05f, .30f), .02f, oak * .8f, Oak, 0, .4f); for (int k = -1; k <= 1; k += 2) { s.Box(new Vector3(k * .15f, .42f, 0), Quaternion.identity, new Vector3(.045f, .34f, .13f), .015f, oak, Oak, 1, .2f + k * .1f); s.Box(new Vector3(k * .15f, .77f, 0), Quaternion.identity, new Vector3(.050f, .012f, .135f), .005f, brass, Brass); s.Turned(new Vector3(k * .197f, .66f, 0), Quaternion.Euler(0, 0, -90 * k), 14, brass, Brass, (.075f, 0), (.075f, .012f), (.050f, .026f), (.022f, .034f), (0, .036f)); }
            // A quarter of a toothed wheel, which the pawl runs over.
            for (int k = 0; k < 15; k++) { float a = (LeverUp + (LeverDown - LeverUp) * k / 14f) * Mathf.Deg2Rad; s.Box(new Vector3(0, .66f + Mathf.Cos(a) * .27f, Mathf.Sin(a) * .27f), Quaternion.Euler(a * Mathf.Rad2Deg, 0, 0), new Vector3(.030f, .020f, .012f), .004f, brass * .9f, Brass); } return s.Bake("Great lever, foot");
        }
        /// The arm, turning round its axle at the origin; upright at rest.
        internal static Mesh LeverArm()
        {
            var s = new Shape(); s.Turned(Vector3.down * .16f, Quaternion.identity, 12, oak * 1.15f, Oak, (.040f, 0), (.052f, .10f), (.046f, .30f), (.036f, .95f), (.033f, 1.28f)); foreach (float y in new[] { .10f, .62f, 1.02f }) s.Turned(Vector3.up * y, Quaternion.identity, 14, brass, Brass, (.044f, 0), (.052f, .006f), (.052f, .040f), (.044f, .046f));
            s.Turned(new Vector3(-.42f, 1.13f, 0), Quaternion.Euler(0, 0, -90), 12, red, Velvet, (.004f, 0), (.030f, .006f), (.032f, .10f), (.032f, .74f), (.030f, .834f), (.004f, .84f)); for (int k = -1; k <= 1; k += 2) s.Turned(new Vector3(k * .42f, 1.13f, 0), Quaternion.Euler(0, 0, -90 * k), 14, brass, Brass, (.034f, -.01f), (.046f, .004f), (.040f, .030f), (.018f, .046f), (0, .050f));
            s.Turned(Vector3.up * 1.13f, Quaternion.identity, 14, brass, Brass, (.052f, -.05f), (.060f, -.02f), (.060f, .03f), (.040f, .06f), (.030f, .10f), (.048f, .135f), (.030f, .172f), (0, .18f)); return s.Bake("Great lever, arm");
        }

        // ---- the star
        /// Cut crystal in a setting of gold: points to all sides, long ones up, down and level, short ones between, so that it is the same great star
        /// from the pond, the platform and the north. It stands over `Tall`; from its lowest to its highest point some two metres and a half.
        internal const float StarSize = 1.72f; internal static readonly Vector3 StarAt = new Vector3(0, GreatTreeForm.Tall + .62f, 0);
        internal static Mesh Star()
        {
            // A star one could take in both hands, were it not so large: long points up, down and to four sides, shorter ones between them, so that from everywhere one sees eight.
            // Every point has four panes of clear glass that meet in a ridge, set in a thin frame of old gold; it sits on a short socket.
            var s = new Shape(); var glass = new Color(1, .78f, .46f); s.Turned(Vector3.down * .60f, Quaternion.identity, 20, brass, Brass, (.016f, -.30f), (.026f, -.12f), (.026f, -.055f), (.043f, -.045f), (.043f, -.020f), (.026f, -.010f), (.022f, .06f), (.030f, .11f), (0, .13f));
            var points = new List<(Vector3 Way, float Long, float Foot)> { (Vector3.up, .84f, .135f), (Vector3.down, .60f, .125f) }; Vector3 right = new Vector3(.2571f, 0, .9664f), behind = new Vector3(-.9664f, 0, .2571f);      // (right and behind, as one sees it from the pond)
            foreach (var side in new[] { right, -right, behind, -behind }) { points.Add((side, .66f, .130f)); foreach (var up in new[] { Vector3.up, Vector3.down }) points.Add(((side + up).normalized, .43f, .095f)); }
            int id = 0; foreach (var (way, long_, foot) in points)
            {
                var x = Vector3.Cross(way, Mathf.Abs(Vector3.Dot(way, right)) > .5f && Mathf.Abs(way.y) < .95f || Mathf.Abs(way.y) > .95f ? behind : right).normalized; var y = Vector3.Cross(x, way).normalized; var tip = way * long_; var corner = new Vector3[4]; for (int k = 0; k < 4; k++) { float a = k * Mathf.PI / 2; corner[k] = way * (foot * 1.25f) + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * foot; }
                for (int k = 0; k < 4; k++)
                {
                    var a = corner[k]; var b = corner[(k + 1) % 4]; var n = Vector3.Cross(b - a, tip - a).normalized; if (Vector3.Dot(n, (a + b) / 2 - way * Vector3.Dot(way, (a + b) / 2)) < 0) n = -n; id++; var heart = way * .02f;
                    // A pane: (how far out, which pane, 2, where between its two edges).
                    void Pane(Vector3 p, Vector3 q, Vector3 r, float fp, float fq, float fr, float wp, float wq, float wr) { int i = s.Add(p, n, new Vector4(fp, id, 2, wp), glass, Glass); s.Add(q, n, new Vector4(fq, id, 2, wq), glass, Glass); s.Add(r, n, new Vector4(fr, id, 2, wr), glass, Glass); if (Vector3.Dot(Vector3.Cross(q - p, r - p), n) > 0) { s.T.Add(i); s.T.Add(i + 1); s.T.Add(i + 2); } else { s.T.Add(i); s.T.Add(i + 2); s.T.Add(i + 1); } }
                    Pane(a, b, tip, .06f, .06f, 1, -1, 1, 0); Pane(a, b, heart, .06f, .06f, 0, -1, 1, 0);
                    // The frame: a gold bar along every edge, a finer one round the foot.
                    int from = s.V.Count; s.Cord(new[] { a, Vector3.Lerp(a, tip, .5f), tip + way * .008f }, long_ > .5f ? .0105f : .0080f, 5, glass, Glass); s.Cord(new[] { a, b }, .0060f, 4, glass, Glass); for (int v = from; v < s.V.Count; v++) s.U[v] = new Vector4(Mathf.Clamp01(Vector3.Dot(s.V[v], way) / long_), -1, 2, 0);
                }
            }
            return s.Bake("Great star");
        }
    }
}
