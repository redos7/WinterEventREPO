using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    /// Her body in the scene: one skinned mesh, its last part drawn once more for every layer of fur.
    internal sealed class FoxCoat
    {
        /// What all foxes share: the mesh, the sheet, the hairs. Kept while the venue stands.
        sealed class Stock
        {
            internal Mesh Mesh; internal Texture2D Sheet, Hair; internal string[] Names; internal int[] Parents; internal Vector3[] Rest; internal float Fur; internal Vector3 EyeSide, EyeAxis; internal Vector4 EyeSheet;
        }
        static Stock stock;
        internal const int Layers = 16;
        internal readonly Transform Root; internal readonly FoxBody Body; internal readonly SkinnedMeshRenderer Skin; readonly Transform[] bones; readonly Material[][] sets; readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        readonly bool furry; int shown = -1; Vector3 was, air; float gust;
        static readonly int[] Counts = { 16, 11, 7, 4, 0 };

        static Stock Load(List<Object> owned)
        {
            if (stock != null && stock.Mesh) return stock;
            var src = new StaticGltf("Grounds.Fox.glb"); var doc = src.Document; var s = new Stock(); var joints = (JArray)doc["skins"][0]["joints"]; int n = joints.Count; s.Names = new string[n]; s.Parents = new int[n]; s.Rest = new Vector3[n]; var at = new Dictionary<int, int>();
            for (int i = 0; i < n; i++) { at[(int)joints[i]] = i; s.Parents[i] = -1; }
            for (int i = 0; i < n; i++) { var node = doc["nodes"][(int)joints[i]]; s.Names[i] = (string)node["name"]; if (node["children"] != null) foreach (int c in node["children"]) s.Parents[at[c]] = i; }
            var bind = new Matrix4x4[n]; for (int i = 0; i < n; i++) { var t = doc["nodes"][(int)joints[i]]["translation"]; s.Rest[i] = new Vector3((float)t[0], (float)t[1], -(float)t[2]) + (s.Parents[i] < 0 ? Vector3.zero : s.Rest[s.Parents[i]]); bind[i] = Matrix4x4.Translate(-s.Rest[i]); }
            var mesh = new Mesh { name = "Fox" }; src.FillMesh(mesh, 0, false); var attr = doc["meshes"][0]["primitives"][0]["attributes"]; mesh.tangents = src.Directions((int)attr["TANGENT"]); mesh.boneWeights = src.SkinWeights(attr); mesh.bindposes = bind; mesh.UploadMeshData(true); s.Mesh = mesh;
            var sheet = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "Fox coat", filterMode = FilterMode.Trilinear, anisoLevel = 4 }; if (!HallPictures.Load(sheet, src.ImageBytes(doc["images"][0]), true)) throw new InvalidDataException("the fox's coat"); s.Sheet = sheet;
            var hair = new Texture2D(2, 2, TextureFormat.RGBA32, true, true) { name = "Fox hair", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Repeat }; using (var stream = Packed.Open("Fox.strands.png")) { var b = new byte[stream.Length]; int k = 0; while (k < b.Length) { int g = stream.Read(b, k, b.Length - k); if (g <= 0) break; k += g; } if (!HallPictures.Load(hair, b, true)) throw new InvalidDataException("the fox's hair"); } s.Hair = hair;
            var e = doc["extras"]; s.Fur = (float)e["fur"]; Vector3 V(JToken t) => new Vector3((float)t[0], (float)t[1], (float)t[2]); s.EyeSide = V(e["eye_side"]); s.EyeAxis = V(e["eye_axis"]); s.EyeSheet = new Vector4((float)e["eye_sheet"][0], 1 - (float)e["eye_sheet"][1], (float)e["eye_sheet"][2], 0);
            owned.Add(mesh); owned.Add(sheet); owned.Add(hair); return stock = s;
        }

        internal FoxCoat(Transform parent, List<Object> owned)
        {
            var s = Load(owned); Body = new FoxBody(s.Names, s.Parents, s.Rest) { EyeSide = s.EyeSide, EyeAxis = s.EyeAxis };
            Root = new GameObject("Fox").transform; Root.SetParent(parent, false); bones = new Transform[s.Names.Length];
            for (int i = 0; i < bones.Length; i++) { bones[i] = new GameObject(s.Names[i]).transform; bones[i].SetParent(s.Parents[i] < 0 ? Root : bones[s.Parents[i]], false); bones[i].localPosition = Body.Off[i]; }
            Shader fur = FoxShaders.Find("FoxFur"), skin = FoxShaders.Find("FoxSkin"), eye = FoxShaders.Find("FoxEye"); furry = fur; var lit = WardrobeModels.LitShader(); float night = NightLevels.Glow * 1.8f;   // as bright by herself as the figure by the sleigh was
            Material Make(string name, Shader own, Action<Material> set) { var m = new Material(own ? own : lit) { name = name }; owned.Add(m); foreach (var key in new[] { "_MainTex", "_BaseMap" }) if (m.HasProperty(key)) m.SetTexture(key, s.Sheet); if (m.HasProperty("_Glow")) m.SetFloat("_Glow", night); set(m); return m; }
            void Plain(Material m, float smooth, float metal) { foreach (var key in new[] { "_Smooth", "_Smoothness", "_Glossiness" }) if (m.HasProperty(key)) m.SetFloat(key, smooth); foreach (var key in new[] { "_Metal", "_Metallic" }) if (m.HasProperty(key)) m.SetFloat(key, metal); if (!own(m) && m.HasProperty("_EmissionColor")) { m.SetTexture("_EmissionMap", s.Sheet); m.SetColor("_EmissionColor", Color.white * night); m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; } }
            bool own(Material m) => m.HasProperty("_Glow");
            var bare = Make("Fox bare", skin, m => Plain(m, .42f, 0)); var gold = Make("Fox bell", skin, m => { Plain(m, .78f, skin ? .85f : .3f); if (m.HasProperty("_Sheen")) m.SetColor("_Sheen", new Color(1.1f, .95f, .7f)); }); var eyes = Make("Fox eyes", eye, m => { if (m.HasProperty("_Eye")) m.SetVector("_Eye", s.EyeSheet); else Plain(m, .9f, 0); });
            var under = Make("Fox skin", skin, m => { Plain(m, .46f, 0); if (furry) m.SetFloat("_Under", 1); });
            sets = new Material[Counts.Length][];
            for (int k = 0; k < Counts.Length; k++)
            {
                int n = furry ? Counts[k] : 0; var set = new Material[4 + n]; set[0] = bare; set[1] = gold; set[2] = eyes; set[3] = under;
                for (int i = 0; i < n; i++) { float h = (i + 1f) / n; set[4 + i] = Make("Fox fur " + k + "." + i, fur, m => { m.SetTexture("_Strand", s.Hair); m.SetFloat("_Layer", h * .985f); m.SetFloat("_Fur", s.Fur); m.SetFloat("_Density", 9.4f); m.SetColor("_Color", new Color(1.22f, 1.18f, 1.12f)); m.renderQueue = 2470 + i; }); }
                sets[k] = set;
            }
            Skin = Root.gameObject.AddComponent<SkinnedMeshRenderer>(); Skin.sharedMesh = s.Mesh; Skin.bones = bones; Skin.rootBone = bones[0]; Skin.quality = SkinQuality.Bone4; Skin.updateWhenOffscreen = false; Skin.localBounds = new Bounds(new Vector3(0, .05f, .05f), new Vector3(1.8f, 1.6f, 2.2f)); Skin.shadowCastingMode = ShadowCastingMode.On; Fur(0);
        }
        /// 0 the finest, 4 none.
        internal void Fur(int step) { step = Mathf.Clamp(step, 0, Counts.Length - 1); if (shown == step) return; shown = step; Skin.sharedMaterials = sets[step]; }
        internal static int StepFor(float metres) => metres < 2.6f ? 0 : metres < 5.5f ? 1 : metres < 11 ? 2 : metres < 24 ? 3 : 4;

        /// Puts the skeleton where the body has worked it out. (Its axes are Root's parent's.)
        internal void Show(Vector3 at, float yaw)
        {
            var turn = Quaternion.Euler(0, yaw, 0); Root.localPosition = at; Root.localRotation = turn; var back = Quaternion.Inverse(turn);
            for (int i = 0; i < bones.Length; i++)
            {
                int p = Body.Parent[i]; if (p < 0) { bones[i].localPosition = back * (Body.P[i] - at); bones[i].localRotation = back * Body.G[i]; continue; }
                var g = Quaternion.Inverse(Body.G[p]); bones[i].localRotation = g * Body.G[i]; bones[i].localPosition = g * (Body.P[i] - Body.P[p]);
            }
        }
        internal Transform Bone(string name) => bones[Body.Bone(name)];

        /// Snow 0..1 on her back, hair on end 0..1, how far the pupils are open, the shine out of them.
        internal void Dress(float snow, float puff, float pupil, float shine, float room, float dt)
        {
            // The coat lags behind her and lies down in the wind of her own running.
            var now = Root.position; if (dt > 0) { var v = Vector3.ClampMagnitude((now - was) / dt, 7); air = Vector3.Lerp(air, -v * .115f, 1 - Mathf.Exp(-7 * dt)); } was = now; gust = .10f + .06f * Mathf.Sin(room * .43f) + .04f * Mathf.Sin(room * 1.1f);
            Skin.GetPropertyBlock(block); block.SetFloat("_Snow", snow); block.SetFloat("_Puff", puff); block.SetFloat("_Pupil", pupil); block.SetFloat("_Shine", shine); block.SetFloat("_T", room); block.SetVector("_Wind", air + new Vector3(gust, 0, gust * .4f)); Skin.SetPropertyBlock(block);
        }
    }

    /// The same fox beside the train: something else says where she is, she only runs there.
    internal sealed class FoxRunner
    {
        readonly FoxCoat coat; readonly FoxRig rig; readonly Transform belt; readonly Vector2[] line = { Vector2.zero, new Vector2(0, 400) }; FoxPlan plan; float speed; long serial;
        internal FoxRunner(Transform parent, List<Object> owned) { belt = new GameObject("Fox beside the train").transform; belt.SetParent(parent, false); coat = new FoxCoat(belt, owned); rig = new FoxRig(coat.Body); rig.Playful = .7f; }
        /// How far she has run, how fast, and whether she looks across at the coach (0..1), which is on that side.
        internal void Step(float distance, float pace, float watch, float side, float room, float dt, float far)
        {
            pace = Mathf.Clamp(pace, 1.2f, 7); if (plan == null || Mathf.Abs(pace - speed) > .5f) { speed = pace; float phase = plan?.Way.Phase(distance / Mathf.Max(.1f, plan.Way.SpeedAt(1))) % 1 ?? 0; var gait = pace > 3 ? FoxGait.Run : FoxGait.Trot; float stride = gait.StrideAt(pace); plan = new FoxPlan { Id = ++serial, Act = gait.Name, Way = new FoxWay(line, gait, pace, pace, pace, phase - distance / stride) }; }
            rig.Step(plan, distance / speed, room, dt, watch > .3f ? new Vector3(side * 4.5f, 1.7f, distance + 1.5f) : (Vector3?)null); belt.localPosition = new Vector3(0, 0, -rig.Place.z); coat.Show(rig.Place, rig.Yaw); coat.Fur(FoxCoat.StepFor(far)); coat.Dress(.25f, 0, .5f, 1.4f, room, dt);
        }
        internal void Reset() { plan = null; rig.Reset(); }
    }

    internal static class FoxShaders
    {
        static bool read; static readonly Dictionary<string, Shader> found = new Dictionary<string, Shader>();
        internal static Shader Find(string name)
        {
            if (!read) { read = true; Read(); }
            return found.TryGetValue(name, out var s) && s && s.isSupported ? s : null;
        }
        static void Read()
        {
#if FOX_STUDIO
            foreach (var n in new[] { "FoxFur", "FoxSkin", "FoxEye" }) found[n] = Shader.Find("StarlightCabaret/" + n);
#else
            if (Application.platform != RuntimePlatform.WindowsPlayer || SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11) return; AssetBundle bundle = null;
            try
            {
                using var stream = typeof(FoxShaders).Assembly.GetManifestResourceStream("CabaretShaders.fox"); if (stream == null) return; using var copy = new MemoryStream(); stream.CopyTo(copy); bundle = AssetBundle.LoadFromMemory(copy.ToArray()); if (!bundle) return;
                foreach (var s in bundle.LoadAllAssets<Shader>()) if (s) found[s.name.Substring(s.name.LastIndexOf('/') + 1)] = s;
            }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Fox shaders: " + e.Message); }
            finally { if (bundle) bundle.Unload(false); }
#endif
        }
    }
}
