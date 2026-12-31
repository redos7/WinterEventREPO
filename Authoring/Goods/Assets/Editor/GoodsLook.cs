using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using StarlightCabaret;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Stills and turntables of the treats, built by the mod's own GoodsModels.cs and drawn with the shaders themselves. GOODS_SHOTS: name:room:turn,... ;
// GOODS_FILM=name:room films one turn (90 frames). Rooms: hall (warm chandelier, violet ambient), night (moon, a lantern behind).
public static class GoodsLook
{
    static Transform root; static readonly List<Action> clean = new List<Action>();
    static string Data => Environment.GetEnvironmentVariable("GOODS_DATA"); static string Out => Environment.GetEnvironmentVariable("GOODS_OUT");
    static void Say(string name)
    {
        root = new GameObject("Thing").transform; Transform R() => root;
        switch (name)
        {
            case "mandarin": new MandarinBody(R()); break;
            case "peeling1": new MandarinBody(R()).Peeled(.28f, 8); break;
            case "peeling2": new MandarinBody(R()).Peeled(.62f, 8); break;
            case "segments": new MandarinBody(R()).Peeled(1, 8); break;
            case "segments5": new MandarinBody(R()).Peeled(1, 5); break;
            case "cookie": new CookieBody(R()); break;
            case "cookieopen": new CookieBody(R()).Open(1, 1, Words()); break;
            case "cookiehalf": new CookieBody(R()).Open(.6f, .35f, Words()); break;
            case "red": new LollipopBody(R(), false); break;
            case "amber": new LollipopBody(R(), true); break;
            case "licked1": new LollipopBody(R(), false).Licked(.33f, .8f); break;
            case "licked2": new LollipopBody(R(), false).Licked(.66f, .8f); break;
            case "licked3": new LollipopBody(R(), false).Licked(1, .8f); break;
            case "sushki": for (int k = 0; k < 9; k++) { var r = SushkaBody.Make(R(), k); float a = (k - 4) * .40f; r.transform.localPosition = new Vector3(Mathf.Sin(a) * .105f, -Mathf.Cos(a) * .085f, (k % 2) * .012f); r.transform.localRotation = Quaternion.Euler(20 + k * 13, 66 + k * 9, a * Mathf.Rad2Deg); } break;
            case "sushka": SushkaBody.Make(R(), 0).transform.localRotation = Quaternion.Euler(-35, 20, 0); break;
            case "chestnuts": new ChestnutsBody(R()); break;
            case "chestnuts3": new ChestnutsBody(R()).Left(3); break;
            case "nut": { var r = GoodsModels.Part(R(), "Nut", GoodsModels.Get("chestnut").Mesh, GoodsModels.Nut); r.transform.localRotation = Quaternion.Euler(-10, 200, 0); break; }
        }
    }
    static Texture Words()
    {
        var t = new Texture2D(512, 104, TextureFormat.RGBA32, true); var p = new Color[512 * 104]; for (int i = 0; i < p.Length; i++) { int x = i % 512, y = i / 512; bool ink = x > 60 && x < 450 && (y > 58 && y < 72 || y > 30 && y < 44) && (x * 7 / 11 + y / 40) % 9 < 6; p[i] = ink ? new Color(.40f, .10f, .09f) : new Color(.95f, .92f, .84f); }
        t.SetPixels(p); t.Apply(true); return t;
    }
    static void Lamp(LightType type, Vector3 at, Color c, float power, float range) { var l = new GameObject("Lamp").AddComponent<Light>(); l.type = type; l.transform.position = at; if (type == LightType.Directional) l.transform.LookAt(Vector3.zero); l.color = c; l.intensity = power; l.range = range; l.renderMode = LightRenderMode.ForcePixel; l.shadows = type == LightType.Directional ? LightShadows.Soft : LightShadows.None; }
    static Material Lit(Color c, float smooth) { var m = new Material(Shader.Find("Standard")); m.color = c; m.SetFloat("_Glossiness", smooth); return m; }
    static Transform wall;
    static void Room(string room)
    {
        RenderSettings.ambientMode = AmbientMode.Trilight; var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.transform.localScale = Vector3.one * .03f; 
        if (room == "hall")
        {
            RenderSettings.ambientSkyColor = new Color(.20f, .15f, .20f); RenderSettings.ambientEquatorColor = new Color(.16f, .11f, .14f); RenderSettings.ambientGroundColor = new Color(.08f, .05f, .05f);
            Lamp(LightType.Point, new Vector3(-.9f, 1.5f, -1.1f), new Color(1, .80f, .56f), 1.5f, 5); Lamp(LightType.Point, new Vector3(1.2f, .7f, 1.3f), new Color(1, .62f, .34f), 1.6f, 5); Lamp(LightType.Point, new Vector3(1.4f, .9f, -1f), new Color(.55f, .60f, 1), .5f, 5);
            floor.GetComponent<Renderer>().sharedMaterial = Lit(new Color(.17f, .075f, .04f), .55f); floor.transform.position = Vector3.down * .22f;
        }
        else
        {
            RenderSettings.ambientSkyColor = new Color(.09f, .12f, .20f); RenderSettings.ambientEquatorColor = new Color(.06f, .08f, .14f); RenderSettings.ambientGroundColor = new Color(.10f, .12f, .17f);
            Lamp(LightType.Directional, new Vector3(-3, 5, -3), new Color(.50f, .62f, .95f), .55f, 0); Lamp(LightType.Point, new Vector3(.8f, .5f, 1.1f), new Color(1, .58f, .24f), 1.9f, 4); 
            floor.GetComponent<Renderer>().sharedMaterial = Lit(new Color(.72f, .77f, .88f), .25f); floor.transform.position = Vector3.down * .22f;
        }
        // Lamps of the room behind it, out of focus: what one sees through sugar.
        for (int k = 0; k < 9; k++) { var b = GameObject.CreatePrimitive(PrimitiveType.Sphere); b.transform.position = new Vector3(-1.5f + k * .38f, .15f + .28f * Mathf.Sin(k * 2.1f), 1.9f + .3f * Mathf.Cos(k * 1.7f)); b.transform.localScale = Vector3.one * (.05f + .03f * (k % 3)); var m = Lit(Color.black, 0); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", (k % 3 == 0 ? new Color(1, .75f, .4f) : k % 3 == 1 ? new Color(1, .45f, .3f) : new Color(.7f, .8f, 1)) * .8f); b.GetComponent<Renderer>().sharedMaterial = m; }
        wall = GameObject.CreatePrimitive(PrimitiveType.Quad).transform; wall.localScale = Vector3.one * 7; wall.GetComponent<Renderer>().sharedMaterial = Lit(room == "hall" ? new Color(.30f, .13f, .13f) : new Color(.16f, .20f, .32f), .1f); DynamicGI.UpdateEnvironment();
        var probe = new GameObject("Probe").AddComponent<ReflectionProbe>(); probe.mode = ReflectionProbeMode.Realtime; probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting; probe.resolution = 128; probe.size = Vector3.one * 8; probe.transform.position = new Vector3(0, .1f, -.05f); probe.hdr = true; probe.RenderProbe();
    }
    static Texture2D Shoot(float turn, int px, float zoom, float up)
    {
        root.localRotation = Quaternion.Euler(0, turn, 0); var all = new Bounds(); bool any = false; foreach (var r in root.GetComponentsInChildren<Renderer>()) { if (any) all.Encapsulate(r.bounds); else { all = r.bounds; any = true; } }
        var cam = new GameObject("Eye").AddComponent<Camera>(); cam.fieldOfView = 60; cam.nearClipPlane = .02f; cam.farClipPlane = 12; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.allowHDR = true;
        // From forty centimetres, as in the hand; zoom draws the picture up without coming nearer.
        cam.fieldOfView = 2 * Mathf.Atan(Mathf.Max(all.extents.x, all.extents.y, .03f) * 1.22f / .40f) * Mathf.Rad2Deg * zoom; var way = Quaternion.Euler(up, 0, 0) * Vector3.back; cam.transform.position = all.center + way * .40f; cam.transform.LookAt(all.center); wall.position = cam.transform.position + cam.transform.forward * 3.2f; wall.rotation = cam.transform.rotation;
        var rt = new RenderTexture(px, px, 24, RenderTextureFormat.ARGBHalf) { antiAliasing = 8 }; cam.targetTexture = rt; cam.Render(); var flat = RenderTexture.GetTemporary(px, px, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); Graphics.Blit(rt, flat);
        RenderTexture.active = flat; var t = new Texture2D(px, px, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, px, px), 0, 0); t.Apply(); RenderTexture.active = null; RenderTexture.ReleaseTemporary(flat); cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(cam.gameObject); rt.Release(); return t;
    }
    public static void Look()
    {
        try
        {
            PlayerSettings.colorSpace = Environment.GetEnvironmentVariable("GOODS_LINEAR") == "0" ? ColorSpace.Gamma : ColorSpace.Linear; QualitySettings.pixelLightCount = 6; QualitySettings.antiAliasing = 8;
            GoodsModels.Bytes = n => File.ReadAllBytes(Path.Combine(Data, n)); GoodsModels.Shaders = n => Shader.Find("StarlightCabaret/Goods/" + n); GoodsModels.Decode = (t, b) => t.LoadImage(b, false);
            foreach (var f in Directory.GetFiles("Assets", "*.shader")) foreach (var m in ShaderUtil.GetShaderMessages(AssetDatabase.LoadAssetAtPath<Shader>(f))) Debug.Log("GOODS SHADER " + f + ":" + m.line + " " + m.severity + " " + m.message);
            foreach (var room in new[] { "hall", "night" })
            {
                var want = (Environment.GetEnvironmentVariable("GOODS_SHOTS") ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Split(':')).Where(s => s[1] == room).ToArray(); string film = Environment.GetEnvironmentVariable("GOODS_FILM") ?? ""; bool roll = film.EndsWith(":" + room); if (want.Length == 0 && !roll) continue;
                UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene); GoodsModels.Drop(); Room(room);
                foreach (var s in want) { Say(s[0]); float turn = float.Parse(s[2]), up = s.Length > 3 ? float.Parse(s[3]) : 14; File.WriteAllBytes(Path.Combine(Out, s[0] + "-" + room + "-" + s[2] + ".png"), Shoot(turn, 640, 1, up).EncodeToPNG()); UnityEngine.Object.DestroyImmediate(root.gameObject); }
                if (roll) { string name = film.Split(':')[0]; Say(name); var spun = root; for (int k = 0; k < 90; k++) File.WriteAllBytes(Path.Combine(Out, "film-" + name + "-" + k.ToString("000") + ".png"), Shoot(k * 4, 720, 1, 12).EncodeToPNG()); UnityEngine.Object.DestroyImmediate(root.gameObject); }
            }
            Debug.Log("goods look done");
        }
        catch (Exception e) { Debug.Log("GOODS Exception " + e); EditorApplication.Exit(4); }
    }
}
