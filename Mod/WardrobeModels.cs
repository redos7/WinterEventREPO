using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    internal sealed class WardrobeModels : IDisposable
    {
        readonly Costume[] cache = new Costume[ChristmasWardrobe.Options.Count];

        sealed class Costume : IDisposable
        {
            internal readonly List<Object> Assets = new List<Object>();
            internal readonly List<(string Socket, Mesh Mesh)> Pieces = new List<(string, Mesh)>();
            internal Material Finish;
            public void Dispose()
            {
                foreach (var asset in Assets)
                    if (asset) Object.Destroy(asset);
                Assets.Clear();
            }
        }

        internal static Shader LitShader()
        {
            var shader = Shader.Find(GraphicsSettings.currentRenderPipeline ? "Universal Render Pipeline/Lit" : "Standard");
            if (shader && shader.isSupported) return shader;
            shader = Resources.FindObjectsOfTypeAll<Material>()
                .FirstOrDefault(m => m && m.shader && m.shader.isSupported && m.renderQueue < 2501 &&
                                (m.HasProperty("_MainTex") || m.HasProperty("_BaseMap")) &&
                                m.HasProperty("_MetallicGlossMap"))?.shader;
            if (!shader)
            {
                shader = Shader.Find("Legacy Shaders/Diffuse");
                if (!shader || !shader.isSupported) throw new InvalidDataException("No supported wardrobe surface shader");
            }
            return shader;
        }

        static Texture2D Palette(Costume outfit, StaticGltf model, JToken textureInfo, bool metalRoughness = false)
        {
            var doc = model.Document;
            var texture = doc["textures"][(int)textureInfo["index"]];
            var image = doc["images"][(int)texture["source"]];
            var map = new Texture2D(2, 2, TextureFormat.RGBA32, false, metalRoughness);
            outfit.Assets.Add(map);
            if (!ImageConversion.LoadImage(map, model.ImageBytes(image), false))
                throw new InvalidDataException("Unreadable wardrobe palette");
            if (metalRoughness)
            {
                var pixels = map.GetPixels32();
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = new Color32(pixels[i].b, 0, 0, (byte)(255 - pixels[i].g));
                // RGB PNGs load as RGB24. Allocate RGBA storage for the smoothness channel.
                map.Reinitialize(map.width, map.height, TextureFormat.RGBA32, false);
                map.SetPixels32(pixels);
            }
            map.name = (string)image["name"];
            map.filterMode = FilterMode.Point;
            map.wrapMode = TextureWrapMode.Clamp;
            map.Apply(false, true);
            return map;
        }

        static Costume Load(string name)
        {
            var outfit = new Costume();
            try
            {
                var source = new StaticGltf("Wardrobe." + name + ".glb");
                var doc = source.Document;
                var mat = new Material(LitShader()) { name = name + " • finishes", enableInstancing = true };
                outfit.Finish = mat;
                outfit.Assets.Add(mat);
                var definition = doc["materials"][0];
                var pbr = definition["pbrMetallicRoughness"];
                var baseMap = Palette(outfit, source, pbr["baseColorTexture"]);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", baseMap);
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", baseMap);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                if (mat.HasProperty("_Cull")) mat.SetInt("_Cull", (int)CullMode.Off);
                if (mat.HasProperty("_MetallicGlossMap"))
                {
                    mat.SetTexture("_MetallicGlossMap", Palette(outfit, source, pbr["metallicRoughnessTexture"], true));
                    mat.EnableKeyword("_METALLICGLOSSMAP");
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    if (mat.HasProperty("_GlossMapScale")) mat.SetFloat("_GlossMapScale", 1);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 1);
                }
                if (definition["emissiveTexture"] != null && mat.HasProperty("_EmissionMap"))
                {
                    mat.SetTexture("_EmissionMap", Palette(outfit, source, definition["emissiveTexture"]));
                    mat.SetColor("_EmissionColor", Color.white);
                    mat.EnableKeyword("_EMISSION");
                }
                foreach (var node in doc["nodes"])
                {
                    var mesh = new Mesh();
                    outfit.Assets.Add(mesh);
                    source.FillMesh(mesh, (int)node["mesh"], true);
                    mesh.UploadMeshData(true);
                    outfit.Pieces.Add(((string)node["extras"]["cosmeticParent"], mesh));
                }
                return outfit;
            }
            catch { outfit.Dispose(); throw; }
        }

        internal GameObject[] Attach(int preset, PlayerCosmetics target)
        {
            var roots=Attach(preset,socket=>target.cosmeticParents.FirstOrDefault(p=>p.parent&&p.parent.name==socket)?.parent);
            var rig=target.playerAvatarVisuals;
            if(rig&&rig.playerAvatar&&rig.playerAvatar==PlayerAvatar.instance)rig.ApplyLocalVisibilityBody();
            return roots;
        }
        internal GameObject[] Attach(int preset, Transform rig) => Attach(preset,socket=>rig.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name==socket));
        GameObject[] Attach(int preset, Func<string,Transform> mountFor)
        {
            int index = preset - 1;
            var outfit = cache[index] ??= Load(ChristmasWardrobe.Options[index].Model);
            var roots=new List<GameObject>(outfit.Pieces.Count);
            try
            {
                foreach(var piece in outfit.Pieces)
                {
                    var mount=mountFor(piece.Socket);
                    if(!mount)throw new InvalidDataException("Missing player costume attachment "+piece.Socket);
                    var go=new GameObject("Christmas wardrobe • "+piece.Mesh.name);roots.Add(go);
                    go.transform.SetParent(mount,false);go.layer=LayerMask.NameToLayer("PlayerVisuals");
                    go.AddComponent<MeshFilter>().sharedMesh=piece.Mesh;go.AddComponent<MeshRenderer>().sharedMaterial=outfit.Finish;
                }
                return roots.ToArray();
            }
            catch{foreach(var root in roots)Object.Destroy(root);throw;}
        }

        public void Dispose()
        {
            foreach (var outfit in cache) outfit?.Dispose();
            Array.Clear(cache, 0, cache.Length);
        }
    }
}
