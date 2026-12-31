using System;
using System.Collections.Generic;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // Marks in the snow everywhere the ground says it is snow (CabaretGround: the courtyard, the fields, the drifts, the
    // embankment, the gallery deck, whatever else is marked so), for the own player and every other one. A foot is put down
    // where the stock avatar's own animation puts it down (its LeftFootDown/RightFootDown events, read off its leg bones), so
    // the trail has the semibot's stride and stance at every gait; landing presses both feet in deeper, a slide ploughs a
    // furrow, a tumbling body leaves a rolled trough, turning on the spot scuffs a patch, a rolled lump of snow leaves its
    // track and a dropped one a dent. Stepping off the snow onto a floor leaves a few wet prints. Skaters cut the ice.
    // Each mark is one quad of a shared atlas (column: the kind of mark; row: how far the snow has filled it in), in chunks
    // of the map drawn once each; the oldest mark of a full chunk is taken first. On Windows/D3D11 with the estate's snow
    // shader (drifts) the marks are drawn by StarlightCabaret/SnowPrint (Authoring/SnowPrintShader): as that very snow,
    // pressed in (2.25 steps-c); elsewhere as before (Standard cutout with a relief map in the snow's colour). Where many
    // feet went the snow is trodden into one disturbed strip (Kind.Tread) instead of more and more holes. Others' effects
    // press the snow through Dent() (a body thrown down, a bang's blast ring). Cosmetic and local: nothing goes over the
    // network, a late joiner starts with none.
    [HarmonyPatch]
    internal sealed class SnowPrints : MonoBehaviour
    {
        // (2.41) Run: a sprint's leg (longer, toe deep, smeared, a spray thrown ahead); Kick: a jump's take-off (toe-heavy, the
        // snow shoved back); Splash: the ring of snow a landing throws out round the feet (no hole of its own).
        internal enum Kind { Foot, Land, Scuff, Slide, Body, Roll, Dent, Blade, Wet, Tread, Blast, Fallen, Trod, Run, Kick, Splash }
        const int Kinds = 16, Stages = 8, Cell = 64, Columns = 16;
        const float ChunkSize = 16f, Sample = 1f / 15, Reach = 85f;
        const int PerChunk = 256, MaxChunks = 20;           // at most 5120 marks
        internal const int Cap = PerChunk * MaxChunks;
        // How long a mark lasts where no snow falls (seconds); under the estate's snowfall (always, out of doors) it fills in
        // up to half as fast again: a walker's trail reads for about two minutes (the owner asked for shorter than four to six).
        static readonly float[] Life = { 150, 150, 100, 125, 125, 150, 150, 45, 35, 110, 150, 150, 120, 140, 150, 110 };
        // The semibot's foot, its stance and how it stands (metres; from the stock avatar, see Feet()).
        // A print's cell: the hole (about 14 cm across, 18 long at a walk: the leg's tip sinks into loose snow and is pulled
        // out forward) with its heaped lip, the snow it kicks forward and a short scrape on the inner side. The legs stand
        // 25 cm apart.
        internal static float FootLength = .34f, FootWidth = .26f, Stance = .123f;
        // A slide's furrow is as wide as the semibot's two legs and their lips, a tumbling body's as wide as its body.
        const float SlideWidth = .6f, BodyWidth = .62f;
        // (2.41) a sprint's hole is this much longer than a walk's; a crawl's two knee grooves, their width and how far apart
        const float RunStretch = 1.32f, KneeWidth = .16f, Knees = .12f;
        static bool litAtlas;
        internal static int Events, Strides;

        internal static SnowPrints Instance;
        Transform venue;
        Material material, standardLook, snowLook, yardLook;
        Texture2D albedo, relief, data, shading;
        bool lit;
        static Shader printShader; static bool printTried;
        // the paint of the plain, the drifts and the embankment, once the snow shader wears it (its look is copied)
        Material groundPaint; float nextPaint; int paintLooks;
        internal static bool AsSnow { get; private set; }

        sealed class Chunk
        {
            internal long Key; internal Mesh Mesh; internal GameObject Go; internal MeshRenderer Renderer; internal bool Yard;
            internal readonly Vector3[] V = new Vector3[PerChunk * 4];
            internal readonly Vector3[] N = new Vector3[PerChunk * 4];
            internal readonly Vector4[] T = new Vector4[PerChunk * 4];
            internal readonly Vector2[] UV = new Vector2[PerChunk * 4];
            // (2.30) each mark's number for SnowPrintId (MarkId), in the second UV set
            internal readonly Vector2[] ID = new Vector2[PerChunk * 4];
            internal readonly float[] Fill = new float[PerChunk], Rate = new float[PerChunk];
            internal readonly byte[] Of = new byte[PerChunk], Stage = new byte[PerChunk];
            internal readonly bool[] Mirror = new bool[PerChunk];
            internal readonly byte[] Part = new byte[PerChunk]; internal readonly int[] Serial = new int[PerChunk];
            internal int Cursor, Live; internal float Used, Low = float.MaxValue, High = float.MinValue; internal bool Dirty, UvDirty, IdDirty;
        }
        readonly Dictionary<long, Chunk> chunks = new Dictionary<long, Chunk>();
        readonly List<Chunk> all = new List<Chunk>();
        // A second submesh shares the vertex buffer. Broad scuffs blend over the
        // ground without writing depth, while the holes retain the lit snow shader.
        readonly List<int> solid = new List<int>(PerChunk * 6), powder = new List<int>(PerChunk * 6);
        static bool Soft(Kind k) => k == Kind.Trod || k == Kind.Tread;
        void IndexMarks(Chunk c)
        {
            solid.Clear(); powder.Clear();
            for (int i = 0; i < PerChunk; i++)
            {
                if (c.Rate[i] <= 0) continue;
                var list = !c.Yard && yardLook && Soft((Kind)c.Of[i]) ? powder : solid;
                int q = i * 4;
                list.Add(q); list.Add(q+1); list.Add(q+2);
                list.Add(q); list.Add(q+2); list.Add(q+3);
            }
            c.Mesh.SetTriangles(solid, 0, false);
            if (c.Mesh.subMeshCount == 2) c.Mesh.SetTriangles(powder, 1, false);
        }
        void Bind(Chunk c)
        {
            bool split = !c.Yard && yardLook;
            c.Mesh.subMeshCount = split ? 2 : 1;
            c.Renderer.sharedMaterials = split ? new[] { material, yardLook } : new[] { c.Yard ? yardLook : material };
        }

        sealed class Walker
        {
            internal Transform Body, Visual; internal Transform LeftFoot, RightFoot; internal bool Looked;
            internal Vector3 Last, Velocity, Forward = Vector3.forward, BladeEnd, BladeSide, Through;
            internal float Phase, Seen, TurnStep = -10, LastEvent = -10, AirSince, Fall, Landed = -10, Turned, ScuffAt = -10, Yaw;
            internal bool Left, Air, Crouch, Sprint, Sliding, Tumbling, Skates, Bladed, Fresh = true;
            internal int Wet;
            internal readonly Furrow Trail = new Furrow();
            // (2.41) the gait: crawling (two knee grooves, Knee the second; hand dabs), the last snow stood on (a take-off is
            // pressed there; a skid where it meets the ice), a tumbling body come to rest, the ice last stood on
            internal bool Crawl, Rested, Down; internal Vector3 DownP, DownN = Vector3.up, DownF = Vector3.forward; internal readonly Furrow Knee = new Furrow(), Skid = new Furrow();
            internal Vector3 SnowP, SnowN = Vector3.up, Dab; internal float SnowAt = -10, IceAt = -10, SkidAt = -10, RestSince = -1; internal bool DabLeft;
            internal NativeGuestView Guest;
        }
        readonly Dictionary<int, Walker> walkers = new Dictionary<int, Walker>();
        readonly List<int> gone = new List<int>();
        sealed class Lump { internal Vector3 Last, Rolled; internal float Fall, Seen; internal bool Air; internal readonly Furrow Trail = new Furrow(); }
        readonly Dictionary<int, Lump> lumps = new Dictionary<int, Lump>();
        float nextSample, nextFill, lastFill, nextNote = 30; int noted;
        internal static int Stamped, Recycled;

        static readonly AccessTools.FieldRef<PlayerAvatar, bool> Disabled = AccessTools.FieldRefAccess<PlayerAvatar, bool>("isDisabled");
        static readonly AccessTools.FieldRef<PlayerAvatar, bool> Tumbling = AccessTools.FieldRefAccess<PlayerAvatar, bool>("isTumbling");
        static readonly AccessTools.FieldRef<PlayerAvatar, bool> AvatarSliding = AccessTools.FieldRefAccess<PlayerAvatar, bool>("isSliding");
        static readonly AccessTools.FieldRef<PlayerAvatar, PlayerTumble> TumbleOf = AccessTools.FieldRefAccess<PlayerAvatar, PlayerTumble>("tumble");

        internal static void Install(Transform venue)
        {
            if (!venue || venue.GetComponentInChildren<SnowPrints>(true)) return;
            var obj = new GameObject("Snow prints");
            obj.transform.SetParent(venue, false);
            var prints = obj.AddComponent<SnowPrints>();
            prints.venue = venue;
            prints.Initialize();
        }

        void Initialize()
        {
            Instance = this;
            var standard = GraphicsSettings.currentRenderPipeline ? null : Shader.Find("Standard");
            lit = standard && standard.isSupported;
            MakeAtlas(lit, out albedo, out relief, out data, out shading);
            var sprite = Shader.Find("Sprites/Default");
            if (sprite && sprite.isSupported)
                yardLook = new Material(sprite) { name = "Snow prints (soft shading)", mainTexture = shading };
            if (lit)
            {
                // The Standard shader as its own inspector sets it to Cutout: lit by the moon and every lamp, bumped by the
                // relief, and (unlike a blended one) in the shadows of trees, sheds and players as the snow round it is.
                material = new Material(standard) { name = "Snow prints (pressed snow)", mainTexture = albedo };
                material.SetTexture("_BumpMap", relief); material.SetFloat("_BumpScale", 1); material.EnableKeyword("_NORMALMAP");
                material.SetFloat("_Mode", 1); material.SetOverrideTag("RenderType", "TransparentCutout"); material.SetFloat("_Cutoff", .5f);
                material.SetInt("_SrcBlend", (int)BlendMode.One); material.SetInt("_DstBlend", (int)BlendMode.Zero); material.SetInt("_ZWrite", 1);
                material.EnableKeyword("_ALPHATEST_ON"); material.DisableKeyword("_ALPHABLEND_ON"); material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                // (as matte as the snow: VenueModel gives the estate's snow .04-.07)
                material.SetFloat("_Glossiness", .05f); material.SetFloat("_Metallic", 0); material.renderQueue = (int)RenderQueue.AlphaTest;
                standardLook = material;
                LoadPrintShader();
                if (printShader)
                {
                    snowLook = new Material(printShader) { name = "Snow prints (the snow, pressed)", mainTexture = data, renderQueue = (int)RenderQueue.AlphaTest };
                    snowLook.SetTexture("_BumpMap", relief);
                }
            }
            else
            {
                if (!sprite || !sprite.isSupported) { enabled = false; return; }
                material = new Material(sprite) { name = "Snow prints (shaded)", mainTexture = albedo };
            }
        }

        // The SnowPrint shader (Mod/SnowPrints/starlight-snowprint-d3d11, Authoring/SnowPrintShader): Windows/D3D11 only.
        static void LoadPrintShader()
        {
            if (printTried) return; printTried = true;
            if (Application.platform != RuntimePlatform.WindowsPlayer || GraphicsSettings.currentRenderPipeline ||
                SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11) return;
            AssetBundle bundle = null;
            try
            {
                using var stream = typeof(SnowPrints).Assembly.GetManifestResourceStream("CabaretShaders.snowprint");
                if (stream == null) return;
                using var copy = new System.IO.MemoryStream(); stream.CopyTo(copy);
                bundle = AssetBundle.LoadFromMemory(copy.ToArray());
                if (!bundle) return;
                var s = bundle.LoadAsset<Shader>("Assets/SnowPrint.shader"); if (s && s.isSupported) printShader = s;
                var id = bundle.LoadAsset<Shader>("Assets/SnowPrintId.shader"); if (id && id.isSupported) idShader = id;
            }
            catch (Exception error) { Debug.LogWarning("[Starlight Cabaret] snow prints shader: " + error.Message); }
            finally { if (bundle) bundle.Unload(false); }
        }
        // The marks take the look of the snow they lie in: while the ground's paint wears the Snow shader they are drawn by
        // SnowPrint with that paint's colour, ripples, glints and glow (copied every two seconds: the evening changes
        // them); when it does not (another platform, the look switched off) by the Standard cutout.
        static readonly string[] Floats = { "_Glossiness", "_RippleTile", "_RippleRelief", "_Sparkle", "_SparkleCell", "_Wrap", "_Rim", "_UseMask", "_Steep" };
        static readonly string[] Colours = { "_Color", "_Shade", "_EmissionColor" };
        void UpdateLook(float now)
        {
            if (now < nextPaint || !snowLook) return;
            nextPaint = now + 2;
            if (!groundPaint && paintLooks < 60)
            {
                paintLooks++;
                foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
                    if (m && m.name == "Ice blue" && m.shader && m.shader.name == "StarlightCabaret/Snow") { groundPaint = m; break; }
            }
            bool asSnow = groundPaint && groundPaint.shader && groundPaint.shader.name == "StarlightCabaret/Snow";
            if (asSnow)
            {
                foreach (var p in Floats) if (groundPaint.HasProperty(p)) snowLook.SetFloat(p, groundPaint.GetFloat(p));
                foreach (var p in Colours) if (groundPaint.HasProperty(p)) snowLook.SetColor(p, groundPaint.GetColor(p));
                if (groundPaint.HasProperty("_Ripples")) snowLook.SetTexture("_Ripples", groundPaint.GetTexture("_Ripples"));
            }
            var want = asSnow ? snowLook : standardLook;
            if (want && want != material) { material = want; foreach (var c in all) if (!c.Yard) Bind(c); }
            AsSnow = asSnow;
        }

        // ---------------------------------------------------------------- the atlas
        // Height (metres, below the snow negative) and how much of the cell is mark, for a point of a cell: u across (-1..1),
        // v along (-1 heel/back .. 1 toe/front). 'fill' is how far new snow has filled it (0 fresh .. 1 gone).
        static float Height(Kind kind, float u, float v, float fill, out float cover) => Height(kind, u, v, fill, out cover, out _, out _);
        // (tread: how much the surface is trodden flat; scorch: how much a bang blackened it)
        static float Height(Kind kind, float u, float v, float fill, out float cover, out float tread, out float scorch)
        {
            tread = scorch = 0;
            float grain = Mathf.PerlinNoise(u * 7.3f + (int)kind * 3.1f, v * 7.3f + 11) - .5f;
            float deep = Mathf.Pow(1 - fill, 1.3f), rim = (1 - fill) * (1 - fill);
            float h = 0; cover = 0;
            switch (kind)
            {
                case Kind.Foot: case Kind.Land: case Kind.Wet:
                {
                    // The semibot has no feet: each leg is a horn that narrows to a rounded tip. It goes into the snow tip
                    // first and leaves a round, funnel-shaped hole, a little long the way it was going, a lip of snow heaped
                    // round it (most behind, where the leg pushes off) and a short scrape behind where the tip is pulled out.
                    bool land = kind == Kind.Land;
                    // (fresh, the walls are steep and the lip crisp; as snow fills it the hole goes shallow and round)
                    float c = .05f, ax = (land ? .6f : .52f) * (1 + .25f * fill), by = (land ? .58f : .5f) * (1 + .2f * fill);
                    float x = u / ax, y = (v - c) / by;
                    float lump = Mathf.PerlinNoise(Mathf.Atan2(y, x) * 1.3f + 4 + (int)kind, 2.2f) - .5f;
                    float r = Mathf.Sqrt(x * x + y * y) + grain * .12f + lump * .22f;
                    float pit = Mathf.Clamp01(1 - r);
                    // a funnel with a rounded bottom (the tip is not sharp)
                    float sharp = Mathf.Lerp(.75f, .35f, fill);
                    float funnel = pit * pit * (3 - 2 * pit) * (1 - sharp) + Mathf.Sqrt(pit) * sharp;
                    h = -(land ? .095f : .065f) * deep * funnel;
                    float behind = Mathf.Clamp01(-y);
                    h += (land ? .02f : .014f) * rim * Mathf.Exp(-Mathf.Pow((r - 1.18f) / (land ? .3f : .26f), 2)) * (1 + .9f * behind) * Mathf.Clamp01(.55f + grain * 2.2f + lump);
                    // the snow the tip throws forward as it is pulled out: a few loose clumps in front of the hole
                    float ahead = Mathf.Clamp01(y) * Mathf.Exp(-u * u / .25f), clumps = Mathf.Clamp01((Mathf.PerlinNoise(u * 6.1f + 5, v * 6.1f + (int)kind) - .45f) * 4);
                    h += .009f * rim * ahead * clumps * Mathf.Exp(-Mathf.Pow((r - 1.6f) / .3f, 2));
                    // the scrape: a shallow groove dragged back and in towards the other leg, narrowing
                    float back = c - by * .85f, along = Mathf.Clamp01((back - v) / (back + .95f));
                    float gu = u + .32f * along;
                    float groove = Mathf.Exp(-Mathf.Pow(gu / (.34f * (1 - along) + .08f), 2)) * (1 - along) * Mathf.SmoothStep(0, 1, (back + .08f - v) / .16f);
                    h -= .016f * deep * groove;
                    // (the cut-out's edge, at half cover, lies where the lip has sunk back to the level snow)
                    cover = Mathf.Max(Mathf.Max(Mathf.Clamp01((1.75f - r) / .4f), Mathf.Clamp01(groove * 2.2f)), Mathf.Clamp01(ahead * clumps * 3) * Mathf.Clamp01((2.1f - r) / .3f));
                    if (kind == Kind.Wet) { h = 0; cover = Mathf.Clamp01((1.05f - r) / .2f) + .4f * Mathf.Clamp01(groove * 2); }
                    break;
                }
                case Kind.Scuff:
                {
                    // turning on the spot: the two legs' holes trodden over and over, round in a ring, the middle pressed
                    float r = Mathf.Sqrt(u * u + v * v) + grain * .2f, a = Mathf.Atan2(v, u);
                    float holes = 0;
                    for (int k = 0; k < 7; k++) { float b = k * .8976f + .5f * Mathf.Sin(k * 2.3f), d = .36f + .1f * Mathf.Sin(k * 1.7f); float dx = u - d * Mathf.Cos(b), dy = v - d * Mathf.Sin(b); holes = Mathf.Max(holes, Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dy * dy) / (.22f + .03f * Mathf.Sin(b * 3)))); }
                    h = -.010f * deep * Mathf.SmoothStep(0, 1, (.72f - r) / .4f) - .022f * deep * holes * holes * (3 - 2 * holes);
                    h += .007f * rim * Mathf.Exp(-Mathf.Pow((r - .8f) / .11f, 2)) * (1 + .5f * Mathf.Sin(a * 3));
                    cover = Mathf.Clamp01((1.15f - r) / .2f);
                    break;
                }
                case Kind.Slide: case Kind.Body: case Kind.Roll:
                {
                    // A furrow: one ribbon of quads laid along the path (Furrow), its section the same at every v in the
                    // middle of the cell, so that the pieces meet without a seam; its first piece takes the cell's start
                    // (v -1 .. -.3), where it rises out of the level snow, its last the end (.3 .. 1), where it runs out.
                    // A pressed trough, its sides soft, its spoil heaped in two low rims; the slide has the two legs'
                    // grooves in its floor, a quarter of a metre apart.
                    float ends = Mathf.SmoothStep(0, 1, (1 - Mathf.Abs(v)) / .6f);
                    float across = Mathf.Abs(u) + (Mathf.PerlinNoise(u * 5.1f + (int)kind, 3.7f) - .5f) * .04f;
                    // (2.30) A rolled lump presses a real trough: a flat packed floor as wide as the lump sits on the snow, walls
                    // that stand off it, and the snow it shoves aside heaped in two lit rims (it read as a faint pale strip).
                    float trough = kind == Kind.Roll ? Mathf.SmoothStep(0, 1, (.66f - across) / .2f) : Mathf.SmoothStep(0, 1, (.68f - across) / .45f);
                    float depth = kind == Kind.Slide ? .024f : kind == Kind.Body ? .034f : .045f;
                    h = -depth * deep * trough;
                    if (kind == Kind.Roll) h += .003f * deep * (Mathf.PerlinNoise(u * 9, v * 2 + 1.3f) - .5f) * trough;
                    h += (kind == Kind.Roll ? .016f : .011f) * rim * Mathf.Exp(-Mathf.Pow((across - (kind == Kind.Roll ? .8f : .79f)) / (kind == Kind.Roll ? .11f : .09f), 2))
                        * (kind == Kind.Roll ? .75f + .5f * Mathf.PerlinNoise(v * 3.1f + (u > 0 ? 7 : 0), 2.2f) : 1);
                    h *= ends;
                    if (kind == Kind.Roll) tread = .85f * trough * ends * (1 - fill);
                    cover = Mathf.Clamp01((1.08f - across) / .3f) * (Mathf.Abs(v) < 1 ? 1 : 0);
                    break;
                }
                case Kind.Dent:
                {
                    float r = Mathf.Sqrt(u * u + v * v) + grain * .05f;
                    h = -.05f * deep * Mathf.Sqrt(Mathf.Clamp01(1 - (r / .7f) * (r / .7f)));
                    h += .014f * rim * Mathf.Exp(-Mathf.Pow((r - .8f) / .09f, 2));
                    cover = Mathf.Clamp01((1.12f - r) / .14f);
                    break;
                }
                case Kind.Trod:
                {
                    // the snow a leg disturbs round its hole as it goes in and is pulled out: broken, flattened, its
                    // ripples and glints gone (what makes a trail read from afar), longer than wide, ragged
                    // The translucent edge follows the atlas, without screen-space dithering.
                    float r = Mathf.Sqrt(u * u * 1.15f * 1.6f + v * v * .85f * 1.2f) + (Mathf.PerlinNoise(u * 2.6f + 2, v * 2.6f + 5) - .5f) * .3f;
                    float blob = Mathf.SmoothStep(0, 1, (1f - r) / .62f);
                    float tail = Mathf.SmoothStep(0, 1, (1.75f - r) / .7f) * .19f;
                    h = -.003f * deep * blob;
                    tread = Mathf.Max(.9f * blob, .75f * Mathf.Clamp01(tail * 6)) * (1 - fill * .7f) * (.8f + .2f * Mathf.PerlinNoise(u * 6, v * 6 + 3));
                    cover = Mathf.Max(blob, tail) * (1 - fill * fill);
                    break;
                }
                case Kind.Tread:
                {
                    // where many feet went: the snow packed down, smoother and a little darker than the crust round it, gently
                    // uneven, its edge soft and irregular; the cells (larger than the 0.9 m they count) overlap and merge
                    float r = Mathf.Sqrt(u * u + v * v) + (Mathf.PerlinNoise(u * 1.7f + 7, v * 1.7f) - .5f) * .32f;
                    float blob = Mathf.SmoothStep(0, 1, (1.04f - r) / .58f);
                    float dips = Mathf.PerlinNoise(u * 5.3f + 1, v * 5.3f + 2) - .5f;
                    h = -(.005f + .004f * dips) * deep * blob;
                    tread = blob * (1 - fill) * (.72f + .12f * Mathf.PerlinNoise(u * 3, v * 3 + 9));
                    cover = blob * (1 - fill * fill);
                    break;
                }
                case Kind.Blast:
                {
                    // a bang in the snow: a round, shallow scorched dish, the soot thickest in its floor and thinning out
                    // softly past its rim; the snow it threw out lies in a faint low ring round it with a few loose clumps
                    float a = Mathf.Atan2(v, u), r = Mathf.Sqrt(u * u + v * v) + grain * .04f;
                    h = -.04f * deep * Mathf.SmoothStep(0, 1, Mathf.Clamp01(1 - r / .62f));
                    h += .006f * rim * Mathf.Exp(-Mathf.Pow((r - .74f) / .13f, 2)) * (.75f + .5f * Mathf.PerlinNoise(a * 1.6f + 3, 1));
                    float thrown = Mathf.Clamp01((Mathf.PerlinNoise(u * 8 + 4, v * 8) - .6f) * 4) * Mathf.Exp(-Mathf.Pow((r - .86f) / .1f, 2));
                    h += .005f * rim * thrown;
                    float soot = Mathf.Pow(Mathf.Clamp01(1 - r / .9f), 1.4f) * (.75f + .25f * Mathf.PerlinNoise(a * 2.2f + 9, r * 3)) * (.85f + .3f * Mathf.PerlinNoise(u * 4.3f + 9, v * 4.3f));
                    scorch = Mathf.Clamp01(soot) * (1 - fill);
                    cover = Mathf.Clamp01((1.02f - r) / .3f) * (1 - fill * fill);
                    break;
                }
                case Kind.Fallen:
                {
                    // a semibot thrown down on its back: the round body, the head above it, the two legs below
                    float body = 1 - Mathf.Sqrt(u * u / .36f + (v + .1f) * (v + .1f) / .2f) + grain * .05f, head = 1 - Mathf.Sqrt(u * u + (v - .62f) * (v - .62f)) / .26f;
                    float legs = -9; for (int s = -1; s <= 1; s += 2) legs = Mathf.Max(legs, 1 - Mathf.Sqrt((u - s * .3f) * (u - s * .3f) / .02f + (v + .72f) * (v + .72f) / .05f));
                    float press = Mathf.Max(Mathf.Max(Mathf.Sqrt(Mathf.Clamp01(body)), Mathf.Sqrt(Mathf.Clamp01(head)) * .85f), Mathf.Sqrt(Mathf.Clamp01(legs)) * .7f);
                    float edge = Mathf.Max(Mathf.Max(body, head), legs);
                    h = -.05f * deep * press + .012f * rim * Mathf.Exp(-Mathf.Pow((edge + .15f) / .1f, 2)) * (1 + grain);
                    cover = Mathf.Clamp01((edge + .35f) / .15f);
                    break;
                }
                case Kind.Run: case Kind.Kick:
                {
                    // (2.41) A sprint's leg goes in further forward and is dragged as it goes: the hole is long, deepest at
                    // the toe, its back wall a slope smeared out behind it, and the toe throws a fan of loose snow ahead.
                    // A take-off pushes the toe down hard and the snow back: a short deep toe-pit, the lip heaped behind.
                    bool kick = kind == Kind.Kick;
                    float c = kick ? .12f : .16f, ax = (kick ? .55f : .5f) * (1 + .25f * fill), by = (kick ? .5f : .56f) * (1 + .2f * fill);
                    float x = u / ax, y = (v - c) / by;
                    float lump = Mathf.PerlinNoise(Mathf.Atan2(y, x) * 1.3f + 4 + (int)kind, 2.2f) - .5f;
                    float r = Mathf.Sqrt(x * x + y * y) + grain * .12f + lump * .2f;
                    float pit = Mathf.Clamp01(1 - r);
                    float sharp = Mathf.Lerp(.75f, .35f, fill);
                    float funnel = pit * pit * (3 - 2 * pit) * (1 - sharp) + Mathf.Sqrt(pit) * sharp;
                    // deepest under the toe: the depth runs up from the heel to the front of the hole
                    float toe = Mathf.Clamp01((y + 1) * .5f);
                    h = -(kick ? .055f + .05f * toe : .045f + .04f * toe) * deep * funnel;
                    float behind = Mathf.Clamp01(-y);
                    h += (kick ? .022f : .012f) * rim * Mathf.Exp(-Mathf.Pow((r - 1.16f) / .28f, 2)) * (kick ? .5f + 1.6f * behind : 1 + .5f * behind) * Mathf.Clamp01(.55f + grain * 2.2f + lump);
                    // the smear: the back of the hole drawn out into a shallow slope (the leg slid on as it went in)
                    float smear = 0;
                    if (!kick)
                    {
                        float back = c - by, along = Mathf.Clamp01((back - v) / (back + .98f));
                        smear = Mathf.Exp(-Mathf.Pow(u / (.42f * (1 - .6f * along) + .05f), 2)) * (1 - along) * Mathf.SmoothStep(0, 1, (back + .25f - v) / .3f);
                        h -= .022f * deep * smear * (1 - along * .5f);
                    }
                    // the spray: loose clumps thrown out ahead of the toe (a sprint: a fan; a take-off: a few, behind)
                    float fan = kick ? Mathf.Clamp01(-y - .9f) * Mathf.Exp(-u * u / .2f) : Mathf.Clamp01(y - .7f) * Mathf.Exp(-u * u / (.18f + .25f * Mathf.Clamp01(y - 1)));
                    float clumps = Mathf.Clamp01((Mathf.PerlinNoise(u * 7.3f + 5, v * 7.3f + (int)kind) - .42f) * 4.5f);
                    float spray = fan * clumps * Mathf.Clamp01((kick ? 1.9f : 2.3f) - r);
                    h += (kick ? .008f : .011f) * rim * spray;
                    cover = Mathf.Max(Mathf.Max(Mathf.Clamp01((1.7f - r) / .4f), Mathf.Clamp01(smear * 2.4f)), Mathf.Clamp01(spray * 3));
                    break;
                }
                case Kind.Splash:
                {
                    // (2.41) A landing throws the snow out from under the feet: a broken ring of clumps and short streaks
                    // round them (the holes themselves are the Land marks inside it); nothing is drawn in the middle.
                    float a = Mathf.Atan2(v, u), r = Mathf.Sqrt(u * u + v * v) + grain * .06f;
                    float streak = Mathf.Clamp01((Mathf.PerlinNoise(a * 2.6f + 3, r * 2.2f) - .3f) * 2.2f);
                    float ring = Mathf.Exp(-Mathf.Pow((r - .72f) / .12f, 2)) * (.45f + .8f * streak);
                    float clumps = Mathf.Clamp01((Mathf.PerlinNoise(u * 9.1f + 2, v * 9.1f + 7) - .55f) * 5) * Mathf.Exp(-Mathf.Pow((r - .88f) / .1f, 2));
                    float dip = Mathf.Exp(-Mathf.Pow((r - .56f) / .07f, 2)) * (.5f + .5f * streak);
                    // (heaped higher than the other marks' lips and with a sharper groove inside, so the lamplit ring reads at night)
                    h = .022f * rim * ring + .017f * rim * clumps - .009f * deep * dip;
                    cover = Mathf.Clamp01((1.02f - r) / .12f) * Mathf.Clamp01((r - .45f) / .06f);
                    break;
                }
                case Kind.Blade:
                {
                    float cut = u + .06f * Mathf.Sin(v * 8) + .08f * grain;
                    h = -.004f * deep * Mathf.Exp(-30 * cut * cut) + .002f * rim * Mathf.Exp(-24 * (cut - .3f) * (cut - .3f));
                    cover = Mathf.Clamp01(Mathf.Exp(-6 * cut * cut) * 1.3f) * Mathf.SmoothStep(0, 1, (1 - Mathf.Abs(v)) / .2f);
                    break;
                }
            }
            // (lit, the mark is cut out at half cover and fills in by its relief alone: the cut lies on level snow)
            if (!(computing ? computingLit : litAtlas)) cover *= 1 - fill * fill * .9f;
            // Lit, only the snow that is pressed down or heaped up is drawn: where the mark is level with the snow round it
            // the snow itself shows (its own colour and light, whatever the ground's paint): no tile, no outline.
            else if (kind != Kind.Blade && kind != Kind.Tread && kind != Kind.Trod && kind != Kind.Blast) cover *= Mathf.Max(Mathf.Clamp01((Mathf.Abs(h) - .0012f) / .0018f), scorch);
            return h;
        }
        // The size of a cell on the ground (width, length, metres), for slopes in the relief map.
        static Vector2 CellSize(Kind kind) => kind switch
        {
            Kind.Foot or Kind.Land or Kind.Wet => new Vector2(FootWidth, FootLength),
            Kind.Scuff => new Vector2(.42f, .42f), Kind.Slide => new Vector2(SlideWidth, .5f), Kind.Body => new Vector2(BodyWidth, .5f),
            Kind.Roll => new Vector2(.4f, .4f), Kind.Dent => new Vector2(.5f, .5f), Kind.Tread => new Vector2(TreadSize, TreadSize),
            Kind.Blast => new Vector2(1.6f, 1.6f), Kind.Trod => new Vector2(.79f, .8f), Kind.Fallen => new Vector2(.75f, 1.35f),
            Kind.Run => new Vector2(FootWidth, FootLength * RunStretch), Kind.Kick => new Vector2(FootWidth, FootLength), Kind.Splash => new Vector2(1.2f, 1.2f), _ => new Vector2(.06f, .3f)
        };
        const float TreadSize = 1.45f;

        // (2.34.31) The atlas's pixels are pure arithmetic: they are worked out on a worker thread from the join's click
        // on (PrepareAhead), and the hall's build only makes the four textures from them. Without a ready result (no
        // click, a worker that failed) they are worked out here as before; the pixels are the same either way.
        sealed class Pixels { internal bool Lit; internal Color32[] Colour, Bumps, Shade, Facts; }
        static System.Threading.Tasks.Task<Pixels> ahead;
        internal static void PrepareAhead()
        {
            if (ahead != null) return;
            var standard = GraphicsSettings.currentRenderPipeline ? null : Shader.Find("Standard");
            bool lit = standard && standard.isSupported;
            var snow = NightLevels.PackedSnow.gamma;
            ahead = HallWork.Run(HallWork.Early, () => ComputeAtlas(lit, snow));
        }
        static Pixels TakeAhead(bool lit)
        {
            var task = ahead; ahead = null;
            if (task == null) return null;
            try { var p = task.Result; return p.Lit == lit ? p : null; }
            catch (Exception ex) { Debug.LogWarning("[Starlight Cabaret] Snow prints: the atlas is made here (" + (ex.InnerException ?? ex).Message + ")"); return null; }
        }
        static void MakeAtlas(bool lit, out Texture2D albedo, out Texture2D relief, out Texture2D data, out Texture2D shading)
        {
            int w = Columns * Cell, hgt = Stages * Cell;
            litAtlas = lit;
            var p = TakeAhead(lit) ?? ComputeAtlas(lit, NightLevels.PackedSnow.gamma);
            var colour = p.Colour; var bumps = p.Bumps; var shadePixels = p.Shade; var facts = p.Facts;
            HallHash.Pixels("snow prints atlas " + (lit ? "lit" : "plain"), colour, bumps, shadePixels, facts);
            MakeTextures(w, hgt, colour, bumps, shadePixels, facts, out albedo, out relief, out data, out shading);
        }
        // (Height reads whether the atlas is lit: while an atlas is worked out — on a worker from the click, before
        // MakeAtlas has set litAtlas — it reads the one being made, not the static)
        [ThreadStatic] static bool computing, computingLit;
        static Pixels ComputeAtlas(bool lit, Color snowGamma)
        {
            computing = true; computingLit = lit;
            try { return ComputeAtlasPixels(lit, snowGamma); }
            finally { computing = false; }
        }
        static Pixels ComputeAtlasPixels(bool lit, Color snowGamma)
        {
            int w = Columns * Cell, hgt = Stages * Cell;
            var colour = new Color32[w * hgt]; var bumps = lit ? new Color32[w * hgt] : null;
            var shadePixels = new Color32[w * hgt];
            // (for the SnowPrint shader: R pressed, G heaped, B trodden, A mark; the snow's own colour is the shader's)
            var facts = lit ? new Color32[w * hgt] : null;
            var heights = new float[(Cell + 2) * (Cell + 2)]; float[] covers = new float[Cell * Cell], treads = new float[Cell * Cell], scorches = new float[Cell * Cell];
            // Lit, the mark is the estate's own snow (the plain's, drifts' and embankment's colour, NightLevels.PackedSnow,
            // as VenueModel gives it to them), pressed: darker the deeper it goes (the light that does not get down into a
            // hole), a little brighter on the heaped lip. At its cut-out edge it is the snow round it, so it has no outline.
            var snow = lit ? snowGamma * .9f : new Color(.84f, .89f, .96f); snow.a = 1;
            var packed = lit ? snow * .66f : new Color(.55f, .62f, .74f); packed.a = 1; var wet = new Color(.16f, .17f, .19f);
            var sun = new Vector3(-.35f, .8f, -.45f).normalized;
            for (int k = 0; k < Kinds; k++)
            {
                var kind = (Kind)k; var size = CellSize(kind);
                for (int s = 0; s < Stages; s++)
                {
                    // (2.30: the last stage is filled to the top, level snow; the shader goes smoothly from one stage to the next)
                    float fill = s / (float)(Stages - 1);
                    for (int y = -1; y <= Cell; y++)
                    for (int x = -1; x <= Cell; x++)
                    {
                        // two texels of margin inside the cell: nothing bleeds into the next one at a distance
                        float u = ((x + .5f) / Cell * 2 - 1) * 1.08f, v = ((y + .5f) / Cell * 2 - 1) * 1.08f;
                        float h = Height(kind, u, v, fill, out float c, out float tr, out float sc);
                        heights[(y + 1) * (Cell + 2) + x + 1] = h;
                        if (x >= 0 && y >= 0 && x < Cell && y < Cell) { covers[y * Cell + x] = c; treads[y * Cell + x] = tr; scorches[y * Cell + x] = sc; }
                    }
                    for (int y = 0; y < Cell; y++)
                    for (int x = 0; x < Cell; x++)
                    {
                        float h = heights[(y + 1) * (Cell + 2) + x + 1];
                        float dx = (heights[(y + 1) * (Cell + 2) + x + 2] - heights[(y + 1) * (Cell + 2) + x]) / (2 * size.x / Cell * 1.08f);
                        float dy = (heights[(y + 2) * (Cell + 2) + x + 1] - heights[y * (Cell + 2) + x + 1]) / (2 * size.y / Cell * 1.08f);
                        var n = new Vector3(-dx, -dy, 1).normalized;
                        float c = covers[y * Cell + x];
                        bool edge = x < 2 || y < 2 || x >= Cell - 2 || y >= Cell - 2;
                        if (edge) c = 0;
                        float depth = Mathf.Clamp01(-h / .035f), raised = Mathf.Clamp01(h / .01f);
                        Color col;
                        if (kind == Kind.Wet) col = new Color(wet.r, wet.g, wet.b, .5f * c);
                        else if (kind == Kind.Blade) col = Color.Lerp(new Color(.13f, .27f, .40f), new Color(.77f, .89f, .95f), raised);
                        else if (lit) col = Color.Lerp(Color.Lerp(snow, packed, Mathf.Sqrt(depth)), snow * 1.12f, raised);
                        else col = Color.Lerp(Color.Lerp(snow, packed, depth * .8f), snow * 1.25f, raised * .5f);
                        if (!lit)
                        {
                            // no lights to shade it: the relief is drawn in, lit from the moon's side
                            float shade = Mathf.Clamp(Vector3.Dot(new Vector3(n.x, n.z, n.y), sun) / sun.y, .45f, 1.3f);
                            col = new Color(col.r * shade, col.g * shade, col.b * shade);
                            c *= Mathf.Clamp01(Mathf.Abs(shade - 1) * 2.2f + depth * .7f + .15f);
                        }
                        col.a = kind == Kind.Wet ? col.a : c * (kind == Kind.Blade && !lit ? .85f : 1);
                        int px = (s * Cell + y) * w + k * Cell + x;
                        float burnt = scorches[y * Cell + x];
                        if (burnt > 0) col = Color.Lerp(col, new Color(.16f, .15f, .15f, col.a), burnt * .8f);
                        colour[px] = col;
                        // The yard's light is baked into its floor. Blend just the shadow
                        // and raised lip over it so a mark keeps the light beneath it.
                        float slope = -.36f * n.x - .24f * n.y;
                        float tone = slope + .38f * raised - .50f * depth - .12f * treads[y * Cell + x] - .55f * burnt;
                        var tint = !Soft(kind) && tone > 0 ? new Color(.93f, .97f, 1f) : new Color(.15f, .23f, .38f);
                        tint.a = Soft(kind) ? c * treads[y * Cell + x] * (kind == Kind.Trod ? .115f : .26f)
                            : c * Mathf.Clamp(Mathf.Abs(tone), 0, .78f);
                        shadePixels[px] = tint;
                        if (facts != null)
                        {
                            // Loose powder around a single footprint or behind a ball is
                            // much less compacted than the path left by a crowd.
                            float packing = kind == Kind.Trod ? .2f : kind == Kind.Roll ? .75f : 1f;
                            facts[px] = new Color(kind == Kind.Blast ? Mathf.Clamp01(burnt) : Mathf.Clamp01(Mathf.Max(-h / .1f, burnt * .9f)), Mathf.Clamp01(h / .02f), treads[y * Cell + x] * packing, edge ? 0 : covers[y * Cell + x]);
                        }
                        if (bumps != null)
                        {
                            // (D3D11 reads a plain RGBA relief map as x = r*a, y = g)
                            var m = Vector3.Lerp(Vector3.forward, n, c > 0 ? 1 : 0).normalized;
                            bumps[px] = new Color(m.x * .5f + .5f, m.y * .5f + .5f, m.z * .5f + .5f, 1);
                        }
                    }
                }
            }
            return new Pixels { Lit = lit, Colour = colour, Bumps = bumps, Shade = shadePixels, Facts = facts };
        }
        static void MakeTextures(int w, int hgt, Color32[] colour, Color32[] bumps, Color32[] shadePixels, Color32[] facts, out Texture2D albedo, out Texture2D relief, out Texture2D data, out Texture2D shading)
        {
            albedo = new Texture2D(w, hgt, TextureFormat.RGBA32, true) { name = "Snow prints", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            albedo.SetPixels32(colour); albedo.Apply(true, true);
            shading = new Texture2D(w, hgt, TextureFormat.RGBA32, true) { name = "Snow print shading", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            shading.SetPixels32(shadePixels); shading.Apply(true, true);
            relief = data = null;
            if (facts != null)
            {
                data = new Texture2D(w, hgt, TextureFormat.RGBA32, true, true) { name = "Snow prints (pressed, heaped, trodden, mark)", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
                data.SetPixels32(facts); data.Apply(true, true);
            }
            if (bumps != null)
            {
                relief = new Texture2D(w, hgt, TextureFormat.RGBA32, true, true) { name = "Snow prints relief", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
                relief.SetPixels32(bumps); relief.Apply(true, true);
            }
        }

        // ---------------------------------------------------------------- the ground
        internal enum Ground { None, Snow, Ice, Hard }
        static readonly RaycastHit[] hits = new RaycastHit[12];
        // Characters never support a print. Props such as a loose plank
        // intercept the step, even when the ground is just below their tops.
        static bool Footing(Collider c) => !c.attachedRigidbody || NativeProps.CoversGround(c);
        internal Ground Under(Vector3 at, out Vector3 point, out Vector3 normal)
        {
            var ground = SupportAt(at, out var hit);
            point = ground == Ground.None ? at : hit.point;
            normal = ground == Ground.None ? Vector3.up : Smooth(hit);
            return ground;
        }

        // The clearance test only needs the actual hit, not interpolated mesh normals.
        Ground SupportAt(Vector3 at, out RaycastHit contact)
        {
            int count = Physics.RaycastNonAlloc(at + Vector3.up * .45f, Vector3.down, hits, 1.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            contact = default;
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance >= nearest || !Footing(hit.collider)) continue;
                nearest = hit.distance;
                contact = hit;
            }
            return nearest == float.MaxValue ? Ground.None : Surface(contact.collider, contact.point);
        }

        Ground Surface(Collider found, Vector3 point)
        {
            if (!found) return Ground.None;
            var ground = found.GetComponent<CabaretGround>();
            if (!ground) return Ground.Hard;
            var type = ground.At(point);
            if (type == Materials.Type.Ice) return Ground.Ice;
            if (type != Materials.Type.Snow) return Ground.Hard;
            if (venue && ExposedWalk(venue.InverseTransformPoint(point))) return Ground.Hard;
            if (Places.OnGrottoFloor(point) || Melted(point) || UnderTrim(point)) return Ground.Hard;
            if (Covered(point)) { CoveredRefused++; return Ground.Hard; }
            return Ground.Snow;
        }

        // Some hard paving and the bases of the arcade and outbuildings
        // are drawn over a continuous snow collider. Index their actual
        // triangles once. Only the part above the snow at this step counts.
        readonly Dictionary<long, List<(Vector3 a, Vector3 b, Vector3 c, float inv)>> trim =
            new Dictionary<long, List<(Vector3, Vector3, Vector3, float)>>();
        bool trimReady;
        void IndexTrim()
        {
            trimReady = true;
            foreach (var filter in venue.GetComponentsInChildren<MeshFilter>(true))
            {
                string paint;
                string secondPaint = null;
                switch (filter.name)
                {
                    case "18 | Snow court and lantern walks": paint = "Apron stone"; secondPaint = "TileB"; break;
                    case "Noel Express permanent way": paint = "TileB"; break;
                    case "Blue ice arcade":
                    case "Place wagon building":
                    case "Place lodge building":
                    case "Place greenhouse building":
                    case "Place belfry building":
                    case "Grounds FirewoodStack": paint = null; break;
                    default: continue;
                }
                var mesh = filter.sharedMesh;
                if (!mesh || !mesh.isReadable || !filter.TryGetComponent<MeshRenderer>(out var renderer)) continue;
                var paints = renderer.sharedMaterials;
                var vertices = mesh.vertices;
                var matrix = filter.transform.localToWorldMatrix;
                for (int s = 0; s < mesh.subMeshCount && s < paints.Length; ++s)
                {
                    // The octagonal star beacon base extends past its box.
                    if (paint != null)
                    {
                        if (!paints[s]) continue;
                        string name = paints[s].name;
                        if (name != paint && name != secondPaint) continue;
                    }
                    var indices = mesh.GetTriangles(s);
                    for (int j = 0; j < indices.Length; j += 3)
                    {
                        var a = matrix.MultiplyPoint3x4(vertices[indices[j]]);
                        var b = matrix.MultiplyPoint3x4(vertices[indices[j + 1]]);
                        var c = matrix.MultiplyPoint3x4(vertices[indices[j + 2]]);
                        float det = (b.x - a.x) * (c.z - a.z) - (b.z - a.z) * (c.x - a.x);
                        if (Mathf.Abs(det) < .000001f) continue;
                        var lo = Vector3.Min(a, Vector3.Min(b, c));
                        var hi = Vector3.Max(a, Vector3.Max(b, c));
                        for (int x = Mathf.FloorToInt(lo.x * 4); x <= Mathf.FloorToInt(hi.x * 4); ++x)
                        for (int z = Mathf.FloorToInt(lo.z * 4); z <= Mathf.FloorToInt(hi.z * 4); ++z)
                        {
                            long key = CellKey(x, z);
                            if (!trim.TryGetValue(key, out var faces)) trim[key] = faces = new List<(Vector3, Vector3, Vector3, float)>();
                            faces.Add((a, b - a, c - a, 1f / det));
                        }
                    }
                }
            }
        }

        bool NearTrim(Vector3 p, float width, float length)
        {
            float radius = (width + length) * .5f;
            for (int x = Mathf.FloorToInt((p.x - radius) * 4); x <= Mathf.FloorToInt((p.x + radius) * 4); ++x)
            for (int z = Mathf.FloorToInt((p.z - radius) * 4); z <= Mathf.FloorToInt((p.z + radius) * 4); ++z)
                if (trim.ContainsKey(CellKey(x, z))) return true;
            return false;
        }

        bool UnderTrim(Vector3 point)
        {
            if (!trimReady && venue) IndexTrim();
            if (!trim.TryGetValue(CellKey(Mathf.FloorToInt(point.x * 4), Mathf.FloorToInt(point.z * 4)), out var faces)) return false;
            foreach (var face in faces)
            {
                var delta = point - face.a;
                float u = (delta.x * face.c.z - delta.z * face.c.x) * face.inv;
                if (u < 0 || u > 1) continue;
                float v = (face.b.x * delta.z - face.b.z * delta.x) * face.inv;
                if (v < 0 || u + v > 1) continue;
                float above = u * face.b.y + v * face.c.y - delta.y;
                if (above > .001f && above < .24f) return true;
            }
            return false;
        }

        // Intersect the edge's parameter interval with the three barycentric
        // half-planes and the same height band as UnderTrim. This also catches
        // a paving corner entirely between two rays on a flat slab.
        bool CrossesTrim(Vector3 a, Vector3 b)
        {
            static bool Clip(float from, float to, ref float enter, ref float exit)
            {
                if (from < 0 && to < 0) return false;
                if (from < 0) enter = Mathf.Max(enter, from / (from - to));
                if (to < 0) exit = Mathf.Min(exit, from / (from - to));
                return enter <= exit;
            }

            var lo = Vector3.Min(a, b);
            var hi = Vector3.Max(a, b);
            for (int x = Mathf.FloorToInt(lo.x * 4); x <= Mathf.FloorToInt(hi.x * 4); ++x)
            for (int z = Mathf.FloorToInt(lo.z * 4); z <= Mathf.FloorToInt(hi.z * 4); ++z)
            {
                if (!trim.TryGetValue(CellKey(x, z), out var faces)) continue;
                foreach (var face in faces)
                {
                    var p = a - face.a; var q = b - face.a;
                    float enter = 0, exit = 1;
                    float u = (p.x * face.c.z - p.z * face.c.x) * face.inv;
                    float v = (q.x * face.c.z - q.z * face.c.x) * face.inv;
                    if (!Clip(u, v, ref enter, ref exit)) continue;
                    float s = (face.b.x * p.z - face.b.z * p.x) * face.inv;
                    float t = (face.b.x * q.z - face.b.z * q.x) * face.inv;
                    if (!Clip(s, t, ref enter, ref exit) || !Clip(1 - u - s, 1 - v - t, ref enter, ref exit)) continue;
                    float ha = u * face.b.y + s * face.c.y - p.y;
                    float hb = v * face.b.y + t * face.c.y - q.y;
                    if (Clip(ha - .001f, hb - .001f, ref enter, ref exit) &&
                        Clip(.24f - ha, .24f - hb, ref enter, ref exit)) return true;
                }
            }
            return false;
        }

        // Match the top of each run of paving, including the joints
        // between tiles. A bank which overtops the path is still snow.
        static bool ExposedWalk(Vector3 p)
        {
            if (p.y < -.001f || p.y > .065f) return false;
            if (p.y < .027f && OnPaving(p)) return true;
            if (p.y < .0435f && Mathf.Abs(p.x) < 8.475f && p.z > -21.36f && p.z < -19.96f) return true;
            return (p.x > 25.745f && p.x < 28.295f && p.z > -52.847f && p.z < -14.433f && p.y < .06f)
                || (p.x > 13.615f && p.x < 26.295f && p.z > -21.065f && p.z < -19.615f);
        }

        // The courtyard's paved walks lie in its snow slab: three north–south lanes and a cross walk.
        internal static bool OnPaving(Vector3 local)
        {
            float lane = Mathf.Min(Mathf.Abs(local.x), Mathf.Abs(Mathf.Abs(local.x) - 9f));
            return (lane < .86f && local.z < -14.04f && local.z > -26.63f) ||
                   (Mathf.Abs(local.x) < 8.47f && local.z < -19.96f && local.z > -21.36f);
        }

        // (2.41) Snow lies only where snow falls: under a roof, a canopy, a shed or a bridge (something solid overhead that is
        // about 2 m across or more: straight up and at five of eight points 0.9 m round) the ground keeps no mark, whatever
        // the collider under it says. A table, a lamp's head, a bough or a plank overhead does not count. Looked up once per
        // half-metre cell and storey, kept (the estate does not move; a few thousand cells at most).
        readonly Dictionary<long, bool> covered = new Dictionary<long, bool>();
        static readonly RaycastHit[] overhead = new RaycastHit[8];
        internal static int CoveredRefused, CoverLooks;
        internal static readonly Vector3[] CoverRound = { new Vector3(.9f, 0, 0), new Vector3(.64f, 0, .64f), new Vector3(0, 0, .9f), new Vector3(-.64f, 0, .64f), new Vector3(-.9f, 0, 0), new Vector3(-.64f, 0, -.64f), new Vector3(0, 0, -.9f), new Vector3(.64f, 0, -.64f) };
        // (2.41) for the snowball prompt: is the ground under a body roofed over
        internal static bool UnderRoof(Vector3 body)
        {
            var p = Instance;
            if (!p) return false;
            int n = Physics.RaycastNonAlloc(body + Vector3.up * .2f, Vector3.down, hits, 2.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue; var at = body;
            for (int i = 0; i < n; i++) if (hits[i].distance < nearest && !hits[i].collider.attachedRigidbody && !hits[i].collider.GetComponentInParent<PlayerAvatar>()) { nearest = hits[i].distance; at = hits[i].point; }
            return p.Covered(at);
        }
        // (2.41) THE rule, shared with the world: Server/data/snow_roofs.json, the half-metre cells (venue frame, x and z
        // times 2, floored) of snow that lies under a roof, each with its snow's height. The world (snow.rs, Map::roofed)
        // refuses to pack or grow snow in the same cells. Generated in game from CoveredLive below by the probe's steps
        // "audit" mode (it writes snow_roofs.json); regenerate it when a roof or the snow under one changes.
        static Dictionary<long, List<float>> roofData; static bool roofDataTried;
        internal static int RoofDataCells => roofData?.Count ?? -1;
        internal bool Covered(Vector3 point)
        {
            if (!roofDataTried)
            {
                roofDataTried = true;
                try
                {
                    using var stream = typeof(SnowPrints).Assembly.GetManifestResourceStream("SnowRoofs.json");
                    if (stream != null)
                    {
                        using var reader = new System.IO.StreamReader(stream);
                        var d = JObject.Parse(reader.ReadToEnd()); roofData = new Dictionary<long, List<float>>();
                        foreach (var c in (JArray)d["cells"])
                        {
                            long k = CellKey((int)c[0], (int)c[1]);
                            if (!roofData.TryGetValue(k, out var ys)) roofData[k] = ys = new List<float>(1);
                            ys.Add((float)c[2]);
                        }
                    }
                }
                catch (Exception e) { roofData = null; Debug.LogWarning("[Starlight Cabaret] snow roofs not read: " + e.Message); }
            }
            if (roofData == null || !venue) return false;
            var l = venue.InverseTransformPoint(point);
            if (!roofData.TryGetValue(CellKey(Mathf.FloorToInt(l.x * 2), Mathf.FloorToInt(l.z * 2)), out var heights)) return false;
            foreach (float y in heights) if (Mathf.Abs(l.y - y) < RoofReach) return true;
            return false;
        }
        // (how far above or below the cell's snow a point still counts as on it: the same in snow.rs)
        internal const float RoofReach = .75f;
        // The live test the data is made from (colliders overhead, and the roofs that are only drawn).
        internal bool CoveredLive(Vector3 point)
        {
            int ix = Mathf.FloorToInt(point.x * 2), iz = Mathf.FloorToInt(point.z * 2), iy = Mathf.FloorToInt(point.y / 2.5f);
            long key = ((long)(ix & 0xFFFFF) << 40) | ((long)(iz & 0xFFFFF) << 20) | (long)(iy & 0xFFFFF);
            if (covered.TryGetValue(key, out bool on)) return on;
            if (covered.Count > 40000) covered.Clear();
            var at = new Vector3((ix + .5f) * .5f, point.y, (iz + .5f) * .5f);
            on = false;
            if (Roofed(at))
            {
                int round = 0;
                foreach (var d in CoverRound) if (Roofed(at + d)) round++;
                on = round >= 5;
            }
            if (!on && Sheltered(at))
            {
                int round = 0;
                foreach (var d in CoverRound) if (Sheltered(at + d)) round++;
                on = round >= 5;
            }
            covered[key] = on; CoverLooks++;
            return on;
        }

        // (2.41) The roofs that are only drawn (no collider: a ray cannot find them), found by the snow audit: the line's
        // lantern snow shed or the snow tunnel in its place (one of the two is there), the south wing's eaves over the courtyard's edge, the station canopy, the lodge's and the
        // greenhouse's buildings and the wrecked boxcar. Their faces that look up or down (not walls) are laid onto a half-metre
        // grid seen from above, each cell keeping the heights of the faces over it; sheltered under any face 1-14 m over the snow.
        static readonly string[] DrawnRoofs = { "Lantern snow shed", "Tunnel roof snow", "15 | South wing architecture", "32 | Station canopy and clock tower", "Place lodge building", "Place greenhouse building", "Grounds BoxcarWreck" };
        readonly Dictionary<long, List<float>> roofCells = new Dictionary<long, List<float>>();
        int roofsFound; float nextRoofLook; int roofLooks;
        internal static int ShelterCells;
        static long CellKey(int ix, int iz) => ((long)ix << 32) ^ (uint)iz;
        bool Sheltered(Vector3 at)
        {
            if (roofsFound < DrawnRoofs.Length && Time.time >= nextRoofLook && roofLooks < 12) FindRoofs();
            if (!roofCells.TryGetValue(CellKey(Mathf.FloorToInt(at.x * 2), Mathf.FloorToInt(at.z * 2)), out var ys)) return false;
            // (a building's own floor, step or skirt lies in the same cell as its roof: any face 1-14 m over the snow counts)
            foreach (float y in ys) if (y > at.y + 1f && y < at.y + 14f) return true;
            return false;
        }
        static readonly List<Vector3> roofVerts = new List<Vector3>(); static readonly List<int> roofTris = new List<int>();
        void FindRoofs()
        {
            nextRoofLook = Time.time + 10; roofLooks++;
            int found = 0; roofCells.Clear();
            foreach (var mf in FindObjectsOfType<MeshFilter>())
            {
                if (!mf || Array.IndexOf(DrawnRoofs, mf.name) < 0 || !mf.sharedMesh || !mf.sharedMesh.isReadable) continue;
                found++;
                var m = mf.sharedMesh; var tf = mf.transform;
                m.GetVertices(roofVerts);
                for (int v = 0; v < roofVerts.Count; v++) roofVerts[v] = tf.TransformPoint(roofVerts[v]);
                for (int sub = 0; sub < m.subMeshCount; sub++)
                {
                    m.GetTriangles(roofTris, sub);
                    for (int t = 0; t + 2 < roofTris.Count; t += 3) LayRoof(roofVerts[roofTris[t]], roofVerts[roofTris[t + 1]], roofVerts[roofTris[t + 2]]);
                }
            }
            if (found != roofsFound) covered.Clear();
            roofsFound = found; ShelterCells = roofCells.Count;
        }
        void LayRoof(Vector3 a, Vector3 b, Vector3 c)
        {
            var n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-8f || Mathf.Abs(n.normalized.y) < .35f) return;
            int x0 = Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) * 2), x1 = Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) * 2);
            int z0 = Mathf.FloorToInt(Mathf.Min(a.z, Mathf.Min(b.z, c.z)) * 2), z1 = Mathf.FloorToInt(Mathf.Max(a.z, Mathf.Max(b.z, c.z)) * 2);
            if ((x1 - x0 + 1) * (z1 - z0 + 1) > 40000) return;
            float low = Mathf.Min(a.y, Mathf.Min(b.y, c.y));
            for (int ix = x0; ix <= x1; ix++)
            for (int iz = z0; iz <= z1; iz++)
            {
                // the cell's middle inside the triangle (seen from above), or a corner of the triangle inside the cell
                float px = (ix + .5f) * .5f, pz = (iz + .5f) * .5f;
                if (!(x0 == x1 || z0 == z1) && !Inside(px, pz, a, b, c)) continue;
                long k = CellKey(ix, iz);
                if (!roofCells.TryGetValue(k, out var ys)) roofCells[k] = ys = new List<float>(2);
                bool near = false; foreach (float y in ys) if (Mathf.Abs(y - low) < .5f) { near = true; break; }
                if (!near && ys.Count < 8) ys.Add(low);
            }
        }
        static bool Inside(float px, float pz, Vector3 a, Vector3 b, Vector3 c)
        {
            float d1 = (px - b.x) * (a.z - b.z) - (a.x - b.x) * (pz - b.z), d2 = (px - c.x) * (b.z - c.z) - (b.x - c.x) * (pz - c.z), d3 = (px - a.x) * (c.z - a.z) - (c.x - a.x) * (pz - a.z);
            return !((d1 < 0 || d2 < 0 || d3 < 0) && (d1 > 0 || d2 > 0 || d3 > 0));
        }
        static bool Roofed(Vector3 at)
        {
            int n = Physics.RaycastNonAlloc(at + Vector3.up * .6f, Vector3.up, overhead, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = overhead[i].collider;
                if (!c || c.attachedRigidbody || c.GetComponentInParent<PlayerAvatar>() || c.GetComponentInParent<NativeGuestView>()) continue;
                return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- marks
        // How far a mark stands off the snow it lies on (it is drawn over it, the relief does the pressing in).
        const float Lift = .012f;
        static readonly Vector3[] cv = new Vector3[4], cn = new Vector3[4];
        // Probe along the mark's normal. Reject a corner over the edge of a bank or where it
        // is more than 'most' off the mark's plane (a step, a wall foot): such a mark is not made.
        bool Settle(Vector3 at, Vector3 normal, float most, out Vector3 point, out Vector3 n, bool snowOnly = true)
        {
            point = at; n = normal;
            int count = Physics.RaycastNonAlloc(at + normal * .3f, -normal, hits, .3f + most, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue; Collider found = null;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance >= nearest || !Footing(hit.collider)) continue;
                nearest = hit.distance; found = hit.collider; point = hit.point; n = Smooth(hit);
            }
            return Mathf.Abs(nearest - .3f) <= most && n.y > .45f && (!snowOnly || Surface(found, point) == Ground.Snow);
        }
        // The snow's own (smooth) normal at a hit, as the snow is lit, not its triangle's: the marks are lit as the snow
        // round them, with no facet showing at their edge on a dune or a bank. (A mesh whose normals cannot be read: the
        // triangle's.)
        static readonly Dictionary<Mesh, (Vector3[] n, int[] t)> shapes = new Dictionary<Mesh, (Vector3[], int[])>();
        internal static int SmoothHits, FlatHits;
        static Vector3 Smooth(in RaycastHit hit)
        {
            if (hit.collider is MeshCollider mc && mc.sharedMesh && hit.triangleIndex >= 0)
            {
                var mesh = mc.sharedMesh;
                if (!shapes.TryGetValue(mesh, out var s))
                {
                    s = mesh.isReadable && mesh.vertexCount > 0 ? (mesh.normals, mesh.triangles) : (null, null);
                    if (s.n != null && s.n.Length != mesh.vertexCount) s = (null, null);
                    shapes[mesh] = s;
                }
                int k = hit.triangleIndex * 3;
                if (s.n != null && k + 2 < s.t.Length)
                {
                    var b = hit.barycentricCoordinate;
                    var n = mc.transform.TransformDirection(s.n[s.t[k]] * b.x + s.n[s.t[k + 1]] * b.y + s.n[s.t[k + 2]] * b.z).normalized;
                    if (Vector3.Dot(n, hit.normal) > .8f) { SmoothHits++; return n; }
                }
            }
            FlatHits++;
            return hit.normal;
        }

        // Return the refusal reason or -1 for a supported quad. Use the original tolerances on a
        // full mark. Smaller patches must stay close to the foot's plane and cannot span a bulge.
        int ProjectMark(Vector3 point, Vector3 normal, Vector3 hl, Vector3 hw, float size, bool snowOnly,
                        bool clipped, out Vector3 plane, out float value, Vector3 offset = default)
        {
            plane = normal;
            value = 0;
            float most = clipped ? .025f : .03f + .25f * size;
            // Form partial corners relative to the footfall before adding world
            // coordinates. A quarter ending at the footfall must hit that same
            // triangle even when the two yaw rotations round differently.
            var c = clipped ? offset : point;
            cv[0] = c - hl - hw; cv[1] = c + hl - hw;
            cv[2] = c + hl + hw; cv[3] = c - hl + hw;
            for (int j = 0; j < 4; j++)
            {
                var probe = clipped ? point + cv[j] : cv[j];
                if (!Settle(probe, normal, most, out cv[j], out cn[j], snowOnly)) return 0;
            }
            // (over a drift's crest or a bank's edge the snow folds under the quad: its two triangles would stand off it. The
            // dunes' smooth normals swing 20-40 degrees within a foot without any fold, so only a sharp turn refuses here;
            // whether the quad really lies on the snow is told by its middle and the middles of its edges below)
            for (int j = 0; j < 4; j++) if (Vector3.Dot(cn[j], normal) < .8f) { value = Vector3.Dot(cn[j], normal); return 1; }
            // (the snow's smooth normals turn gently even over a sharp crest: the corners themselves must lie near one plane)
            float flatness = .02f + .06f * size;
            // (the corners must lie near one plane: the plane they themselves span, not the one of the triangle under the
            // middle, which on faceted ground tilts away from the snow a hand's width off)
            plane = Vector3.Cross(cv[2] - cv[0], cv[3] - cv[1]).normalized; if (Vector3.Dot(plane, normal) < 0) plane = -plane;
            var centre = (cv[0] + cv[1] + cv[2] + cv[3]) * .25f;
            for (int j = 0; j < 4; j++) if (Mathf.Abs(Vector3.Dot(cv[j] - centre, plane)) > flatness * .5f) { value = Vector3.Dot(cv[j] - centre, plane); return 2; }
            if (Vector3.Dot(plane, normal) < .8f) { value = Vector3.Dot(plane, normal); return 2; }
            // (the snow under the quad's middle and its edges' middles: a crest under it would bury the mark, a hollow
            // leave it standing off the snow)
            float room = !clipped ? .008f + .035f * size : .012f;
            if (!Fits(plane, room, snowOnly || size > .5f, snowOnly) || (clipped && bulge > room)) { value = -1; return 1; }
            return -1;
        }

        const float BootLift = Lift + .003f;
        static readonly Collider[] contacts = new Collider[16];

        // Test the actual two triangles after lift. A supported center and four
        // corners can still bridge a dip or cut through a narrow crest. Check
        // vertically, just as a step would, so a tilted ray cannot see past a lip.
        bool SupportedPrint(Vector3 normal, Vector3 plane, float width, float length, float drawLift = BootLift, bool canInset = true)
        {
            var lift = plane * (bulge + drawLift);
            var middle = (cv[0] + cv[2]) * .5f + lift;
            var rotation = Quaternion.LookRotation(cv[1] - cv[0], plane);
            var half = new Vector3(width * .5f, .009f, length * .5f);
            int count = Physics.OverlapBoxNonAlloc(middle, half, contacts, rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == contacts.Length) return false;
            // A thin wall may pass between samples. Two snowy meshes meeting
            // at the edge of a drift are fine when the whole sole is supported.
            for (int i = 0; i < count; ++i)
            {
                var c = contacts[i];
                if (!Footing(c)) continue;
                var ground = c.GetComponent<CabaretGround>();
                if (!ground || ground.At(middle) != Materials.Type.Snow) return false;
            }
            // Only a level slab can take the short path. A flat creek mesh
            // can still have a narrow raised lip between its four corners.
            if (SupportAt(middle, out var centerHit) != Ground.Snow) return false;
            bool flat = normal.y > .99999f && plane.y > .99999f && bulge < .0001f &&
                centerHit.collider is BoxCollider;
            for (int j = 0; flat && j < 4; ++j)
                flat = cn[j].y > .99999f && Mathf.Abs(cv[j].y - cv[0].y) < .0001f;
            // If neither face of a thin slab around the tread touches the
            // terrain, only a sparse interior check is needed. Keep the dense
            // grid where a lip rises into the mark or a hollow opens below it.
            bool smooth = count == 0 && bulge < .005f &&
                !Physics.CheckBox(middle - plane * .03f, half, rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            // A slot between coplanar boxes can be narrower than the sampling
            // grid. Keep a level impression on a single convex support. Test
            // the ground band too, so a flush strip of wood cannot hide just
            // below the lifted quad.
            // Remember the original support even if a neighbouring snow
            // box is returned before a dry one in the overlap query.
            bool slab = flat, boundary = false;
            half.y = .014f;
            int below = Physics.OverlapBoxNonAlloc(middle - lift, half, contacts, rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (below == contacts.Length) return false;
            for (int i = 0; i < below; ++i)
            {
                var c = contacts[i];
                if (c == centerHit.collider || !Footing(c)) continue;
                if (c is MeshCollider)
                {
                    var surface = c.GetComponent<CabaretGround>();
                    // The road and the snow partly overlap in height.
                    // A vertical sample decides which one is exposed.
                    if (!surface || surface.At(middle) != Materials.Type.Snow) boundary = true;
                }
                if (slab && c is BoxCollider && Mathf.Abs(c.bounds.max.y - centerHit.point.y) < .001f)
                {
                    var surface = c.GetComponent<CabaretGround>();
                    if (!surface || surface.At(middle) != Materials.Type.Snow ||
                        !centerHit.collider.bounds.Intersects(c.bounds)) return false;
                }
                smooth = flat = false;
            }
            if (CrossesCover(lift)) return false;
            bool nearTrim = NearTrim(middle, width, length);
            int steps = boundary ? 20 : nearTrim ? 10 : flat ? 2 : smooth ? 4 : 10;
            var a = cv[0] + lift;
            var diagonal = cv[2] - cv[0];
            var toe = cv[1] - cv[0];
            var heel = cv[3] - cv[0];
            for (int i = 1; i < steps; i++)
            for (int j = 1; j < steps; j++)
            {
                var p = a + (diagonal * Mathf.Min(i, j) + (j > i ? toe : heel) * Mathf.Abs(i - j)) / steps;
                if (!SupportedPoint(p, normal, out _)) return false;
            }

            var previous = a;
            if (!SupportedPoint(previous, normal, out var last)) return false;
            for (int side = 0; side < 4; ++side)
            {
                var start = cv[side] + lift;
                var end = cv[(side + 1) % 4] + lift;
                for (int k = 1; k <= steps; ++k)
                {
                    var p = k == steps ? end : Vector3.LerpUnclamped(start, end, (float)k / steps);
                    if (!SupportedPoint(p, normal, out var hit)) return false;
                    if ((nearTrim || below > 1) && !SupportedRim(previous, last, p, hit, normal, nearTrim))
                    {
                        // Only the rim failed. Inset once around the same
                        // diagonal midpoint before trying a half-sized patch.
                        // Recheck both lifted triangles at the new size.
                        float narrow = Mathf.Min(width, length);
                        if (!canInset || drawLift != BootLift || narrow < .08f) return false;
                        float scale = 1f - 2 * .004f / narrow;
                        var centre = (cv[0] + cv[2]) * .5f;
                        for (int n = 0; n < 4; ++n) cv[n] = centre + (cv[n] - centre) * scale;
                        return SupportedPrint(normal, plane, width * scale, length * scale, drawLift, false);
                    }
                    previous = p;
                    last = hit;
                }
            }
            return true;
        }

        // The contact grid can straddle a sliver of dry floor between two
        // triangles. Bisect only those rim intervals where the support changes.
        // On a single planar face the ground is linear, but a decorative bevel
        // can still cut across it. Test that segment against the trim directly.
        bool SupportedRim(Vector3 a, in RaycastHit first, Vector3 b, in RaycastHit last, Vector3 normal, bool nearTrim)
        {
            if (first.collider == last.collider && first.triangleIndex == last.triangleIndex)
                return !nearTrim || !CrossesTrim(first.point, last.point);
            if ((b - a).sqrMagnitude <= .0005f * .0005f) return true;
            var mid = (a + b) * .5f;
            if (!SupportedPoint(mid, normal, out var hit)) return false;
            return SupportedRim(a, first, mid, hit, normal, nearTrim) &&
                   SupportedRim(mid, hit, b, last, normal, nearTrim);
        }

        bool SupportedPoint(Vector3 p, Vector3 normal, out RaycastHit hit)
        {
            if (SupportAt(p, out hit) != Ground.Snow) return false;
            float gap = Vector3.Dot(p - hit.point, normal);
            return gap >= .005f && gap <= .032f;
        }

        // A rotated toe can enter a roof cell between two samples. Check
        // all half-metre cells in the tread bounds, at the step's storey.
        bool CrossesCover(Vector3 lift)
        {
            if (!venue || roofData == null) return false;
            var lo = venue.InverseTransformPoint(cv[0] + lift);
            var hi = lo;
            for (int j = 1; j < 4; ++j)
            {
                var p = venue.InverseTransformPoint(cv[j] + lift);
                lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p);
            }
            for (int x = Mathf.FloorToInt(lo.x * 2); x <= Mathf.FloorToInt(hi.x * 2); ++x)
            for (int z = Mathf.FloorToInt(lo.z * 2); z <= Mathf.FloorToInt(hi.z * 2); ++z)
            {
                if (!roofData.TryGetValue(CellKey(x, z), out var heights)) continue;
                foreach (float y in heights)
                    if (lo.y < y + RoofReach && hi.y > y - RoofReach) return true;
            }
            return false;
        }

        // At a crest only part of the foot presses into the bank. Fit a smaller impression
        // with its whole rounded lip, first around the contact, then to either side, toe or heel,
        // finally a quarter. Offsets are in half widths and half lengths, sizes in whole ones.
        static readonly (float x, float z, float width, float length)[] PartialSoles =
        {
            (0, 0, .75f, .75f),
            (-.375f, 0, .375f, .75f), (.375f, 0, .375f, .75f), (0, -.375f, .75f, .375f), (0, .375f, .75f, .375f),
            (-.375f, -.375f, .375f, .375f), (.375f, -.375f, .375f, .375f),
            (-.375f, .375f, .375f, .375f), (.375f, .375f, .375f, .375f),
            (0, 0, .24f, .24f)
        };
        bool PartialSole(Vector3 point, Vector3 normal, Vector3 f, Vector3 r, float width, float length, out Vector3 plane)
        {
            plane = normal;
            var contact = Under(point, out var anchor, out _);
            float delta = Mathf.Abs(point.y - anchor.y);
            // A second ray from the planted position can catch a raised
            // edge beside it. Each patch still needs its own snow support.
            if (delta > .04f || (contact != Ground.Snow && delta < .0001f)) return false;
            foreach (var a in PartialSoles)
            {
                var offset = f * (a.z * length * .5f) + r * (a.x * width * .5f);
                float w = width * a.width, l = length * a.length;
                if (ProjectMark(point, normal, f * (l * .5f), r * (w * .5f), Mathf.Max(w, l), true, true, out plane, out _, offset) < 0 &&
                    SupportedPrint(normal, plane, w, l)) return true;
            }
            // At a seam, a ray along an averaged normal can meet the
            // neighbouring face first. Drop a small patch vertically onto
            // each side of the fold, still within the outline of this boot.
            foreach (var fit in EdgeFits)
            foreach (var side in SoleEdges)
            {
                float w = width * fit.span, l = length * fit.span;
                var at = anchor + f * (side.y * length * fit.shift) + r * (side.x * width * fit.shift);
                var hl = f * (l * .5f); var hw = r * (w * .5f);
                bool valid = true;
                for (int j = 0; j < 4; j++)
                {
                    var p = at + (j == 1 || j == 2 ? hl : -hl) + (j >= 2 ? hw : -hw);
                    if (Under(p, out cv[j], out cn[j]) != Ground.Snow || cn[j].y < .45f ||
                        Mathf.Abs(p.y - cv[j].y) * normal.y > .085f) { valid = false; break; }
                }
                if (!valid) continue;
                plane = Vector3.Cross(cv[2] - cv[0], cv[3] - cv[1]).normalized;
                if (plane.y < 0) plane = -plane;
                if (plane.y < .45f || Vector3.Dot(plane, normal) < .60f) continue;
                bulge = 0;
                if (SupportedPrint(normal, plane, w, l)) return true;
            }
            return false;
        }

        static readonly (float span, float shift)[] EdgeFits =
        {
            (.28f, .25f), (.20f, .32f), (.18f, .16f), (.15f, .34f), (.12f, .39f), (.10f, .13f),
            // The 5 cm strip between the grotto ice panels can take a
            // small patch only a centimetre or two from the planted foot.
            (.10f, .03f), (.08f, .06f)
        };
        static readonly Vector2[] SoleEdges =
        {
            Vector2.zero, Vector2.left, Vector2.right, Vector2.up, Vector2.down,
            new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1),
            // A corner can fall between the foot's forward and diagonal rays.
            new Vector2(-1, -.5f), new Vector2(1, -.5f), new Vector2(-1, .5f), new Vector2(1, .5f),
            new Vector2(-.5f, -1), new Vector2(.5f, -1), new Vector2(-.5f, 1), new Vector2(.5f, 1)
        };

        // One mark: a quad whose four corners are each put down on the ground under them (the snow of a drift's crest or
        // a slope bends under a quad: no corner stands off it or sinks into it), each with that ground's own normal.
        internal void Stamp(Kind kind, Vector3 point, Vector3 normal, Vector3 forward, float width, float length, bool mirror = false)
        {
            if (!material || (melts.Count > 0 && Melted(point))) return;
            // Snow too steep to keep a mark keeps none (the face of a drift): a leg's hole up to 55 degrees, the larger
            // marks up to 45.
            bool small = kind == Kind.Foot || kind == Kind.Land || kind == Kind.Wet || kind == Kind.Blade || kind == Kind.Run || kind == Kind.Kick;
            if (normal.y < (small ? .57f : .7f)) return;
            var f = forward - normal * Vector3.Dot(forward, normal);
            if (f.sqrMagnitude < 1e-6f) f = Vector3.Cross(normal, Vector3.right);
            f.Normalize();
            var r = Vector3.Cross(normal, f);
            if ((Soft(kind) || (small && kind != Kind.Wet && kind != Kind.Blade)) &&
                !QuestWing.FitYardPrint(ref point, f, r, ref width, ref length, Soft(kind))) return;
            var hl = f * (length * .5f); var hw = r * (width * .5f);
            float size = Mathf.Max(width, length);
            bool snowOnly = kind != Kind.Blade && kind != Kind.Wet;
            int why = ProjectMark(point, normal, hl, hw, size, snowOnly, false, out var plane, out var value);
            // Powder around a step and the packed trail are much wider than
            // the tread. Leave them out where they would bridge a dip or wall.
            if (why < 0 && Soft(kind) && !SupportedPrint(normal, plane, width, length, .008f)) return;
            // A rejected full boot may still have good support under a heel or toe.
            bool turnSole = false;
            if (small && snowOnly && (why >= 0 || bulge > .025f || !SupportedPrint(normal, plane, width, length)))
            {
                // Try the same physical patches in the same order from either
                // direction. Near east/west, use X to ignore yaw roundoff in Z.
                bool reverse = (Mathf.Abs(f.z) > .00001f ? f.z : f.x) < 0;
                if (PartialSole(point, normal, reverse ? -f : f, reverse ? -r : r, width, length, out plane))
                {
                    why = -1;
                    turnSole = reverse;
                }
                else if (why < 0) why = 1;
            }
            // A blade stroke ends at the edge of the ice, including the
            // raised wooden deck at the entrance to the curling sheet.
            if (kind == Kind.Blade && why < 0)
                for (int j = 0; j < 4; ++j)
                    if (Under(cv[j], out _, out _) != Ground.Ice) return;
            if (why >= 0)
            {
                Refuse(why, kind, point, value);
                return;
            }
            // Track ribbons sit at Lift. Blend loose powder beneath them. Never
            // cycle a tiny per-serial offset back onto a still visible footprint.
            float lift = bulge + (Soft(kind) ? .008f : BootLift);
            for (int j = 0; j < 4; j++) cv[j] += plane * lift;
            if (snowOnly && !Soft(kind) && !SeparatePrints(kind, plane)) return;
            // Put the toe and heel back in walking order after fitting and
            // depth separation. Opposite corners keep the same mesh diagonal.
            if (turnSole)
            {
                for (int j = 0; j < 2; j++)
                {
                    (cv[j], cv[j+2]) = (cv[j+2], cv[j]);
                    (cn[j], cn[j+2]) = (cn[j+2], cn[j]);
                }
            }
            var t = mirror ? new Vector4(-r.x, -r.y, -r.z, 1) : new Vector4(r.x, r.y, r.z, -1);
            lastChunk = Put(kind, cv, cn, t, mirror, 0, out lastIndex);
        }
        // Test both pairs of projected edge axes. The bounding circles of
        // successive steps often touch even when their painted quads don't.
        static bool Apart(Vector3 axis, Vector3 delta, Vector3 u, Vector3 v, Vector3 a, Vector3 b)
        {
            return Mathf.Abs(Vector3.Dot(axis, delta)) >=
                Mathf.Abs(Vector3.Dot(axis, u)) + Mathf.Abs(Vector3.Dot(axis, v)) +
                Mathf.Abs(Vector3.Dot(axis, a)) + Mathf.Abs(Vector3.Dot(axis, b));
        }

        // Compare live contacts across chunk boundaries. Leave larger marks
        // (e.g. an impact under a boot) in place and reuse a free depth level.
        bool SeparatePrints(Kind kind, Vector3 normal)
        {
            var center = (cv[0] + cv[2]) * .5f;
            var u = (cv[1] - cv[0]) * .5f;
            var v = (cv[3] - cv[0]) * .5f;
            float radius = (cv[2] - cv[0]).magnitude * .5f;
            const float step = .0025f;
            int occupied = 0;
            foreach (var c in all)
            {
                if (c.Live == 0 || (!c.Dirty && c.Mesh.bounds.SqrDistance(center) > (radius+2)*(radius+2))) continue;
                for (int i = 0; i < PerChunk; i++)
                {
                    var old = (Kind)c.Of[i];
                    if (c.Rate[i] <= 0 || c.Part[i] != 0 || Soft(old)) continue;
                    int q = i * 4;
                    var delta = (c.V[q] + c.V[q+2]) * .5f - center;
                    float offset = Vector3.Dot(delta, normal);
                    if (offset < -step || offset > 5*step) continue;
                    float reach = radius + (c.V[q+2] - c.V[q]).magnitude * .5f;
                    if (delta.sqrMagnitude >= reach * reach) continue;
                    var a = (c.V[q+1] - c.V[q]) * .5f;
                    var b = (c.V[q+3] - c.V[q]) * .5f;
                    if (Apart(Vector3.Cross(normal,u),delta,u,v,a,b) || Apart(Vector3.Cross(normal,v),delta,u,v,a,b)
                        || Apart(Vector3.Cross(normal,a),delta,u,v,a,b) || Apart(Vector3.Cross(normal,b),delta,u,v,a,b)) continue;
                    if (delta.sqrMagnitude < .0025f && old == kind)
                    {
                        c.Rate[i] = 0; c.Live--; c.Dirty = true;
                        continue;
                    }
                    for (int level = 0; level < 5; level++)
                        if (Mathf.Abs(offset - level*step) < .002f) occupied |= 1 << level;
                }
            }
            for (int level = 0; level < 5; level++)
            {
                if ((occupied & (1 << level)) != 0) continue;
                if (level != 0) for (int j = 0; j < 4; j++) cv[j] += normal * (level*step);
                return true;
            }
            // All five levels are already occupied. This patch is packed.
            return false;
        }
        Chunk lastChunk; int lastIndex;
        static readonly Vector3[] fitAt = new Vector3[5];
        // Whether the snow under the middle of the quad cv (and, for a large one, under its edges' middles) lies within
        // 'room' of the quad, measured along the mark's normal.
        static float bulge;
        bool Fits(Vector3 normal, float room, bool edges, bool snowOnly)
        {
            bulge = 0;
            // Both rendered triangles share the 0–2 diagonal. The average of
            // all four corners can lie above it on a twisted bank.
            fitAt[0] = (cv[0] + cv[2]) * .5f;
            int n = 1;
            if (edges) { fitAt[1] = (cv[0] + cv[1]) * .5f; fitAt[2] = (cv[1] + cv[2]) * .5f; fitAt[3] = (cv[2] + cv[3]) * .5f; fitAt[4] = (cv[3] + cv[0]) * .5f; n = 5; }
            for (int k = 0; k < n; k++)
            {
                if (!Settle(fitAt[k], normal, room + .06f, out var q, out _, snowOnly)) return false;
                // (snow standing up under the quad, up to 5 cm, lifts the mark over it; more, or a hollow, refuses it)
                float d = Vector3.Dot(q - fitAt[k], normal);
                if (d < -room || d > room + .05f) return false;
                bulge = Mathf.Max(bulge, d);
            }
            return true;
        }
        // (why marks were refused: no ground under a corner, a fold, a corner off the plane)
        internal static readonly int[] RefusedWhy = new int[3];
        static void Refuse(int why, Kind kind, Vector3 at, float value)
        {
            Refused++; RefusedWhy[why]++;
            if (Refused <= 12) Debug.Log("[Starlight Cabaret] snow print refused " + why + " " + kind + " at " + at.ToString("F2") + " " + value.ToString("F3"));
        }

        // ---------------------------------------------------------------- others' events
        internal enum DentKind { Round, Body, Blast }
        // Presses the snow where something hit it, for other features (2.25): `Round` anything round (radius = its
        // radius), `Body` a semibot thrown down (radius = half its length, ~0.65; forward = where its head lies), `Blast` a
        // bang (radius = the blast's: a blown-out bowl, the snow heaped in a ring at that radius, the floor scorched).
        // Only on snow (false elsewhere, or where the snow there is too uneven for the mark); local and cosmetic: call it
        // on every client where the event is seen. Fills in like every mark.
        internal static bool Dent(Vector3 position, float radius, DentKind kind = DentKind.Round, Vector3 forward = default)
        {
            var p = Instance;
            if (!p || !p.material || radius <= 0) return false;
            if (p.Under(position + Vector3.up * .3f, out var point, out var normal) != Ground.Snow) return false;
            if (forward.sqrMagnitude < 1e-4f) forward = Quaternion.AngleAxis(Mathf.PerlinNoise(point.x * 3.1f, point.z * 3.1f) * 720, Vector3.up) * Vector3.forward;
            p.lastChunk = null;
            switch (kind)
            {
                case DentKind.Body: { float s = radius / .65f; p.Stamp(Kind.Fallen, point, normal, forward, .75f * s, 1.35f * s); break; }
                case DentKind.Blast: p.Stamp(Kind.Blast, point, normal, forward, radius * 2.2f, radius * 2.2f); break;
                default: p.Stamp(Kind.Dent, point, normal, forward, radius * 2.3f, radius * 2.3f); break;
            }
            if (p.lastChunk != null) Dents++;
            return p.lastChunk != null;
        }
        internal static int Dents;
        // Snow melted away round a fire (the "fire" feature's melt ring): no marks are made inside it, and those already
        // there go (FireFx.MeltRing calls Melt(its centre, the ring's radius) once when it lays the ring).
        static readonly List<Vector4> melts = new List<Vector4>();
        internal static void Melt(Vector3 centre, float radius)
        {
            if (radius <= 0 || melts.Count >= 64) return;
            melts.Add(new Vector4(centre.x, centre.y, centre.z, radius));
            var p = Instance; if (!p) return;
            foreach (var c in p.all)
                for (int i = 0; i < PerChunk; i++)
                {
                    if (c.Rate[i] <= 0) continue;
                    int q = i * 4; var m = (c.V[q] + c.V[q + 2]) * .5f;
                    if (Melted(m)) { c.Rate[i] = 0; c.Live--; c.V[q + 1] = c.V[q + 2] = c.V[q + 3] = c.V[q]; c.Dirty = true; }
                }
        }
        /// The first print of an evening costs a moment: the snow's shape is read, a sheet for prints is made, its paint is drawn
        /// for the first time. For whoever is about to be thrown out into the snow it is done beforehand (PrisonYard.cs): the
        /// marks of a landing at `at`, gone again (Unwarm) before anybody comes down there.
        internal static bool Warm(Vector3 at)
        {
            var p = Instance; if (!p || p.Under(at, out var point, out var normal) != Ground.Snow) return false;
            p.Stamp(Kind.Splash, point, normal, Vector3.forward, 1, 1); p.Stamp(Kind.Land, point, normal, Vector3.forward, FootWidth, FootLength);
            return true;
        }
        internal static void Unwarm(Vector3 centre, float radius)
        {
            var p = Instance; if (!p) return;
            foreach (var c in p.all)
                for (int i = 0; i < PerChunk; i++)
                {
                    if (c.Rate[i] <= 0) continue;
                    int q = i * 4; var m = (c.V[q] + c.V[q + 2]) * .5f;
                    if ((m - centre).sqrMagnitude < radius * radius) { c.Rate[i] = 0; c.Live--; c.V[q + 1] = c.V[q + 2] = c.V[q + 3] = c.V[q]; c.Dirty = true; }
                }
        }
        static bool Melted(Vector3 p)
        {
            foreach (var m in melts) { float dx = p.x - m.x, dz = p.z - m.z; if (dx * dx + dz * dz < m.w * m.w && Mathf.Abs(p.y - m.y) < 2) return true; }
            return false;
        }

        // ---------------------------------------------------------------- what a foot feels (for its sound)
        // Packed: a trodden path of the map (the snow mask's trodden channel) or a strip feet have trodden now; Deep: loose
        // snow on a drift, a bank or a dune (more than 0.2 m over the plain); Plain: the level snow of the fields.
        internal enum Feel { Plain, Deep, Packed }
        static Texture2D feelMask; static bool feelTried;
        internal static readonly int[] Felt = new int[3];
        internal static readonly List<string> FeltLog = new List<string>();
        internal static Feel FeelAt(Vector3 world)
        {
            var f = Feel.Plain;
            var p = Instance;
            if (p)
            {
                long key = ((long)Mathf.FloorToInt(world.x / TreadGrid) << 32) ^ (uint)Mathf.FloorToInt(world.z / TreadGrid);
                if (p.treads.TryGetValue(key, out var c) && c.Count >= TreadAfter && Time.time - c.Last < 60) f = Feel.Packed;
            }
            var rect = Shader.GetGlobalVector("_SnowMaskRect");
            if (f == Feel.Plain && rect.z > 0)
            {
                if (!feelTried)
                {
                    feelTried = true;
                    try
                    {
                        using var s = typeof(SnowPrints).Assembly.GetManifestResourceStream("GroundsSnowMask.png");
                        if (s != null)
                        {
                            using var m = new System.IO.MemoryStream(); s.CopyTo(m);
                            feelMask = new Texture2D(2, 2, TextureFormat.RGBA32, false, true) { name = "Snow mask (footsteps)" };
                            if (!HallPictures.Load(feelMask, m.ToArray(), false)) feelMask = null;
                        }
                    }
                    catch (Exception) { feelMask = null; }
                }
                var local = Shader.GetGlobalMatrix("_SnowFrame").MultiplyPoint3x4(world);
                float u = (local.x - rect.x) * rect.z, v = (local.z - rect.y) * rect.w;
                if (feelMask && u >= 0 && u <= 1 && v >= 0 && v <= 1 && feelMask.GetPixelBilinear(u, v).g > .5f) f = Feel.Packed;
                else if (local.y - Shader.GetGlobalVector("_SnowLevel").x > .2f) f = Feel.Deep;
            }
            Felt[(int)f]++;
            if (FeltLog.Count < 400) FeltLog.Add(Time.realtimeSinceStartup.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + ":" + (int)f);
            return f;
        }

        // ---------------------------------------------------------------- trodden strips
        // Where many feet go the snow is trodden into one broken strip: the footfalls of the last 45 s are counted in
        // cells of 0.9 m; from the fifth on a cell gets one Tread mark (it is kept fresh while feet keep coming), and in a
        // cell trodden more than nine times only every third footfall leaves a hole of its own. So a crowd's path reads
        // as a path, and the holes do not pile up past what the eye can take in.
        sealed class TreadCell { internal int Count; internal float Last; internal Chunk Chunk; internal int Index, Serial; }
        readonly Dictionary<long, TreadCell> treads = new Dictionary<long, TreadCell>();
        const float TreadGrid = .9f; const int TreadAfter = 5, TreadBusy = 9;
        internal static int Treads, Skipped;
        // true: this footfall still leaves its own hole
        bool Tread(Vector3 point, float now) => Tread(point, now, out _);
        bool Tread(Vector3 point, float now, out bool packed)
        {
            int ix = Mathf.FloorToInt(point.x / TreadGrid), iz = Mathf.FloorToInt(point.z / TreadGrid);
            long key = ((long)ix << 32) ^ (uint)iz;
            if (!treads.TryGetValue(key, out var c)) treads.Add(key, c = new TreadCell());
            if (now - c.Last > 45) c.Count = 0;
            c.Count++; c.Last = now; packed = c.Count > TreadAfter;
            bool live = c.Chunk != null && c.Chunk.Serial[c.Index] == c.Serial && c.Chunk.Rate[c.Index] > 0;
            if (live)
            {
                if (c.Chunk.Fill[c.Index] > .12f) { c.Chunk.Fill[c.Index] = 0; c.Chunk.Stage[c.Index] = 0; Rows(c.Chunk, c.Index); c.Chunk.UvDirty = true; }
            }
            else if (c.Count >= TreadAfter)
            {
                var centre = new Vector3((ix + .5f) * TreadGrid, point.y, (iz + .5f) * TreadGrid);
                if (Under(centre, out var p, out var n) == Ground.Snow)
                {
                    lastChunk = null;
                    var yaw = Quaternion.AngleAxis(Mathf.PerlinNoise(ix * .73f, iz * .73f) * 1080, Vector3.up) * Vector3.forward;
                    Stamp(Kind.Tread, p, n, yaw, TreadSize, TreadSize);
                    if (lastChunk != null) { c.Chunk = lastChunk; c.Index = lastIndex; c.Serial = lastChunk.Serial[lastIndex]; Treads++; }
                }
            }
            bool hole = !live || c.Count <= TreadBusy || c.Count % 3 == 0;
            if (!hole) Skipped++;
            return hole;
        }
        void ForgetTreads(float now)
        {
            if (treads.Count < 256) return;
            treadGone.Clear();
            foreach (var kv in treads) if (now - kv.Value.Last > 150) treadGone.Add(kv.Key);
            foreach (var k in treadGone) treads.Remove(k);
        }
        readonly List<long> treadGone = new List<long>();
        static int serial;
        // A quad of four points (back left, front left, front right, back right) into the chunk under its middle.
        Chunk Put(Kind kind, Vector3[] v, Vector3[] n, Vector4 t, bool mirror, byte part) => Put(kind, v, n, t, mirror, part, out _);
        Chunk Put(Kind kind, Vector3[] v, Vector3[] n, Vector4 t, bool mirror, byte part, out int i)
        {
            var chunk = ChunkAt((v[0] + v[2]) * .5f);
            i = chunk.Cursor; chunk.Cursor = (chunk.Cursor + 1) % PerChunk;
            if (chunk.Fill[i] < 1 && chunk.Rate[i] > 0) Recycled++; else chunk.Live++;
            int q = i * 4;
            for (int j = 0; j < 4; j++)
            {
                chunk.V[q + j] = v[j]; chunk.N[q + j] = n[j]; chunk.T[q + j] = t;
                chunk.Low = Mathf.Min(chunk.Low, v[j].y - .1f); chunk.High = Mathf.Max(chunk.High, v[j].y + .1f);
            }
            chunk.Of[i] = (byte)kind; chunk.Mirror[i] = mirror; chunk.Part[i] = part; chunk.Serial[i] = ++serial;
            var id = new Vector2(MarkId(kind, serial), 0); for (int j = 0; j < 4; j++) chunk.ID[q + j] = id;
            chunk.Fill[i] = 0; chunk.Rate[i] = 1 / Life[(int)kind]; chunk.Stage[i] = 0;
            Rows(chunk, i);
            chunk.Dirty = true; chunk.Used = Time.time; Stamped++; made[(int)kind]++;
            return chunk;
        }
        internal static int Refused;

        // ---------------------------------------------------------------- furrows
        // A slide, a tumbling body or a rolled lump ploughs one continuous furrow: a ribbon of quads, each new one joined
        // to the last one's front edge, every edge put down on the ground under it. Its first piece rises out of the
        // snow, its last runs out into it (when the furrow ends that piece is given the cell's end).
        sealed class Furrow
        {
            internal bool On; internal Kind Kind; internal float Width;
            internal Vector3 At, L, R, NL, NR; internal Chunk Chunk; internal int Index, Serial, Pieces;
        }
        bool Section(Furrow t, Vector3 point, Vector3 normal, Vector3 dir, out Vector3 l, out Vector3 r, out Vector3 nl, out Vector3 nr)
        {
            var side = Vector3.Cross(normal, dir).normalized * (t.Width * .5f);
            float most = .06f + .2f * t.Width;
            bool ok = Settle(point - side, normal, most, out l, out nl) & Settle(point + side, normal, most, out r, out nr);
            float lift = Lift;
            if (ok)
            {
                // (the snow under the middle of the section, as for a mark: the dunes' normals swing without a fold)
                var mid = (l + r) * .5f; float room = .012f + .03f * t.Width;
                ok = Settle(mid, normal, room + .06f, out var q, out _);
                float d = ok ? Vector3.Dot(q - mid, normal) : 0;
                ok &= d >= -room && d <= room + .05f;
                lift = Lift + Mathf.Max(0, d);
            }
            l += nl * lift; r += nr * lift;
            return ok && Vector3.Dot(nl, nr) > .8f && Vector3.Dot(nl, normal) > .8f;
        }
        void Plough(Furrow t, Kind kind, Vector3 point, Vector3 normal, Vector3 heading, float width, float step)
        {
            if (!material) return;
            if (t.On && t.Kind != kind) End(t);
            // (a lump grows as it rolls: its track widens with it)
            t.Width = width;
            var d = point - t.At; d.y = 0;
            if (normal.y < .7f || (melts.Count > 0 && Melted(point))) { Ends0++; End(t); return; }
            if (!t.On)
            {
                var h = new Vector3(heading.x, 0, heading.z);
                if (h.sqrMagnitude < 1e-4f) return;
                t.Kind = kind; t.Width = width; t.At = point; t.Pieces = 0;
                // (the furrow begins half a piece behind where it is first seen)
                var back = point - h.normalized * (step * .5f);
                t.On = Section(t, back, normal, h.normalized, out t.L, out t.R, out t.NL, out t.NR);
                // (it begins narrow, where the body first bites in)
                var mid0 = (t.L + t.R) * .5f; t.L = Vector3.Lerp(mid0, t.L, .55f); t.R = Vector3.Lerp(mid0, t.R, .55f);
                return;
            }
            if (d.magnitude < step) return;
            // (a slide is a burst of ~6 m/s and a slow frame can come 0.2 s late: only a jump past 2.5 m is not one furrow)
            if (d.magnitude > Mathf.Max(step * 4, 2.5f)) { Ends1++; End(t); return; }
            if (!Section(t, point, normal, d.normalized, out var l, out var r, out var nl, out var nr)) { Ends2++; End(t); return; }
            cv[0] = t.L; cv[1] = l; cv[2] = r; cv[3] = t.R; cn[0] = t.NL; cn[1] = nl; cn[2] = nr; cn[3] = t.NR;
            var side = (r - l).normalized;
            // (every piece shows the furrow's middle section, which is the same all along: the pieces meet without a seam;
            // the furrow's two ends are drawn narrowing to a point)
            // (its first piece rises out of the snow: the cell's start)
            t.Chunk = Put(kind, cv, cn, new Vector4(side.x, side.y, side.z, -1), false, (byte)(t.Pieces == 0 ? 1 : 2), out t.Index);
            t.Serial = t.Chunk.Serial[t.Index]; t.Pieces++;
            t.At = point; t.L = l; t.R = r; t.NL = nl; t.NR = nr;
        }
        static void End(Furrow t)
        {
            if (!t.On) return;
            t.On = false;
            var c = t.Chunk;
            if (t.Pieces > 0 && c != null && c.Serial[t.Index] == t.Serial && c.Rate[t.Index] > 0)
            {
                // the last piece runs out to a point
                int q = t.Index * 4; var mid = (c.V[q + 1] + c.V[q + 2]) * .5f;
                c.V[q + 1] = Vector3.Lerp(mid, c.V[q + 1], .55f); c.V[q + 2] = Vector3.Lerp(mid, c.V[q + 2], .55f); c.Dirty = true;
                // (and shows the cell's end, where the trough runs out; a one-piece furrow keeps its start)
                if (t.Pieces > 1) { c.Part[t.Index] = 3; Rows(c, t.Index); c.UvDirty = true; }
            }
            t.Chunk = null; t.Pieces = 0;
        }
        static void Rows(Chunk chunk, int i)
        {
            const float W = Columns * Cell, H = Stages * Cell;
            int col = chunk.Of[i], row = chunk.Stage[i]; int q = i * 4;
            float u0 = (col * Cell + 1) / W, u1 = ((col + 1) * Cell - 1) / W, v0 = (row * Cell + 1) / H, v1 = ((row + 1) * Cell - 1) / H;
            // a piece of a furrow: the start, the middle or the end of the cell along v (see Height), in the cell's own
            // texel scale (v -1.08 .. 1.08 across the cell)
            int part = chunk.Part[i];
            if (part != 0)
            {
                float a = part == 1 ? -1 : part == 2 ? -.3f : .3f, b = part == 1 ? -.3f : part == 2 ? .3f : 1;
                v0 = (row * Cell + (a / 1.08f + 1) * .5f * Cell) / H; v1 = (row * Cell + (b / 1.08f + 1) * .5f * Cell) / H;
            }
            if (chunk.Mirror[i]) (u0, u1) = (u1, u0);
            chunk.UV[q] = new Vector2(u0, v0); chunk.UV[q + 1] = new Vector2(u0, v1); chunk.UV[q + 2] = new Vector2(u1, v1); chunk.UV[q + 3] = new Vector2(u1, v0);
        }
        Chunk ChunkAt(Vector3 p)
        {
            long key = ((long)Mathf.FloorToInt(p.x / ChunkSize) << 32) ^ (uint)Mathf.FloorToInt(p.z / ChunkSize);
            if (chunks.TryGetValue(key, out var chunk)) return chunk;
            if (all.Count >= MaxChunks)
            {
                // the chunk least lately trodden is cleared and moved here
                chunk = all[0]; foreach (var c in all) if (c.Used < chunk.Used) chunk = c;
                chunks.Remove(chunk.Key); Recycled += chunk.Live;
                Array.Clear(chunk.V, 0, chunk.V.Length); Array.Clear(chunk.Rate, 0, PerChunk); chunk.Live = 0; chunk.Cursor = 0; chunk.Low = float.MaxValue; chunk.High = float.MinValue;
            }
            else
            {
                chunk = new Chunk();
                // (not under the venue: its vertices are world points, whatever the venue's own scale)
                chunk.Go = new GameObject("Snow prints chunk");
                chunk.Mesh = new Mesh { name = "Snow prints" }; chunk.Mesh.MarkDynamic();
                chunk.Mesh.vertices = chunk.V; chunk.Mesh.normals = chunk.N; chunk.Mesh.tangents = chunk.T; chunk.Mesh.uv = chunk.UV; chunk.Mesh.uv2 = chunk.ID;
                chunk.Go.AddComponent<MeshFilter>().sharedMesh = chunk.Mesh;
                chunk.Renderer = chunk.Go.AddComponent<MeshRenderer>();
                chunk.Renderer.shadowCastingMode = ShadowCastingMode.Off; chunk.Renderer.receiveShadows = lit;
                // Match the snow underneath, including the blue sky fill in shadows.
                var lighting = Grounds.SnowLighting;
                if (lighting != null)
                {
                    chunk.Renderer.lightProbeUsage = LightProbeUsage.CustomProvided;
                    chunk.Renderer.SetPropertyBlock(lighting);
                }
                chunk.Renderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
                all.Add(chunk);
            }
            chunk.Yard = yardLook && QuestWing.Contains(p);
            Bind(chunk);
            chunk.Key = key; chunks[key] = chunk;
            return chunk;
        }
        // The chunk's transform stays at the world's origin; its vertices are world points (the venue does not move).
        void Upload(Chunk c)
        {
            if (c.Dirty)
            {
                c.Mesh.vertices = c.V; c.Mesh.normals = c.N; c.Mesh.tangents = c.T; c.Mesh.uv = c.UV; c.Mesh.uv2 = c.ID;
                IndexMarks(c);
                var lo = new Vector3((float)(int)(c.Key >> 32) * ChunkSize, c.Low, (int)(uint)c.Key * ChunkSize);
                var b = new Bounds(); b.SetMinMax(lo - Vector3.one, lo + new Vector3(ChunkSize + 1, c.High - c.Low + 1, ChunkSize + 1));
                c.Mesh.bounds = b;
            }
            else
            {
                if (c.UvDirty) c.Mesh.uv = c.UV;
                if (c.IdDirty) c.Mesh.uv2 = c.ID;
            }
            c.Dirty = c.UvDirty = c.IdDirty = false;
        }
        // New snow fills the marks in: a stage of the atlas at a time; a mark filled to the top is taken away.
        void FillIn(float now)
        {
            float dt = now - lastFill; lastFill = now; if (dt <= 0 || dt > 5) return;
            float falling = 1 + .5f * Mathf.Clamp01(Snowfall.Falling / 1500f);
            var cam = Camera.main; var eye = cam ? cam.transform.position : Vector3.zero;
            foreach (var c in all)
            {
                if (c.Live > 0)
                    for (int i = 0; i < PerChunk; i++)
                    {
                        if (c.Rate[i] <= 0) continue;
                        float fill = c.Fill[i] += c.Rate[i] * dt * (c.Of[i] == (byte)Kind.Wet ? 1 : falling);
                        if (fill >= 1)
                        {
                            c.Rate[i] = 0; c.Live--; int q = i * 4;
                            c.V[q + 1] = c.V[q + 2] = c.V[q + 3] = c.V[q]; c.Dirty = true; continue;
                        }
                        float at = fill * (Stages - 1); byte stage = (byte)Mathf.Min(Stages - 2, (int)at);
                        if (stage != c.Stage[i]) { c.Stage[i] = stage; Rows(c, i); c.UvDirty = true; }
                        // (how far it is on to the next stage: SnowPrint blends the two)
                        float between = Mathf.Clamp01(at - stage); int q4 = i * 4;
                        if (Mathf.Abs(c.ID[q4].y - between) > .02f) { for (int j = 0; j < 4; j++) c.ID[q4 + j].y = between; c.IdDirty = true; }
                    }
                // far chunks are not drawn at all
                var centre = new Vector3(((int)(c.Key >> 32) + .5f) * ChunkSize, eye.y, ((int)(uint)c.Key + .5f) * ChunkSize);
                c.Renderer.enabled = c.Live > 0 && (centre - eye).sqrMagnitude < (Reach + ChunkSize) * (Reach + ChunkSize);
            }
        }
        internal string Stats()
        {
            int live = 0, drawn = 0; foreach (var c in all) { live += c.Live; if (c.Renderer.enabled) drawn++; }
            return "prints live " + live + " chunks " + all.Count + " drawn " + drawn + " stamped " + Stamped + " recycled " + Recycled + " refused " + Refused + " (" + string.Join("/", RefusedWhy) + ") walkers " + walkers.Count + " footfalls " + Events + " strides " + Strides + " lit " + lit + " as snow " + AsSnow + " felt plain/deep/packed " + string.Join("/", Felt) + " lands " + Lands + " treads " + Treads + " skipped " + Skipped + " dents " + Dents + " normals smooth " + SmoothHits + " flat " + FlatHits + " tumble seen " + TumbleSeen + " avg height " + (TumbleSeen > 0 ? TumbleHeight / TumbleSeen : 0).ToString("F2") + " cap " + Cap + " by kind " + string.Join(",", made) + " calls " + Calls + " unknown " + Unknown + " own crouch/fast/slide " + OwnCrouch + "/" + OwnFast + "/" + OwnSlide + " furrow ends " + Ends0 + "/" + Ends1 + "/" + Ends2 + " gait takeoffs/getups/crawled/skids " + TakeOffs + "/" + GetUps + "/" + Crawled + "/" + Skids + " covered " + CoveredRefused + " shelter cells " + ShelterCells + " roofs " + roofsFound + Own();
        }

        static string Own()
        {
            var v = PlayerAvatar.instance ? PlayerAvatar.instance.playerAvatarVisuals : null; var a = v ? v.GetComponent<Animator>() : null;
            if (!a) return " own: no animator";
            var clips = a.GetCurrentAnimatorClipInfo(0); string clip = clips.Length > 0 ? clips[0].clip.name : "-";
            return " own: " + (a.enabled && a.gameObject.activeInHierarchy ? "on" : "off") + " " + a.cullingMode + " events " + a.fireEvents + " speed " + a.speed.ToString("F2") + " clip " + clip;
        }
        // ---------------------------------------------------------------- walkers
        Walker WalkerOf(int key, Transform body, Transform visual)
        {
            if (!walkers.TryGetValue(key, out var w)) walkers.Add(key, w = new Walker());
            w.Body = body;
            if (visual && w.Visual != visual) { w.Visual = visual; w.Looked = false; }
            if (!w.Looked && w.Visual) Look(w);
            return w;
        }
        // The stock avatar's ankles (or the lowest bone of each leg) as its animation moves them.
        static void Look(Walker w)
        {
            w.Looked = true; w.LeftFoot = w.RightFoot = null;
            foreach (var t in w.Visual.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "mesh_leg_l") w.LeftFoot = t; else if (t.name == "mesh_leg_r") w.RightFoot = t;
            }
        }
        // The tip of a leg: its mesh hangs 0.55 m below its pivot and ends in a rounded point.
        static Vector3 Tip(Transform leg) => leg.TransformPoint(0, -.5f, 0);
        readonly Dictionary<Transform, int> keyOfVisual = new Dictionary<Transform, int>();
        Transform ownVisual;
        static readonly int[] made = new int[Kinds];

        void LateUpdate()
        {
            float now = Time.time;
            if (now >= nextFill) { nextFill = now + .5f; FillIn(now); ForgetTreads(now); }
            UpdateLook(now);
            if (now >= nextNote && Stamped != noted) { nextNote = now + 60; noted = Stamped; Debug.Log("[Starlight Cabaret] snow prints: " + Stats()); }
            if (now >= nextSample)
            {
                nextSample = now + Sample;
                try { Walkers(now); Lumps(now); }
                catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] snow prints: " + e.GetType().Name + " " + e.Message); nextSample = now + 2; }
            }
            foreach (var c in all) if (c.Dirty || c.UvDirty || c.IdDirty) Upload(c);
            Resolve();
        }

        // ---------------------------------------------------------------- crossing marks (2.30)
        // RED: «когда катишь снежный ком и линии на снегу пересекаются то получается z-fighting». Marks are quads a few
        // millimetres off the snow; two that lie over each other (lump tracks crossing, a track over its own loop or over a
        // line of steps) stood at nearly the same depth, and which of them the depth buffer kept changed from frame to frame
        // and with every step of the camera. Now marks drawn as the snow (SnowPrint) write no depth. Before the world is
        // drawn (after the camera's depth texture: the moon's screen-space shadows need it anyway), SnowPrintId draws every
        // live chunk once more into a float target the size of the camera's view, keeping the larger number at each pixel and
        // hidden where the depth texture has something in front (a tree, a player, a bank); SnowPrint, still among the opaque
        // ones (so it is shadowed as the snow is), draws a pixel only for the mark whose number was kept. So exactly one mark is drawn
        // at a pixel, the same one in every frame and in every light's pass (the lamps light it once), and none fights.
        // A mark's number: its serial, every hole, trough and dent above every halo and bang dish (a fresh halo round a
        // step does not cover the hole of the step before). The newest one wins: the later track cuts through the earlier.
        // Cost: one more draw of each drawn chunk (<= MaxChunks) into an RFloat target of the view's size (4 bytes a pixel).
        // Where the target cannot be blended (no float blending), the old way: depth written, as before 2.30.
        // (v2) Three tiers, exact in a float: halos and patches (serial), a mark's rim and margin (2^20 + serial), a mark's pressed
        // floor (2^21 + serial). A hard mark carries 2^21 + serial; SnowPrintId and SnowPrint take 2^20 off it where the pixel is its
        // rim rather than its floor (the same test in both): so a later trough cuts through an earlier one's floor and rims, but
        // its own rims never cover the earlier floor. (Serials count on past 2^20 by wrapping: for the ~2 minutes a mark lives
        // after a wrap an older mark may sit on top of a newer one; no flicker either way.)
        const float SoftIds = 0, HardIds = 1 << 21;
        static float MarkId(Kind kind, int serial) => (Soft(kind) || kind == Kind.Tread || kind == Kind.Trod || kind == Kind.Blast || kind == Kind.Scuff ? SoftIds : HardIds) + (serial & ((1 << 20) - 1));
        static Shader idShader; Material idLook; CommandBuffer idPass, idDone; Camera idCam; RenderTexture winners; int idCopied = -1000;
        static readonly int WinnerTex = Shader.PropertyToID("_PrintWinner"), ResolveOn = Shader.PropertyToID("_PrintResolve");
        internal static bool Resolving { get; private set; }
        internal static string ResolveNote { get; private set; } = "";
        void Resolve()
        {
            bool want = snowLook && material == snowLook && idShader && SystemInfo.SupportsBlendingOnRenderTextureFormat(RenderTextureFormat.RFloat);
            if (snowLook)
            {
                // (no resolve: the marks write depth again, and are drawn among the opaque ones, as before)
                float z = want ? 0 : 1; if (snowLook.GetFloat("_PrintZWrite") != z) snowLook.SetFloat("_PrintZWrite", z);
            }
            var cam = want ? Camera.main : null;
            if (cam != idCam) Unhook();
            if (!cam) { Resolving = false; return; }
            if (idCam == null)
            {
                idCam = cam;
                idPass = new CommandBuffer { name = "Snow prints: which mark is on top" }; idDone = new CommandBuffer { name = "Snow prints: resolved" };
                idDone.SetGlobalFloat(ResolveOn, 0);
                // (the depth texture: the game's moon shadows make the camera draw it already; asked for in case they are off)
                var had = cam.depthTextureMode; cam.depthTextureMode |= DepthTextureMode.Depth;
                Shader.SetGlobalFloat("_PrintFlip", Environment.GetEnvironmentVariable("RED_PRINT_FLIP") == "1" ? 1 : 0);
                Debug.Log("[Starlight Cabaret] snow prints: resolving on " + cam.name + " (its depth texture mode was " + had + ", " + cam.actualRenderingPath + ")");
                cam.AddCommandBuffer(CameraEvent.BeforeForwardOpaque, idPass); cam.AddCommandBuffer(CameraEvent.AfterEverything, idDone);
            }
            if (!idLook) idLook = new Material(idShader) { name = "Snow prints (which on top)" };
            if (Time.frameCount - idCopied > 30) { idCopied = Time.frameCount; idLook.CopyPropertiesFromMaterial(snowLook); }
            int w = Mathf.Max(1, cam.pixelWidth), h = Mathf.Max(1, cam.pixelHeight);
            if (!winners || winners.width != w || winners.height != h)
            {
                if (winners) { winners.Release(); Destroy(winners); }
                winners = new RenderTexture(w, h, 0, RenderTextureFormat.RFloat) { name = "Snow prints on top", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, useMipMap = false, antiAliasing = 1 };
                winners.Create();
                ResolveNote = w + "x" + h + " RFloat, camera target " + (cam.targetTexture ? cam.targetTexture.width + "x" + cam.targetTexture.height + " " + cam.targetTexture.format + " aa" + cam.targetTexture.antiAliasing : "screen");
                Debug.Log("[Starlight Cabaret] snow prints: crossing marks resolved per pixel (" + ResolveNote + ")");
            }
            idPass.Clear();
            idPass.SetRenderTarget(winners);
            idPass.ClearRenderTarget(false, true, Color.clear);
            int drawn = 0;
            foreach (var c in all) if (c.Live > 0 && c.Renderer && c.Renderer.enabled && !c.Yard) { idPass.DrawRenderer(c.Renderer, idLook, 0, 0); drawn++; }
            idPass.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
            idPass.SetGlobalTexture(WinnerTex, winners);
            idPass.SetGlobalFloat(ResolveOn, 1);
            ResolveDrawn = drawn; Resolving = true;
        }
        internal static int ResolveDrawn { get; private set; }
        void Unhook()
        {
            if (idCam) { if (idPass != null) idCam.RemoveCommandBuffer(CameraEvent.BeforeForwardOpaque, idPass); if (idDone != null) idCam.RemoveCommandBuffer(CameraEvent.AfterEverything, idDone); }
            idPass?.Release(); idDone?.Release(); idPass = idDone = null; idCam = null; Resolving = false;
            Shader.SetGlobalFloat(ResolveOn, 0);
        }

        void Walkers(float now)
        {
            var mod = CabaretPlugin.Active;
            if (!GameDirector.instance || mod?.Wardrobe == null) return;
            var cam = Camera.main; var eye = cam ? cam.transform.position : Vector3.zero;
            var local = PlayerAvatar.instance; var pc = PlayerController.instance;
            float pivotToSole = pc && pc.col && pc.col.enabled ? pc.transform.position.y - pc.col.bounds.min.y : 0;
            if (local) Avatar(local, pivotToSole, pc, now, eye);
            if (!NativeCabaretClient.Active)
            {
                foreach (var avatar in SemiFunc.PlayerGetAll())
                    if (avatar && avatar != local) Avatar(avatar, pivotToSole, null, now, eye);
            }
            else if (NativeCabaretClient.World?["players"] is JArray guests)
            {
                for (int g = 0; g < guests.Count; g++)
                {
                    var guest = guests[g];
                    int actor = (int?)guest["actor"] ?? 0;
                    if (actor == CabaretNetwork.Actor) continue;
                    var rig = NativeCabaretClient.FindGuest(actor);
                    if (!rig || !rig.gameObject.activeInHierarchy || !Visible(guest)) continue;
                    if ((rig.position - eye).sqrMagnitude > Reach * Reach) continue;
                    int key = rig.GetInstanceID();
                    Walker w;
                    if (!walkers.TryGetValue(key, out w) || !w.Visual)
                    {
                        var animator = rig.GetComponentInChildren<Animator>();
                        w = WalkerOf(key, rig, animator ? animator.transform : rig);
                        // (the guest's picture has its animation events switched off, having no scripts to take them: they
                        // are switched on with a receiver for every one of them)
                        if (animator && !animator.GetComponent<StepEvents>()) { animator.gameObject.AddComponent<StepEvents>(); animator.fireEvents = true; }
                        keyOfVisual[w.Visual] = key;
                    }
                    if (!w.Guest) w.Guest = rig.GetComponent<NativeGuestView>();
                    bool tumbling = (bool?)guest["tumbling"] == true;
                    var at = guest["position"] as JArray;
                    if (Places.Below(rig.position)) continue; // no snow there
                    float centre = at != null && at.Count == 3 ? (float)at[1] : rig.position.y + .85f;
                    bool crouched = (bool?)guest["crouched"] == true;
                    var sole = rig.position; sole.y = centre - (crouched ? .50f : .85f);
                    var body = tumbling && at != null ? new Vector3((float)at[0], centre, (float)at[2]) : sole;
                    // (2.41) what each client derives for somebody else: the world sends where the body is, how fast it goes,
                    // crouched and tumbling; crawling is the guest view's own headroom check (as the stock game makes it), a
                    // sprint is told by pace, a jump and a fall by the body's height over the snow, the feet by its animation
                    bool crawling = crouched && w.Guest && w.Guest.Crawling;
                    Step(w, sole, body, rig.forward, crouched, false, false, tumbling, HasSkates((int?)guest["costume"] ?? 0), now, true, crawling);
                }
            }
            foreach (var entry in walkers) if (now - entry.Value.Seen > 1.5f) gone.Add(entry.Key);
            foreach (int key in gone) { End(walkers[key].Trail); End(walkers[key].Knee); if (walkers[key].Visual) keyOfVisual.Remove(walkers[key].Visual); walkers.Remove(key); }
            gone.Clear();
        }

        static bool Visible(JToken p) => p?["seat"]?.Type != JTokenType.Integer && (bool?)p?["riding"] != true &&
            (bool?)p?["role"]?["hidden"] != true && (bool?)p?["role"]?["flying"] != true;

        static bool HasSkates(int preset) => preset > 0 && preset <= ChristmasWardrobe.Options.Count &&
            ChristmasWardrobe.Options[preset - 1].Model is "Yelena" or "Mochi"; // 2.27 (main): Mochi skates too (carried over from CourtyardTracks)

        void Avatar(PlayerAvatar avatar, float pivotToSole, PlayerController pc, float now, Vector3 eye)
        {
            var mod = CabaretPlugin.Active;
            if (!avatar.isActiveAndEnabled || Disabled(avatar) || mod.Seated(avatar) ||
                (avatar == PlayerAvatar.instance && StageRoles.Supported && !Visible(StageRoles.Mine))) return;
            if (avatar == PlayerAvatar.instance && Places.InWater) return;
            var sole = avatar.transform.position - Vector3.up * pivotToSole;
            if ((sole - eye).sqrMagnitude > Reach * Reach) return;
            var visual = avatar.playerAvatarVisuals ? avatar.playerAvatarVisuals.transform : avatar.transform;
            // The own avatar is drawn for no camera, so its animator is culled and sends no footfalls: it is kept animating.
            if (avatar == PlayerAvatar.instance && visual != ownVisual)
            {
                ownVisual = visual;
                var animator = avatar.playerAvatarVisuals ? avatar.playerAvatarVisuals.GetComponent<Animator>() : null;
                if (animator) { animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; animator.fireEvents = true; }
            }
            int key = avatar.GetInstanceID();
            var w = WalkerOf(key, avatar.transform, visual);
            keyOfVisual[visual] = key;
            bool tumbling = Tumbling(avatar);
            var tumble = tumbling ? TumbleOf(avatar) : null;
            var body = tumble ? tumble.transform.position : sole;
            bool crouch = pc ? pc.Crouching : AvatarFlag(Crouching, avatar), sprint = pc ? pc.sprinting : AvatarFlag(Sprinting, avatar);
            bool crawl = pc ? pc.Crawling && !tumbling : AvatarFlag(CrawlingFlag, avatar);
            bool slide = AvatarSliding(avatar);
            int preset = avatar == PlayerAvatar.instance ? mod.Wardrobe.Selected :
                avatar.photonView && avatar.photonView.Owner?.CustomProperties["StarlightCabaret.Wardrobe.v1"] is int remote ? remote : 0;
            Step(w, sole, body, avatar.transform.forward, crouch, sprint, slide, tumbling, HasSkates(ChristmasWardrobe.GuestPreset(preset)), now, false, crawl);
        }
        // (2.41) the stock avatar's own flags for a player of a stock-network room (absent fields read false)
        static readonly System.Reflection.FieldInfo Crouching = AccessTools.Field(typeof(PlayerAvatar), "isCrouching"),
            Sprinting = AccessTools.Field(typeof(PlayerAvatar), "isSprinting"), CrawlingFlag = AccessTools.Field(typeof(PlayerAvatar), "isCrawling");
        static bool AvatarFlag(System.Reflection.FieldInfo f, PlayerAvatar a) => f != null && f.GetValue(a) is bool b && b;

        // One sample of a walker: what it is doing over what ground, and the marks that are not footfalls.
        void Step(Walker w, Vector3 sole, Vector3 body, Vector3 facing, bool crouch, bool sprint, bool slide, bool tumbling, bool skates, float now, bool guest, bool crawl = false)
        {
            float dt = now - w.Seen;
            bool fresh = w.Fresh || dt > .6f || (sole - w.Last).sqrMagnitude > 9f;
            w.Seen = now; w.Fresh = false;
            var move = fresh ? Vector3.zero : sole - w.Last;
            w.Velocity = fresh ? Vector3.zero : Vector3.Lerp(w.Velocity, move / Mathf.Max(dt, 1e-3f), .6f);
            w.Last = sole;
            var flat = new Vector3(w.Velocity.x, 0, w.Velocity.z); float pace = flat.magnitude;
            if (pace > .4f) w.Forward = flat / pace; else if (facing.sqrMagnitude > .01f) w.Forward = new Vector3(facing.x, 0, facing.z).normalized;
            w.Crouch = crouch; w.Sprint = sprint || pace > 3.2f; w.Skates = skates; w.Crawl = crawl && !tumbling;
            // guests slide as the stock avatar is drawn sliding: crouched and still fast
            // (the crouch reaches the body about half a second after the key, when a slide out of a sprint has already slowed
            // down to ~2.5 m/s: it begins from 2.2 m/s crouched, a crouched walk being half that, and runs on down to 1.3)
            w.Sliding = !tumbling && (slide || (crouch && (pace > 2.2f || (w.Sliding && pace > 1.3f))));
            if (fresh)
            {
                End(w.Trail); End(w.Knee); w.Air = false; w.Tumbling = tumbling; w.Through = body; w.Bladed = false; w.SnowAt = w.IceAt = -10; w.Down = false;
                w.Yaw = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg; w.Turned = w.Phase = 0;
                return;
            }

            // (a tumbling body: the snow under it is looked for as far as 3 m down, since it bounces)
            var probe = tumbling ? Below(body) : sole;
            var ground = Under(probe, out var point, out var normal);
            float above = (tumbling ? body.y : sole.y) - point.y;
            if (tumbling && ground != Ground.None) { TumbleSeen++; TumbleHeight += above; }
            // (a tumbling body's middle stands up to about a body's length above the snow while it rolls on it)
            bool air = ground == Ground.None || above > (tumbling ? 1.05f : .3f);
            if (air && !w.Air)
            {
                w.AirSince = now; w.Fall = 0;
                // (2.41) a jump off the snow: both feet pushed in together where it left it, toe first
                if (!tumbling && !w.Crawl && w.Velocity.y > 1.2f && now - w.SnowAt < .35f) TakeOff(w);
            }
            if (air) w.Fall = Mathf.Min(w.Fall, w.Velocity.y);
            if (!air && w.Air && now - w.AirSince > .25f && ground == Ground.Snow)
            {
                // Landed: both feet go in deeper, wider apart, toes a little out.
                float hard = Mathf.Clamp01((-w.Fall - 1.5f) / 5f);
                var side = Vector3.Cross(Vector3.up, w.Forward);
                if (tumbling) { Stamp(Kind.Fallen, point, normal, w.Forward, .75f * (1 + .15f * hard), 1.35f * (1 + .1f * hard)); w.Rested = true; }
                else
                {
                    // (2.41) the ring of snow thrown out round the feet, as wide as the fall was hard (a hop throws none),
                    // then the two holes in it, as deep as the fall: a hop's are pressed in partly filled already
                    float drop = -w.Fall;
                    if (drop > 2.2f) { lastChunk = null; Stamp(Kind.Splash, point, normal, w.Forward, .8f + .8f * hard, .8f + .8f * hard); Gait("splash", point, lastChunk != null); }
                    float shallow = .45f * (1 - Mathf.Clamp01((drop - 1.5f) / 4f));
                    for (int f = -1; f <= 1; f += 2)
                    {
                        var at = sole + side * (f * Stance * 1.25f);
                        if (Under(at, out var p2, out var n2) != Ground.Snow) continue;
                        lastChunk = null;
                        Stamp(Kind.Land, p2, n2, Quaternion.AngleAxis(f * 8, Vector3.up) * w.Forward, FootWidth * (1 + .2f * hard), FootLength * (1 + .15f * hard), f < 0);
                        Gait("land", p2, lastChunk != null);
                        Prefill(shallow);
                    }
                }
                w.Landed = now;
                Lands = (Lands.Length > 160 ? Lands.Substring(Lands.Length - 120) : Lands) + " [" + (guest ? "guest" : "own") + " fall " + w.Fall.ToString("F1") + " hard " + hard.ToString("F2") + (tumbling ? " body" : "") + "]";
            }
            w.Air = air;
            // (2.41) up again after a tumble: where the body lay it leaves its shape (unless it already did, coming to rest)
            // and the legs scrabble the snow round it getting up
            if (!tumbling && w.Down) GetUp(w);
            // (a tumbling body that only bounces keeps its trough going: it is ended only after 0.4 s in the air)
            if (air) { if (!tumbling || now - w.AirSince > .4f) End(w.Trail); End(w.Knee); w.Tumbling = tumbling; w.Through = body; return; }
            if (ground == Ground.Snow && !tumbling) { w.SnowP = point; w.SnowN = normal; w.SnowAt = now; }

            if (tumbling)
            {
                // (2.41) a body come to rest on the snow leaves its own shape there (once, until it is thrown on again)
                if (ground == Ground.Snow) { w.Down = true; w.DownP = point; w.DownN = normal; w.DownF = w.Forward; }
                if (pace < .6f)
                {
                    if (w.RestSince < 0) w.RestSince = now;
                    else if (!w.Rested && now - w.RestSince > .35f && ground == Ground.Snow) { End(w.Trail); w.Rested = true; Gait("rest", point, Body(point, normal, w.Forward)); }
                }
                else { w.RestSince = -1; if (pace > 1.5f) w.Rested = false; }
                // A tumbling body rolls a trough of its own width; a slide ploughs one with its two legs' grooves in it.
                if (ground == Ground.Snow) Plough(w.Trail, Kind.Body, point, normal, w.Velocity, BodyWidth, .2f); else End(w.Trail);
                w.Tumbling = true; return;
            }
            w.Tumbling = false;
            if (!guest && crouch) { OwnCrouch++; if (pace > 2.6f) OwnFast++; }
            if (w.Sliding)
            {
                if (!guest) OwnSlide++;
                if (ground == Ground.Snow) Plough(w.Trail, Kind.Slide, point, normal, w.Velocity, SlideWidth, .2f); else End(w.Trail);
                return;
            }
            if (w.Crawl) { Crawling(w, point, normal, ground, pace); return; }
            End(w.Trail); End(w.Knee);
            w.Through = sole;

            // (2.41) No prints on the ice; where the snow meets it at speed the feet skid: a short smear on the snow's edge,
            // leaving it (behind the edge) or coming onto it from the ice (ahead of the edge).
            if (!skates && pace > 1.6f && now - w.SkidAt > 1.5f)
            {
                var dir = flat / pace;
                if (ground == Ground.Ice && now - w.SnowAt < .4f) Skid(w, w.SnowP - dir * .75f, w.SnowN, dir, now);
                else if (ground == Ground.Snow && now - w.IceAt < .4f) Skid(w, point, normal, dir, now);
            }
            if (ground == Ground.Ice) w.IceAt = now;

            // Skates on ice: two thin cuts.
            if (ground == Ground.Ice && skates)
            {
                var d = point - w.BladeEnd; d.y = 0;
                if (!w.Bladed || d.magnitude > 1.05f) { w.BladeEnd = point; w.Bladed = true; w.BladeSide = Vector3.zero; }
                else if (d.magnitude >= .14f)
                {
                    var side = Vector3.Cross(Vector3.up, d.normalized);
                    for (int f = -1; f <= 1; f += 2)
                    {
                        var mid = w.BladeEnd + d * .5f + side * (.11f * f);
                        Stamp(Kind.Blade, new Vector3(mid.x, point.y, mid.z), normal, d, .06f, d.magnitude + .03f);
                    }
                    w.BladeEnd = point;
                }
                return;
            }
            w.Bladed = false;

            // Standing and turning on the spot scuffs the snow under the feet.
            float yaw = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
            float turned = Mathf.Abs(Mathf.DeltaAngle(w.Yaw, yaw)); w.Yaw = yaw;
            if (pace < .35f) { w.Turned = Mathf.Max(0, w.Turned - 40 * dt) + turned; } else w.Turned = 0;
            if (w.Turned > 120 && now - w.ScuffAt > 1.2f && ground == Ground.Snow) { Stamp(Kind.Scuff, point, normal, facing, .42f, .42f); w.ScuffAt = now; w.Turned = 0; }

            // A walker whose animation sends no footfalls (the own avatar, which the stock game does not animate walking for
            // its owner; a guest out of its animator's reach): the stock clip's own footfalls on the same beat, the left
            // and right foot-down of "Stand Move" (0.833 s), "Sprint" (0.417 s) or "Crouch Move" (1.333 s) as the cycle runs.
            if (now - w.LastEvent > .9f && pace > .4f)
            {
                float cycle = w.Sprint ? .417f : w.Crouch ? 1.333f : .833f;
                float leftAt = w.Sprint ? .64f : w.Crouch ? .40f : .38f, rightAt = w.Sprint ? .08f : w.Crouch ? .90f : .86f;
                float before = w.Phase; w.Phase += dt / cycle;
                for (int turn = 0; turn < 2; turn++)
                {
                    bool left = turn == 0; float at = left ? leftAt : rightAt;
                    float next = Mathf.Floor(before - at) + 1 + at;
                    if (next <= w.Phase) { Strides++; Foot(w, left, sole + w.Forward * .1f, now, true); }
                }
                if (w.Phase > 1000) w.Phase -= 1000;
            }
            else if (pace <= .4f) w.Phase = w.Crouch ? .2f : w.Sprint ? .9f : .2f;
        }

        // (2.41) the gaits' own marks
        void TakeOff(Walker w)
        {
            var side = Vector3.Cross(Vector3.up, w.Forward);
            for (int f = -1; f <= 1; f += 2)
            {
                var at = w.SnowP + side * (f * Stance * .8f) + w.Forward * .04f;
                if (Under(at, out var p, out var n) != Ground.Snow) continue;
                lastChunk = null;
                Stamp(Kind.Kick, p, n, Quaternion.AngleAxis(f * 4, Vector3.up) * w.Forward, FootWidth * 1.05f, FootLength * 1.05f, f < 0);
                Gait("takeoff", p, lastChunk != null);
            }
            TakeOffs++;
        }
        void GetUp(Walker w)
        {
            w.Down = false; w.RestSince = -1;
            if (!w.Rested) Gait("lay", w.DownP, Body(w.DownP, w.DownN, w.DownF));
            w.Rested = false;
            // the scuffs at the body's feet end, where the legs push it up
            var at = w.DownP - w.DownF * .55f;
            if (Under(at + Vector3.up * .2f, out var p, out var n) == Ground.Snow) { lastChunk = null; Stamp(Kind.Scuff, p, n, w.DownF, .5f, .5f); Gait("getup", p, lastChunk != null); }
            at = w.DownP - w.DownF * .3f + Vector3.Cross(Vector3.up, w.DownF) * .35f;
            if (Under(at + Vector3.up * .2f, out p, out n) == Ground.Snow) Stamp(Kind.Scuff, p, n, -w.DownF, .4f, .4f);
            GetUps++;
        }
        // A body's shape pressed where it lies, tried once: full size, then (on uneven snow, where the full one does not lie
        // flat) a smaller one turned across, then a plain dent; false when the snow takes none of them.
        bool Body(Vector3 point, Vector3 normal, Vector3 forward)
        {
            lastChunk = null; Stamp(Kind.Fallen, point, normal, forward, .75f, 1.35f);
            if (lastChunk == null) Stamp(Kind.Fallen, point, normal, Vector3.Cross(Vector3.up, forward), .6f, 1.08f);
            if (lastChunk == null) Stamp(Kind.Dent, point, normal, forward, .7f, .8f);
            return lastChunk != null;
        }
        // (the first few gait marks are written to the log: what was pressed where, and whether the snow took it)
        static int gaitNotes;
        static void Gait(string what, Vector3 at, bool laid) { if (gaitNotes++ < 24) Debug.Log("[Starlight Cabaret] snow gait " + what + " at " + at.ToString("F2") + (laid ? " laid" : " refused")); }
        // Crawling: the two knees drag two grooves, the hands dab the snow ahead of them by turns; no footprints.
        void Crawling(Walker w, Vector3 point, Vector3 normal, Ground ground, float pace)
        {
            if (ground != Ground.Snow) { End(w.Trail); End(w.Knee); return; }
            if (pace < .12f) return;
            var side = Vector3.Cross(Vector3.up, w.Forward);
            var knees = point - w.Forward * .1f;
            Plough(w.Trail, Kind.Slide, knees - side * Knees, normal, w.Velocity, KneeWidth, .2f);
            Plough(w.Knee, Kind.Slide, knees + side * Knees, normal, w.Velocity, KneeWidth, .2f);
            if ((point - w.Dab).sqrMagnitude < .3f * .3f) return;
            w.Dab = point; w.DabLeft = !w.DabLeft;
            var at = point + w.Forward * .34f + side * (w.DabLeft ? -.16f : .16f);
            if (Under(at, out var p, out var n) == Ground.Snow) Stamp(Kind.Dent, p, n, w.Forward, .13f, .15f);
            Crawled++;
        }
        void Skid(Walker w, Vector3 from, Vector3 normal, Vector3 dir, float now)
        {
            w.SkidAt = now; End(w.Skid); Gait("skid", from, true);
            for (int k = 0; k <= 3; k++) Plough(w.Skid, Kind.Slide, from + dir * (k * .2f), normal, dir, .3f, .18f);
            End(w.Skid); Skids++;
        }
        // a mark just made pressed in already partly filled (a shallower hole)
        void Prefill(float fill)
        {
            if (lastChunk == null || fill <= 0) return;
            lastChunk.Fill[lastIndex] = fill; lastChunk.Stage[lastIndex] = (byte)(fill * (Stages - 1)); Rows(lastChunk, lastIndex); lastChunk.UvDirty = true;
        }
        internal static int TakeOffs, GetUps, Crawled, Skids;

        internal static int OwnCrouch, OwnFast, OwnSlide, Ends0, Ends1, Ends2, Ends3;
        internal static int TumbleSeen; internal static float TumbleHeight; internal static string Lands = "";
        static readonly RaycastHit[] below = new RaycastHit[8];
        // Just above the first ground (not a body, not a prop) within 3 m under a point.
        static Vector3 Below(Vector3 at)
        {
            int count = Physics.RaycastNonAlloc(at + Vector3.up * .2f, Vector3.down, below, 3.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue; var p = at;
            for (int i = 0; i < count; i++) if (below[i].distance < nearest && Footing(below[i].collider)) { nearest = below[i].distance; p = below[i].point; }
            return nearest < float.MaxValue ? p + Vector3.up * .1f : at;
        }

        // A foot put down (the animation's event, or the stride above).
        void Foot(Walker w, bool left, Vector3 fallback, float now, bool stride)
        {
            if (w.Air || w.Tumbling || w.Sliding || w.Crawl || now - w.Landed < .2f) return;
            var side = Vector3.Cross(Vector3.up, w.Forward);
            var bone = left ? w.LeftFoot : w.RightFoot;
            // A culled or just-teleported rig can still report a tip at its previous pose.
            Vector3 at = fallback + side * (left ? -Stance : Stance);
            if (!stride && bone)
            {
                var tip = Tip(bone);
                if ((tip - fallback).sqrMagnitude < .8f * .8f) at = tip;
            }
            // (2.41) crouched, the legs stand wider apart
            if (w.Crouch) at += side * (left ? -.045f : .045f);
            var ground = Under(at, out var point, out var normal);
            if (Mathf.Abs(fallback.y - point.y) > .3f) return;
            var forward = Quaternion.AngleAxis(left ? -6 : 6, Vector3.up) * w.Forward;
            if (ground == Ground.Snow) Press(point, normal, forward, left, w.Sprint, w.Crouch, new Vector3(w.Velocity.x, 0, w.Velocity.z).magnitude, now);
            // (floors, wood, stone, the coaches: no marks at all)
        }

        // A leg's hole (and the disturbed snow round it) where a foot went down on snow; in a trodden patch a shallow one.
        internal void Press(Vector3 point, Vector3 normal, Vector3 forward, bool left, bool sprint, bool crouch, float pace, float now)
        {
            if (!Tread(point, now, out bool packed)) return;
            float stretch = sprint ? RunStretch : 1;
            // (the disturbed snow round a hole reaches back to the step before: a walker's halos join into one trodden
            // line, which is what reads from fifteen or twenty metres; a sprint's longer stride gets a longer halo)
            float cycle = sprint ? .417f : crouch ? 1.333f : .833f;
            float halo = Mathf.Clamp(pace * cycle * .5f * 1.35f, .78f * stretch, 1.5f);
            // (in a trodden patch the packed snow takes a shallow, rounder hole and is disturbed already)
            if (AsSnow && !packed) Stamp(Kind.Trod, point + forward * (.03f - (halo - .78f * stretch) * .5f), normal, forward, .62f * 1.26f, halo * 1.1f, left);
            lastChunk = null;
            // (2.41) a sprint's leg: the long, toe-deep, smeared hole with its spray; crouched: a little shorter and wider
            // Extend the toe along the slope. If it crosses an edge, keep the
            // impression at the original planted foot instead of missing a step.
            if (sprint)
            {
                var toe = point + Vector3.ProjectOnPlane(forward, normal).normalized * .04f;
                if (Under(toe, out var p, out var n) == Ground.Snow && Mathf.Abs(p.y - toe.y) < .025f)
                    Stamp(Kind.Run, p, n, forward, FootWidth, FootLength * stretch, left);
            }
            if (lastChunk == null)
                Stamp(sprint ? Kind.Run : Kind.Foot, point, normal, forward, FootWidth * (crouch ? 1.06f : 1), FootLength * stretch * (crouch ? .92f : 1), left);
            // (steps-e: .4 left the patch freckled with ringed holes seen from above; .62 = a soft shallow dimple in the packed snow)
            if (packed && lastChunk != null) { lastChunk.Fill[lastIndex] = .62f; lastChunk.Stage[lastIndex] = (byte)(.62f * (Stages - 1)); Rows(lastChunk, lastIndex); lastChunk.UvDirty = true; }
        }

        internal static int Calls, Unknown;
        internal void FootDown(Transform visual, bool left)
        {
            Calls++;
            if (!visual || !keyOfVisual.TryGetValue(visual, out int key) || !walkers.TryGetValue(key, out var w)) { Unknown++; return; }
            float now = Time.time;
            if (now - w.Seen > .5f) return;
            w.LastEvent = now; w.Left = !left; Events++;
            // (standing, the stock animation steps only while it turns on the spot: those steps press in too, a few a second)
            var flat = new Vector3(w.Velocity.x, 0, w.Velocity.z);
            if (flat.magnitude < .25f && now - w.TurnStep < .2f) return;
            if (flat.magnitude < .25f) w.TurnStep = now;
            Foot(w, left, w.Last, now, false);
        }

        // ---------------------------------------------------------------- lumps of snow
        // Use the sphere's distance to the slope, not just its vertical clearance.
        bool OnSnow(Vector3 centre, float radius, out Vector3 point, out Vector3 normal)
        {
            if (Under(centre - Vector3.up * radius, out point, out normal) != Ground.Snow) return false;
            float distance = Vector3.Dot(centre - point, normal);
            if (Mathf.Abs(distance - radius) >= .08f) return false;
            point = centre - normal * distance;
            return true;
        }

        // A thrown ball can burst and disappear between two prop samples.
        internal static void SnowballImpact(Vector3 centre, float radius)
        {
            var p = Instance;
            if (p && radius > .06f && p.OnSnow(centre, radius, out var point, out var normal))
                p.Stamp(Kind.Dent, point, normal, Vector3.forward, radius * 2.3f, radius * 2.3f);
        }

        void Lumps(float now)
        {
            int n = NativeProps.Count;
            var cam = Camera.main; var eye = cam ? cam.transform.position : Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                if (!NativeProps.Lump(i, out var at, out float r, out _) || (at - eye).sqrMagnitude > Reach * Reach || Snowmen.StateOf(i) != 1)
                {
                    if (lumps.TryGetValue(i, out var was)) { End(was.Trail); lumps.Remove(i); }
                    continue;
                }
                if (!lumps.TryGetValue(i, out var l)) lumps.Add(i, l = new Lump { Seen = now });
                Roll(l, at, r, now);
            }
        }

        void Roll(Lump l, Vector3 at, float r, float now)
        {
            float dt = now - l.Seen; l.Seen = now;
            var delta = at - l.Last; l.Last = at;
            bool fresh = dt <= 0 || dt > .6f || delta.sqrMagnitude > 4;
            if (fresh) { End(l.Trail); l.Rolled = at; l.Fall = 0; }
            float vy = fresh ? 0 : delta.y / dt;
            if (!OnSnow(at, r, out var point, out var normal))
            {
                End(l.Trail); l.Fall = Mathf.Min(l.Fall, vy); l.Air = true; l.Rolled = at;
                return;
            }
            if (!fresh && l.Air && r > .08f && Mathf.Min(l.Fall, vy) < -1f)
                Stamp(Kind.Dent, point, normal, Vector3.forward, r * 2.3f, r * 2.3f);
            if (fresh || l.Air) l.Rolled = at;
            l.Air = false; l.Fall = 0;
            // Accumulate slow drags until there is enough motion to establish a heading.
            var d = at - l.Rolled; d.y = 0;
            // (2.30: the trough, its walls and rims: twice and a half the lump's radius across, wider as it grows; pieces every
            // third of a radius, so a curve is smooth)
            if (r > .06f) Plough(l.Trail, Kind.Roll, point, normal, d, r * 2.6f, Mathf.Max(.06f, r * .33f));
            else End(l.Trail);
            if (l.Trail.On) l.Rolled = at;
        }

        // ---------------------------------------------------------------- the animation's footfalls
        [HarmonyPatch(typeof(PlayerAvatarVisuals), "LeftFootDown"), HarmonyPostfix] static void LeftDown(PlayerAvatarVisuals __instance) => Instance?.FootDown(__instance.transform, true);
        [HarmonyPatch(typeof(PlayerAvatarVisuals), "RightFootDown"), HarmonyPostfix] static void RightDown(PlayerAvatarVisuals __instance) => Instance?.FootDown(__instance.transform, false);
        [HarmonyPatch(typeof(PlayerAvatarVisuals), "LeftFootDownSlow"), HarmonyPostfix] static void LeftDownSlow(PlayerAvatarVisuals __instance) => Instance?.FootDown(__instance.transform, true);
        [HarmonyPatch(typeof(PlayerAvatarVisuals), "RightFootDownSlow"), HarmonyPostfix] static void RightDownSlow(PlayerAvatarVisuals __instance) => Instance?.FootDown(__instance.transform, false);

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            keyOfVisual.Clear();
            foreach (var c in all) { if (c.Mesh) Destroy(c.Mesh); if (c.Go) Destroy(c.Go); }
            if (standardLook) Destroy(standardLook); else if (material) Destroy(material);
            if (snowLook) Destroy(snowLook);
            Unhook(); if (idLook) Destroy(idLook); if (winners) { winners.Release(); Destroy(winners); }
            if (yardLook) Destroy(yardLook);
            if (shading) Destroy(shading);
            if (albedo) Destroy(albedo);
            if (relief) Destroy(relief);
            if (data) Destroy(data);
        }
    }

    // A guest's picture keeps the stock avatar's animator but none of its scripts: its animation events land here.
    internal sealed class StepEvents : MonoBehaviour
    {
        void LeftFootDown() => SnowPrints.Instance?.FootDown(transform, true);
        void RightFootDown() => SnowPrints.Instance?.FootDown(transform, false);
        void LeftFootDownSlow() => SnowPrints.Instance?.FootDown(transform, true);
        void RightFootDownSlow() => SnowPrints.Instance?.FootDown(transform, false);
        void LeftFootUp() { } void RightFootUp() { } void LeftFootUpSlow() { } void RightFootUpSlow() { }
        void FootstepLight() { } void FootstepMedium() { } void FootstepHeavy() { }
        void StandToCrouch() { } void CrouchToStand() { } void CrouchToCrawl() { } void CrawlToCrouch() { }
    }
}
