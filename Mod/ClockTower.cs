using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
namespace StarlightCabaret
{
    // A single clock case. Its three dials share the level of the moving
    // escapement on the back, clear of the ridge walkway behind it.
    //
    // Built in Awake, like everything on the venue root that has to be hidden
    // and shown with it.
    [DefaultExecutionOrder(15590)]
    internal sealed class ClockTower : MonoBehaviour
    {
        const string StationPart = "32 | Station canopy and clock tower";
        // The middle canopy's roof as the estate draws it (venue-local): the ridge runs along x at z -31.5, 5.35 up,
        // the eaves lie 4.12 to either side at 3.47 (a 24.5 degree pitch), and the snow on it is a slab .14 deep,
        // whose underside is the station's ceiling seen from the platform (see Reface).
        const float RidgeZ = -31.5f, RidgeY = 5.35f, EaveY = 3.47f, HalfSpan = 4.12f, SnowDepth = .14f, Pitch = (RidgeY - EaveY) / HalfSpan;
        static float SnowTop(float z) => RidgeY + SnowDepth - Pitch * Mathf.Abs(z - RidgeZ);
        // Venue-local: the old block, on the front slope, that is taken out.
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
            HallStaging.Run(Build(), "clock tower", e => Debug.LogWarning("[Starlight Cabaret] Clock tower unavailable: " + e.GetType().Name + " " + e.Message));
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

        // Walk a footprint clockwise as seen from above (x east, z north) and every wall faces out.
        static Vector3 At(Vector2 p, float y) => new Vector3(p.x, y, p.y);
        static void Wall(Shape s, string m, Vector2 a, Vector2 b, float topA, float topB)
        {
            s.Quad(m, At(a, SnowTop(a.y) - .01f), At(b, SnowTop(b.y) - .01f), At(b, topB), At(a, topA));
        }
        static void QuadOut(Shape s, string m, Vector3 outward, Vector3 a, Vector3 b, Vector3 c, Vector3 d) { if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0) s.Quad(m, d, c, b, a); else s.Quad(m, a, b, c, d); }
        static void TriOut(Shape s, string m, Vector3 outward, Vector3 a, Vector3 b, Vector3 c) { if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0) s.Tri(m, a, c, b); else s.Tri(m, a, b, c); }
        // The top of the station roof's snow straight over (0, z), venue-local, below the old block's own snow roof; NaN if none.
        float SnowAt(Mesh mesh, Material[] materials, Transform part, float z)
        {
            var to = transform.worldToLocalMatrix * part.localToWorldMatrix; var v = mesh.vertices; float best = float.NaN;
            for (int sub = 0; sub < mesh.subMeshCount && sub < materials.Length; sub++)
            {
                if (!materials[sub] || materials[sub].name != "Fresh snow") continue;
                var t = mesh.GetTriangles(sub);
                for (int k = 0; k < t.Length; k += 3)
                {
                    Vector3 p = to.MultiplyPoint3x4(v[t[k]]), q = to.MultiplyPoint3x4(v[t[k + 1]]), r = to.MultiplyPoint3x4(v[t[k + 2]]);
                    float d = (q.z - r.z) * (p.x - r.x) + (r.x - q.x) * (p.z - r.z); if (Mathf.Abs(d) < 1e-7f) continue;
                    float u = ((q.z - r.z) * -r.x + (r.x - q.x) * (z - r.z)) / d, w = ((r.z - p.z) * -r.x + (p.x - r.x) * (z - r.z)) / d;
                    if (u < 0 || w < 0 || u + w > 1) continue;
                    float y = u * p.y + w * q.y + (1 - u - w) * r.y; if (y < 6f && !(y <= best)) best = y;
                }
            }
            return best;
        }

        static void Foot(Shape s, Vector3 c, float w, float depth, float floor, string lead)
        {
            // Only the sill projects over the eave. The curb, its flashing and
            // the snow bank all land on the slope, above the platform ceiling.
            float sill = floor - .15f; const float lap = .035f;
            float half = w / 2 + .04f, front = RidgeZ + HalfSpan - .23f, back = c.z - depth / 2 - .02f;
            var foot = new[] { new Vector2(c.x - half, front), new Vector2(c.x + half, front),
                               new Vector2(c.x + half, back), new Vector2(c.x - half, back) };
            for (int i = 0; i < 4; i++)
            {
                Vector2 a = foot[i], b = foot[(i + 1) % 4], dir = (b - a).normalized;
                Wall(s, "Chestnut", a, b, sill, sill);
                var post = new Vector3(a.x - Mathf.Sign(a.x - c.x) * .05f, 0, a.y - Mathf.Sign(a.y - c.z) * .05f);
                s.Block("OakLight", post, Vector2.one * .14f, Vector2.one * .14f, SnowTop(a.y) + .10f, sill);
                Vector2 n = new Vector2(-dir.y, dir.x) * lap, l = a + n - dir * lap, r = b + n + dir * lap;
                Vector3 Lip(Vector2 p) => At(p, SnowTop(p.y) + .12f);
                Wall(s, lead, l, r, Lip(l).y, Lip(r).y);
                QuadOut(s, lead, Vector3.up, Lip(l), Lip(r), Lip(r - n), Lip(l - n));
            }
            // Snow tapers into the roof just short of the gutter.
            Vector3 Bank(float x, float d, float lift) => new Vector3(c.x + x, SnowTop(front + d) + lift, front + d);
            Vector3 T(float x) => Bank(x, .005f, .156f);
            Vector3 M(float x) => Bank(x, .1f, .095f);
            Vector3 O(float x) => Bank(x, .21f, -.01f);
            float full = half - .22f;
            var outward = Vector3.up + Vector3.forward;
            QuadOut(s, "Fresh snow", outward, T(-full), T(full), M(full), M(-full));
            QuadOut(s, "Fresh snow", outward, M(-full), M(full), O(full), O(-full));
            foreach (int e in new[] { -1, 1 })
            {
                var tip = Bank(e * half, .005f, -.01f);
                TriOut(s, "Fresh snow", outward + Vector3.right * e, T(e * full), M(e * full), tip);
                TriOut(s, "Fresh snow", outward + Vector3.right * e, M(e * full), O(e * full), tip);
            }
            s.Box("Oak", c + Vector3.up * (sill + .075f), new Vector3(w + .36f, .15f, depth + .18f));
        }

        System.Collections.IEnumerator Build()
        {
            var part = transform.Find(StationPart); var filter = part ? part.GetComponent<MeshFilter>() : null; var painted = part ? part.GetComponent<MeshRenderer>() : null;
            if (!filter || !painted || !filter.sharedMesh) throw new InvalidOperationException("station part not found");
            var palette = new Dictionary<string, Material>(); foreach (var m in painted.sharedMaterials) if (m) palette[m.name] = m;
            foreach (var need in new[] { "Petrol", "Oak", "OakLight", "Chestnut", "Brass", "Ivory", "Fresh snow", "Ink", "Star" }) if (!palette.ContainsKey(need)) throw new InvalidOperationException("estate material " + need + " missing");
            // The flashing is the estate's iron, which the station part itself does not use.
            foreach (var other in GetComponentsInChildren<MeshRenderer>(true)) foreach (var m in other.sharedMaterials) if (m && m.name == "Iron" && !palette.ContainsKey(m.name)) palette[m.name] = m;
            string lead = palette.ContainsKey("Iron") ? "Iron" : "Ink";
            // Read the same solid the server uses. Its top is the eave board and
            // its rear edge meets the inspection hatch built by the rooftop route.
            var anchor = transform.Find("Places rooftops clock collision");
            var box = anchor ? anchor.GetComponent<BoxCollider>() : null;
            if (!box) throw new InvalidOperationException("station clock solid not found");
            var c = new Vector3(anchor.localPosition.x, 0, anchor.localPosition.z);
            float y1 = anchor.localPosition.y + box.size.y / 2 - .12f, y0 = y1 - 2.32f;
            float W = box.size.x - .4f, Dp = box.size.z;
            // Everything below is fitted to the roof as written above; say so if the estate's roof is not there.
            float ridgeSnow = SnowAt(filter.sharedMesh, painted.sharedMaterials, part, RidgeZ), slopeSnow = SnowAt(filter.sharedMesh, painted.sharedMaterials, part, RidgeZ + 1.5f);
            if (!(Mathf.Abs(ridgeSnow - SnowTop(RidgeZ)) <= .03f && Mathf.Abs(slopeSnow - SnowTop(RidgeZ + 1.5f)) <= .03f)) Debug.LogWarning("[Starlight Cabaret] Clock tower: the station roof is not where the turret expects it (snow at " + ridgeSnow.ToString("F2") + " on the ridge, " + slopeSnow.ToString("F2") + " on the slope)");
            yield return null;
            Strip(filter.sharedMesh, painted.sharedMaterials, part); yield return null;
            Reface(filter.sharedMesh, painted.sharedMaterials, part); yield return null;

            var s = new Shape();
            string glow = palette.ContainsKey("Filament honey") ? "Filament honey" : "Star";
            Foot(s, c, W, Dp, y0, lead);
            // The rear laps two centimetres under the hatch. Keep the front
            // battens and posts clear of the gears and the route's side trim.
            float dy = (y0 + y1) / 2, tall = y1 - y0;
            s.Box("Petrol", c + new Vector3(0, dy, -.01f), new Vector3(W + .08f, tall, Dp + .02f));
            for (float x = -1; x <= 1; x += .4f)
                s.Box("Chestnut", c + new Vector3(x, dy, Dp / 2 + .012f), new Vector3(.055f, tall, .035f));
            foreach (int sx in new[] { -1, 1 })
            {
                var post = c + new Vector3(sx * (W / 2 - .04f), 0, Dp / 2 - .04f);
                s.Box("OakLight", post + Vector3.up * dy, new Vector3(.26f, tall, .26f));
                s.Box("Oak", post + Vector3.up * (y0 + .09f), new Vector3(.36f, .18f, .36f));
                s.Box("Oak", post + Vector3.up * (y1 - .08f), new Vector3(.36f, .16f, .36f));
            }
            // Cornice: a band, a row of dentils under it, and the eave board.
            s.Box("OakLight", c + new Vector3(0, y1 + .06f, 0), new Vector3(W + .56f, .12f, Dp + .3f));
            for (int side = -1; side <= 1; side += 2)
            {
                for (float x = -W / 2 + .08f; x <= W / 2 - .05f; x += .2f) s.Box("Ivory", c + new Vector3(x, y1 - .06f, side * (Dp / 2 + .09f)), new Vector3(.1f, .1f, .09f));
                for (float z = -Dp / 2 + .1f; z <= Dp / 2 - .05f; z += .2f) s.Box("Ivory", c + new Vector3(side * (W / 2 + .18f), y1 - .06f, z), new Vector3(.32f, .1f, .1f));
            }
            s.Box("Chestnut", c + new Vector3(0, y1 + .16f, 0), new Vector3(W + .9f, .08f, Dp + .9f));
            // One hipped snow cap, directly on the clock cornice.
            float r0 = y1 + .2f, r1 = r0 + .68f;
            // (a pyramid with knife edges to 2.34.43) It rolls over the eave board and falls in a soft hip from the finial.
            SoftSnow.Pillow(s, c + Vector3.up * (r0 - .02f), Quaternion.identity, new Vector2(W + .90f, Dp + .90f), .17f, 4.1f, r1 - r0 - .15f, .45f, 40);
            s.Block("Brass", c, new Vector2(.5f, .29f), new Vector2(.22f, .12f), r1, r1 + .065f);
            s.Box("Brass", c + Vector3.up * (r1 + .15f), new Vector3(.035f, .18f, .035f));
            float star = r1 + .36f;
            for (int k = 0; k < 4; k++)
            {
                var out2 = Quaternion.Euler(0, 0, k * 90) * Vector3.up * .22f; var side2 = Quaternion.Euler(0, 0, k * 90 + 45) * Vector3.up * .065f; var prev = Quaternion.Euler(0, 0, k * 90 - 45) * Vector3.up * .065f; var o = c + Vector3.up * star;
                foreach (int f in new[] { -1, 1 }) { var nose = Vector3.forward * (.05f * f); if (f > 0) { s.Tri("Star", o + nose, o + out2, o + side2); s.Tri("Star", o + nose, o + prev, o + out2); } else { s.Tri("Star", o + nose, o + side2, o + out2); s.Tri("Star", o + nose, o + out2, o + prev); } }
            }
            yield return null;
            // Dial surrounds: a brass bezel standing out of the boards.
            s.Ring("Brass", c + new Vector3(0, dy, Dp / 2 + .03f), Vector3.forward, .9f, .98f, .1f);
            s.Ring("Oak", c + new Vector3(0, dy, Dp / 2 + .03f), Vector3.forward, .98f, 1.035f, .05f);
            // Mount the side dials on opaque enamel plates between the old
            // posts. Their backs clear the outermost mullions (x = 1.492)
            // and their tops stay below the snow already on the side frames.
            float plate = box.size.x / 2;
            const float sideRadius = .525f;
            foreach (int sx in new[] { -1, 1 })
            {
                var normal = Vector3.right * sx;
                var at = c + new Vector3(sx * plate, dy, 0);
                s.Box("Petrol", at + normal * .02f, new Vector3(.04f, 1.328f, 1.635f));
                foreach (int k in new[] { -1, 1 })
                {
                    s.Box("Oak", at + new Vector3(-sx * .068f, k * .615f, 0), new Vector3(.148f, .082f, 1.62f));
                    s.Box("Brass", at + new Vector3(sx * .048f, k * .646f, 0), new Vector3(.018f, .027f, 1.635f));
                    foreach (int j in new[] { -1, 1 })
                        s.Ring("Brass", at + new Vector3(sx * .04f, k * .475f, j * .64f), normal, 0, .044f, .018f, 8);
                }
                s.Ring("Brass", at + normal * .04f, normal, sideRadius, .594f, .064f);
                s.Ring("Oak", at + normal * .04f, normal, .594f, .628f, .039f);
            }
            // Two brass lanterns on the front posts light the face.
            foreach (int sx in new[] { -1, 1 })
            {
                var at = c + new Vector3(sx * (W / 2 + .02f), y0 + .49f, Dp / 2 + .2f);
                s.Box("Brass", at + Vector3.up * .17f, new Vector3(.2f, .05f, .2f)); s.Box("Brass", at - Vector3.up * .17f, new Vector3(.2f, .05f, .2f)); s.Box(glow, at, new Vector3(.14f, .28f, .14f));
                s.Box("Oak", at + new Vector3(0, .1f, -.13f), new Vector3(.05f, .05f, .2f));
            }

            yield return null;
            var order = s.T.Keys.ToList(); var mesh = s.Bake("Clock tower", order); owned.Add(mesh);
            var body = new GameObject("Clock tower"); body.transform.SetParent(transform, false);
            body.AddComponent<MeshFilter>().sharedMesh = mesh; var renderer = body.AddComponent<MeshRenderer>(); renderer.sharedMaterials = order.Select(m => palette[m]).ToArray();
            renderer.shadowCastingMode = ShadowCastingMode.On; renderer.lightProbeUsage = painted.lightProbeUsage; renderer.reflectionProbeUsage = painted.reflectionProbeUsage;
            // The estate's meshes carry their own night bounce (see VenueModel); without it the snow on this roof would be the one dark roof in the yard.
            var bounce = new MaterialPropertyBlock(); painted.GetPropertyBlock(bounce); if (!bounce.isEmpty) renderer.SetPropertyBlock(bounce);
            yield return null;
            // Reuse the original lamp for one of the two lanterns on the case.
            var beacon = GetComponentsInChildren<Light>(true).FirstOrDefault(l => l.name == "Clock lantern");
            foreach (int sx in new[] { -1, 1 })
            {
                var lamp = sx < 0 && beacon ? beacon : new GameObject("Clock tower lantern").AddComponent<Light>();
                lamp.transform.SetParent(body.transform, false);
                lamp.transform.localPosition = c + new Vector3(sx * (W / 2 + .1f), y0 + .49f, Dp / 2 + .45f);
                lamp.type = LightType.Point; lamp.color = new Color(1f, .72f, .4f); lamp.intensity = 1f; lamp.range = 5.5f; lamp.shadows = LightShadows.None;
            }

            yield return null;
            // The dials themselves.
            var face = Face(); var faceMaterial = new Material(WardrobeModels.LitShader()) { name = "Clock dial" }; owned.Add(faceMaterial);
            if (faceMaterial.HasProperty("_MainTex")) faceMaterial.SetTexture("_MainTex", face); if (faceMaterial.HasProperty("_BaseMap")) faceMaterial.SetTexture("_BaseMap", face);
            if (faceMaterial.HasProperty("_Color")) faceMaterial.SetColor("_Color", Color.white); if (faceMaterial.HasProperty("_Glossiness")) faceMaterial.SetFloat("_Glossiness", .15f); if (faceMaterial.HasProperty("_Smoothness")) faceMaterial.SetFloat("_Smoothness", .15f);
            // Lit from behind, as a station clock is: it reads across the courtyard at night.
            if (faceMaterial.HasProperty("_EmissionMap")) { faceMaterial.SetTexture("_EmissionMap", face); faceMaterial.SetColor("_EmissionColor", new Color(.95f, .78f, .52f) * .85f); faceMaterial.EnableKeyword("_EMISSION"); faceMaterial.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            var second = palette.TryGetValue("Berry", out var berry) ? berry : palette["Brass"];
            MakeDial(body.transform, c + new Vector3(0, dy, Dp / 2 + .11f), Vector3.forward, .9f, faceMaterial, palette["Ink"], second, palette["Brass"]);
            foreach (int sx in new[] { -1, 1 }) MakeDial(body.transform, c + new Vector3(sx * (plate + .09f), dy, 0), Vector3.right * sx, sideRadius, faceMaterial, palette["Ink"], second, palette["Brass"]);
            Set(DateTime.Now, 1);
            Debug.Log("[Starlight Cabaret] Clock tower built on the courtyard slope (roof snow " + ridgeSnow.ToString("F2") + " at ridge, " + slopeSnow.ToString("F2") + " 1.5 m down the slope): " + mesh.vertexCount + " vertices, " + dials.Count + " dials showing " + DateTime.Now.ToString("HH:mm:ss"));
        }

        // The four canopy slabs are inside out on the courtyard slope. Match
        // all three corners to one slab, including at the shared gables, so
        // the visible surface sits on the walkable snow, not 14 cm below it.
        static bool Inward(Vector3 a, Vector3 b, Vector3 c)
        {
            foreach (var roof in Canopies)
            {
                float Top(float z) => CanopyTop(roof, z);
                bool On(Vector3 v) => Mathf.Abs(v.x - roof.x) <= roof.halfWidth + .005f && Mathf.Abs(v.z - roof.z) <= roof.span + .005f &&
                    Mathf.Abs(v.y - (Top(v.z) - SnowDepth / 2)) <= SnowDepth / 2 + .005f;
                if (!On(a) || !On(b) || !On(c)) continue;
                Vector3 n = Vector3.Cross(b - a, c - a).normalized, m = (a + b + c) / 3;
                if (Mathf.Abs(n.y) > .5f) return n.y * (m.y - Top(m.z) + SnowDepth / 2) < 0;
                if (Mathf.Abs(n.z) > Mathf.Abs(n.x)) return n.z * (m.z - roof.z) < 0;
                return n.x * (m.x - roof.x) < 0;
            }
            return false;
        }
        static readonly (float x, float z, float halfWidth, float span, float height)[] Canopies =
        {
            (0, RidgeZ, 5, HalfSpan, RidgeY), (-9, RidgeZ, 4, HalfSpan, 4.4f),
            (9, RidgeZ, 4, HalfSpan, 4.4f), (0, -38.5f, 4, 3.04f, 4.15f)
        };
        static float CanopyTop((float x, float z, float halfWidth, float span, float height) roof, float z) =>
            EaveY + SnowDepth + (roof.height - EaveY) * (1 - Mathf.Abs(z - roof.z) / roof.span);

        // Both the rolled eaves and the icehouse vault are decorative, authored in
        // venue space. Tuck their crowns under the walkable snow once at load.
        internal static void FitCanopyTrim(Vector3[] points)
        {
            for (int i = 0; i < points.Length; ++i)
            {
                var p = points[i];
                float edge = float.PositiveInfinity, top = float.PositiveInfinity;
                foreach (var roof in Canopies)
                {
                    float distance = Mathf.Max(Mathf.Abs(p.x - roof.x) - roof.halfWidth, Mathf.Abs(p.z - roof.z) - roof.span);
                    // Triangles straddling a seam need clearance under both slopes.
                    if (distance > .4f) continue;
                    edge = Mathf.Min(edge, distance);
                    top = Mathf.Min(top, Mathf.Max(EaveY + SnowDepth, CanopyTop(roof, p.z)));
                }
                if (edge >= .24f) continue;
                // Compress the last 4 cm instead of flattening the lip. Leave 8 mm
                // beneath the slab and blend back to the full roll beyond the edge.
                float start = top - .048f, excess = p.y - start;
                if (excess <= 0) continue;
                float fitted = start + .04f * excess / (.04f + excess);
                points[i].y = Mathf.Lerp(fitted, p.y, Mathf.InverseLerp(.11f, .24f, edge));
            }
        }

        void Reface(Mesh mesh, Material[] materials, Transform part)
        {
            var to = transform.worldToLocalMatrix * part.localToWorldMatrix; var source = mesh.vertices; var p = new Vector3[source.Length];
            for (int i = 0; i < p.Length; i++) p[i] = to.MultiplyPoint3x4(source[i]);
            var turn = new Dictionary<int, HashSet<int>>(); var mine = new HashSet<int>();
            for (int sub = 0; sub < mesh.subMeshCount && sub < materials.Length; sub++)
            {
                if (!materials[sub] || materials[sub].name != "Fresh snow") continue;
                var t = mesh.GetTriangles(sub);
                for (int k = 0; k < t.Length; k += 3)
                {
                    if (!Inward(p[t[k]], p[t[k + 1]], p[t[k + 2]])) continue;
                    if (!turn.TryGetValue(sub, out var set)) turn[sub] = set = new HashSet<int>();
                    set.Add(k); mine.Add(t[k]); mine.Add(t[k + 1]); mine.Add(t[k + 2]);
                }
            }
            // A face turned takes its vertices' normals with it, so they must be its own.
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                var t = mesh.GetTriangles(sub); turn.TryGetValue(sub, out var set);
                for (int k = 0; k < t.Length; k += 3)
                    if ((set == null || !set.Contains(k)) && (mine.Contains(t[k]) || mine.Contains(t[k + 1]) || mine.Contains(t[k + 2]))) { Debug.LogWarning("[Starlight Cabaret] Clock tower: the canopy's snow shares vertices, left as it is"); return; }
            }
            var normals = mesh.normals; if (normals.Length == source.Length) foreach (int i in mine) normals[i] = -normals[i];
            int turned = 0;
            foreach (var pair in turn)
            {
                var t = mesh.GetTriangles(pair.Key);
                foreach (int k in pair.Value) { (t[k + 1], t[k + 2]) = (t[k + 2], t[k + 1]); turned++; }
                mesh.SetTriangles(t, pair.Key, false);
            }
            if (normals.Length == source.Length) mesh.normals = normals;
            Debug.Log("[Starlight Cabaret] Clock tower: " + turned + " station canopy faces turned right side out");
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
        internal static object DialPixels()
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
            return px;
        }
        Texture2D Face()
        {
            const int n = 512; var px = HallPixels.Take<Color[]>("dial", DialPixels);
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
