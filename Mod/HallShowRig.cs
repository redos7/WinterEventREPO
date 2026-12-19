using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The hall's show rig (2.30.2, owner: «ещё больше света»): period fittings in brass for the scenes of HallLightScenes.
    // Nine moving heads (five on a brass bar before the proscenium, four on a ring round the mirror ball), nine footlights
    // along the stage's edge, six uplights at the foot of the glass walls, a pair of blinders on the stage's speaker stacks,
    // and two audience washes over the entrance. None of it is a real light: the fittings are one static mesh and one mesh
    // of the heads' cans (brass, lit by the hall's own lamps), and everything that shines (lenses, beams through the haze,
    // the pools where the beams land, the glow up the walls, the blinders' swell) is one additive mesh rebuilt each frame
    // (about 60 quads). Three draw calls in all, no shadows, no colliders. On the game's lowest shadow setting only the
    // lenses glow (no beams, pools or flares: the fill they cost is the expensive part on a weak card).
    //
    // Everything follows the scene's levels (HallLightScenes.Level: Heads, Foot, Up, Blinder, Crowd) and the music the same
    // way the scene's movers do (HallMusic.Moves: the beat-locked spots, the colour steps, the calm breathing), so every
    // listener sees the same picture within the voice latency. Caps as for the movers: heads turn at most 120 degrees a
    // second (slower in the calm scenes), colours cross-fade, the intensity breathes under 2.5 Hz; the blinders are one swell
    // (0.5 s up, 1.8 s down) at a drop, at most one every 12 s: nothing flashes.
    [DefaultExecutionOrder(16310)]
    internal sealed class HallShowRig : MonoBehaviour
    {
        // ---- where things are (venue-local metres; the stage is toward +z, its edge an arc from z 3.56 in the middle)
        static readonly Vector3[] HeadAt =
        {
            new Vector3(-3f, 4.86f, 3.75f), new Vector3(-1.5f, 4.86f, 3.75f), new Vector3(0, 4.86f, 3.75f), new Vector3(1.5f, 4.86f, 3.75f), new Vector3(3f, 4.86f, 3.75f),
            new Vector3(-1.63f, 5.84f, .07f), new Vector3(1.63f, 5.84f, .07f), new Vector3(-1.63f, 5.84f, 3.33f), new Vector3(1.63f, 5.84f, 3.33f),
        };
        const int StageHeads = 5;
        const float BarY = 5.12f, BarZ = 3.75f, RingY = 6.02f, RingR = 2.3f;
        static readonly Vector3 RingAt = new Vector3(0, RingY, 1.7f), DanceFloor = new Vector3(0, 0, 2.7f);
        const float StageTop = .47f;
        static readonly float[] UpZ = { -5.2f, -1.6f, 2.0f };
        const float UpX = 7.18f;
        static readonly Vector3[] BlinderAt = { new Vector3(-4.26f, 2.12f, 4.15f), new Vector3(4.26f, 2.12f, 4.15f) };
        static readonly Vector3[] CrowdAt = { new Vector3(-3.2f, 4.35f, -7.1f), new Vector3(3.2f, 4.35f, -7.1f) };
        static readonly Vector3[] CrowdAim = { new Vector3(-2.6f, 0, -2.4f), new Vector3(2.6f, 0, -2.4f) };
        // Leave the two fill speakers at ±1.60 clear. Same sockets as
        // lights() in Authoring/stage_finishes.py.
        static readonly float[] FootX = { -3.2f, -2.4f, -1.32f, -.66f, 0, .66f, 1.32f, 2.4f, 3.2f };
        // The stage's front edge (from the map's stage mesh): z at |x|.
        static float Edge(float x) { x = Mathf.Abs(x); return x < 2 ? 3.56f + .035f * x * x : x < 3 ? 3.70f + .39f * (x - 2) : 4.09f + .32f * (x - 3); }

        // ---- how each scene uses the rig: its colours and how its heads aim and turn
        sealed class Style
        {
            internal Color[] Palette; internal int Aim; internal float Turn = 120, Beam = .20f, Spread = 1, Pool = .9f, Lens = 1;
            internal Color Foot = new Color(1f, .78f, .48f);
        }
        const int AimFloor = 0, AimStage = 1, AimFan = 2, AimSinger = 3;
        static Color H(float h, float s = .9f) => Color.HSVToRGB(h, s, 1);
        static readonly Style Default = new Style { Palette = new[] { new Color(1f, .80f, .52f) }, Aim = AimStage, Turn = 25 };
        static readonly Dictionary<string, Style> Styles = new Dictionary<string, Style>
        {
            ["evening"] = Default,
            ["concert"] = new Style { Palette = new[] { new Color(.78f, .86f, 1f), new Color(1f, .9f, .76f), new Color(.62f, .72f, 1f) }, Aim = AimStage, Turn = 45, Beam = .16f },
            ["cinema"] = Default,
            ["dance"] = new Style { Palette = new[] { H(.88f), H(.52f), H(.09f), H(.74f) }, Aim = AimFloor, Beam = .26f },
            ["slow_dance"] = new Style { Palette = new[] { new Color(1f, .55f, .62f), new Color(1f, .72f, .42f), new Color(.72f, .62f, 1f) }, Aim = AimFloor, Turn = 30, Beam = .18f, Spread = .7f, Pool = 1.1f },
            ["full_light"] = new Style { Palette = new[] { new Color(1f, .92f, .8f) }, Aim = AimStage, Turn = 25 },
            ["disco"] = new Style { Palette = new[] { H(0f), H(.08f), H(.15f), H(.33f), H(.5f), H(.62f), H(.8f), H(.9f) }, Aim = AimFloor, Beam = .30f, Spread = 1.15f },
            ["club"] = new Style { Palette = new[] { H(.9f, 1), H(.62f, 1), H(.52f, 1), H(.76f, 1) }, Aim = AimFan, Beam = .38f, Pool = .6f, Lens = 1.2f, Foot = new Color(.55f, .25f, 1f) },
            ["romance"] = new Style { Palette = new[] { new Color(1f, .50f, .26f), new Color(1f, .36f, .48f), new Color(1f, .66f, .34f) }, Aim = AimFloor, Turn = 22, Beam = .26f, Spread = .75f, Pool = 1.4f, Foot = new Color(1f, .62f, .36f) },
            ["show"] = new Style { Palette = new[] { new Color(1f, .93f, .80f), new Color(1f, .84f, .60f) }, Aim = AimStage, Turn = 35, Beam = .18f, Pool = 1f, Foot = new Color(1f, .86f, .64f) },
        };
        // (2.41) The karaoke look (KaraokeFx): the three middle heads of the bar and the ring's front pair on the singer,
        // warm gold, turning in at 70 degrees a second (the sweep as a song starts); the rest pools on the stage.
        static readonly Style Karaoke = new Style { Palette = new[] { new Color(1f, .82f, .50f), new Color(1f, .88f, .64f) }, Aim = AimSinger, Turn = 70, Beam = .16f, Pool = .8f, Foot = new Color(1f, .80f, .52f) };
        static Style StyleOf(string id) => id == "karaoke" ? Karaoke : id != null && Styles.TryGetValue(id, out var s) ? s : Default;
        static Vector3 singerLocal; static bool singerKnown;

        // ---- what the probe and the report read
        internal static HallShowRig Instance;
        /// The rig's quads drawn last frame (glow mesh) and whether the cheap look is on (the game's lowest shadows).
        internal static int Quads; internal static bool Low;
        /// The blinders' swell now (0..1) and how many have fired since the probe last reset it.
        internal static float Swelling; internal static int Swells; internal static string Drop = "";
        /// Fire the blinders now (a test, or the DJ's big moment); no more than one every MinSwellGap seconds.
        internal static void Swell() { if (Instance) Instance.Fire(); }
        internal static string Census() => Instance ? "rig " + Quads + " quads" + (Low ? " (low: lenses only)" : "") + ", renderers " + Instance.Renderers() + ", swells " + Swells : "rig none";

        Material stageFinish;
        float stageWarmth = -1;
        Mesh frame, heads, glow; MeshRenderer frameR, headsR, glowR;
        readonly Quaternion[] aim = new Quaternion[HeadAt.Length];
        readonly Color[] colour = new Color[HeadAt.Length], upColour = new Color[UpZ.Length * 2];
        Color footColour = new Color(1f, .78f, .48f), crowdColour = new Color(1f, .8f, .55f);
        bool aimed, spent; float lowCheck = -10, swellAt = -100, peak, armPeak, armedAt = -1, musicAt = -100;
        const float MinSwellGap = 12f, SwellUp = .5f, SwellHold = .25f, SwellDown = 1.8f;
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        // the heads' mesh (built once, moved each frame) and the glow's (rebuilt each frame)
        Vector3[] headLocal, headNormal, headVerts, headNorms;
        readonly List<Vector3> gv = new List<Vector3>(512); readonly List<Color32> gc = new List<Color32>(512); readonly List<Vector2> gu = new List<Vector2>(512); readonly List<int> gt = new List<int>(768);

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; foreach (var o in owned) if (o) Destroy(o); owned.Clear(); }

        void Start()
        {
            var brass = new Material(WardrobeModels.LitShader()) { name = "Show rig brass" }; owned.Add(brass);
            foreach (var key in new[] { "_Color", "_BaseColor" }) if (brass.HasProperty(key)) brass.SetColor(key, new Color(.50f, .36f, .17f, 1));
            foreach (var key in new[] { "_Glossiness", "_Smoothness" }) if (brass.HasProperty(key)) brass.SetFloat(key, .55f);
            if (brass.HasProperty("_Metallic")) brass.SetFloat("_Metallic", .75f);
            // StageProps owns the single shared enamel used on the lamps,
            // proscenium details, mic stand, speaker cabinets and subwoofers.
            var housings = transform.Find("Stage lamps");
            if (housings) stageFinish = housings.GetComponent<MeshRenderer>().sharedMaterial;
            frame = Frame(); owned.Add(frame);
            frameR = Part("Show rig fittings", frame, brass);
            heads = HeadsMesh(); owned.Add(heads);
            headsR = Part("Show rig heads", heads, brass);
            // The glow: additive where the game has the particles' additive shader, else the sprites' blend (as the haze).
            var glowMat = GlowMaterial(out string how); owned.Add(glowMat); owned.Add(glowMat.mainTexture);
            string shaderName = glowMat.shader.name + how;
            glow = new Mesh { name = "Show rig glow" }; glow.MarkDynamic(); owned.Add(glow);
            glowR = Part("Show rig glow", glow, glowMat);
            glow.bounds = new Bounds(Vector3.zero, Vector3.one * 2000);
            for (int i = 0; i < aim.Length; i++) { aim[i] = Quaternion.LookRotation(Vector3.down); colour[i] = Default.Palette[0]; }
            for (int i = 0; i < upColour.Length; i++) upColour[i] = Default.Palette[0];
            Debug.Log("[Starlight Cabaret] Hall show rig: " + HeadAt.Length + " heads, 9 footlights, " + UpZ.Length * 2 + " uplights, 2 blinders, 2 audience washes; glow shader " + shaderName + ", no real lights");
        }
        // Additive (light adds to what is behind it, as light in haze does), by whichever shader the game carries: the legacy
        // particle shaders where present, else the standard particle shader set to add, else the sprites' blend (the haze's).
        static Material GlowMaterial(out string how)
        {
            how = "";
            var tex = Atlas();
            foreach (var name in new[] { "Legacy Shaders/Particles/Additive", "Mobile/Particles/Additive" })
            {
                var sh = Shader.Find(name); if (!sh) continue;
                var m = new Material(sh) { name = "Show rig glow", mainTexture = tex, renderQueue = 3070 };
                if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(.5f, .5f, .5f, .5f));
                return m;
            }
            var standard = Shader.Find("Particles/Standard Unlit");
            if (standard)
            {
                var m = new Material(standard) { name = "Show rig glow", mainTexture = tex };
                m.SetFloat("_Mode", 4); m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.One); m.SetFloat("_ZWrite", 0);
                m.EnableKeyword("_ALPHABLEND_ON"); m.SetColor("_Color", Color.white); m.renderQueue = 3070; m.SetOverrideTag("RenderType", "Transparent");
                how = " (additive)"; return m;
            }
            how = " (blend)";
            return new Material(Shader.Find("Sprites/Default")) { name = "Show rig glow", mainTexture = tex, renderQueue = 3070 };
        }
        MeshRenderer Part(string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = material; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.allowOcclusionWhenDynamic = false; r.enabled = false;
            return r;
        }
        int Renderers() => (frameR && frameR.enabled ? 1 : 0) + (headsR && headsR.enabled ? 1 : 0) + (glowR && glowR.enabled ? 1 : 0);

        // ---- the fittings: brass boxes and tubes, one mesh
        static void Box(List<Vector3> v, List<Vector3> n, List<int> t, Vector3 c, Vector3 size, Quaternion r)
        {
            var h = size / 2;
            Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
            for (int a = 0; a < 3; a++) for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                var nn = axes[a] * sgn; var u = axes[(a + 1) % 3]; var w = axes[(a + 2) % 3];
                Vector3 P(float su, float sw) => c + r * Vector3.Scale(nn + u * su + w * sw, h);
                int i = v.Count; v.Add(P(-1, -1)); v.Add(P(1, -1)); v.Add(P(1, 1)); v.Add(P(-1, 1));
                for (int k = 0; k < 4; k++) n.Add(r * nn);
                if (sgn > 0) { t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2); }
                else { t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3); }
            }
        }
        static void Tube(List<Vector3> v, List<Vector3> n, List<int> t, Vector3 a, Vector3 b, float radius, int sides = 8, bool caps = true)
        {
            var axis = (b - a).normalized; var r = Quaternion.FromToRotation(Vector3.forward, axis);
            int start = v.Count;
            for (int s = 0; s <= sides; s++)
            {
                float ang = Mathf.PI * 2 * s / sides; var o = r * new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0);
                v.Add(a + o * radius); n.Add(o); v.Add(b + o * radius); n.Add(o);
            }
            for (int s = 0; s < sides; s++) { int i = start + s * 2; t.Add(i); t.Add(i + 1); t.Add(i + 3); t.Add(i); t.Add(i + 3); t.Add(i + 2); }
            if (!caps) return;
            foreach (var (p, nn) in new[] { (a, -axis), (b, axis) })
            {
                int c = v.Count; v.Add(p); n.Add(nn);
                for (int s = 0; s <= sides; s++) { float ang = Mathf.PI * 2 * s / sides; v.Add(p + r * new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0) * radius); n.Add(nn); }
                for (int s = 0; s < sides; s++) { if (nn == axis) { t.Add(c); t.Add(c + 1 + s); t.Add(c + 2 + s); } else { t.Add(c); t.Add(c + 2 + s); t.Add(c + 1 + s); } }
            }
        }
        static Mesh Frame()
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            // The stage bar: two brass tubes with ties, hung from the vault by two rods.
            Tube(v, n, t, new Vector3(-3.5f, BarY, BarZ), new Vector3(3.5f, BarY, BarZ), .035f);
            Tube(v, n, t, new Vector3(-3.5f, BarY + .2f, BarZ), new Vector3(3.5f, BarY + .2f, BarZ), .025f);
            for (float x = -3.5f; x <= 3.51f; x += .5f) Tube(v, n, t, new Vector3(x, BarY, BarZ), new Vector3(x, BarY + .2f, BarZ), .012f, 6, false);
            foreach (float x in new[] { -2.6f, 2.6f }) Tube(v, n, t, new Vector3(x, BarY + .2f, BarZ), new Vector3(x, 7.2f, BarZ), .014f, 6, false);
            // The ring round the mirror ball, on three rods.
            const int segs = 24;
            for (int s = 0; s < segs; s++)
            {
                float a0 = Mathf.PI * 2 * s / segs, a1 = Mathf.PI * 2 * (s + 1) / segs;
                Tube(v, n, t, RingAt + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * RingR, RingAt + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * RingR, .03f, 6, false);
            }
            for (int s = 0; s < 3; s++) { float a = Mathf.PI * 2 * s / 3 + .5f; var p = RingAt + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * RingR; Tube(v, n, t, p, new Vector3(p.x, 7.2f, p.z), .012f, 6, false); }
            // The heads' yokes: a short stem from the bar or the ring.
            for (int i = 0; i < HeadAt.Length; i++) { var p = HeadAt[i]; float top = i < StageHeads ? BarY : RingY; Tube(v, n, t, new Vector3(p.x, top, p.z), p + Vector3.up * .1f, .02f, 6, false); Box(v, n, t, p + Vector3.up * .1f, new Vector3(.26f, .03f, .08f), Quaternion.identity); }
            // Footlights and the blinders on the PA are part of Stage lamps.
            // Uplights: brass cans on the floor at the foot of the glass walls.
            foreach (float side in new[] { -1f, 1f }) foreach (float z in UpZ) Tube(v, n, t, new Vector3(side * UpX, 0, z), new Vector3(side * UpX, .24f, z), .09f);
            // Audience washes above the entrance.
            foreach (var p in CrowdAt) { Box(v, n, t, p, new Vector3(.30f, .22f, .30f), Quaternion.identity); Tube(v, n, t, p + Vector3.up * .11f, new Vector3(p.x, 7.2f, p.z), .012f, 6, false); }
            var mesh = new Mesh { name = "Show rig fittings" }; mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetTriangles(t, 0); mesh.RecalculateBounds(); return mesh;
        }
        // One can per head, built round the origin pointing +z (moved each frame by the head's aim).
        Mesh HeadsMesh()
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            Tube(v, n, t, new Vector3(0, 0, -.12f), new Vector3(0, 0, .20f), .10f);
            Tube(v, n, t, new Vector3(0, 0, .20f), new Vector3(0, 0, .25f), .118f, 8, false);
            headLocal = v.ToArray(); headNormal = n.ToArray();
            int per = v.Count; var all = new List<int>();
            for (int h = 0; h < HeadAt.Length; h++) foreach (var i in t) all.Add(i + h * per);
            headVerts = new Vector3[per * HeadAt.Length]; headNorms = new Vector3[per * HeadAt.Length];
            var mesh = new Mesh { name = "Show rig heads" }; mesh.MarkDynamic();
            mesh.vertices = headVerts; mesh.normals = headNorms; mesh.SetTriangles(all, 0); mesh.bounds = new Bounds(new Vector3(0, 5, 2), new Vector3(10, 4, 8));
            return mesh;
        }
        // The glow's texture: a beam (left half: across x, along y, fading to its end) and a soft round spot (right half).
        static Texture2D Atlas()
        {
            const int S = 64; var tex = new Texture2D(S * 2, S, TextureFormat.RGBA32, true) { name = "Show rig glow", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[S * 2 * S];
            for (int y = 0; y < S; y++) for (int x = 0; x < S * 2; x++)
            {
                float a;
                if (x < S) { float across = Mathf.Abs(x - (S - 1) / 2f) / ((S - 1) / 2f), run = y / (S - 1f); a = Mathf.Pow(Mathf.Clamp01(1 - across), 1.6f) * Mathf.SmoothStep(0, 1, Mathf.Min(run * 5, 1)) * Mathf.Lerp(1f, .35f, run) * Mathf.SmoothStep(0, 1, Mathf.Min((1 - run) * 6, 1)); if (x == 0 || x == S - 1) a = 0; }
                else { float dx = (x - S - (S - 1) / 2f) / ((S - 1) / 2f), dy = (y - (S - 1) / 2f) / ((S - 1) / 2f), r2 = dx * dx + dy * dy; a = r2 >= 1 ? 0 : Mathf.Pow(1 - r2, 2.2f); if (x == S || x == S * 2 - 1) a = 0; }
                byte b = (byte)(Mathf.Clamp01(a) * 255); px[y * S * 2 + x] = new Color32(255, 255, 255, b);
            }
            tex.SetPixels32(px); tex.Apply(true, true); return tex;
        }

        // ---- each frame
        void Fire()
        {
            float now = Time.unscaledTime;
            if (now - swellAt < MinSwellGap) return;
            swellAt = now; Swells++;
        }
        static float SwellAt(float t)
        {
            if (t < 0) return 0;
            if (t < SwellUp) { float k = t / SwellUp; return k * k * (3 - 2 * k); }
            if (t < SwellUp + SwellHold) return 1;
            t -= SwellUp + SwellHold; if (t >= SwellDown) return 0;
            return .5f + .5f * Mathf.Cos(Mathf.PI * t / SwellDown);
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .25f), now = Time.unscaledTime;
            if (now - lowCheck > 2) { lowCheck = now; Low = DataDirector.instance && DataDirector.instance.SettingValueFetch(DataDirector.Setting.ShadowQuality) == 0; }
            float L(int c) => HallLightScenes.Level(c);
            float headsL = L(HallLightScenes.Heads), footL = L(HallLightScenes.Foot), upL = L(HallLightScenes.Up), blindL = L(HallLightScenes.Blinder), crowdL = L(HallLightScenes.Crowd);
            float warmth = .08f + .35f * Mathf.Clamp01(L(HallLightScenes.Star));
            if (stageFinish && stageWarmth != warmth)
            {
                stageWarmth = warmth;
                stageFinish.SetColor("_EmissionColor", Color.white * warmth);
            }
            // A drop: music with a held beat breaks down (its energy, the loudness over ~3 s on a 28 dB scale, falls 0.2 = ~6 dB
            // under its recent peak) and its loudness over the last ~0.16 s is back within ~1.5 dB of that peak (the first beats
            // of the drop) within 30 s, while a deck still plays. Each
            // listener hears the same mix, so the swells agree to within the voice's latency. Talking after a track (no deck
            // playing) or silence never fire it; one swell per MinSwellGap at most.
            float energy = HallMusic.Energy, realDt = Time.unscaledDeltaTime;
            if (HallMusic.Locked) musicAt = now;
            peak = Mathf.Max(energy, peak - realDt * .01f);
            bool playing = HallMusic.Tempo.Playing;
            if (spent && peak - energy < .1f) spent = false;
            if (armedAt < 0) { if (!spent && playing && peak > .45f && peak - energy > .2f && now - musicAt < 8) { armedAt = now; armPeak = peak; } }
            else if (!playing || now - armedAt > 30) armedAt = -1;
            else if (now - armedAt > 1.5f && HallMusic.Tempo.Loud >= armPeak - .05f) { armedAt = -1; spent = true; if (blindL > .05f) Fire(); }
            Drop = "energy " + energy.ToString("F2") + " loud " + HallMusic.Tempo.Loud.ToString("F2") + " peak " + peak.ToString("F2") + (armedAt >= 0 ? " armed" : "") + (HallMusic.Locked ? " locked" : "") + (playing ? " deck" : "");
            Swelling = SwellAt(now - swellAt) * Mathf.Clamp01(blindL);
            var cam = Camera.main;
            bool near = cam && Near(transform.InverseTransformPoint(cam.transform.position));
            bool any = headsL + footL + upL + Swelling + crowdL > .003f;
            bool on = near && any && HallLightScenes.Visible;
            if (frameR.enabled != near) frameR.enabled = near;
            if (headsR.enabled != near) headsR.enabled = near;
            if (glowR.enabled != on) glowR.enabled = on;
            if (!near) { Quads = 0; return; }
            var style = StyleOf(HallLightScenes.Shown);
            var moves = HallMusic.Moves;
            var singer = style.Aim == AimSinger ? KaraokeFx.SingerAt : null; singerKnown = singer.HasValue; if (singerKnown) singerLocal = transform.InverseTransformPoint(singer.Value);
            float blend = 1 - Mathf.Exp(-dt / .25f), slowBlend = 1 - Mathf.Exp(-dt / 1.2f);
            // The heads: aim (eased, capped) and colour (the scene's palette, stepping round with the music as the movers do).
            int h = moves.HueStep, np = style.Palette.Length; float t = now;
            for (int i = 0; i < HeadAt.Length; i++)
            {
                var from = transform.TransformPoint(HeadAt[i]);
                var want = Quaternion.LookRotation(transform.TransformPoint(Target(i, style, moves, t)) - from);
                aim[i] = aimed ? Quaternion.RotateTowards(aim[i], want, style.Turn * dt) : want;
                Color was = style.Palette[((i + h - 1) % np + np) % np], next = style.Palette[((i + h) % np + np) % np];
                colour[i] = Color.Lerp(colour[i], Color.Lerp(was, next, moves.HueBlend), blend);
            }
            aimed = true;
            for (int i = 0; i < upColour.Length; i++) upColour[i] = Color.Lerp(upColour[i], style.Palette[((i + h / 2) % np + np) % np], slowBlend);
            footColour = Color.Lerp(footColour, style.Foot, slowBlend);
            crowdColour = Color.Lerp(crowdColour, style.Palette[0], slowBlend);
            MoveHeads();
            if (on) Glow(cam, style, headsL, footL, upL, crowdL, moves);
            else Quads = 0;
        }
        static bool Near(Vector3 p) => Mathf.Abs(p.x) < 11 && p.z > -11 && p.z < 11 && p.y > -2 && p.y < 10;
        // Where head i looks now (venue-local).
        static Vector3 Target(int i, Style style, HallMoves moves, float t)
        {
            moves.Spot(i % HallMoves.Movers, out float sx, out float sz);
            float mirror = (i & 1) == 0 ? 1 : -1;
            if (style.Aim == AimSinger && singerKnown && (i >= 1 && i <= 3 || i == 7 || i == 8))
                return new Vector3(singerLocal.x + (i - 2) * .12f, Mathf.Max(StageTop, singerLocal.y), singerLocal.z + .05f * sz);
            if (style.Aim == AimStage || style.Aim == AimSinger)
            {
                // Over the stage: fixed pools across it (a slow drift with the music's sweep, a hand's breadth).
                float x = i < StageHeads ? -2.4f + 1.2f * i : (i % 2 == 0 ? -1.2f : 1.2f);
                float z = i < StageHeads ? 5.3f : 4.4f;
                return new Vector3(x + .12f * sx, StageTop, z + .08f * sz);
            }
            if (style.Aim == AimFan && i < StageHeads)
                // A fan over the crowd's heads from the stage bar: each head sweeps a sector, beams long and level.
                return new Vector3((i - 2) * 2.2f + mirror * sx * .45f * style.Spread, 1.6f + .5f * Mathf.Sin(sz * .4f), -6.5f);
            // On the floor: the movers' beat-locked spots, mirrored and spread across the dance floor and the tables.
            float spread = style.Spread * (i < StageHeads ? 1.1f : .8f);
            return DanceFloor + new Vector3(mirror * sx * spread + (i < StageHeads ? (i - 2) * .6f : 0), 0, sz * spread * .9f - (i < StageHeads ? 1.2f : 0));
        }
        void MoveHeads()
        {
            int per = headLocal.Length;
            var inv = Quaternion.Inverse(transform.rotation);
            for (int i = 0; i < HeadAt.Length; i++)
            {
                var r = inv * aim[i]; var p = HeadAt[i];
                for (int k = 0; k < per; k++) { headVerts[i * per + k] = p + r * headLocal[k]; headNorms[i * per + k] = r * headNormal[k]; }
            }
            heads.vertices = headVerts; heads.normals = headNorms;
        }

        // ---- the glow
        static readonly Vector2 BeamUv0 = new Vector2(0, 0), BeamUv1 = new Vector2(.5f, 0), BeamUv2 = new Vector2(.5f, 1), BeamUv3 = new Vector2(0, 1);
        static readonly Vector2 DotUv0 = new Vector2(.5f, 0), DotUv1 = new Vector2(1, 0), DotUv2 = new Vector2(1, 1), DotUv3 = new Vector2(.5f, 1);
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col, float alpha, bool dot)
        {
            if (alpha <= .004f) return;
            int i = gv.Count; gv.Add(a); gv.Add(b); gv.Add(c); gv.Add(d);
            var c32 = new Color32((byte)(Mathf.Clamp01(col.r) * 255), (byte)(Mathf.Clamp01(col.g) * 255), (byte)(Mathf.Clamp01(col.b) * 255), (byte)(Mathf.Clamp01(alpha) * 255));
            gc.Add(c32); gc.Add(c32); gc.Add(c32); gc.Add(c32);
            if (dot) { gu.Add(DotUv0); gu.Add(DotUv1); gu.Add(DotUv2); gu.Add(DotUv3); } else { gu.Add(BeamUv0); gu.Add(BeamUv1); gu.Add(BeamUv2); gu.Add(BeamUv3); }
            gt.Add(i); gt.Add(i + 1); gt.Add(i + 2); gt.Add(i); gt.Add(i + 2); gt.Add(i + 3);
        }
        // A camera-facing disc of radius r at p (venue-local).
        void Spot(Vector3 p, float r, Color col, float alpha, Vector3 right, Vector3 up) => Quad(p - right * r - up * r, p + right * r - up * r, p + right * r + up * r, p - right * r + up * r, col, alpha, true);
        // A flat disc on a level floor at height y.
        void Pool(Vector3 p, float rx, float rz, Color col, float alpha) => Quad(p + new Vector3(-rx, 0, -rz), p + new Vector3(-rx, 0, rz), p + new Vector3(rx, 0, rz), p + new Vector3(rx, 0, -rz), col, alpha, true);
        // A beam from a to b, facing the eye, wide w0 at a and w1 at b.
        void Beam(Vector3 a, Vector3 b, float w0, float w1, Color col, float alpha, Vector3 eye)
        {
            var side = Vector3.Cross(b - a, eye - (a + b) / 2).normalized;
            Quad(a - side * w0, a + side * w0, b + side * w1, b - side * w1, col, alpha, false);
        }
        void Glow(Camera cam, Style style, float headsL, float footL, float upL, float crowdL, HallMoves moves)
        {
            gv.Clear(); gc.Clear(); gu.Clear(); gt.Clear();
            var inv = Quaternion.Inverse(transform.rotation);
            var eye = transform.InverseTransformPoint(cam.transform.position);
            var right = inv * cam.transform.right; var up = inv * cam.transform.up;
            bool full = !Low;
            // The breathing of the music (the movers' factor: 0.8 at rest, ±20 % at most, under 2.5 Hz).
            float pulse = moves.Intensity / HallMoves.RestIntensity;
            if (headsL > .003f)
            {
                float f = headsL * pulse;
                for (int i = 0; i < HeadAt.Length; i++)
                {
                    var p = HeadAt[i]; var dir = inv * aim[i] * Vector3.forward; var lens = p + dir * .26f;
                    float facing = Mathf.Clamp01(Vector3.Dot(dir, (eye - lens).normalized));
                    Spot(lens, .17f + .07f * facing, colour[i] * style.Lens, f * (.5f + .5f * facing), right, up);
                    if (!full) continue;
                    // Where the beam lands: the floor, the stage's top, or 7 m out.
                    float floorY = Mathf.Abs(p.x) < 3.9f && p.z > 3.5f && dir.z > 0 ? StageTop : 0;
                    float run = dir.y < -.08f ? Mathf.Min(9f, (p.y - floorY) / -dir.y) : 7f; var end = lens + dir * run;
                    float wide = run * Mathf.Tan(10f * Mathf.Deg2Rad) * (style.Aim == AimFan ? .6f : 1);
                    Beam(lens, end, .09f, wide, colour[i], style.Beam * f, eye);
                    if (dir.y < -.08f && run < 9f) Pool(end + Vector3.up * .012f, wide * style.Pool * 1.4f, wide * style.Pool * 1.4f / Mathf.Max(.35f, -dir.y), colour[i], .38f * f);
                }
            }
            if (footL > .003f)
            {
                foreach (float x in FootX)
                {
                    var p = new Vector3(x, StageTop + .063f, Edge(x) + .043f);
                    Spot(p, .125f, footColour, footL * .97f, right, up);
                    if (full) Pool(new Vector3(x, StageTop + .008f, Edge(x) + .55f), .55f, .45f, footColour, .22f * footL);
                }
                // The glow they throw up the performers and the curtain: a soft band standing on the stage's edge.
                if (full) { var a = new Vector3(-3.3f, StageTop, 4.3f); var b = new Vector3(3.3f, StageTop, 4.3f); Quad(a, b, b + Vector3.up * 1.6f, a + Vector3.up * 1.6f, footColour, .10f * footL, false); }
            }
            if (upL > .003f)
            {
                int k = 0;
                foreach (float side in new[] { -1f, 1f }) foreach (float z in UpZ)
                {
                    var c = upColour[k++]; var foot = new Vector3(side * UpX, .26f, z);
                    Spot(foot, .12f, c, upL, right, up);
                    if (!full) continue;
                    // A wash up the glass and its rib: a band on the wall, brightest low.
                    // (inside the glass: its inner face is at 7.345)
                    float wx = side * (UpX + .06f);
                    Quad(new Vector3(wx, .15f, z + .5f), new Vector3(wx, .15f, z - .5f), new Vector3(wx, 4.4f, z - 1f), new Vector3(wx, 4.4f, z + 1f), c, .75f * upL, false);
                    Pool(new Vector3(side * (UpX - .25f), .01f, z), .45f, .45f, c, .25f * upL);
                }
            }
            if (Swelling > .003f)
            {
                float s = Swelling;
                foreach (var p in BlinderAt)
                {
                    var warm = new Color(1f, .86f, .62f);
                    Spot(p + new Vector3(-.13f, 0, -.102f), .11f, warm, s, right, up); Spot(p + new Vector3(.13f, 0, -.102f), .11f, warm, s, right, up);
                    if (full) { Spot(p + new Vector3(0, 0, -.1f), 1.2f, warm, .45f * s, right, up); Pool(new Vector3(p.x * .6f, .012f, -1.5f), 3.2f, 3.6f, warm, .18f * s); }
                }
            }
            if (crowdL > .003f)
            {
                for (int i = 0; i < CrowdAt.Length; i++)
                {
                    var p = CrowdAt[i] + new Vector3(0, 0, .16f); var dir = (CrowdAim[i] - p).normalized;
                    Spot(p, .12f, crowdColour, crowdL, right, up);
                    if (!full) continue;
                    float run = Vector3.Distance(p, CrowdAim[i]);
                    Beam(p, CrowdAim[i], .1f, 1.6f, crowdColour, .08f * crowdL, eye);
                    Pool(CrowdAim[i] + Vector3.up * .01f, 2.4f, 2.8f, crowdColour, .20f * crowdL);
                }
            }
            glow.Clear(); glow.SetVertices(gv); glow.SetColors(gc); glow.SetUVs(0, gu); glow.SetTriangles(gt, 0, false);
            glow.bounds = new Bounds(Vector3.zero, Vector3.one * 2000);
            Quads = gv.Count / 4;
        }
    }
}
