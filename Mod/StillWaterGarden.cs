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
    internal sealed partial class Places
    {
        // The garden: Authoring/still_water_garden.py has built it and cast its light, so it is a dozen draws and no lamps.
        sealed partial class Water
        {
            sealed class Piece { internal string Name; internal bool Both; internal Vector3[] V, N; internal Color32[] C; internal Vector2[] Sway, Kind; internal int[] T; }
            const int Grid = 72;
            const float GridSide = 36;
            static byte[] soil;
            static readonly HashSet<string> Moves = new() { "HandLong", "HandShort", "RingLeaf", "RingPaper", "RingFrame", "Frog", "Boat", "Fish", "Dragonfly", "Wing", "Cat", "CatHead", "CatTail", "Record", "Dancers" };

            static List<Piece> ReadGarden()
            {
                using var stream = typeof(Places).Assembly.GetManifestResourceStream("StillWater.garden");
                using var open = new GZipStream(stream, CompressionMode.Decompress);
                using var whole = new MemoryStream(); open.CopyTo(whole); whole.Position = 0;
                using var r = new BinaryReader(whole);
                int count = r.ReadInt32(), grid = r.ReadInt32();
                soil = r.ReadBytes(grid * grid * 4);
                var list = new List<Piece>(count);
                for (int k = 0; k < count; k++)
                {
                    int name = r.ReadInt32(); bool both = r.ReadInt32() != 0;
                    var p = new Piece { Name = Encoding.UTF8.GetString(r.ReadBytes(name)), Both = both };
                    int n = r.ReadInt32(), t = r.ReadInt32();
                    p.V = new Vector3[n]; p.N = new Vector3[n]; p.C = new Color32[n]; p.Sway = new Vector2[n]; p.Kind = new Vector2[n]; p.T = new int[t];
                    for (int i = 0; i < n; i++) p.V[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    for (int i = 0; i < n; i++) { p.N[i] = new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()) / 127f; p.Kind[i].x = r.ReadSByte() / 255f; }
                    for (int i = 0; i < n; i++) p.C[i] = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
                    for (int i = 0; i < n; i++) p.Sway[i] = new Vector2(r.ReadByte() / 100f, r.ReadByte() / 255f);
                    for (int i = 0; i < t; i++) p.T[i] = r.ReadInt32();
                    list.Add(p);
                }
                return list;
            }

            // Blades of grass, thick on the lawn and none on the paths, in the light that lies there.
            static Piece[] SowGrass(float[,] height)
            {
                var dice = new System.Random(4); float R() => (float)dice.NextDouble();
                var v = new List<Vector3>[4]; var n = new List<Vector3>[4]; var c = new List<Color32>[4]; var s = new List<Vector2>[4]; var t = new List<int>[4]; var d = new List<Vector2>[4];
                for (int q = 0; q < 4; q++) { d[q] = new(); v[q] = new(); n[q] = new(); c[q] = new(); s[q] = new(); t[q] = new(); }
                for (int k = 0; k < 38000; k++)
                {
                    float x = (R() - .5f) * GridSide, z = (R() - .5f) * GridSide;
                    int i = Mathf.Clamp((int)((x / GridSide + .5f) * Grid), 0, Grid - 1), j = Mathf.Clamp((int)((z / GridSide + .5f) * Grid), 0, Grid - 1), at = 4 * (j * Grid + i);
                    if (R() * 255 >= soil[at + 3]) continue;
                    float Lit(int o) { float a = soil[at + o] / 255f; return a * a * 2; }
                    var light = new Vector3(Lit(0), Lit(1), Lit(2));
                    int part = (x < 0 ? 0 : 1) + (z < 0 ? 0 : 2);
                    float patch = .5f + .5f * Mathf.Sin(x * .9f + 1.3f * Mathf.Sin(z * .7f)) * Mathf.Sin(z * 1.1f + x * .3f), y = HeightOf(height, x, z);
                    for (int b = 0; b < 3; b++)
                    {
                        float a = R() * Mathf.PI * 2, tall = Mathf.Lerp(.09f, .27f, R()) * (.7f + .65f * patch), wide = .013f + .011f * R(), ph = R(), lean = .35f * tall;
                        var foot = new Vector3(x + .07f * (R() - .5f), y - .01f, z + .07f * (R() - .5f)); var side = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * wide;
                        var tip = foot + new Vector3((R() - .5f) * lean, tall, (R() - .5f) * lean);
                        var tone = Vector3.Lerp(new Vector3(.16f, .285f, .075f), new Vector3(.35f, .44f, .12f), R() * .7f + patch * .3f);
                        Color32 Kept(float much) { byte K(float col, float lit) => (byte)Mathf.Clamp(255 * Mathf.Sqrt(col * lit * much / 2) + .5f, 0, 255); return new Color32(K(tone.x, light.x), K(tone.y, light.y), K(tone.z, light.z), 0); }
                        int f = v[part].Count; Color32 low = Kept(.62f), high = Kept(1.4f);
                        v[part].Add(foot - side); v[part].Add(tip); v[part].Add(foot + side);
                        c[part].Add(low); c[part].Add(high); c[part].Add(low);
                        for (int q = 0; q < 3; q++) { n[part].Add(Vector3.up); t[part].Add(f + q); }
                        s[part].Add(new Vector2(0, ph)); s[part].Add(new Vector2(.9f, ph)); s[part].Add(new Vector2(0, ph));
                        for (int q = 0; q < 3; q++) d[part].Add(Vector2.zero);
                    }
                }
                var made = new Piece[4];
                for (int q = 0; q < 4; q++) made[q] = new Piece { Name = "Grass", Both = true, V = v[q].ToArray(), N = n[q].ToArray(), C = c[q].ToArray(), Sway = s[q].ToArray(), Kind = d[q].ToArray(), T = t[q].ToArray() };
                return made;
            }
            /// The lawn's height on the same grid, from its triangles.
            static float[,] Heights(Piece lawn)
            {
                var h = new float[Grid + 1, Grid + 1]; var w = new float[Grid + 1, Grid + 1];
                foreach (var p in lawn.V)
                {
                    float x = (p.x / GridSide + .5f) * Grid, z = (p.z / GridSide + .5f) * Grid; int i = Mathf.RoundToInt(x), j = Mathf.RoundToInt(z);
                    for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
                    {
                        int u = i + a, k = j + b; if (u < 0 || k < 0 || u > Grid || k > Grid) continue;
                        float d = (u - x) * (u - x) + (k - z) * (k - z), m = 1 / (.02f + d); h[u, k] += p.y * m; w[u, k] += m;
                    }
                }
                for (int i = 0; i <= Grid; i++) for (int j = 0; j <= Grid; j++) h[i, j] = w[i, j] > 0 ? h[i, j] / w[i, j] : .3f;
                return h;
            }
            static float HeightOf(float[,] h, float x, float z)
            {
                float u = Mathf.Clamp((x / GridSide + .5f) * Grid, 0, Grid - .001f), v = Mathf.Clamp((z / GridSide + .5f) * Grid, 0, Grid - .001f); int i = (int)u, j = (int)v; u -= i; v -= j;
                return Mathf.Lerp(Mathf.Lerp(h[i, j], h[i + 1, j], u), Mathf.Lerp(h[i, j + 1], h[i + 1, j + 1], u), v);
            }
            float[,] rise;
            float GroundAt(float x, float z) => rise == null ? .3f : HeightOf(rise, x, z);

            static List<Piece> Cut(IEnumerable<Piece> whole)
            {
                var some = new List<Piece>();
                foreach (var p in whole)
                {
                    var quarters = MeshCut.Quarters(p.V, p.T, 16000);
                    if (quarters == null) { some.Add(p); continue; }
                    foreach (var (from, t) in quarters) some.Add(new Piece { Name = p.Name, Both = p.Both, V = MeshCut.Pick(p.V, from), N = MeshCut.Pick(p.N, from), C = MeshCut.Pick(p.C, from), Sway = MeshCut.Pick(p.Sway, from), Kind = MeshCut.Pick(p.Kind, from), T = t });
                }
                return some;
            }

            Mesh Shape(Piece p)
            {
                var m = new Mesh { name = p.Name, indexFormat = p.V.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.vertices = p.V; m.normals = p.N; m.colors32 = p.C; m.uv = p.Kind; m.uv2 = p.Sway; m.triangles = p.T; m.RecalculateBounds();
                m.UploadMeshData(true); made.Add(m);
                return m;
            }

            static readonly int Lamps = Shader.PropertyToID("_StillLamps"), Glows = Shader.PropertyToID("_StillGlow"), Steps = Shader.PropertyToID("_StillSteps"), Treads = Shader.PropertyToID("_StillTread"),
                Shines = Shader.PropertyToID("_StillShine"), ShineGlows = Shader.PropertyToID("_StillShineGlow"), TintId = Shader.PropertyToID("_Tint"), RingId = Shader.PropertyToID("_Ring");
            readonly Vector4[] lampAt = new Vector4[12], lampGlow = new Vector4[12], steps = new Vector4[24], treads = new Vector4[8], shineAt = new Vector4[14], shineGlow = new Vector4[14];
            Material land, both, surface, sky, glazing;
            readonly List<Light> warmth = new();
            readonly List<(Transform hand, float turn)> hands = new();
            Transform boat;
            readonly Dictionary<string, Mesh> shapes = new();

            Vector3 World(Vector3 own) => CabaretPlugin.Origin + WaterAt + new Vector3(own.x, -own.y, -own.z);
            static Vector3 PlanPoint(JToken p) => new((float)p[0], (float)p[1], (float)p[2]);

            IEnumerator BuildGarden()
            {
                var reading = Task.Run(() => { var list = ReadGarden(); var h = Heights(list.Find(p => p.Name == "Lawn")); return (Cut(list), h, Cut(SowGrass(h))); });
                while (!reading.IsCompleted) yield return null;
                var (pieces, height, grass) = reading.Result; rise = height;
                land = Paint("StillLand", "Summer paint");
                both = Paint("StillLand", "Summer leaves"); both.SetFloat("_Cull", 0);
                sky = Paint("StillSky", "Summer sky");
                surface = Paint("StillSurface", "Summer water");
                glazing = Paint("StillGlass", "Summer panes");
                shapes.Clear();
                foreach (var p in pieces)
                {
                    var m = Shape(p); shapes[p.Name] = m;
                    if (!Moves.Contains(p.Name)) Put(p.Name, root, m, p.Name == "Glazing" ? glazing : p.Both ? both : land);
                    yield return null;
                }
                foreach (var g in grass) { Put("Grass", root, Shape(g), both); yield return null; }
                Put("Evening", root, Dome(118), sky);
                Put("Water", root, Pool(), surface, new Vector3(0, .012f, 0));
                boat = Put("Boat", root, shapes["Boat"], land, new Vector3(-3.6f, 0, 5.3f)).transform;
                yield return null;
                // The station's four lit faces, and the one in the gable: they run the other way.
                foreach (var (at, yaw, size) in new[] { (new Vector3(0, 5.88f, -9.60f), 0f, 1f), (new Vector3(1.00f, 5.88f, -10.6f), 90f, 1f), (new Vector3(-1.00f, 5.88f, -10.6f), -90f, 1f), (new Vector3(0, 4.12f, -8.09f), 0f, .76f) })
                    foreach (var (name, turn) in new[] { ("HandShort", 30f), ("HandLong", 360f) })
                    {
                        var h = Put(name, root, shapes[name], land, at).transform; h.localRotation = Quaternion.Euler(0, yaw, 0); h.localScale = Vector3.one * size;
                        hands.Add((h, turn));
                    }
                BuildRing();
                yield return null;
                BuildLife();
                yield return null;
                BuildCompany();
                // For the guests themselves, who are not part of the painting.
                void Warm(Vector3 at, Color tint, float much, float reach) { var l = new GameObject("Summer light").AddComponent<Light>(); l.transform.SetParent(root, false); l.transform.localPosition = at; l.type = LightType.Point; l.color = tint; l.intensity = much; l.range = reach; l.shadows = LightShadows.None; warmth.Add(l); }
                Warm(new Vector3(-7, 9, -12), new Color(1, .62f, .40f), 1.15f, 34); Warm(new Vector3(8, 9, 10), new Color(.62f, .52f, .82f), .85f, 30);
                int k = 0;
                foreach (var p in plan["lamps"])
                {
                    float x = (float)p[0], z = (float)p[1], s = x > 0 ? -.55f : .55f, y = GroundAt(x, z) + 2.0f; if (k < 5) Warm(new Vector3(x + s, y, z), new Color(1, .68f, .38f), 1.35f, 7.5f);
                    if (k < 5) { shineAt[k] = World(new Vector3(x + s, y, z)); shineAt[k].w = 1; shineGlow[k] = new Vector4(1, .56f, .22f, 0); k++; }
                }
                foreach (float s in new[] { -.7f, .7f }) { shineAt[k] = World(new Vector3(s, .75f, 2.05f)); shineAt[k].w = 1; shineGlow[k++] = new Vector4(.7f, .38f, .15f, 0); }
            }

            Mesh Dome(float reach)
            {
                var v = new List<Vector3>(); var t = new List<int>(); const int Around = 40, High = 10;
                for (int j = 0; j <= High; j++) for (int i = 0; i < Around; i++)
                {
                    float a = i * Mathf.PI * 2 / Around, h = -.02f + (Mathf.PI / 2 + .02f) * j / High;
                    v.Add(new Vector3(Mathf.Cos(a) * Mathf.Cos(h), Mathf.Sin(h), Mathf.Sin(a) * Mathf.Cos(h)) * reach);
                }
                for (int j = 0; j < High; j++) for (int i = 0; i < Around; i++)
                {
                    int a = j * Around + i, b = j * Around + (i + 1) % Around;
                    t.Add(a); t.Add(b); t.Add(a + Around); t.Add(b); t.Add(b + Around); t.Add(a + Around);
                }
                var m = new Mesh { name = "Evening" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateBounds(); made.Add(m);
                return m;
            }

            /// The pond's outline out to under the bank; red in the vertices is how much water there is.
            Mesh Pool()
            {
                var points = (JArray)plan["points"]; int around = 64;
                var v = new List<Vector3> { Vector3.zero }; var c = new List<Color32> { new(255, 0, 0, 255) }; var t = new List<int>();
                foreach (var (ring, much) in new[] { (0, 255), (1, 235), (2, 120), (3, 0) })
                    for (int i = 0; i < around; i++) { var p = PlanPoint(points[ring * around + i]); v.Add(new Vector3(p.x, 0, p.z)); c.Add(new Color32((byte)much, 0, 0, 255)); }
                for (int i = 0; i < around; i++)
                {
                    int n = (i + 1) % around;
                    t.Add(0); t.Add(1 + n); t.Add(1 + i);
                    for (int j = 0; j < 3; j++) { int a = 1 + j * around; t.Add(a + i); t.Add(a + n); t.Add(a + around + i); t.Add(a + n); t.Add(a + around + n); t.Add(a + around + i); }
                }
                var m = new Mesh { name = "Summer water" }; m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); made.Add(m);
                return m;
            }

            // ---- steps: rings on the water, grass bent aside
            readonly Dictionary<int, Vector3> trod = new();
            int nextStep;
            void Tread(int actor, Vector3 own, float stride)
            {
                if (trod.TryGetValue(actor, out var last) && (last - own).sqrMagnitude < stride * stride) return;
                bool first = !trod.ContainsKey(actor); trod[actor] = own;
                if (first || own.y > .06f || !OnWater(own)) return;
                var w = World(own); steps[nextStep++ % steps.Length] = new Vector4(w.x, w.z, Time.timeSinceLevelLoad, 1);
                if ((own - ownAt).sqrMagnitude < 9 * 9) StepSound(w, actor == CabaretNetwork.Actor);
            }
            static bool OnWater(Vector3 own) => own.x * own.x / 64 + own.z * own.z / 23 < 1.05f;

            // A glint, a ripple or a footfall gives away a hiding place as surely as a name.
            static bool LeavesTrace(int actor, bool below)
            {
                var row = NativeCabaretClient.PlayerRow(actor);
                return row != null && (bool?)row["doorway"] == below && (bool?)row["removed"] != true &&
                    (bool?)row["role"]?["hidden"] != true && (bool?)row["role"]?["flying"] != true && !PartyGame.Concealed(actor);
            }

            Vector3 ownAt;
            void Live(Vector3 own)
            {
                Tread(CabaretNetwork.Actor, own, .55f);
                int near = 0; treads[near] = World(own); treads[near++].w = 1;
                var guests = NativeCabaretClient.Guests;
                if (guests != null) foreach (var pair in guests)
                {
                    var g = pair.Value; if (!g || !g.gameObject.activeInHierarchy) continue;
                    var at = g.transform.position; var q = OwnWater(at);
                    if (Below(at))
                    {
                        if (!LeavesTrace(pair.Key, true)) continue;
                        Tread(pair.Key, q, .55f);
                        if (near < treads.Length && (q - own).sqrMagnitude < 36) { treads[near] = at; treads[near++].w = 1; }
                    }
                    // Whoever skates above rings the water too, fainter: that is how one is found from here.
                    else if (q.y < 0 && q.y > -1 && OnWater(q) && LeavesTrace(pair.Key, false)) Tread(pair.Key, new Vector3(q.x, 0, q.z), 1.1f);
                }
                for (; near < treads.Length; near++) treads[near] = Vector4.zero;
                float hour = (float)System.DateTime.Now.TimeOfDay.TotalHours;
                for (int i = 0; i < hands.Count; i++)
                {
                    var (hand, turn) = hands[i]; float yaw = i < 2 || i >= 6 ? 0 : i < 4 ? 90 : -90;
                    // Backwards, and the long one fast enough to be seen doing it.
                    float a = turn > 100 ? Time.time * 6 : hour * 30 + Time.time * .5f;
                    hand.localRotation = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(0, 0, -a);
                }
                if (boat) { boat.localPosition = new Vector3(-3.6f, .012f * Mathf.Sin(Time.time * .9f), 5.3f + .05f * Mathf.Sin(Time.time * .23f)); boat.localRotation = Quaternion.Euler(1.2f * Mathf.Sin(Time.time * .7f), 62 + 4 * Mathf.Sin(Time.time * .17f), 1.8f * Mathf.Sin(Time.time * .83f + 1)); }
                Ring();
                Life(own);
                Company(own);
                Shader.SetGlobalVectorArray(Lamps, lampAt); Shader.SetGlobalVectorArray(Glows, lampGlow);
                Shader.SetGlobalVectorArray(Shines, shineAt); Shader.SetGlobalVectorArray(ShineGlows, shineGlow);
                Shader.SetGlobalVectorArray(Steps, steps); Shader.SetGlobalVectorArray(Treads, treads);
            }
            void ClearGarden() { warmth.Clear(); hands.Clear(); shapes.Clear(); trod.Clear(); land = both = surface = sky = glazing = null; boat = null; rise = null; Array.Clear(steps, 0, steps.Length); ClearRing(); ClearLife(); }
        }
    }
}
