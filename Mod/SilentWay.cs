using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The white screen over the stage and the beam that falls from it. No light of the engine's own: sixty guests round it would
    // each be drawn once more for that.
    internal sealed class SilentWay
    {
        internal static readonly Vector3 Screen = new(0, 2.48f, 7.16f);
        internal const float Wide = .95f;
        readonly List<UnityEngine.Object> made = new();
        readonly Transform parent;
        GameObject root;
        Material white, beam, pool;
        Mesh cone;
        Vector3 foot; Transform spot;
        /// Over the arch, before the curtain.
        static readonly Vector3 Lens = new(0, 4.75f, 3.1f);
        Texture2D Round()
        {
            var t = new Texture2D(64, 64, TextureFormat.RGBA32, true) { name = "Pool of light", wrapMode = TextureWrapMode.Clamp }; made.Add(t);
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) { float r = new Vector2(x - 31.5f, y - 31.5f).magnitude / 31.5f; t.SetPixel(x, y, new Color(1, 1, 1, Mathf.SmoothStep(0, 1, (1 - r) * 5) * (.72f + .28f * r))); }
            t.Apply(true, true); return t;
        }
        internal float Shown { get; private set; }

        internal SilentWay(Transform parent) { this.parent = parent; }

        internal void Show(float how, Vector3 to)
        {
            Shown = how;
            if (how <= .001f) { if (root && root.activeSelf) root.SetActive(false); return; }
            if (!root) Build();
            if (!root.activeSelf) root.SetActive(true);
            if (foot != to) { foot = to; Shape(); }
            if (white.HasProperty("_Own")) white.SetFloat("_Own", .74f * how); else white.color = new Color(.5f * how, .49f * how, .46f * how);
            beam.SetFloat("_Show", how * 1.5f);
            pool.color = new Color(1, .96f, .84f, .55f * how);
        }

        void Build()
        {
            root = new GameObject("White screen"); root.transform.SetParent(parent, false); made.Add(root);
            // (It hides what is behind it, as the cinema's own does: the frost on the end window would be drawn over it.)
            white = new Material(FestiveShaders.Find("StarlightCabaret/SilentFlat", Shader.Find("Sprites/Default"))) { name = "White screen", color = new Color(1, .98f, .93f) }; if (white.HasProperty("_Takes")) white.SetFloat("_Takes", 0); made.Add(white);
            var sheet = new Mesh { name = "White screen" }; made.Add(sheet);
            const float w = 3.3f, h = 1.855f;
            sheet.vertices = new[] { new Vector3(-w, -h, 0), new Vector3(w, -h, 0), new Vector3(w, h, 0), new Vector3(-w, h, 0) };
            sheet.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
            sheet.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            Put("Screen", sheet, white, Screen);
            var shader = FestiveShaders.Find("StarlightCabaret/SilentBeam", Shader.Find("Sprites/Default"));
            beam = new Material(shader) { name = "Beam" }; made.Add(beam);
            pool = new Material(Shader.Find("Sprites/Default")) { name = "Beam on the floor", mainTexture = Round(), renderQueue = 3010 }; made.Add(pool);
            cone = new Mesh { name = "Beam" }; cone.MarkDynamic(); made.Add(cone);
            Put("Beam", cone, beam, Vector3.zero);
            var disc = new Mesh { name = "Beam on the floor", vertices = new[] { new Vector3(-1, 0, -1), new Vector3(1, 0, -1), new Vector3(1, 0, 1), new Vector3(-1, 0, 1) }, uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up }, triangles = new[] { 0, 2, 1, 0, 3, 2 } }; made.Add(disc);
            Put("Beam on the floor", disc, pool, Vector3.zero); spot = root.transform.Find("Beam on the floor"); spot.localScale = Vector3.one * (Wide * 1.12f);
        }
        void Put(string name, Mesh mesh, Material m, Vector3 at)
        {
            var go = new GameObject(name); go.transform.SetParent(root.transform, false); go.transform.localPosition = at;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }
        /// From the middle of the screen down to a circle on the floor.
        void Shape()
        {
            const int n = 40;
            var v = new Vector3[2 * (n + 1)]; var nn = new Vector3[v.Length]; var uv = new Vector2[v.Length]; var t = new int[6 * n];
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2 / n; var side = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                v[2 * i] = Lens + side * .07f;
                v[2 * i + 1] = foot + side * Wide + Vector3.up * .02f;
                nn[2 * i] = nn[2 * i + 1] = side;
                uv[2 * i] = new Vector2(i / (float)n, 0); uv[2 * i + 1] = new Vector2(i / (float)n, 1);
                if (i == n) break;
                int k = 2 * i, q = 6 * i; t[q] = k; t[q + 1] = k + 1; t[q + 2] = k + 2; t[q + 3] = k + 2; t[q + 4] = k + 1; t[q + 5] = k + 3;
            }
            spot.localPosition = foot + Vector3.up * .025f;
            cone.Clear(); cone.vertices = v; cone.normals = nn; cone.uv = uv; cone.triangles = t; cone.RecalculateBounds();
        }
        internal void Clear() { foreach (var o in made) if (o) UnityEngine.Object.Destroy(o); made.Clear(); root = null; foot = default; Shown = 0; }
    }
}
