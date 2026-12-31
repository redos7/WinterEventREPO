using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    /// Her prints in the snow, the soft shade under her, the mounds where something lies buried. One mesh, one small picture.
    /// Every print follows from the way itself: who comes later finds the same ones.
    internal sealed class FoxTracks
    {
        const int Prints = 420, Shades = 7, Quads = Prints + Shades; const float Life = 110;
        readonly Vector3[] vertices = new Vector3[4 * Quads]; readonly Color32[] colours = new Color32[4 * Quads]; readonly Mesh mesh; readonly GameObject layer; readonly float[] born = new float[Prints]; readonly bool[] kept = new bool[Prints]; readonly byte[] deep = new byte[Prints]; int next; bool dirty;
        readonly HashSet<long> pressed = new HashSet<long>(); readonly Func<float, float, float> ground;

        internal FoxTracks(Transform parent, Func<float, float, float> ground, List<Object> owned)
        {
            this.ground = ground; layer = new GameObject("Fox tracks"); layer.transform.SetParent(parent, false); var shader = Shader.Find("Sprites/Default"); var mask = Mask(); var mat = new Material(shader) { name = layer.name, mainTexture = mask, renderQueue = 2998 }; mesh = new Mesh { name = layer.name }; owned.Add(mask); owned.Add(mat); owned.Add(mesh);
            var uv = new Vector2[vertices.Length]; var tri = new int[Quads * 6]; for (int i = 0; i < Quads; i++) { int j = i * 4, k = i * 6; float u = i < Prints ? 0 : .5f; uv[j] = new Vector2(u, 0); uv[j + 1] = new Vector2(u, 1); uv[j + 2] = new Vector2(u + .5f, 1); uv[j + 3] = new Vector2(u + .5f, 0); tri[k] = j; tri[k + 1] = j + 1; tri[k + 2] = j + 2; tri[k + 3] = j; tri[k + 4] = j + 2; tri[k + 5] = j + 3; }
            for (int i = 0; i < Prints; i++) born[i] = -999; mesh.MarkDynamic(); mesh.vertices = vertices; mesh.uv = uv; mesh.colors32 = colours; mesh.triangles = tri; mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 260); layer.AddComponent<MeshFilter>().sharedMesh = mesh; var r = layer.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        }
        /// Left: a fox's print, longer than wide, the two middle toes far ahead and a cross of snow between the pads. Right: a soft spot.
        static Texture2D Mask()
        {
            const int n = 64; var t = new Texture2D(n * 2, n, TextureFormat.RGBA32, true) { name = "Fox print", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 }; var c = new Color32[n * n * 2];
            float Oval(float x, float y, float cx, float cy, float rx, float ry, float turn) { float s = Mathf.Sin(turn), k = Mathf.Cos(turn); x -= cx; y -= cy; float a = (x * k + y * s) / rx, b = (-x * s + y * k) / ry; return 1 - Mathf.Sqrt(a * a + b * b); }
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
            {
                float x = (i + .5f) / n * 2 - 1, y = (j + .5f) / n * 2 - 1; float pad = Oval(x, y, 0, -.34f, .30f, .24f, 0); foreach (float s in new[] { -1f, 1f }) { pad = Mathf.Max(pad, Oval(x, y, s * .19f, .42f, .145f, .25f, -s * .10f)); pad = Mathf.Max(pad, Oval(x, y, s * .43f, .06f, .14f, .23f, s * .22f)); }
                float hole = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.10f, .28f, pad)), lip = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.62f, -.12f, pad)) * (1 - hole); float light = Mathf.Clamp01(.5f + .5f * y);
                c[j * 2 * n + i] = hole > .02f ? new Color32(52, 66, 96, (byte)(172 * hole)) : new Color32(236, 242, 252, (byte)(78 * lip * light)); float r = Mathf.Sqrt(x * x + y * y), soft = Mathf.Clamp01(1 - r); c[j * 2 * n + n + i] = new Color32(9, 12, 26, (byte)(200 * soft * soft * (3 - 2 * soft)));
            }
            t.SetPixels32(c); t.Apply(true, true); return t;
        }
        void Quad(int q, Vector3 at, float yaw, float w, float l, byte alpha) { float r = yaw * Mathf.Deg2Rad; var f = new Vector3(Mathf.Sin(r), 0, Mathf.Cos(r)) * l; var s = new Vector3(Mathf.Cos(r), 0, -Mathf.Sin(r)) * w; int j = q * 4; vertices[j] = at - s - f; vertices[j + 1] = at - s + f; vertices[j + 2] = at + s + f; vertices[j + 3] = at + s - f; for (int k = 0; k < 4; k++) { var v = vertices[j + k]; if (q < Prints) v.y = ground(v.x, v.z) + .004f; vertices[j + k] = v; colours[j + k] = new Color32(255, 255, 255, alpha); } dirty = true; }
        void Print(Vector3 at, float yaw, float when, bool fore, bool keep, byte much) { int q = next; for (int i = 0; i < Prints && kept[q]; i++) q = (q + 1) % Prints; next = (q + 1) % Prints; born[q] = when; kept[q] = keep; deep[q] = much; float k = fore ? 1 : .90f; Quad(q, at, yaw, .030f * k, .039f * k, much); }

        /// The prints of a way as far as she has come. keep: they stay as long as what they lead to.
        internal void Press(FoxPlan p, float t, float room, bool keep)
        {
            if (p.Way == null) return; float w = t - p.Turn; for (int leg = 0; leg < 4; leg++) { var feet = p.Way.Feet[leg]; for (int k = 0; k < feet.Count; k++) { var f = feet[k]; if (f.On < 0 || f.On > w || f.On > p.Way.Seconds + .1f) continue; long id = p.Id * 4096 + leg * 512 + k; if (!pressed.Add(id)) continue; Print(f.At, f.Yaw, room - (w - f.On), leg < 2, keep, 235); } }
            if (pressed.Count > 4000) pressed.Clear();
        }
        internal void Forget() { for (int i = 0; i < Prints; i++) if (kept[i]) { kept[i] = false; } }

        /// Fades the old ones and lays the shade under her.
        internal void Step(FoxBody b, FoxRig rig, float room, float strength)
        {
            for (int i = 0; i < Prints; i++)
            {
                float left = kept[i] ? 1 : Mathf.Clamp01((Life - (room - born[i])) / 40); byte a = (byte)(deep[i] * left); if (colours[i * 4].a == a) continue; for (int k = 0; k < 4; k++) colours[i * 4 + k].a = a; dirty = true;
            }
            void Shade(int q, Vector3 at, float yaw, float w, float l, float a, float reach) { float y = ground(at.x, at.z), up = Mathf.Max(0, at.y - y), k = Mathf.Clamp01(1 - up / reach); float wide = 1 + .8f * up / reach; int s = Prints + q; at.y = y + .006f; Quad(s, at, yaw, w * wide, l * wide, (byte)(255 * a * k * strength)); }
            for (int i = 0; i < 4; i++) Shade(i, rig.Soles[i] + Vector3.up * (rig.Down(i) ? 0 : .02f), rig.Yaw, .046f, .060f, .62f, .16f);
            Shade(4, b.P[b.Chest], rig.Yaw, .15f, .20f, .50f, .55f); Shade(5, b.P[b.Hips], rig.Yaw, .15f, .20f, .50f, .55f); Shade(6, b.P[b.Tail[4]], rig.Yaw, .12f, .22f, .34f, .5f);
            if (dirty) { mesh.vertices = vertices; mesh.colors32 = colours; dirty = false; }
        }
        internal void Clear() { for (int i = 0; i < Prints; i++) { born[i] = -999; kept[i] = false; } for (int i = 0; i < colours.Length; i++) colours[i].a = 0; pressed.Clear(); mesh.colors32 = colours; }
        internal bool Shown { set { if (layer.activeSelf != value) layer.SetActive(value); } }
    }
}
