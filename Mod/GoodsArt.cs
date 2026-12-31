using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // Meshes and materials of the newer goods: made once, shared by every view of a hall of sixty. What differs from one to the
    // next (a shade, how far it is peeled, how warm it is) goes by property blocks.
    internal static class GoodsArt
    {
        static readonly List<UnityEngine.Object> owned = new(); static readonly Dictionary<string, Mesh> meshes = new(); static readonly Dictionary<string, Material> paints = new();
        internal static T Own<T>(T o) where T : UnityEngine.Object { owned.Add(o); return o; }
        /// The bodies of the treats (GoodsModels.cs) read from the mod itself, with our own shaders where there are any.
        internal static void Ready()
        {
            GoodsModels.Bytes = name => { using var s = typeof(GoodsArt).Assembly.GetManifestResourceStream("Goods." + name) ?? throw new System.IO.FileNotFoundException(name); using var m = new System.IO.MemoryStream(); s.CopyTo(m); return m.ToArray(); };
            GoodsModels.Decode = (t, b) => HallPictures.Load(t, b, true); FestiveShaders.Late("CabaretShaders.goods"); GoodsModels.Shaders = name => FestiveShaders.Find("StarlightCabaret/Goods/" + name, WardrobeModels.LitShader());
        }
        internal static void Drop() { GoodsModels.Drop(); foreach (var o in owned) if (o) UnityEngine.Object.Destroy(o); owned.Clear(); meshes.Clear(); paints.Clear(); }

        internal static Mesh Mesh(string name, Func<Mesh> make) { if (meshes.TryGetValue(name, out var m) && m) return m; m = Own(make()); m.name = "Goods " + name; return meshes[name] = m; }
        internal static Material Paint(string name, Func<Material> make) { if (paints.TryGetValue(name, out var m) && m) return m; m = Own(make()); m.name = "Goods " + name; return paints[name] = m; }
        /// The game's own surface, for what needs no shader of ours.
        internal static Material Plain(string name, Color colour, float smooth, float metal = 0) => Paint(name, () =>
        {
            var m = new Material(WardrobeModels.LitShader()) { color = colour }; if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", colour); if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth); if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth); return m;
        });
        internal static MeshRenderer Part(Transform parent, string name, Mesh mesh, params Material[] paint)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = paint;
            r.shadowCastingMode = ShadowCastingMode.On; r.lightProbeUsage = LightProbeUsage.BlendProbes; return r;
        }
        /// A shape turned round an axis: radius and height, from the foot to the top.
        internal static Mesh Lathe(Vector2[] outline, int sides = 24)
        {
            var at = new List<Vector3>(); var uv = new List<Vector2>(); var faces = new List<int>(); int rows = outline.Length;
            for (int j = 0; j < rows; j++) for (int i = 0; i <= sides; i++) { float a = i * Mathf.PI * 2 / sides; at.Add(new Vector3(Mathf.Cos(a) * outline[j].x, outline[j].y, Mathf.Sin(a) * outline[j].x)); uv.Add(new Vector2(i / (float)sides, j / (float)(rows - 1))); }
            for (int j = 0; j + 1 < rows; j++) for (int i = 0; i < sides; i++) { int a = j * (sides + 1) + i, b = a + sides + 1; faces.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); }
            var m = new Mesh(); m.SetVertices(at); m.SetUVs(0, uv); m.SetTriangles(faces, 0); m.RecalculateNormals(); m.RecalculateBounds(); m.RecalculateTangents(); return m;
        }
        internal static Mesh Ball(float r, float flat = 1) { var o = new Vector2[15]; for (int i = 0; i < o.Length; i++) { float a = Mathf.PI * i / (o.Length - 1); o[i] = new Vector2(Mathf.Sin(a) * r, -Mathf.Cos(a) * r * flat); } return Lathe(o); }
        internal static Mesh Ring(float r, float thick) { const int n = 28, k = 12; var at = new List<Vector3>(); var faces = new List<int>(); for (int i = 0; i <= n; i++) for (int j = 0; j <= k; j++) { float a = i * Mathf.PI * 2 / n, b = j * Mathf.PI * 2 / k; float w = r + Mathf.Cos(b) * thick; at.Add(new Vector3(Mathf.Cos(a) * w, Mathf.Sin(a) * w, Mathf.Sin(b) * thick)); } for (int i = 0; i < n; i++) for (int j = 0; j < k; j++) { int a = i * (k + 1) + j, b = a + k + 1; faces.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); } var m = new Mesh(); m.SetVertices(at); m.SetTriangles(faces, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m; }
    }

    /// A stand-in: one plain shape that shrinks as it is eaten. For a thing whose own view is not drawn yet.
    internal sealed class PlainGoods : GoodsView
    {
        readonly int whole; float eaten;
        internal PlainGoods(Transform parent, string name, Mesh mesh, Material paint, int whole) { Root = new GameObject("Goods " + name); Root.transform.SetParent(parent, false); GoodsArt.Part(Root.transform, name, mesh, paint); this.whole = Mathf.Max(1, whole); }
        internal override void Frame(in GoodsHand h)
        {
            bool worn = GoodsStage.Has(Actor).Worn.Contains(One); eaten = Mathf.MoveTowards(eaten, 1 - One.Uses / (float)whole, h.Dt * 2);
            Root.transform.SetPositionAndRotation(worn ? h.Neck : h.Grip, worn ? h.Body : h.Turn); Root.transform.localScale = Vector3.one * Mathf.Lerp(1, .45f, eaten);
        }
    }
}
