using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The Frost Line's generated models (2.25 route pass 2): Meshy text-to-3D models decimated and baked into one atlas by
    // Authoring/route225/build_models.py (Grounds/RouteModels.glb, its record RouteModels.json): a log house, the
    // chapel, a bell board, the mail bag, a villager. Read once; every copy shares the meshes and the one material.
    internal sealed class RouteModels
    {
        readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        internal readonly Material Material;
        internal readonly List<UnityEngine.Object> Owned = new List<UnityEngine.Object>();
        internal int Triangles { get; private set; }
        /// The share of the atlas painted as a lit lamp or window (it glows), and how the glow is weighed.
        internal float LitShare { get; private set; }
        const float GlowBase = .14f, GlowGain = 1.15f;

        sealed class Sheets { internal WorkerTexture.Prepared Colour, Glow; internal float Lit; }
        internal static unsafe object Atlas()
        {
            if (!StaticGltf.AwaitAhead("Grounds.RouteModels.glb", out var parsed)) return null;
            var (doc, buffer) = parsed;
            var image = doc["images"][(int)doc["textures"][(int)doc["materials"][0]["pbrMetallicRoughness"]["baseColorTexture"]["index"]]["source"]];
            using var decoded = WorkerImage.Decode(StaticGltf.ImageBytes(doc, buffer, image)); if (decoded == null) return null;
            int w = decoded.Width, h = decoded.Height, n = decoded.Alpha ? 4 : 3, gw = Mathf.Max(1, w / 2), gh = Mathf.Max(1, h / 2), lit = 0; byte* px = decoded.Data;
            var lut = new byte[256]; for (int i = 0; i < 256; i++) lut[i] = (byte)Mathf.RoundToInt(Mathf.Clamp01(1.12f * Mathf.Pow(i / 255f, .8f)) * 255);
            using var glow = new NativeBuffer((long)gw * gh * 4); byte* g = (byte*)glow.Ptr;
            for (int y = 0; y < gh; y++) for (int x = 0; x < gw; x++, g += 4)
                {
                    byte* c = px + ((long)Mathf.Min(h - 1, y * 2) * w + Mathf.Min(w - 1, x * 2)) * n; bool warm = c[0] > 225 && c[1] > 160 && c[2] < 125 && c[0] >= c[1]; if (warm) lit++;
                    for (int k = 0; k < 3; k++) g[k] = warm ? c[k] : (byte)(c[k] * GlowBase);
                    g[3] = 255;
                }
            for (long i = 0, all = (long)w * h; i < all; i++) for (int k = 0; k < 3; k++) px[i * n + k] = lut[px[i * n + k]];
            var made = new Sheets { Lit = lit / (float)(gw * gh), Colour = new WorkerTexture.Prepared { Width = w, Height = h, Format = decoded.Alpha ? TextureFormat.DXT5 : TextureFormat.DXT1 }, Glow = new WorkerTexture.Prepared { Width = gw, Height = gh, Format = TextureFormat.DXT5 } };
            made.Colour.Data = WorkerDxt.Encode(px, w, h, n, decoded.Alpha, true, out made.Colour.Levels);
            made.Glow.Data = WorkerDxt.Encode((byte*)glow.Ptr, gw, gh, 4, true, true, out made.Glow.Levels);
            return made;
        }
        internal RouteModels()
        {
            var source = new StaticGltf("Grounds.RouteModels.glb"); var doc = source.Document;
            var mat = doc["materials"][0]; var pbr = mat["pbrMetallicRoughness"];
            var image = doc["images"][(int)doc["textures"][(int)pbr["baseColorTexture"]["index"]]["source"]];
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "Route models atlas", filterMode = FilterMode.Trilinear, anisoLevel = 2, wrapMode = TextureWrapMode.Clamp };
            // (2.34.40) both sheets decoded, lifted and compressed on a worker from the click (Atlas); here as before without that
            var ready = HallPixels.Take<Sheets>("route", () => null); Texture2D glow;
            if (ready != null)
            {
                WorkerTexture.Fill(tex, ready.Colour);
                glow = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "Route models glow", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
                WorkerTexture.Fill(glow, ready.Glow); LitShare = ready.Lit;
            }
            else
            {
                if (!HallPictures.Load(tex, source.ImageBytes(image), false)) throw new InvalidDataException("Invalid route models atlas");
                // Under the estate's night the generated textures read dark (linear albedo median: engine 0.029, houses 0.020,
                // chapel 0.027, villagers 0.044; the estate's own painted materials sit near 0.1-0.3): their darks are lifted
                // (sRGB s -> 1.12 s^0.8, about x2.4 at the median), and what is painted as a lit lamp, window or fire (warm and
                // bright) glows; the rest gives back a little of its own colour, as if lit by the lamps around it.
                var lut = new byte[256]; for (int i = 0; i < 256; i++) lut[i] = (byte)Mathf.RoundToInt(Mathf.Clamp01(1.12f * Mathf.Pow(i / 255f, .8f)) * 255);
                var px = tex.GetPixels32(); int w = tex.width, h = tex.height, gw = Mathf.Max(1, w / 2), gh = Mathf.Max(1, h / 2); var glowPx = new Color32[gw * gh]; int lit = 0;
                for (int y = 0; y < gh; y++) for (int x = 0; x < gw; x++)
                    {
                        var c = px[Mathf.Min(h - 1, y * 2) * w + Mathf.Min(w - 1, x * 2)]; bool warm = c.r > 225 && c.g > 160 && c.b < 125 && c.r >= c.g; if (warm) lit++;
                        glowPx[y * gw + x] = warm ? c : new Color32((byte)(c.r * GlowBase), (byte)(c.g * GlowBase), (byte)(c.b * GlowBase), 255);
                    }
                for (int k = 0; k < px.Length; k++) { var c = px[k]; px[k] = new Color32(lut[c.r], lut[c.g], lut[c.b], c.a); }
                tex.SetPixels32(px); tex.Apply(true, false);
                // Block-compressed and given up by the CPU (2048² RGBA with its mips is ~21 MB of video memory; DXT1 about 2.7 MB).
                tex.Compress(true); tex.Apply(false, true);
                glow = new Texture2D(gw, gh, TextureFormat.RGBA32, true) { name = "Route models glow", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
                glow.SetPixels32(glowPx); glow.Apply(true, false); glow.Compress(true); glow.Apply(false, true);
                LitShare = lit / (float)glowPx.Length;
            }
            Owned.Add(tex); Owned.Add(glow);
            Material = new Material(WardrobeModels.LitShader()) { name = "Route models" }; Owned.Add(Material);
            if (Material.HasProperty("_MainTex")) Material.SetTexture("_MainTex", tex);
            if (Material.HasProperty("_BaseMap")) Material.SetTexture("_BaseMap", tex);
            if (Material.HasProperty("_Color")) Material.SetColor("_Color", Color.white);
            if (Material.HasProperty("_BaseColor")) Material.SetColor("_BaseColor", Color.white);
            if (Material.HasProperty("_Metallic")) Material.SetFloat("_Metallic", .05f);
            if (Material.HasProperty("_Glossiness")) Material.SetFloat("_Glossiness", .25f);
            if (Material.HasProperty("_Smoothness")) Material.SetFloat("_Smoothness", .25f);
            if (Material.HasProperty("_EmissionMap"))
            {
                Material.SetTexture("_EmissionMap", glow); Material.SetColor("_EmissionColor", new Color(1f, .86f, .64f) * GlowGain);
                Material.EnableKeyword("_EMISSION"); Material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            // Repaired bodies still share the original atlas. Keep the bone data
            // on the shared mesh so each instance needs only its own transforms.
            var figures = new StaticGltf("Grounds.RouteFigures.glb");
            foreach (var name in new[] { "route_house", "route_chapel", "route_bell_board", "route_mail_bag", "route_villager" })
            {
                bool figure = name == "route_villager";
                var model = figure ? figures : source;
                var node = KitNodes.Node(model, name); if (node?["mesh"] == null) continue;
                var mesh = new Mesh { name = name }; model.FillMesh(mesh, (int)node["mesh"], false);
                if (figure) BindSkin(mesh);
                Triangles += (int)(mesh.GetIndexCount(0) / 3); mesh.UploadMeshData(true);
                meshes[name] = mesh; Owned.Add(mesh);
            }
        }
        static readonly Vector3[] PersonPivots = { Vector3.zero, new Vector3(0, 1.424f, -.025f),
            new Vector3(-.061f,.42f,-.047f), new Vector3(.061f,.42f,-.047f) };

        static void BindSkin(Mesh mesh)
        {
            var pivots = PersonPivots;
            mesh.bindposes = Array.ConvertAll(pivots, at => Matrix4x4.Translate(-at));
            var vertices = mesh.vertices;
            var weights = new BoneWeight[vertices.Length];
            for (int i=0; i<vertices.Length; i++)
            {
                var p = vertices[i];
                bool leg = p.y < .42f;
                float w = leg ? Mathf.InverseLerp(.42f,.309f,p.y) : Mathf.InverseLerp(1.41f,1.49f,p.y);
                int joint = leg ? (p.x<0 ? 2 : 3) : 1;
                weights[i] = new BoneWeight { boneIndex0=w>.5f?joint:0, weight0=Mathf.Max(w,1-w),
                    boneIndex1=w>.5f?0:joint, weight1=Mathf.Min(w,1-w) };
            }
            mesh.boneWeights = weights;
        }

        internal bool Has(string name) => meshes.ContainsKey(name);
        internal Bounds BoundsOf(string name) => meshes.TryGetValue(name, out var m) ? m.bounds : new Bounds();
        /// A copy of the named model under `parent` (null if the file lacks it).
        internal GameObject Place(string name, Transform parent, Vector3 at, Quaternion turn, Vector3 scale, bool shadows = false)
        {
            if (!meshes.TryGetValue(name, out var mesh)) return null;
            var go = new GameObject("Route model " + name); go.transform.SetParent(parent, false);
            go.transform.localPosition = at; go.transform.localRotation = turn; go.transform.localScale = scale;
            Renderer r;
            if (name == "route_villager")
            {
                var pivots = PersonPivots;
                var bones = new Transform[pivots.Length];
                bones[0] = go.transform;
                for (int i=1; i<pivots.Length; i++)
                {
                    bones[i] = new GameObject(i==1?"Neck":i==2?"Left boot":"Right boot").transform;
                    bones[i].SetParent(go.transform,false);
                    bones[i].localPosition = pivots[i];
                }
                var skin = go.AddComponent<SkinnedMeshRenderer>();
                skin.rootBone = go.transform;
                skin.bones = bones;
                skin.sharedMesh = mesh;
                skin.quality = SkinQuality.Bone2;
                var box = mesh.bounds;
                box.Expand(.46f);
                skin.localBounds = box;
                r = skin;
            }
            else
            {
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                r = go.AddComponent<MeshRenderer>();
            }
            r.sharedMaterial = Material;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off; r.receiveShadows = true;
            return go;
        }
    }
}
