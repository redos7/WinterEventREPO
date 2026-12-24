using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The splat a thrown snowball leaves on what it struck: a wall, the floor, snow, ice, a thing standing about.
    // Laid by the server's word of the burst alone (Snowmen), so it lies at one place for everybody and never on a guess.
    // What the estate collides with is mostly plain boxes round what is drawn (a tree's trunk, a table, a chair), so a flat
    // patch on the struck collider would hang in the air there, and off every edge. The splat is fitted to what is drawn
    // instead: a small camera looks at the struck face for one frame and tells how far and which way it faces, point by
    // point; the patch is a mesh over the part of it that hangs together, thinning out where that ends. Glass and other
    // see-through things are not in that picture, so nothing is left hanging on a pane. It goes along with what it lies on.
    // Lit as the estate's snow is, by a shader of its own (Authoring/SnowSplatShader): the moon, the lamps, the shadows.
    // Everything is made at the first splat, nothing while the hall is built. No more than `Most` lie at once.
    // (Last in the frame: what it lies on has been moved by then.)
    [DefaultExecutionOrder(30000)]
    internal sealed class SnowSplats : MonoBehaviour
    {
        internal const int Most = 16, Waiting = 10;
        const int Grid = 24, Points = Grid * Grid, Paper = 96;
        const float Front = .22f, Back = .20f, Near = .01f, Life = 4.6f, Whole = 2.2f, Seen = 45;

        sealed class Splat
        {
            internal GameObject Go; internal Mesh Mesh; internal MeshRenderer Drawn; internal Material Paint;
            internal Transform On; internal Vector3 At, Was; internal Quaternion Turn; internal float Born, Until; internal bool Live; internal Color Fresh;
        }
        sealed class Ask
        {
            internal Transform On; internal Vector3 At; internal Quaternion Turn; internal float Size, Half, Long, Told, Raise, Thick; internal int Mask, Frame; internal bool Thing, Taken, Ice, Indoors; internal float Level;
        }

        /// For the checks: how many lie, how many were laid, how many of the last one's points hold, and why one was not laid.
        internal int Live { get { int n = 0; foreach (var s in pool) if (s.Live) n++; return n; } }
        internal static int Laid { get; private set; }
        internal static string Last { get; private set; } = "";
        internal static Vector3 LastAt { get; private set; }
        internal static Vector3 LastFace { get; private set; }
        /// The main thread's milliseconds spent on them so far: finding the face, looking at it, fitting the patch.
        internal static double Finding, Looking, Fitting;
        static double Took(long since) => (System.Diagnostics.Stopwatch.GetTimestamp() - since) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

        readonly List<Splat> pool = new List<Splat>(); readonly List<Ask> asked = new List<Ask>(); readonly List<Renderer> balls = new List<Renderer>();
        Material snow, powder, paint; MaterialPropertyBlock bounce; Func<Vector3, bool> icy; int ground;
        Task<float[]> drawing; float[] cover; Texture2D paper; Shader depths; Camera lens; RenderTexture seen; Texture2D copy; bool failed;
        readonly bool[] good = new bool[Points], held = new bool[Points]; readonly float[] far = new float[Points]; readonly Vector3[] facing = new Vector3[Points];
        readonly int[] index = new int[Points]; readonly Queue<int> next = new Queue<int>();
        readonly List<Vector3> vertices = new List<Vector3>(Points), normals = new List<Vector3>(Points); readonly List<Vector2> uvs = new List<Vector2>(Points);
        readonly List<Color32> colours = new List<Color32>(Points); readonly List<int> triangles = new List<int>(Points * 6);

        internal static SnowSplats Make(Transform parent, Material snow, Material powder, MaterialPropertyBlock bounce, int ground, Func<Vector3, bool> icy)
        {
            var go = new GameObject("Snow splats"); go.transform.SetParent(parent, false);
            var s = go.AddComponent<SnowSplats>(); s.snow = snow; s.powder = powder; s.bounce = bounce; s.ground = ground; s.icy = icy;
            s.drawing = HallWork.Run(HallWork.Drawn, Drawing); return s;
        }

        // ---- what it looks like
        static float Hash(ref uint s) { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s & 0xFFFFFF) / 16777216f; }
        static float Smooth(float t) { t = t < 0 ? 0 : t > 1 ? 1 : t; return t * t * (3 - 2 * t); }
        // Packed snow burst flat: clumps run together into a ragged blot, reaching a little further on the way the ball went
        // (to the right in the picture), and flecks thrown off round it. Made on a worker: how much snow lies at each point.
        static float[] Drawing()
        {
            uint s = 29017; var c = new float[Paper * Paper]; var clumps = new List<(float x, float y, float r)> { (0, 0, .30f) }; var flecks = new List<(float x, float y, float r)>();
            for (int i = 0; i < 30; i++)
            {
                float a = (i + (Hash(ref s) - .5f) * 1.6f) / 30 * 18.85f, off = Hash(ref s), r = (.18f + .36f * off) * (1 + .2f * (float)Math.Cos(a));
                clumps.Add(((float)Math.Cos(a) * r, (float)Math.Sin(a) * r, (.18f - .12f * off) * (.7f + .6f * Hash(ref s))));
            }
            for (int i = 0; i < 34; i++)
            {
                float a = Hash(ref s) * 6.2832f, r = Math.Min(.93f, (.5f + .42f * Hash(ref s) * (float)Math.Pow(Hash(ref s), .3)) * (1 + .12f * (float)Math.Cos(a)));
                flecks.Add(((float)Math.Cos(a) * r, (float)Math.Sin(a) * r, .012f + .035f * Hash(ref s) * Hash(ref s)));
            }
            var grain = new float[625]; for (int i = 0; i < grain.Length; i++) grain[i] = Hash(ref s);
            float At(int i, int j) => grain[j * 31 % 25 * 25 + i * 17 % 25];
            float Grain(float x, float y, float k)
            {
                float gx = (x + 1) * k, gy = (y + 1) * k; int i = (int)gx, j = (int)gy; float fx = gx - i, fy = gy - j;
                return (At(i, j) * (1 - fx) + At(i + 1, j) * fx) * (1 - fy) + (At(i, j + 1) * (1 - fx) + At(i + 1, j + 1) * fx) * fy;
            }
            for (int j = 0; j < Paper; j++) for (int i = 0; i < Paper; i++)
            {
                float x = (i + .5f) / Paper * 2 - 1, y = (j + .5f) / Paper * 2 - 1, wx = x + (Grain(x, y, 5) - .5f) * .13f, wy = y + (Grain(y, x, 5) - .5f) * .13f, f = 0;
                foreach (var b in clumps) { float d = ((wx - b.x) * (wx - b.x) + (wy - b.y) * (wy - b.y)) / (b.r * b.r * 2.2f); if (d < 1) f += (1 - d) * (1 - d); }
                float snow = f <= 0 ? 0 : Smooth((f + (Grain(x, y, 9) - .5f) * .34f + (Grain(y, x, 12) - .5f) * .22f - .20f) / .38f);
                foreach (var b in flecks) snow = Math.Max(snow, .85f * Smooth((b.r - (float)Math.Sqrt((x - b.x) * (x - b.x) + (y - b.y) * (y - b.y))) / .022f + .35f));
                c[j * Paper + i] = snow * (.70f + .30f * Grain(x, y, 14)) * Smooth((1 - (float)Math.Sqrt(x * x + y * y)) / .06f);
            }
            return c;
        }
        float Cover(float u, float v) => cover[Mathf.Clamp((int)(v * Paper), 0, Paper - 1) * Paper + Mathf.Clamp((int)(u * Paper), 0, Paper - 1)];

        bool Ready()
        {
            if (failed) return false; if (lens) return true; if (!drawing.IsCompleted) return false;
            var took = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                cover = drawing.Result;
                depths = Shader.Find("Hidden/Internal-DepthNormalsTexture"); if (!depths || !depths.isSupported) throw new InvalidOperationException("no depth and normals shader");
                paper = new Texture2D(Paper, Paper, TextureFormat.RGBA32, true) { name = "Snow splat", wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[cover.Length]; for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(cover[i] * 1.12f)));
                paper.SetPixels32(px); paper.Apply(true, true); Paint();
                seen = new RenderTexture(Grid, Grid, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear) { name = "Snow splat face", antiAliasing = 1, filterMode = FilterMode.Point };
                lens = new GameObject("Snow splat lens").AddComponent<Camera>(); lens.enabled = false; lens.transform.SetParent(transform, false);
                lens.orthographic = true; lens.nearClipPlane = Near; lens.farClipPlane = Front + Back; lens.clearFlags = CameraClearFlags.SolidColor; lens.backgroundColor = new Color(.5f, .5f, 1, 1);
                lens.renderingPath = RenderingPath.Forward; lens.allowHDR = lens.allowMSAA = lens.useOcclusionCulling = false; lens.depthTextureMode = DepthTextureMode.None; lens.targetTexture = seen;
                Debug.Log("[Starlight Cabaret] Snow: splats " + (look ? "as the estate's snow" : "plain") + ", made at the first in " + took.ElapsedMilliseconds + " ms");
                return true;
            }
            catch (Exception e) { failed = true; Debug.LogWarning("[Starlight Cabaret] Snow: no splats (" + e.GetType().Name + " " + e.Message + ")"); return false; }
        }

        static Shader look; static bool looked;
        /// The lit decal itself, read at the first need (Passives.cs lays bare earth with it).
        internal static Shader Decal { get { Read(); return look; } }
        // The shader of its own (Windows/D3D11 only); without it, as the dusting under a lump that fell to pieces is drawn.
        static void Read()
        {
            if (!looked)
            {
                looked = true; AssetBundle bundle = null;
                try
                {
                    using var stream = typeof(SnowSplats).Assembly.GetManifestResourceStream("CabaretShaders.snowsplat");
                    if (stream != null) { using var copy = new System.IO.MemoryStream(); stream.CopyTo(copy); bundle = AssetBundle.LoadFromMemory(copy.ToArray()); var found = bundle ? bundle.LoadAsset<Shader>("Assets/SnowSplat.shader") : null; if (found && found.isSupported) look = found; }
                }
                catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Snow splat shader: " + e.GetType().Name + " " + e.Message); }
                finally { if (bundle) bundle.Unload(false); }
            }
        }
        void Paint()
        {
            Read();
            // (Each splat has a copy of its own to thin out: set on a renderer's block, colour and fade did not reach the shader.)
            paint = look ? new Material(look) { name = "Snow splat" } : new Material(powder) { name = "Snow splat (plain)" }; paint.mainTexture = paper;
            if (look && snow.HasProperty("_EmissionColor") && snow.IsKeywordEnabled("_EMISSION")) paint.SetColor("_EmissionColor", snow.GetColor("_EmissionColor"));
            // The snow of the estate's ground as its shader draws it untrodden (1.28), and a little fresher than that.
            fresh = look ? (NightLevels.PackedSnow * (1.28f * 1.12f)).gamma : Color.white; fresh.a = 1;
            // (On level ground out of doors it is white: moonlit snow and frost there are drawn brighter than that, and it was a grey smudge on them.
            // In the hall the snow's own blue under the night's light through the glass made it blue paint: a plain, dimmer white there.)
        }
        Color fresh = Color.white; static readonly Color indoors = new Color(.80f, .77f, .72f);

        // ---- where it lies
        // The nearest face round where the ball burst: along the way it came, and all round it.
        static readonly Vector3[] Ways = Round();
        static Vector3[] Round()
        {
            var w = new List<Vector3>(); for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++) if (x != 0 || y != 0 || z != 0) w.Add(new Vector3(x, y, z).normalized);
            return w.ToArray();
        }
        static int things = -1;
        static int Things => things >= 0 ? things : things = LayerMask.GetMask("PhysGrabObject");
        // (Not the thrown ball itself, which is still about for a moment: it would take the splat away with it.)
        static readonly RaycastHit[] along = new RaycastHit[8];
        static bool Meets(Vector3 from, Vector3 way, float reach, int mask, float size, out RaycastHit hit)
        {
            hit = default; bool any = false; int n = Physics.RaycastNonAlloc(from, way, along, reach, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if ((!any || along[i].distance < hit.distance) && along[i].distance > .01f && !((Things & 1 << along[i].collider.gameObject.layer) != 0 && Snowmen.Ball(along[i].collider, size))) { hit = along[i]; any = true; }
            return any;
        }
        bool Struck(Vector3 at, float size, Vector3 v, out RaycastHit on)
        {
            on = default; float best = float.MaxValue, reach = size + .35f; int mask = ground | Things;
            foreach (var way in Ways) if (Meets(at, way, reach, mask, size, out var hit) && hit.distance < best) { best = hit.distance; on = hit; }
            // Thrown hard, the ball's middle can be a few centimetres into what it struck by the server's step, and from in
            // there that is not to be seen: looked for from a step back too, along the way the ball came.
            var came = v.normalized; float back = size + .15f;
            if (came != Vector3.zero && Meets(at - came * back, came, back + reach, mask, size, out var met) && Mathf.Abs(met.distance - back) < best) { best = Mathf.Abs(met.distance - back); on = met; }
            return best < float.MaxValue;
        }

        /// A ball of `size` (its radius) the server says burst at `at` against something, going `v`.
        internal void Lay(Vector3 at, float size, Vector3 v)
        {
            if (failed) return;
            var eye = Camera.main; if (eye && (eye.transform.position - at).sqrMagnitude > Seen * Seen) { Last = "too far off to be seen"; return; }
            long since = System.Diagnostics.Stopwatch.GetTimestamp(); bool found = Struck(at, size, v, out var hit); Finding += Took(since);
            if (!found) { Last = "nothing struck"; return; }
            // The way the ball went along the face; straight on, some way of its own, the same for everybody (from the place).
            var face = hit.normal; var along = v - face * Vector3.Dot(v, face); float glance = Mathf.Clamp01(along.magnitude / (v.magnitude + .5f));
            var right = along.sqrMagnitude > .01f ? along.normalized : Vector3.Cross(face, Mathf.Abs(face.y) > .7f ? Vector3.forward : Vector3.up).normalized;
            uint own = (uint)Mathf.RoundToInt(at.x * 100) * 73856093u ^ (uint)Mathf.RoundToInt(at.y * 100) * 19349663u ^ (uint)Mathf.RoundToInt(at.z * 100) * 83492791u; if (own == 0) own = 1; Hash(ref own); Hash(ref own);
            right = Quaternion.AngleAxis((Hash(ref own) - .5f) * 360 * (1 - Smooth(glance * 1.6f)), face) * right;
            var turn = Quaternion.LookRotation(-face, Vector3.Cross(-face, right));
            var root = hit.collider.transform; bool thing = (Things & 1 << hit.collider.gameObject.layer) != 0;
            // A thing is looked at alone; anything else without the things and the people about it.
            int mask = ~0; foreach (var name in new[] { "PhysGrabObject", "Player", "PlayerOnlyCollision", "PlayerVisuals", "Enemy", "UI" }) { int l = LayerMask.NameToLayer(name); if (l >= 0) mask &= ~(1 << l); }
            if (thing) { var body = hit.collider.attachedRigidbody; if (body) root = body.transform; mask = 0; foreach (var r in root.GetComponentsInChildren<Renderer>()) mask |= 1 << r.gameObject.layer; }
            if (asked.Count >= Waiting) asked.RemoveAt(0); bool ice = !thing && face.y > .7f && icy != null && icy(hit.point);
            var back = Quaternion.Inverse(root.rotation); float half = Mathf.Clamp(size * 2.3f + .06f, .24f, .55f) * (.93f + .14f * Hash(ref own));
            Last = "waiting to be looked at"; asked.Add(new Ask
            {
                On = root, At = back * (hit.point - root.position), Turn = back * turn, Size = size, Half = half, Long = 1 + .3f * glance, Told = Time.unscaledTime, Mask = mask, Thing = thing,
                // (The pond's ice is drawn 3 cm over the ground it lies on, and where it is see-through only that ground is seen: Grounds.Pond.)
                Ice = ice, Indoors = HallLightScenes.InHall(transform.InverseTransformPoint(hit.point)), Level = thing ? 0 : Smooth((face.y - .6f) / .3f), Raise = ice ? .036f : 0, Thick = Mathf.Min(.016f, size * .12f),
                // (Among things the ball itself is still drawn this frame, put away by the next.)
                Frame = Time.frameCount + (thing ? 2 : 0),
            });
        }

        void LateUpdate()
        {
            float now = Time.unscaledTime;
            foreach (var s in pool) if (s.Live) Carry(s, now);
            if (asked.Count == 0) return;
            // (Too late to show by now; but one long frame alone does not lose it: it has had its turns too.)
            asked.RemoveAll(a => { bool late = !a.Taken && now - a.Told > 1.5f && Time.frameCount > a.Frame + Waiting + 5, gone = !a.On || !a.On.gameObject.activeInHierarchy; if (late || gone) Last = late ? "not looked at in time" : "what it struck is gone"; return late || gone; });
            if (!Ready()) return;
            // One a frame, however many burst at once.
            foreach (var a in asked) if (!a.Taken && Time.frameCount >= a.Frame) { a.Taken = true; Look(a); break; }
        }

        void Look(Ask a)
        {
            var turn = a.On.rotation * a.Turn; var at = a.On.position + a.On.rotation * a.At;
            lens.transform.SetPositionAndRotation(at - turn * Vector3.forward * Front, turn); lens.orthographicSize = a.Half; lens.aspect = a.Long; lens.cullingMask = a.Mask;
            long since = System.Diagnostics.Stopwatch.GetTimestamp(); Snowmen.Balls(at, a.Size, balls); foreach (var r in balls) r.forceRenderingOff = true;
            try { lens.RenderWithShader(depths, "RenderType"); } finally { foreach (var r in balls) if (r) r.forceRenderingOff = false; } Looking += Took(since);
            if (SystemInfo.supportsAsyncGPUReadback)
            {
                AsyncGPUReadback.Request(seen, 0, TextureFormat.RGBA32, r =>
                {
                    if (!this || !asked.Remove(a) || !a.On) return;
                    if (r.hasError) { Last = "the face could not be read"; return; }
                    var data = r.GetData<Color32>(); long from = System.Diagnostics.Stopwatch.GetTimestamp(); Fit(a, i => data[i]); Fitting += Took(from);
                });
                return;
            }
            var old = RenderTexture.active; RenderTexture.active = seen; if (!copy) copy = new Texture2D(Grid, Grid, TextureFormat.RGBA32, false, true);
            copy.ReadPixels(new Rect(0, 0, Grid, Grid), 0, 0, false); RenderTexture.active = old; var px = copy.GetPixels32(); asked.Remove(a); Fit(a, i => px[i]);
        }

        // The patch over what was seen, in the frame of the look: x along the way the ball went, y up, z into the face.
        void Fit(Ask a, Func<int, Color32> pixel)
        {
            float w = a.Half * a.Long, h = a.Half, stepX = 2 * w / Grid, stepY = 2 * h / Grid; int from = -1; float nearest = .16f;
            for (int i = 0; i < Points; i++)
            {
                var p = pixel(i); float x = (i % Grid + .5f) / Grid * 2 - 1, y = (i / Grid + .5f) / Grid * 2 - 1;
                far[i] = (p.b / 255f + p.a / 255f / 255f) * (Front + Back) - Front;
                // (UnityCG DecodeViewNormalStereo.)
                float nx = p.r / 255f * 3.5554f - 1.7777f, ny = p.g / 255f * 3.5554f - 1.7777f, g = 2 / (nx * nx + ny * ny + 1);
                facing[i] = new Vector3(g * nx, g * ny, 1 - g); held[i] = false;
                good[i] = far[i] < Back - .004f && g - 1 > .4f && x * x + y * y < 1.15f;
                if (!good[i]) continue; float off = Mathf.Sqrt(x * x + y * y) * .5f + Mathf.Abs(far[i]); if (off < nearest) { nearest = off; from = i; }
            }
            if (from < 0) { Last = "nothing drawn where it struck " + a.On.name; return; }
            // (The pond's frosted rim and the drifts on it are solid, and are in the picture: only its clear ice is drawn later.)
            if (far[from] < -.02f) a.Ice = false;
            // What hangs together with the middle: no further over a step or an edge.
            int count = 1, inside = 0; next.Clear(); next.Enqueue(from); held[from] = true; float step = Mathf.Max(stepX, stepY) * 1.6f;
            while (next.Count > 0)
            {
                int i = next.Dequeue(), x = i % Grid, y = i / Grid;
                if (x > 0) Join(i - 1); if (x < Grid - 1) Join(i + 1); if (y > 0) Join(i - Grid); if (y < Grid - 1) Join(i + Grid);
                void Join(int j) { if (!good[j] || held[j] || Mathf.Abs(far[j] - far[i]) > step) return; held[j] = true; count++; next.Enqueue(j); }
            }
            if (count < Points / 14) { Last = "too little of " + a.On.name + " to lie on (" + count + " points)"; return; }
            vertices.Clear(); normals.Clear(); uvs.Clear(); colours.Clear(); triangles.Clear();
            for (int i = 0; i < Points; i++)
            {
                index[i] = -1; if (!held[i]) continue; int cx = i % Grid, cy = i / Grid; float u = (cx + .5f) / Grid, v = (cy + .5f) / Grid;
                bool whole = Kept(cx - 1, cy) && Kept(cx + 1, cy) && Kept(cx, cy - 1) && Kept(cx, cy + 1); if (whole) inside++;
                const float d = 1.5f / Grid; float snow = Cover(u, v); var n = facing[i];
                var bump = new Vector3(Cover(u - d, v) - Cover(u + d, v), Cover(u, v - d) - Cover(u, v + d), 0) * (a.Thick / (2 * d * 2 * h)) * 2.2f;
                index[i] = vertices.Count; vertices.Add(new Vector3((u * 2 - 1) * w, (v * 2 - 1) * h, far[i]) + n * (Mathf.Max(.004f, a.Raise + far[i]) + a.Thick * snow * (whole ? 1 : 0)));
                normals.Add((n + bump).normalized); uvs.Add(new Vector2(u, v)); colours.Add(new Color32(255, 255, 255, (byte)(whole ? 255 : 0)));
            }
            bool Kept(int x, int y) { if (x < 0 || y < 0 || x >= Grid || y >= Grid) return true; float fx = (x + .5f) / Grid * 2 - 1, fy = (y + .5f) / Grid * 2 - 1; return held[y * Grid + x] || fx * fx + fy * fy >= 1.15f; }
            for (int y = 0; y < Grid - 1; y++) for (int x = 0; x < Grid - 1; x++)
            {
                int i = y * Grid + x, p = index[i], q = index[i + 1], r = index[i + Grid], s = index[i + Grid + 1];
                if (p >= 0 && r >= 0 && q >= 0) { triangles.Add(p); triangles.Add(r); triangles.Add(q); }
                if (q >= 0 && r >= 0 && s >= 0) { triangles.Add(q); triangles.Add(r); triangles.Add(s); }
            }
            Show(a, count, inside);
        }

        void Show(Ask a, int count, int inside)
        {
            Splat s = null; foreach (var one in pool) if (!one.Live) { s = one; break; }
            if (s == null && pool.Count < Most)
            {
                s = new Splat { Go = new GameObject("Snow splat"), Mesh = new Mesh { name = "Snow splat" } }; s.Go.transform.SetParent(transform, false); s.Mesh.MarkDynamic();
                s.Go.AddComponent<MeshFilter>().sharedMesh = s.Mesh; s.Drawn = s.Go.AddComponent<MeshRenderer>(); s.Drawn.sharedMaterial = s.Paint = new Material(paint);
                s.Drawn.shadowCastingMode = ShadowCastingMode.Off; s.Drawn.receiveShadows = true; s.Drawn.reflectionProbeUsage = ReflectionProbeUsage.Off;
                // (Lit as the estate's own snow is: by its night bounce, not the game's probes.)
                if (bounce != null && !bounce.isEmpty) { s.Drawn.lightProbeUsage = LightProbeUsage.CustomProvided; s.Drawn.SetPropertyBlock(bounce); }
                pool.Add(s);
            }
            if (s == null) { foreach (var one in pool) if (s == null || one.Born < s.Born) s = one; }
            // Among what is solid, where the shadows are; on the pond after its see-through ice, or that is drawn over it.
            s.Fresh = a.Indoors ? indoors : Color.Lerp(fresh, Color.white, a.Level); s.Fresh.a = 1; s.Paint.renderQueue = look && !a.Ice ? 2490 : 3001; s.Mesh.Clear(); s.Mesh.SetVertices(vertices); s.Mesh.SetNormals(normals); s.Mesh.SetUVs(0, uvs); s.Mesh.SetColors(colours); s.Mesh.SetTriangles(triangles, 0); s.Mesh.RecalculateBounds();
            float now = Time.unscaledTime; s.On = a.On; s.At = a.At; s.Turn = a.Turn; s.Was = a.On.position; s.Born = now; s.Until = now + Life; s.Live = true; s.Go.SetActive(true); Laid++; Carry(s, now);
            LastAt = s.Go.transform.position; LastFace = -s.Go.transform.forward;
            Last = "on " + a.On.name + (a.Thing ? " (a thing)" : "") + ", facing " + LastFace.ToString("F2") + ", " + count + " points of " + Points + " hold, " + inside + " whole, " + (2 * a.Half).ToString("F2") + " m, " + (now - a.Told).ToString("F2") + " s after the word";
        }

        void Carry(Splat s, float now)
        {
            // What it lies on is gone, or was put elsewhere at once (a lump back in stock): so is the splat.
            if (now >= s.Until || !s.On || !s.On.gameObject.activeInHierarchy || (s.On.position - s.Was).sqrMagnitude > 1.5f * 1.5f) { s.Live = false; s.On = null; s.Go.SetActive(false); return; }
            s.Was = s.On.position; s.Go.transform.SetPositionAndRotation(s.On.position + s.On.rotation * s.At, s.On.rotation * s.Turn);
            float age = now - s.Born; var c = s.Fresh; c.a = Smooth(age / .09f) * (1 - Smooth((age - Whole) / (Life - Whole))); s.Paint.color = c;
        }

        void OnDestroy()
        {
            foreach (var s in pool) { if (s.Mesh) Destroy(s.Mesh); if (s.Paint) Destroy(s.Paint); } pool.Clear(); asked.Clear();
            if (lens) lens.targetTexture = null; if (seen) { seen.Release(); Destroy(seen); } if (paper) Destroy(paper); if (paint) Destroy(paint); if (copy) Destroy(copy);
        }
    }
}
