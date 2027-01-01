using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // The show pieces of the New Year stall (sky lantern, golden fountain, glasses, postcard): their models, sheets and
    // shaders (Authoring/StallShow). Read when the first of them is wanted, shared by all of them. What each looks like at a
    // moment is worked out from the room's clock alone (SkyLanternLook, FountainLook, GlassesLook, PostcardLook): the same
    // code draws them in the game and in the studio they were made in.
    internal static class ShowArt
    {
        /// Where a file of theirs is read from.
        internal static Func<string, Stream> Open = name => typeof(ShowArt).Assembly.GetManifestResourceStream("StallShow." + name);
        internal static Func<string, Shader> Shade = name => FromBundle(name);
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, string[]> finishes = new Dictionary<string, string[]>();
        static readonly Dictionary<string, Texture2D> sheets = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Material> paints = new Dictionary<string, Material>();
        static readonly Dictionary<string, Shader> shaders = new Dictionary<string, Shader>();
        static bool bundled; static readonly Dictionary<string, ShowPieces> files = new Dictionary<string, ShowPieces>();

        static Shader FromBundle(string name)
        {
            if (!bundled)
            {
                bundled = true;
                if (Application.platform == RuntimePlatform.WindowsPlayer && !GraphicsSettings.currentRenderPipeline && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11)
                {
                    AssetBundle bundle = null;
                    try
                    {
                        using var s = Open("show-d3d11"); using var copy = new MemoryStream(); s.CopyTo(copy); bundle = AssetBundle.LoadFromMemory(copy.ToArray());
                        foreach (var shader in bundle.LoadAllAssets<Shader>()) if (shader && shader.isSupported) shaders[shader.name] = shader;
                    }
                    catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Show shaders: " + e.Message); }
                    finally { if (bundle) bundle.Unload(false); }
                }
            }
            return shaders.TryGetValue("StarlightCabaret/" + name, out var found) ? found : null;
        }
        /// Whether this player can draw them as they are meant (Windows, Direct3D 11): the game's only platform.
        internal static bool Ready => Shade("ShowSolid");

        internal static byte[] Bytes(string name) { using var s = Open(name) ?? throw new FileNotFoundException("Missing show piece " + name, name); using var m = new MemoryStream(); s.CopyTo(m); return m.ToArray(); }
        /// One that has been read already, or null (TheYear.cs).
        internal static Texture2D Loaded(string name) => sheets.TryGetValue(name, out var t) && t ? t : null;
        internal static Mesh Shaped(string name) => meshes.TryGetValue(name, out var m) && m ? m : null;
        internal static Texture2D Sheet(string name, bool linear, bool clamp = false)
        {
            if (sheets.TryGetValue(name, out var tex) && tex) return tex;
            tex = new Texture2D(2, 2, TextureFormat.RGB24, true, linear) { name = "Show " + name, filterMode = FilterMode.Trilinear, anisoLevel = 4, wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat };
            ImageConversion.LoadImage(tex, Bytes(name), false); if (tex.width % 4 == 0 && tex.height % 4 == 0 && !name.EndsWith("-n.jpg")) tex.Compress(true); tex.Apply(false, true);
            return sheets[name] = tex;
        }
        /// A picture of everything round one place: its six sides in a row (+x -x +y -y +z -z), each with its rows as the card keeps them (a cube's sides have
        /// their first row on top, so to the eye the file stands on its head). Null if it is missing.
        static Cubemap round; static bool turned;
        internal static Cubemap Round(string name)
        {
            if (round || turned) return round; turned = true;
            try
            {
                var strip = new Texture2D(2, 2, TextureFormat.RGBA32, false); ImageConversion.LoadImage(strip, Bytes(name), false); int n = strip.height; var from = strip.GetPixels32(); Object.Destroy(strip);
                var made = new Cubemap(n, TextureFormat.RGBA32, true) { name = "Show " + name, filterMode = FilterMode.Trilinear }; var side = new Color32[n * n];
                for (int k = 0; k < 6; k++) { for (int y = 0; y < n; y++) Array.Copy(from, (y * 6 + k) * n, side, y * n, n); made.SetPixelData(side, 0, (CubemapFace)k); }
                made.Apply(true, true); round = made;
            }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] " + name + ": " + e.GetType().Name + " " + e.Message); }
            return round;
        }

        internal static Mesh Mesh(string name)
        {
            if (meshes.TryGetValue(name, out var mesh) && mesh) return mesh; if ((mesh = Made(name)) != null) { finishes[name] = new[] { name }; return meshes[name] = mesh; }
            string file = name.StartsWith("B ") ? "glass.bin" : "show.bin"; // the baubles have a file of their own
            if (!files.TryGetValue(file, out var f)) files[file] = f = new ShowPieces(Bytes(file)); mesh = f.Read(name, out var names); finishes[name] = names; return meshes[name] = mesh;
        }
        // Heaps of quads that know nothing but eight chances each (GoldenRain, ShowSmoke), and a round patch laid on the ground.
        static Mesh Made(string name) => name switch { "Sparks" => Heap(name, 4600, 11), "SparksFar" => Heap(name, 800, 12), "Puffs" => Heap(name, 56, 13), "Ground" => Patch(name), _ => null };
        static Mesh Heap(string name, int count, uint seed)
        {
            uint x = seed * 2654435761u; float Next() { x ^= x << 13; x ^= x >> 17; x ^= x << 5; return (x >> 8) / 16777216f; }
            var born = new float[count]; for (int i = 0; i < count; i++) born[i] = (i + Next()) / count; for (int i = count - 1; i > 0; i--) { int k = (int)(Next() * (i + 1)) % (i + 1); (born[i], born[k]) = (born[k], born[i]); }
            var at = new Vector3[count * 4]; var uv = new Vector2[count * 4]; var a = new Vector4[count * 4]; var b = new Vector4[count * 4]; var tri = new int[count * 6];
            for (int i = 0; i < count; i++)
            {
                var p = new Vector4(born[i], Next(), Next(), Next()); var q = new Vector4(Next(), Next(), Next(), Next()); for (int k = 0; k < 4; k++) { uv[i * 4 + k] = new Vector2(k & 1, k >> 1); a[i * 4 + k] = p; b[i * 4 + k] = q; }
                tri[i * 6] = i * 4; tri[i * 6 + 1] = i * 4 + 2; tri[i * 6 + 2] = i * 4 + 1; tri[i * 6 + 3] = i * 4 + 1; tri[i * 6 + 4] = i * 4 + 2; tri[i * 6 + 5] = i * 4 + 3;
            }
            var m = new Mesh { name = "Show " + name, indexFormat = IndexFormat.UInt16, vertices = at, uv = uv }; m.SetUVs(1, a); m.SetUVs(2, b); m.triangles = tri; return m;
        }
        static Mesh Patch(string name)
        {
            const int rings = 20, sides = 40; var uv = new Vector2[1 + rings * sides]; var tri = new List<int>();
            for (int i = 0; i < rings; i++) { float r = Mathf.Pow((i + 1f) / rings, 1.35f); for (int k = 0; k < sides; k++) { float a = k * 2 * Mathf.PI / sides; uv[1 + i * sides + k] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r; int n = (k + 1) % sides, p = 1 + i * sides, q = p + sides; if (i == 0) tri.AddRange(new[] { 0, 1 + n, 1 + k }); if (i + 1 < rings) tri.AddRange(new[] { p + k, p + n, q + k, p + n, q + n, q + k }); } }
            return new Mesh { name = "Show " + name, vertices = Array.ConvertAll(uv, p => new Vector3(p.x, 0, p.y)), uv = uv, triangles = tri.ToArray() };
        }
        internal static string[] Finishes(string mesh) { Mesh(mesh); return finishes[mesh]; }

        internal static Material Paint(string shader, string name, Action<Material> dress = null)
        {
            if (paints.TryGetValue(name, out var m) && m) return m;
            var s = Shade(shader); m = new Material(s ? s : Shader.Find("Standard")) { name = "Show • " + name }; dress?.Invoke(m); return paints[name] = m;
        }
        /// The finish of a part, by its name in the model.
        static Material Solid(string piece, string finish) => Paint("ShowSolid", piece + " " + finish, m =>
        {
            void Set(Color c, float metal, float smooth, string relief = null, float tile = 1, float bump = 1)
            {
                m.SetColor("_Color", c); m.SetFloat("_Metal", metal); m.SetFloat("_Smooth", smooth); m.SetFloat("_Bump", bump);
                if (relief != null) { m.SetTexture("_Relief", Relief(relief)); m.SetTextureScale("_Relief", new Vector2(tile, tile)); m.SetTextureScale("_MainTex", new Vector2(tile, tile)); }
            }
            switch (finish)
            {
                case "label": Set(Color.white, 1, 1); m.SetTexture("_MainTex", Sheet("label.jpg", false)); m.SetTexture("_Finish", Sheet("label-f.jpg", true)); m.SetTexture("_Relief", Sheet("label-n.jpg", true)); break;
                case "gold": Set(new Color(1f, .74f, .33f), .95f, .74f); break;
                case "brass": Set(new Color(.86f, .62f, .27f), .92f, .66f, "foil", 4, .5f); break;
                case "foil": Set(new Color(1f, .76f, .36f), .92f, .80f, "foil", 1.5f, .8f); break;
                case "wood": Set(new Color(.50f, .30f, .17f), 0, .34f, "wood", 2); break;
                case "clay": Set(new Color(.36f, .31f, .29f), 0, .10f, "paper", 3); break;
                case "hole": Set(new Color(.012f, .010f, .010f), 0, 0); break;
                case "fuse": Set(new Color(.20f, .46f, .24f), 0, .25f, "wood", 1); break;
                case "ribbon": Set(new Color(.68f, .06f, .13f), .10f, .62f, "wood", 1, .5f); break;
                case "bamboo": Set(new Color(.74f, .54f, .28f), 0, .46f, "wood", 2); break;
                case "wire": Set(new Color(.60f, .60f, .63f), .9f, .55f); break;
                case "wax": Set(new Color(.93f, .87f, .72f), 0, .62f, "paper", 1); m.SetColor("_Own", new Color(.30f, .13f, .035f)); break;
                case "wick": Set(new Color(.20f, .13f, .10f), 0, .1f); m.SetColor("_Own", new Color(.9f, .30f, .05f)); break;
                case "frame": Set(new Color(.075f, .10f, .30f), .15f, .84f); m.SetFloat("_Glitter", .85f); m.SetColor("_Spark", new Color(1f, .76f, .38f)); break;
                case "black": Set(new Color(.035f, .035f, .04f), 0, .60f); break;
                case "steel": Set(new Color(.80f, .80f, .84f), .95f, .72f); break;
                case "post": Set(new Color(.62f, .70f, .84f), .1f, .92f); break;
                case "lamp": Set(new Color(.6f, .02f, .02f), 0, .8f); m.SetColor("_Own", new Color(2.2f, .10f, .05f)); break;
                default: Set(Color.white, 0, .4f); break;
            }
        });
        /// The mod's own small tiles (FestiveSurfaces).
        internal static Func<string, Texture2D> Tile = name =>
        {
            using var s = typeof(ShowArt).Assembly.GetManifestResourceStream("FestiveSurfaces." + name + "_normal.png"); if (s == null) return null; using var m = new MemoryStream(); s.CopyTo(m);
            var t = new Texture2D(2, 2, TextureFormat.RGB24, true, true) { name = "Show " + name, anisoLevel = 4 }; ImageConversion.LoadImage(t, m.ToArray(), true); return t;
        };
        internal static Texture2D Relief(string name) { if (!sheets.TryGetValue("tile " + name, out var t) || !t) sheets["tile " + name] = t = Tile(name); return t; }

        internal static Material[] Solids(string piece, string mesh) => Array.ConvertAll(Finishes(mesh), f => Solid(piece, f));
        internal static MeshRenderer Part(Transform parent, string name, string mesh, params Material[] paint)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.layer = parent.gameObject.layer; go.AddComponent<MeshFilter>().sharedMesh = Mesh(mesh);
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = paint; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes; return r;
        }
        /// A part that only shines: no shadow, and a box of its own, for the shader decides where it is drawn.
        internal static MeshRenderer Glow(Transform parent, string name, string mesh, Material paint, Bounds box)
        {
            var r = Part(parent, name, mesh, paint); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.localBounds = box; return r;
        }
        static Mesh card;
        /// One quad (uv 0..1) for a flame or a breath of light.
        internal static MeshRenderer Card(Transform parent, string name, Material paint, float reach)
        {
            if (!card) { card = new Mesh { name = "Show card", vertices = new[] { new Vector3(-.5f, -.5f), new Vector3(.5f, -.5f), new Vector3(-.5f, .5f), new Vector3(.5f, .5f) }, uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one }, triangles = new[] { 0, 2, 1, 1, 2, 3 } }; card.UploadMeshData(false); }
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.layer = parent.gameObject.layer; go.AddComponent<MeshFilter>().sharedMesh = card; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = paint;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.localBounds = new Bounds(Vector3.zero, Vector3.one * reach); return r;
        }
        internal static Light Lamp(Transform parent, string name, Color tint, float range)
        {
            var l = new GameObject(name).AddComponent<Light>(); l.transform.SetParent(parent, false); l.type = LightType.Point; l.color = tint; l.range = range; l.intensity = 0; l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForcePixel; l.enabled = false; return l;
        }
        internal static float Hash(float x) { x = Mathf.Repeat(Mathf.Sin(x * 127.1f + 11.7f) * 43758.547f, 1); return x; }
        internal static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3 - 2 * x); }
        internal static float Span(float a, float b, float x) => Ease((x - a) / (b - a));

        /// Everything the show pieces need, a step at a time while the hall is built: nobody's first fountain waits for a picture.
        internal static System.Collections.IEnumerator Warm()
        {
            if (!Ready) yield break;
            foreach (string mesh in new[] { "Lantern", "LanternFar", "LanternFrame", "Fountain", "Glasses", "GlassesGas", "GlassesGlass", "GlassesAura", "GlassesFar", "GlassesGasFar", "GlassesAuraFar", "Postcard", "Sparks", "SparksFar", "Puffs", "Ground" }) { Mesh(mesh); yield return null; }
            foreach (string sheet in new[] { "lantern.jpg", "lantern-n.jpg", "label.jpg", "label-f.jpg", "label-n.jpg" }) { Sheet(sheet, sheet != "label.jpg"); yield return null; }
            foreach (string sheet in new[] { "card-inside.jpg", "card-back.jpg", "card-foil.png" }) { Sheet(sheet, sheet == "card-foil.png", true); yield return null; }
            for (int k = 0; k < PostcardLook.Pictures; k++) { PostcardLook.Picture(k); yield return null; }
            Round("bauble-yard.png"); yield return null;
        }
        internal static void Forget()
        {
            foreach (var m in paints.Values) if (m) Object.Destroy(m); foreach (var t in sheets.Values) if (t) Object.Destroy(t); foreach (var m in meshes.Values) if (m) Object.Destroy(m); if (card) Object.Destroy(card); if (round) Object.Destroy(round);
            turned = false; paints.Clear(); sheets.Clear(); meshes.Clear(); finishes.Clear(); files.Clear();
        }
    }
}
