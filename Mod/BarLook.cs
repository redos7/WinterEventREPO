using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    /// A moment of the bar, as the room (or the studio) says it is.
    internal struct BarShow
    {
        internal float Time, Fire, Neon, Steam, Haze; internal float StreetDoor, HallDoor;
        /// Drawn at all: the room within, its picture in the mirror, the house from outside (its shadow falls in any case).
        internal bool Within, Mirror, House;
        /// Guests in the bar: feet (the estate's metres), how tall; and which way those near go.
        internal IReadOnlyList<Vector4> Guests; internal IReadOnlyList<Vector3> Paces;
        /// How far each wing of the doors is turned (degrees, more than 0 into the bar), in the order of `Wings`; without it both of a door by StreetDoor and HallDoor.
        internal IReadOnlyList<float> Swing;
        /// Whose shadow falls into the glass of the doors: feet and height of those near them, the nearest first, six at most.
        internal IReadOnlyList<Vector4> Figures;
    }
    // The bar «Полярная звезда» as it is drawn: shapes and baked light from Authoring/Bar (pack.py), the shaders of Authoring/Bar/Assets. It knows nothing of the game: the
    // studio draws with the very same class. Everything stands in the estate's metres under Root.
    internal sealed class BarLook
    {
        internal static Func<string, Stream> Open = name => typeof(BarLook).Assembly.GetManifestResourceStream("Bar." + name);
        internal static Func<string, Shader> Shade = FromBundle;
        static readonly Dictionary<string, Shader> shaders = new(); static bool bundled;
        static Shader FromBundle(string name)
        {
            if (!bundled)
            {
                bundled = true; if (Application.platform != RuntimePlatform.WindowsPlayer || GraphicsSettings.currentRenderPipeline || SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11) return null;
                AssetBundle bundle = null;
                try { using var s = Open("bar-d3d11"); if (s == null) return null; using var copy = new MemoryStream(); s.CopyTo(copy); bundle = AssetBundle.LoadFromMemory(copy.ToArray()); foreach (var shader in bundle.LoadAllAssets<Shader>()) if (shader && shader.isSupported) shaders[shader.name] = shader; }
                catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Bar shaders: " + e.Message); }
                finally { if (bundle) bundle.Unload(false); }
            }
            return shaders.TryGetValue("StarlightCabaret/" + name, out var found) ? found : null;
        }
        /// How far the dark is lifted against the game's own grading (Bar.cginc, `shown`): the room, its air, the house from outside; the glow round the sign. And how much stronger than in the plan the three real
        /// lamps burn, for whoever stands in their light; the room itself does not get brighter by them (`counted`). 7.2 was found in the game (31 Dec): before the counter the middle tone is .11, as in the picture the room
        /// was made after. Pale: how much of its own grey is laid into what is lifted.
        internal static Vector4 Show = new(7.2f, 2.2f, 2, 1); internal static float Lamps = 1.7f, Pale = .20f; float lamps = 1;
        /// The guests in the mirror: how far they are lifted (far less than the room: seen straight they are not lifted at all, and a bare skin looked like cream), how much of its own grey goes in, how much of the lamps' yellow goes out of their light.
        internal static Vector3 Bodies = new(2.6f, .5f, .45f);
        /// How dark the figure of somebody close behind it stands in a door's glass (0: none at all).
        internal static float Shadow = .72f; readonly Vector4[] figures = new Vector4[6];
        /// The guests themselves in that glass (Folk); false: plain figures of about their size.
        internal static bool Real = true;
        static byte[] Bytes(string name) { using var s = Open(name) ?? throw new FileNotFoundException("Missing part of the bar", name); using var m = new MemoryStream(); s.CopyTo(m); return m.ToArray(); }

        // ---- the packed file
        struct Corner { internal Vector3 P; internal uint N; internal uint C; internal Vector4 U; internal uint L; }
        sealed class Shape { internal string Name, Of; internal JObject Head; internal Corner[] V; internal int[] T; internal Bounds B; internal Mesh Mesh; }
        static readonly VertexAttributeDescriptor[] Layout = { new(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), new(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4), new(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm8, 4) };
        sealed class File1 { internal JObject Head; internal List<Shape> Shapes = new(); internal byte[] Grid; }
        static File1 Read(byte[] file)
        {
            if (file.Length < 12 || file[0] != 'B' || file[1] != 'A' || file[2] != 'R' || file[3] != '1') throw new InvalidDataException("bar.bin");
            int head = BitConverter.ToInt32(file, 4), whole = BitConverter.ToInt32(file, 8); var made = new File1 { Head = JObject.Parse(Encoding.UTF8.GetString(file, 12, head)) }; var d = new byte[whole]; using (var z = new DeflateStream(new MemoryStream(file, 12 + head, file.Length - 12 - head), CompressionMode.Decompress)) { int at = 0; while (at < whole) { int n = z.Read(d, at, whole - at); if (n <= 0) throw new InvalidDataException("bar.bin ends early"); at += n; } }
            foreach (JObject m in made.Head["meshes"])
            {
                int at = (int)m["at"], n = (int)m["vertices"], t = (int)m["triangles"] * 3; int[] Next(int count, int wide) { var a = new int[count]; uint sum = 0; for (int k = 0; k < count; k++) { uint v = 0; for (int b = 0; b < wide; b++) v |= (uint)d[at + b * count + k] << (8 * b); sum += v; a[k] = (int)(wide == 1 ? sum & 255 : wide == 2 ? sum & 65535 : sum); } at += count * wide; return a; }
                Vector3 lo = V(m["low"]), hi = V(m["high"]); float F(string s, int k) => (float)m[s][k]; int[] x = Next(n, 2), y = Next(n, 2), z = Next(n, 2), nx = Next(n, 1), ny = Next(n, 1), u = Next(n, 2), v = Next(n, 2), e0 = Next(n, 2), e1 = Next(n, 2), r = Next(n, 1), g = Next(n, 1), b1 = Next(n, 1), kind = Next(n, 1), lr = Next(n, 1), lg = Next(n, 1), lb = Next(n, 1), open = Next(n, 1);
                var s = new Shape { Name = (string)m["name"], Of = (string)m["of"], Head = m, V = new Corner[n], T = Next(t, 4), B = new Bounds((lo + hi) / 2, hi - lo) }; Vector3 span = (hi - lo) / 65535; float u0 = F("uv", 0), us = (F("uv", 2) - u0) / 65535, v0 = F("uv", 1), vs = (F("uv", 3) - v0) / 65535, a0 = F("extra", 0), a1 = (F("extra", 2) - a0) / 65535, b0 = F("extra", 1), b2 = (F("extra", 3) - b0) / 65535;
                for (int k = 0; k < n; k++)
                {
                    float p = (sbyte)nx[k] / 127f, q = (sbyte)ny[k] / 127f, w = 1 - Math.Abs(p) - Math.Abs(q); if (w < 0) { float o = p; p = (1 - Math.Abs(q)) * (o >= 0 ? 1 : -1); q = (1 - Math.Abs(o)) * (q >= 0 ? 1 : -1); } float l = 127f / (float)Math.Sqrt(p * p + q * q + w * w);
                    s.V[k] = new Corner { P = new Vector3(lo.x + x[k] * span.x, lo.y + y[k] * span.y, lo.z + z[k] * span.z), N = (uint)(byte)(sbyte)Math.Round(p * l) | (uint)(byte)(sbyte)Math.Round(q * l) << 8 | (uint)(byte)(sbyte)Math.Round(w * l) << 16, C = (uint)(r[k] | g[k] << 8 | b1[k] << 16 | kind[k] << 24), U = new Vector4(u0 + u[k] * us, v0 + v[k] * vs, a0 + e0[k] * a1, b0 + e1[k] * b2), L = (uint)(lr[k] | lg[k] << 8 | lb[k] << 16 | open[k] << 24) };
                }
                made.Shapes.Add(s);
            }
            { var g = made.Head["grid"]; int at = (int)g["at"], n = (int)g["count"][0] * (int)g["count"][1] * (int)g["count"][2] * 3; made.Grid = new byte[n]; byte sum = 0; for (int k = 0; k < n; k++) { sum += d[at + k]; made.Grid[k] = sum; } }
            return made;
        }
        static Vector3 V(JToken a) => new((float)a[0], (float)a[1], (float)a[2]);

        // ---- what stands there
        internal readonly GameObject Root; internal bool Ready { get; private set; } internal string Missing = ""; internal int Triangles { get; private set; }
        internal JObject Head => file?.Head; File1 file; readonly List<UnityEngine.Object> owned = new(); Material solid, outer, mirror, shows, bottle, glass, air, moving; readonly List<Renderer> link = new(), within = new(), house = new(); Renderer airs, smoke;
        /// The bartender's tools by their names in bar.json, their foot at their transform; the two wings of the grille (narrow their x to fold them away); the wings of the doors, the clock's hands.
        internal readonly Dictionary<string, Transform> Tools = new(); internal readonly Transform[] Grille = new Transform[2]; internal readonly List<(Transform Wing, float Shut, float Way, bool Street)> Wings = new(); internal Transform Hour, Minute;
        readonly List<(Transform At, Renderer[] Drawn)> moves = new(); MaterialPropertyBlock block; readonly Plan plan;
        internal sealed class Plan
        {
            internal readonly JObject All; internal Plan(string text) { All = JObject.Parse(text); }
            internal JToken this[string name] => All[name]; internal float N(params object[] way) { JToken t = All; foreach (var w in way) t = t[w]; return (float)t; }
        }
        internal static Plan Read() => new(Encoding.UTF8.GetString(Bytes("plan.json")));
        internal BarLook(Transform parent, Plan plan) { this.plan = plan; Root = new GameObject("Bar «Полярная звезда»"); Root.transform.SetParent(parent, false); }
        T Own<T>(T o) where T : UnityEngine.Object { owned.Add(o); return o; }
        Texture2D Sheet(string name, bool linear, bool repeat) { var t = Own(new Texture2D(2, 2, TextureFormat.RGB24, true, linear) { name = "Bar " + name, wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 6 }); ImageConversion.LoadImage(t, Bytes(name), false); if (name == "sheet.jpg") t.Compress(true); t.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp; t.Apply(false, true); return t; }
        Material Paint(string name) { var s = Shade(name); if (!s) { Missing += name + " "; return null; } return Own(new Material(s) { name = "Bar " + name }); }

        internal IEnumerator Raise()
        {
            solid = Paint("BarSolid"); mirror = Paint("BarMirror"); shows = Paint("BarArch"); bottle = Paint("BarBottle"); glass = Paint("BarGlass"); air = Paint("BarAir"); if (Missing.Length > 0) yield break; outer = Own(new Material(solid) { name = "Bar outside" }); moving = Own(new Material(solid) { name = "Bar moving" }); outer.SetVector("_Out", new Vector4(1, 1, 0, 0));
            var bytes = Bytes("bar.bin"); var letters = Bytes("script.bin"); var reading = Task.Run(() => { try { hand = BarScript.Read(letters); } catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] The bar's sign cannot be written: " + e.Message); } return Read(bytes); }); while (!reading.IsCompleted) yield return reading; if (reading.IsFaulted) { Missing = reading.Exception.GetBaseException().Message; yield break; } file = reading.Result;
            Texture2D sheet = Sheet("sheet.jpg", false, false); yield return null; Texture2D ferns = Sheet("ferns.png", true, true), round = Sheet("round.jpg", true, true); yield return null; foreach (var m in new[] { solid, outer, moving, mirror, bottle, glass }) { m.SetTexture("_Sheet", sheet); m.SetTexture("_Ferns", ferns); m.SetTexture("_Round", round); }
            foreach (var s in file.Shapes)
            {
                var mesh = s.Mesh = Own(new Mesh { name = "Bar " + s.Name }); mesh.SetVertexBufferParams(s.V.Length, Layout); mesh.SetVertexBufferData(s.V, 0, 0, s.V.Length, 0, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices); bool small = s.V.Length < 65536; mesh.SetIndexBufferParams(s.T.Length, small ? IndexFormat.UInt16 : IndexFormat.UInt32);
                if (small) { var t = new ushort[s.T.Length]; for (int k = 0; k < t.Length; k++) t[k] = (ushort)s.T[k]; mesh.SetIndexBufferData(t, 0, 0, t.Length); } else mesh.SetIndexBufferData(s.T, 0, 0, s.T.Length); mesh.subMeshCount = 1; mesh.SetSubMesh(0, new SubMeshDescriptor(0, s.T.Length), MeshUpdateFlags.DontRecalculateBounds); mesh.bounds = s.B; mesh.UploadMeshData(true); s.V = null; s.T = null; yield return null;
            }
            foreach (var s in file.Shapes)
            {
                if ((bool?)s.Head["moves"] == true) continue; Triangles += (int)s.Head["triangles"]; bool outside = (bool?)s.Head["outside"] == true; var r = Draw(s, Root.transform, outside ? outer : null); (outside ? house : (bool?)s.Head["always"] == true ? link : within).Add(r); if (outside) r.shadowCastingMode = ShadowCastingMode.TwoSided;
                if ((bool?)s.Head["mirrored"] == true) turned.Add(s.Mesh);
            }
            block = new MaterialPropertyBlock(); Moving(); Air(); yield return null; Fixed(); Ready = true;
        }
        MeshRenderer Draw(Shape s, Transform parent, Material with) { var o = new GameObject("Bar " + s.Name); o.transform.SetParent(parent, false); o.layer = Root.layer; o.AddComponent<MeshFilter>().sharedMesh = s.Mesh; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = with ? with : s.Of == "bottle" ? bottle : s.Of == "glass" ? glass : solid; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera; return r; }
        /// A thing that can be moved, made of the shapes of this name.
        readonly HashSet<Renderer> doors = new();
        Transform Thing(string name, Transform parent, bool door = false) { var t = new GameObject(name).transform; t.SetParent(parent, false); t.gameObject.layer = Root.layer; var drawn = new List<Renderer>(); foreach (var s in file.Shapes) if (s.Name == name) { drawn.Add(Draw(s, t, s.Of == "solid" ? moving : null)); Triangles += (int)s.Head["triangles"]; if (door && s.Of == "solid") { var r = Draw(s, t, mirror); r.gameObject.name += ", in the mirror"; r.localBounds = new Bounds(Vector3.zero, Vector3.one * 60); doors.Add(r); drawn.Add(r); } } moves.Add((t, drawn.ToArray())); return t; }
        void Moving()
        {
            foreach (var w in Head["wings"]) { bool street = ((string)w["name"]).StartsWith("street", StringComparison.Ordinal); var t = Thing((string)w["mesh"], Root.transform, true); t.name = "Door " + (string)w["name"]; t.localPosition = V(w["at"]); float shut = (float)w["turn"]; t.localRotation = Quaternion.Euler(0, shut, 0); Wings.Add((t, shut, (float)w["opens"], street)); }
            foreach (var u in plan["tools"]) { var t = Thing("tool " + (string)u[0], Root.transform); t.localPosition = new Vector3((float)u[1], (float)u[2], (float)u[3]); t.localRotation = Quaternion.Euler(0, (float)u[4], 0); Tools[(string)u[0]] = t; }
            float z = plan.N("grille", "z"), x0 = plan.N("grille", "x", 0), x1 = plan.N("grille", "x", 1); for (int k = 0; k < 2; k++) { var t = Grille[k] = Thing("grille", Root.transform); t.name = "Grille " + (k == 0 ? "west" : "east"); t.localPosition = new Vector3(k == 0 ? x0 : x1, 0, z); t.localRotation = Quaternion.Euler(0, k * 180, 0); } Fold(1);
            foreach (var m in plan["machines"]) if ((string)m[0] == "clock") { var q = Quaternion.Euler(0, (float)m[4], 0); var at = new Vector3((float)m[1], (float)m[2], (float)m[3]); Hour = Thing("hour hand", Root.transform); Minute = Thing("minute hand", Root.transform); Hour.localPosition = at + q * Vector3.forward * .035f; Minute.localPosition = at + q * Vector3.forward * .039f; Hour.localRotation = Minute.localRotation = q; }
        }
        /// How far the grille is folded away: 0 it stands before the bottles, 1 it is gone from sight at both ends.
        internal void Fold(float k) { foreach (var g in Grille) if (g) { g.localScale = new Vector3(Mathf.Lerp(1, .06f, k), 1, 1); bool there = k < .985f; if (g.gameObject.activeSelf != there) g.gameObject.SetActive(there); } }
        /// The clock over the hall's door shows this time of day (hours).
        internal void Tell(float hours) { if (!Hour) return; Quaternion q = Quaternion.Euler(0, 90, 0); Hour.localRotation = q * Quaternion.Euler(0, 0, hours / 12 * 360); Minute.localRotation = q * Quaternion.Euler(0, 0, hours * 360 % 360); }

        // ---- light for things that move, from the grid
        internal Color LightAt(Vector3 p)
        {
            var g = file.Head["grid"]; if (low == default) { low = V(g["low"]); step = V(g["step"]); nx = (int)g["count"][0]; ny = (int)g["count"][1]; nz = (int)g["count"][2]; } var q = p - low; q = new Vector3(Mathf.Clamp(q.x / step.x, 0, nx - 1.001f), Mathf.Clamp(q.y / step.y, 0, ny - 1.001f), Mathf.Clamp(q.z / step.z, 0, nz - 1.001f)); int x = (int)q.x, y = (int)q.y, z = (int)q.z; float a = q.x - x, b = q.y - y, c = q.z - z; int all = nx * ny * nz; Color s = Color.black;
            for (int k = 0; k < 8; k++) { int i = ((x + (k & 1)) * ny + y + (k >> 1 & 1)) * nz + z + (k >> 2); float w = ((k & 1) == 1 ? a : 1 - a) * ((k & 2) == 2 ? b : 1 - b) * ((k & 4) == 4 ? c : 1 - c); float L(int ch) { float v = file.Grid[i + ch * all] / 255f; return v * v * 2; } s += new Color(L(0), L(1), L(2)) * w; } s.a = 1; return s;
        }
        Vector3 low, step; int nx, ny, nz;

        // ---- the air
        void Air()
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color>(); var u = new List<Vector4>(); var m = new List<Vector4>(); var t = new List<int>(); var rng = new System.Random(19); float R() => (float)rng.NextDouble();
            void Card(Vector3 at, int kind, float seed, Vector4 more, Color tint) { int i = v.Count; for (int k = 0; k < 4; k++) { v.Add(at); n.Add(Vector3.up); c.Add(tint); u.Add(new Vector4(k == 0 || k == 3 ? -1 : 1, k < 2 ? -1 : 1, kind, seed)); m.Add(more); } t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 }); }
            Color warm = new(1, .66f, .34f); float hx = plan.N("hearth", "x"), s0 = plan.N("room", "z", 0);
            for (int k = 0; k < 7; k++) Card(new Vector3(hx + (k - 3) * .085f + (R() - .5f) * .03f, .15f, s0 + .22f + .09f * (k % 3)), 0, R(), new Vector4(.075f + .035f * R(), .30f + .20f * (1 - Mathf.Abs(k - 3) / 3f), 0, 0), Color.white);
            for (int k = 0; k < 26; k++) Card(new Vector3(hx + (R() - .5f) * .5f, .18f, s0 + .30f + R() * .12f), 1, R(), new Vector4(.0045f + .003f * R(), 0, .30f + .35f * R(), .45f + .3f * R()), Color.white);
            foreach (var q in plan["machines"]) if ((string)q[0] == "espresso machine") for (int k = 0; k < 14; k++) Card(new Vector3((float)q[1] + (k % 2 == 0 ? -.13f : .13f), (float)q[2] + .30f, (float)q[3] - .10f), 2, R(), new Vector4(.055f, .11f, .22f + .1f * R(), .55f), new Color(.80f, .78f, .74f));
            foreach (var l in plan["lamps"])
            {
                string what = (string)l[0]; var at = new Vector3((float)l[1], (float)l[2], (float)l[3]); if (what != "pendant" && !what.StartsWith("shade", StringComparison.Ordinal)) { if (what == "sconce") Card(at, 6, 0, new Vector4(.24f, .16f, 0, 0), new Color(1, .56f, .22f)); if (what == "candle") Card(at, 6, 0, new Vector4(.11f, .20f, 0, 0), new Color(1, .56f, .22f)); continue; }
                Card(at + Vector3.up * .01f, 6, 0, new Vector4(.34f, .20f, 0, 0), warm); int i = v.Count; const int sides = 20; float r0 = .13f, r1 = .74f, deep = what == "pendant" ? .95f : 1.30f; for (int k = 0; k <= sides; k++) for (int e = 0; e < 5; e++) { float a = k * 2 * Mathf.PI / sides, y = e / 4f, r = Mathf.Lerp(r0, r1, y); var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); v.Add(at + o * r + Vector3.down * (y * deep + .02f)); n.Add((o * deep + Vector3.up * (r1 - r0)).normalized); c.Add(warm * .052f); u.Add(new Vector4(0, y, 4, R())); m.Add(Vector4.zero); } for (int k = 0; k < sides; k++) for (int e = 0; e < 4; e++) { int a = i + k * 5 + e; t.AddRange(new[] { a, a + 1, a + 5, a + 1, a + 6, a + 5 }); }
                for (int k = 0; k < 16; k++) { float a = R() * 6.28f, r = .6f * Mathf.Sqrt(R()); Card(at + new Vector3(Mathf.Cos(a) * r, -.1f - 1.1f * R(), Mathf.Sin(a) * r), 3, R(), new Vector4(.0016f + .0014f * R(), .55f, 0, .10f), warm); }
            }
            float dz0 = plan.N("street", "z", 0), dz1 = plan.N("street", "z", 1), e1 = plan.N("room", "x", 1); for (int k = 0; k < 90; k++) Card(new Vector3(e1 + .05f, .5f + 1.7f * R(), Mathf.Lerp(dz0 + .1f, dz1 - .1f, R())), 5, R(), new Vector4(.006f + .007f * R(), 0, .45f + .35f * R(), 1.2f + 1.3f * R()), new Color(.62f, .74f, .95f));
            Card(new Vector3(hx, .42f, s0 + .50f), 6, 0, new Vector4(.95f, .15f, 0, 0), new Color(1, .42f, .12f));
            airs = Cloth("Air of the bar", v, n, c, u, m, t); v.Clear(); n.Clear(); c.Clear(); u.Clear(); m.Clear(); t.Clear();
            for (int k = 0; k < 16; k++) Card(new Vector3(hx, 5.95f, s0 + .18f), 7, k / 16f + R() * .03f, new Vector4(.42f, .20f, .055f, 5.5f), new Color(.17f, .20f, .28f)); foreach (float z in new[] { dz0 - .20f, dz1 + .20f }) Card(new Vector3(e1 + .31f, 1.94f, z), 6, 0, new Vector4(.55f, .22f, 0, 0), warm); smoke = Cloth("Smoke and lanterns of the bar", v, n, c, u, m, t);
        }
        Renderer Cloth(string name, List<Vector3> v, List<Vector3> n, List<Color> c, List<Vector4> u, List<Vector4> m, List<int> t) { var mesh = Own(new Mesh { name = name }); mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetColors(c); mesh.SetUVs(0, u); mesh.SetUVs(1, m); mesh.SetTriangles(t, 0); mesh.RecalculateBounds(); var b = mesh.bounds; b.Expand(2.5f); mesh.bounds = b; mesh.UploadMeshData(true); var o = new GameObject(name); o.transform.SetParent(Root.transform, false); o.layer = Root.layer; o.AddComponent<MeshFilter>().sharedMesh = mesh; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = air; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; return r; }

        // ---- the sign: the name somebody gave his server, bent in glass (BarScript); one mesh, its tubes and the light round them
        BarScript hand; string asked, otherwise; Task<Neon> bending; Mesh sign; MeshRenderer signed;
        sealed class Neon { internal Corner[] V; internal int[] T; internal int Tubes; internal Bounds B; internal string Lines; }
        /// Writes this name over the bar (`instead` if nothing of it can be written). It is bent beside the game's own thread and hung up by Draw as soon as it is done; to ask for what hangs there already costs nothing.
        internal void Sign(string name, string instead)
        {
            if (!Ready || hand == null || bending != null || name == asked && instead == otherwise) return; asked = name; otherwise = instead; float x = plan.N("back", "sign", 0), y = plan.N("back", "sign", 1), wall = plan.N("room", "z", 1); bending = Task.Run(() => Bend(name, instead, x, y, wall));
        }
        internal bool Writing => bending != null;
        // The light that falls on it was worked out with the rest of the room, for «Полярная звезда», and hardly changes from letter to letter: from the south, from above, from below, from the wall; the fourth number how open it lies.
        static readonly Vector4 South = new(.192f, .117f, .073f, .85f), Above = new(.100f, .064f, .031f, .31f), Below = new(.183f, .121f, .071f, .42f), Wall = new(.007f, .007f, .003f, .02f);
        Neon Bend(string name, string instead, float x, float y, float wall)
        {
            var laid = hand.Lay(name, instead); var g = BarScript.Bend(laid, x, y, wall - .335f); int n = g.Of.Count; float half = laid.Half; int along = Math.Max(1, (int)Math.Round((2 * half - .15f) / .40f) + 1), cards = along + 2; int points = 0, bands = 0; foreach (var s in laid.Strokes) { points += s.Count + 2; bands += s.Count + 1; } var v = new Corner[n + 4 * cards + 2 * points]; var t = new int[g.T.Count + 6 * cards + 6 * bands]; g.T.CopyTo(t);
            static uint Byte(float k) => (uint)Math.Max(0, Math.Min(255, (int)Math.Round(k * 255))); static uint Four(float a, float b, float c, uint d) => Byte(a) | Byte(b) << 8 | Byte(c) << 16 | d << 24; static uint Root(float a, float b, float c, uint d) => Four((float)Math.Sqrt(a), (float)Math.Sqrt(b), (float)Math.Sqrt(c), d); static uint Way(float k) => (byte)(sbyte)Math.Round(Math.Max(-1, Math.Min(1, k)) * 127);
            uint[] paint = { Root(1, .70f, .34f, 24), Root(.40f, .80f, 1, 24), Root(.045f, .045f, .05f, 17), Root(.86f, .56f, .22f, 1) }; float[] burns = { 1.9f, 1.7f, 0, 0 };          // (24, 17, 1: neon, iron and brass among the kinds of Bar.cginc)
            for (int k = 0; k < n; k++)
            {
                float a = g.N[3 * k], b = g.N[3 * k + 1], c = g.N[3 * k + 2]; byte of = g.Of[k]; var l = (c < 0 ? South : Wall) * (c * c) + (b > 0 ? Above : Below) * (b * b) + (Above + Below) * (a * a / 2);
                v[k] = new Corner { P = new Vector3(g.P[3 * k], g.P[3 * k + 1], g.P[3 * k + 2]), N = Way(a) | Way(b) << 8 | Way(c) << 16, C = paint[of], U = new Vector4(0, 0, burns[of], 0), L = Root(l.x / 2, l.y / 2, l.z / 2, Byte(of == BarScript.Brass ? .57f : l.w)) };
            }
            int i = n, j = g.T.Count; void Card(float cx, float wide, float strong, uint tint) { for (int k = 0; k < 4; k++) v[i + k] = new Corner { P = new Vector3(cx, y, wall - .36f), N = Way(0) | Way(1) << 8, C = tint, U = new Vector4(k == 0 || k == 3 ? -1 : 1, k < 2 ? -1 : 1, 6, 1), L = Four(wide, strong, 0, 0) }; foreach (int k in new[] { 0, 2, 1, 0, 3, 2 }) t[j++] = i + k; i += 4; }
            for (int k = 0; k < along; k++) Card(along == 1 ? x : x + (half - .075f) * (2f * k / (along - 1) - 1), .36f, .10f, Four(1, .64f, .28f, 255)); for (int e = -1; e <= 1; e += 2) Card(x + e * laid.Stars, .34f, .22f, Four(.36f, .72f, 1, 255));
            // A band of light along every tube, a hand's breadth wide and just before it: the game draws few lines, and a thin tube alone breaks into dots from the door.
            float broad = .046f * (.6f + .4f * laid.Size); uint amber = Four(1, .60f, .24f, 255), soft = Four(0, .34f, 0, 0);
            foreach (var s in laid.Strokes)
            {
                int c = s.Count, first = i; for (int k = -1; k <= c; k++)
                {
                    int at = Math.Max(0, Math.Min(c - 1, k)); var p = s[Math.Max(0, at - 1)]; var q = s[Math.Min(c - 1, at + 1)]; float dx = q.X - p.X, dy = q.Y - p.Y, d = Math.Max(1e-6f, (float)Math.Sqrt(dx * dx + dy * dy)); dx *= broad / d; dy *= broad / d; float over = k < 0 ? -1 : k == c ? 1 : 0;
                    for (int e = -1; e <= 1; e += 2) v[i++] = new Corner { P = new Vector3(x + s[at].X + dx * over - dy * e, y - .01f + s[at].Y + dy * over + dx * e, wall - .350f), N = Way(0) | Way(1) << 8, C = amber, U = new Vector4(e, over, 8, 1), L = soft };
                }
                for (int k = 0; k <= c; k++) { int a = first + 2 * k; t[j++] = a; t[j++] = a + 1; t[j++] = a + 2; t[j++] = a + 1; t[j++] = a + 3; t[j++] = a + 2; }
            }
            return new Neon { V = v, T = t, Tubes = g.T.Count, Lines = string.Join(" | ", laid.Lines), B = new Bounds(new Vector3(x, y, wall - .335f), new Vector3(2 * laid.Stars + 1, .9f, .7f)) };
        }
        void Hang()
        {
            var done = bending; bending = null; if (done.IsFaulted) { Debug.LogWarning("[Starlight Cabaret] The bar's sign: " + done.Exception.GetBaseException().Message); return; } var s = done.Result; const MeshUpdateFlags plain = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
            var mesh = new Mesh { name = "Bar sign" }; mesh.SetVertexBufferParams(s.V.Length, Layout); mesh.SetVertexBufferData(s.V, 0, 0, s.V.Length, 0, plain); mesh.SetIndexBufferParams(s.T.Length, IndexFormat.UInt32); mesh.SetIndexBufferData(s.T, 0, 0, s.T.Length, plain); mesh.subMeshCount = 2; mesh.SetSubMesh(0, new SubMeshDescriptor(0, s.Tubes), plain); mesh.SetSubMesh(1, new SubMeshDescriptor(s.Tubes, s.T.Length - s.Tubes), plain); mesh.bounds = s.B; mesh.UploadMeshData(true);
            if (!signed) { signed = Draw(new Shape { Name = "sign", Of = "solid", Mesh = mesh }, Root.transform, null); signed.sharedMaterials = new[] { solid, air }; within.Add(signed); } else signed.GetComponent<MeshFilter>().sharedMesh = mesh;
            if (sign) UnityEngine.Object.DestroyImmediate(sign); sign = mesh; Debug.Log("[Starlight Cabaret] The bar's sign: " + s.Lines);
        }

        // ---- the mirror behind the bottles, and who stands behind the doors: pictures drawn before the camera's own
        // Every guest is drawn by his own materials, as the camera itself would draw him: his colour, his costume's cloth, lace and embroidery are what those say, whatever names they keep them under
        // (2.37.1: the game's own skin has no _Color, and whoever looked into the mirror saw himself white).
        CommandBuffer twins, folk; Camera twinned, folked; bool hooked, mirrored; Material presence; Renderer archway; const CameraEvent First = CameraEvent.BeforeGBuffer; readonly RenderTexture[] arch_ = new RenderTexture[5]; RenderTexture behind, behindSkin, behindDepth; readonly List<Mesh> turned = new(); readonly List<(GameObject Who, Vector3 At)> inMirror = new(); readonly List<GameObject> inGlass = new(); readonly Vector4[] archAt = new Vector4[9], archLit = new Vector4[9];
        static readonly List<Renderer> parts = new(); static readonly ShaderTagId LightMode = new("LightMode"); static readonly int EyeAt = Shader.PropertyToID("_WorldSpaceCameraPos"); readonly Dictionary<int, int> passes = new(); readonly Dictionary<int, Material> skins = new();
        static readonly string[] Pictures = { "_MainTex", "_AlbedoTexture", "_Albedo", "_BaseMap", "_AlbedoMap", "_Texture" }, Colours = { "_AlbedoColor", "_Color", "_BaseColor", "_TintColor" };
        /// Which of a material's passes fills a deferred picture (-1: none; then BarGuest stands in for it).
        int PassOf(Material m) { var s = m.shader; int id = s.GetInstanceID(); if (passes.TryGetValue(id, out int p)) return p; p = -1; for (int k = 0; k < m.passCount && p < 0; k++) if (string.Equals(s.FindPassTagValue(k, LightMode).name, "Deferred", StringComparison.OrdinalIgnoreCase)) p = k; Debug.Log("[Starlight Cabaret] The bar's mirror: «" + s.name + "» " + (p >= 0 ? "draws itself" : "is drawn plain")); return passes[id] = p; }
        Material Skin(Material of)
        {
            if (!skins.TryGetValue(of.GetInstanceID(), out var m) || !m) { var s = Shade("BarGuest"); if (!s) return null; skins[of.GetInstanceID()] = m = Own(new Material(s) { name = "In the bar's mirror: " + of.name }); if (of.IsKeywordEnabled("_ALPHATEST_ON")) m.SetFloat("_Cut", of.HasProperty("_Cutoff") ? Mathf.Clamp(of.GetFloat("_Cutoff"), .05f, .95f) : .5f); }
            var picture = Array.Find(Pictures, n => of.HasProperty(n) && of.GetTexture(n)); var tint = Array.Find(Colours, of.HasProperty); if (picture != null) { m.SetTexture("_MainTex", of.GetTexture(picture)); m.SetTextureScale("_MainTex", of.GetTextureScale(picture)); m.SetTextureOffset("_MainTex", of.GetTextureOffset(picture)); }
            m.SetColor("_Color", tint != null ? of.GetColor(tint) : Color.white); m.SetColor("_Glow", of.IsKeywordEnabled("_EMISSION") && of.HasProperty("_EmissionColor") ? of.GetColor("_EmissionColor") : Color.black); return m;
        }
        int Guest(CommandBuffer into, GameObject g)
        {
            if (!g) return 0; int drawn = 0; g.GetComponentsInChildren(false, parts);
            foreach (var r in parts)
            {
                if (!r.enabled || r.forceRenderingOff || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly || r is not (MeshRenderer or SkinnedMeshRenderer)) continue; int subs = r is SkinnedMeshRenderer k ? k.sharedMesh ? k.sharedMesh.subMeshCount : 0 : r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh ? f.sharedMesh.subMeshCount : 0; var mats = r.sharedMaterials;
                // (What is transparent is left out: spectacles, veils.)
                for (int s = 0; s < subs && s < mats.Length; s++) { var m = mats[s]; if (!m || m.renderQueue > 2500) continue; int pass = PassOf(m); if (pass < 0) { m = Skin(m); pass = 0; if (!m) continue; } into.DrawRenderer(r, m, s, pass); drawn++; }
            }
            parts.Clear(); return drawn;
        }
        static RenderTexture Sheet(ref RenderTexture t, int w, int h, int depth, RenderTextureFormat format, string name, bool copies = false)
        {
            if (t && t.width == w && t.height == h) return t; Gone(ref t); return t = new RenderTexture(w, h, depth, format, RenderTextureReadWrite.Linear) { name = name, useMipMap = copies, autoGenerateMips = false, filterMode = copies ? FilterMode.Trilinear : FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        }
        static void Gone(ref RenderTexture t) { if (t) { t.Release(); UnityEngine.Object.Destroy(t); } t = null; }
        /// Who is seen in the mirror from now on (where each stands: the estate's metres), and in the doors' glass; both pictures are drawn when `cam` begins its own.
        internal void Look(Camera cam, List<(GameObject Who, Vector3 At)> who, List<GameObject> behindDoors)
        {
            inMirror.Clear(); inGlass.Clear(); if (who != null) inMirror.AddRange(who); if (behindDoors != null) inGlass.AddRange(behindDoors); bool mirror_ = Ready && cam && mirrored, glass_ = Ready && cam && Real && Shadow > 0 && inGlass.Count > 0;
            if (twinned && (twinned != cam || !mirror_)) Still(); if (folked && (folked != cam || !glass_)) Unfolk();
            if (mirror_ && !twinned) { twins ??= new CommandBuffer { name = "The bar's mirror" }; cam.AddCommandBuffer(First, twins); twinned = cam; } if (glass_ && !folked) { folk ??= new CommandBuffer { name = "Guests behind the bar's doors" }; cam.AddCommandBuffer(First, folk); folked = cam; }
            bool want = twinned || folked; if (want != hooked) { hooked = want; if (want) Camera.onPreCull += Before; else Camera.onPreCull -= Before; }
        }
        void Still() { if (twinned && twins != null) twinned.RemoveCommandBuffer(First, twins); twinned = null; }
        void Unfolk() { if (folked && folk != null) folked.RemoveCommandBuffer(First, folk); folked = null; }
        bool troubled;
        void Before(Camera cam)
        {
            try { if (cam == twinned) Reflect(cam); if (cam == folked) Folk(cam); }
            catch (Exception e) { if (!troubled) Debug.LogWarning("[Starlight Cabaret] The bar's mirror or its doors' glass: " + e.GetType().Name + " " + e.Message); troubled = true; }
        }
        readonly RenderTargetIdentifier[] four = new RenderTargetIdentifier[4];
        /// The room turned over at the glass, then the guests, both with the whole depth of a picture of their own: what hangs a hair before a wall stays before it (pressed into the few centimetres behind the glass it flickered).
        internal int Reflect(Camera cam)
        {
            int w = cam.pixelWidth, h = cam.pixelHeight; for (int k = 0; k < 5; k++) Sheet(ref arch_[k], w, h, k == 4 ? 32 : 0, k == 4 ? RenderTextureFormat.Depth : k == 3 ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32, "The bar's mirror " + k); for (int k = 0; k < 4; k++) four[k] = arch_[k];
            var view = cam.worldToCameraMatrix; var lens = cam.projectionMatrix; var eye = cam.transform.position; var inn = Root.transform.worldToLocalMatrix; var back = Root.transform.localToWorldMatrix; twins.Clear();
            twins.SetRenderTarget(arch_[3]); twins.ClearRenderTarget(false, true, Color.white); twins.SetRenderTarget(arch_[0]); twins.ClearRenderTarget(false, true, Color.clear); twins.SetRenderTarget(four, arch_[4]); twins.ClearRenderTarget(true, false, Color.clear); twins.SetViewProjectionMatrices(view, lens); foreach (var m in turned) twins.DrawMesh(m, back, mirror, 0, 0);
            var over = Matrix4x4.identity; over.m22 = -1; over.m23 = 2 * arch.A.x; var turn = back * over * inn; twins.SetViewProjectionMatrices(view * turn, lens); twins.SetInvertCulling(true); twins.SetGlobalVector(EyeAt, turn.MultiplyPoint3x4(eye)); int drawn = 0, n = 0;
            foreach (var (g, at) in inMirror) { if (!g || n == archAt.Length) continue; var l = LightAt(at + Vector3.up); archAt[n] = at + Vector3.up; float grey = l.r * .3f + l.g * .59f + l.b * .11f; l = Color.Lerp(l, new Color(grey, grey, grey), Bodies.z); archLit[n++] = new Vector4(l.r + .05f, l.g + .05f, l.b + .06f, 1); drawn += Guest(twins, g); }
            twins.SetInvertCulling(false); twins.SetGlobalVector(EyeAt, eye); twins.SetViewProjectionMatrices(view, lens); var a = archway.sharedMaterial; var e = inn.MultiplyPoint3x4(eye);
            a.SetTexture("_ArchSkin", arch_[0]); a.SetTexture("_ArchTurn", arch_[2]); a.SetTexture("_ArchLight", arch_[3]); a.SetVector("_ArchEye", new Vector4(e.x, e.y, e.z, n)); a.SetVectorArray("_ArchAt", archAt); a.SetVectorArray("_ArchLit", archLit); return drawn;
        }
        /// Who stands behind the doors' glass, from where one's own eye is, in half as many points: only how deep in the picture somebody is counts; the panes look it up at their own place (Bar.cginc, `folk`).
        internal int Folk(Camera cam)
        {
            if (!presence) { var s = Shade("BarFolk"); if (!s || !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGHalf)) { Real = false; return 0; } presence = Own(new Material(s) { name = "Behind the bar's doors" }); }
            int w = Mathf.Max(160, cam.pixelWidth / 2), h = Mathf.Max(90, cam.pixelHeight / 2); Sheet(ref behindSkin, w, h, 0, RenderTextureFormat.ARGB32, "Behind the bar's doors, skin"); Sheet(ref behindDepth, w, h, 32, RenderTextureFormat.Depth, "Behind the bar's doors, depth"); Sheet(ref behind, w, h, 0, RenderTextureFormat.RGHalf, "Behind the bar's doors", true);
            var view = cam.worldToCameraMatrix; var lens = cam.projectionMatrix; var card = GL.GetGPUProjectionMatrix(lens, true); var eye = cam.transform.position; folk.Clear(); folk.SetRenderTarget(new RenderTargetIdentifier(behindSkin), new RenderTargetIdentifier(behindDepth)); folk.ClearRenderTarget(true, true, Color.clear); folk.SetViewProjectionMatrices(view, lens); int drawn = 0; foreach (var g in inGlass) drawn += Guest(folk, g);
            presence.SetVector("_FolkDepth", new Vector4(1 / card.m23, card.m22 / card.m23, SystemInfo.usesReversedZBuffer ? 0 : 1, 0)); folk.Blit(behindDepth, behind, presence, 0); folk.GenerateMips(behind); folk.SetViewProjectionMatrices(view, lens);
            var at = Root.transform.worldToLocalMatrix.MultiplyPoint3x4(eye); moving.SetTexture("_BarFolk", behind); moving.SetMatrix("_FolkAt", card * view * Root.transform.localToWorldMatrix); moving.SetVector("_FolkEye", new Vector4(at.x, at.y, at.z, .5f * h * Mathf.Abs(lens.m11))); moving.SetVector("_FolkSize", new Vector4(1f / w, 1f / h, 0, 0)); return drawn;
        }

        // ---- what does not change, and what does
        IEnumerable<Material> All() { yield return solid; yield return outer; yield return moving; yield return mirror; yield return shows; yield return bottle; yield return glass; yield return air; }
        void Fixed()
        {
            var at = new Vector4[3]; var paint = new Vector4[3]; int q = 0; foreach (var l in plan["real"]) { at[q] = new Vector4((float)l[1], (float)l[2], (float)l[3], 1 / ((float)l[6] * (float)l[6])); paint[q++] = new Vector4((float)l[4][0], (float)l[4][1], (float)l[4][2]) * (float)l[5]; } var e = Head["eye"]; float w0 = plan.N("room", "x", 0), w1 = plan.N("room", "x", 1), s = plan.N("room", "z", 0), n = plan.N("room", "z", 1); var mi = plan["back"]["mirror"]; var bays = plan["back"]["bays"];
            real = (at, paint); foreach (var m in All()) { m.SetVectorArray("_RealAt", at); m.SetVectorArray("_RealColour", paint); m.SetVector("_RoundEye", V(e)); m.SetVector("_RoundLow", new Vector4(w0, 0, s)); m.SetVector("_RoundHigh", new Vector4(w1, plan.N("room", "ceiling"), n)); m.SetVector("_Back", new Vector4(n - .012f, .90f, 1.94f, .20f)); m.SetVector("_Back2", new Vector4((float)bays[0][1], (float)bays[1][0])); }
            arch = (new Vector4(n - .05f, (float)mi["x"], (float)mi["half"], (float)mi["foot"]), new Vector4((float)mi["spring"], (float)mi["rise"])); Placed(mirror); Placed(shows);
            // The arch itself: one pane at the glass, cut to its shape by its own shader.
            float x0 = arch.A.y - arch.A.z, x1 = arch.A.y + arch.A.z, y0 = arch.A.w, y1 = arch.B.x + arch.B.y; var pane = Own(new Mesh { name = "Bar mirror" }); pane.vertices = new[] { new Vector3(x0, y0, arch.A.x), new Vector3(x0, y1, arch.A.x), new Vector3(x1, y1, arch.A.x), new Vector3(x1, y0, arch.A.x) }; pane.triangles = new[] { 0, 1, 2, 0, 2, 3 }; pane.RecalculateBounds(); archway = Draw(new Shape { Name = "mirror", Of = "solid", Mesh = pane }, Root.transform, shows); archway.enabled = false;
        }
        (Vector4[] At, Vector4[] Paint) real; (Vector4 A, Vector4 B) arch; void Placed(Material m) { m.SetVector("_Mirror", arch.A); m.SetVector("_Mirror2", arch.B); m.SetVectorArray("_RealAt", real.At); m.SetVectorArray("_RealColour", real.Paint); }
        readonly Vector4[] shapes = new Vector4[24], walk = new Vector4[8], pace = new Vector4[8], breath = new Vector4[6];
        /// Somebody breathes on a frosted pane near his face: it clears there for a while.
        internal void Breathe(Vector3 at) { int k = 0; for (int i = 1; i < 6; i++) if (breath[i].w < breath[k].w) k = i; for (int i = 0; i < 6; i++) if (((Vector3)breath[i] - at).sqrMagnitude < .03f) k = i; breath[k] = new Vector4(at.x, at.y, at.z, Mathf.Min(1, breath[k].w + .25f)); }
        // (What stands on the counter takes its light from half a metre over it, not from within the wood.)
        internal void Draw(in BarShow s, float dt)
        {
            if (!Ready) return; if (bending != null && bending.IsCompleted) Hang(); var into = Root.transform.worldToLocalMatrix; int n = Mathf.Min(24, s.Guests?.Count ?? 0); for (int k = 0; k < n; k++) shapes[k] = s.Guests[k]; for (int k = 0; k < 8; k++) { bool here = k < n && s.Paces != null && k < s.Paces.Count; walk[k] = here ? new Vector4(s.Guests[k].x, s.Guests[k].y + .8f, s.Guests[k].z, 1) : Vector4.zero; pace[k] = here ? (Vector4)Vector3.ClampMagnitude(s.Paces[k], 2.5f) : Vector4.zero; } for (int k = 0; k < 6; k++) breath[k].w = Mathf.MoveTowards(breath[k].w, 0, dt / 9);
            foreach (var m in All()) { m.SetMatrix("_BarIn", into); m.SetVector("_BarTime", new Vector4(s.Time, s.Fire, s.Neon, 1)); m.SetVectorArray("_Breath", breath); m.SetVector("_Show", Show); m.SetFloat("_ShowPale", Pale); } shows.SetVector("_Show", new Vector4(Bodies.x, Show.y, Show.z, Show.w)); shows.SetFloat("_ShowPale", Bodies.y);
            if (lamps != Lamps) { lamps = Lamps; for (int k = 0; k < 3; k++) { var c = plan["real"][k]; real.Paint[k] = new Vector4((float)c[4][0], (float)c[4][1], (float)c[4][2]) * ((float)c[5] * lamps); } foreach (var m in All()) m.SetVectorArray("_RealColour", real.Paint); foreach (var m in skins.Values) if (m) m.SetVectorArray("_RealColour", real.Paint); }
            outer.SetVectorArray("_Shapes", shapes); outer.SetVector("_Out", new Vector4(1, 1, n, 0)); int f = Shadow <= 0 ? 0 : Real ? folked ? 1 : 0 : Mathf.Min(6, s.Figures?.Count ?? 0); for (int k = 0; k < 6; k++) figures[k] = k < f ? s.Figures[k] : new Vector4(0, -99, 0, 1.6f); moving.SetVectorArray("_Figures", figures); moving.SetVector("_Figure", new Vector4(f, Shadow, folked ? 1 : 0, 0)); moving.SetVectorArray("_Shapes", shapes); moving.SetVector("_Out", new Vector4(0, 1, Shadow > 0 ? 0 : n, 0)); air.SetVectorArray("_Walk", walk); air.SetVectorArray("_Pace", pace); air.SetVector("_Air", new Vector4(s.StreetDoor, s.HallDoor, s.Haze, s.Steam));
            foreach (var r in link) if (r.enabled != (s.Within || s.House)) r.enabled = s.Within || s.House; foreach (var r in within) if (r.enabled != s.Within) r.enabled = s.Within; mirrored = s.Within && s.Mirror; if (archway && archway.enabled != mirrored) archway.enabled = mirrored; if (airs.enabled != s.Within) airs.enabled = s.Within; if (smoke.enabled != s.House) smoke.enabled = s.House; foreach (var r in house) { var want = s.House ? ShadowCastingMode.TwoSided : ShadowCastingMode.ShadowsOnly; if (r.shadowCastingMode != want) r.shadowCastingMode = want; }
            for (int k = 0; k < Wings.Count; k++) { var w = Wings[k]; w.Wing.localRotation = Quaternion.Euler(0, w.Shut + w.Way * (s.Swing != null && k < s.Swing.Count ? s.Swing[k] : 96 * (w.Street ? s.StreetDoor : s.HallDoor)), 0); }
            foreach (var (t, drawn) in moves) { bool door = t.name.StartsWith("Door", StringComparison.Ordinal), show = door || s.Within; var l = LightAt(t.localPosition + Vector3.up * (door ? 1.2f : .45f)); block.SetVector("_Lit", new Vector4(l.r, l.g, l.b, 1)); foreach (var r in drawn) { if (doors.Contains(r)) { bool seen = s.Within && s.Mirror; if (r.enabled != seen) r.enabled = seen; if (seen) r.SetPropertyBlock(block); continue; } if (r.enabled != show) r.enabled = show; if (show) r.SetPropertyBlock(block); } }
        }
        internal void Drop() { if (hooked) Camera.onPreCull -= Before; hooked = false; Still(); twins?.Release(); twins = null; Unfolk(); folk?.Release(); folk = null; Gone(ref behind); Gone(ref behindSkin); Gone(ref behindDepth); for (int k = 0; k < arch_.Length; k++) Gone(ref arch_[k]); foreach (var o in owned) if (o) UnityEngine.Object.DestroyImmediate(o); owned.Clear(); if (sign) UnityEngine.Object.DestroyImmediate(sign); if (Root) UnityEngine.Object.DestroyImmediate(Root); Ready = false; }
    }
}
