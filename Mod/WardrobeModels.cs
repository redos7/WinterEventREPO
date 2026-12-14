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
        readonly WardrobeParticles particles = new();

        sealed class Piece
        {
            internal string Socket;
            internal Mesh Mesh;
            internal Material[] Finishes;
            internal WardrobeMotion.Kind Motion;
            internal Vector3 Pivot, Axis;
            internal int CandleIndex;
        }

        sealed class Costume : IDisposable
        {
            internal readonly List<Object> Assets = new List<Object>();
            internal readonly List<Piece> Pieces = new();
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
                // The wardrobe GLBs share one paint and roughness palette. Sheer
                // primitives use the same lighting response with premultiplied alpha.
                var finishes = new List<Material> { mat };
                foreach (var surface in doc["materials"].Skip(1))
                {
                    if ((string)surface["alphaMode"] != "BLEND")
                        throw new InvalidDataException("Unknown wardrobe finish " + surface["name"]);
                    var sheer = new Material(mat) { name = (string)surface["name"] };
                    outfit.Assets.Add(sheer);
                    var opacity = (float)surface["pbrMetallicRoughness"]["baseColorFactor"][3];
                    var tint = new Color(1f, 1f, 1f, opacity);
                    if (sheer.HasProperty("_Color")) sheer.SetColor("_Color", tint);
                    if (sheer.HasProperty("_BaseColor")) sheer.SetColor("_BaseColor", tint);
                    if (sheer.HasProperty("_Mode")) sheer.SetFloat("_Mode", 3f);
                    if (sheer.HasProperty("_Surface")) sheer.SetFloat("_Surface", 1f);
                    if (sheer.HasProperty("_Blend")) sheer.SetFloat("_Blend", 1f);
                    sheer.SetOverrideTag("RenderType", "Transparent");
                    sheer.SetInt("_SrcBlend", (int)BlendMode.One);
                    sheer.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                    sheer.SetInt("_ZWrite", 0);
                    sheer.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    sheer.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                    sheer.renderQueue = (int)RenderQueue.Transparent;
                    finishes.Add(sheer);
                }
                Material candleFinish = null;
                foreach (var node in doc["nodes"])
                {
                    var mesh = new Mesh();
                    outfit.Assets.Add(mesh);
                    int meshIndex = (int)node["mesh"];
                    source.FillMesh(mesh, meshIndex, true);
                    var extras = node["extras"];
                    var motion = (string)extras["motion"];
                    var piece = new Piece
                    {
                        Socket = (string)extras["cosmeticParent"],
                        Mesh = mesh,
                        Finishes = doc["meshes"][meshIndex]["primitives"]
                            .Select(primitive => finishes[(int)primitive["material"]]).ToArray(),
                        Motion = motion == null ? WardrobeMotion.Kind.None :
                            (WardrobeMotion.Kind)Enum.Parse(typeof(WardrobeMotion.Kind), motion, true),
                        Pivot = SocketVector(extras["pivot"]),
                        Axis = SocketVector(extras["axis"]),
                        CandleIndex = (int?)extras["candleIndex"] ?? 0
                    };
                    if (piece.Motion == WardrobeMotion.Kind.Candle)
                    {
                        candleFinish ??= FlameSurface.CreateMaterial(true, outfit.Assets);
                        if (candleFinish)
                        {
                            WardrobeCandles.Shape(mesh, piece.CandleIndex);
                            piece.Finishes[0] = candleFinish;
                        }
                    }
                    mesh.UploadMeshData(true);
                    outfit.Pieces.Add(piece);
                }
                return outfit;
            }
            catch { outfit.Dispose(); throw; }
        }

        // The model's node translations assemble its standalone preview. Wearable
        // pivots use the same socket-local coordinates and X reflection as FillMesh.
        static Vector3 SocketVector(JToken value) => value == null ? Vector3.zero :
            new Vector3(-(float)value[0], (float)value[1], (float)value[2]);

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
            string model = ChristmasWardrobe.Options[index].Model;
            var outfit = cache[index] ??= Load(model);
            var roots = new List<GameObject>();
            try
            {
                foreach (var socket in outfit.Pieces.GroupBy(p => p.Socket))
                {
                    var mount = mountFor(socket.Key);
                    if (!mount) throw new InvalidDataException("Missing player costume attachment " + socket.Key);
                    var fixedPiece = socket.Single(p => p.Motion == WardrobeMotion.Kind.None);
                    var root = new GameObject("Christmas wardrobe • " + fixedPiece.Mesh.name);
                    roots.Add(root);
                    root.transform.SetParent(mount, false);
                    root.layer = LayerMask.NameToLayer("PlayerVisuals");
                    AddRenderer(root, fixedPiece.Mesh, fixedPiece.Finishes);
                    foreach (var piece in socket)
                    {
                        if (piece == fixedPiece) continue;
                        var detail = new GameObject(piece.Mesh.name);
                        detail.transform.SetParent(root.transform, false);
                        detail.transform.localPosition = piece.Pivot;
                        detail.layer = root.layer;
                        AddRenderer(detail, piece.Mesh, piece.Finishes);
                        detail.AddComponent<WardrobeMotion>().Configure(piece.Motion, piece.Axis, piece.CandleIndex);
                    }
                    particles.Attach(model, socket.Key, root);
                }
                return roots.ToArray();
            }
            catch
            {
                foreach (var root in roots) { root.SetActive(false); Object.Destroy(root); }
                throw;
            }
        }

        static void AddRenderer(GameObject target, Mesh mesh, Material[] materials)
        {
            target.AddComponent<MeshFilter>().sharedMesh = mesh;
            target.AddComponent<MeshRenderer>().sharedMaterials = materials;
        }

        public void Dispose()
        {
            particles.Dispose();
            foreach (var outfit in cache) outfit?.Dispose();
            Array.Clear(cache, 0, cache.Length);
        }
    }
}
