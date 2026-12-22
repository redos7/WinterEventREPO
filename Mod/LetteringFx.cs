using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The lettering, alive (2.25 signs pass 2). Three shaders of our own (Authoring/LetteringShaders, built with the game's Unity for
    // Windows/D3D11): every board of a batch in one draw (the estate's materials as a palette, their textures in one atlas), the light
    // round it (halos, cones, the marquee's bloom) in one more, and TextMeshPro's distance-field lettering with one effect per
    // treatment. All of it moves by one clock taken from the server's timestamp, so every player sees the same moment. Hanging signs
    // swing on their chains in the wind and when a snowball or a thrown thing hits them; their snow slides off and builds again.
    // Without the shaders (another platform or renderer) the boards stay as pass 1 made them: still, one material per paint.
    internal static class LetteringFx
    {
        // ---- the shaders ------------------------------------------------------------------------------------------------------
        static bool attempted; static Shader text, board, glow;
        internal static bool Available { get { Load(); return text && text.isSupported && board && board.isSupported && glow && glow.isSupported; } }
        internal static Shader TextShader { get { Load(); return text; } }
        internal static string Problem { get; private set; }
        static void Load()
        {
            if (attempted) return; attempted = true;
            if (Environment.GetCommandLineArgs().Contains("--red-lettering-still")) { Problem = "switched off"; return; }
            if (Application.platform != RuntimePlatform.WindowsPlayer || GraphicsSettings.currentRenderPipeline || SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11) { Problem = "not Windows/D3D11"; return; }
            AssetBundle bundle = null;
            try
            {
                using var stream = typeof(LetteringFx).Assembly.GetManifestResourceStream("CabaretShaders.lettering");
                if (stream == null) { Problem = "bundle not embedded"; return; }
                using var copy = new MemoryStream(); stream.CopyTo(copy);
                bundle = AssetBundle.LoadFromMemory(copy.ToArray());
                if (!bundle) { Problem = "bundle unreadable"; return; }
                text = bundle.LoadAsset<Shader>("Assets/LetteringText.shader");
                board = bundle.LoadAsset<Shader>("Assets/LetteringBoard.shader");
                glow = bundle.LoadAsset<Shader>("Assets/LetteringGlow.shader");
                Debug.Log("[Starlight Cabaret] Lettering shaders: text " + (text && text.isSupported) + ", board " + (board && board.isSupported) + ", glow " + (glow && glow.isSupported));
            }
            catch (Exception e) { Problem = e.Message; Debug.LogWarning("[Starlight Cabaret] Lettering shaders: " + e.Message); }
            finally { if (bundle) bundle.Unload(false); }
            if (text || board || glow) Clock.Ensure();
        }

        // ---- the palette: every paint a board is made of, one material for all ----------------------------------------------------
        const int MaxPaints = 32, Cells = 16, Cell = 256;
        static readonly List<string> paintNames = new List<string>();
        static readonly Vector4[] paintColour = new Vector4[MaxPaints], paintPbr = new Vector4[MaxPaints], paintEmit = new Vector4[MaxPaints], paintTile = new Vector4[MaxPaints];
        static readonly List<Texture> cellTextures = new List<Texture>();
        static Material boardMaterial, glowMaterial; static RenderTexture atlas; static bool atlasDirty;

        /// The palette index of a paint (its estate material, or a plain colour), made on first use.
        internal static int PaintIndex(string name, Material m)
        {
            int i = paintNames.IndexOf(name); if (i >= 0) return i;
            if (paintNames.Count >= MaxPaints) return 0;
            i = paintNames.Count; paintNames.Add(name);
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            Color Lin(Color c) => linear ? c.linear : c;
            var colour = m && m.HasProperty("_Color") ? m.color : Color.white;
            float smooth = m && m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : .3f, metal = m && m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0;
            float cell = -1; var tex = m && m.HasProperty("_MainTex") ? m.mainTexture : null; var tile = Vector2.one;
            if (tex && tex.dimension == TextureDimension.Tex2D)
            {
                int k = cellTextures.IndexOf(tex);
                if (k < 0 && cellTextures.Count < Cells) { cellTextures.Add(tex); k = cellTextures.Count - 1; atlasDirty = true; }
                if (k >= 0) { cell = k; tile = m.mainTextureScale; }
            }
            Color emit = Color.black; float emitStrength = 0;
            if (m && m.IsKeywordEnabled("_EMISSION") && m.HasProperty("_EmissionColor")) { emit = m.GetColor("_EmissionColor"); emitStrength = 1; }
            paintColour[i] = (Vector4)Lin(colour); paintPbr[i] = new Vector4(smooth, metal, cell, emitStrength); paintEmit[i] = (Vector4)Lin(emit); paintTile[i] = new Vector4(tile.x, tile.y, 0, 0);
            if (boardMaterial) Push(boardMaterial);
            return i;
        }
        static void Push(Material m)
        {
            m.SetVectorArray("_PaintColor", paintColour); m.SetVectorArray("_PaintPbr", paintPbr); m.SetVectorArray("_PaintEmit", paintEmit); m.SetVectorArray("_PaintTile", paintTile);
            if (atlasDirty || !atlas) BuildAtlas();
            if (atlas) m.SetTexture("_Atlas", atlas);
        }
        // The estate's textures, each in a 256² cell of one 1024² atlas (on the GPU: the textures need not be readable).
        static void BuildAtlas()
        {
            atlasDirty = false;
            try
            {
                if (!atlas) { atlas = new RenderTexture(Cell * 4, Cell * 4, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Lettering estate atlas", useMipMap = true, autoGenerateMips = false, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 }; atlas.Create(); }
                var cell = RenderTexture.GetTemporary(Cell, Cell, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                for (int k = 0; k < cellTextures.Count; k++)
                {
                    if (!cellTextures[k]) continue;
                    Graphics.Blit(cellTextures[k], cell);
                    Graphics.CopyTexture(cell, 0, 0, 0, 0, Cell, Cell, atlas, 0, 0, (k % 4) * Cell, (k / 4) * Cell);
                }
                RenderTexture.ReleaseTemporary(cell);
                atlas.GenerateMips();
            }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Lettering atlas: " + e.Message); }
        }
        internal static Material BoardMaterial
        {
            get
            {
                if (!Available) return null;
                if (!boardMaterial) { boardMaterial = new Material(board) { name = "Lettering boards" }; boardMaterial.enableInstancing = false; }
                Push(boardMaterial); return boardMaterial;
            }
        }
        internal static Material GlowMaterial { get { if (!Available) return null; if (!glowMaterial) glowMaterial = new Material(glow) { name = "Lettering glow" }; return glowMaterial; } }

        // ---- signs that move ------------------------------------------------------------------------------------------------------
        internal sealed class SignState
        {
            internal int Index; internal Vector3 Pivot, Axis, Normal, Centre; internal float Length, Width, Height; internal bool Hangs, Lamp, Snow;
            internal float Angle, Speed, LampAngle, LampSpeed, SnowLying = 1, Slide, Seed; internal Transform Space;
            internal float LastKick = -100;
        }
        static readonly List<SignState> signs = new List<SignState>();
        static readonly Vector4[] state = new Vector4[64], pivots = new Vector4[64], axes = new Vector4[64];
        internal static int SignCount => signs.Count;
        internal static int Kicks { get; private set; }
        internal static int Adopted { get; private set; }
        /// Text objects made elsewhere that the lettering restyles by name (see Adopt).
        internal static readonly Dictionary<string, Treatment> Adoptions = new Dictionary<string, Treatment> { ["Coach destination board"] = Treatment.Gilt };
        internal static int Slides { get; private set; }

        /// Register a sign whose parts move (it swings, has a lamp, or has snow): its index for the meshes' uv2.w (0: none left).
        /// Positions in `space` (the batch's root); `pivot` where its chains hang from, `axis` along the board.
        internal static int Register(Transform space, Vector3 pivot, Vector3 axis, Vector3 normal, Vector3 centre, float width, float height, bool hangs, bool lamp, bool snow, int seed)
        {
            signs.RemoveAll(s => !s.Space);
            var s = new SignState { Index = FreeIndex(), Space = space, Pivot = pivot, Axis = axis.normalized, Normal = normal.normalized, Centre = centre, Length = Mathf.Max(.2f, pivot.y - centre.y), Width = width, Height = height, Hangs = hangs, Lamp = lamp, Snow = snow, Seed = (seed % 1000) / 1000f };
            if (s.Index <= 0) return 0;
            signs.Add(s); Clock.Ensure(); return s.Index;
        }
        // A standalone TMP mesh has no TEXCOORD2. D3D supplies w=1, which the
        // lettering shader reads as a hanging sign index. Keep that slot still
        // so a swinging sign in the hall cannot move chalk across the quest wing.
        static int FreeIndex() { for (int i = 2; i < state.Length; i++) if (!signs.Any(s => s.Index == i)) return i; return 0; }

        /// Something struck near the signs (a snowball burst, a thrown thing stopping): signs it hit swing and shed their snow.
        internal static void Kick(Vector3 at, float size, Vector3 velocity)
        {
            foreach (var s in signs)
            {
                if (!s.Space) continue;
                var centre = s.Space.TransformPoint(s.Centre); var normal = s.Space.TransformDirection(s.Normal); var axis = s.Space.TransformDirection(s.Axis);
                var d = at - centre; float along = Vector3.Dot(d, axis), across = Vector3.Dot(d, normal), up = d.y;
                float reach = size + .25f;
                if (Mathf.Abs(along) > s.Width / 2 + reach || Mathf.Abs(across) > .35f + reach || up < -s.Height / 2 - reach || up > s.Height / 2 + .25f + reach) continue;
                float push = Mathf.Clamp(Vector3.Dot(velocity, normal), -12, 12) * Mathf.Clamp(size / .08f, .5f, 3f);
                if (s.Hangs) s.Speed += push * .055f / s.Length;
                s.LampSpeed += push * .07f;
                if (s.Snow && s.SnowLying > .4f && s.Slide <= 0 && (up > s.Height / 2 - .2f || velocity.magnitude > 6)) { s.Slide = .001f; Slides++; }
                s.LastKick = Time.unscaledTime; Kicks++;
            }
        }

        // ---- the clock and the physics, once a frame ----------------------------------------------------------------------------
        internal static float Now { get; private set; }
        sealed class Clock : MonoBehaviour
        {
            static Clock instance; double offset; bool synced; float propScan; Vector3[] propLast = new Vector3[0]; Vector3[] propVel = new Vector3[0];
            internal static void Ensure()
            {
                if (instance) return;
                var go = new GameObject("Starlight lettering clock"); DontDestroyOnLoad(go); go.hideFlags = HideFlags.HideAndDontSave; instance = go.AddComponent<Clock>();
                SnowBurst.Struck += (at, size, velocity) => { try { Kick(at, size, velocity); } catch (Exception) { } };
            }
            void Update()
            {
                // The server's clock, smoothed: a step of the network does not make the bulbs jump.
                double local = Time.unscaledTimeAsDouble;
                int ts = CabaretNetwork.Timestamp;
                if (ts != 0)
                {
                    double server = (uint)ts / 1000.0, want = server - local;
                    if (!synced || Math.Abs(want - offset) > 1.0) { offset = want; synced = true; } else offset += (want - offset) * Math.Min(1, Time.unscaledDeltaTime * .5);
                }
                double t = local + offset; Now = (float)(t % 3600.0);
                Shader.SetGlobalFloat("_RedLT", Now);
                float garland = 1, chase = 0, breathe = 0;
                try { garland = HallLightScenes.Level(HallLightScenes.Garland); chase = HallLightScenes.Level(HallLightScenes.Chase); breathe = HallLightScenes.Level(HallLightScenes.Breathe); } catch (Exception) { }
                Shader.SetGlobalVector("_RedMarquee", new Vector4(garland, chase, breathe, FestiveLights.Beat));
                Simulate(Mathf.Min(Time.deltaTime, .05f));
                if (Time.unscaledTime > propScan) { propScan = Time.unscaledTime + .1f; Props(); }
                if (Time.unscaledTime > adoptScan) { adoptScan = Time.unscaledTime + 3f; Adopt(); }
            }
            float adoptScan;
            // Lettering that other parts of the mod make with the game's plain face, by its object's name, put into a treatment here
            // so their files need no edit (the train's destination boards: gilt on the carriage's dark band).
            void Adopt()
            {
                foreach (var t in FindObjectsOfType<TextMeshPro>())
                {
                    if (!t || !Adoptions.TryGetValue(t.name, out var how) || t.GetComponent<FestiveLettering.LetteringHand>()) continue;
                    FestiveLettering.Restyle(t, how, FestiveLettering.Seed(t.name), colour: false); Adopted++;
                }
            }
            // A pendulum per hanging sign (its chains' length), driven by the wind (the same gusts for everyone) and by what hits it;
            // a lamp's own sway; snow that slides off in a second and lies again over a minute and a half. Far signs rest.
            void Simulate(float dt)
            {
                var cam = Camera.main; var eye = cam ? cam.transform.position : Vector3.zero;
                foreach (var s in signs)
                {
                    if (!s.Space || s.Index <= 0) continue;
                    var centre = s.Space.TransformPoint(s.Centre);
                    bool near = (centre - eye).sqrMagnitude < 55f * 55f;
                    float wind = .55f * Mathf.Sin(Now * .37f + s.Seed * 9f) + .3f * Mathf.Sin(Now * 1.13f + s.Seed * 17f) + .15f * Mathf.Sin(Now * 2.3f + s.Seed * 5f);
                    if (near)
                    {
                        // On exposed boards the gust pushes across the face. Keep a little
                        // local flutter so adjacent chains do not move in lockstep.
                        if (s.Snow)
                            wind = .3f * wind + .7f * Vector3.Dot(Grounds.Wind.World, s.Space.TransformDirection(s.Normal));
                        if (s.Hangs)
                        {
                            float w2 = 9.81f / s.Length;
                            float acc = -w2 * Mathf.Sin(s.Angle) - 1.1f * s.Speed + wind * .35f;
                            s.Speed += acc * dt; s.Angle = Mathf.Clamp(s.Angle + s.Speed * dt, -.6f, .6f);
                        }
                        if (s.Lamp)
                        {
                            float acc = -40f * s.LampAngle - 2.2f * s.LampSpeed + wind * 1.4f + (s.Hangs ? -s.Speed * 3f : 0);
                            s.LampSpeed += acc * dt; s.LampAngle = Mathf.Clamp(s.LampAngle + s.LampSpeed * dt, -.5f, .5f);
                        }
                    }
                    if (s.Slide > 0) { s.Slide += dt / 1.2f; if (s.Slide >= 1) { s.Slide = 0; s.SnowLying = 0; } }
                    else if (s.SnowLying < 1) s.SnowLying = Mathf.Min(1, s.SnowLying + dt / 90f);
                    state[s.Index] = new Vector4(s.Angle, s.SnowLying, s.Slide, s.LampAngle);
                    pivots[s.Index] = (Vector4)s.Space.TransformPoint(s.Pivot); pivots[s.Index].w = s.Hangs ? 1 : 0;
                    axes[s.Index] = (Vector4)s.Space.TransformDirection(s.Axis).normalized;
                }
                Shader.SetGlobalVectorArray("_RedSign", state); Shader.SetGlobalVectorArray("_RedSignPivot", pivots); Shader.SetGlobalVectorArray("_RedSignAxis", axes);
            }
            // A thrown thing that stops short near a sign has hit it (the world's props; the same test the stall uses).
            void Props()
            {
                if (signs.Count == 0) return;
                int n = NativeProps.Count; if (propLast.Length != n) { propLast = new Vector3[n]; propVel = new Vector3[n]; }
                for (int i = 0; i < n; i++)
                {
                    var root = NativeProps.RootOf(i); if (!root || !root.gameObject.activeInHierarchy) continue;
                    var p = root.position; var v = (p - propLast[i]) / .1f; if (propLast[i] == Vector3.zero) v = Vector3.zero;
                    if (propVel[i].magnitude > 3.5f && v.magnitude < propVel[i].magnitude * .45f && NativeProps.InHand != i) Kick(p, .15f, propVel[i]);
                    propLast[i] = p; propVel[i] = v;
                }
            }
        }

        // ---- lettering that does not change often, merged ---------------------------------------------------------------------
        /// A batch's lettering drawn as one mesh per face (its TextMeshPro objects stay, with their text, for whoever reads them;
        /// only their own renderers are off). Rebuilt when any of them changes; a text that needs a fallback face stays as it was.
        internal sealed class Merged : MonoBehaviour
        {
            readonly List<(TMP_Text text, int sign, string was)> items = new List<(TMP_Text, int, string)>();
            readonly Dictionary<Material, (GameObject go, Mesh mesh)> parts = new Dictionary<Material, (GameObject, Mesh)>();
            float check; bool dirty = true;
            internal int Draws => parts.Count;
            internal void Add(TMP_Text t, int sign) { items.Add((t, sign, null)); dirty = true; }
            /// A text's colour has changed (its words are watched here).
            internal void Touch() => dirty = true;
            void LateUpdate()
            {
                if (!dirty && Time.unscaledTime < check) return; check = Time.unscaledTime + .5f;
                for (int i = 0; i < items.Count; i++) if (items[i].text && items[i].text.text != items[i].was) dirty = true;
                if (dirty) { dirty = false; Rebuild(); }
            }
            void OnDestroy() { foreach (var p in parts.Values) if (p.mesh) Destroy(p.mesh); }
            void Rebuild()
            {
                var verts = new Dictionary<Material, (List<Vector3> v, List<Vector3> n, List<Color32> c, List<Vector4> uv0, List<Vector2> uv1, List<Vector4> uv2, List<int> t)>();
                var toRoot = transform.worldToLocalMatrix;
                for (int i = 0; i < items.Count; i++)
                {
                    var (t, sign, _) = items[i]; if (!t) continue;
                    items[i] = (t, sign, t.text);
                    t.ForceMeshUpdate(true);
                    var r = t.GetComponent<MeshRenderer>();
                    bool single = t.textInfo.materialCount <= 1 && t.gameObject.activeInHierarchy && t.enabled;
                    if (!single || !t.mesh) { if (r) r.enabled = true; continue; }
                    if (r) r.enabled = false;
                    var mat = t.fontSharedMaterial; if (!verts.TryGetValue(mat, out var b)) { b = (new List<Vector3>(), new List<Vector3>(), new List<Color32>(), new List<Vector4>(), new List<Vector2>(), new List<Vector4>(), new List<int>()); verts[mat] = b; }
                    var m = t.mesh; var mv = m.vertices; var mn = m.normals; var mc = m.colors32; var u0 = new List<Vector4>(); m.GetUVs(0, u0); var u1 = new List<Vector2>(); m.GetUVs(1, u1); var tri = m.triangles;
                    var matrix = toRoot * t.transform.localToWorldMatrix; int start = b.v.Count;
                    for (int k = 0; k < mv.Length; k++)
                    {
                        b.v.Add(matrix.MultiplyPoint3x4(mv[k])); b.n.Add(matrix.MultiplyVector(mn != null && mn.Length == mv.Length ? mn[k] : Vector3.back).normalized);
                        b.c.Add(mc != null && mc.Length == mv.Length ? mc[k] : new Color32(255, 255, 255, 255)); b.uv0.Add(k < u0.Count ? u0[k] : Vector4.zero); b.uv1.Add(k < u1.Count ? u1[k] : Vector2.zero); b.uv2.Add(new Vector4(0, 0, 0, sign));
                    }
                    foreach (var x in tri) b.t.Add(start + x);
                }
                foreach (var key in parts.Keys.Where(k => !verts.ContainsKey(k)).ToList()) { var p = parts[key]; if (p.go) Destroy(p.go); if (p.mesh) Destroy(p.mesh); parts.Remove(key); }
                foreach (var kv in verts)
                {
                    if (!parts.TryGetValue(kv.Key, out var p) || !p.go)
                    {
                        var go = new GameObject("Merged lettering " + kv.Key.name); go.transform.SetParent(transform, false);
                        var mesh = new Mesh { name = go.name }; mesh.MarkDynamic();
                        go.AddComponent<MeshFilter>().sharedMesh = mesh; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = kv.Key; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false; mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                        p = (go, mesh); parts[kv.Key] = p;
                    }
                    var b = kv.Value; p.mesh.Clear(); p.mesh.indexFormat = b.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                    p.mesh.SetVertices(b.v); p.mesh.SetNormals(b.n); p.mesh.SetColors(b.c); p.mesh.SetUVs(0, b.uv0); p.mesh.SetUVs(1, b.uv1); p.mesh.SetUVs(2, b.uv2); p.mesh.SetTriangles(b.t, 0, true);
                    // swinging lettering leaves its resting box a little: grow the bounds so it is not culled early
                    var bounds = p.mesh.bounds; bounds.Expand(.6f); p.mesh.bounds = bounds;
                }
            }
        }
    }
}
