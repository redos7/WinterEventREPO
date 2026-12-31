using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The bodies of the five treats: shapes and sheets of Authoring/Goods, put together and set to a pose. Nothing here knows of
    // guests, keys or the world; the look-dev scene of Authoring/Goods builds this very file, so that a still shows what the game draws.
    internal static class GoodsModels
    {
        /// Where the bytes and the shaders come from (the mod: its own resources and bundle).
        internal static Func<string, byte[]> Bytes; internal static Func<string, Shader> Shaders; internal static Action<Texture2D, byte[]> Decode;
        internal sealed class Shape { internal Mesh Mesh; internal Vector3[][] Poses; internal Vector3[] At; internal Vector3[] Normal; internal Color32[] Colour; internal Vector2[] Uv; internal int[] Faces; }
        static Dictionary<string, Shape> shapes; static readonly List<UnityEngine.Object> owned = new(); static readonly Dictionary<string, Material> paints = new(); static readonly Dictionary<string, Texture2D> sheets = new(); static readonly Dictionary<string, Mesh> sets = new();
        internal static void Drop() { MandarinBody.Forget(); foreach (var o in owned) if (o) UnityEngine.Object.DestroyImmediate(o); owned.Clear(); shapes = null; paints.Clear(); sheets.Clear(); sets.Clear(); }
        internal static T Own<T>(T o) where T : UnityEngine.Object { owned.Add(o); return o; }

        static float U16(byte[] b, int i) => (b[i] | b[i + 1] << 8) / 65535f;
        internal static Shape Get(string name)
        {
            if (shapes == null)
            {
                // The list first: a name of 24 letters, four counts, two boxes (Authoring/Goods/shape.py).
                var all = new Dictionary<string, Shape>(); var b = Bytes("goods.bin"); const int Row = 24 + 4 * 4 + 10 * 4; int count = BitConverter.ToInt32(b, 8), data = 12 + count * Row; if (b[5] != (byte)'2') throw new InvalidOperationException("goods.bin of another kind");
                for (int k0 = 0; k0 < count; k0++)
                {
                    int q = 12 + k0 * Row; string called = System.Text.Encoding.ASCII.GetString(b, q, 24).TrimEnd('\0'); int Int(int i) => BitConverter.ToInt32(b, q + 24 + i * 4); float Box(int i) => BitConverter.ToSingle(b, q + 40 + i * 4);
                    int c = Int(0), many = Int(1), poses = Int(2), from = data + Int(3), p = from; Vector3 low = new(Box(0), Box(1), Box(2)), size = new(Box(3), Box(4), Box(5)); var s = new Shape { Poses = new Vector3[poses][] };
                    Vector3[] Read() { var a = new Vector3[c]; for (int i = 0; i < c; i++, p += 6) a[i] = low + Vector3.Scale(size, new Vector3(U16(b, p), U16(b, p + 2), U16(b, p + 4))); return a; }
                    s.At = Read(); for (int k = 0; k < poses; k++) s.Poses[k] = Read();
                    s.Normal = new Vector3[c]; for (int i = 0; i < c; i++, p += 3) s.Normal[i] = new Vector3((sbyte)b[p], (sbyte)b[p + 1], (sbyte)b[p + 2]).normalized;
                    s.Colour = new Color32[c]; for (int i = 0; i < c; i++, p += 4) s.Colour[i] = new Color32(b[p], b[p + 1], b[p + 2], b[p + 3]);
                    p += (p - from) % 2; s.Uv = new Vector2[c]; for (int i = 0; i < c; i++, p += 4) s.Uv[i] = new Vector2(Box(6) + Box(8) * U16(b, p), Box(7) + Box(9) * U16(b, p + 2));
                    s.Faces = new int[many * 3]; for (int i = 0; i < s.Faces.Length; i++, p += 2) s.Faces[i] = b[p] | b[p + 1] << 8;
                    var m = s.Mesh = Own(new Mesh { name = "Goods " + called }); m.vertices = s.At; m.normals = s.Normal; m.colors32 = s.Colour; m.uv = s.Uv; m.triangles = s.Faces;
                    // The poses of the rooster go to the shader: how far each corner goes, and its normal there in one number.
                    if (called.StartsWith("rooster")) for (int k = 0; k < poses; k++) m.SetUVs(k + 1, Licked(s.At, s.Poses[k], s.Faces));
                    m.RecalculateBounds(); all[called] = s;
                }
                shapes = all;
            }
            return shapes[name];
        }
        static List<Vector4> Licked(Vector3[] from, Vector3[] to, int[] faces)
        {
            var n = new Vector3[to.Length]; for (int i = 0; i < faces.Length; i += 3) { int a = faces[i], b = faces[i + 1], c = faces[i + 2]; var f = Vector3.Cross((to[b] - to[a]) * 100, (to[c] - to[a]) * 100); n[a] += f; n[b] += f; n[c] += f; }
            var list = new List<Vector4>(to.Length);
            for (int i = 0; i < to.Length; i++)
            {
                var v = n[i].sqrMagnitude > 1e-12f ? n[i].normalized : Vector3.up; float l = Mathf.Abs(v.x) + Mathf.Abs(v.y) + Mathf.Abs(v.z); var e = new Vector2(v.x, v.y) / l;
                if (v.z < 0) e = new Vector2((1 - Mathf.Abs(e.y)) * (e.x >= 0 ? 1 : -1), (1 - Mathf.Abs(e.x)) * (e.y >= 0 ? 1 : -1));
                var d = to[i] - from[i]; list.Add(new Vector4(d.x, d.y, d.z, Mathf.Round((e.x * .5f + .5f) * 2047) * 2048 + Mathf.Round((e.y * .5f + .5f) * 2047)));
            }
            return list;
        }

        internal static Texture2D Sheet(string name, bool colour = false)
        {
            if (sheets.TryGetValue(name, out var t) && t) return t; t = Own(new Texture2D(2, 2, TextureFormat.RGBA32, true, !colour) { name = "Goods " + name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 6 });
            Decode(t, Bytes(name + ".png")); return sheets[name] = t;
        }
        internal static Material Paint(string name, string shader, Action<Material> dress)
        {
            if (paints.TryGetValue(name, out var m) && m) return m; var s = Shaders(shader); m = Own(new Material(s) { name = "Goods " + name, enableInstancing = true }); dress(m); return paints[name] = m;
        }
        static void Tone(Material m, Color c) { if (m.HasProperty("_Color")) m.color = c; }
        internal static Material Skin => Paint("mandarin skin", "Peel", m => { m.SetTexture("_Relief", Sheet("peel")); m.SetTexture("_Fibre", Sheet("fibre")); Tone(m, new Color(.96f, .53f, .10f)); m.SetColor("_Skin", new Color(.96f, .53f, .10f)); });
        internal static Material Leaf => Paint("mandarin leaf", "Peel", m => { m.SetTexture("_Relief", Sheet("peel")); m.SetTexture("_Fibre", Sheet("fibre")); m.SetFloat("_Leaf", 1); Tone(m, new Color(.1f, .28f, .05f)); });
        internal static Material Flesh => Paint("mandarin flesh", "Flesh", m => { m.SetTexture("_Relief", Sheet("flesh")); Tone(m, new Color(1, .64f, .19f)); m.SetColor("_Juice", new Color(1, .64f, .19f)); });
        internal static Material Wafer => Paint("wafer", "Dough", m => { m.SetTexture("_Relief", Sheet("dough")); m.SetFloat("_Scale", 12); m.SetFloat("_Relieved", .30f); m.SetFloat("_Thin", .75f); m.SetFloat("_Glaze", .34f); m.SetColor("_Pale", new Color(.97f, .82f, .55f)); m.SetColor("_Gold", new Color(.91f, .62f, .27f)); m.SetColor("_Dark", new Color(.58f, .29f, .10f)); Tone(m, new Color(.78f, .5f, .2f)); });
        internal static Material Sushka => Paint("sushka", "Dough", m => { m.SetTexture("_Relief", Sheet("dough")); m.SetFloat("_Scale", 27); m.SetFloat("_Relieved", .26f); m.SetFloat("_Glaze", 1); m.SetColor("_Pale", new Color(.94f, .67f, .30f)); m.SetColor("_Gold", new Color(.82f, .44f, .10f)); m.SetColor("_Dark", new Color(.44f, .16f, .035f)); Tone(m, new Color(.8f, .5f, .2f)); });
        internal static Material Nut => Paint("chestnut", "Nut", m => { m.SetTexture("_Grain", Sheet("fibre")); Tone(m, new Color(.3f, .1f, .04f)); });
        internal static Material Bag => Paint("paper bag", "Paper", m => { m.SetTexture("_MainTex", Sheet("cone", true)); m.SetTexture("_Fibre", Sheet("fibre")); Tone(m, new Color(.76f, .62f, .42f)); });
        internal static Material SlipPaper => Paint("slip", "Paper", m => { m.SetTexture("_Fibre", Sheet("fibre")); m.SetFloat("_Slip", 1); Tone(m, new Color(.95f, .92f, .85f)); });
        internal static Material Red => Paint("red sugar", "Sugar", m => { m.SetTexture("_Relief", Sheet("rooster")); m.SetVector("_Dye", new Vector4(.12f, 2.7f, 4.6f)); m.SetColor("_Glow", new Color(1, .13f, .03f)); Tone(m, new Color(.85f, .1f, .04f)); });
        internal static Material Amber => Paint("amber sugar", "Sugar", m => { m.SetTexture("_Relief", Sheet("rooster")); m.SetVector("_Dye", new Vector4(.07f, .72f, 3.1f)); m.SetColor("_Glow", new Color(1, .50f, .08f)); Tone(m, new Color(.95f, .55f, .1f)); });
        internal static Material Wood => Paint("stick", "Dough", m => { m.SetTexture("_Relief", Sheet("fibre")); m.SetFloat("_Relieved", .6f); m.SetFloat("_Scale", 34); m.SetColor("_Pale", new Color(.88f, .70f, .46f)); m.SetColor("_Gold", new Color(.80f, .60f, .36f)); m.SetColor("_Dark", new Color(.62f, .43f, .24f)); Tone(m, new Color(.8f, .62f, .4f)); });
        internal static Material Stain => Paint("juice", "Stain", m => { m.SetTexture("_MainTex", Sheet("stain")); Tone(m, new Color(1, .45f, .05f)); });

        /// The shapes are made as large as the real things; the robots' hands and eyes want them larger.
        internal const float Size = 1.45f, CookieSize = 1.85f;
        /// A piece on its own, in the size of what it came from.
        internal static MeshRenderer Piece(Transform parent, string name, string shape, Material paint, float size = Size) { var r = Part(parent, name, Get(shape).Mesh, paint); r.transform.localScale = Vector3.one * size; return r; }
        internal static MeshRenderer Part(Transform parent, string name, Mesh mesh, Material paint)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = paint; r.lightProbeUsage = LightProbeUsage.BlendProbes; return r;
        }
        /// Several of one shape in one mesh: a hall of sixty should not draw each segment and each nut by itself.
        internal static Mesh Set(string name, string shape, IReadOnlyList<Matrix4x4> places)
        {
            if (sets.TryGetValue(name, out var m) && m) return m; var s = Get(shape); int n = s.At.Length, count = places.Count; m = Own(new Mesh { name = "Goods " + name }); if (n * count > 65000) m.indexFormat = IndexFormat.UInt32;
            var at = new Vector3[n * count]; var normal = new Vector3[n * count]; var colour = new Color32[n * count]; var uv = new Vector2[n * count]; var faces = new int[s.Faces.Length * count];
            for (int k = 0; k < count; k++)
            {
                for (int i = 0; i < n; i++) { at[k * n + i] = places[k].MultiplyPoint3x4(s.At[i]); normal[k * n + i] = places[k].MultiplyVector(s.Normal[i]).normalized; colour[k * n + i] = s.Colour[i]; uv[k * n + i] = s.Uv[i] + new Vector2(0, k * .37f); }
                for (int i = 0; i < s.Faces.Length; i++) faces[k * s.Faces.Length + i] = s.Faces[i] + k * n;
            }
            m.vertices = at; m.normals = normal; m.colors32 = colour; m.uv = uv; m.triangles = faces; m.RecalculateBounds(); return sets[name] = m;
        }
        internal static void Show(Component c, bool on) { if (c.gameObject.activeSelf != on) c.gameObject.SetActive(on); }
        internal static void Mesh(MeshRenderer r, Mesh m) { var f = r.GetComponent<MeshFilter>(); if (f.sharedMesh != m) f.sharedMesh = m; }
    }

    /// Whole with its leaves; the peel coming off in one strip; eight segments, fewer and fewer.
    internal sealed class MandarinBody
    {
        internal readonly Transform Root, Strip; readonly MeshRenderer whole, leaf, segments, peel; readonly MaterialPropertyBlock block = new(); Mesh live; Vector3[] at; float shown = -1; bool far;
        internal MandarinBody(Transform parent)
        {
            Root = new GameObject("Mandarin").transform; Root.SetParent(parent, false); Root.localScale = Vector3.one * GoodsModels.Size;
            whole = GoodsModels.Part(Root, "Skin", GoodsModels.Get("mandarin").Mesh, GoodsModels.Skin); leaf = GoodsModels.Part(Root, "Leaf", GoodsModels.Get("mandarin leaf").Mesh, GoodsModels.Leaf);
            segments = GoodsModels.Part(Root, "Segments", null, GoodsModels.Flesh); peel = GoodsModels.Part(Root, "Peel", null, GoodsModels.Skin); Strip = peel.transform; Peeled(0, 8);
        }
        internal void Far(bool on) { far = on; }
        /// Which of the eight are still there, from the first bitten on; a gap opens where they are taken.
        static Mesh Left(int n, bool far)
        {
            var places = new List<Matrix4x4>(); for (int k = 0; k < n; k++) { float turn = -k * 45f - 22.5f; var out_ = Quaternion.Euler(0, turn, 0); places.Add(Matrix4x4.TRS(out_ * Vector3.right * .0006f, out_, Vector3.one)); }
            return GoodsModels.Set("segments " + n + (far ? " far" : ""), far ? "segment far" : "segment", places);
        }
        /// `off` 0..1 of the strip is off the fruit; `left` segments.
        internal void Peeled(float off, int left)
        {
            bool on = off > 0 && off < 1; GoodsModels.Show(whole, off <= 0); GoodsModels.Show(leaf, off <= 0); GoodsModels.Show(peel, on); GoodsModels.Show(segments, off > 0 && left > 0);
            if (off <= 0) { GoodsModels.Mesh(whole, GoodsModels.Get(far ? "mandarin far" : "mandarin").Mesh); return; }
            if (left > 0) GoodsModels.Mesh(segments, Left(left, far)); if (!on) { segments.transform.localScale = Vector3.one * Mathf.MoveTowards(segments.transform.localScale.x, 1, .0015f); return; } Pose(off);
            // As it is wound off, the fruit turns under it; and stays as it was turned.
            segments.transform.localRotation = Quaternion.Euler(0, Turn, 0); segments.transform.localScale = Vector3.one * .965f;
        }
        /// How far the fruit has been turned, degrees; and where the segments are.
        internal float Turn; internal Transform Fruit => segments.transform; static Ribbon ribbon;
        /// The peel as it comes off: the part still on the fruit turns with it, the rest leaves by the tangent, falls away and hangs in a
        /// curl with the skin outwards. It is bent, never stretched. Rows of fourteen corners, 0 at the stalk.
        sealed class Ribbon
        {
            const int Wide = 14; readonly int rows; readonly Vector3[] mid, fwd, side; readonly Vector3[] face; readonly Vector3[] local; readonly float[] step, round; readonly Vector3[] mAt, mF, mO, mS;
            internal Ribbon(Vector3[] at, Vector3[] normal)
            {
                rows = at.Length / Wide; mid = new Vector3[rows]; fwd = new Vector3[rows]; side = new Vector3[rows]; face = new Vector3[rows]; step = new float[rows]; round = new float[rows]; local = new Vector3[at.Length]; mAt = new Vector3[rows]; mF = new Vector3[rows]; mO = new Vector3[rows]; mS = new Vector3[rows];
                for (int i = 0; i < rows; i++) mid[i] = at[i * Wide + 2];
                for (int i = 0; i < rows; i++)
                {
                    var f = (mid[Mathf.Min(rows - 1, i + 1)] - mid[Mathf.Max(0, i - 1)]) * 100; fwd[i] = f.normalized; side[i] = Vector3.Cross(fwd[i], normal[i * Wide + 2]).normalized; face[i] = Vector3.Cross(side[i], fwd[i]); if (i + 1 < rows) step[i] = (mid[i + 1] - mid[i]).magnitude;
                    float a = Mathf.Atan2(mid[i].z, mid[i].x); round[i] = i == 0 ? a : round[i - 1] + Mathf.DeltaAngle(round[i - 1] * Mathf.Rad2Deg, a * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    for (int k = 0; k < Wide; k++) { var d = at[i * Wide + k] - mid[i]; local[i * Wide + k] = new Vector3(Vector3.Dot(d, fwd[i]), Vector3.Dot(d, face[i]), Vector3.Dot(d, side[i])); }
                }
            }
            internal float Hang(float off, Vector3[] to)
            {
                for (int i = 0; i < rows; i++) { mAt[i] = mid[i]; mF[i] = fwd[i]; mO[i] = face[i]; mS[i] = side[i]; }
                float e = off * (rows - 1); int edge = Mathf.Min(rows - 1, Mathf.CeilToInt(e)); float turn = Mathf.Lerp(round[Mathf.Max(0, edge - 1)], round[edge], edge == 0 ? 1 : e - (edge - 1)) + .5f;
                if (edge > 0)
                {
                    Vector3 f = mF[edge], o = mO[edge]; float heading = Mathf.Atan2(-f.z, -f.x), sense = Mathf.Sign(Vector3.Cross(new Vector3(Mathf.Cos(heading), 0, Mathf.Sin(heading)), new Vector3(-o.x, 0, -o.z)).y), fall = Mathf.Asin(Mathf.Clamp(f.y, -1, 1)), gone = -(edge - e) * step[edge - 1]; var here = mAt[edge];
                    for (int k = edge - 1; k >= 0; k--)
                    {
                        gone += step[k]; float g = Mathf.Max(0, gone), free = Mathf.Clamp01((g - .012f) / .030f), tight = (1 - free) * .35f / .036f + free / (.0235f - .004f * Mathf.Clamp01(g / .5f)); heading -= sense * step[k] * tight * Mathf.Clamp01(g / .004f);
                        float down = -fall * (1 - Mathf.Clamp01(g / .02f)) + Mathf.Clamp01(g / .018f) * Mathf.Deg2Rad * (58 * (1 - free) + 15.5f * free); var way = new Vector3(Mathf.Cos(heading) * Mathf.Cos(down), -Mathf.Sin(down), Mathf.Sin(heading) * Mathf.Cos(down)); float loose = Mathf.Clamp01(g / .003f); way = Vector3.Slerp(-fwd[k], way, loose); here += way * step[k];
                        f = -way; var aside = new Vector3(Mathf.Cos(heading + sense * Mathf.PI / 2), 0, Mathf.Sin(heading + sense * Mathf.PI / 2)); var up = Vector3.Slerp(mO[edge], aside, Mathf.Clamp01(g / .014f)); up = (up - f * Vector3.Dot(up, f)).normalized; mAt[k] = here; mF[k] = f; mO[k] = up; mS[k] = Vector3.Cross(f, up);
                    }
                }
                float c = Mathf.Cos(turn), s = Mathf.Sin(turn);
                for (int i = 0; i < rows; i++) for (int k = 0; k < Wide; k++) { var l = local[i * Wide + k]; var p = mAt[i] + mF[i] * l.x + mO[i] * l.y + mS[i] * l.z; to[i * Wide + k] = new Vector3(c * p.x + s * p.z, p.y, c * p.z - s * p.x); }
                return turn * Mathf.Rad2Deg;
            }
        }
        /// The strip as a mesh of its own: 0..1 comes off, and 2 is how it lies when it has fallen.
        internal void Pose(float off)
        {
            var s = GoodsModels.Get("peel"); if (!live) { live = UnityEngine.Object.Instantiate(s.Mesh); live.name = "Peel in hand"; live.MarkDynamic(); at = new Vector3[s.At.Length]; peel.GetComponent<MeshFilter>().sharedMesh = live; }
            if (Mathf.Abs(off - shown) < .0004f) return; shown = off; ribbon ??= new Ribbon(s.At, s.Normal); Turn = ribbon.Hang(Mathf.Clamp01(off), at);
            if (off > 1) for (int i = 0; i < at.Length; i++) at[i] = Vector3.LerpUnclamped(at[i], s.Poses[0][i], Mathf.SmoothStep(0, 1, off - 1)); live.vertices = at; live.RecalculateNormals(); live.RecalculateBounds();
        }
        internal static void Forget() => ribbon = null;
        internal void Loose() { GoodsModels.Show(whole, false); GoodsModels.Show(leaf, false); GoodsModels.Show(segments, false); GoodsModels.Show(peel, true); }
        internal void Dry(float t) { peel.GetPropertyBlock(block); block.SetFloat("_Fade", t); peel.SetPropertyBlock(block); }
        internal void Dispose() { if (live) UnityEngine.Object.Destroy(live); }
    }

    /// Two halves, and the slip between them.
    internal sealed class CookieBody
    {
        internal readonly Transform Root, Left, Right, Slip; internal readonly MeshRenderer Paper; readonly MaterialPropertyBlock block = new();
        internal CookieBody(Transform parent)
        {
            Root = new GameObject("Fortune cookie").transform; Root.SetParent(parent, false); Root.localScale = Vector3.one * GoodsModels.CookieSize; Left = GoodsModels.Part(Root, "Left", GoodsModels.Get("cookie left").Mesh, GoodsModels.Wafer).transform; Right = GoodsModels.Part(Root, "Right", GoodsModels.Get("cookie right").Mesh, GoodsModels.Wafer).transform;
            Paper = GoodsModels.Part(Root, "Slip", GoodsModels.Get("slip").Mesh, GoodsModels.SlipPaper); Slip = Paper.transform; Open(0, 0);
        }
        /// `apart` 0..1: broken and drawn apart; `unrolled` 0..1.
        internal void Open(float apart, float unrolled, Texture words = null)
        {
            float a = apart * apart * (3 - 2 * apart);
            Left.localPosition = new Vector3(-.034f * a, -.010f * a, 0); Left.localRotation = Quaternion.Euler(0, 0, 34 * a); Right.localPosition = new Vector3(.034f * a, -.010f * a, 0); Right.localRotation = Quaternion.Euler(0, 0, -34 * a);
            GoodsModels.Show(Slip, apart > .04f); Slip.localPosition = new Vector3(0, Mathf.Lerp(-.004f, .030f, Mathf.Clamp01(unrolled * 1.4f)), Mathf.Lerp(0, -.012f, unrolled)); Slip.localScale = Vector3.one * Mathf.Lerp(.50f, 1.02f, Mathf.Clamp01(unrolled * 1.6f));
            Paper.GetPropertyBlock(block); block.SetFloat("_Open", unrolled); block.SetFloat("_Sway", unrolled); if (words) block.SetTexture("_MainTex", words); Paper.SetPropertyBlock(block);
        }
    }

    /// Sugar and its stick.
    internal sealed class LollipopBody
    {
        internal readonly Transform Root; readonly MeshRenderer sugar; readonly MaterialPropertyBlock block = new();
        internal LollipopBody(Transform parent, bool amber)
        {
            Root = new GameObject("Rooster lollipop").transform; Root.SetParent(parent, false); Root.localScale = Vector3.one * GoodsModels.Size; GoodsModels.Part(Root, "Stick", GoodsModels.Get("stick").Mesh, GoodsModels.Wood);
            sugar = GoodsModels.Part(Root, "Sugar", GoodsModels.Get("rooster").Mesh, amber ? GoodsModels.Amber : GoodsModels.Red); sugar.shadowCastingMode = ShadowCastingMode.Off; Licked(0, 0);
        }
        internal void Far(bool on) => GoodsModels.Mesh(sugar, GoodsModels.Get(on ? "rooster far" : "rooster").Mesh);
        internal void Licked(float worn, float wet) { sugar.GetPropertyBlock(block); block.SetFloat("_Worn", worn); block.SetFloat("_Wet", wet); sugar.SetPropertyBlock(block); }
        internal void Gone() => GoodsModels.Show(sugar, false);
        internal bool HasSugar => sugar.gameObject.activeSelf;
    }

    /// One ring of the string.
    internal static class SushkaBody
    {
        static readonly int Shift = Shader.PropertyToID("_Shift"); static readonly MaterialPropertyBlock block = new();
        internal const float Size = 1.5f;
        internal static MeshRenderer Make(Transform parent, int k)
        {
            var r = GoodsModels.Part(parent, "Sushka", GoodsModels.Get(k % 2 == 0 ? "sushka" : "sushka two").Mesh, GoodsModels.Sushka); block.Clear(); block.SetFloat(Shift, k * 1.37f); r.SetPropertyBlock(block); r.transform.localScale = Vector3.one * Size; return r;
        }
        internal static void Far(MeshRenderer r, int k, bool on) => GoodsModels.Mesh(r, GoodsModels.Get(on ? "sushka far" : k % 2 == 0 ? "sushka" : "sushka two").Mesh);
    }

    /// The bag with what is left in it.
    internal sealed class ChestnutsBody
    {
        internal const int Whole = 6; internal const float Rim = .055f;
        internal readonly Transform Root; readonly MeshRenderer bag, nuts; readonly MaterialPropertyBlock block = new(); bool far; int left = -1;
        internal ChestnutsBody(Transform parent)
        {
            Root = new GameObject("Chestnuts").transform; Root.SetParent(parent, false); Root.localScale = Vector3.one * GoodsModels.Size; bag = GoodsModels.Part(Root, "Bag", GoodsModels.Get("paper cone").Mesh, GoodsModels.Bag); nuts = GoodsModels.Part(Root, "Nuts", null, GoodsModels.Nut); Left(Whole); Warm(1);
        }
        // Three lie on top and show their cuts, two are half hidden, one deep in the cone; the topmost goes first.
        static readonly (Vector3 at, Vector3 turn, float size)[] Lie =
        {
            // (The cut looks along +z: turned up and towards whoever holds the bag.)
            (new Vector3(0, .002f, 0), new Vector3(-100, 40, 10), 1.0f), (new Vector3(.003f, .025f, .002f), new Vector3(-118, 70, 40), 1.06f), (new Vector3(-.016f, .042f, .012f), new Vector3(-108, 46, 25), 1.08f),
            (new Vector3(.017f, .044f, .011f), new Vector3(-112, -38, -35), 1.10f), (new Vector3(-.001f, .043f, -.019f), new Vector3(-140, 12, 80), 1.08f), (new Vector3(.001f, .062f, .001f), new Vector3(-124, -8, 16), 1.12f),
        };
        internal static Vector3 Top(int left) => Lie[Mathf.Clamp(left - 1, 0, Whole - 1)].at;
        internal void Far(bool on) { if (on == far) return; far = on; int n = left; left = -1; Left(n); }
        internal void Left(int n)
        {
            if (n == left) return; left = n; GoodsModels.Show(nuts, n > 0); if (n <= 0) return; var places = new List<Matrix4x4>(); for (int k = 0; k < n && k < Whole; k++) places.Add(Matrix4x4.TRS(Lie[k].at, Quaternion.Euler(Lie[k].turn), Vector3.one * Lie[k].size));
            GoodsModels.Mesh(nuts, GoodsModels.Set("nuts " + n + (far ? " far" : ""), far ? "chestnut far" : "chestnut", places));
        }
        internal void Warm(float heat)
        {
            bag.GetPropertyBlock(block); block.SetVector("_Glow", new Vector4(1, .36f, .08f, .34f * heat)); block.SetFloat("_Ember", .28f + .05f * left); bag.SetPropertyBlock(block);
            nuts.GetPropertyBlock(block); block.SetFloat("_Heat", heat); nuts.SetPropertyBlock(block);
        }
    }
}
