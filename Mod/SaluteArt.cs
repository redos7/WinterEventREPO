using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // What the guests' own fireworks are drawn with (Authoring/GuestFireworks): meshes that only know throws and chances, one draw a
    // burst, the graphics chip works out every star, tail and spark from the room's clock (Salute*.shader). The same code
    // draws them in the game and in the studio they were made in.
    internal static class SaluteArt
    {
        internal static Func<string, Stream> Open = name => typeof(SaluteArt).Assembly.GetManifestResourceStream("Fireworks." + name);
        internal static Func<string, Shader> Shade = FromBundle;
        static readonly Dictionary<string, Shader> shaders = new Dictionary<string, Shader>(); static bool bundled;
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>(); static readonly Dictionary<string, Material> paints = new Dictionary<string, Material>(); static readonly Dictionary<string, Throw[]> shapes = new Dictionary<string, Throw[]>();
        static Shader FromBundle(string name)
        {
            if (!bundled)
            {
                bundled = true;
                if (Application.platform == RuntimePlatform.WindowsPlayer && !GraphicsSettings.currentRenderPipeline && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11)
                {
                    AssetBundle bundle = null;
                    try { using var s = Open("fireworks-d3d11"); using var copy = new MemoryStream(); s.CopyTo(copy); bundle = AssetBundle.LoadFromMemory(copy.ToArray()); foreach (var shader in bundle.LoadAllAssets<Shader>()) if (shader && shader.isSupported) shaders[shader.name] = shader; }
                    catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Firework shaders: " + e.Message); }
                    finally { if (bundle) bundle.Unload(false); }
                }
            }
            return shaders.TryGetValue("StarlightCabaret/" + name, out var found) ? found : null;
        }
        internal static bool Ready => Shade("SaluteStars");
        internal static Material Paint(string shader, string name = null, Action<Material> dress = null)
        {
            name ??= shader; if (paints.TryGetValue(name, out var m) && m) return m; m = new Material(Shade(shader)) { name = "Salute " + name }; dress?.Invoke(m); return paints[name] = m;
        }

        // ---- throws: where the stars of a burst go
        /// One star: its way (or its place, for a drawn shape), how hard it is thrown, four chances.
        internal struct Throw { internal Vector3 Way; internal float Hard; internal Vector4 Luck; }
        sealed class Dice { uint x; internal Dice(uint seed) { x = seed * 2654435761u | 1; } internal float Next() { x ^= x << 13; x ^= x >> 17; x ^= x << 5; return (x >> 8) / 16777216f; } internal Vector4 Four() => new Vector4(Next(), Next(), Next(), Next()); }
        static Vector3 Sphere(int i, int n) { float y = 1 - (2 * i + 1f) / n, r = Mathf.Sqrt(1 - y * y), a = i * 2.3999632f; return new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a)); }
        static Throw[] Shape(string name)
        {
            if (shapes.TryGetValue(name, out var t)) return t; var d = new Dice((uint)name.Length * 77 + name[0]); var all = new List<Throw>(); void Add(Vector3 way, float hard) => all.Add(new Throw { Way = way, Hard = hard, Luck = d.Four() }); Vector3 Off(float by) => new Vector3(d.Next() - .5f, d.Next() - .5f, d.Next() - .5f) * by;
            switch (name)
            {
                case "Flower": for (int i = 0; i < 300; i++) Add((Sphere(i, 300) + Off(.05f)).normalized, .95f + .08f * d.Next()); break;
                case "Heart": for (int i = 0; i < 96; i++) Add((Sphere(i, 96) + Off(.10f)).normalized, .85f + .25f * d.Next()); break;
                case "Ball": for (int i = 0; i < 110; i++) Add((Sphere(i, 110) + Off(.10f)).normalized, .85f + .2f * d.Next()); break;
                case "Puff": for (int i = 0; i < 46; i++) Add((Sphere(i, 46) + Off(.25f)).normalized, .55f + .6f * d.Next()); break;
                case "Willow": for (int i = 0; i < 1300; i++) { var w = Sphere(i, 1300) + Off(.03f); w.y = w.y * .72f + .20f; Add(w, .62f + .42f * Mathf.Sqrt(d.Next())); } break;
                case "Palm": for (int i = 0; i < 13; i++) { float a = i * 2.39996f, r = .35f + .65f * Mathf.Sqrt((i + .5f) / 13); Add(new Vector3(Mathf.Cos(a) * r, .95f - .55f * r, Mathf.Sin(a) * r), .85f + .25f * d.Next()); } break;
                case "Fan": for (int i = 0; i < 40; i++) Add(new Vector3((d.Next() - .5f) * .50f, 1, (d.Next() - .5f) * .50f).normalized, .35f + .75f * d.Next()); break;
                case "Serpents": for (int i = 0; i < 7; i++) Add(new Vector3(Mathf.Sin((i - 3) * .30f), Mathf.Cos((i - 3) * .30f), (d.Next() - .5f) * .5f), .8f + .3f * d.Next()); break;
                case "One": Add(Vector3.forward, 1); break;
                case "Comet": for (int i = 0; i < 5; i++) Add(Vector3.forward, 1); break;
                case var digit when Array.IndexOf(Digits, digit) >= 0: { var line = Digit(digit); float far = 0; for (int i = 1; i < line.Length; i++) far += (line[i] - line[i - 1]).magnitude; /* (as close together in an eight, whose line is the longest) */ foreach (var p in Along(line, Mathf.RoundToInt(170 * Mathf.Max(1, far / 2.6f)))) Add(new Vector3(p.x, p.y, 0) + Off(.010f), 1); } break;
                // For the great tree's finale: a row of comets side by side (Row, how many, leaning + or -, narrow |).
                case var row when row.StartsWith("Row", StringComparison.Ordinal): { int n = row[3] - '0'; char last = row[row.Length - 1]; float wide = last == '|' ? .19f : .52f, lean = last == '+' ? .1f : last == '-' ? -.1f : 0; for (int i = 0; i < n; i++) { float u = n > 1 ? i / (n - 1f) * 2 - 1 : 0, a = u * wide + lean; Add(new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0), 1 - .10f * Mathf.Abs(u)); } } break;
                default: throw new ArgumentException(name);
            }
            // A lone star is always drawn and flies exactly as reckoned; of a drawn shape few may be left out.
            for (int i = 0; i < all.Count; i++) { var one = all[i]; if (name == "One" || name == "Comet") { one.Luck.y = .5f; one.Luck.w = 0; } else if (Array.IndexOf(Digits, name) >= 0) one.Luck.w *= .3f; all[i] = one; }
            return shapes[name] = all.ToArray();
        }
        // Digits in a box one high, .62 wide, about its middle; as wide open as a hand writes them on a frosty pane.
        static readonly string[] Digits = { "Nought", "Digit 1", "Two", "Digit 3", "Digit 4", "Digit 5", "Digit 6", "Seven", "Digit 8", "Digit 9" };
        internal static string DigitShape(int d) => Digits[d];
        /// Its stars are made ahead: nobody waits for them under the sky.
        internal static void Write(int d) => Stars(Digits[d], 6);
        static Vector2[] Digit(string name)
        {
            var p = new List<Vector2>(); void Arc(float cx, float cy, float rx, float ry, float a, float b, int n) { for (int i = 0; i <= n; i++) { float t = Mathf.Lerp(a, b, i / (float)n) * Mathf.Deg2Rad; p.Add(new Vector2(cx + rx * Mathf.Cos(t), cy + ry * Mathf.Sin(t))); } }
            void To(float x, float y) => p.Add(new Vector2(x, y));
            switch (Array.IndexOf(Digits, name))
            {
                case 0: Arc(0, 0, .30f, .5f, 90, 450, 40); break;
                case 1: To(-.20f, .25f); To(.07f, .5f); To(.07f, -.5f); break;
                case 2: Arc(0, .21f, .29f, .29f, 168, -35, 22); To(-.30f, -.5f); To(.32f, -.5f); break;
                case 3: Arc(-.01f, .245f, .265f, .255f, 155, -80, 22); Arc(-.01f, -.23f, .31f, .27f, 80, -155, 26); break;
                // (The stem first, over the top down to the left, and across it.)
                case 4: To(.15f, -.5f); To(.15f, .5f); To(-.33f, -.19f); To(.35f, -.19f); break;
                case 5: To(.28f, .5f); To(-.20f, .5f); To(-.245f, .04f); Arc(-.02f, -.19f, .32f, .31f, 128, -152, 28); break;
                case 6: Arc(.20f, -.18f, .50f, .68f, 82, 176, 16); Arc(0, -.20f, .30f, .30f, 184, 530, 34); break;
                case 7: To(-.31f, .5f); To(.32f, .5f); To(-.08f, -.5f); break;
                case 8: Arc(0, .26f, .24f, .24f, 90, 212, 14); Arc(0, -.235f, .30f, .265f, 32, -212, 26); Arc(0, .26f, .24f, .24f, -32, 90, 14); break;
                default: Arc(.20f, -.18f, .50f, .68f, 82, 176, 16); Arc(0, -.20f, .30f, .30f, 184, 530, 34); for (int i = 0; i < p.Count; i++) p[i] = -p[i]; break;
            }
            return p.ToArray();
        }
        static List<Vector2> Along(Vector2[] line, int n)
        {
            float all = 0; for (int i = 1; i < line.Length; i++) all += (line[i] - line[i - 1]).magnitude; var o = new List<Vector2>(); int k = 1; float done = 0;
            for (int i = 0; i < n; i++) { float s = all * i / (n - 1); while (k < line.Length - 1 && done + (line[k] - line[k - 1]).magnitude < s) { done += (line[k] - line[k - 1]).magnitude; k++; } o.Add(Vector2.Lerp(line[k - 1], line[k], (s - done) / Mathf.Max(1e-5f, (line[k] - line[k - 1]).magnitude))); } return o;
        }
        static Mesh Done(string name, List<Vector3> at, List<Vector4> uv, List<Vector4> b, List<Vector4> c, List<int> tri)
        {
            var m = new Mesh { name = "Salute " + name, indexFormat = at.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(at); m.SetUVs(0, uv); if (b != null) m.SetUVs(1, b); if (c != null) m.SetUVs(2, c); m.SetTriangles(tri, 0, false); m.bounds = new Bounds(Vector3.zero, Vector3.one * 400); m.UploadMeshData(true); return meshes[name] = m;
        }
        /// Stars with tails: a round front and so many joints.
        internal static Mesh Stars(string shape, int joints)
        {
            string name = shape + " x" + joints; if (meshes.TryGetValue(name, out var had) && had) return had; var at = new List<Vector3>(); var uv = new List<Vector4>(); var b = new List<Vector4>(); var tri = new List<int>();
            foreach (var t in Shape(shape))
            {
                int first = at.Count; for (int k = -1; k <= joints; k++) for (int s = -1; s <= 1; s += 2) { at.Add(t.Way); uv.Add(new Vector4(s, k < 0 ? -1 : k / (float)joints, t.Hard, 0)); b.Add(t.Luck); }
                for (int k = 0; k <= joints; k++) { int q = first + k * 2; tri.AddRange(new[] { q, q + 1, q + 2, q + 2, q + 1, q + 3 }); }
            }
            return Done(name, at, uv, b, null, tri);
        }
        static readonly Vector2[] Corners = { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) };
        static void Quad(List<int> tri, int q) => tri.AddRange(new[] { q, q + 2, q + 1, q + 1, q + 2, q + 3 });
        /// Sparks that belong to the stars of a shape.
        internal static Mesh Sparks(string shape, int count)
        {
            string name = shape + " sparks " + count; if (meshes.TryGetValue(name, out var had) && had) return had; var d = new Dice(17u + (uint)count); var all = shape == "Crystal" ? null : Shape(shape); var pieces = shape == "Crystal" ? Crystal() : null; var at = new List<Vector3>(); var uv = new List<Vector4>(); var b = new List<Vector4>(); var c = new List<Vector4>(); var tri = new List<int>();
            for (int i = 0; i < count; i++)
            {
                Throw t; if (pieces != null) { var p = pieces[(int)(d.Next() * pieces.Count) % pieces.Count]; t = new Throw { Way = p.From + p.Way * (p.Long * d.Next()), Hard = 1, Luck = d.Four() }; } else t = all[i % all.Length]; var own = d.Four(); int q = at.Count; foreach (var k in Corners) { at.Add(t.Way); uv.Add(new Vector4(k.x, k.y, t.Hard, 0)); b.Add(t.Luck); c.Add(own); } Quad(tri, q);
            }
            return Done(name, at, uv, b, c, tri);
        }
        internal static Mesh Puffs(int count)
        {
            string name = "puffs " + count; if (meshes.TryGetValue(name, out var had) && had) return had; var d = new Dice(5u + (uint)count); var at = new List<Vector3>(); var uv = new List<Vector4>(); var b = new List<Vector4>(); var tri = new List<int>();
            for (int i = 0; i < count; i++) { var w = Sphere(i, count); var luck = d.Four(); luck.x = (i + d.Next()) / count; float hard = .35f + .65f * d.Next(); int q = at.Count; foreach (var k in Corners) { at.Add(w); uv.Add(new Vector4(k.x, k.y, hard, 0)); b.Add(luck); } Quad(tri, q); } return Done(name, at, uv, b, null, tri);
        }

        // ---- the snow star: arms to twelve sides of space, each branching round its own axis; small ones of its kind hang about it
        internal struct Piece { internal Vector3 From, Way; internal float Long, Wide, Born, Whole; }
        static List<Piece> crystal, around;
        static Vector3[] Twelve() { float g = (1 + Mathf.Sqrt(5)) / 2; var all = new List<Vector3>(); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) { all.Add(new Vector3(0, a, b * g).normalized); all.Add(new Vector3(a, b * g, 0).normalized); all.Add(new Vector3(b * g, 0, a).normalized); } return all.ToArray(); }
        /// where: how far out the branches stand, size: how long they are; twigs on those longer than `twigs`.
        static void Star(List<Piece> to, float[] where, float[] size, int shaft, float twigs)
        {
            const float sixty = Mathf.PI / 3; int n = 0;
            foreach (var d in Twelve())
            {
                var u = Vector3.Cross(d, Mathf.Abs(d.y) < .8f ? Vector3.up : Vector3.right).normalized; var v = Vector3.Cross(d, u); float turn = n++ * .7f;
                void Rod(Vector3 from, Vector3 way, float len, float wide, float born, float pace, int cuts) { for (int k = 0; k < cuts; k++) { float a = k / (float)cuts, z = (k + 1f) / cuts; to.Add(new Piece { From = from + way * (len * a), Way = way, Long = len / cuts, Wide = wide * Mathf.Lerp(1, .6f, a), Born = born + a * len * pace, Whole = born + z * len * pace }); } }
                Rod(Vector3.zero, d, 1, 1.5f, 0, .86f, shaft);
                for (int j = 0; j < where.Length; j++) for (int k = 0; k < 6; k++)
                {
                    float a = turn + k * sixty; var side = u * Mathf.Cos(a) + v * Mathf.Sin(a); var way = d * Mathf.Cos(sixty) + side * Mathf.Sin(sixty); var from = d * where[j]; float born = where[j] * .86f + .03f; Rod(from, way, size[j], 1, born, 1.15f, size[j] > .1f ? 2 : 1);
                    if (size[j] > twigs) foreach (float at in new[] { .45f, .75f }) { float twig = size[j] * (.62f - .45f * at); var joint = from + way * (size[j] * at); float b2 = born + size[j] * at * 1.15f + .04f; Rod(joint, d, twig, .6f, b2, 1.4f, 1); Rod(joint, (way * 1.6f + side * 1.1f - d * .6f).normalized, twig * .8f, .6f, b2, 1.4f, 1); }
                }
            }
        }
        static List<Piece> Crystal()
        {
            if (crystal != null) return crystal; crystal = new List<Piece>(); Star(crystal, new[] { .20f, .33f, .46f, .58f, .68f, .77f, .86f, .94f }, new[] { .075f, .12f, .185f, .14f, .165f, .12f, .08f, .045f }, 12, .13f);
            float last = 0; foreach (var p in crystal) last = Mathf.Max(last, p.Whole); for (int i = 0; i < crystal.Count; i++) { var p = crystal[i]; p.Born /= last; p.Whole /= last; crystal[i] = p; } return crystal;
        }
        /// Eleven small ones, near and far, each turned its own way.
        static List<Piece> Around()
        {
            if (around != null) return around; around = new List<Piece>(); var one = new List<Piece>(); Star(one, new[] { .45f, .72f }, new[] { .26f, .17f }, 3, 9); var d = new Dice(71);
            for (int k = 0; k < 11; k++) { var o = Sphere(k, 11); o.y *= .55f; o *= 1.18f + .42f * d.Next(); float size = .085f + .10f * d.Next(), late = .55f + .55f * d.Next(); var q = Quaternion.Euler(d.Next() * 360, d.Next() * 360, 0); foreach (var p in one) around.Add(new Piece { From = o + q * p.From * size, Way = q * p.Way, Long = p.Long * size, Wide = p.Wide * .55f, Born = late + p.Born * .35f, Whole = late + p.Whole * .35f }); } return around;
        }
        internal static Mesh Flake()
        {
            if (meshes.TryGetValue("flake", out var had) && had) return had; var d = new Dice(99); var at = new List<Vector3>(); var uv = new List<Vector4>(); var b = new List<Vector4>(); var c = new List<Vector4>(); var tri = new List<int>();
            foreach (var all in new[] { Crystal(), Around() }) foreach (var p in all) { var luck = d.Four(); luck.w = p.Whole; int q = at.Count; foreach (var k in Corners) { at.Add(p.From); uv.Add(new Vector4(k.x, k.y * .5f + .5f, p.Wide, p.Born)); b.Add(new Vector4(p.Way.x, p.Way.y, p.Way.z, p.Long)); c.Add(luck); } Quad(tri, q); } return Done("flake", at, uv, b, c, tri);
        }

        // ---- the galaxy: every star knows how far out it is, how high, and on which arm
        internal static Mesh Galaxy(int count)
        {
            string name = "galaxy " + count; if (meshes.TryGetValue(name, out var had) && had) return had; var d = new Dice(2027); var at = new List<Vector3>(); var uv = new List<Vector4>(); var b = new List<Vector4>(); var tri = new List<int>(); float Bell() => (d.Next() + d.Next() + d.Next() - 1.5f) / 1.5f;
            for (int i = 0; i < count; i++)
            {
                float pick = i / (float)count, r, aside, kind; if (pick < .012f) { kind = 3; r = .25f + .7f * d.Next(); aside = Bell() * .35f; } else if (pick < .22f) { kind = 1; r = .24f * Mathf.Pow(d.Next(), 1.3f); aside = d.Next() * 6.283f; } else if (pick < .36f) { kind = 2; r = Mathf.Sqrt(d.Next()) * .95f; aside = d.Next() * 6.283f; } else { kind = 0; r = .10f + .90f * Mathf.Pow(d.Next(), .72f); aside = Bell() * (.26f + .20f * r) + (d.Next() < .16f ? .75f : 0); }
                float high = Bell() * (kind == 1 ? Mathf.Sqrt(Mathf.Max(0, 1 - r * r / .0576f)) : 1); var luck = d.Four(); if (kind == 3) luck.w = 0; int q = at.Count; foreach (var k in Corners) { at.Add(new Vector3(r, high, aside)); uv.Add(new Vector4(k.x, k.y, kind, i % 2)); b.Add(luck); } Quad(tri, q);
            }
            return Done(name, at, uv, b, null, tri);
        }

        // ---- the firebird, in metres of a bird ten metres wide
        internal static Mesh Bird()
        {
            if (meshes.TryGetValue("bird", out var had) && had) return had; var d = new Dice(3); var at = new List<Vector3>(); var uv = new List<Vector4>(); var b = new List<Vector4>(); var c = new List<Vector4>(); var tri = new List<int>();
            void Feather(Vector3[] line, float kind, Func<float, float> fan, Func<float, float> wide)
            {
                var luck = d.Four(); int first = at.Count, n = line.Length; for (int k = 0; k < n; k++) { float a = k / (n - 1f); var way = (line[Mathf.Min(k + 1, n - 1)] - line[Mathf.Max(k - 1, 0)]).normalized; for (int s = -1; s <= 1; s += 2) { at.Add(line[k]); uv.Add(new Vector4(s, a, kind, fan(a))); b.Add(luck); c.Add(new Vector4(way.x, way.y, way.z, wide(a))); } }
                for (int k = 0; k + 1 < n; k++) { int q = first + k * 2; tri.AddRange(new[] { q, q + 1, q + 2, q + 2, q + 1, q + 3 }); }
            }
            const float half = 5f;
            foreach (int side in new[] { -1, 1 })
            {
                // Long feathers along the arm, the last ones spread like fingers; two shorter rows over them; the arm itself.
                for (int row = 0; row < 3; row++)
                {
                    int n = row == 0 ? 25 : row == 1 ? 22 : 18; for (int i = 0; i < n; i++)
                    {
                        float s = Mathf.Lerp(.06f, .97f, (i + .5f) / n), arm = .55f * Mathf.Sin(s * 2.6f), swing = Mathf.Lerp(8, 74, Mathf.Pow(s, 1.7f)) * Mathf.Deg2Rad, len = (row == 0 ? Mathf.Lerp(1.7f, 2.75f, Mathf.Sin(s * 2.2f)) : row == 1 ? 1.15f : .66f) * (.92f + .16f * d.Next()); var line = new Vector3[9];
                        for (int k = 0; k < 9; k++) { float a = k / 8f, turn = swing * (.75f + .35f * a); line[k] = new Vector3(side * (.25f + s * (half - 1.7f) + Mathf.Sin(turn) * len * a), .03f * row + .05f * Mathf.Sin(a * 3), .55f + arm - Mathf.Cos(turn) * len * a); }
                        float w = (row == 0 ? .15f : row == 1 ? .13f : .11f), sx = s; Feather(line, 1, a => Mathf.Clamp01(Mathf.Abs(line[Mathf.RoundToInt(a * 8)].x) / half), a => w * (.55f + .75f * Mathf.Sin(Mathf.Min(1, a * 1.25f) * Mathf.PI * .62f)) * (a > .98f ? .35f : 1));
                    }
                }
                var bone = new Vector3[14]; for (int k = 0; k < 14; k++) { float s = k / 13f; bone[k] = new Vector3(side * (.12f + s * (half - 1.4f)), .05f, .60f + .55f * Mathf.Sin(s * 2.6f)); } for (int j = 0; j < 3; j++) Feather(bone, 1, a => Mathf.Clamp01(Mathf.Abs(bone[Mathf.RoundToInt(a * 13)].x) / half), a => .13f * (1.1f - .6f * a));
            }
            // Body and neck: short flames laid over one another; a head with a beak, an eye, and a crest of five.
            for (int i = 0; i < 84; i++) { float z = Mathf.Lerp(1.05f, -1.35f, (i + d.Next()) / 84), r = .40f * Mathf.Sqrt(Mathf.Clamp01(1 - Mathf.Pow((z + .10f) / 1.35f, 2))) + .05f, a = i * 2.39996f; var from = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * .85f, z); var line = new Vector3[5]; for (int k = 0; k < 5; k++) { float q = k / 4f; line[k] = from * (1 - .18f * q) + new Vector3(0, 0, -.62f * q) + from.normalized * (.05f * Mathf.Sin(q * 3)); line[k].z = from.z - .62f * q; } Feather(line, 0, _ => 0, q => .10f * (1.1f - .8f * q)); }
            Vector3 Neck(float q) => new Vector3(0, .10f + .62f * q + .10f * Mathf.Sin(q * 3.1f), .95f + .78f * q - .25f * q * q);
            for (int i = 0; i < 40; i++) { float q0 = (i + d.Next()) / 40 * .95f, r = Mathf.Lerp(.27f, .13f, q0), a = i * 2.39996f; var line = new Vector3[4]; for (int k = 0; k < 4; k++) { float q = k / 3f; line[k] = Neck(q0 - q * .16f) + new Vector3(Mathf.Cos(a), Mathf.Sin(a) * .8f, .15f) * r * (1 - .1f * q); } Feather(line, 0, _ => 0, q => .075f * (1.1f - .75f * q)); }
            var head = Neck(1); for (int i = 0; i < 16; i++) { var o = Sphere(i, 16) * .16f; o.z *= 1.25f; Feather(new[] { head + o + new Vector3(0, 0, .10f), head + o, head + o + new Vector3(0, 0, -.14f) }, 0, _ => 0, q => .075f * (1 - .5f * q)); }
            for (int i = 0; i < 3; i++) Feather(new[] { head + new Vector3(0, 0, .16f), head + new Vector3(0, -.02f, .32f), head + new Vector3(0, -.09f, .46f) }, 4, _ => 0, q => .055f * (1.05f - q));
            for (int i = 0; i < 5; i++) { float f = (i - 2) / 2f; var line = new Vector3[7]; for (int k = 0; k < 7; k++) { float q = k / 6f; line[k] = head + new Vector3(f * .20f * q, .12f + .60f * q - .10f * f * f * q, .02f - .52f * q * q); } Feather(line, 4, _ => 0, q => .035f * (1.2f - .6f * q) + (q > .9f ? .05f : 0)); }
            // The tail: eleven plumes, each with thin barbs beside it and an eye at its end.
            for (int i = 0; i < 11; i++)
            {
                float f = (i - 5) / 5f, reach = 1 - .24f * Mathf.Abs(f) - (i % 2 == 0 ? 0 : .13f); foreach (float beside in new[] { 0f, -.045f, .045f }) { var line = new Vector3[26]; float mine = f + beside; Feather(line, 2, _ => mine, q => (beside == 0 ? .085f : .035f) * (.75f + .8f * q)); int first = at.Count - 52; for (int k = 0; k < 52; k++) { var u = uv[first + k]; u.y *= reach * (beside == 0 ? 1 : .93f); uv[first + k] = u; } }
                var luck = d.Four(); int quad = at.Count; foreach (var k in Corners) { at.Add(Vector3.zero); uv.Add(new Vector4(k.x, k.y, 3, f)); b.Add(luck); c.Add(new Vector4(i % 2 == 0 ? .50f : .40f, 0, 0, reach)); } Quad(tri, quad);
            }
            return Done("bird", at, uv, b, c, tri);
        }
        /// Embers that leave the bird: from the wings' edges, the tail and the body. "comet": all from one point.
        internal static Mesh Embers(string from, int count)
        {
            string name = "embers " + from + count; if (meshes.TryGetValue(name, out var had) && had) return had; var d = new Dice(41); var at = new List<Vector3>(); var uv = new List<Vector4>(); var b = new List<Vector4>(); var c = new List<Vector4>(); var tri = new List<int>();
            for (int i = 0; i < count; i++)
            {
                var p = Vector3.zero; float kind = 0, fan = 0, along = 0, pick = d.Next(); if (from == "bird") { if (pick < .50f) { kind = 1; float s = Mathf.Sqrt(d.Next()); p = new Vector3((d.Next() < .5f ? -1 : 1) * s * 4.9f, 0, .4f - 1.9f * d.Next()); fan = s; along = .5f + .5f * d.Next(); } else if (pick < .92f) { kind = 2; fan = d.Next() * 2 - 1; along = Mathf.Sqrt(d.Next()); } else p = new Vector3(0, 0, -d.Next()); } else p = new Vector3(d.Next() - .5f, d.Next() - .5f, d.Next() - .5f) * .5f;
                var luck = d.Four(); luck.w = along; var own = d.Four(); own.x = (i + d.Next()) / count; int q = at.Count; foreach (var k in Corners) { at.Add(p); uv.Add(new Vector4(k.x, k.y, kind, fan)); b.Add(luck); c.Add(own); } Quad(tri, q);
            }
            return Done(name, at, uv, b, c, tri);
        }
        /// Three curtains: along, up, which.
        internal static Mesh Veil()
        {
            if (meshes.TryGetValue("veil", out var had) && had) return had; const int n = 260, h = 7; var at = new List<Vector3>(); var uv = new List<Vector4>(); var tri = new List<int>();
            for (int s = 0; s < 3; s++) { int first = at.Count; for (int i = 0; i <= n; i++) for (int k = 0; k <= h; k++) { at.Add(new Vector3(i / (float)n, Mathf.Pow(k / (float)h, 1.3f), s)); uv.Add(Vector4.zero); } for (int i = 0; i < n; i++) for (int k = 0; k < h; k++) { int q = first + i * (h + 1) + k; tri.AddRange(new[] { q, q + 1, q + h + 1, q + 1, q + h + 2, q + h + 1 }); } } return Done("veil", at, uv, null, null, tri);
        }
        internal static Mesh WheelSparks(int count)
        {
            string name = "wheel " + count; if (meshes.TryGetValue(name, out var had) && had) return had; var d = new Dice(8); var at = new List<Vector3>(); var uv = new List<Vector4>(); var b = new List<Vector4>(); var c = new List<Vector4>(); var tri = new List<int>();
            void Add(int jet, bool flame, float born) { var luck = d.Four(); luck.x = born; var own = d.Four(); int q = at.Count; foreach (var k in Corners) { at.Add(Vector3.zero); uv.Add(new Vector4(k.x, k.y, jet, flame ? 1 : 0)); b.Add(luck); c.Add(own); } Quad(tri, q); }
            for (int i = 0; i < count; i++) Add(i % 8 < 4 ? (i / 8) % 4 : i % 8 < 7 ? 4 + (i / 8) % 4 : 8 + (i / 8) % 7, false, d.Next()); for (int j = 0; j < 15; j++) Add(j, true, 0); for (int i = 0; i < count / 2; i++) Add(8 + i % 7, false, d.Next()); return Done(name, at, uv, b, c, tri);
        }

        internal static MeshRenderer Draw(Transform parent, string name, Mesh mesh, Material paint)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.layer = parent.gameObject.layer; go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = paint; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.enabled = false; return r;
        }
        /// The meshes of the bursts, one a step, while the hall is built: nobody waits for the first rocket.
        internal static IEnumerable<int> Warm()
        {
            foreach (var (shape, joints) in new[] { ("Comet", 34), ("Comet", 44), ("One", 26), ("One", 44), ("Fan", 4), ("Fan", 5), ("Fan", 8), ("Puff", 9), ("Heart", 10), ("Flower", 18), ("Flower", 16), ("Flower", 15), ("Flower", 14), ("Flower", 2), ("Willow", 13), ("Ball", 9), ("Palm", 16) }) { Stars(shape, joints); yield return 0; }
            foreach (int d in TheYear.Digits()) { Write(d); yield return 0; }
            foreach (var (shape, count) in new[] { ("Comet", 520), ("Comet", 200), ("Flower", 3400), ("Flower", 2200), ("Flower", 5200), ("Willow", 5200), ("Crystal", 6000), ("Ball", 420), ("Palm", 520) }) { Sparks(shape, count); yield return 0; }
            Flake(); yield return 0; Bird(); yield return 0; Embers("bird", 3600); yield return 0; Veil(); yield return 0; WheelSparks(2600); yield return 0; Galaxy(9000); yield return 0;
        }
        internal static void Forget()
        {
            foreach (var m in meshes.Values) if (m) Object.Destroy(m); foreach (var m in paints.Values) if (m) Object.Destroy(m); meshes.Clear(); paints.Clear(); SaluteSky.Forget();
        }
    }
}
