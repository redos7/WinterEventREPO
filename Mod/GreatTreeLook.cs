using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    /// What the garlands do at a moment: the same for everybody, told by the room (GreatTree.cs) or by the studio.
    internal struct TreeShow
    {
        internal int Was, Is, WasPaint, Paint; internal float Flash, Come, Bright, WasAge, Age, Beat, Bass, Climb, Edge, Own, /* seconds of the finale (0: none) */ Fin, /* the snow of light, a wave over the yard and how old it is, light on everything */ Fall, RingAge, RingPower, Wash, /* seconds of the paper streamers: the finale's, or the small show's (Few) */ Paper, /* what stays of the yard's light */ Dark; internal Vector4 Fount; internal bool Few;
        internal static TreeShow Still(int pattern, float age, int paint = GreatTreeLook.OwnColours) => new TreeShow { Was = pattern, Is = pattern, WasPaint = paint, Paint = paint, Come = 1, Bright = 1, WasAge = age, Age = age, Climb = 1, Edge = .04f, Dark = 1, Wash = .10f };
    }

    // The great tree as it is drawn: needles, wood and snow, some fifteen thousand lights (GreatTreeGarlands), their glass and halos, the light they
    // throw. The same code in the game and in the studio. Drawn in six calls and two small sheets worked out a frame.
    internal sealed partial class GreatTreeLook
    {
        /// The sheet of all lights: so many across (GreatTree.cginc has the same number) and down; how many of its places are used is known when they hang.
        internal const int Across = 128, Down = 160, Patterns = 13, Paints = 7, Colours = 8; internal static int Bulbs { get; private set; } internal static string Density { get; private set; } = ""; const int GlowWide = 96, GlowTall = 64, CloseWide = 192, CloseTall = 128;
        /// How long each pattern's phrase is and when it reaches the star, in seconds of its own (GreatTree.cginc has the same two rows).
        static readonly float[] Phrase = { 12, 12, 10.4f, 12, 11, 12, 12, 11, 8.4f, 12, 11, 12, 14, 1 }, Hit = { 7.6f, 8.4f, 7.2f, 8.2f, 7.6f, 8.0f, 8.4f, 7.4f, 6.6f, 8.0f, 7.8f, 8.0f, 5.2f, 99 };
        /// What a phrase ends with, and for how long it has: 0 a ring over the snow, 1 a rain of sparks from the star, 2 all the glass flashes up from below (the shader's); never the same twice.
        internal static (int What, float Since) Turn(int pattern, float age) { if ((uint)pattern >= 13) return (-1, 0); float n = Mathf.Floor(age / Phrase[pattern]), s = age - n * Phrase[pattern] - Hit[pattern]; return s < 0 ? (-1, 0) : ((int)Mathf.Repeat(n, 3), s); }
        /// The star's answer when the light has come up to it: quick to flare, slow to fade.
        static float Answer(int pattern, float age) { if ((uint)pattern >= Phrase.Length) return 0; float s = Mathf.Repeat(age, Phrase[pattern]) - Hit[pattern]; return s <= 0 ? 0 : Mathf.Clamp01(s * 7) * Mathf.Exp(-s * 1.15f) * (pattern == 0 ? .45f : 1); }
        internal static Func<string, Stream> Open = name => typeof(GreatTreeLook).Assembly.GetManifestResourceStream("GreatTree." + name);
        internal static Func<string, Shader> Shade = name => FromBundle("StarlightCabaret/" + name);
        static readonly Dictionary<string, Shader> shaders = new();
        static Shader FromBundle(string name)
        {
            if (shaders.Count == 0)
            {
                using var s = Open("great-tree-d3d11"); if (s == null) return null; using var copy = new MemoryStream(); s.CopyTo(copy); var bundle = AssetBundle.LoadFromMemory(copy.ToArray()); if (!bundle) return null;
                foreach (var shader in bundle.LoadAllAssets<Shader>()) if (shader && shader.isSupported) shaders[shader.name] = shader; bundle.Unload(false);
            }
            return shaders.TryGetValue(name, out var found) ? found : null;
        }

        /// The host's colours, each one family of three to five tones with an accent and a ground (GreatTree.cginc, own_, tells how the eight are read): quiet gold; old
        /// glass; ice; ruby and gold; red and white; the north. The last means: every pattern in the family it was painted for. What is shown here on the desk is a taste of them.
        internal static readonly Color[][] Palette =
        {
            Kin(icy * .8f, wine * .6f, champagne, gold, copper, gold), Kin(pearl, pine, ruby, champagne * .8f, emerald, gold), Kin(pearl, night, sapphire, icy, teal * 1.4f, icy), Kin(champagne, wine, ruby, gold, wine * 1.6f, champagne), Kin(pearl, wine, ruby, pearl * .85f, ruby, rose), Kin(pearl, night * .7f, mint * .9f, teal * 1.4f, sapphire, violet, sapphire, teal * 1.4f),
            new[] { new Color(1.15f, .80f, .42f, 1), Told(wine, 6), Told(ruby, .17f), Told(champagne, .34f), Told(emerald, .5f), Told(icy, .67f), Told(violet, .84f), Told(gold, 1) }
        };
        internal const int OwnColours = 6;
        static Color gold => C(1.05f, .43f, .072f); static Color champagne => C(1.10f, .62f, .23f); static Color copper => C(.90f, .24f, .09f); static Color ruby => C(.92f, .022f, .024f); static Color wine => C(.34f, .006f, .05f); static Color rose => C(.92f, .20f, .26f); static Color pearl => C(1, .90f, .76f); static Color emerald => C(.025f, .52f, .14f); static Color pine => C(.008f, .20f, .08f);
        static Color mint => C(.22f, .88f, .50f); static Color teal => C(.015f, .42f, .46f); static Color icy => C(.42f, .76f, 1.10f); static Color sapphire => C(.020f, .10f, .84f); static Color night => C(.012f, .035f, .28f); static Color violet => C(.19f, .075f, .80f);
        static Color Told(Color c, float a) { c.a = a; return c; }
        static Color[] Kin(Color accent, Color ground, params Color[] tones) { var k = new Color[Colours]; k[0] = Told(accent, 0); k[1] = Told(ground, tones.Length); for (int n = 0; n < 6; n++) k[n + 2] = Told(tones[n % tones.Length], Mathf.Min(1, (n + 1f) / tones.Length)); return k; }
        static Color C(float r, float g, float b) => new Color(r, g, b, 1);

        internal readonly GameObject Root; internal bool Ready; internal int Triangles; internal string Missing = "";
        readonly List<Object> owned = new(); const float Coarse = .16f; Mesh thrown; Material dusk; Mesh needles, wood, near, afar, halos, wire; Material fir, solid, starlight, pool, frost, glass, halo, levelsWork, glowWork; Texture2D seats, neighbours, boughs, close, where; Vector3 ice; Vector2 iceWide; MeshRenderer wires, iced; RenderTexture levels, glow; MeshRenderer shell; MeshFilter shellShape; GameObject needlesAt; Light[] lamps; Color[] lit; bool asked; int needleFaces; Transform star, arm;
        readonly Color[] boughState; readonly Vector4[] paintA = new Vector4[Colours], paintB = new Vector4[Colours]; bool boughsNew = true;
        static readonly int Room = Shader.PropertyToID("_Room"), Wind = Shader.PropertyToID("_Wind"), Keep = Shader.PropertyToID("_Keep"), ShowId = Shader.PropertyToID("_Show"), AgeId = Shader.PropertyToID("_Age"), ClimbId = Shader.PropertyToID("_Climb"), PaintA = Shader.PropertyToID("_Paint"), PaintB = Shader.PropertyToID("_Paint2"), Power = Shader.PropertyToID("_Power"), LampsId = Shader.PropertyToID("_Lamps"), FootId = Shader.PropertyToID("_Foot"), StarId = Shader.PropertyToID("_Star"), Air = Shader.PropertyToID("_Air"), FatId = Shader.PropertyToID("_Fat"), FlashId = Shader.PropertyToID("_Flash"), LowId = Shader.PropertyToID("_Low"), LitId = Shader.PropertyToID("_Lit"), GainId = Shader.PropertyToID("_Gain"), GustsId = Shader.PropertyToID("_Gusts"), StarLitId = Shader.PropertyToID("_StarLit");

        internal GreatTreeLook(Transform parent) { Root = new GameObject("Great tree"); Root.transform.SetParent(parent, false); boughState = new Color[GreatTreeForm.Boughs.Count]; for (int k = 0; k < boughState.Length; k++) boughState[k] = new Color(0, 1, 0, 0); }
        internal void Hold(Object o) => owned.Add(o);
        T Own<T>(T o) where T : Object { owned.Add(o); return o; }
        Texture2D Sheet(string name, bool linear) { using var s = Open(name); if (s == null) { Missing += name + " "; return null; } using var copy = new MemoryStream(); s.CopyTo(copy); var t = Own(new Texture2D(2, 2, TextureFormat.RGBA32, true, linear) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 }); t.LoadImage(copy.ToArray(), false); return t; }
        Material Paint(string shader) { var s = Shade(shader); if (!s) { Missing += shader + " "; return null; } return Own(new Material(s) { name = "Great tree " + shader }); }
        GameObject Part(string name, Mesh mesh, Material paint, bool shadow) { var go = new GameObject(name) { layer = Root.layer }; go.transform.SetParent(Root.transform, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = paint; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; r.receiveShadows = shadow; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; return go; }

        /// Grown over many frames; Missing says what could not be had (then nothing of it is shown).
        internal IEnumerator Raise()
        {
            fir = Paint("TreeNeedles"); solid = Paint("TreeSolid"); { var s = Shade("TreeStarlight"); if (s) starlight = Own(new Material(s) { name = "Great tree starlight" }); else Debug.LogWarning("[Starlight Cabaret] The great tree has no rays: its shader is missing"); s = Shade("TreePool"); if (s) pool = Own(new Material(s) { name = "Great tree light on the square" }); else Debug.LogWarning("[Starlight Cabaret] The great tree throws no light on the snow: its shader is missing"); s = Shade("TreeIce"); if (s) frost = Own(new Material(s) { name = "Frosted ice" }); else Debug.LogWarning("[Starlight Cabaret] The pond keeps its dark ice: the shader of the frosted one is missing"); } glass = Paint("TreeBulb"); halo = Paint("TreeHalo"); levelsWork = Paint("TreeLevels"); glowWork = Paint("TreeGlow"); Toys(); yield return null; var sheet = Sheet("needles.png", false); yield return null; var relief = Sheet("needles-n.png", true); yield return null; if (Missing != "") yield break;
            Harden(sheet); yield return null; fir.SetTexture("_MainTex", sheet); fir.SetTexture("_Relief", relief);
            boughs = Own(new Texture2D(boughState.Length, 1, TextureFormat.RGBAFloat, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Boughs" });
            var part = new GreatTreeForm.Part(); var grow = GreatTreeForm.Needles(part); while (grow.MoveNext()) yield return null; needles = Own(GreatTreeForm.Bake(part, "Great tree needles")); needleFaces = part.T.Count; Triangles += needleFaces / 3; yield return null; thrown = Own(GreatTreeForm.Bake(GreatTreeForm.Head(part, Mathf.RoundToInt(GreatTreeForm.CardCount * Coarse)), "Great tree shadow")); yield return null;
            part = new GreatTreeForm.Part(); grow = GreatTreeForm.Wood(part); while (grow.MoveNext()) yield return null; wood = Own(GreatTreeForm.Bake(part, "Great tree wood")); Triangles += part.T.Count / 3; yield return null;
            grow = Lights(); while (grow.MoveNext()) yield return null;
            levels = Own(new RenderTexture(Across, Down, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Bulbs' light" }); glow = Own(new RenderTexture(GlowWide, GlowTall, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { filterMode = FilterMode.Bilinear, wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, name = "Light on the boughs" });
            levelsWork.SetTexture("_Seats", seats); glowWork.SetTexture("_Near", neighbours); glowWork.SetTexture("_Levels", levels); foreach (var m in new[] { glass, halo, fir }) m.SetTexture("_Levels", levels); halo.SetTexture("_Glow", glow); fir.SetTexture("_Glow", glow); fir.SetTexture("_Close", close); fir.SetTexture("_Where", where); if (starlight) starlight.SetTexture("_Glow", glow); foreach (var m in new[] { spark, frost }) if (m) m.SetTexture("_Glow", glow); foreach (var m in new[] { fir, solid, glass, halo }) m.SetTexture("_Boughs", boughs);
            needlesAt = Part("Needles", needles, fir, false); needlesAt.GetComponent<MeshRenderer>().receiveShadows = true; Part("Wood", wood, fir, false).GetComponent<MeshRenderer>().receiveShadows = true;
            // Every needle thrown into the moon's shadow once more would cost as much as the tree itself: a sixth of them, twice as large, throw the same one.
            dusk = Own(new Material(fir) { name = "Great tree shadow" }); dusk.SetFloat(Keep, Coarse); dusk.SetTexture("_Boughs", boughs); Part("Needles' shadow", thrown, dusk, true).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly; var bulbs = Part("Bulbs", near, glass, false); shell = bulbs.GetComponent<MeshRenderer>(); shellShape = bulbs.GetComponent<MeshFilter>(); Part("Halos", halos, halo, false); wires = Part("Wires", wire, glass, false).GetComponent<MeshRenderer>(); Freeze(); solid.SetTexture("_Glow", glow);
            var stand = new GreatTreeStand.Shape(); grow = GreatTreeStand.Build(stand); while (grow.MoveNext()) yield return null; yield return null; var floor = Own(stand.Bake("Great tree stand")); Triangles += stand.T.Count / 3; Part("Stand", floor, solid, true); yield return null; star = Part("Star", Own(GreatTreeStand.Star()), solid, false).transform; star.localPosition = GreatTreeStand.StarAt; star.localScale = Vector3.one * GreatTreeStand.StarSize; yield return null; if (starlight) Part("Starlight", Own(Rays()), starlight, false).transform.SetParent(star, false); Part("Lever foot", Own(GreatTreeStand.LeverFoot()), solid, true).transform.localPosition = GreatTreeStand.LeverAt; arm = Part("Lever arm", Own(GreatTreeStand.LeverArm()), solid, true).transform; arm.localPosition = GreatTreeStand.LeverAt + Vector3.up * .66f; Pull(0); yield return null;
            lamps = new Light[5]; for (int k = 0; k < lamps.Length; k++)
            {
                var l = lamps[k] = new GameObject("Great tree lamp " + k).AddComponent<Light>(); l.transform.SetParent(Root.transform, false); float a = (k + .5f) * Mathf.PI / 2; l.transform.localPosition = k < 4 ? new Vector3(Mathf.Cos(a) * GreatTreeStand.Radius * .93f, 1.15f, Mathf.Sin(a) * GreatTreeStand.Radius * .93f) : new Vector3(0, GreatTreeForm.Tall + 2.5f, 0); l.type = LightType.Point; l.range = k < 4 ? 10.5f : 30; l.intensity = 0; l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForcePixel;
            }
            Wings(); Streamers(); yield return null; if (pool) { pool.SetTexture("_Glow", glow); Part("Light on the square", Own(Drum()), pool, false); }
            // Dressed before the first guest comes: two hundred large pieces of the house's own, on other places than the guests' four hundred.
            Mesh house = null; grow = GreatTreeOrnaments.House(m => house = Own(m)); while (grow.MoveNext()) yield return null; Part("The house's own ornaments", house, solid, false); yield return null; grow = HangToys(); while (grow.MoveNext()) yield return null;
            Ready = true;
        }
        /// Small steps of the sheet would let the needles dissolve: each step's coverage is brought back to that of the first.
        static void Harden(Texture2D t)
        {
            float Share(Color32[] p, float gain) { int n = 0; foreach (var c in p) if (c.a * gain > 107) n++; return n / (float)p.Length; }
            float want = Share(t.GetPixels32(0), 1); for (int m = 1; m < Mathf.Min(t.mipmapCount, 8); m++) { var p = t.GetPixels32(m); float lo = .5f, hi = 6; for (int k = 0; k < 9; k++) { float g = (lo + hi) / 2; if (Share(p, g) < want) lo = g; else hi = g; } for (int k = 0; k < p.Length; k++) p[k].a = (byte)Mathf.Min(255, p[k].a * hi); t.SetPixels32(p, m); }
            t.Apply(false, true);
        }

        IEnumerator Lights()
        {
            var all = new List<GreatTreeGarlands.Light>(); var rows = new List<List<int>>(); var hanging = GreatTreeGarlands.Hang(all, rows); while (hanging.MoveNext()) yield return null; if (all.Count > Across * Down) { Debug.LogWarning("[Starlight Cabaret] The great tree has more lights than its sheet: " + all.Count); all.RemoveRange(Across * Down, all.Count - Across * Down); } Bulbs = all.Count; hangs = all; strung = rows;
            // What each is, and where: two sheets, a texel a light.
            var seat = new Color[Across * Down]; var place = new Color[Across * Down]; for (int k = 0; k < seat.Length; k++) seat[k] = new Color(0, 0, 0, -1);
            bool Shines(int k) { var l = all[k]; return l.Kind == GreatTreeGarlands.Lantern || l.Kind == GreatTreeGarlands.Globe || l.Kind == GreatTreeGarlands.Rope && k % 3 == 0 || l.Kind <= GreatTreeGarlands.Inner && l.Kind != GreatTreeGarlands.Rope && k % 2 == 0; } float Weight(int kind, float size) => kind == GreatTreeGarlands.Lantern ? 1.5f * size : kind == GreatTreeGarlands.Globe ? 1.3f * size : 1;
            for (int k = 0; k < all.Count; k++) { var l = all[k]; seat[k] = new Color(Mathf.Repeat(Mathf.Atan2(l.At.z, l.At.x) / (Mathf.PI * 2), 1), l.At.y / GreatTreeForm.Tall, l.Along, l.Kind * 16 + l.String + l.Seed); var at = l.At + Vector3.down * Hangs(l); place[k] = new Color(at.x, at.y, at.z, Weight(l.Kind, l.Size)); }
            Texture2D Told(string name, int wide, int tall, Color[] what) { var t = Own(new Texture2D(wide, tall, TextureFormat.RGBAFloat, false, true) { filterMode = FilterMode.Point, wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, name = name }); t.SetPixels(what); t.Apply(false, true); return t; }
            places = seat; seats = Told("Lights' seats", Across, Down, seat); where = Told("Where each light is", Across, Down, place); yield return null;
            // Sorted into a grid round the tree, so that whoever asks for the lights near a place looks only there.
            const int gridWide = 48, gridTall = 32; var grid = new List<int>[gridWide * gridTall]; var faint = new List<int>[gridWide * gridTall]; for (int k = 0; k < grid.Length; k++) { grid[k] = new List<int>(); faint[k] = new List<int>(); }
            for (int k = 0; k < all.Count; k++) { bool shines = Shines(k), dust = (all[k].Kind == GreatTreeGarlands.Net || all[k].Kind == GreatTreeGarlands.Drop) && k % 2 == 0; if (!shines && !dust) continue; int gx = Mathf.Min(gridWide - 1, (int)(seat[k].r * gridWide)), gy = Mathf.Clamp((int)(place[k].g / GreatTreeForm.Tall * gridTall), 0, gridTall - 1); (shines ? grid : faint)[gy * gridWide + gx].Add(k); }
            void Next(Vector3 p, (float d, int k)[] best, bool all_) { int gx = (int)(Mathf.Repeat(Mathf.Atan2(p.z, p.x) / (Mathf.PI * 2), 1) * gridWide), gy = Mathf.Clamp((int)(p.y / GreatTreeForm.Tall * gridTall), 0, gridTall - 1); float r = new Vector2(p.x, p.z).magnitude; int reach = Mathf.Clamp(Mathf.CeilToInt((all_ ? .9f : .6f) / Mathf.Max(.05f, r * Mathf.PI * 2 / gridWide)), 1, gridWide / 2 - 1), up = all_ ? 2 : 1; for (int q = 0; q < best.Length; q++) best[q] = (float.MaxValue, 0); for (int y = Mathf.Max(0, gy - up); y <= Mathf.Min(gridTall - 1, gy + up); y++) for (int x = -reach; x <= reach; x++) { int cell = y * gridWide + (gx + x + gridWide) % gridWide; for (int set = 0; set < (all_ ? 2 : 1); set++) foreach (int k in (set == 0 ? grid : faint)[cell]) { var at = place[k]; float dx = at.r - p.x, dy = at.g - p.y, dz = at.b - p.z, d = dx * dx + dy * dy + dz * dz; if (!all_) d /= at.a; if (d >= best[best.Length - 1].d) continue; int q = best.Length - 1; while (q > 0 && best[q - 1].d > d) { best[q] = best[q - 1]; q--; } best[q] = (d, k); } } }
            // Which twelve shine on each place of the outline, and how much: the wide light on needles, ornaments, flakes and the yard.
            var next = new Color[GlowWide * 4 * GlowTall * 3]; var near12 = new (float d, int k)[12]; float per = 0, asks = 0; for (int y = 0; y < GlowTall; y++)
            {
                for (int x = 0; x < GlowWide; x++) { float a = (x + .5f) / GlowWide * Mathf.PI * 2, h = (y + .5f) / GlowTall * GreatTreeForm.Tall; Next(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (GreatTreeForm.Envelope(h) * .97f) + Vector3.up * h, near12, true); for (int q = 0; q < 12; q++) { var b = near12[q]; float sends = b.d > 4 ? 0 : .040f * place[b.k].a * (all[b.k].Kind == GreatTreeGarlands.Net ? .6f : 1) / (b.d + .16f); if (y > 8 && y < GlowTall - 8) { per += sends; asks += 1 / 12f; } next[(y * 3 + q / 4) * GlowWide * 4 + x * 4 + q % 4] = new Color(b.k % Across, b.k / Across, sends, 0); } }
                if (y % 6 == 5) yield return null;
            }
            neighbours = Told("Lights near", GlowWide * 4, GlowTall * 3, next); var dense = new float[17]; foreach (var l in all) if (l.Kind != GreatTreeGarlands.Lamp) dense[Mathf.Clamp(Mathf.RoundToInt(l.At.y), 0, 16)]++; for (int y = 0; y < 17; y++) dense[y] /= Mathf.Max(1.2f, Mathf.PI * 2 * GreatTreeForm.Envelope(y) * 1.08f * (y == 0 || y == 16 ? .5f : 1)); halo.SetFloatArray("_Dense", dense); halo.SetFloat("_GlowPer", per / Mathf.Max(1, asks)); Density = string.Join(" ", dense.Select(d => d.ToString("F0"))) + "; sheet " + (per / Mathf.Max(1, asks)).ToString("F2"); yield return null;
            // And the four next to every hand's breadth of it, which each needle asks for their true distance.
            var four = new Color[CloseWide * CloseTall]; var near4 = new (float d, int k)[4]; for (int y = 0; y < CloseTall; y++)
            {
                for (int x = 0; x < CloseWide; x++) { float a = (x + .5f) / CloseWide * Mathf.PI * 2, h = (y + .5f) / CloseTall * GreatTreeForm.Tall; Next(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (GreatTreeForm.Envelope(h) * .97f) + Vector3.up * h, near4, false); four[y * CloseWide + x] = new Color(near4[0].k, near4[1].k, near4[2].k, near4[3].k); }
                if (y % 6 == 5) yield return null;
            }
            close = Told("Lights next to a place", CloseWide, CloseTall, four); yield return null;
            // The glass. Drops of the fine strings are a grain of rice in a green socket; lanterns swell like an onion between two caps of brass; globes are blown round.
            (float t, float r, int of)[] rice = { (-.008f, .0042f, 1), (.006f, .0048f, 1), (.006f, .0050f, 2), (.014f, .0070f, 2), (.026f, .0052f, 2), (.032f, 0, 2) };
            (float t, float r, int of)[] lantern = { (-.020f, .006f, 5), (.012f, .010f, 5), (.016f, .034f, 5), (.040f, .046f, 5), (.052f, .040f, 5), (.052f, .042f, 3), (.085f, .078f, 3), (.130f, .112f, 3), (.180f, .124f, 3), (.225f, .106f, 3), (.275f, .064f, 3), (.305f, .036f, 3), (.303f, .042f, 5), (.322f, .034f, 5), (.334f, .012f, 5), (.366f, .013f, 5), (.392f, 0, 5) }, lanternFar = { (-.01f, .012f, 5), (.030f, .046f, 5), (.052f, .042f, 5), (.052f, .042f, 3), (.110f, .102f, 3), (.180f, .124f, 3), (.240f, .096f, 3), (.305f, .036f, 3), (.305f, .040f, 5), (.390f, 0, 5) };
            var globe = new List<(float t, float r, int of)> { (-.012f, .006f, 5), (.004f, .010f, 5), (.006f, .030f, 5), (.036f, .032f, 5) }; for (int k = 0; k <= 10; k++) { float a = Mathf.PI * (.06f + .94f * k / 10); globe.Add((.170f - .145f * Mathf.Cos(a), .145f * Mathf.Sin(a), 4)); } var globeFar = globe.Where((g, k) => k == 0 || k == 3 || k >= 4 && k % 2 == 0).ToArray();
            var blowing = Blown(all, "near", 5, rice, 16, lantern, 18, globe.ToArray(), m => near = Own(m)); while (blowing.MoveNext()) yield return null; blowing = Blown(all, "far off", 0, rice, 8, lanternFar, 12, globeFar, m => afar = Own(m)); while (blowing.MoveNext()) yield return null;
            // Every light as the eye sees it: a small square, drawn by TreeHalo.
            var hv = new List<Vector3>(); var h0 = new List<Vector4>(); var h1 = new List<Vector4>(); var ht = new List<int>(); for (int k = 0; k < all.Count; k++) { var l = all[k]; int s = hv.Count; for (int c = 0; c < 4; c++) { hv.Add(l.At); h0.Add(new Vector4(k, l.Kind + l.Seed * .98f, l.Size, l.T)); h1.Add(new Vector4(c % 2 * 2 - 1, c / 2 * 2 - 1, Hangs(l), l.Bough)); } ht.Add(s); ht.Add(s + 2); ht.Add(s + 1); ht.Add(s + 1); ht.Add(s + 2); ht.Add(s + 3); if (k % 3000 == 2999) yield return null; } halos = Own(Simple("Halos", hv, null, h0, h1, ht)); yield return null;
            // The wires sag from light to light.
            var wv = new List<Vector3>(); var wn = new List<Vector3>(); var w0 = new List<Vector4>(); var w1 = new List<Vector4>(); var wt = new List<int>();
            foreach (var row in rows) for (int n = 0; n + 1 < row.Count; n++)
            {
                int k = row[n], to = row[n + 1]; if (to >= all.Count) break; var a = all[k]; var b = all[to]; int start = wv.Count; var way = (b.At - a.At).normalized; var x = Vector3.Cross(way, Vector3.up).normalized; var y = Vector3.Cross(way, x);
                for (int q = 0; q < 2; q++) for (int c = 0; c < 3; c++) { var l = q == 0 ? a : b; float w = c * Mathf.PI * 2 / 3; var o = x * Mathf.Cos(w) + y * Mathf.Sin(w); wv.Add(l.At + Vector3.up * .006f); wn.Add(o); w0.Add(new Vector4(k, 0, 0, l.T)); w1.Add(new Vector4(o.x * .0028f, o.y * .0028f, o.z * .0028f, l.Bough)); }
                for (int c = 0; c < 3; c++) { int i = start + c, j = start + (c + 1) % 3; wt.Add(i); wt.Add(j); wt.Add(i + 3); wt.Add(j); wt.Add(j + 3); wt.Add(i + 3); }
            }
            wire = Own(Simple("Wires", wv, wn, w0, w1, wt)); Triangles += (int)(near.GetIndexCount(0) / 3) + wt.Count / 3 + ht.Count / 3;
        }
        /// How far the middle of its light is under the place it hangs from.
        static float Hangs(in GreatTreeGarlands.Light l) => l.Kind == GreatTreeGarlands.Lantern ? .175f * l.Size : l.Kind == GreatTreeGarlands.Globe ? .170f * l.Size : l.Kind == GreatTreeGarlands.Net ? 0 : .018f;
        /// All glass in one mesh: (how far down, how wide, of what) from above downwards, turned round; `rice` 0 leaves the drops of the fine strings out.
        static IEnumerator Blown(List<GreatTreeGarlands.Light> all, string name, int riceSides, (float t, float r, int of)[] rice, int lanternSides, (float t, float r, int of)[] lantern, int globeSides, (float t, float r, int of)[] globe, Action<Mesh> done)
        {
            var v = new List<Vector3>(); var nn = new List<Vector3>(); var a = new List<Vector4>(); var b = new List<Vector4>(); var t = new List<int>(); int told = 0;
            for (int k = 0; k < all.Count; k++)
            {
                var l = all[k]; bool big = l.Kind >= GreatTreeGarlands.Lantern; if (l.Kind == GreatTreeGarlands.Lamp || big && GreatTreeToys.Here /* (they have houses of stained glass and large cut drops: GreatTreeToys) */ || !big && (riceSides == 0 || l.Kind == GreatTreeGarlands.Net || l.Kind == GreatTreeGarlands.Inner || l.At.y > 6.5f)) continue; var line = !big ? rice : l.Kind == GreatTreeGarlands.Lantern ? lantern : globe; int sides = !big ? riceSides : l.Kind == GreatTreeGarlands.Lantern ? lanternSides : globeSides; float tall = big ? line[line.Length - 1].t : .032f, size = big ? l.Size : 1;
                if (v.Count > told + 9000) { told = v.Count; yield return null; }
                // Each hangs a little otherwise than its neighbour.
                float w = GreatHash(k * 2.3f) * 6.28f, lean = big ? 1 + 4 * GreatHash(k * 4.1f) : 10 + 40 * GreatHash(k * 4.1f); var turned = Quaternion.AngleAxis(lean, new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w))) * Quaternion.Euler(0, w * 57, 0); int start = v.Count, around = sides + 1;
                for (int r = 0; r < line.Length; r++) for (int s = 0; s <= sides; s++) { int p = r > 0 && line[r - 1].of == line[r].of ? r - 1 : r, q = r + 1 < line.Length && line[r + 1].of == line[r].of ? r + 1 : r; float u = s * Mathf.PI * 2 / sides, c = Mathf.Cos(u), e = Mathf.Sin(u); var n = r == line.Length - 1 ? Vector3.down : new Vector3(c * (line[q].t - line[p].t), line[q].r - line[p].r, e * (line[q].t - line[p].t)).normalized; var o = turned * new Vector3(c * line[r].r, -line[r].t, e * line[r].r) * size; v.Add(l.At); nn.Add(turned * n); a.Add(new Vector4(k, line[r].t / tall, line[r].of + .999f * s / sides, l.T)); b.Add(new Vector4(o.x, o.y, o.z, l.Bough)); }
                for (int r = 0; r + 1 < line.Length; r++) { if (line[r].of != line[r + 1].of) continue; for (int s = 0; s < sides; s++) { int i = start + r * around + s, j = i + 1; t.Add(i); t.Add(j); t.Add(j + around); if (line[r + 1].r > 0) { t.Add(i); t.Add(j + around); t.Add(i + around); } } }
            }
            yield return null; done(Simple("Glass " + name, v, nn, a, b, t)); yield return null;
        }
        /// Where the pond's ice is, in the tree's own space: middle, height, half its breadth and depth (nothing told: it stays as it is).
        internal void Ice(Vector3 mid, Vector2 half) { ice = mid; iceWide = half; Freeze(); }
        /// Frost over the pond's dark glass, a hand's breadth inside its shore (TreeIce): over the old drifts that lie there (a centimetre and a half), under the skaters' loops (nearly three).
        void Freeze()
        {
            if (!frost || iced || iceWide.x <= 0) return; const int around = 72; var v = new List<Vector3> { Vector3.up * .0215f }; var q = new List<Vector2> { Vector2.zero }; var t = new List<int>(); for (int k = 0; k < around; k++) { float a = k * Mathf.PI * 2 / around, x = Mathf.Cos(a), z = Mathf.Sin(a); v.Add(new Vector3(x * iceWide.x, .0215f, z * iceWide.y)); q.Add(new Vector2(x, z)); t.Add(0); t.Add(1 + (k + 1) % around); t.Add(1 + k); }
            var m = Own(new Mesh { name = "Great tree frost on the pond" }); m.SetVertices(v); m.SetUVs(0, q); m.SetTriangles(t, 0); m.RecalculateBounds(); var part = Part("Frost on the pond", m, frost, false); part.transform.localPosition = ice; iced = part.GetComponent<MeshRenderer>();
        }

        /// The star's halo and the snow near the tree: all worked out in the shader from their number.
        static Mesh Rays()
        {
            var v = new List<Vector3>(); var a = new List<Vector4>(); var t = new List<int>(); foreach (var (of, many) in new[] { (2, 1), (4, 620) }) for (int k = 0; k < many; k++) { int s = v.Count; for (int c = 0; c < 4; c++) { v.Add(Vector3.zero); a.Add(new Vector4(of, (k + .5f) / many, c % 2 * 2 - 1, c / 2 * 2 - 1)); } t.Add(s); t.Add(s + 2); t.Add(s + 1); t.Add(s + 1); t.Add(s + 2); t.Add(s + 3); }
            var m = Simple("Starlight", v, null, a, a, t); m.bounds = new Bounds(Vector3.down * 8, new Vector3(72, 60, 72)); return m;
        }
        /// A box round everything the garlands' light reaches: seventeen metres to every side, from under the snow to over one's head.
        static Mesh Drum() { var m = new Mesh { name = "Great tree light" }; var v = new Vector3[8]; for (int k = 0; k < 8; k++) v[k] = new Vector3((k & 1) * 50 - 25, (k >> 1 & 1) * 13 - 3.5f, (k >> 2 & 1) * 50 - 25); m.vertices = v; m.triangles = new[] { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 }; m.RecalculateBounds(); return m; }
        internal static float GreatHash(float p) { p = Mathf.Repeat(p * .1031f, 1); p *= p + 33.33f; p *= p + p; return Mathf.Repeat(p, 1); }
        static Mesh Simple(string name, List<Vector3> v, List<Vector3> n, List<Vector4> a, List<Vector4> b, List<int> t) { var m = new Mesh { name = "Great tree " + name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(v); if (n != null) m.SetNormals(n); m.SetUVs(0, a); m.SetUVs(1, b); m.SetTriangles(t, 0, false); m.bounds = new Bounds(Vector3.up * 8, new Vector3(17, 20, 17)); return m; }
        Transform mark; float shown;
        /// A small ring of light round the twig where the thing in the hand would hang (-1: none).
        internal void Show(int seat)
        {
            if (!Ready) return; shown = Mathf.MoveTowards(shown, seat >= 0 ? 1 : 0, Time.unscaledDeltaTime * 4); if (!mark) { if (seat < 0) return; var s = new GreatTreeStand.Shape(); var ring = new Vector3[25]; for (int k = 0; k < 25; k++) { float a = k * Mathf.PI / 12; ring[k] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * .062f; } s.Cord(ring, .0052f, 6, new Color(1, .8f, .45f), GreatTreeStand.Glass); mark = Part("A free place", Own(s.Bake("A free place")), solid, false).transform; }
            if (seat >= 0) { var at = Now(GreatTreeForm.Seats[seat]) - Vector3.up * .02f; mark.localPosition = (mark.localPosition - at).sqrMagnitude > .5f || shown < .1f ? at : Vector3.Lerp(mark.localPosition, at, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 16)); mark.localRotation = Quaternion.LookRotation(GreatTreeForm.Seats[seat].Out); }
            mark.localScale = Vector3.one * (Mathf.SmoothStep(0, 1, shown) * (1 + .10f * Mathf.Sin(clock * 3.2f))); if (mark.gameObject.activeSelf != shown > 0) mark.gameObject.SetActive(shown > 0);
        }
        MeshFilter hung; Mesh hungMesh; internal int HungFree;
        /// The baskets' ornaments on the boughs, as the world tells them (GreatTreeOrnaments).
        internal void Hang(Newtonsoft.Json.Linq.JArray told)
        {
            if (!Ready) return; HangToys(told); if (hungMesh) Object.Destroy(hungMesh); hungMesh = GreatTreeOrnaments.Hung(told, out HungFree); if (!hung) { hung = Part("Ornaments", null, solid, true).GetComponent<MeshFilter>(); } hung.sharedMesh = hungMesh; hung.gameObject.SetActive(hungMesh);
        }
        /// How a bough's end stands: metres it gives way, snow it carries (1 full). Told by whoever hangs something there.
        internal void Bough(int number, float give, float snow) { if ((uint)number >= boughState.Length) return; var c = new Color(give, snow, 0, 0); if (boughState[number] == c) return; boughState[number] = c; boughsNew = true; }
        internal Material Solid => solid;
        /// The lever's arm: 0 up, 1 right down.
        internal void Pull(float share) { if (arm) arm.localRotation = Quaternion.Euler(Mathf.Lerp(GreatTreeStand.LeverUp, GreatTreeStand.LeverDown, share), 0, 0); }
        internal float Kept = 1; Vector4 blows; float clock;
        /// The estate's gust as the tree feels it: how hard it blew now, .4 of a second ago, .8 … (0 in the calm). Told before Draw by whoever knows the wind.
        internal readonly float[] Gusts = new float[8]; internal const float GustStep = .4f;
        /// Of the estate's wind the tree feels only what is more than a breeze.
        internal static float Felt(float gust) => Mathf.Clamp01((gust - .16f) / .84f);
        float Gust(Vector3 p, float after) { float x = Mathf.Clamp(((p.x * blows.x + p.z * blows.z + 6.4f) / 5 + after) / GustStep, 0, 6.999f); int i = (int)x; return Mathf.Lerp(Gusts[i], Gusts[i + 1], x - i); }
        /// Where a place is at this moment, in the tree's own space: the same words as `swayed` in GreatTree.cginc.
        internal Vector3 Now(in GreatTreeForm.Seat s)
        {
            var p = s.At; float high = Mathf.Clamp01(p.y / GreatTreeForm.Tall), far = new Vector2(p.x, p.z).magnitude, g = Gust(p, .1f * s.T), lee = (p.x * blows.x + p.z * blows.z) / Mathf.Max(far, .3f), give = s.T * s.T * Mathf.Min(1, far / 3) * Mathf.Lerp(.050f, .020f, high * 1.5f) * (.80f - .20f * lee) * (.95f + .10f * GreatHash(s.Bough + 7.3f)), x = g * (.040f * high * high + give);
            return new Vector3(p.x + blows.x * x, p.y - boughState[s.Bough].r * s.T * s.T, p.z + blows.z * x);
        }
        internal void Draw(double room, float dt, in TreeShow s, Vector3 eye, Vector4 wind)
        {
            if (!Ready) return; if (boughsNew) { boughsNew = false; boughs.SetPixels(boughState); boughs.Apply(false); }
            float time = (float)(room % 4096); clock = time; blows = wind; if (starlight) { starlight.SetFloat(Room, time); starlight.SetVector(Wind, wind); } foreach (var m in new[] { fir, dusk, solid, glass, halo }) { m.SetFloat(Room, time); m.SetVector(Wind, wind); m.SetFloatArray(GustsId, Gusts); } levelsWork.SetFloat(Room, time);
            // The star wakes last, when the light has climbed to it; it stands as firm as the trunk. In the finale it is dark until the comets meet in it.
            bool fin = s.Fin > 0; float shining = fin ? s.Fin < TreeFinale.Star ? 0 : 1.15f : s.Is == 13 ? 0 : Mathf.SmoothStep(0, 1, (s.Climb - .97f) / .03f), reply = fin ? TreeFinale.StarFlash(s.Fin) : Mathf.Max(s.Flash, Answer(s.Is, s.Age) * s.Come), show = fin ? 2 : 1, burst = fin ? TreeFinale.Burst(s.Fin) : 0;
            if (starlight) { starlight.SetVector(StarId, new Vector4(shining * (Mathf.Clamp(s.Bright, .34f, 1.3f) * 1.10f + .12f * reply), 1000, time, show)); starlight.SetFloat(BurstId, burst); } fir.SetFloat(StarLitId, shining * (Mathf.Lerp(.45f, 1, Mathf.Clamp01(s.Bright)) + 1.2f * burst)); solid.SetVector(LampsId, new Vector4(fin ? s.Fin < TreeFinale.Blow ? 0 : 1 : Mathf.Clamp(s.Bright, .25f, 1), shining * (Mathf.Lerp(.7f, 1.0f, s.Bright) + .5f * reply), 0, 0)); solid.SetVector(FootId, Root.transform.position); lanterns = fin ? s.Fin < TreeFinale.Blow ? 0 : 1 : Mathf.Clamp01(s.Bright) * Mathf.Clamp01(s.Climb * 2 + .15f); star.localPosition = GreatTreeStand.StarAt + new Vector3(wind.x, 0, wind.z) * (.040f * Gust(new Vector3(0, GreatTreeForm.Tall, 0), 0)); Fly(s, time, wind, shining); Throw(s.Paper, s.Few);
            // The nearer, the more cards; from sixty metres a tenth of them is the same tree.
            float far = Mathf.Max(0, Vector3.Distance(new Vector3(eye.x, Mathf.Clamp(eye.y, Root.transform.position.y, Root.transform.position.y + 12), eye.z), Root.transform.position + Vector3.up * Mathf.Clamp(eye.y - Root.transform.position.y, 0, 12)) - 5); Kept = Mathf.Clamp(1.04f - far / 26, .12f, 1); fir.SetFloat(Keep, Kept);
            int faces = Kept >= .999f ? needleFaces : Mathf.Min(needleFaces, Mathf.CeilToInt(needleFaces / 12 * Kept) * 12); if (needles.GetSubMesh(0).indexCount != faces) needles.SetSubMesh(0, new SubMeshDescriptor(0, faces), MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            DrawToys(time, wind, far, eye); var shape = far > 3 ? afar : near; wires.enabled = far < 6; if (iced) { bool seen = Vector3.Distance(eye, Root.transform.TransformPoint(ice)) < 90; if (iced.enabled != seen) iced.enabled = seen; } if (shellShape.sharedMesh != shape) shellShape.sharedMesh = shape;
            for (int k = 0; k < Colours; k++) { paintA[k] = Palette[Mathf.Clamp(s.WasPaint, 0, Paints - 1)][k]; paintB[k] = Palette[Mathf.Clamp(s.Paint, 0, Paints - 1)][k]; } levelsWork.SetVectorArray(PaintA, paintA); levelsWork.SetVectorArray(PaintB, paintB);
            levelsWork.SetVector(FatId, new Vector4(0, 0, s.Flash, 0)); if (starlight) { starlight.SetFloat(FlashId, reply); starlight.SetVector(FootId, Root.transform.position); } levelsWork.SetVector(ShowId, new Vector4(s.Was, s.Is, s.Come, s.Bright)); levelsWork.SetVector(AgeId, new Vector4(s.WasAge, s.Age, s.Beat, s.Bass)); levelsWork.SetVector(ClimbId, new Vector4(s.Climb, s.Edge, s.Own, 0)); halo.SetFloat(Power, 1);
            Graphics.Blit(null, levels, levelsWork); Graphics.Blit(null, glow, glowWork); Lamps(dt);
        }
        /// Snow, stand and faces are lit by five lamps, each in the colour its side of the tree has now (read back a few frames late).
        void Lamps(float dt)
        {
            if (!asked && SystemInfo.supportsAsyncGPUReadback) { asked = true; AsyncGPUReadback.Request(levels, 0, TextureFormat.RGBAHalf, q => { asked = false; if (q.hasError || lamps == null) return; Sum(q.GetData<ushort>()); }); }
            if (lit == null) return; air = Color.Lerp(air, lit[4], 1 - Mathf.Exp(-dt * 4)); fir.SetColor(Air, air); fir.SetFloat(LowId, lanterns); if (pool) { var f = Root.transform.position; pool.SetColor(Air, air); pool.SetVector(FootId, new Vector4(f.x, f.y, f.z, GreatTreeForm.Wide)); } float step = 1 - Mathf.Exp(-dt * 7); for (int k = 0; k < lamps.Length; k++) { if (!lamps[k]) continue; var c = lit[k]; float most = Mathf.Max(c.r, Mathf.Max(c.g, c.b), .0001f); var warm = new Color(1, .60f, .28f); float fill = k < 4 ? .34f * lanterns : 0, own = Mathf.Min(most, 1.2f) * (k < 4 ? .62f : .9f); lamps[k].color = Color.Lerp(lamps[k].color, Color.Lerp(warm, new Color(c.r / most, c.g / most, c.b / most), own / Mathf.Max(.01f, own + fill)), step); lamps[k].intensity = Mathf.Lerp(lamps[k].intensity, own + fill, step); lamps[k].enabled = lamps[k].intensity > .01f; }
        }
        Color air; float lanterns = 1;
        Color[] places;
        void Sum(Unity.Collections.NativeArray<ushort> p)
        {
            var sum = new Color[5]; var n = new float[5];
            // (Every eleventh light tells enough.)
            for (int k = 0; k < Bulbs; k += 11) { var c = new Color(Mathf.HalfToFloat(p[k * 4]), Mathf.HalfToFloat(p[k * 4 + 1]), Mathf.HalfToFloat(p[k * 4 + 2])); sum[4] += c; n[4]++; if (places[k].g > .45f) continue; int q = Mathf.Clamp((int)(places[k].r * 4), 0, 3); sum[q] += c; n[q]++; }
            lit ??= new Color[5]; for (int k = 0; k < 5; k++) lit[k] = sum[k] / Mathf.Max(1, n[k]);
        }
        internal void Drop() { Unfire(); trial?.Drop(); ready?.Drop(); trial = ready = null; Ready = false; lamps = null; if (hungMesh) Object.Destroy(hungMesh); if (hungToysMesh) Object.Destroy(hungToysMesh); if (Root) Object.Destroy(Root); foreach (var o in owned) if (o) { if (o is RenderTexture r) r.Release(); Object.Destroy(o); } owned.Clear(); }
    }
}
