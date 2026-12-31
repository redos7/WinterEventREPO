using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Look-development and the shipping bundle of the four suits of the host (Authoring/ChristmasWardrobe/host_suits.py).
public static class HostLook
{
    [Serializable] class RigMesh { public string mesh; public bool active; public float[] v, n, uv; public int[] tri; public float[] m; }
    [Serializable] class Socket { public string name; public float[] m; }
    [Serializable] class Rig { public RigMesh[] meshes; public Socket[] sockets; }
    [Serializable] class Extra { public string name; public float[] v, n, c, mr, e; public int[] tri; }
    [Serializable] class Extras { public Extra[] items; }

    public static void Bundle()
    {
        const BuildTarget target = BuildTarget.StandaloneWindows64;
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
        PlayerSettings.SetGraphicsAPIs(target, new[] { GraphicsDeviceType.Direct3D11 });
        Directory.CreateDirectory("Bundles");
        var map = new AssetBundleBuild { assetBundleName = "host-suits-d3d11", assetNames = new[] { "Assets/HostSuit.shader", "Assets/HostSuitClear.shader", "Assets/HostSuitGlow.shader", "Assets/HostAtlas.shader", "Assets/HostGown.shader", "Assets/HostDemon.shader", "Assets/HostDemonFire.shader", "Assets/HostKing.shader", "Assets/HostFrost.shader" }.Where(File.Exists).ToArray() };
        if (!BuildPipeline.BuildAssetBundles("Bundles", new[] { map }, BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, target)) throw new Exception("bundle failed");
        Pictures(target);
        foreach (var n in map.assetNames) foreach (var e in ShaderUtil.GetShaderMessages(AssetDatabase.LoadAssetAtPath<Shader>(n))) Debug.Log("SHADER " + n + " " + e.severity + " " + e.message + " " + e.line);
        Debug.Log("Finery built " + Application.unityVersion);
    }

    /// The painted atlases, each suit's in a bundle of its own: BC7 for colour, mask and glow, BC5 for the normals.
    static void Pictures(BuildTarget target)
    {
        if (!Directory.Exists("Assets/Tex")) return;
        AssetDatabase.Refresh();
        var all = Directory.GetFiles("Assets/Tex", "*.png").Select(f => f.Replace('\\', '/')).ToArray();
        foreach (var f in all)
        {
            var i = (TextureImporter)AssetImporter.GetAtPath(f); bool normal = f.Contains("_normal"), colour = f.Contains("_albedo") || f.Contains("_glow");
            i.textureType = TextureImporterType.Default; i.sRGBTexture = colour; i.mipmapEnabled = true; i.mipMapsPreserveCoverage = f.Contains("_albedo"); i.alphaTestReferenceValue = .5f; i.alphaIsTransparency = false; i.wrapMode = TextureWrapMode.Clamp; i.anisoLevel = 6; i.isReadable = false; i.maxTextureSize = 2048;
            i.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Standalone", overridden = true, maxTextureSize = 2048, format = normal ? TextureImporterFormat.BC5 : TextureImporterFormat.BC7, textureCompression = TextureImporterCompression.CompressedHQ });
            i.SaveAndReimport();
        }
        var maps = all.GroupBy(f => Path.GetFileName(f).Split('_')[0]).Select(g => new AssetBundleBuild { assetBundleName = "tex-" + g.Key.Substring(4), assetNames = g.ToArray() }).ToArray();
        if (maps.Length > 0 && !BuildPipeline.BuildAssetBundles("Bundles", maps, BuildAssetBundleOptions.StrictMode, target)) throw new Exception("pictures failed");
    }

    static Matrix4x4 M(float[] m) { var r = new Matrix4x4(); for (int i = 0; i < 16; i++) r[i / 4, i % 4] = m[i]; return r; }
    static Vector3[] V3(float[] a) => Enumerable.Range(0, a.Length / 3).Select(i => new Vector3(a[3 * i], a[3 * i + 1], a[3 * i + 2])).ToArray();

    static float phase, clock, drag, live = 1, thirteen, tuck;
    static string OutDir => Environment.GetEnvironmentVariable("FINERY_OUT");

    static List<Renderer> Suit(StarlightCabaret.FineryModel model, Rig rig, Vector3 at, float yaw)
    {
        var root = new GameObject("robot").transform; root.position = at; root.rotation = Quaternion.Euler(0, yaw, 0);
        Robot(rig, root);
        var sockets = new Dictionary<string, Transform>();
        foreach (var s in rig.sockets)
        {
            var t = new GameObject(s.name).transform; t.SetParent(root, false); var m = M(s.m);
            t.localPosition = m.GetColumn(3); t.localRotation = Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1)); sockets[s.name] = t;
        }
        var all = new List<Renderer>(); var other = new List<Renderer>(); model.Attach(n => sockets[n], 0, all, other); if (lod) (all, other) = (other, all); foreach (var r in other) r.enabled = false; return all;
    }
    static Material body; static bool lod = Environment.GetEnvironmentVariable("FINERY_LOD") == "1";
    static void Robot(Rig rig, Transform root)
    {
        if (!body) { body = new Material(Shader.Find("Standard")); body.color = new Color(.60f, .59f, .56f); body.SetFloat("_Metallic", .35f); body.SetFloat("_Glossiness", .52f); }
        foreach (var p in rig.meshes)
        {
            var mesh = new Mesh { vertices = V3(p.v), normals = V3(p.n), triangles = p.tri }; mesh.RecalculateBounds();
            var go = new GameObject(p.mesh); go.transform.SetParent(root, false); var m = M(p.m);
            go.transform.localPosition = m.GetColumn(3); go.transform.localRotation = Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1)); go.transform.localScale = m.lossyScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh; var mat = body;
            if (p.mesh.Contains("iris")) { mat = new Material(body); mat.color = Color.black; } else if (p.mesh.Contains("eye_")) { mat = new Material(body); mat.color = new Color(.9f, .9f, .85f); }
            if (p.mesh.Contains("health")) { mat = new Material(body); mat.color = new Color(.1f, .3f, .15f); }
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }
    }
    static void Other(Rig rig, Extra x, Vector3 at, float yaw)
    {
        var root = new GameObject(x.name).transform; root.position = at; root.rotation = Quaternion.Euler(0, yaw, 0); Robot(rig, root);
        var groups = Enumerable.Range(0, x.tri.Length / 3).GroupBy(t => { int v = x.tri[3 * t]; return (x.c[3 * v], x.c[3 * v + 1], x.c[3 * v + 2], x.mr[2 * v], x.mr[2 * v + 1], x.e[3 * v], x.e[3 * v + 1], x.e[3 * v + 2]); });
        var mesh = new Mesh { indexFormat = IndexFormat.UInt32, vertices = V3(x.v), normals = V3(x.n) }; var mats = new List<Material>(); var gl = groups.ToList(); mesh.subMeshCount = gl.Count;
        for (int i = 0; i < gl.Count; i++)
        {
            mesh.SetTriangles(gl[i].SelectMany(t => new[] { x.tri[3 * t], x.tri[3 * t + 1], x.tri[3 * t + 2] }).ToArray(), i); var k = gl[i].Key;
            var m = new Material(Shader.Find("Standard")); m.color = new Color(k.Item1, k.Item2, k.Item3); m.SetFloat("_Metallic", k.Item4); m.SetFloat("_Glossiness", 1 - k.Item5); m.SetInt("_Cull", 0);
            if (k.Item6 + k.Item7 + k.Item8 > 0) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(k.Item6, k.Item7, k.Item8).linear * .9f); }
            mats.Add(m);
        }
        var go = new GameObject("costume"); go.transform.SetParent(root, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterials = mats.ToArray();
    }

    /// What Mod/HostWings.cs tells the shader. pose: 0 at rest, 1 spread in a jump, 2 beside a wall, 3 seated.
    static int pose;
    static void Uniforms(IEnumerable<Renderer> all, float unused)
    {
        var p = new MaterialPropertyBlock(); bool low = pose == 3;
        p.SetFloat("_Clock", clock); p.SetFloat("_Live", live); p.SetVector("_KingLight", new Vector4(.80f, .31f, 1, .83f)); p.SetVector("_KingFur", new Vector4(0, .10f * drag, -.45f * drag, .02f)); p.SetVector("_FrostFur", new Vector4(0, .10f * drag, -.45f * drag, .02f)); p.SetVector("_FrostGlow", Vector4.one);
        p.SetVector("_Sway", new Vector4(0, .05f * drag, -.26f * drag, .3f * drag)); p.SetVector("_Hem", new Vector4(0, 0, -.2f * drag, .014f));
        p.SetVector("_Floor", new Vector4(0, 1, 0, .876f)); p.SetVector("_Tuck", new Vector4(low ? 1 : 0, pose == 1 ? .35f : 0, 0, 0));
        p.SetVector("_WingS", new Vector4(.1105f, 1.150f - .876f, -.330f)); p.SetVector("_WingE", new Vector4(.3705f, 1.345f - .876f, -.400f)); p.SetVector("_WingW", new Vector4(.5525f, 1.595f - .876f, -.440f));
        p.SetVector("_Wing", pose == 1 ? new Vector4(.16f, .30f, .42f, -.10f) : Vector4.zero); p.SetVector("_WingFan", pose == 1 ? new Vector4(.55f, .55f, .55f) : Vector4.zero);
        p.SetVector("_Wing2", new Vector4(pose >= 2 ? 1 : 0, low ? 1 : 0, 0, 1)); p.SetVector("_Wing3", Vector4.zero);
        p.SetVectorArray("_ChainAt", new Vector4[160]); var of = new Vector4[32]; for (int i = 0; i < 32; i++) of[i] = new Vector4(0, 2, 1, 0); p.SetVectorArray("_ChainOf", of);
        var tail = new Vector4[8]; var up = new Vector4[8];
        for (int i = 0; i < 8; i++) { float u = i / 7f; tail[i] = low ? new Vector3(.10f + .22f * u, -.23f - .1f * u, -.33f + .1f * u) : new Vector3(.62f * u * u + .10f * Mathf.Sin(u * 5), .70f - .876f - .58f * Mathf.Sin(Mathf.Min(u * 1.9f, 1.571f)) + .46f * Mathf.Pow(Mathf.Max(0, u - .55f) / .45f, 2), -.30f - .42f * Mathf.Sin(u * 2.4f)); up[i] = new Vector4(.55f * u, 1, .25f, low ? .55f : 1); }
        p.SetVectorArray("_Tail", tail); p.SetVectorArray("_TailUp", up);
        foreach (var r in all) r.SetPropertyBlock(p);
    }

    static void Light(string kind)
    {
        foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(l.gameObject);
        void Add(LightType t, Vector3 at, Color c, float i, float range = 12)
        {
            var l = new GameObject("l").AddComponent<Light>(); l.type = t; l.transform.position = at; if (t != LightType.Point) l.transform.LookAt(new Vector3(0, 1.2f, 0)); l.color = c; l.intensity = i; l.range = range; l.spotAngle = 50; l.shadows = t == LightType.Point ? LightShadows.None : LightShadows.Soft;
        }
        RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        if (kind == "studio") { RenderSettings.ambientLight = new Color(.13f, .15f, .19f); Add(LightType.Directional, new Vector3(2, 4, 3), new Color(1, .94f, .86f), 1.25f); Add(LightType.Point, new Vector3(-2.4f, 1.6f, 2), new Color(.7f, .82f, 1), 1.3f); Add(LightType.Point, new Vector3(-1.4f, 2.8f, -2), new Color(.75f, .88f, 1), 2.2f); }
        if (kind == "hall") { RenderSettings.ambientLight = new Color(.10f, .075f, .06f); Add(LightType.Point, new Vector3(1.6f, 3.6f, 2.4f), new Color(1, .72f, .42f), 2.4f); Add(LightType.Point, new Vector3(-2.6f, 3.2f, -1), new Color(1, .66f, .38f), 2.0f); }
        if (kind == "night") { RenderSettings.ambientLight = new Color(.030f, .040f, .070f); Add(LightType.Directional, new Vector3(-2, 4, 2), new Color(.55f, .68f, 1), .28f); }
        if (kind == "stage") { RenderSettings.ambientLight = new Color(.02f, .02f, .03f); Add(LightType.Spot, new Vector3(2.5f, 5, 4), new Color(1, .35f, .55f), 5); Add(LightType.Spot, new Vector3(-3, 5, 2), new Color(.3f, .5f, 1), 5); }
    }

    static void Atlas(Material m, string stem)
    {
        if (!File.Exists(stem + "_albedo.png")) return;
        Texture2D Read(string n, bool linear) { var t = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear) { anisoLevel = 8, wrapMode = TextureWrapMode.Clamp }; t.LoadImage(File.ReadAllBytes(stem + "_" + n + ".png")); return t; }
        m.SetTexture("_Albedo", Read("albedo", false)); m.SetTexture("_Bump", Read("normal", true)); m.SetTexture("_Mask", Read("mask", true)); m.SetTexture("_Glow", Read("glow", false));
        m.SetVector("_GlowGain", Vector4.one * 2.1f); m.SetColor("_ThroughTint", new Color(.50f, .38f, .10f)); m.SetColor("_SheenTint", Color.white);
    }
    static Texture2D Shot(Vector3 eye, Vector3 look, float fov, int w, int h, Color back)
    {
        var cam = new GameObject("cam").AddComponent<Camera>(); cam.transform.position = eye; cam.transform.LookAt(look); cam.fieldOfView = fov; cam.nearClipPlane = .05f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = back; cam.allowHDR = true;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
        var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply(); RenderTexture.active = null; UnityEngine.Object.DestroyImmediate(cam.gameObject); UnityEngine.Object.DestroyImmediate(rt); return t;
    }
    static void Save(string name, params Texture2D[] row)
    {
        int w = row.Sum(t => t.width), h = row.Max(t => t.height); var s = new Texture2D(w, h, TextureFormat.RGB24, false); int x = 0;
        foreach (var t in row) { s.SetPixels(x, 0, t.width, t.height, t.GetPixels()); x += t.width; }
        File.WriteAllBytes(Path.Combine(OutDir, name + ".jpg"), s.EncodeToJPG(90));
    }

    public static void Look()
    {
        PlayerSettings.colorSpace = ColorSpace.Linear; QualitySettings.antiAliasing = 4; QualitySettings.pixelLightCount = 8;
        var env = Environment.GetEnvironmentVariable("FINERY_SHOTS") ?? "turn"; var data = Environment.GetEnvironmentVariable("FINERY_DATA");
        var rig = JsonUtility.FromJson<Rig>(File.ReadAllText(data + "/rig-flat.json"));
        foreach (var n in new[] { "HostSuit", "HostSuitClear", "HostSuitGlow" }) foreach (var e in ShaderUtil.GetShaderMessages(AssetDatabase.LoadAssetAtPath<Shader>("Assets/" + n + ".shader"))) Debug.Log("SHADER " + n + " " + e.severity + " " + e.message + " " + e.line);
        Shader S(string n) => AssetDatabase.LoadAssetAtPath<Shader>("Assets/" + n + ".shader");
        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.transform.localScale = Vector3.one * 4; var fm = new Material(Shader.Find("Standard")); fm.color = new Color(.16f, .17f, .20f); fm.SetFloat("_Glossiness", .3f); floor.GetComponent<Renderer>().sharedMaterial = fm;
        var dark = new Color(.035f, .045f, .065f); Vector3 mid = new Vector3(0, 1.08f, 0); clock = 26;
        Vector3 Ring(float deg, float d, float y) => new Vector3(Mathf.Sin(deg * Mathf.Deg2Rad) * d, y, Mathf.Cos(deg * Mathf.Deg2Rad) * d);
        foreach (var k in Environment.GetEnvironmentVariable("FINERY_KINDS").Split(','))
        {
            StarlightCabaret.FineryModel model; using (var f = File.OpenRead(data + "/suit" + k + ".bin")) model = new StarlightCabaret.FineryModel(f, null, S(File.Exists(data + "/suit" + k + "_albedo.png") ? k == "3" ? "HostKing" : k == "6" || k == "7" ? "HostFrost" : "HostAtlas" : "HostSuit"), S("HostSuitGlow"), S("HostSuitClear")); Atlas(model.Lit, data + "/suit" + k);
            Light("studio"); var suit = Suit(model, rig, Vector3.zero, 0); drag = 0; Uniforms(suit, 0);
            if (env.Contains("far")) { Light("hall"); Save(k + "-far", new[] { 3f, 8f, 25f }.Select(d => Shot(Ring(195, d, 1.5f), mid, 60, 640, 420, dark)).ToArray()); Light("studio"); }
            Vector3 up_ = new Vector3(0, 1.10f, 0); var night_ = new Color(.012f, .012f, .014f);
            if (env.Contains("gate")) { Light("studio"); Save(k + "-gate", new[] { 0f, -90, 180 }.Select(a => Shot(Ring(a, 5.2f, 1.35f), new Vector3(0, 1.02f, 0), 26, 900, 1000, night_)).ToArray()); Save(k + "-heads", new[] { 8f, -60, 60, 180 }.Select(a => Shot(Ring(a, 2.3f, 1.62f), new Vector3(0, 1.50f, 0), 30, 760, 760, night_)).ToArray()); }
            if (env.Contains("body")) Save(k + "-body", new[] { 0f, -35, 180 }.Select(a => Shot(Ring(a, 2.6f, 1.0f), new Vector3(0, .72f, 0), 34, 800, 800, night_)).ToArray());
            if (env.Contains("hall")) { Light("hall"); Save(k + "-hall", new[] { 10f, -60, 190 }.Select(a => Shot(Ring(a, 4.6f, 1.45f), new Vector3(0, 1.02f, 0), 29, 760, 860, night_)).ToArray()); Light("studio"); }
            if (env.Contains("turn")) Save(k + "-turn", new[] { 0f, 35, 90, 180, 215 }.Select(a => Shot(Ring(a, 4.2f, 1.35f), mid, 34, 470, 760, dark)).ToArray());
            if (env.Contains("close")) Save(k + "-close", Shot(Ring(8, 1.9f, 1.5f), new Vector3(0, 1.35f, .1f), 36, 760, 760, dark), Shot(Ring(190, 2.3f, 1.5f), new Vector3(0, 1.1f, -.2f), 40, 760, 760, dark));
            if (env.Contains("night")) { Light("night"); Save(k + "-night", new[] { 15f, 200 }.Select(a => Shot(Ring(a, 3.4f, 1.4f), mid, 40, 560, 700, new Color(.02f, .03f, .06f))).ToArray()); }
            foreach (var (name, n) in new[] { ("jump", 1), ("fold", 2), ("seat", 3) }) if (env.Contains(name)) { Light("hall"); pose = n; Uniforms(suit, 0); Save(k + "-" + name, new[] { 12f, 90, 180 }.Select(a => Shot(Ring(a, 4.6f, 1.35f), mid, 36, 620, 640, dark)).ToArray()); pose = 0; Uniforms(suit, 0); }
            if (env.Contains("run")) { Light("hall"); drag = 1; Uniforms(suit, 0); Save(k + "-run", new[] { 110f, 200 }.Select(a => Shot(Ring(a, 4f, 1.4f), mid, 40, 640, 700, dark)).ToArray()); }
            UnityEngine.Object.DestroyImmediate(GameObject.Find("robot")); model.Dispose();
        }
        Debug.Log("Finery look done");
    }
}
