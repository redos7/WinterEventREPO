using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The Frost Line's generated models (2.25 route pass 2): Meshy text-to-3D models decimated and baked into one atlas by
    // Authoring/route225/build_models.py (Grounds/RouteModels.glb, its record RouteModels.json): the engine, a log house, the
    // chapel, a bell board, the mail bag, a villager. Read once; every copy shares the meshes and the one material.
    internal sealed class RouteModels
    {
        readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        internal readonly Material Material;
        internal readonly List<UnityEngine.Object> Owned = new List<UnityEngine.Object>();
        internal int Triangles { get; private set; }
        /// The top of the engine's chimney in the model's own measure (the highest point of its front third), read before upload.
        internal Vector3 Chimney { get; private set; } = new Vector3(0, 2.7f, 1.9f);
        /// The share of the atlas painted as a lit lamp or window (it glows), and how the glow is weighed.
        internal float LitShare { get; private set; }
        const float GlowBase = .14f, GlowGain = 1.15f;

        internal RouteModels()
        {
            var source = new StaticGltf("Grounds.RouteModels.glb"); var doc = source.Document;
            var mat = doc["materials"][0]; var pbr = mat["pbrMetallicRoughness"];
            var image = doc["images"][(int)doc["textures"][(int)pbr["baseColorTexture"]["index"]]["source"]];
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "Route models atlas", filterMode = FilterMode.Trilinear, anisoLevel = 2, wrapMode = TextureWrapMode.Clamp };
            if (!ImageConversion.LoadImage(tex, source.ImageBytes(image), false)) throw new InvalidDataException("Invalid route models atlas");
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
            Owned.Add(tex);
            var glow = new Texture2D(gw, gh, TextureFormat.RGBA32, true) { name = "Route models glow", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
            glow.SetPixels32(glowPx); glow.Apply(true, false); glow.Compress(true); glow.Apply(false, true); Owned.Add(glow);
            LitShare = lit / (float)glowPx.Length;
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
            foreach (var name in new[] { "route_loco", "route_house", "route_chapel", "route_bell_board", "route_mail_bag", "route_villager", "route_fox", "route_sleigh" })
            {
                var node = KitNodes.Node(source, name); if (node?["mesh"] == null) continue;
                var mesh = new Mesh { name = name }; source.FillMesh(mesh, (int)node["mesh"], false);
                if (name == "route_loco")
                {
                    float best = -1; foreach (var v in mesh.vertices) if (v.z > .8f && Mathf.Abs(v.x) < .3f && v.y > best) { best = v.y; Chimney = v; }
                }
                Triangles += (int)(mesh.GetIndexCount(0) / 3); mesh.UploadMeshData(true);
                meshes[name] = mesh; Owned.Add(mesh);
            }
        }
        internal bool Has(string name) => meshes.ContainsKey(name);
        internal Bounds BoundsOf(string name) => meshes.TryGetValue(name, out var m) ? m.bounds : new Bounds();
        /// A copy of the named model under `parent` (null if the file lacks it).
        internal GameObject Place(string name, Transform parent, Vector3 at, Quaternion turn, Vector3 scale, bool shadows = false)
        {
            if (!meshes.TryGetValue(name, out var mesh)) return null;
            var go = new GameObject("Route model " + name); go.transform.SetParent(parent, false);
            go.transform.localPosition = at; go.transform.localRotation = turn; go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = Material;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off; r.receiveShadows = true;
            return go;
        }
    }
}
