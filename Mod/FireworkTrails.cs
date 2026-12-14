using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class HallFireworks
    {
        // Two dynamic meshes for the whole score. Both stay in venue space and depth-test
        // against the roof and its trusses. No trail objects, coroutines or frame history.
        sealed class Strips
        {
            readonly Mesh mesh;
            readonly MeshRenderer renderer;
            readonly List<Vector3> vertices;
            readonly List<Vector2> uv;
            readonly List<Color32> colours;
            readonly List<int> indices;

            internal Strips(Transform root, string name, Material material, int capacity)
            {
                vertices = new List<Vector3>(capacity);
                uv = new List<Vector2>(capacity);
                colours = new List<Color32>(capacity);
                indices = new List<int>(capacity * 3);
                var go = new GameObject(name);
                go.transform.SetParent(root, false);
                mesh = new Mesh { name = name };
                mesh.MarkDynamic();
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.enabled = false;
            }

            internal void Reset()
            {
                vertices.Clear(); uv.Clear(); colours.Clear(); indices.Clear();
            }

            internal void Pair(Vector3 p, Vector3 side, Color colour, float opacity, bool join,
                float u = .5f, float lo = 0, float hi = 1)
            {
                int i = vertices.Count;
                vertices.Add(p - side); vertices.Add(p + side);
                uv.Add(new Vector2(u, lo)); uv.Add(new Vector2(u, hi));
                colour.a = Mathf.Clamp01(opacity);
                Color32 packed = colour;
                colours.Add(packed); colours.Add(packed);
                if (!join) return;
                indices.Add(i - 2); indices.Add(i - 1); indices.Add(i);
                indices.Add(i); indices.Add(i - 1); indices.Add(i + 1);
            }

            internal void Upload()
            {
                renderer.enabled = indices.Count > 0;
                if (!renderer.enabled) return;
                mesh.Clear();
                mesh.SetVertices(vertices);
                mesh.SetColors(colours);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(indices, 0);
            }

            internal void Hide() { if (renderer) renderer.enabled = false; }
            internal void Dispose() { if (mesh) Destroy(mesh); }
        }

        Strips vapour, filaments;
        readonly List<Object> art = new List<Object>();
        Vector3 eye, up, right;

        void PrepareTrails()
        {
            filaments = new Strips(transform, "Incandescent trails", glow, 18000);
            var shader = Shader.Find("Sprites/Default");
            if (!shader || !shader.isSupported) return;
            var sheet = FlameSurface.LoadTexture("FireworkLight", art, true);
            sheet.wrapMode = TextureWrapMode.Clamp;
            var paint = new Material(shader) { name = "Backlit smoke", mainTexture = sheet, renderQueue = 2998 };
            art.Add(paint);
            vapour = new Strips(transform, "Smoke and diffraction", paint, 1600);
        }

        void BeginTrails()
        {
            var camera = Camera.main;
            var basis = camera ? camera.transform : transform;
            eye = transform.InverseTransformPoint(basis.position);
            right = transform.InverseTransformDirection(basis.right);
            up = transform.InverseTransformDirection(basis.up);
            filaments.Reset();
            vapour?.Reset();
        }

        enum Mask { Flash, Cloud, Puff, Plume }
        void Haze(Mask tile, Vector3 at, float width, float turn, Color tint, float alpha)
        {
            if (vapour == null || alpha < .012f) return;
            float s = Mathf.Sin(turn) * width * .5f, c = Mathf.Cos(turn) * width * .5f;
            var x = right * c + up * s;
            var y = up * c - right * s;
            float u = ((int)tile % 2) * .5f, v = ((int)tile / 2) * .5f;
            vapour.Pair(at - x, y, tint, alpha, false, u + .006f, v + .006f, v + .494f);
            vapour.Pair(at + x, y, tint, alpha, true, u + .494f, v + .006f, v + .494f);
        }

        // A new flash also lights the drifting smoke left by neighbouring shells.
        void Smoke(Burst b, float t)
        {
            float radius = b.Radius;
            var centre = b.Centre + new Vector3(.86f, .44f, .13f) * t;
            float heat = Mathf.Exp(-4.5f * t);
            float fade = Mathf.Clamp01((3.4f - t) * .8f);
            var light = Color.Lerp(new Color(.38f, .43f, .55f), b.Tint, Mathf.Exp(-1.25f * t));
            float intensity = .22f + .8f * Mathf.Exp(-1.4f * t);
            foreach (var other in Score)
            {
                float age = t + b.At - other.At;
                if (other == b || age < 0 || age > .65f) continue;
                float value = Mathf.Exp(-6 * age) / (1 + (other.Centre - centre).sqrMagnitude * .009f);
                light = Color.Lerp(light, other.Tint, value);
                intensity += .58f * value;
            }
            light = Color.Lerp(light, Color.white, .55f * heat);
            float reach = radius * (1 - Mathf.Exp(-2.8f * t));
            Haze(Mask.Cloud, centre, .65f + 1.83f * reach + t, b.At + .06f * t, light, intensity * fade);
            Haze(Mask.Flash, b.Centre, radius * (1.9f + 2 * t), b.At, Color.white, 1.35f * heat);
            for (int k = 0; k < 7; k++)
            {
                var d = Sphere(k, 7);
                float phase = b.At * (k + 1);
                var p = centre + d * (reach * (.34f + .22f * Mathf.Sin(phase)) + t * .36f);
                Haze(k % 2 == 0 ? Mask.Puff : Mask.Plume, p, reach * .69f + t, phase + d.y * t * .22f,
                    light, .74f * intensity * fade);
            }
        }

        // The Spark shader's central UV slice gives a bright core with a soft outer glow.
        // Each strip samples previous positions along a trajectory, never the render frame rate.
        void Trail(Vector3 origin, Vector3 ray, float drag, float t, float length, float size,
            Color tint, float alpha, int segments)
        {
            if (length < .012f || alpha < .02f) return;
            Vector3 last = Vector3.zero;
            for (int j = 0; j <= segments; j++)
            {
                float f = j / (float)segments;
                float age = t - length * f;
                float speed = Mathf.Exp(-drag * age);
                Vector3 at = origin + Path(ray, age, speed);
                Vector3 velocity = ray * (drag * speed) + new Vector3(.5f * age, -3.2f * age, 0);
                Vector3 side = Vector3.Cross(at - eye, velocity).normalized;
                if (Vector3.Dot(last, side) < 0) side = -side;
                last = side;
                float weight = 1 - f;
                var colour = Color.Lerp(tint, Copper, f * f * .74f);
                filaments.Pair(at, side * (size * (.48f + .52f * weight)), colour, alpha * weight, j != 0);
            }
        }
    }
}
