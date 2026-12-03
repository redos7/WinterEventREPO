using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
namespace StarlightCabaret
{
    // The station's clock tower. The estate model carries a plain block with a
    // painted dial; this takes that block out of the station mesh and builds a
    // proper turret in its place from the estate's own materials: boarded shaft
    // with corner posts, dentilled cornice, a flared snow roof, a lit lantern
    // stage and a spire. It has three dials, on the front and both sides, and
    // they keep the time of the computer the game runs on.
    //
    // Built in Awake, like everything on the venue root that has to be hidden
    // and shown with it.
    [DefaultExecutionOrder(15590)]
    internal sealed class ClockTower : MonoBehaviour
    {
        const string StationPart = "32 | Station canopy and clock tower";
        // Venue-local: the old block stood on the middle canopy, facing the courtyard (+z).
        static readonly Vector3 Centre = new Vector3(0, 0, -28.4f);
        static readonly Bounds Old = new Bounds(new Vector3(0, 6.65f, -28.42f), new Vector3(3.7f, 5.4f, 3.2f));
        sealed class Dial { internal Transform Hour, Minute, Second; }
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        readonly List<Dial> dials = new List<Dial>();
        int shownSecond = -1; float tickAt;
        internal static ClockTower Instance;
        /// The time the dials show, for anything that wants to check them.
        internal static DateTime Shown { get; private set; }
        internal int DialCount => dials.Count;
        internal float HandAngle(int dial, int hand) => dial < dials.Count ? (hand == 0 ? dials[dial].Hour : hand == 1 ? dials[dial].Minute : dials[dial].Second).localEulerAngles.z : -1;

        void Awake()
        {
            Instance = this;
            try { Build(); }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Clock tower unavailable: " + e.GetType().Name + " " + e.Message); }
        }
        void OnDestroy() { if (Instance == this) Instance = null; foreach (var o in owned) if (o) Destroy(o); owned.Clear(); }

        // ---- flat-shaded geometry, one list of triangles per estate material
        internal sealed class Shape
        {
            internal readonly List<Vector3> V = new List<Vector3>(); internal readonly List<Vector3> N = new List<Vector3>(); internal readonly List<Vector2> U = new List<Vector2>();
            internal readonly Dictionary<string, List<int>> T = new Dictionary<string, List<int>>();
            List<int> Of(string m) { if (!T.TryGetValue(m, out var t)) T[m] = t = new List<int>(); return t; }
            internal void Quad(string m, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                var n = Vector3.Cross(b - a, c - a).normalized; int i = V.Count;
                V.Add(a); V.Add(b); V.Add(c); V.Add(d); for (int k = 0; k < 4; k++) { N.Add(n); U.Add(Vector2.zero); }
                Of(m).AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            internal void Tri(string m, Vector3 a, Vector3 b, Vector3 c)
            {
                var n = Vector3.Cross(b - a, c - a).normalized; int i = V.Count;
                V.Add(a); V.Add(b); V.Add(c); for (int k = 0; k < 3; k++) { N.Add(n); U.Add(Vector2.zero); }
                Of(m).AddRange(new[] { i, i + 1, i + 2 });
            }
            // A box, or with `top` smaller than `size` a frustum: bottom rectangle at y0, top rectangle at y1.
            internal void Block(string m, Vector3 centre, Vector2 bottom, Vector2 top, float y0, float y1, bool caps = true)
            {
                Vector3 P(float sx, float y, float sz, Vector2 half) => new Vector3(centre.x + sx * half.x / 2, y, centre.z + sz * half.y / 2);
                var b = new[] { P(-1, y0, -1, bottom), P(1, y0, -1, bottom), P(1, y0, 1, bottom), P(-1, y0, 1, bottom) };
                var t = new[] { P(-1, y1, -1, top), P(1, y1, -1, top), P(1, y1, 1, top), P(-1, y1, 1, top) };
                for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; if ((t[i] - t[j]).sqrMagnitude < 1e-6f) Tri(m, b[i], t[i], b[j]); else Quad(m, b[i], t[i], t[j], b[j]); }
                if (!caps) return;
                Quad(m, t[0], t[3], t[2], t[1]); Quad(m, b[0], b[1], b[2], b[3]);
            }
            internal void Box(string m, Vector3 centre, Vector3 size) => Block(m, new Vector3(centre.x, 0, centre.z), new Vector2(size.x, size.z), new Vector2(size.x, size.z), centre.y - size.y / 2, centre.y + size.y / 2);
            // A flat ring or disc facing `normal`, in the plane through `centre`.
            internal void Ring(string m, Vector3 centre, Vector3 normal, float inner, float outer, float depth, int sides = 48)
            {
                var turn = Quaternion.LookRotation(normal, Vector3.up);
                Vector3 At(int i, float r, float z) { float a = i * Mathf.PI * 2 / sides; return centre + turn * new Vector3(-Mathf.Sin(a) * r, Mathf.Cos(a) * r, z); }
                for (int i = 0; i < sides; i++)
                {
                    // Wound so that the front faces along the normal, the outer rim outward and the inner rim toward the middle.
                    if (inner > 0) Quad(m, At(i, inner, depth), At(i, outer, depth), At(i + 1, outer, depth), At(i + 1, inner, depth)); else Tri(m, At(i, 0, depth), At(i, outer, depth), At(i + 1, outer, depth));
                    Quad(m, At(i, outer, depth), At(i, outer, 0), At(i + 1, outer, 0), At(i + 1, outer, depth));
                    if (inner > 0) Quad(m, At(i + 1, inner, depth), At(i + 1, inner, 0), At(i, inner, 0), At(i, inner, depth));
                }
            }
            internal Mesh Bake(string name, IList<string> order)
            {
                var mesh = new Mesh { name = name }; mesh.SetVertices(V); mesh.SetNormals(N); mesh.SetUVs(0, U); mesh.subMeshCount = order.Count;
                for (int i = 0; i < order.Count; i++) mesh.SetTriangles(T[order[i]], i);
                mesh.RecalculateBounds(); return mesh;
            }
        }

        void Build()
        {
            var part = transform.Find(StationPart); var filter = part ? part.GetComponent<MeshFilter>() : null; var painted = part ? part.GetComponent<MeshRenderer>() : null;
            if (!filter || !painted || !filter.sharedMesh) throw new InvalidOperationException("station part not found");
            var palette = new Dictionary<string, Material>(); foreach (var m in painted.sharedMaterials) if (m) palette[m.name] = m;
            foreach (var need in new[] { "Petrol", "Oak", "OakLight", "Chestnut", "Brass", "Ivory", "Fresh snow", "Ink", "Star" }) if (!palette.ContainsKey(need)) throw new InvalidOperationException("estate material " + need + " missing");
            Strip(filter.sharedMesh, painted.sharedMaterials, part);

            var s = new Shape(); var c = Centre; const float W = 2.6f, Dp = 2.1f;   // shaft width (x) and depth (z)
            // Plinth and its moulding: it sinks into the canopy roof behind, so no gap shows from any side.
            s.Box("Oak", c + new Vector3(0, 4.15f, 0), new Vector3(W + .44f, .46f, Dp + .44f));
            s.Box("OakLight", c + new Vector3(0, 4.42f, 0), new Vector3(W + .56f, .09f, Dp + .56f));
            // Shaft, boarded: a batten every forty centimetres on each face.
            const float y0 = 4.46f, y1 = 6.78f, mid = (y0 + y1) / 2, tall = y1 - y0;
            s.Box("Petrol", c + new Vector3(0, mid, 0), new Vector3(W, tall, Dp));
            for (int side = -1; side <= 1; side += 2)
            {
                for (float x = -W / 2 + .42f; x < W / 2 - .3f; x += .4f) s.Box("Chestnut", c + new Vector3(x, mid, side * (Dp / 2 + .012f)), new Vector3(.055f, tall, .035f));
                for (float z = -Dp / 2 + .45f; z < Dp / 2 - .3f; z += .4f) s.Box("Chestnut", c + new Vector3(side * (W / 2 + .012f), mid, z), new Vector3(.035f, tall, .055f));
            }
            // Corner posts with a foot and a head.
            foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
            {
                var at = c + new Vector3(sx * (W / 2 - .04f), 0, sz * (Dp / 2 - .04f));
                s.Box("OakLight", at + Vector3.up * mid, new Vector3(.26f, tall, .26f));
                s.Box("Oak", at + Vector3.up * (y0 + .09f), new Vector3(.36f, .18f, .36f));
                s.Box("Oak", at + Vector3.up * (y1 - .08f), new Vector3(.36f, .16f, .36f));
            }
            // Cornice: a band, a row of dentils under it, and the eave board.
            s.Box("OakLight", c + new Vector3(0, y1 + .06f, 0), new Vector3(W + .3f, .12f, Dp + .3f));
            for (int side = -1; side <= 1; side += 2)
            {
                for (float x = -W / 2 + .08f; x <= W / 2 - .05f; x += .2f) s.Box("Ivory", c + new Vector3(x, y1 - .06f, side * (Dp / 2 + .09f)), new Vector3(.1f, .1f, .09f));
                for (float z = -Dp / 2 + .1f; z <= Dp / 2 - .05f; z += .2f) s.Box("Ivory", c + new Vector3(side * (W / 2 + .09f), y1 - .06f, z), new Vector3(.09f, .1f, .1f));
            }
            s.Box("Chestnut", c + new Vector3(0, y1 + .16f, 0), new Vector3(W + .9f, .08f, Dp + .9f));
            // Flared roof under snow.
            float r0 = y1 + .2f, r1 = r0 + .78f;
            s.Block("Fresh snow", c, new Vector2(W + .98f, Dp + .98f), new Vector2(1.72f, 1.42f), r0, r1);
            // Lantern stage: a small lit room with louvres, under its own cornice.
            float l1 = r1 + .78f;
            s.Box("Petrol", c + new Vector3(0, (r1 + l1) / 2, 0), new Vector3(1.5f, l1 - r1, 1.2f));
            foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) s.Box("OakLight", c + new Vector3(sx * .73f, (r1 + l1) / 2, sz * .58f), new Vector3(.14f, l1 - r1, .14f));
            string glow = palette.ContainsKey("Filament honey") ? "Filament honey" : "Star";
            for (int side = -1; side <= 1; side += 2)
            {
                s.Box(glow, c + new Vector3(0, (r1 + l1) / 2, side * .605f), new Vector3(.9f, .46f, .02f));
                s.Box(glow, c + new Vector3(side * .755f, (r1 + l1) / 2, 0), new Vector3(.02f, .46f, .66f));
                for (int k = 0; k < 4; k++)
                {
                    float y = r1 + .2f + k * .13f;
                    s.Box("Oak", c + new Vector3(0, y, side * .63f), new Vector3(.96f, .035f, .05f));
                    s.Box("Oak", c + new Vector3(side * .78f, y, 0), new Vector3(.05f, .035f, .72f));
                }
            }
            s.Box("OakLight", c + new Vector3(0, l1 + .05f, 0), new Vector3(1.74f, .1f, 1.44f));
            s.Box("Chestnut", c + new Vector3(0, l1 + .13f, 0), new Vector3(2.0f, .06f, 1.7f));
            // Spire, finial and star.
            float sp0 = l1 + .16f, sp1 = sp0 + 1.9f;
            s.Block("Fresh snow", c, new Vector2(1.9f, 1.6f), new Vector2(.5f, .42f), sp0, sp0 + .5f);
            s.Block("Fresh snow", c, new Vector2(.5f, .42f), new Vector2(.02f, .02f), sp0 + .5f, sp1);
            s.Block("Brass", c, new Vector2(.02f, .02f), new Vector2(.2f, .2f), sp1 - .12f, sp1 + .02f); s.Block("Brass", c, new Vector2(.2f, .2f), new Vector2(.02f, .02f), sp1 + .02f, sp1 + .2f);
            s.Box("Brass", c + new Vector3(0, sp1 + .42f, 0), new Vector3(.035f, .5f, .035f));
            float star = sp1 + .92f;
            for (int k = 0; k < 4; k++)
            {
                var out2 = Quaternion.Euler(0, 0, k * 90) * Vector3.up * .4f; var side2 = Quaternion.Euler(0, 0, k * 90 + 45) * Vector3.up * .12f; var prev = Quaternion.Euler(0, 0, k * 90 - 45) * Vector3.up * .12f; var o = c + Vector3.up * star;
                foreach (int f in new[] { -1, 1 }) { var nose = Vector3.forward * (.05f * f); if (f > 0) { s.Tri("Star", o + nose, o + out2, o + side2); s.Tri("Star", o + nose, o + prev, o + out2); } else { s.Tri("Star", o + nose, o + side2, o + out2); s.Tri("Star", o + nose, o + out2, o + prev); } }
            }
            // Dial surrounds: a brass bezel standing out of the boards.
            float dy = 5.62f;
            s.Ring("Brass", c + new Vector3(0, dy, Dp / 2 + .03f), Vector3.forward, .9f, 1.04f, .1f);
            s.Ring("Oak", c + new Vector3(0, dy, Dp / 2 + .03f), Vector3.forward, 1.04f, 1.12f, .05f);
            foreach (int sx in new[] { -1, 1 }) { s.Ring("Brass", c + new Vector3(sx * (W / 2 + .03f), dy, 0), Vector3.right * sx, .7f, .82f, .09f); s.Ring("Oak", c + new Vector3(sx * (W / 2 + .03f), dy, 0), Vector3.right * sx, .82f, .89f, .045f); }
            // Two brass lanterns on the front posts light the face.
            foreach (int sx in new[] { -1, 1 })
            {
                var at = c + new Vector3(sx * (W / 2 + .02f), 4.95f, Dp / 2 + .2f);
                s.Box("Brass", at + Vector3.up * .17f, new Vector3(.2f, .05f, .2f)); s.Box("Brass", at - Vector3.up * .17f, new Vector3(.2f, .05f, .2f)); s.Box(glow, at, new Vector3(.14f, .28f, .14f));
                s.Box("Oak", at + new Vector3(0, .1f, -.13f), new Vector3(.05f, .05f, .2f));
            }

            var order = s.T.Keys.ToList(); var mesh = s.Bake("Clock tower", order); owned.Add(mesh);
            var body = new GameObject("Clock tower"); body.transform.SetParent(transform, false);
            body.AddComponent<MeshFilter>().sharedMesh = mesh; var renderer = body.AddComponent<MeshRenderer>(); renderer.sharedMaterials = order.Select(m => palette[m]).ToArray();
            renderer.shadowCastingMode = ShadowCastingMode.On; renderer.lightProbeUsage = painted.lightProbeUsage; renderer.reflectionProbeUsage = painted.reflectionProbeUsage;
            // The estate's meshes carry their own night bounce (see VenueModel); without it the snow on this roof would be the one dark roof in the yard.
            var bounce = new MaterialPropertyBlock(); painted.GetPropertyBlock(bounce); if (!bounce.isEmpty) renderer.SetPropertyBlock(bounce);
            foreach (int sx in new[] { -1, 1 })
            {
                var lamp = new GameObject("Clock tower lantern").AddComponent<Light>(); lamp.transform.SetParent(body.transform, false); lamp.transform.localPosition = c + new Vector3(sx * (W / 2 + .1f), 4.95f, Dp / 2 + .45f);
                lamp.type = LightType.Point; lamp.color = new Color(1f, .72f, .4f); lamp.intensity = 1.5f; lamp.range = 5.5f; lamp.shadows = LightShadows.None;
            }
            var beacon = new GameObject("Clock tower lantern room").AddComponent<Light>(); beacon.transform.SetParent(body.transform, false); beacon.transform.localPosition = c + new Vector3(0, (r1 + l1) / 2, 0);
            beacon.type = LightType.Point; beacon.color = new Color(1f, .78f, .45f); beacon.intensity = 1.2f; beacon.range = 6f; beacon.shadows = LightShadows.None;

            // The dials themselves.
            var face = Face(); var faceMaterial = new Material(WardrobeModels.LitShader()) { name = "Clock dial" }; owned.Add(faceMaterial);
            if (faceMaterial.HasProperty("_MainTex")) faceMaterial.SetTexture("_MainTex", face); if (faceMaterial.HasProperty("_BaseMap")) faceMaterial.SetTexture("_BaseMap", face);
            if (faceMaterial.HasProperty("_Color")) faceMaterial.SetColor("_Color", Color.white); if (faceMaterial.HasProperty("_Glossiness")) faceMaterial.SetFloat("_Glossiness", .15f); if (faceMaterial.HasProperty("_Smoothness")) faceMaterial.SetFloat("_Smoothness", .15f);
            // Lit from behind, as a station clock is: it reads across the courtyard at night.
            if (faceMaterial.HasProperty("_EmissionMap")) { faceMaterial.SetTexture("_EmissionMap", face); faceMaterial.SetColor("_EmissionColor", new Color(.95f, .78f, .52f) * .85f); faceMaterial.EnableKeyword("_EMISSION"); faceMaterial.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            var second = palette.TryGetValue("Berry", out var berry) ? berry : palette["Brass"];
            MakeDial(body.transform, c + new Vector3(0, dy, Dp / 2 + .11f), Vector3.forward, .9f, faceMaterial, palette["Ink"], second, palette["Brass"]);
            foreach (int sx in new[] { -1, 1 }) MakeDial(body.transform, c + new Vector3(sx * (W / 2 + .1f), dy, 0), Vector3.right * sx, .7f, faceMaterial, palette["Ink"], second, palette["Brass"]);
            Set(DateTime.Now, 1);
            Debug.Log("[Starlight Cabaret] Clock tower built: " + mesh.vertexCount + " vertices, " + dials.Count + " dials showing " + DateTime.Now.ToString("HH:mm:ss"));
        }

        // Take the old block, its painted dial and its roof out of the station mesh. Garland bulbs are left alone.
        void Strip(Mesh mesh, Material[] materials, Transform part)
        {
            var vertices = mesh.vertices; var inside = new bool[vertices.Length]; var toVenue = transform.worldToLocalMatrix * part.localToWorldMatrix;
            for (int i = 0; i < vertices.Length; i++) inside[i] = Old.Contains(toVenue.MultiplyPoint3x4(vertices[i]));
            int removed = 0;
            for (int sub = 0; sub < mesh.subMeshCount && sub < materials.Length; sub++)
            {
                if (!materials[sub] || materials[sub].name.StartsWith("Filament", StringComparison.Ordinal) || materials[sub].name.StartsWith("Tree lamp", StringComparison.Ordinal)) continue;
                var triangles = mesh.GetTriangles(sub); var kept = new List<int>(triangles.Length);
                for (int t = 0; t < triangles.Length; t += 3)
                {
                    if (inside[triangles[t]] && inside[triangles[t + 1]] && inside[triangles[t + 2]]) { removed++; continue; }
                    kept.Add(triangles[t]); kept.Add(triangles[t + 1]); kept.Add(triangles[t + 2]);
                }
                if (kept.Count != triangles.Length) mesh.SetTriangles(kept, sub, false);
            }
            Debug.Log("[Starlight Cabaret] Clock tower: " + removed + " triangles of the old block removed");
        }

        // ---- the face: ivory, a double rim, minute and hour marks and Roman numerals, all drawn here
        Texture2D Face()
        {
            const int n = 512; var px = new Color[n * n]; var ivory = new Color(.93f, .87f, .72f); var ink = new Color(.07f, .06f, .07f); var gold = new Color(.62f, .43f, .16f);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float u = (x + .5f) / n * 2 - 1, v = (y + .5f) / n * 2 - 1, r = Mathf.Sqrt(u * u + v * v);
                var col = Color.Lerp(ivory, ivory * new Color(.9f, .84f, .74f), Mathf.SmoothStep(.35f, 1f, r));
                float Band(float at, float half) => Mathf.Clamp01((half - Mathf.Abs(r - at)) * n / 2 + .5f);
                col = Color.Lerp(col, gold, Band(.965f, .03f)); col = Color.Lerp(col, ink, Band(.925f, .008f)); col = Color.Lerp(col, ink, Band(.80f, .005f)); col = Color.Lerp(col, ink, Band(.50f, .004f));
                col = Color.Lerp(col, gold, Mathf.Clamp01((.045f - r) * n / 2 + .5f));
                px[y * n + x] = col;
            }
            void Line(Vector2 a, Vector2 b, float width, Color colour)
            {
                // a, b in dial units (-1..1, y up); width in dial units.
                float w = width * n / 4; Vector2 pa = (a + Vector2.one) * (n / 2f), pb = (b + Vector2.one) * (n / 2f);
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(pa.x, pb.x) - w - 1)), x1 = Mathf.Min(n - 1, Mathf.CeilToInt(Mathf.Max(pa.x, pb.x) + w + 1)), yy0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(pa.y, pb.y) - w - 1)), yy1 = Mathf.Min(n - 1, Mathf.CeilToInt(Mathf.Max(pa.y, pb.y) + w + 1));
                var ab = pb - pa; float len2 = Mathf.Max(ab.sqrMagnitude, 1e-6f);
                for (int y = yy0; y <= yy1; y++) for (int x = x0; x <= x1; x++)
                {
                    var p = new Vector2(x + .5f, y + .5f); float t = Mathf.Clamp01(Vector2.Dot(p - pa, ab) / len2); float d = (p - (pa + ab * t)).magnitude;
                    float cover = Mathf.Clamp01(w - d + .5f); if (cover > 0) px[y * n + x] = Color.Lerp(px[y * n + x], colour, cover);
                }
            }
            for (int m = 0; m < 60; m++)
            {
                float a = m * Mathf.PI / 30; var dir = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                if (m % 5 == 0) Line(dir * .815f, dir * .91f, .03f, ink); else Line(dir * .85f, dir * .905f, .01f, ink);
            }
            string[] numerals = { "XII", "I", "II", "III", "IIII", "V", "VI", "VII", "VIII", "IX", "X", "XI" };
            for (int h = 0; h < 12; h++)
            {
                float a = h * Mathf.PI / 6; var up = new Vector2(Mathf.Sin(a), Mathf.Cos(a)); var right = new Vector2(up.y, -up.x); var centre = up * .655f;
                // Glyphs stand with their feet toward the middle, as on a tower clock.
                const float height = .2f, stroke = .022f, gap = .028f; float Width(char g) => g == 'I' ? .03f : .1f;
                string text = numerals[h]; float total = text.Sum(Width) + gap * (text.Length - 1), at = -total / 2;
                Vector2 P(float x, float y) => centre + right * x + up * y;
                foreach (char g in text)
                {
                    float w = Width(g), l = at, r = at + w, m2 = at + w / 2, t = height / 2, b = -height / 2;
                    if (g == 'I') Line(P(m2, b), P(m2, t), stroke, ink);
                    else if (g == 'V') { Line(P(l, t), P(m2, b), stroke, ink); Line(P(r, t), P(m2, b), stroke * .6f, ink); }
                    else { Line(P(l, t), P(r, b), stroke, ink); Line(P(r, t), P(l, b), stroke * .6f, ink); }
                    // Serifs.
                    Line(P(l - .012f, t), P(r + .012f, t), stroke * .45f, ink); Line(P(l - .012f, b), P(r + .012f, b), stroke * .45f, ink);
                    at += w + gap;
                }
            }
            var texture = new Texture2D(n, n, TextureFormat.RGB24, true) { name = "Clock dial", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            texture.SetPixels(px); texture.Apply(true, true); owned.Add(texture); return texture;
        }

        Mesh Flat(string name, Vector3[] outline)
        {
            // A convex outline in the dial plane, fanned from its first corner, facing +z.
            var mesh = new Mesh { name = name }; var tri = new List<int>(); for (int i = 1; i + 1 < outline.Length; i++) { tri.Add(0); tri.Add(i + 1); tri.Add(i); }
            mesh.vertices = outline; mesh.normals = outline.Select(_ => Vector3.forward).ToArray(); mesh.uv = outline.Select(_ => Vector2.zero).ToArray(); mesh.triangles = tri.ToArray(); mesh.RecalculateBounds(); owned.Add(mesh); return mesh;
        }
        void MakeDial(Transform parent, Vector3 centre, Vector3 normal, float radius, Material face, Material ink, Material second, Material cap)
        {
            var root = new GameObject("Clock dial").transform; root.SetParent(parent, false); root.localPosition = centre; root.localRotation = Quaternion.LookRotation(normal, Vector3.up); root.localScale = Vector3.one * radius;
            // Seen from in front, the plane's own x runs to the viewer's left: the picture is laid on mirrored so XII III VI IX read the right way round.
            const int sides = 64; var v = new Vector3[sides + 1]; var uv = new Vector2[sides + 1]; var tri = new int[sides * 3]; v[0] = Vector3.zero; uv[0] = new Vector2(.5f, .5f);
            for (int i = 0; i < sides; i++) { float a = i * Mathf.PI * 2 / sides; v[i + 1] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); uv[i + 1] = new Vector2(.5f - Mathf.Cos(a) * .5f, .5f + Mathf.Sin(a) * .5f); tri[i * 3] = 0; tri[i * 3 + 1] = i + 1; tri[i * 3 + 2] = (i + 1) % sides + 1; }
            var disc = new Mesh { name = "Clock dial", vertices = v, uv = uv, triangles = tri, normals = v.Select(_ => Vector3.forward).ToArray() }; disc.RecalculateBounds(); owned.Add(disc);
            Transform Part(string name, Mesh mesh, Material material, float lift)
            {
                var go = new GameObject(name); go.transform.SetParent(root, false); go.transform.localPosition = Vector3.forward * lift; go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = material; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; return go.transform;
            }
            Part("Face", disc, face, 0);
            // Hands point up at rest and turn about the dial's axis; a tail balances each.
            var hour = Part("Hour hand", Flat("Hour hand", new[] { new Vector3(0, -.14f), new Vector3(-.05f, -.02f), new Vector3(-.075f, .34f), new Vector3(0, .52f), new Vector3(.075f, .34f), new Vector3(.05f, -.02f) }), ink, .012f);
            var minute = Part("Minute hand", Flat("Minute hand", new[] { new Vector3(0, -.18f), new Vector3(-.035f, -.02f), new Vector3(-.045f, .6f), new Vector3(0, .8f), new Vector3(.045f, .6f), new Vector3(.035f, -.02f) }), ink, .02f);
            var sweep = Part("Second hand", Flat("Second hand", new[] { new Vector3(-.012f, -.24f), new Vector3(-.012f, .86f), new Vector3(.012f, .86f), new Vector3(.012f, -.24f) }), second, .028f);
            var hub = new Vector3[12]; for (int i = 0; i < 12; i++) { float a = -i * Mathf.PI / 6; hub[i] = new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * .06f; }
            Part("Hub", Flat("Clock hub", hub), cap, .034f);
            dials.Add(new Dial { Hour = hour, Minute = minute, Second = sweep });
        }

        // Clockwise for someone looking at the dial is a positive turn about its outward axis.
        void Set(DateTime now, float settle)
        {
            Shown = now;
            float seconds = now.Second - 1 + Tick(settle), minutes = now.Minute + now.Second / 60f, hours = now.Hour % 12 + minutes / 60f;
            foreach (var d in dials)
            {
                d.Hour.localRotation = Quaternion.Euler(0, 0, hours * 30f); d.Minute.localRotation = Quaternion.Euler(0, 0, minutes * 6f); d.Second.localRotation = Quaternion.Euler(0, 0, seconds * 6f);
            }
        }
        // A station clock's second hand jumps, overshoots a little and settles.
        static float Tick(float t) { t = Mathf.Clamp01(t / .22f); return 1 + Mathf.Sin(t * Mathf.PI) * .18f * (1 - t) - (1 - t) * (1 - t); }
        void Update()
        {
            if (dials.Count == 0) return;
            var now = DateTime.Now; if (now.Second != shownSecond) { shownSecond = now.Second; tickAt = Time.unscaledTime; }
            Set(now, Time.unscaledTime - tickAt);
        }
    }
}
