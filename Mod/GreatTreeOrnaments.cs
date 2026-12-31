using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Shape = StarlightCabaret.GreatTreeStand.Shape;

namespace StarlightCabaret
{
    // What lies in the seven baskets under the great tree, free for everybody: glass balls, gingerbread, tinsel, bows, wooden birds,
    // paper stars, candles on clips. Each is made here by rule from the stand's shapes and drawn with its material; all that hang
    // on the tree are one mesh, made anew when something is hung or taken down, and sway with their boughs in the shader.
    internal static class GreatTreeOrnaments
    {
        internal const int Kinds = 7, Baskets = 7; internal static readonly float BasketRing = GreatTreeStand.Size("baskets");
        internal static readonly string[] Names = { "", "Стеклянный шар", "Пряник", "Мишура", "Бант", "Деревянная птица", "Бумажная звезда", "Свеча на прищепке" }; // loc:keep (L.T where shown)
        static readonly Color[] glass = { new Color(.62f, .03f, .05f), new Color(.80f, .50f, .13f), new Color(.05f, .30f, .15f), new Color(.07f, .15f, .50f), new Color(.72f, .76f, .84f), new Color(.42f, .09f, .40f) };
        static readonly Color ginger = new Color(.40f, .185f, .070f), icing = new Color(.90f, .87f, .82f), gold = new Color(.90f, .64f, .26f), silver = new Color(.78f, .82f, .90f), red = new Color(.56f, .030f, .045f), wax = new Color(.86f, .80f, .66f), pine = new Color(.52f, .35f, .19f);
        const byte Oak = GreatTreeStand.Oak, Brass = GreatTreeStand.Brass, Satin = GreatTreeStand.Satin, Paper = GreatTreeStand.Paper, Glass = GreatTreeStand.Glass;
        internal static Vector3 Basket(int what) { float a = (float)GreatTreeStand.Plan["slots"][what - 1] * Mathf.Deg2Rad; return new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * BasketRing; }

        /// One ornament under its loop: the loop's top is `at`, `q` turns it round the vertical, its face looks along +z.
        internal static void Make(Shape s, int what, int v, Vector3 at, Quaternion q, float size = 1)
        {
            Vector3 P(float x, float y, float z) => at + q * (new Vector3(x, y, z) * size); void Thread(float to, Color c) => s.Cord(new[] { P(0, 0, 0), P(.002f, to * .5f, 0), P(0, to, 0) }, .0016f * size, 4, c, Satin);
            switch (what)
            {
                case 1:
                {
                    // Blown glass, silvered inside (TreeSolid mirrors the yard in it), a ring of frost or gold round the middle.
                    var c = glass[v % 6]; Thread(-.045f, gold); s.Turned(P(0, -.070f, 0), q, 10, gold, Brass, (.0155f * size, 0), (.0165f * size, .020f * size), (.006f * size, .024f * size), (0, .025f * size)); const int rings = 10; var line = new (float, float)[rings + 1]; for (int k = 0; k <= rings; k++) { float a = Mathf.PI * k / rings; line[k] = (.062f * size * Mathf.Sin(a) + .0001f, -.062f * size * Mathf.Cos(a)); }
                    int from = s.V.Count; s.Turned(P(0, -.130f, 0), q, 18, c, Glass, line); for (int k = from; k < s.V.Count; k++) { var u = s.U[k]; s.U[k] = new Vector4(u.x / size, u.y, 3, v); } break;
                }
                case 2:
                {
                    Thread(-.060f, red); var flat = Outline(v % 4); Slab(s, flat, P, q, -.125f, .0085f, size, ginger, 4, v); Slab(s, Shrunk(flat, .84f), P, q, -.125f, .0098f, size, icing, 4, 9); Slab(s, Shrunk(flat, .785f), P, q, -.125f, .0104f, size, ginger * 1.08f, 4, v);
                    // Icing buttons, never two alike.
                    for (int k = 0; k < 5; k++) { float a = k * 1.2566f + v; var d = new Vector3(.020f * Mathf.Cos(a), -.125f + .022f * Mathf.Sin(a), 0); foreach (float z in new[] { .0115f, -.0115f }) s.Turned(P(d.x, d.y, z), q * Quaternion.Euler(z > 0 ? 90 : -90, 0, 0), 7, k % 2 == 0 ? icing : red, Satin, (.0048f * size, 0), (.0040f * size, .002f * size), (0, .0028f * size)); } break;
                }
                case 3:
                {
                    // Tinsel: a tuft of flat silver or gold threads that fall and curl.
                    var c = v % 2 == 0 ? silver : gold; Thread(-.025f, c); for (int k = 0; k < 26; k++) { float a = k * 2.4f, o = .012f + .034f * GreatTreeLook.GreatHash(k * 3.1f + v), l = .16f + .12f * GreatTreeLook.GreatHash(k * 5.7f + v); var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var x = new Vector3(-d.z, 0, d.x) * .0026f; var before = Vector3.down * .022f; for (int i = 1; i <= 4; i++) { float t = i / 4f; var p = d * (o * Mathf.Sin(t * 1.9f)) + Vector3.down * (.022f + l * t * t) + x * (3 * Mathf.Sin(t * 9 + k)); s.Quad(P(before.x - x.x, before.y, before.z - x.z), P(p.x - x.x, p.y, p.z - x.z), P(p.x + x.x, p.y, p.z + x.z), P(before.x + x.x, before.y, before.z + x.z), c, Brass, .05f, .005f); s.Quad(P(before.x + x.x, before.y, before.z + x.z), P(p.x + x.x, p.y, p.z + x.z), P(p.x - x.x, p.y, p.z - x.z), P(before.x - x.x, before.y, before.z - x.z), c, Brass, .05f, .005f); before = p; } } break;
                }
                case 4:
                {
                    var c = v % 3 == 0 ? red : v % 3 == 1 ? gold * .9f : new Color(.05f, .24f, .13f); void Band(Vector3[] p, float wide) { for (int i = 1; i < p.Length; i++) { var y = Vector3.forward * (wide * .5f) + Vector3.up * (wide * .16f); var a = p[i - 1]; var b = p[i]; Vector3 T(Vector3 m) => P(m.x, m.y, m.z); s.Quad(T(a - y), T(b - y), T(b + y), T(a + y), c, Satin, .03f, wide); s.Quad(T(a + y), T(b + y), T(b - y), T(a - y), c * .8f, Satin, .03f, wide); } }
                    for (int side = -1; side <= 1; side += 2) { int fine = size > 3 ? 22 : 10; var loop = new Vector3[fine]; for (int i = 0; i < fine; i++) { float a = i / (fine - 1f) * Mathf.PI * 2; loop[i] = new Vector3(side * .052f * (1 - Mathf.Cos(a)), -.055f + .030f * Mathf.Sin(a) + .006f * (1 - Mathf.Cos(a)), 0); } Band(loop, .036f); int parts = size > 3 ? 13 : 6; var tail = new Vector3[parts]; for (int i = 0; i < parts; i++) { float t = i / (parts - 1f); tail[i] = new Vector3(side * (.010f + .046f * t), -.060f - .125f * t, .008f * Mathf.Sin(t * 7 + side)); } Band(tail, .032f); } s.Turned(P(0, -.055f, -.020f), q * Quaternion.Euler(90, 0, 0), 8, c, Satin, (.008f * size, 0), (.0155f * size, .010f * size), (.0155f * size, .030f * size), (.008f * size, .040f * size)); break;
                }
                case 5:
                {
                    // The bird of happiness: carved of one piece of pine, its wings and tail split into thin fans.
                    Thread(-.070f, red); var body = pine * (.9f + .1f * (v % 3)); int from = s.V.Count; s.Turned(P(0, -.090f, -.052f), q * Quaternion.Euler(90, 0, 0), 9, body, Oak, (.0005f, 0), (.013f * size, .012f * size), (.020f * size, .040f * size), (.0165f * size, .068f * size), (.0120f * size, .082f * size), (.0155f * size, .094f * size), (.0120f * size, .108f * size), (.0040f * size, .117f * size), (.0002f, .130f * size));
                    for (int k = 0; k < 9; k++) { float a = (k / 8f - .5f) * 1.5f; Feather(new Vector3(0, -.090f, -.040f), new Vector3(Mathf.Sin(a) * .085f, .030f * Mathf.Cos(a), -.085f * Mathf.Cos(a)), .0085f); for (int side = -1; side <= 1; side += 2) { float b = (k / 8f) * 1.35f - .55f; Feather(new Vector3(side * .012f, -.082f, .004f), new Vector3(side * .108f * Mathf.Cos(b), .034f + .010f * Mathf.Sin(k), -.075f * Mathf.Sin(b)), .0095f); } }
                    void Feather(Vector3 a, Vector3 d, float wide) { var x = Vector3.Cross(d, Vector3.up).normalized * wide; var b = a + d * .8f; var tip = a + d; Vector3 T(Vector3 m) => P(m.x, m.y, m.z); foreach (float up in new[] { .001f, -.001f }) { var o = Vector3.up * up; if (up > 0) { s.Quad(T(a + o - x * .25f), T(b + o - x), T(b + o + x), T(a + o + x * .25f), body * 1.12f, Oak, .08f, .012f, 0, .3f); s.Quad(T(b + o - x), T(tip + o), T(tip + o), T(b + o + x), body * 1.12f, Oak, .02f, .012f, 0, .3f); } else { s.Quad(T(a + o + x * .25f), T(b + o + x), T(b + o - x), T(a + o - x * .25f), body * .8f, Oak, .08f, .012f, 0, .3f); s.Quad(T(b + o + x), T(tip + o), T(tip + o), T(b + o - x), body * .8f, Oak, .02f, .012f, 0, .3f); } } } break;
                }
                case 6:
                {
                    // Folded paper: eight long points, light lies differently on every fold.
                    Thread(-.030f, silver); var c = v % 3 == 0 ? new Color(.86f, .84f, .78f) : v % 3 == 1 ? new Color(.62f, .06f, .07f) : new Color(.10f, .20f, .42f); var mid = new Vector3(0, -.125f, 0); for (int k = 0; k < 16; k++) { Vector3 R(int i) { float a = i * Mathf.PI / 8 + Mathf.PI / 2, r = i % 2 == 1 ? .036f : i % 4 == 0 ? .098f : .072f; return mid + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0); } for (int side = -1; side <= 1; side += 2) { var h = mid + Vector3.forward * (.021f * side); var a = R(k); var b = R(k + 1); Vector3 T(Vector3 m) => P(m.x, m.y, m.z); if (side > 0) s.Quad(T(h), T(a), T(b), T(b), c, Paper, .09f, .03f, 2.5f, 7 * 64 + 6 * 8 + 3); else s.Quad(T(h), T(b), T(a), T(a), c, Paper, .09f, .03f, 2.5f, 7 * 64 + 6 * 8 + 3); } } break;
                }
                default:
                {
                    // A wax candle on a brass clip; it stands on the bough instead of hanging, its flame is a small lit glass.
                    s.Box(P(0, .004f, 0), q, new Vector3(.010f, .005f, .024f) * size, .002f, gold, Brass); s.Turned(P(0, .008f, 0), q, 12, gold, Brass, (.010f * size, 0), (.026f * size, .004f * size), (.028f * size, .010f * size), (.012f * size, .008f * size)); s.Turned(P(0, .014f, 0), q, 10, wax, Satin, (.0095f * size, 0), (.0092f * size, .070f * size), (.0078f * size, .074f * size), (.0030f * size, .072f * size)); s.Turned(P(0, .088f, 0), q, 7, new Color(1, .7f, .3f), Glass, (.0004f, 0), (.0058f * size, .009f * size), (.0046f * size, .019f * size), (.0002f, .034f * size)); break;
                }
            }
        }
        static Vector2[] Outline(int form)
        {
            var p = new List<Vector2>(); const int n = 40; for (int k = 0; k < n; k++)
            {
                float a = k * Mathf.PI * 2 / n; float c = Mathf.Cos(a), e = Mathf.Sin(a);
                if (form == 0) { float x = Mathf.Pow(Mathf.Abs(Mathf.Sin(a)), 3) * Mathf.Sign(Mathf.Sin(a)); p.Add(new Vector2(x * .058f, (13 * c - 5 * Mathf.Cos(2 * a) - 2 * Mathf.Cos(3 * a) - Mathf.Cos(4 * a)) * .0037f + .006f)); }                 // a heart
                else if (form == 1) { float r = .046f + .017f * Mathf.Cos(5 * (a - Mathf.PI / 2)); p.Add(new Vector2(c, e) * r); }                                                                                                     // a star with round points
                else if (form == 2) { float r = .052f + .004f * Mathf.Cos(12 * a); p.Add(new Vector2(c, e) * r); }                                                                                                                  // a wavy round one
                else { float r = Mathf.Abs(e) < .2f ? .050f : e > .55f ? .036f + .020f * e : .034f + .020f * Mathf.Abs(Mathf.Sin(2 * a)); p.Add(new Vector2(c * r, e * (r + .010f))); }                                             // a little man
            }
            return p.ToArray();
        }
        static Vector2[] Shrunk(Vector2[] p, float k) { var q = new Vector2[p.Length]; for (int i = 0; i < p.Length; i++) q[i] = p[i] * k; return q; }
        static void Slab(Shape s, Vector2[] line, System.Func<float, float, float, Vector3> P, Quaternion q, float down, float half, float size, Color c, float z, float w)
        {
            int n = line.Length; for (int side = -1; side <= 1; side += 2) { int mid = s.Add(P(0, down, half * side), q * Vector3.forward * side, new Vector4(0, 0, z, w), c, Glass); for (int k = 0; k < n; k++) s.Add(P(line[k].x, down + line[k].y, half * side), q * (Vector3.forward * side + (Vector3)line[k].normalized * .3f).normalized, new Vector4(line[k].x, line[k].y, z, w), c, Glass); for (int k = 0; k < n; k++) { int a = mid + 1 + k, b = mid + 1 + (k + 1) % n; s.T.Add(mid); if (side > 0) { s.T.Add(a); s.T.Add(b); } else { s.T.Add(b); s.T.Add(a); } } }
            for (int k = 0; k < n; k++) { var a = line[k]; var b = line[(k + 1) % n]; s.Quad(P(a.x, down + a.y, half), P(a.x, down + a.y, -half), P(b.x, down + b.y, -half), P(b.x, down + b.y, half), c * .85f, Glass, .01f, .01f, z, w); }
        }

        /// The seven wicker baskets on the stage, each heaped with its own.
        internal static void Heaps(Shape s)
        {
            for (int what = 1; what <= Baskets; what++)
            {
                var at = Basket(what); var q = Quaternion.LookRotation(-at.normalized); var straw = new Color(.44f, .29f, .14f);
                for (int r = 0; r < 9; r++) { float y = .02f + r * .030f, wide = .21f + .055f * Mathf.Sin(r / 8f * 1.7f); var ring = new Vector3[29]; for (int k = 0; k < 29; k++) { float a = k * Mathf.PI * 2 / 28; ring[k] = at + new Vector3(Mathf.Cos(a) * (wide + .007f * ((k + r) % 2 == 0 ? 1 : -1)), y, Mathf.Sin(a) * (wide + .007f * ((k + r) % 2 == 0 ? 1 : -1))); } s.Cord(ring, .0165f, 5, straw * (.82f + .30f * GreatTreeLook.GreatHash(r * 3 + what)), Oak); }
                var handle = new Vector3[13]; for (int k = 0; k < 13; k++) { float a = Mathf.PI * k / 12; handle[k] = at + q * new Vector3(Mathf.Cos(a) * .255f, .27f + .24f * Mathf.Sin(a), 0); } s.Cord(handle, .014f, 6, straw * 1.1f, Oak);
                s.Turned(at, q, 20, new Color(.40f, .03f, .045f), GreatTreeStand.Velvet, (.23f, .20f), (0, .23f));
                for (int k = 0; k < (what == 1 && GreatTreeToys.Here ? 0 : 11); k++) { float a = k * 2.4f, f = k == 0 ? 0 : .055f + .115f * Mathf.Sqrt(k / 11f); var tip = Quaternion.Euler(58 + 30 * GreatTreeLook.GreatHash(k * 7 + what), k * 71, 0); Make(s, what, k * 5 + what, at + new Vector3(Mathf.Cos(a) * f, .31f + .035f * GreatTreeLook.GreatHash(k + what * 9), Mathf.Sin(a) * f) + tip * Vector3.up * .11f, what == 7 ? Quaternion.Euler(78, k * 71, 0) : tip, .92f); }
            }
        }

        /// What the house has hung before the first guest comes: balls of three sizes one sees from the platform, ruby and gold most of all, golden bows,
        /// snowflakes of cut glass, a few of the old pieces; and icicles at the tips.
        internal static System.Collections.IEnumerator House(System.Action<Mesh> done)
        {
            var s = new Shape(); var anchor = new List<Vector4>(); var bough = new List<Vector2>(); void Hold(int from, Vector3 at, GreatTreeForm.Seat p, float swing) { for (int v = from; v < s.V.Count; v++) { anchor.Add(new Vector4(at.x, at.y, at.z, p.T)); bough.Add(new Vector2(p.Bough + 1, swing)); } }
            int[] kinds = { 1, 1, 8, 1, 1, 4, 1, 1, 8, 1, 1, 1, 6, 1, 1, 4 }, colours = { 0, 1, 0, 4, 0, 1, 2, 0, 1, 2, 0, 4 }; var places = GreatTreeForm.Places(184, .90f, 1.5f, .83f); int balls = 0; GreatTreeToys.Places.Clear(); GreatTreeToys.Taken.Clear();
            for (int k = 0; k < places.Length; k++)
            {
                var p = places[k]; int from = s.V.Count, what = GreatTreeToys.Here && (k % 16 != 2 || p.At.y < 7) && k % 16 != 5 && k % 32 != 12 ? 1 : kinds[k % kinds.Length]; float high = Mathf.Lerp(1, .58f, p.At.y / GreatTreeForm.Tall), most = Mathf.Max(1.6f, (p.At.y - 1.72f) / .195f); /* (under the lowest of them one still walks upright) */ if (what == 1 && GreatTreeToys.Here) { GreatTreeToys.Places.Add(p); continue; } /* (glass figures hang there: GreatTreeToys.House) */ var at = p.At + p.Out * .26f; var face = Quaternion.LookRotation(p.Out);
                if (what == 8) Flake(s, at, face, Mathf.Min(most * .09f, .38f * high)); else if (what == 1) { float size = Mathf.Min(most, new[] { 6.6f, 4.7f, 3.2f }[balls % 3] * high); Make(s, 1, colours[balls % colours.Length] + (balls % 5 == 2 ? 6 : 0), at, face, size); balls++; } else if (what == 4) Make(s, 4, GreatTreeToys.Here ? 0 : 1, at, face, Mathf.Min(most, (GreatTreeToys.Here ? 2.9f : 4.4f) * high)); else Make(s, what, k, at, face, 2.2f * high); Hold(from, at, p, 1); GreatTreeToys.Taken.Add((at + Vector3.down * (.34f * high), .34f * high)); if (k % 16 == 15) yield return null;
            }
            var luck = new System.Random(31); foreach (var b in GreatTreeForm.Boughs)
            {
                if (b.Number % 120 == 119) yield return null;
                if (b.Inner || b.Reach < .5f) continue; int many = luck.Next(3); for (int k = 0; k < many; k++) { float t = .86f + .13f * (float)luck.NextDouble(), l = (.16f + .30f * (float)luck.NextDouble()) * Mathf.Min(1, .45f + b.Reach * .18f), r = .010f + .020f * l; var at = b.At(t) + b.Side * (.16f * ((float)luck.NextDouble() - .5f)); int from = s.V.Count; s.Turned(at + Vector3.down * l, Quaternion.identity, 6, silver, Glass, (0, 0), (r * .45f, l * .30f), (r * .80f, l * .62f), (r * 1.1f, l * .92f), (r * .6f, l)); for (int v = from; v < s.V.Count; v++) { var u = s.U[v]; s.U[v] = new Vector4(u.x, u.y, 5, b.Number + k); } Hold(from, at, new GreatTreeForm.Seat { Bough = b.Number, T = t }, 0); }
            }
            yield return null; var m = s.Bake("The house's own ornaments"); m.SetUVs(1, anchor); m.SetUVs(2, bough); m.bounds = new Bounds(Vector3.up * (GreatTreeForm.Tall * .5f), new Vector3(15, 18, 15)); done(m);
        }
        /// A snowflake of cut glass under its thread: six arms with two pairs of twigs, thick in the middle, seen from both sides.
        static void Flake(Shape s, Vector3 at, Quaternion q, float r)
        {
            var mid = at + Vector3.down * (r + .07f); s.Cord(new[] { at, at + Vector3.down * .035f, at + Vector3.down * .07f }, .003f, 4, gold, Satin); void Splinter(Vector2 a, Vector2 b, float wide) { var d = (b - a).normalized; var o = new Vector2(-d.y, d.x) * wide; Vector3 P(Vector2 p, float z) => mid + q * new Vector3(p.x, p.y, z); foreach (float z in new[] { wide * .8f, -wide * .8f }) { var c = (a + b) / 2; if (z > 0) { s.Quad(P(a, z), P(c - o, 0), P(b, z * .2f), P(b, z * .2f), silver, Glass, 0, 0, 5, z); s.Quad(P(a, z), P(b, z * .2f), P(c + o, 0), P(c + o, 0), silver, Glass, 0, 0, 5, z + 1); } else { s.Quad(P(a, z), P(b, z * .2f), P(c - o, 0), P(c - o, 0), silver, Glass, 0, 0, 5, z); s.Quad(P(a, z), P(c + o, 0), P(b, z * .2f), P(b, z * .2f), silver, Glass, 0, 0, 5, z + 1); } } }
            for (int k = 0; k < 6; k++) { float a = k * Mathf.PI / 3 + Mathf.PI / 6; Vector2 W(float turn, float l) => new Vector2(Mathf.Cos(a + turn), Mathf.Sin(a + turn)) * l; Splinter(Vector2.zero, W(0, r), r * .085f); for (int side = -1; side <= 1; side += 2) { Splinter(W(0, r * .42f), W(0, r * .42f) + W(side * 1.05f, r * .34f), r * .060f); Splinter(W(0, r * .70f), W(0, r * .70f) + W(side * 1.05f, r * .22f), r * .050f); } }
        }

        // ---- what hangs on the tree
        /// All of them in one mesh; uv1 is the place on the bough (its rest point and share), uv2 the bough, so that TreeSolid sways them.
        internal static Mesh Hung(JArray told, out int count)
        {
            var s = new Shape(); var anchor = new List<Vector4>(); var bough = new List<Vector2>(); count = 0;
            foreach (var r in told)
            {
                if (r is not JArray a || a.Count < 4) continue; int seat = (int)a[0], what = (int)a[1], v = (int)a[2]; if ((uint)seat >= GreatTreeForm.SeatCount || what < 1 || what > Kinds) continue; count++; if (what == 1 && GreatTreeToys.Here) continue; var p = GreatTreeForm.Seats[seat]; int from = s.V.Count;
                Make(s, what, v, p.At + Vector3.up * (what == 7 ? .018f : -.004f), Quaternion.LookRotation(p.Out) * Quaternion.Euler(0, 34 * (GreatTreeLook.GreatHash(seat * 1.9f) - .5f), 0)); for (int k = from; k < s.V.Count; k++) { anchor.Add(new Vector4(p.At.x, p.At.y, p.At.z, p.T)); bough.Add(new Vector2(p.Bough + 1, what == 7 ? 0 : 1)); }
            }
            if (s.V.Count == 0) return null; var m = s.Bake("Ornaments on the great tree"); m.SetUVs(1, anchor); m.SetUVs(2, bough); m.bounds = new Bounds(Vector3.up * (GreatTreeForm.Tall * .5f), new Vector3(15, 18, 15)); return m;
        }
    }
}
