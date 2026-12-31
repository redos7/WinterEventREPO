using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
namespace StarlightCabaret
{
    // Light for the lamps. The estate's bulbs are small unlit shapes that share a dozen
    // materials: from across the hall they are dots, and they can only brighten together.
    // This gives every bulb its own light, and makes the tree the centre of the hall: a body
    // under its branches, light from inside, sparkle through the needles, a star that shines,
    // and slow programmes that run up the string.
    //
    // A garland's bulb (2.35, owner: «выделяются очень слабо»; it was one pale soft spot) is a
    // glass one can see: a pear of coloured glass under a brass cap, dark but still coloured
    // when it is out; a hot filament in it when it is lit; and light around it, added to what
    // is behind, that stays a few pixels wide across the estate. Near by it is a solid thing
    // on its wire (FestiveBulbs.cs), far off a sprite of the same outline. No two neighbours
    // on a wire are of one colour. In the hall the strings play patterns, on the beat when there is
    // music (HallMoves.GarlandAt); out of doors they only breathe.
    //
    // Bulbs are found in the venue's own meshes (what is painted "Tree lamp" or "Filament" and
    // hangs like a garland: Study), so a new garland in the map glows without being listed here,
    // and lamps on the train travel with it. The rest is camera-facing sprites in two meshes, one draw call each: what
    // covers (glass, filaments, the soft glows) and what adds (halos). Each frame only what the
    // camera has before it is worked out and written, one after another from the start of the
    // buffers; places are kept until what a lamp hangs from moves, colours come from a table.
    [DefaultExecutionOrder(15700)]
    internal sealed partial class FestiveLights : MonoBehaviour
    {
        enum Kind : byte { String, Tree, Dust, Mote, Halo, Ray, Lantern, Glass }
        struct Lamp
        {
            internal Light Post; internal float PostLevel;
            internal Transform Parent; internal Vector3 Local; internal Color Tint; internal float Size, Seed, Order; internal Kind Kind; internal byte Circuit;
            // Which bulb along its wire, and what it hangs from (an index into `holders`).
            internal int Place, Holder;
            // A garland's bulb: from its middle to the wire, and the way it hangs (both in its part's metres), its number, and how many
            // lamps it counts for in the light of the hall.
            internal Vector3 Hook, Axis; internal float Lead; internal int Bulb; internal byte Count;
        }
        static readonly Dictionary<string, Color> Palette = new Dictionary<string, Color>
        {
            {"Filament honey",Hex(0xffc477)},{"Filament pearl",Hex(0xfff3cb)},{"Filament rose",Hex(0xff8196)},{"Filament amber",Hex(0xffa44a)},
            {"Tree lamp 0",Hex(0xffc17a)},{"Tree lamp 1",Hex(0xfff2c9)},{"Tree lamp 2",Hex(0xec9179)},{"Tree lamp 3",Hex(0xffdda0)},
            {"Tree lamp 4",Hex(0x98caba)},{"Tree lamp 5",Hex(0xffe2b0)},{"Tree lamp 6",Hex(0xe58884)},{"Tree lamp 7",Hex(0xfff0c4)},
        };
        // The glass of the garlands: seven colours in the hall, and out of doors the quieter five of a winter's evening.
        static readonly Color[] Glass = { Hex(0xffb02e), Hex(0xff4d5e), Hex(0x35d488), Hex(0x4f9dff), Hex(0xff7f1f), Hex(0xb871ff), Hex(0xffe2a6) };
        static readonly Color[] WinterGlass = { Hex(0xffb84a), Hex(0xffe4b0), Hex(0x7fc4ff), Hex(0xff6d62), Hex(0x62cf9b) };
        static Color Hex(int rgb) => new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, 1);
        const float Tall = 4.3f;          // the tree's height above its base
        const int DustCount = 300, MoteCount = 44;
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        Lamp[] lamps = Array.Empty<Lamp>();
        Mesh mesh, haloMesh; Vector3[] vertices, haloAt; Color32[] colours, haloColours; Vector2[] uvs; MeshRenderer glowRenderer, haloRenderer; int quads, halos;
        // What the lamps hang from: its place and whether it is shown, asked once a frame; the lamps' own places from it.
        Transform[] holders = Array.Empty<Transform>(); Matrix4x4[] held = Array.Empty<Matrix4x4>(); bool[] holds = Array.Empty<bool>(), moved = Array.Empty<bool>(); Vector3[] world = Array.Empty<Vector3>();
        // Glass, filament and halo of every colour, from out to full (Shades steps).
        const int Shades = 32; Color32[] glassShade, fireShade, haloShade; byte[] hueOf = Array.Empty<byte>();
        // The tree, measured from its own lamps: foot, height of the star, canopy radius at the foot.
        bool hasTree; Vector3 treeFoot, starAt; float treeRadius;
        readonly List<(Material paint, Color emission)> treePaints = new List<(Material, Color)>();
        float treeLevel = 1;
        Light crown; Light[] ring = Array.Empty<Light>(); float crownPower;
        // The hall's garlands also light the hall: one soft lamp for every cluster of bulbs, taking the colour and
        // the level of the bulbs around it, so the programme running along the strings plays over walls and tables.
        Light[] pools = Array.Empty<Light>(); int[] poolOf = Array.Empty<int>(); Vector4[] poolSum = Array.Empty<Vector4>(); float[] poolPower = Array.Empty<float>();
        // Which of the hall's lighting groups each sprite is in (HallLightScenes.Group: 0 elsewhere on the estate).
        byte[] scene = Array.Empty<byte>();
        /// How loud the stage is right now (0..1): the garlands answer the DJ. Set by the voice code.
        /// 0..1, how much the music lifts the lights now (2.30: HallMusic's glow, smooth and on the beat; it was the loudness
        /// of whoever was on the speakers, frame by frame).
        internal static float Beat => HallMusic.Glow / HallMoves.GlowMax;
        float beat;
        internal static int PoolCount => instance ? instance.pools.Length : 0;
        internal static int StrandProgramme => Mathf.FloorToInt(EstateCue.LightSeconds / StrandEach) % 5;
        const float StrandEach = 22f;
        internal static int Count => instance ? instance.lamps.Length : 0;
        static FestiveLights instance;

        void Awake()
        {
            instance = this;
            HallStaging.Run(Build(), "festive lights", e => { Debug.LogWarning("[Starlight Cabaret] Festive lights unavailable: " + e.GetType().Name + " " + e.Message); lamps = Array.Empty<Lamp>(); });
        }
        void OnDestroy() { if (instance == this) instance = null; foreach (var o in owned) if (o) Destroy(o); owned.Clear(); }

        static Color Shade(Material paint) { Color tint = Palette.TryGetValue(paint.name, out var known) ? known : paint.color; tint.a = 1; return tint; }
        System.Collections.IEnumerator Build()
        {
            var found = new List<Lamp>(); var tree = new List<int>(); var rest = new List<(Transform, Piece, Color)>(); var shade = BulbShader; if (shade) { solid = new Material(shade) { name = "Garland bulbs" }; owned.Add(solid); }
            foreach (var filter in GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer = filter.GetComponent<MeshRenderer>(); var source = filter.sharedMesh;
                if (!renderer || !source || !source.isReadable) continue;
                yield return null;
                var paints = renderer.sharedMaterials; if (!paints.Any(Lit)) continue;
                // The fir's own lamps, which move onto its boughs (MeasureTree).
                Vector3[] points = null;
                for (int s = 0; s < paints.Length && s < source.subMeshCount; s++)
                {
                    var paint = paints[s]; if (!paint || !paint.name.StartsWith("Tree lamp ", StringComparison.Ordinal)) continue;
                    points = points ?? source.vertices; Color tint = Shade(paint);
                    foreach (var (centre, radius) in Bulbs(points, source.GetTriangles(s)))
                    {
                        tree.Add(found.Count);
                        found.Add(new Lamp { Parent = filter.transform, Local = centre, Tint = tint, Size = Mathf.Clamp(radius * 5.5f, .19f, .30f), Seed = found.Count * 1.618f, Kind = Kind.Tree, Circuit = (byte)(Mathf.Abs(paint.name.GetHashCode()) % 4) });
                    }
                }
                if (!studied.TryGetValue(source, out var bodies)) { yield return Study(source, paints, solid); studied.TryGetValue(source, out bodies); }
                foreach (var body in bodies)
                {
                    var paint = paints[body.Paint]; var tint = Shade(paint);
                    if (body.Bulb) found.Add(new Lamp { Parent = filter.transform, Local = body.Centre, Hook = Vector3.up * body.Hook, Lead = body.Lead, Axis = Vector3.down, Tint = tint, Size = .19f, Seed = found.Count * 1.618f, Kind = Kind.String, Count = (byte)body.Old, Circuit = (byte)(Mathf.Abs(paint.name.GetHashCode()) % 4) });
                    else if (paint.name[0] == 'F') rest.Add((filter.transform, body, tint));
                }
            }
            // Order along each garland for travelling waves: position along its longer horizontal axis.
            for (int i = 0; i < found.Count; i++) { var l = found[i]; var p = transform.InverseTransformPoint(l.Parent.TransformPoint(l.Local)); l.Order = (p.x + p.z) * .35f; found[i] = l; }
            yield return null;
            yield return Thread(found);
            if (tree.Count >= 20) yield return MeasureTree(found, tree);
            yield return null;
            Balance(found);
            Glasses(found, rest);
            yield return null;
            lamps = found.ToArray();
            Pools();
            yield return null;
            scene = lamps.Select(l => HallLightScenes.Group((int)l.Kind, l.Parent ? transform.InverseTransformPoint(l.Parent.TransformPoint(l.Local)) : l.Local, l.Parent && l.Parent.name.StartsWith("Chandelier", StringComparison.Ordinal))).ToArray();
            if (lamps.Length == 0) yield break;
            yield return null;

            // Four pictures side by side: the soft glow, the fir's filament, a garland's glass (grey: the tint colours it) and what
            // burns in it.
            var sprite = new Texture2D(256, 64, TextureFormat.RGBA32, true) { name = "Lamp glow", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; owned.Add(sprite);
            var pixels = new Color32[256 * 64];
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            {
                float u = (x - 31.5f) / 31.5f, v = (y - 31.5f) / 31.5f, d = Mathf.Sqrt(u * u + v * v);
                // A long soft skirt and a small hot centre; nothing at the edge of the quad.
                float skirt = Mathf.Pow(Mathf.Clamp01(1 - d), 2.3f), core = Mathf.Exp(-(d / .17f) * (d / .17f));
                pixels[y * 256 + x] = new Color(1, 1, 1, Mathf.Clamp01(.50f * skirt + .50f * core));
                float filament = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.135f, .07f, d));
                pixels[y * 256 + x + 64] = new Color(1, 1, 1, Mathf.Clamp01(.26f * skirt + .38f * core + filament));
                // The pear: a ball low in the picture, its shoulders drawn in to the neck; the brass cap over it.
                float ball = Mathf.Sqrt(u * u + (v + .24f) * (v + .24f)) - .60f, neck = Mathf.Abs(u) - Mathf.Lerp(.50f, .19f, Mathf.InverseLerp(.02f, .52f, v)); if (v < 0 || v > .54f) neck = 1;
                float shell = Mathf.Min(ball, neck), cap = Mathf.Max(Mathf.Abs(u) - .23f, Mathf.Abs(v - .69f) - .19f);
                float glass = Mathf.Clamp01(.5f - shell * 18), brass = Mathf.Clamp01(.5f - cap * 18);
                float rim = Mathf.Clamp01(1 + shell * 5f), shine = Mathf.Exp(-((u + .24f) * (u + .24f) + (v + .02f) * (v + .02f)) / .012f);
                float grey = Mathf.Lerp(.96f - .30f * rim + .3f * shine, .34f + .16f * (Mathf.Repeat(v * 9, 1) > .5f ? 1 : 0), brass);
                pixels[y * 256 + x + 128] = new Color(Mathf.Clamp01(grey), Mathf.Clamp01(grey), Mathf.Clamp01(grey), Mathf.Max(glass, brass));
                float fire = Mathf.Sqrt(u * u + (v + .24f) * (v + .24f)) / .40f;
                pixels[y * 256 + x + 192] = new Color(1, 1, 1, Mathf.Clamp01(1.25f * Mathf.Exp(-fire * fire * 2.6f) - .09f));
            }
            sprite.SetPixels32(pixels); sprite.Apply(true, true);
            var shader = Shader.Find("Sprites/Default"); if (!shader || !shader.isSupported) shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            if (!shader) { lamps = Array.Empty<Lamp>(); yield break; }
            yield return null;
            var glow = new Material(shader) { name = "Festive glow", mainTexture = sprite, renderQueue = 3100 }; owned.Add(glow);
            var halo = HallShowRig.Additive(sprite, "Festive halo", 3095, out _); owned.Add(halo);
            holders = lamps.Select(l => l.Parent).Distinct().ToArray(); held = new Matrix4x4[holders.Length]; holds = new bool[holders.Length]; moved = new bool[holders.Length];
            { var index = new Dictionary<Transform, int>(); for (int i = 0; i < holders.Length; i++) index[holders[i]] = i; for (int i = 0; i < lamps.Length; i++) lamps[i].Holder = index[lamps[i].Parent]; }
            world = new Vector3[lamps.Length]; axes = new Vector3[lamps.Length];
            var hues = lamps.Where(l => l.Kind == Kind.String).Select(l => l.Tint).Distinct().ToList(); hueOf = lamps.Select(l => (byte)Mathf.Max(0, hues.IndexOf(l.Tint))).ToArray();
            glassShade = new Color32[hues.Count * Shades]; fireShade = new Color32[hues.Count * Shades]; haloShade = new Color32[hues.Count * Shades];
            for (int h = 0; h < hues.Count; h++) for (int k = 0; k < Shades; k++)
            {
                float light = k / (Shades - 1f); var tint = hues[h]; var body = tint * (.24f + .86f * light); body.a = 1; var fire = Color.Lerp(tint, Color.white, .72f); fire.a = .92f * light * light * (3 - 2 * light); var ring = tint; ring.a = .80f * light;
                glassShade[h * Shades + k] = body; fireShade[h * Shades + k] = fire; haloShade[h * Shades + k] = ring;
            }
            int glasses = lamps.Count(l => l.Kind == Kind.String || l.Kind == Kind.Tree || l.Kind == Kind.Glass), most = lamps.Length + glasses;
            vertices = new Vector3[most * 4]; colours = new Color32[most * 4]; uvs = new Vector2[most * 4]; haloAt = new Vector3[glasses * 4]; haloColours = new Color32[glasses * 4];
            int[] Fans(int n) { var t = new int[n * 6]; for (int i = 0; i < n; i++) { t[i * 6] = i * 4; t[i * 6 + 1] = i * 4 + 2; t[i * 6 + 2] = i * 4 + 1; t[i * 6 + 3] = i * 4; t[i * 6 + 4] = i * 4 + 3; t[i * 6 + 5] = i * 4 + 2; } return t; }
            MeshRenderer Layer(string name, Material material, Vector3[] at, Color32[] paint, Vector2[] uv, out Mesh m)
            {
                var go = new GameObject(name); go.transform.SetParent(transform, false);
                m = new Mesh { name = name, indexFormat = at.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.MarkDynamic(); owned.Add(m);
                m.vertices = at; m.colors32 = paint; m.uv = uv; m.SetTriangles(Fans(at.Length / 4), 0, false); m.bounds = new Bounds(Vector3.zero, Vector3.one * 2000);
                go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = material; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; return r;
            }
            yield return null;
            glowRenderer = Layer("Festive glow", glow, vertices, colours, uvs, out mesh);
            var ringUv = new Vector2[glasses * 4]; for (int i = 0; i < glasses; i++) { ringUv[i * 4] = new Vector2(0, 0); ringUv[i * 4 + 1] = new Vector2(.25f, 0); ringUv[i * 4 + 2] = new Vector2(.25f, 1); ringUv[i * 4 + 3] = new Vector2(0, 1); }
            haloRenderer = Layer("Festive halo", halo, haloAt, haloColours, ringUv, out haloMesh);
            if (solid) yield return Shells();
            Debug.Log("[Starlight Cabaret] Festive lights: " + lamps.Count(l => l.Kind == Kind.String) + " garland lamps, " + lamps.Count(l => l.Kind == Kind.Tree) + " tree lamps" + (hasTree ? ", tree " + Tall.ToString("F1") + " m at " + treeFoot : ", no tree"));
        }

        // Along each wire, bulb after bulb: the number of each (its Place, what a pattern counts by) and a glass unlike the ones
        // that hang near it.
        System.Collections.IEnumerator Thread(List<Lamp> found)
        {
            var strings = new List<int>(); for (int i = 0; i < found.Count; i++) if (found[i].Kind == Kind.String) strings.Add(i);
            var at = new Vector3[found.Count]; foreach (int i in strings) at[i] = transform.InverseTransformPoint(found[i].Parent.TransformPoint(found[i].Local));
            const float cell = 1.4f; var grid = new Dictionary<Vector3Int, List<int>>();
            Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.y / cell), Mathf.FloorToInt(p.z / cell));
            foreach (int i in strings) { var k = Key(at[i]); if (!grid.TryGetValue(k, out var list)) grid[k] = list = new List<int>(); list.Add(i); }
            var done = new HashSet<int>(); var hue = new Dictionary<int, int>(); int place = 0, work = 0; var weight = new float[8];
            IEnumerable<int> Near(Vector3 p) { var k = Key(p); for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++) if (grid.TryGetValue(k + new Vector3Int(x, y, z), out var list)) foreach (int j in list) yield return j; }
            foreach (int start in strings)
            {
                if (done.Contains(start)) continue;
                place += 3;
                for (int i = start; i >= 0;)
                {
                    done.Add(i); var l = found[i]; l.Place = place; bool hall = HallLightScenes.InHall(at[i]); var glass = hall ? Glass : WinterGlass;
                    // The colour least seen around it; between equals the next one round, so that a wire goes through them all.
                    for (int c = 0; c < glass.Length; c++) weight[c] = .02f * ((c - place % glass.Length + glass.Length) % glass.Length);
                    int next = -1; float best = 1.3f * 1.3f; int one = -1, two = -1; float near = 1, across = 1;
                    foreach (int j in Near(at[i]))
                    {
                        if (j == i) continue; float d = (at[j] - at[i]).sqrMagnitude;
                        if (d < near && found[j].Parent == l.Parent) { near = d; one = j; }
                        if (hue.TryGetValue(j, out int h)) { if (h < glass.Length) weight[h] += 1 / (.05f + d); }
                        if (!done.Contains(j) && d < best) { best = d; next = j; }
                    }
                    // The wire at this bulb: from its neighbour on one side to the one on the other.
                    if (one >= 0) foreach (int j in Near(at[i])) { if (j == i || found[j].Parent != l.Parent) continue; float d = (at[j] - at[i]).sqrMagnitude; if (d < across && Vector3.Dot(at[j] - at[i], at[one] - at[i]) < 0) { across = d; two = j; } }
                    l.Axis = l.Parent.InverseTransformDirection(transform.TransformDirection(Hang(one < 0 ? Vector3.zero : at[one] - (two < 0 ? at[i] : at[two]), place)));
                    int pick = 0; for (int c = 1; c < glass.Length; c++) if (weight[c] < weight[pick]) pick = c;
                    hue[i] = pick; l.Tint = glass[pick]; l.Circuit = (byte)(place & 3); found[i] = l; place++; i = next;
                    if (++work % 60 == 0) yield return null;
                }
            }
        }

        // The rest of the estate. Every lantern and lamp gets a soft glow of its own colour, and the few
        // rooms that read flat or dim next to their neighbours are brought up: seen in the game's own
        // frames, the entrance wing and the station hall were lit by one or two lamps from the ceiling.
        static readonly (string name, float power, float range)[] Lift =
        {
            ("Entry amber", 1.15f, 1.35f), ("Cloakroom lamp", 1.25f, 1.15f), ("Station side", 1.7f, 1.45f), ("Platform apron", 1.35f, 1.2f),
            ("Ticket office pendant", 1.2f, 1.1f), ("Ice arcade uplight", 1.6f, 1.35f), ("Bell crossing", 1.35f, 1.2f), ("Keepsake glow", 1.2f, 1.1f),
        };
        // Give the travelling patterns room on lacquer and brass. Keep
        // the original fill if the additive material is unavailable.
        static readonly (string name,float level)[] ParlourFill={
            ("Cloakroom lamp", .73f), ("Station side", .55f), ("Platform apron", .44f),
            ("Ticket office pendant", .47f), ("Keepsake glow", .48f), ("Workshop pendant", .65f),
            ("Postal cabinet glow", .64f), ("Post desk lamp", .83f), ("Bell room lamp", .72f),
            ("Stone mantel bounce", .73f), ("Observatory chart", .79f)
        };
        void Balance(List<Lamp> found)
        {
            bool reflected=FireKit.Supported && FireKit.Sparks;
            foreach (var light in GetComponentsInChildren<Light>(true))
            {
                string name = light.name;
                if(reflected)foreach(var entry in ParlourFill)
                    if(name.StartsWith(entry.name,StringComparison.Ordinal))light.intensity*=entry.level;
                foreach (var lift in Lift) if (name.StartsWith(lift.name, StringComparison.Ordinal)) { light.intensity *= lift.power; light.range *= lift.range; }
                bool fixture = name.IndexOf("lantern", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("lamp", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("pendant", StringComparison.OrdinalIgnoreCase) >= 0
                    || name.StartsWith("Chandelier", StringComparison.Ordinal) || name.IndexOf("marker", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!fixture || name.StartsWith("Tree ", StringComparison.Ordinal) || light.type != LightType.Point) continue;
                var tint = Color.Lerp(light.color, Color.white, .25f); tint.a = 1;
                found.Add(new Lamp { Parent = light.transform, Post = name == "Grounds lamp" ? light : null, PostLevel = light.intensity, Local = Vector3.zero, Tint = tint, Size = name.StartsWith("Chandelier", StringComparison.Ordinal) ? .38f : .5f, Seed = found.Count * .77f, Kind = Kind.Lantern });
            }
            if (!hasTree) return;
            // The entrance wing was one lamp in the middle of the ceiling: every wall the same grey. Four brass
            // wall lamps give it pools of warm light and shadow between them. (Positions are the wing's own walls.)
            Sconce(found, new Vector3(-2.15f, 2.12f, -7.60f), Vector3.back); Sconce(found, new Vector3(2.15f, 2.12f, -7.60f), Vector3.back);
            Sconce(found, new Vector3(-4.91f, 2.12f, -13.07f), Vector3.right); Sconce(found, new Vector3(4.91f, 2.12f, -13.07f), Vector3.left);
            Glow("Station hall glow", new Vector3(0.4f, 2.2f, -36.6f), Hex(0xffb878), 1.5f, 4.4f);
            // The ice arcade stood in the dark under its own uplights: light from within the ice, low and cold.
            foreach (float z in new[] { -10.5f, -4.2f, 2.0f }) Glow("Ice arcade glow " + z, new Vector3(-34.6f, 1.3f, z), new Color(.55f, .86f, 1f), 1.7f, 7.2f);
        }

        // A wall lamp: brass plate and arm, a warm glass, its light and its glow.
        Material brass, glass;
        void Sconce(List<Lamp> found, Vector3 at, Vector3 outward)
        {
            if (!brass)
            {
                brass = new Material(WardrobeModels.LitShader()) { name = "Sconce brass" }; owned.Add(brass);
                var colour = new Color(.62f, .43f, .18f, 1);
                if (brass.HasProperty("_Color")) brass.SetColor("_Color", colour); if (brass.HasProperty("_BaseColor")) brass.SetColor("_BaseColor", colour);
                if (brass.HasProperty("_Metallic")) brass.SetFloat("_Metallic", .8f); if (brass.HasProperty("_Glossiness")) brass.SetFloat("_Glossiness", .55f); if (brass.HasProperty("_Smoothness")) brass.SetFloat("_Smoothness", .55f);
                var shader = Shader.Find("Sprites/Default"); glass = new Material(shader ? shader : WardrobeModels.LitShader()) { name = "Sconce glass", color = new Color(1f, .82f, .52f, 1) }; owned.Add(glass);
            }
            var root = new GameObject("Entrance wall lamp"); root.transform.SetParent(transform, false); root.transform.localPosition = at; root.transform.localRotation = Quaternion.LookRotation(outward, Vector3.up);
            void Part(PrimitiveType shape, Vector3 local, Vector3 scale, Material paint)
            {
                var part = GameObject.CreatePrimitive(shape); var collider = part.GetComponent<Collider>(); if (collider) Destroy(collider);
                part.transform.SetParent(root.transform, false); part.transform.localPosition = local; part.transform.localScale = scale;
                var renderer = part.GetComponent<Renderer>(); renderer.sharedMaterial = paint; renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            Part(PrimitiveType.Cube, new Vector3(0, 0, .015f), new Vector3(.11f, .24f, .03f), brass);
            Part(PrimitiveType.Cube, new Vector3(0, -.05f, .09f), new Vector3(.025f, .025f, .15f), brass);
            Part(PrimitiveType.Cylinder, new Vector3(0, -.035f, .16f), new Vector3(.075f, .012f, .075f), brass);
            Part(PrimitiveType.Sphere, new Vector3(0, .05f, .16f), new Vector3(.105f, .15f, .105f), glass);
            var light = Glow("Entrance wall lamp light", at + outward * .22f + Vector3.up * .05f, Hex(0xffb267), 1.25f, 3.9f);
            found.Add(new Lamp { Parent = light.transform, Local = Vector3.zero, Tint = Hex(0xffd9a0), Size = .42f, Seed = found.Count * .77f, Kind = Kind.Lantern });
        }

        // Group a paint's triangles into separate bulbs: centres that lie within a bulb's length of each other.
        static IEnumerable<(Vector3 centre, float radius)> Bulbs(Vector3[] points, int[] triangles)
        {
            const float cell = .12f, reach = .085f;
            var grid = new Dictionary<Vector3Int, List<int>>(); var sum = new List<Vector3>(); var count = new List<int>(); var far = new List<float>();
            for (int t = 0; t + 2 < triangles.Length; t += 3)
            {
                var c = (points[triangles[t]] + points[triangles[t + 1]] + points[triangles[t + 2]]) / 3f;
                var key = new Vector3Int(Mathf.FloorToInt(c.x / cell), Mathf.FloorToInt(c.y / cell), Mathf.FloorToInt(c.z / cell)); int home = -1;
                for (int dx = -1; dx <= 1 && home < 0; dx++) for (int dy = -1; dy <= 1 && home < 0; dy++) for (int dz = -1; dz <= 1 && home < 0; dz++)
                    if (grid.TryGetValue(key + new Vector3Int(dx, dy, dz), out var near))
                        foreach (int k in near) if ((sum[k] / count[k] - c).sqrMagnitude < reach * reach) { home = k; break; }
                if (home < 0)
                {
                    home = sum.Count; sum.Add(Vector3.zero); count.Add(0); far.Add(0);
                    if (!grid.TryGetValue(key, out var list)) grid[key] = list = new List<int>();
                    list.Add(home);
                }
                sum[home] += c; count[home]++;
                far[home] = Mathf.Max(far[home], (sum[home] / count[home] - c).magnitude);
            }
            for (int k = 0; k < sum.Count; k++) if (count[k] >= 4) yield return (sum[k] / count[k], Mathf.Max(.03f, far[k]));
        }

        System.Collections.IEnumerator MeasureTree(List<Lamp> found, List<int> tree)
        {
            var at = tree.Select(i => transform.InverseTransformPoint(found[i].Parent.TransformPoint(found[i].Local))).ToArray();
            float top = at.Max(p => p.y);
            // The star is painted like a lamp and sits alone above the string.
            var star = Enumerable.Range(0, at.Length).Where(k => at[k].y > top - .34f).ToArray();
            var body = Enumerable.Range(0, at.Length).Except(star).ToArray(); if (body.Length < 12) yield break;
            var axis = new Vector3(body.Average(k => at[k].x), 0, body.Average(k => at[k].z));
            float foot = body.Min(k => at[k].y) - .73f;
            var parent = found[tree[0]].Parent;
            var random = new System.Random(1224);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            // The tree itself is grown here (HallTree); the map's lamps move onto its boughs.
            Transform grown = null;
            HallStaging.Run(HallTree.Raise(transform, owned, t => grown = t), "hall tree", e => { Debug.LogWarning("[Starlight Cabaret] Hall tree unavailable: " + e.GetType().Name + " " + e.Message); });
            yield return null;
            if (grown)
            {
                treeFoot = grown.localPosition; starAt = treeFoot + HallTree.Star; treeRadius = HallTree.Radius; hasTree = true;
                foreach (var paint in grown.GetComponentsInChildren<MeshRenderer>(true).Select(r => r.sharedMaterial).Distinct())
                    if (paint && paint.HasProperty("_EmissionColor"))
                        treePaints.Add((paint, paint.GetColor("_EmissionColor")));
                // Seats are dealt out at random, or each colour of lamp would take a band of the tree.
                var seat = Enumerable.Range(0, body.Length).ToArray();
                for (int k = seat.Length - 1; k > 0; k--) { int j = random.Next(k + 1); (seat[k], seat[j]) = (seat[j], seat[k]); }
                for (int k = 0; k < body.Length; k++)
                {
                    var l = found[tree[body[k]]]; var where = HallTree.LampSeat(seat[k], body.Length);
                    // Keep the points of light distinct against the dark needles.
                    l.Size *= .62f;
                    l.Tint = Color.Lerp(l.Tint, Hex(0xffedbb), .36f);
                    l.Parent = transform; l.Local = treeFoot + where; l.Order = Mathf.Clamp01(where.y / Tall); found[tree[body[k]]] = l;
                }
                foreach (int k in star) { var l = found[tree[k]]; l.Size = 0; found[tree[k]] = l; }
            }
            else
            {
                starAt = new Vector3(axis.x, star.Average(k => at[k].y), axis.z); treeFoot = new Vector3(axis.x, foot, axis.z);
                // Lamps hang at the tips of the branches: the canopy's outline is a cone through them.
                var spread = body.Select(k => new Vector2(at[k].x - axis.x, at[k].z - axis.z).magnitude / Mathf.Max(.12f, 1 - (at[k].y - foot) / Tall)).OrderBy(r => r).ToArray();
                treeRadius = Mathf.Clamp(spread[spread.Length * 3 / 4], .9f, 1.9f); hasTree = true;
                for (int k = 0; k < at.Length; k++)
                {
                    var l = found[tree[k]]; l.Order = Mathf.Clamp01((at[k].y - foot) / Tall);
                    if (Array.IndexOf(star, k) >= 0) l.Size = 0;   // replaced by the star's own light below
                    found[tree[k]] = l;
                }
            }
            // Sparkle through the needles: small warm points inside the canopy, densest near the surface.
            for (int i = 0; i < DustCount; i++)
            {
                float h = R(grown ? HallTree.Low : .5f, Tall * .95f), edge = grown ? HallTree.Envelope(h) : treeRadius * (1 - h / Tall), r = edge * (grown ? R(.62f, 1.0f) : R(.80f, 1.08f)) + .03f, a = R(0, Mathf.PI * 2);
                var tint = i % 7 == 0 ? Hex(0xffd0d8) : i % 5 == 0 ? Hex(0xc8f0e4) : i % 3 == 0 ? Hex(0xfff6dc) : Hex(0xffd58a);
                found.Add(new Lamp { Parent = transform, Local = treeFoot + new Vector3(r * Mathf.Cos(a), h, r * Mathf.Sin(a)), Tint = tint, Size = R(.05f, .105f), Seed = R(0, 100), Order = h / Tall, Kind = Kind.Dust });
            }
            // Slow glitter drifting down around it.
            for (int i = 0; i < MoteCount; i++)
                found.Add(new Lamp { Parent = transform, Local = new Vector3(R(.25f, 1.25f), R(0, 1), R(0, Mathf.PI * 2)), Tint = i % 3 == 0 ? Hex(0xfff3d0) : Hex(0xffcf7a), Size = R(.022f, .04f), Seed = R(0, 100), Kind = Kind.Mote });
            // The star: a wide halo, a bright heart and eight rays.
            found.Add(new Lamp { Parent = transform, Local = starAt, Tint = Hex(0xffe9b0), Size = .95f, Seed = 3.1f, Kind = Kind.Halo });
            found.Add(new Lamp { Parent = transform, Local = starAt, Tint = Hex(0xfffbea), Size = .34f, Seed = 9.7f, Kind = Kind.Halo });
            for (int i = 0; i < 4; i++) found.Add(new Lamp { Parent = transform, Local = starAt, Tint = Hex(0xfff1c6), Size = i % 2 == 0 ? 1.25f : .8f, Seed = i, Order = i * Mathf.PI / 4, Kind = Kind.Ray });
            if (!grown) Body(parent);
            // Light on the tree comes from around it, as from its own lamps: three slow colours that take turns with the string.
            ring = new Light[3]; var hues = new[] { Hex(0xffb65c), Hex(0xff8f7a), Hex(0xffd9a0) };
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2 / 3 + 2.6f, r = treeRadius * (1 - (.22f + .22f * i)) + .75f;
                ring[i] = Glow("Tree glow " + i, treeFoot + new Vector3(r * Mathf.Cos(a), Tall * (.22f + .22f * i), r * Mathf.Sin(a)), hues[i], 1.45f, 3.6f);
            }
            crown = Glow("Tree star light", starAt + Vector3.up * .05f, Hex(0xffe6b4), crownPower = 1.7f, 5.6f);
            // The big star over the stage shines the same way.
            var stage = new Vector3(0, 4.52f, 6.40f);
            found.Add(new Lamp { Parent = transform, Local = stage, Tint = Hex(0xffd873), Size = 2.3f, Seed = 5.3f, Kind = Kind.Halo });
            found.Add(new Lamp { Parent = transform, Local = stage, Tint = Hex(0xfff3c4), Size = .46f, Seed = 6.1f, Kind = Kind.Halo });
            for (int i = 0; i < 4; i++) found.Add(new Lamp { Parent = transform, Local = stage, Tint = Hex(0xffeea8), Size = i % 2 == 0 ? 2.0f : 1.25f, Seed = i + 4, Order = i * Mathf.PI / 4 + .3f, Kind = Kind.Ray });
        }
        Light Glow(string name, Vector3 local, Color colour, float power, float range)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false); go.transform.localPosition = local;
            var light = go.AddComponent<Light>(); light.type = LightType.Point; light.color = colour; light.intensity = power; light.range = range; light.shadows = LightShadows.None;
            return light;
        }

        // The fir model is all branch and no depth: through it one sees the window. A dark tiered
        // body under the branches gives it mass, in the same cut as the snowy firs outside.
        void Body(Transform like)
        {
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>(); var random = new System.Random(77);
            const int tiers = 9, teeth = 22;
            for (int tier = 0; tier < tiers; tier++)
            {
                float low = Mathf.Lerp(.40f, Tall * .88f, tier / (float)tiers), high = Mathf.Min(Tall * .985f, low + Tall * .27f);
                // Two skirts a tier, the inner one turned half a tooth, so the edge is ragged from every side.
                for (int layer = 0; layer < 2; layer++)
                {
                    float wide = treeRadius * (1 - low / Tall) * (layer == 0 ? .84f : .74f); int apex = verts.Count;
                    verts.Add(new Vector3(0, high - layer * .05f, 0)); uvs.Add(new Vector2(.5f, 1));
                    for (int i = 0; i < teeth; i++)
                    {
                        float a = (i + tier * .37f + layer * .5f) / teeth * Mathf.PI * 2, jag = (float)random.NextDouble();
                        float r = wide * (i % 2 == 0 ? .92f + .16f * jag : .66f + .12f * jag);
                        verts.Add(new Vector3(r * Mathf.Cos(a), low - (i % 2 == 0 ? .06f + .12f * jag : 0) + layer * .07f, r * Mathf.Sin(a))); uvs.Add(new Vector2(i * 1.7f, 0));
                    }
                    for (int i = 0; i < teeth; i++) { tris.Add(apex); tris.Add(apex + 1 + (i + 1) % teeth); tris.Add(apex + 1 + i); }
                }
            }
            var body = new Mesh { name = "Fir body" }; owned.Add(body); body.SetVertices(verts); body.SetUVs(0, uvs); body.SetTriangles(tris, 0); body.RecalculateNormals(); body.RecalculateBounds();
            var go = new GameObject("Fir body"); go.transform.SetParent(transform, false); go.transform.localPosition = treeFoot;
            go.AddComponent<MeshFilter>().sharedMesh = body; var renderer = go.AddComponent<MeshRenderer>();
            // Needles: streaks of lighter green running down the boughs.
            var needles = new Texture2D(64, 64, TextureFormat.RGB24, true) { name = "Fir needles", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear }; owned.Add(needles);
            var px = new Color32[64 * 64]; var streak = new float[64];
            for (int x = 0; x < 64; x++) streak[x] = (float)random.NextDouble();
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            {
                float n = .55f * streak[x] + .25f * streak[(x * 3 + y / 5) & 63] + .20f * (float)random.NextDouble(), tip = 1 - y / 63f;
                var c = Color.Lerp(new Color(.030f, .105f, .058f), new Color(.105f, .30f, .13f), n * n) * (.72f + .5f * tip);
                px[y * 64 + x] = new Color(c.r, c.g, c.b, 1);
            }
            needles.SetPixels32(px); needles.Apply(true, true);
            var paint = new Material(WardrobeModels.LitShader()) { name = "Fir body" }; owned.Add(paint);
            if (paint.HasProperty("_MainTex")) paint.SetTexture("_MainTex", needles); if (paint.HasProperty("_BaseMap")) paint.SetTexture("_BaseMap", needles);
            if (paint.HasProperty("_Color")) paint.SetColor("_Color", Color.white); if (paint.HasProperty("_BaseColor")) paint.SetColor("_BaseColor", Color.white);
            if (paint.HasProperty("_Glossiness")) paint.SetFloat("_Glossiness", .06f); if (paint.HasProperty("_Smoothness")) paint.SetFloat("_Smoothness", .06f); if (paint.HasProperty("_Metallic")) paint.SetFloat("_Metallic", 0);
            // Lit from inside by its own lamps: never a black shape, whatever stands between it and a light.
            if (paint.HasProperty("_EmissionMap")) { paint.SetTexture("_EmissionMap", needles); paint.SetColor("_EmissionColor", new Color(.33f, .32f, .24f)); paint.EnableKeyword("_EMISSION"); paint.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            if (paint.HasProperty("_Cull")) paint.SetInt("_Cull", 0);
            renderer.sharedMaterial = paint; renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
        }

        // Light from the garlands of the hall. Bulbs are gathered by where they hang (cells of three and a half
        // metres under the glass roof); each cluster gets a lamp at its middle. The eight fixed amber lamps the
        // model came with are replaced by these.
        void Pools()
        {
            poolOf = Enumerable.Repeat(-1, lamps.Length).ToArray();
            var cells = new Dictionary<(int, int), List<int>>();
            for (int i = 0; i < lamps.Length; i++)
            {
                if (lamps[i].Kind != Kind.String || !lamps[i].Parent) continue;
                var p = transform.InverseTransformPoint(lamps[i].Parent.TransformPoint(lamps[i].Local));
                if (Mathf.Abs(p.x) > 8.6f || p.z < -7.6f || p.z > 8.6f || p.y < 1.8f || p.y > 8f) continue;   // the cabaret hall
                var key = (Mathf.FloorToInt(p.x / 3.5f), Mathf.FloorToInt(p.z / 3.5f));
                if (!cells.TryGetValue(key, out var list)) cells[key] = list = new List<int>();
                list.Add(i);
            }
            var made = new List<Light>(); var power = new List<float>();
            int Old(List<int> cell) => cell.Sum(i => Mathf.Max(1, lamps[i].Count));
            foreach (var cell in cells.Values.Where(c => Old(c) >= 5).OrderByDescending(Old).Take(16))
            {
                Vector3 middle = Vector3.zero; foreach (int i in cell) middle += transform.InverseTransformPoint(lamps[i].Parent.TransformPoint(lamps[i].Local)); middle /= cell.Count;
                var light = Glow("Garland glow " + made.Count, middle + Vector3.down * .45f, new Color(1f, .7f, .4f), 0, 6.2f);
                foreach (int i in cell) poolOf[i] = made.Count;
                made.Add(light); power.Add(Mathf.Lerp(.55f, 1.15f, Mathf.Clamp01(Old(cell) / 22f)));
            }
            pools = made.ToArray(); poolPower = power.ToArray(); poolSum = new Vector4[pools.Length];
            if (pools.Length == 0) return;
            foreach (var old in GetComponentsInChildren<Light>(true)) if (old.name.StartsWith("Garland amber pool", StringComparison.Ordinal)) { old.intensity = 0; old.enabled = false; Destroy(old); }
            Debug.Log("[Starlight Cabaret] Garland light: " + pools.Length + " lamps follow " + poolOf.Count(x => x >= 0) + " bulbs of the hall");
        }
        // Five programmes take turns on the strings, each fading into the next: a steady glow, lights running
        // along the wire, the four circuits in turn, a sparkle, and a slow tide. In the hall they are the
        // patterns the music plays (HallMoves), at a walking pace; out of doors a quiet breath of the same.
        static float Strand(float t, int place, float order, float seed, bool hall)
        {
            float turn = t / StrandEach; int now = Mathf.FloorToInt(turn) % 5; float within = turn - Mathf.Floor(turn);
            float mix = Mathf.SmoothStep(0, 1, Mathf.Clamp01((within - .86f) / .14f));
            float a = OneStrand(now, t, place, order, seed, hall);
            return mix <= 0 ? a : Mathf.Lerp(a, OneStrand((now + 1) % 5, t, place, order, seed, hall), mix);
        }
        static float OneStrand(int programme, float t, int place, float order, float seed, bool hall)
        {
            if (!hall)
                switch (programme)
                {
                    case 1: return .52f + .48f * Mathf.Pow(.5f + .5f * Mathf.Cos(Mathf.PI * 2 * (order * .55f - t * .20f)), 2f);
                    case 2: return .50f + .50f * (.5f + .5f * Mathf.Cos(Mathf.PI * 2 * (t * .14f - place * .25f)));
                    case 4: return .54f + .46f * (.5f + .5f * Mathf.Sin(order * .7f - t * .7f));
                    default: return .82f + .13f * Mathf.Sin(t * .7f + seed) + .05f * Mathf.Sin(t * 2.1f + seed * 4.1f);
                }
            switch (programme)
            {
                case 1: return .10f + .90f * HallMoves.OnePattern(0, t * .85f, place, order);
                case 2: return .10f + .90f * HallMoves.OnePattern(2, t * .55f, place, order);
                case 3: return .16f + .84f * Mathf.Pow(Mathf.Abs(Mathf.Sin(t * (.8f + .13f * (seed % 5)) + seed * 3.7f)), 5f);
                case 4: return .10f + .90f * HallMoves.OnePattern(3, t * .5f, place, order);
                default: return .86f + .10f * Mathf.Sin(t * .7f + seed) + .04f * Mathf.Sin(t * 2.6f + seed * 4.1f);
            }
        }
        // Four slow programmes take turns on the tree; one lamp is never fully dark.
        static float Programme(float t, float order, float seed)
        {
            const float each = 26f; float turn = t / each; int now = Mathf.FloorToInt(turn) & 3; float within = turn - Mathf.Floor(turn);
            float mix = Mathf.SmoothStep(0, 1, Mathf.Clamp01((within - .88f) / .12f));
            return Mathf.Lerp(One(now, t, order, seed), One((now + 1) & 3, t, order, seed), mix);
        }
        static float One(int programme, float t, float order, float seed)
        {
            switch (programme)
            {
                case 0: return .78f + .22f * Mathf.Sin(t * .9f + seed);                                                   // breathing, each lamp on its own
                case 1: return .42f + .58f * Mathf.Pow(.5f + .5f * Mathf.Cos(Mathf.PI * 2 * (order * 2.5f - t * .22f)), 2f);  // bands climbing to the star
                case 2: return .50f + .50f * Mathf.Pow(Mathf.Abs(Mathf.Sin(t * (1.1f + .13f * (seed % 5)) + seed * 3.7f)), 6f) + .25f * Mathf.Sin(t * .5f + seed); // twinkle
                default: return .55f + .45f * (.5f + .5f * Mathf.Sin(t * 1.25f + Mathf.Floor(seed * 1.9f) % 3 * Mathf.PI * 2 / 3));  // three circuits taking turns
            }
        }

        void Quad(Vector3 at, Vector3 a, Vector3 b, Color32 paint, float u)
        {
            int v = quads++ * 4; vertices[v] = new Vector3(at.x - a.x - b.x, at.y - a.y - b.y, at.z - a.z - b.z); vertices[v + 1] = new Vector3(at.x + a.x - b.x, at.y + a.y - b.y, at.z + a.z - b.z);
            vertices[v + 2] = new Vector3(at.x + a.x + b.x, at.y + a.y + b.y, at.z + a.z + b.z); vertices[v + 3] = new Vector3(at.x - a.x + b.x, at.y - a.y + b.y, at.z - a.z + b.z);
            colours[v] = colours[v + 1] = colours[v + 2] = colours[v + 3] = paint;
            uvs[v] = new Vector2(u, 0); uvs[v + 1] = new Vector2(u + .25f, 0); uvs[v + 2] = new Vector2(u + .25f, 1); uvs[v + 3] = new Vector2(u, 1);
        }
        void Halo(Vector3 at, Vector3 a, Vector3 b, Color32 paint)
        {
            int v = halos++ * 4; haloAt[v] = new Vector3(at.x - a.x - b.x, at.y - a.y - b.y, at.z - a.z - b.z); haloAt[v + 1] = new Vector3(at.x + a.x - b.x, at.y + a.y - b.y, at.z + a.z - b.z);
            haloAt[v + 2] = new Vector3(at.x + a.x + b.x, at.y + a.y + b.y, at.z + a.z + b.z); haloAt[v + 3] = new Vector3(at.x - a.x + b.x, at.y - a.y + b.y, at.z - a.z + b.z);
            haloColours[v] = haloColours[v + 1] = haloColours[v + 2] = haloColours[v + 3] = paint;
        }
        // A garland's bulb hung at `wire` along `axis`: the light around it, and from a dozen metres the sprite over its solid shape.
        void Bulb(int hue, float own, Vector3 wire, Vector3 axis, Vector3 eye, float far, float zoom, float light, Vector3 right, Vector3 up)
        {
            float seen = far * zoom, half = Half(own, seen); int shade = hue * Shades + (int)(light * (Shades - 1) + .5f); var at = wire + axis * (1.12f * half);
            // Far off it stands a little in front of what is behind it; near by exactly where it is.
            float front = solid ? .13f * Mathf.SmoothStep(0, 1, (seen - 4) / 7) : .06f; at += (eye - at) * Mathf.Min(.4f, front / Mathf.Max(.2f, far));
            float flat = solid ? Mathf.SmoothStep(0, 1, (seen - SpriteFrom) / (SpriteFull - SpriteFrom)) : 1;
            if (flat > .004f)
            {
                // Upright on the picture as the bulb hangs, shorter when one looks along it.
                float x = -Vector3.Dot(axis, right), y = -Vector3.Dot(axis, up), long_ = Mathf.Sqrt(x * x + y * y); Vector3 a = right, b = up;
                if (long_ > .05f) { x /= long_; y /= long_; b = right * x + up * y; a = right * y - up * x; }
                a *= half; b *= half * Mathf.Max(.7f, long_); var mid = at + b * .24f; var paint = glassShade[shade]; paint.a = (byte)(255 * flat); Quad(mid, a, b, paint, .5f);
                if (light >= .04f && far < 45) { paint = fireShade[shade]; paint.a = (byte)(paint.a * flat); Quad(mid, a, b, paint, .75f); }
            }
            if (light < .04f) return;
            float wide = Mathf.Max(Mathf.Min(half * 4.4f, own * 3.3f), seen * .0210f) * (.78f + .22f * light); Halo(at, right * wide, up * wide, haloShade[shade]);
        }
        static void Send(Mesh m, Vector3[] at, Color32[] paint, Vector2[] uv, int count, ref int sent)
        {
            const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;
            // The buffers keep their size; only the quads written this frame are drawn.
            int upTo = Mathf.Max(1, count) * 4; if (count == 0) for (int v = 0; v < 4; v++) at[v] = Vector3.zero; sent = count;
            m.SetVertices(at, 0, at.Length, quiet); m.SetColors(paint, 0, paint.Length, quiet); if (uv != null) m.SetUVs(0, uv, 0, uv.Length, quiet);
            m.SetSubMesh(0, new SubMeshDescriptor(0, upTo / 4 * 6), quiet);
        }
        int quadsSent, halosSent;

        void LateUpdate()
        {
            if (lamps.Length == 0 || !glowRenderer || !haloRenderer) return;
            ShowShells(); var cam = Camera.main; if (haloRenderer.enabled != glowRenderer.enabled) haloRenderer.enabled = glowRenderer.enabled; if (!cam || !glowRenderer.enabled) return;
            // The tree uses the same scene dimmer for the lamps and the light
            // reflected in its ornaments. Avoid any material writes at rest.
            float levelTree = HallLightScenes.Level(HallLightScenes.Tree);
            if (levelTree != treeLevel)
            {
                treeLevel = levelTree;
                foreach (var (paint, emission) in treePaints)
                    if (paint) paint.SetColor("_EmissionColor", emission * Mathf.Lerp(.12f, 1, treeLevel));
            }
            float t = EstateCue.LightSeconds; Vector3 eye = cam.transform.position, right = cam.transform.right, up = cam.transform.up, home = transform.position;
            float starPulse = .86f + .14f * Mathf.Sin(t * 1.7f) + .05f * Mathf.Sin(t * 4.3f);
            // The music's lift, already eased (HallMusic): no flash.
            HallMusic.Tick(); beat = Beat;
            for (int k = 0; k < poolSum.Length; k++) poolSum[k] = Vector4.zero;
            for (int k = 0; k < holders.Length; k++)
            {
                var h = holders[k]; bool on = h && h.gameObject.activeInHierarchy; moved[k] = false;
                if (on) { var m = h.localToWorldMatrix; if (!holds[k] || m != held[k]) { held[k] = m; moved[k] = true; } }
                holds[k] = on;
            }
            // The camera's view as four sides and a front (a lamp's halo may still show when the lamp itself is just outside).
            Vector3 ahead = cam.transform.forward; float tall = Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad), broad = tall * cam.aspect, tallOut = Mathf.Sqrt(1 + tall * tall) * 1.2f, broadOut = Mathf.Sqrt(1 + broad * broad) * 1.2f;
            Vector3 eyeHome = eye - home; quads = halos = 0; bool eyeOdd = cam.orthographic; float zoom = Mathf.Min(1, 2 * tall); int turn8 = Time.frameCount & 7; var hall = HallLightScenes.Garlands();
            bool dims = GreatTree.Dims;
            for (int i = 0; i < lamps.Length; i++)
            {
                ref var lamp = ref lamps[i]; float size = lamp.Size, light = 1; Vector3 at;
                if (size <= 0 || !holds[lamp.Holder]) continue;
                if (moved[lamp.Holder]) { world[i] = held[lamp.Holder].MultiplyPoint3x4(lamp.Local + lamp.Hook); if (lamp.Kind == Kind.String) axes[i] = held[lamp.Holder].MultiplyVector(lamp.Axis).normalized; }
                bool seen = true;
                if (lamp.Kind != Kind.Mote)
                {
                    at = world[i]; float ox = at.x - eye.x, oy = at.y - eye.y, oz = at.z - eye.z, deep = ox * ahead.x + oy * ahead.y + oz * ahead.z, wide = ox * right.x + oy * right.y + oz * right.z, high = ox * up.x + oy * up.y + oz * up.z;
                    float room = lamp.Kind == Kind.Halo || lamp.Kind == Kind.Ray ? 2.5f : 1;
                    if (wide < 0) wide = -wide; if (high < 0) high = -high; seen = eyeOdd || deep > -room && deep < 141 && wide < deep * broad + broadOut * room + .02f * deep && high < deep * tall + tallOut * room + .02f * deep;
                    // Out of sight: only the hall's bulbs matter then, for the light they give the room.
                    // (and now and then the rest, for the cameras that look from elsewhere: the photo booth's, the desk's).
                    if (!seen && poolOf[i] < 0 && (lamp.Kind != Kind.String || (i & 7) != turn8)) continue;
                }
                Vector3 across = right, along = up; float length = 1;
                switch (lamp.Kind)
                {
                    case Kind.Mote:
                        // Local holds (radius, phase, angle): a slow fall with a sway, born again at the top.
                        float fall = Mathf.Repeat(lamp.Local.y - t * (.035f + .02f * (lamp.Seed % 1)), 1), turn = lamp.Local.z + .35f * Mathf.Sin(t * .31f + lamp.Seed);
                        float reach = lamp.Local.x * treeRadius * (1.15f - .55f * fall) + .25f;
                        at = transform.TransformPoint(treeFoot + new Vector3(reach * Mathf.Cos(turn), fall * (Tall + .5f), reach * Mathf.Sin(turn)));
                        light = Mathf.Sin(fall * Mathf.PI) * (.35f + .65f * Mathf.Pow(Mathf.Abs(Mathf.Sin(t * 2.3f + lamp.Seed * 5)), 3f));
                        break;
                    case Kind.Dust:
                        at = world[i];
                        light = .30f + .70f * Mathf.Pow(Mathf.Abs(Mathf.Sin(t * (.7f + .11f * (lamp.Seed % 7)) + lamp.Seed)), 4f); light *= .55f + .45f * Programme(t, lamp.Order, lamp.Seed);
                        break;
                    case Kind.Halo:
                        at = world[i]; light = (lamp.Size > 1.6f ? .20f : lamp.Size > .5f ? .34f : .95f) * starPulse; size *= .94f + .06f * starPulse;
                        break;
                    case Kind.Ray:
                        at = world[i];
                        float angle = lamp.Order + t * .11f; across = right * Mathf.Cos(angle) + up * Mathf.Sin(angle); along = up * Mathf.Cos(angle) - right * Mathf.Sin(angle);
                        length = .055f; light = .78f * starPulse * (.8f + .2f * Mathf.Sin(t * .9f + lamp.Seed * 1.7f)); size *= .9f + .1f * starPulse;
                        break;
                    case Kind.Tree:
                        at = world[i]; light = 1.22f * Programme(t, lamp.Order, lamp.Seed);
                        break;
                    case Kind.Lantern:
                        // A post goes dark with its glass and the snow underneath it.
                        at = world[i]; light = .46f + .07f * Mathf.Sin(t * 1.9f + lamp.Seed * 3) + .04f * Mathf.Sin(t * 5.3f + lamp.Seed * 7);
                        if (lamp.Post && lamp.PostLevel > 0) light *= lamp.Post.intensity / lamp.PostLevel;
                        break;
                    case Kind.Glass:
                        at = world[i]; light = lamp.Order * (.60f + .05f * Mathf.Sin(t * .7f + lamp.Seed) + .02f * Mathf.Sin(t * 2.1f + lamp.Seed * 4.1f));
                        break;
                    default:
                        at = world[i];
                        // Garlands: the programme of the moment; in the hall the music's pattern over it.
                        light = scene[i] == 1 && hall.Music >= 1 ? 0 : Strand(t, lamp.Place, lamp.Order, lamp.Seed, scene[i] == 1);
                        if (scene[i] == 1) light = hall.Bulb(light, t, lamp.Place, lamp.Order, lamp.Seed);
                        if (poolOf[i] >= 0) { float w = Mathf.Clamp01(light); poolSum[poolOf[i]] += new Vector4(lamp.Tint.r * w, lamp.Tint.g * w, lamp.Tint.b * w, 1); }
                        break;
                }
                if (scene[i] > 1) light = HallLightScenes.Sprite(scene[i], light);
                // While the great tree is counted down and lit the yard's lights belong to it (GreatTree.YardAt).
                if (dims && scene[i] == 0 && (lamp.Kind == Kind.String || lamp.Kind == Kind.Lantern || lamp.Kind == Kind.Glass)) light *= GreatTree.YardAt(at);
                if (lamp.Kind == Kind.String && level.Length > 0) { byte now = (byte)(Mathf.Clamp01(light) * 255 + .5f); if (level[lamp.Bulb] != now) { level[lamp.Bulb] = now; levelsNew = true; } }
                if (!seen) continue;
                float far = (at - eye).magnitude; if (far > 140f || light <= .01f && lamp.Kind != Kind.String) continue;
                if (lamp.Kind == Kind.String) { Bulb(hueOf[i], size, at - home, axes[i], eyeHome, far, zoom, Mathf.Clamp01(light), right, up); continue; }
                // From across the hall a lamp would be thinner than a pixel of the game's picture: keep it a visible point.
                if (lamp.Kind == Kind.Lantern) size = Mathf.Max(size, far * .011f); else if (lamp.Kind == Kind.Glass) size = Mathf.Max(size, far * (lamp.Circuit == 1 ? .003f : .0085f)); else if (lamp.Kind != Kind.Ray && lamp.Kind != Kind.Halo) size = Mathf.Max(size, far * (lamp.Kind == Kind.Tree ? .0125f : .0048f));
                size *= .82f + .18f * Mathf.Clamp01(light);
                // Drawn a little toward the eye so the bulb's own shape does not cut the glow in half.
                // A lantern's flame sits inside its glass: its glow is drawn in front of the housing.
                at += (eye - at) * Mathf.Min(.5f, (lamp.Kind == Kind.Lantern ? .34f : lamp.Kind == Kind.Glass && lamp.Circuit == 0 ? .15f : .07f) / Mathf.Max(.2f, far)); at -= home;
                Vector3 a = across * size, b = along * size * length; var tint = lamp.Tint; tint.a = Mathf.Clamp01(light);
                // A glass that burns: light added round it, so that it neither greys nor hides the glass itself.
                if (lamp.Kind == Kind.Glass) { Halo(at, a, b, tint); continue; }
                Quad(at, a, b, tint, lamp.Kind == Kind.Tree ? .25f : 0);
                // The fir's lamps: the same light around them, smaller, so that the needles near it take the colour.
                if (lamp.Kind == Kind.Tree) { tint.a *= .13f; Halo(at, a * 1.7f, b * 1.7f, tint); }
            }
            SendLevels(); Send(mesh, vertices, colours, uvs, quads, ref quadsSent); Send(haloMesh, haloAt, haloColours, null, halos, ref halosSent);
            for (int k = 0; k < pools.Length; k++)
            {
                if (!pools[k] || poolSum[k].w < 1) continue;
                var sum = poolSum[k]; float level = Mathf.Max(sum.x, Mathf.Max(sum.y, sum.z)) / sum.w;   // 0..1: how much of the cluster is lit
                var colour = new Color(sum.x, sum.y, sum.z) / Mathf.Max(.001f, Mathf.Max(sum.x, Mathf.Max(sum.y, sum.z)));
                // A little more colour than the bulbs' average: mixed, four tints go to cream.
                float grey = (colour.r + colour.g + colour.b) / 3; colour = new Color(Mathf.Clamp01(grey + (colour.r - grey) * 1.6f), Mathf.Clamp01(grey + (colour.g - grey) * 1.6f), Mathf.Clamp01(grey + (colour.b - grey) * 1.6f));
                pools[k].color = colour; pools[k].intensity = 1.9f * NightLevels.Lamps * poolPower[k] * (.18f + .82f * level) * HallMusic.Moves.Spill;
            }
            for (int i = 0; i < ring.Length; i++) if (ring[i]) ring[i].intensity = 1.45f * (.55f + .45f * Programme(t, .22f + .22f * i, i * 2.1f + 1));
            if (crown) crown.intensity = crownPower * starPulse;
        }
    }
}
