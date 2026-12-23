using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // How the road looks: one mesh for the sheet, one for the curtains along it, one for the great ones about it, and the
        // clouds. All that moves in them moves in their shaders (Authoring/HighRoad).
        sealed partial class Road
        {
            Material sheet, hem, great, cloud;
            // `within`: whether this guest is up there. From the ground one sees the lowest ribbon and no more: what it leads to is
            // for those who go.
            float lift = 1, shake, show, within;
            readonly List<Transform> deer = new();
            readonly List<MeshRenderer> upper = new();
            static readonly int LiftId = Shader.PropertyToID("_Lift"), ShowId = Shader.PropertyToID("_Show"), ShakeId = Shader.PropertyToID("_Shake"), FlareId = Shader.PropertyToID("_Flare"),
                StepsId = Shader.PropertyToID("_Steps"), PairsId = Shader.PropertyToID("_Pairs");

            IEnumerator BuildLook()
            {
                // Value noise, one lattice point a texel's group: the tile repeats every 64.
                var grain = new Texture2D(256, 256, TextureFormat.R8, false, true) { name = "High noise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear }; made.Add(grain);
                var random = new System.Random(5); var lattice = new float[64 * 64]; for (int i = 0; i < lattice.Length; i++) lattice[i] = (float)random.NextDouble();
                var px = new byte[256 * 256];
                for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++)
                {
                    float fx = x / 4f, fy = y / 4f; int ix = (int)fx, iy = (int)fy; fx -= ix; fy -= iy; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
                    float L(int a, int b) => lattice[(b & 63) * 64 + (a & 63)];
                    px[y * 256 + x] = (byte)(255 * Mathf.Lerp(Mathf.Lerp(L(ix, iy), L(ix + 1, iy), fx), Mathf.Lerp(L(ix, iy + 1), L(ix + 1, iy + 1), fx), fy));
                }
                grain.LoadRawTextureData(px); grain.Apply(false, true); Shader.SetGlobalTexture("_HighNoise", grain);
                lift = Down || Inside ? 0 : 1; show = 0;
                sheet = Paint("HighRibbon", "High road sheet", 3020); hem = Paint("HighCurtain", "High road curtains", 3010); great = Paint("HighCurtain", "Great curtains", 3005); cloud = Paint("HighCloud", "High clouds", 2990);
                if (great.HasProperty("_Big")) great.SetFloat("_Big", 1);
                var s = Plan.Samples;
                // The sheet: seven points across, so that it can bend.
                var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>(); int first = 0;
                for (int i = 0; i < s.Length; i++)
                {
                    if (s[i].w == 0) { first = i + 1; continue; }
                    var side = Side(i) * s[i].w; int k = v.Count;
                    for (int j = 0; j < 7; j++) { float x = j / 3f - 1; v.Add((Vector3)s[i] + side * x - Vector3.up * .015f); uv.Add(new Vector2(x, i * .5f)); }
                    if (i > first) for (int j = 0; j < 6; j++) { int a = k - 7 + j, b = k + j; t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); }
                }
                Put("High road sheet", root, Built("High road sheet", v, uv, t), sheet);
                yield return null;
                // Curtains rise from both sides, never both for long, and leave the view open now and then.
                v = new(); uv = new(); t = new();
                foreach (int hand in new[] { -1, 1 })
                {
                    int last = -1;
                    for (int i = 0; i < s.Length; i++)
                    {
                        float along = i * .5f, there = Mathf.PerlinNoise(along * .055f + (hand > 0 ? 31.7f : 3.1f), .5f);
                        if (s[i].w == 0 || there < .42f) { last = -1; continue; }
                        var at = (Vector3)s[i] + Side(i) * (s[i].w * hand * 1.02f); int k = v.Count; float tall = Mathf.Lerp(.3f, 3.4f, Mathf.InverseLerp(.42f, .62f, there));
                        for (int j = 0; j < 5; j++) { v.Add(at + Vector3.up * (tall * j / 4 - .05f)); uv.Add(new Vector2(j / 4f, along + (hand > 0 ? 400 : 0))); }
                        if (last >= 0) for (int j = 0; j < 4; j++) { int a = last + j, b = k + j; t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); }
                        last = k;
                    }
                }
                Put("High road curtains", root, Built("High road curtains", v, uv, t), hem);
                yield return null;
                // The great ones stand off on the outer side, a street's width away, from well below the feet to far above.
                v = new(); uv = new(); t = new();
                for (int n = 0; n < 3; n++)
                {
                    int from = new[] { 20, 120, 236 }[n], to = new[] { 150, 300, s.Length - 12 }[n]; float away = new[] { 15f, 19f, 24f }[n]; int last = -1;
                    for (int i = from; i < to; i += 3)
                    {
                        if (s[i].w == 0) continue;
                        // Outward from the middle of the estate, whichever hand that is.
                        var o = Side(i); if (Vector3.Dot(o, new Vector3(s[i].x + 4, 0, s[i].z + 22)) < 0) o = -o;
                        float fade = Mathf.Sin(Mathf.PI * (i - from) / (float)(to - from));
                        var at = (Vector3)s[i] + o * (away + 4 * Mathf.Sin(i * .043f + n)) + Vector3.up * (-7 + 3 * Mathf.Sin(i * .031f + 2 * n)); int k = v.Count;
                        for (int j = 0; j < 7; j++) { v.Add(at + Vector3.up * (Mathf.Lerp(3, 27, fade) * j / 6)); uv.Add(new Vector2(j / 6f, i * .5f + 700 * (n + 1))); }
                        if (last >= 0) for (int j = 0; j < 6; j++) { int a = last + j, b = k + j; t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); }
                        last = k;
                    }
                }
                upper.Add(Put("Great curtains", root, Built("Great curtains", v, uv, t), great));
                yield return null;
                for (int n = 0; n < Plan.Pads.Length; n++) { upper.Add(Put("High cloud " + n, root, Puffs(Plan.Pads[n], n), cloud)); yield return null; }
                Reindeer();
            }

            Mesh Built(string name, List<Vector3> v, List<Vector2> uv, List<int> t)
            {
                var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds();
                // (They sway, and hang higher until they are let down.)
                var b = m.bounds; b.Expand(26); m.bounds = b; made.Add(m); return m;
            }

            /// Soft rounds about a level top. uv.x 1 marks the top, uv.y how far it is from its rim.
            Mesh Puffs(Vector4 pad, int seed)
            {
                var random = new System.Random(41 + seed); float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
                var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
                const int Around = 14, Up = 8;
                void Puff(Vector3 c, float r, float flat)
                {
                    int k = v.Count;
                    for (int y = 0; y <= Up; y++) for (int x = 0; x <= Around; x++)
                    {
                        float p = Mathf.PI * y / Up, a = 2 * Mathf.PI * x / Around; var d = new Vector3(Mathf.Sin(p) * Mathf.Cos(a), Mathf.Cos(p), Mathf.Sin(p) * Mathf.Sin(a));
                        v.Add(c + new Vector3(d.x * r, d.y * r * flat, d.z * r)); n.Add(new Vector3(d.x, d.y / flat, d.z).normalized); uv.Add(Vector2.zero);
                    }
                    for (int y = 0; y < Up; y++) for (int x = 0; x < Around; x++) { int a = k + y * (Around + 1) + x, b = a + Around + 1; t.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 }); }
                }
                float w = pad.w, big = Mathf.Lerp(.5f, 1.25f, w / 9); var middle = (Vector3)pad;
                // From the lowest up, so that the later lie over the earlier.
                for (int i = 0; i < 10 + w * 3; i++) { float a = R(0, 6.28f), d = w * .72f * Mathf.Sqrt(R(0, 1)); Puff(middle + new Vector3(d * Mathf.Sin(a), -R(1.2f, 2.6f) * big, d * Mathf.Cos(a)), R(1.5f, 2.7f) * big, .62f); }
                int rim = Mathf.RoundToInt(w * 4.2f);
                for (int ring = 0; ring < 2; ring++) for (int i = 0; i < rim; i++)
                {
                    float a = 6.28f * (i + .5f * ring) / rim + R(-.08f, .08f), r = R(1.0f, 1.9f) * big; var at = middle + new Vector3((w + .3f - .1f * ring) * Mathf.Sin(a), 0, (w + .3f - .1f * ring) * Mathf.Cos(a));
                    bool gate = false; foreach (var q in Plan.Samples) if (q.w > 0 && Mathf.Abs(q.y - pad.y) < 1.4f && new Vector2(q.x - at.x, q.z - at.z).sqrMagnitude < 5.3f) { gate = true; break; }
                    Puff(at + Vector3.up * (ring == 0 ? -.9f * r : gate ? -.66f * r : -.30f * r), r, .60f);
                }
                int c0 = v.Count; v.Add(middle - Vector3.up * .02f); n.Add(Vector3.up); uv.Add(Vector2.one);
                for (int i = 0; i <= 48; i++) foreach (float q in new[] { .72f, 1.06f }) { float a = 6.2832f * i / 48; v.Add(middle + new Vector3(w * q * Mathf.Sin(a), -.02f, w * q * Mathf.Cos(a))); n.Add(Vector3.up); uv.Add(new Vector2(1, q < 1 ? 1 : 0)); }
                for (int i = 0; i < 48; i++) { int a = c0 + 1 + 2 * i; t.AddRange(new[] { c0, a, a + 2, a, a + 1, a + 2, a + 2, a + 1, a + 3 }); }
                var m = new Mesh { name = "High cloud", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds(); made.Add(m); return m;
            }

            // They are not of this cloud: they go round it through the air, slowly, one behind another.
            void Reindeer()
            {
                var from = room.concert.Deer.Length > 0 ? room.concert.Deer[0] : null; if (!from) return;
                foreach (float tall in new[] { 1.7f, 1.5f, 1.15f })
                {
                    var one = Instantiate(from.gameObject, root).transform; one.name = "Cloud reindeer"; one.gameObject.SetActive(true);
                    one.localRotation = Quaternion.identity; one.localScale = Vector3.one; one.localPosition = Vector3.zero;
                    var b = new Bounds(); bool any = false;
                    foreach (var r in one.GetComponentsInChildren<Renderer>(true)) { r.enabled = true; r.forceRenderingOff = false; r.gameObject.SetActive(true); if (any) b.Encapsulate(r.bounds); else { b = r.bounds; any = true; } }
                    if (!any || b.size.y < .001f) { Destroy(one.gameObject); return; }
                    float k = tall / b.size.y; one.localScale = Vector3.one * k;
                    var holder = new GameObject("Cloud reindeer").transform; holder.SetParent(root, false);
                    one.SetParent(holder, false); one.localPosition = -(b.center - root.position) * k; one.localRotation = Quaternion.identity; deer.Add(holder);
                }
            }

            void Light()
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, .1f), struck = Struck;
                bool low = Inside || Down;
                lift = Mathf.MoveTowards(lift, low ? 0 : 1, dt / 4.5f);
                shake = Mathf.MoveTowards(shake, struck < 7 ? Mathf.Exp(-struck * .5f) : 0, dt * 2);
                // From the ground it is a breath of light over the trees, until it is let down or somebody walks on it.
                float want = Shut ? 0 : Inside || Down ? 1 : .17f + .22f * Flare + .60f * shake;
                show = Mathf.MoveTowards(show, want, dt / (Shut ? 2.5f : 1.8f));
                within = Mathf.MoveTowards(within, Inside && !Shut ? 1 : 0, dt / (Inside ? 1.6f : .8f));
                float reach = Mathf.Lerp(Down ? 52 : 40, 420, within * within);
                float flare = Mathf.Max(Flare, Finale < 40 ? Mathf.SmoothStep(1, 0, (Finale - 30) / 10) : 0), smooth = Mathf.SmoothStep(0, 1, lift);
                foreach (var m in new[] { sheet, hem, great })
                {
                    if (!m || !m.HasProperty(LiftId)) continue;
                    m.SetFloat(LiftId, smooth); m.SetFloat(ShowId, show * (m == great ? within : 1)); m.SetFloat("_Reach", reach); m.SetFloat(ShakeId, shake); m.SetFloat(FlareId, flare);
                }
                float cloudy = within;
                if (cloud && cloud.HasProperty(ShowId)) cloud.SetFloat(ShowId, within);
                foreach (var r in upper) if (r && r.enabled != within > 0) r.enabled = within > 0;
                float t = Time.time;
                for (int i = 0; i < deer.Count; i++) if (deer[i])
                {
                    bool there = cloudy > 0 && !Shut; if (deer[i].gameObject.activeSelf != there) deer[i].gameObject.SetActive(there);
                    if (!there) continue;
                    Vector3 On(float when)
                    {
                        var pad = Plan.Pads[0]; float a = when * .16f - i * .34f, r = 10.4f + .8f * Mathf.Sin(a * 3 + i);
                        return new Vector3(pad.x + r * Mathf.Sin(a), pad.y + 2.1f + 1.1f * Mathf.Sin(a * 2 + .5f) + .22f * Mathf.Sin(when * 1.5f + i * 2), pad.z + r * Mathf.Cos(a));
                    }
                    var at = On(t); var way = On(t + .4f) - at; deer[i].localPosition = at;
                    if (way.sqrMagnitude > 1e-6f) deer[i].localRotation = Quaternion.LookRotation(way) * Quaternion.Euler(0, DeerFaces, 6);
                }
            }
            const float DeerFaces = 0;
            void ClearLook() { deer.Clear(); upper.Clear(); sheet = hem = great = cloud = null; }
        }
    }
}
