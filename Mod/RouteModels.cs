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

        internal RouteModels()
        {
            var source = new StaticGltf("Grounds.RouteModels.glb"); var doc = source.Document;
            var mat = doc["materials"][0]; var pbr = mat["pbrMetallicRoughness"];
            var image = doc["images"][(int)doc["textures"][(int)pbr["baseColorTexture"]["index"]]["source"]];
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "Route models atlas", filterMode = FilterMode.Trilinear, anisoLevel = 2, wrapMode = TextureWrapMode.Clamp };
            if (!ImageConversion.LoadImage(tex, source.ImageBytes(image), true)) throw new InvalidDataException("Invalid route models atlas");
            Owned.Add(tex);
            Material = new Material(WardrobeModels.LitShader()) { name = "Route models" }; Owned.Add(Material);
            if (Material.HasProperty("_MainTex")) Material.SetTexture("_MainTex", tex);
            if (Material.HasProperty("_BaseMap")) Material.SetTexture("_BaseMap", tex);
            if (Material.HasProperty("_Color")) Material.SetColor("_Color", Color.white);
            if (Material.HasProperty("_BaseColor")) Material.SetColor("_BaseColor", Color.white);
            if (Material.HasProperty("_Metallic")) Material.SetFloat("_Metallic", .05f);
            if (Material.HasProperty("_Glossiness")) Material.SetFloat("_Glossiness", .25f);
            if (Material.HasProperty("_Smoothness")) Material.SetFloat("_Smoothness", .25f);
            foreach (var name in new[] { "route_loco", "route_house", "route_chapel", "route_bell_board", "route_mail_bag", "route_villager" })
            {
                var mesh = KitNodes.Mesh(source, name); if (!mesh) continue;
                meshes[name] = mesh; Owned.Add(mesh); Triangles += mesh.triangles.Length / 3;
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
