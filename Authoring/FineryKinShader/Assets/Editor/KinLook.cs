using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Look-development and the shipping bundle of the four later suits (Authoring/ChristmasWardrobe/estate_suits.py).
public static class KinLook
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
        var map = new AssetBundleBuild { assetBundleName = "finery-kin-d3d11", assetNames = new[] { "Assets/FineryKin.shader", "Assets/FineryKinClear.shader" } };
        if (!BuildPipeline.BuildAssetBundles("Bundles", new[] { map }, BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, target)) throw new Exception("bundle failed");
        foreach (var n in map.assetNames) foreach (var e in ShaderUtil.GetShaderMessages(AssetDatabase.LoadAssetAtPath<Shader>(n))) Debug.Log("SHADER " + n + " " + e.severity + " " + e.message + " " + e.line);
        Debug.Log("Finery built " + Application.unityVersion);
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

    static Vector4[] Rib(float run, float rise)
    {
        var r = new Vector4[20];
        for (int s = 0; s < 2; s++) for (int i = 0; i < 10; i++)
        {
            float u = i / 9f, x = s * 2 - 1;
            r[s * 10 + i] = new Vector3(x * (.355f + .42f * Mathf.Sin(u * 1.6f) * (1 - .3f * run)), 1.19f - .876f + .05f * Mathf.Sin(u * 5) - .80f * u * u * (1 - run) - .25f * u * run + rise * u, -.06f - .30f * u - .75f * u * run);
        }
        return r;
    }
    static void Uniforms(IEnumerable<Renderer> all, float unused)
    {
        var p = new MaterialPropertyBlock();
        p.SetFloat("_Clock", clock); p.SetFloat("_Flow", clock); p.SetFloat("_Live", live);
        p.SetVector("_Sway", new Vector4(0, .05f * drag, -.26f * drag, .3f * drag)); p.SetVector("_Hem", new Vector4(0, 0, -.2f * drag, .014f));
        p.SetVector("_Floor", new Vector4(0, 1, 0, .876f)); p.SetVector("_Tuck", new Vector4(tuck, 0, 0, 0)); p.SetVectorArray("_Rib", Rib(drag, 0));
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
        foreach (var n in new[] { "FineryKin", "FineryKinClear" }) foreach (var e in ShaderUtil.GetShaderMessages(AssetDatabase.LoadAssetAtPath<Shader>("Assets/" + n + ".shader"))) Debug.Log("SHADER " + n + " " + e.severity + " " + e.message + " " + e.line);
        Shader S(string n) => AssetDatabase.LoadAssetAtPath<Shader>("Assets/" + n + ".shader");
        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.transform.localScale = Vector3.one * 4; var fm = new Material(Shader.Find("Standard")); fm.color = new Color(.16f, .17f, .20f); fm.SetFloat("_Glossiness", .3f); floor.GetComponent<Renderer>().sharedMaterial = fm;
        var dark = new Color(.035f, .045f, .065f); Vector3 mid = new Vector3(0, 1.08f, 0); clock = 26;
        Vector3 Ring(float deg, float d, float y) => new Vector3(Mathf.Sin(deg * Mathf.Deg2Rad) * d, y, Mathf.Cos(deg * Mathf.Deg2Rad) * d);
        foreach (var k in Environment.GetEnvironmentVariable("FINERY_KINDS").Split(','))
        {
            StarlightCabaret.FineryModel model; using (var f = File.OpenRead(data + "/kin" + k + ".bin")) model = new StarlightCabaret.FineryModel(f, null, S("FineryKin"), S("FineryKin"), S("FineryKinClear"));
            if (k == "1") model.Clear.SetFloat("_Solid", 1);
            if (k == "4") { var t = new Texture2D(2, 2, TextureFormat.RGBA32, true); t.LoadImage(File.ReadAllBytes(data + "/frames.png")); model.Lit.SetTexture("_Frames", t); }
            Light("studio"); var suit = Suit(model, rig, Vector3.zero, 0); drag = 0; Uniforms(suit, 0);
            if (env.Contains("turn")) Save(k + "-turn", new[] { 0f, 35, 90, 180, 215 }.Select(a => Shot(Ring(a, 4.2f, 1.35f), mid, 34, 470, 760, dark)).ToArray());
            if (env.Contains("close")) Save(k + "-close", Shot(Ring(8, 1.9f, 1.5f), new Vector3(0, 1.35f, .1f), 36, 760, 760, dark), Shot(Ring(190, 2.3f, 1.5f), new Vector3(0, 1.1f, -.2f), 40, 760, 760, dark));
            if (env.Contains("night")) { Light("night"); Save(k + "-night", new[] { 15f, 200 }.Select(a => Shot(Ring(a, 3.4f, 1.4f), mid, 40, 560, 700, new Color(.02f, .03f, .06f))).ToArray()); }
            if (env.Contains("run")) { Light("hall"); drag = 1; Uniforms(suit, 0); Save(k + "-run", new[] { 110f, 200 }.Select(a => Shot(Ring(a, 4f, 1.4f), mid, 40, 640, 700, dark)).ToArray()); }
            if (env.Contains("stand")) { Light("hall"); foreach (var r in suit) r.enabled = false; var go = new GameObject("form"); go.transform.position = new Vector3(1.7f, 0, 0); go.AddComponent<MeshFilter>().sharedMesh = model.Stand; go.AddComponent<MeshRenderer>().sharedMaterial = model.Lit; var b0 = new MaterialPropertyBlock(); b0.SetFloat("_Live", 1); go.GetComponent<Renderer>().SetPropertyBlock(b0); Save(k + "-stand", Shot(new Vector3(1.7f, 1.5f, 4.2f), new Vector3(1.7f, .95f, 0), 36, 700, 700, dark)); UnityEngine.Object.DestroyImmediate(go); }
            UnityEngine.Object.DestroyImmediate(GameObject.Find("robot")); model.Dispose();
        }
        Debug.Log("Finery look done");
    }
}
