using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // Snow over the whole estate. The map came with a hundred and twenty-eight diamonds in one box above the
    // courtyard; anywhere else the night was dry. Here the snow falls round whoever looks, wherever they go,
    // in three depths: five hundred flakes within arm's reach and a little beyond, fifteen hundred in the middle
    // distance and a veil of twenty-three hundred farther off. Each depth is a box that travels with the camera
    // (a flake keeps its own place in the world, so walking does not drag the snow along), and a far flake is
    // drawn no smaller than a dot the game's coarse picture can hold. A wind turns and gusts. Snow does not
    // fall through roofs or the glass vault: a plan of the tops of everything in the venue is drawn once from
    // its meshes, and a flake below that top is not shown.
    [DefaultExecutionOrder(15770)]
    internal sealed class Snowfall : MonoBehaviour
    {
        struct Depth { internal Vector3 Half; internal int Count; internal float Small, Large, Alpha, From, Rise; }
        static readonly Depth[] Depths =
        {
            new Depth { Half = new Vector3(6, 5, 6), Count = 520, Small = .011f, Large = .020f, Alpha = .95f, From = .5f, Rise = 1.4f },
            new Depth { Half = new Vector3(14, 8, 14), Count = 1500, Small = .018f, Large = .032f, Alpha = .82f, From = 4f, Rise = 3f },
            new Depth { Half = new Vector3(28, 13, 28), Count = 2300, Small = .045f, Large = .080f, Alpha = .52f, From = 11f, Rise = 5f },
        };
        const int Count = 4320;
        // The game draws a coarse picture (a few hundred rows) and enlarges it. A flake is drawn no smaller than
        // this many of its rows across, or it would fall between them and not be seen at all.
        const float LeastRows = 2.6f;
        // The plan of tops: half-metre cells over the venue (venue-local metres).
        const float Cell = .5f, MinX = -62f, MinZ = -84f; const int Wide = 249, Deep = 265; const float Open = -.31f;
        internal static bool Ready => instance && instance.ready; internal static int Falling { get; private set; }
        internal static float TopAt(float x, float z) => instance ? instance.Top(x, z) : Open;
        internal static Vector3 WindAt(Vector3 world)
        {
            if (!Ready) return Vector3.zero;
            var p = instance.transform.InverseTransformPoint(world);
            if (p.x < MinX || p.x >= MinX + Wide * Cell || p.z < MinZ || p.z >= MinZ + Deep * Cell)
                return Vector3.zero;
            return p.y > instance.Top(p.x, p.z) ? Grounds.Wind.World : Vector3.zero;
        }
        static readonly string[] SkyLayers = { "Moon and aurora sky", "Lunar mare", "Winter star field", "Passing cirrus", "Auroral curtains", "Moon door" };
        static Snowfall instance;
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        float[] top; bool ready;
        struct Flake { internal Vector3 Home; internal float Fall, Size, Sway, Rate, Wind, Seed; internal int Depth; }
        Flake[] flakes; Mesh mesh; Vector3[] at; Color32[] tint; MeshRenderer flakeRenderer; bool told;

        void Awake()
        {
            instance = this;
            try { Build(); StartCoroutine(Plan()); }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Snowfall unavailable: " + e.GetType().Name + " " + e.Message); }
        }
        void OnDisable() { if (instance == this) Falling = 0; }
        void OnDestroy() { if (instance == this) instance = null; foreach (var o in owned) if (o) Destroy(o); owned.Clear(); }

        void Build()
        {
            var shader = Shader.Find("Sprites/Default"); if (!shader || !shader.isSupported) return;
            var random = new System.Random(1225);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            flakes = new Flake[Count]; int n = 0;
            for (int d = 0; d < Depths.Length; d++) for (int i = 0; i < Depths[d].Count; i++, n++)
            {
                // Most flakes are small and quick; one in seven is a big slow one.
                var depth = Depths[d]; bool big = i % 7 == 0; float size = big ? R(depth.Large * .85f, depth.Large) : R(depth.Small, depth.Large * .7f);
                flakes[n] = new Flake { Depth = d, Home = new Vector3(R(0, depth.Half.x * 2), R(0, depth.Half.y * 2), R(0, depth.Half.z * 2)), Fall = big ? R(.50f, .75f) : R(.70f, 1.25f), Size = size, Sway = R(.10f, .30f), Rate = R(.35f, .9f), Wind = R(.6f, 1.3f), Seed = R(0, 60) };
            }
            var soft = new Texture2D(32, 32, TextureFormat.RGBA32, true) { name = "Snowflake", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; owned.Add(soft);
            var px = new Color32[32 * 32];
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
            {
                float d = Mathf.Sqrt((x - 15.5f) * (x - 15.5f) + (y - 15.5f) * (y - 15.5f)) / 15.5f;
                px[y * 32 + x] = new Color(1, 1, 1, Mathf.Clamp01((1 - d) * 2.4f));
            }
            soft.SetPixels32(px); soft.Apply(true, true);
            var paint = new Material(shader) { name = "Snowfall", mainTexture = soft, renderQueue = 3020 }; owned.Add(paint);
            at = new Vector3[Count * 4]; tint = new Color32[Count * 4]; var uv = new Vector2[Count * 4]; var tris = new int[Count * 6];
            for (int i = 0; i < Count; i++)
            {
                uv[i * 4] = new Vector2(0, 0); uv[i * 4 + 1] = new Vector2(1, 0); uv[i * 4 + 2] = new Vector2(1, 1); uv[i * 4 + 3] = new Vector2(0, 1);
                tris[i * 6] = i * 4; tris[i * 6 + 1] = i * 4 + 2; tris[i * 6 + 2] = i * 4 + 1; tris[i * 6 + 3] = i * 4; tris[i * 6 + 4] = i * 4 + 3; tris[i * 6 + 5] = i * 4 + 2;
            }
            mesh = new Mesh { name = "Snowfall" }; owned.Add(mesh); mesh.MarkDynamic();
            mesh.vertices = at; mesh.uv = uv; mesh.colors32 = tint; mesh.triangles = tris; mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4000);
            var go = new GameObject("Snowfall"); go.transform.SetParent(transform, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            flakeRenderer = go.AddComponent<MeshRenderer>(); flakeRenderer.sharedMaterial = paint; flakeRenderer.shadowCastingMode = ShadowCastingMode.Off; flakeRenderer.receiveShadows = false;
            flakeRenderer.lightProbeUsage = LightProbeUsage.Off; flakeRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off; flakeRenderer.enabled = false;
        }

        IEnumerable<(Transform part, Mesh mesh)> TopMeshes()
        {
            foreach (var filter in GetComponentsInChildren<MeshFilter>(true))
                if (filter) yield return (filter.transform, filter.sharedMesh);
            // In particular the Owl Post gable and the covered boiler stairs.
            // The packed visuals have no CPU copy, and these are not box roofs.
            var places = GetComponent<Places>();
            if (places)
                foreach (var cover in places.WeatherCover)
                    if (cover) yield return (cover.transform, cover.sharedMesh);
        }

        // Roofs that are built after the plan was begun (the grounds come in steps): the snow tunnel hands its own over, and it is laid
        // on the plan once the tunnel stands. The mesh is in the venue's own measure.
        static readonly List<(Mesh roof, Func<bool> stands)> late = new List<(Mesh, Func<bool>)>();
        internal static void Also(Mesh roof, Func<bool> stands) { late.RemoveAll(q => !q.roof); late.Add((roof, stands)); }
        // The tops of everything, drawn from the venue's own meshes eight milliseconds a frame.
        IEnumerator Plan()
        {
            yield return null;
            var plan = new float[Wide * Deep]; for (int i = 0; i < plan.Length; i++) plan[i] = Open;
            var toVenue = transform.worldToLocalMatrix; int done = 0, triangles = 0; float slice = Time.realtimeSinceStartup, began = slice;
            foreach (var (part, source) in TopMeshes())
            {
                if (!source || !source.isReadable) continue;
                string name = part.name; if (name == "Snowfall" || name == "Festive glow" || name == "Moon shafts") continue;
                // The sky is not a roof.
                bool sky = false; for (var up = part; up && up != transform; up = up.parent) if (Array.IndexOf(SkyLayers, up.name) >= 0) { sky = true; break; }
                if (sky) continue;
                // The quest wing is another place altogether (and has no sky).
                var matrix = toVenue * part.localToWorldMatrix; var probe = matrix.MultiplyPoint3x4(source.bounds.center);
                if (probe.x < MinX - 30 || probe.x > MinX + Wide * Cell + 30 || probe.z < MinZ - 30 || probe.z > MinZ + Deep * Cell + 30) continue;
                var points = source.vertices; var local = new Vector3[points.Length]; for (int i = 0; i < points.Length; i++) local[i] = matrix.MultiplyPoint3x4(points[i]);
                for (int sub = 0; sub < source.subMeshCount; sub++)
                {
                    if (source.GetTopology(sub) != MeshTopology.Triangles) continue;
                    var index = source.GetTriangles(sub);
                    for (int k = 0; k + 2 < index.Length; k += 3)
                    {
                        Cover(local[index[k]], local[index[k + 1]], local[index[k + 2]]); triangles++;
                        if (++done >= 400) { done = 0; if (Time.realtimeSinceStartup - slice > .008f) { yield return null; if (!this) yield break; slice = Time.realtimeSinceStartup; } }
                    }
                }
            }
            // Roofs that are there and are not drawn. The hall's glass vault, the room roofs and the platform
            // canopies exist as slabs one cannot pass (the glass itself is not a mesh one could read): thin,
            // wide, overhead. Without them it snowed in the hall on either side of the ridge.
            int slabs = 0;
            foreach (var box in GetComponentsInChildren<BoxCollider>(true))
            {
                if (!box || box.isTrigger || box.attachedRigidbody) continue;
                var matrix = toVenue * box.transform.localToWorldMatrix; var size = box.size; var middle = box.center;
                Vector3 P(float x, float z) => matrix.MultiplyPoint3x4(middle + new Vector3(size.x * x, size.y * .5f, size.z * z));
                Vector3 a = P(-.5f, -.5f), b = P(.5f, -.5f), c = P(.5f, .5f), d = P(-.5f, .5f);
                float thick = matrix.MultiplyVector(new Vector3(0, size.y, 0)).magnitude, wide = Mathf.Min((b - a).magnitude, (d - a).magnitude);
                if (thick > .4f || a.y < 2.5f || Mathf.Abs(a.y - c.y) > .5f) continue;
                // The photo booth has a smaller canopy than the station and hall roofs.
                if (wide < 4f && !box.GetComponent<PhotoBooth>()) continue;
                Cover(a, b, c); Cover(a, c, d); slabs++;
            }
            void Cover(Vector3 a, Vector3 b, Vector3 c)
            {
                // Walls are not tops: a triangle seen edge-on from above covers nothing.
                float area = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z); if (Mathf.Abs(area) < .0004f) return;
                int i0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - MinX) / Cell)), i1 = Mathf.Min(Wide - 1, Mathf.CeilToInt((Mathf.Max(a.x, Mathf.Max(b.x, c.x)) - MinX) / Cell));
                int j0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.z, Mathf.Min(b.z, c.z)) - MinZ) / Cell)), j1 = Mathf.Min(Deep - 1, Mathf.CeilToInt((Mathf.Max(a.z, Mathf.Max(b.z, c.z)) - MinZ) / Cell));
                for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
                {
                    float x = MinX + i * Cell, z = MinZ + j * Cell;
                    float w0 = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / area, w1 = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / area, w2 = 1 - w0 - w1;
                    // A little beyond the edge too, so that a seam between two roof panes is not a slit of snow.
                    if (w0 < -.08f || w1 < -.08f || w2 < -.08f) continue;
                    float y = w0 * a.y + w1 * b.y + w2 * c.y; int cell = j * Wide + i; if (y > plan[cell]) plan[cell] = y;
                }
            }
            top = plan; ready = true;
            Debug.Log("[Starlight Cabaret] Snowfall: " + Count + " flakes; the plan of roofs was drawn from " + triangles + " triangles and " + slabs + " roof slabs in " + (Time.realtimeSinceStartup - began).ToString("F1") + " s");
            for (var pause = new WaitForSeconds(1); this; )
            {
                for (int k = late.Count - 1; k >= 0; k--)
                {
                    var (roof, stands) = late[k]; if (!roof) { late.RemoveAt(k); continue; }
                    if (!stands()) continue;
                    late.RemoveAt(k); var points = roof.vertices; var faces = roof.triangles;
                    for (int f = 0; f + 2 < faces.Length; f += 3) Cover(points[faces[f]], points[faces[f + 1]], points[faces[f + 2]]);
                    Debug.Log("[Starlight Cabaret] Snowfall: " + roof.name + " laid on the plan of roofs, " + faces.Length / 3 + " triangles");
                }
                yield return pause;
            }
        }
        float Top(float x, float z)
        {
            if (top == null) return Open;
            int i = Mathf.RoundToInt((x - MinX) / Cell), j = Mathf.RoundToInt((z - MinZ) / Cell);
            return i < 0 || j < 0 || i >= Wide || j >= Deep ? Open : top[j * Wide + i];
        }

        // (2.36) Round one guest it may stand still for a while (Passives.cs): what falls there as it begins stays in the air, what
        // comes later goes by. Not a look at it otherwise.
        static Vector3 stillAt; static float stillRound, still; static bool stillOn; bool[] stands; bool standing;
        internal static int Standing { get; private set; }
        internal static void Still(Vector3 world, float round, float much, bool on) { if (much > 0 && on) stillAt = world; stillRound = round; still = much; stillOn = on; }

        void LateUpdate()
        {
            if (mesh == null || !flakeRenderer) return;
            var cam = Camera.main; bool show = ready && Grounds.HasSky(cam);
            if (flakeRenderer.enabled != show) flakeRenderer.enabled = show;
            if (!show) { Falling = 0; return; }
            float t = Time.time, dt = Time.deltaTime;
            var wind = Grounds.Wind;
            var eye = transform.InverseTransformPoint(cam.transform.position);
            Vector3 right = transform.InverseTransformDirection(cam.transform.right), up = transform.InverseTransformDirection(cam.transform.up), forward = transform.InverseTransformDirection(cam.transform.forward);
            float rows = cam.targetTexture ? cam.targetTexture.height : cam.pixelHeight;
            float least = Mathf.Clamp(LeastRows * .5f * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) / Mathf.Max(60f, rows * .5f), .0012f, .014f);
            if (!told) { told = true; Debug.Log("[Starlight Cabaret] Snowfall: the picture has " + rows + " rows, view " + cam.fieldOfView.ToString("F0") + " degrees; least flake " + (least * 2000).ToString("F1") + " mm across a metre away"); }
            int falling = 0, kept = 0; bool stops = still > 0; Vector3 stopAt = default; float stopRound = stillRound * stillRound;
            if (stops) { stopAt = transform.InverseTransformPoint(stillAt); stands ??= new bool[Count]; }
            if (!stops && standing) Array.Clear(stands, 0, Count);
            bool begins = stops && !standing; standing = stops; float before = t - dt;
            // Only the person through the frame has a roof here. Leave the
            // approach snowy so flakes are still visible through the exit.
            bool library = Places.UnderLibraryRoof || Places.InWater || Places.Filmed || Places.InGarden || Places.OnDial || (eye.z < MoonDoor.Local.z && eye.z > MoonDoor.Local.z - 1.5f
                && Mathf.Abs(eye.x - MoonDoor.Local.x) < MoonDoor.EntranceHalfWidth && eye.y < MoonDoor.Local.y + MoonDoor.Height);
            for (int i = 0; i < Count; i++)
            {
                ref var f = ref flakes[i]; var depth = Depths[f.Depth]; var half = depth.Half; var corner = eye - half; int v = i * 4;
                // Keep the integrated position small even after hours in the same room.
                // Sway is a displacement from that position, never part of the next step.
                var velocity = wind.Local * f.Wind - Vector3.up * f.Fall;
                var sway = new Vector3(f.Sway * Mathf.Sin(t * f.Rate + f.Seed), 0,
                    f.Sway * Mathf.Cos(t * f.Rate * .83f + f.Seed * 1.7f));
                var p = f.Home + velocity * dt + sway;
                if (stops)
                {
                    if (begins) stands[i] = f.Depth < 2 && (p - stopAt).sqrMagnitude < stopRound;
                    if (stands[i])
                    {
                        var was = f.Home + new Vector3(f.Sway * Mathf.Sin(before * f.Rate + f.Seed), 0, f.Sway * Mathf.Cos(before * f.Rate * .83f + f.Seed * 1.7f));
                        p = Vector3.Lerp(p, was, still); kept++;
                    }
                }
                p.x = corner.x + Mathf.Repeat(p.x - corner.x, half.x * 2); p.y = corner.y + Mathf.Repeat(p.y - corner.y, half.y * 2); p.z = corner.z + Mathf.Repeat(p.z - corner.z, half.z * 2);
                f.Home = p - sway;
                var away = p - eye; float ahead = Vector3.Dot(away, forward);
                if (ahead < .25f || (library && p.z >= MoonDoor.Local.z) || p.y < Top(p.x, p.z) + .03f) { at[v] = at[v + 1] = at[v + 2] = at[v + 3] = Vector3.zero; continue; }
                // Each depth thins toward the eye (the nearer depth takes over there; nothing lands on the lens) and
                // toward its own far side, above as well as around, so that no wall or lid of snow shows.
                float far = away.magnitude, tall = away.y * half.x / half.y, round = Mathf.Sqrt(away.x * away.x + away.z * away.z + tall * tall);
                float alpha = Mathf.Clamp01((far - depth.From) / depth.Rise) * Mathf.Clamp01((half.x - round) / (half.x * .3f)) * depth.Alpha;
                if (alpha < .02f) { at[v] = at[v + 1] = at[v + 2] = at[v + 3] = Vector3.zero; continue; }
                float size = Mathf.Max(f.Size, far * least * (.8f + f.Wind * .35f)); Vector3 r = right * size, u = up * size;
                // Stretch only along projected travel. Flakes remain round in a lull
                // or when coming straight at the lens, independent of frame rate.
                if (wind.Gust > .15f)
                {
                    float x = Vector3.Dot(velocity, right), y = Vector3.Dot(velocity, up);
                    float stretch = (wind.Gust - .15f) * .24f;
                    var trail = (r * x + u * y) * stretch;
                    r += trail * x; u += trail * y;
                    alpha /= 1 + .5f * stretch * (x * x + y * y);
                }
                at[v] = p - r - u; at[v + 1] = p + r - u; at[v + 2] = p + r + u; at[v + 3] = p - r + u;
                Color32 c = new Color(.90f, .94f, 1f, alpha); tint[v] = tint[v + 1] = tint[v + 2] = tint[v + 3] = c; falling++;
            }
            Falling = falling; Standing = kept;
            mesh.vertices = at; mesh.colors32 = tint;
        }
    }
}
