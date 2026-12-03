using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    // The kitbashed models of 2.17 (Authoring/kit217/build.py): mesh 0 is the still body, which the older loaders
    // read as before; what moves is a mesh of its own about its pivot, and named nodes carry their points of
    // interest in their extras, already in Unity's measure ("at", "pivot", "normal", "size").
    internal static class KitNodes
    {
        internal static JObject Node(StaticGltf source, string name) => source.Document["nodes"]?.OfType<JObject>().FirstOrDefault(n => (string)n["name"] == name);
        static Vector3 V(JToken t) => new Vector3((float)t[0], (float)t[1], (float)t[2]);
        internal static JToken Extra(StaticGltf source, string name, string key) => Node(source, name)?["extras"]?[key];
        internal static Vector3? At(StaticGltf source, string name)
        {
            var extras = Node(source, name)?["extras"]; var at = extras?["pivot"] ?? extras?["at"];
            return at is JArray a && a.Count == 3 ? V(a) : (Vector3?)null;
        }
        internal static Vector3? Normal(StaticGltf source, string name) => Extra(source, name, "normal") is JArray a && a.Count == 3 ? V(a) : (Vector3?)null;
        internal static Vector2 Size(StaticGltf source, string name, Vector2 otherwise) => Extra(source, name, "size") is JArray a && a.Count == 2 ? new Vector2((float)a[0], (float)a[1]) : otherwise;
        /// A moving part's mesh, about its own pivot (null when the model has none of that name).
        internal static Mesh Mesh(StaticGltf source, string name)
        {
            var node = Node(source, name); if (node?["mesh"] == null) return null;
            var mesh = new Mesh(); source.FillMesh(mesh, (int)node["mesh"], false); mesh.name = name; mesh.UploadMeshData(true); return mesh;
        }
    }
}
