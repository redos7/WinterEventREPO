using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The small change of the treats: mist, juice, crumbs, steam, notes; pieces on their way to a mouth; what falls and lies a while;
    // stains; and the words on a cookie's slip. One pool of each for the whole hall.
    internal sealed partial class GoodsStage
    {
        internal enum Bit { Mist, Juice, Crumb, Sugar, Steam, Note, Spark, Zed, Heart, Petal }
        readonly Dictionary<Bit, ParticleSystem> bits = new(); Transform loose;
        internal Transform Loose { get { if (!loose) { loose = new GameObject("Goods lying about").transform; loose.SetParent(transform, false); } return loose; } }
        /// For the checks: how many of each were thrown.
        internal static readonly Dictionary<Bit, int> Thrown = new();

        static Texture2D Drawn(string name, int n, Func<float, float, float> alpha)
        {
            var t = GoodsArt.Own(new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Goods " + name, wrapMode = TextureWrapMode.Clamp }); var p = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) p[y * n + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(alpha((x + .5f) / n * 2 - 1, (y + .5f) / n * 2 - 1))));
            t.SetPixels32(p); t.Apply(true, true); return t;
        }
        static float Dot(float x, float y, float cx, float cy, float rx, float ry, float lean = 0) { float c = Mathf.Cos(lean), s = Mathf.Sin(lean); x -= cx; y -= cy; float a = (x * c + y * s) / rx, b = (y * c - x * s) / ry; return Mathf.Clamp01((1 - Mathf.Sqrt(a * a + b * b)) * 9); }
        /// How far from the edge of a heart whose point is at nought and which is one high (less than nothing: within).
        static float Heart(float x, float y)
        {
            x = Mathf.Abs(x); if (x + y > 1) return Mathf.Sqrt((x - .25f) * (x - .25f) + (y - .75f) * (y - .75f)) - Mathf.Sqrt(2) / 4; float m = .5f * Mathf.Max(x + y, 0);
            return Mathf.Sqrt(Mathf.Min(x * x + (y - 1) * (y - 1), (x - m) * (x - m) + (y - m) * (y - m))) * Mathf.Sign(x - y);
        }
        ParticleSystem Pool(Bit kind)
        {
            if (bits.TryGetValue(kind, out var ps) && ps) return ps; ps = FestiveEffects.Layer(transform, "Goods " + kind, kind == Bit.Steam ? 260 : 320); var m = ps.main; var r = ps.GetComponent<ParticleSystemRenderer>();
            var paint = new Material(Shader.Find("Sprites/Default")); GoodsArt.Own(paint);
            paint.mainTexture = kind switch
            {
                Bit.Steam => Drawn("steam", 64, (x, y) => { float d = Mathf.Sqrt(x * x + y * y); float n = Mathf.PerlinNoise(x * 2.1f + 5, y * 2.1f + 9) * .65f + Mathf.PerlinNoise(x * 4.7f + 1, y * 4.7f + 3) * .35f; return Mathf.SmoothStep(0, 1, 1 - d) * Mathf.Clamp01(n * 1.9f - .35f) * .8f; }),
                Bit.Note => Drawn("note", 64, (x, y) => Mathf.Max(Dot(x, y, -.22f, -.52f, .30f, .21f, .35f), Mathf.Max(Mathf.Abs(x - .04f) < .045f && y > -.5f && y < .72f ? 1 : 0, Mathf.Max(0, y > .18f && y < .72f && x > .04f && x < .08f + .42f * Mathf.Sin((.72f - y) * 3.4f) && x > .42f * Mathf.Sin((.72f - y) * 3.4f) - .10f ? 1 : 0)))),
                // (The letter fills two thirds of its picture: round it lies its own soft light.)
                Bit.Zed => Drawn("zed", 96, (x, y) => { x *= 1.5f; y *= 1.5f; float bar = Mathf.Min(.15f - Mathf.Abs(Mathf.Abs(y) - .62f), .66f - Mathf.Abs(x)), line = Mathf.Min(.16f - Mathf.Abs(x - y * .78f) * .79f, Mathf.Min(.74f - Mathf.Abs(y), .66f - Mathf.Abs(x))), far = Mathf.Max(bar, line); return Mathf.Clamp01(far * 14 + .5f) + .42f * Mathf.Exp(Mathf.Min(0, far) * 5.5f) * Mathf.Clamp01((1.5f - Mathf.Max(Mathf.Abs(x), Mathf.Abs(y))) * 3); }),
                // (A heart of a neon tube: the line, and a breath of light within.)
                Bit.Heart => Drawn("heart", 96, (x, y) => { float d = Heart(x * .86f, y * .86f + .54f); return Mathf.Clamp01((.088f - Mathf.Abs(d + .060f)) * 22) + .46f * Mathf.Exp(-Mathf.Abs(d + .060f) * 7) * Mathf.Clamp01((1 - Mathf.Max(Mathf.Abs(x), Mathf.Abs(y))) * 6) + (d < 0 ? .42f : 0); }),
                Bit.Petal => Drawn("petal", 64, (x, y) => { float w = .62f * Mathf.Sqrt(Mathf.Max(0, 1 - y * y)) * (.72f + .28f * y); return (w - Mathf.Abs(x)) * 12 * (.80f + .20f * Mathf.Abs(x)); }),
                Bit.Spark => Drawn("spark", 32, (x, y) => { float d = x * x + y * y; return Mathf.Exp(-d * 9) + .35f * Mathf.Exp(-d * 2.6f) * (1 - d); }),
                Bit.Crumb or Bit.Sugar => Drawn("crumb", 32, (x, y) => { float a = Mathf.Atan2(y, x), d = Mathf.Sqrt(x * x + y * y); return (.72f + .13f * Mathf.Sin(a * 3 + 1) + .09f * Mathf.Sin(a * 5) - d) * 12; }),
                _ => Drawn("drop", 32, (x, y) => (1 - Mathf.Sqrt(x * x + y * y)) * 4),
            };
            r.sharedMaterial = paint; var fade = ps.colorOverLifetime; fade.enabled = true; var g = new Gradient(); bool soft = kind is Bit.Steam or Bit.Mist or Bit.Note or Bit.Zed or Bit.Heart or Bit.Petal;
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(soft ? 0 : 1, 0), new GradientAlphaKey(1, soft ? .16f : .05f), new GradientAlphaKey(soft ? .5f : 1, .62f), new GradientAlphaKey(0, 1) }); fade.color = g;
            m.gravityModifier = kind switch { Bit.Steam => -.022f, Bit.Mist => .035f, Bit.Note or Bit.Zed or Bit.Heart => -.03f, Bit.Petal => .018f, Bit.Spark => .22f, _ => 1 };
            var size = ps.sizeOverLifetime; size.enabled = kind is Bit.Steam or Bit.Mist; if (size.enabled) size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .35f), new Keyframe(1, kind == Bit.Steam ? 1.5f : 1.2f)));
            if (soft || kind == Bit.Spark) { var n = ps.noise; n.enabled = true; n.quality = ParticleSystemNoiseQuality.Low; n.frequency = 1.4f; n.strength = kind == Bit.Steam ? .05f : .10f; n.scrollSpeed = .3f; n.damping = true; }
            if (kind is Bit.Juice or Bit.Spark) { r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 1; r.velocityScale = .035f; }
            // What is heavy falls on what is really there, and lies.
            if (kind is Bit.Crumb or Bit.Sugar) { var c = ps.collision; c.enabled = true; c.type = ParticleSystemCollisionType.World; c.mode = ParticleSystemCollisionMode.Collision3D; c.quality = ParticleSystemCollisionQuality.Medium; c.bounce = new ParticleSystem.MinMaxCurve(.12f, .34f); c.dampen = .55f; c.radiusScale = .4f; c.maxCollisionShapes = 32; }
            return bits[kind] = ps;
        }
        static Vector3 Any => UnityEngine.Random.insideUnitSphere;
        internal void Throw(Bit kind, Vector3 at, Vector3 way, float spread, int count, Color32 colour, float size, float life, Vector3 carried = default)
        {
            var eye = Camera.main; if (eye && (eye.transform.position - at).sqrMagnitude > 18 * 18) return; var ps = Pool(kind); Thrown[kind] = (Thrown.TryGetValue(kind, out int had) ? had : 0) + count;
            for (int k = 0; k < count; k++)
            {
                float v = UnityEngine.Random.Range(.65f, 1.25f); var c = colour; float tone = UnityEngine.Random.Range(.78f, 1.1f); c.r = (byte)Mathf.Min(255, c.r * tone); c.g = (byte)Mathf.Min(255, c.g * tone); c.b = (byte)Mathf.Min(255, c.b * tone);
                ps.Emit(new ParticleSystem.EmitParams { position = at + Any * size * .6f, velocity = way * v + Any * spread + carried, startSize = size * (kind is Bit.Zed or Bit.Heart ? UnityEngine.Random.Range(.88f, 1.12f) : UnityEngine.Random.Range(.55f, 1.3f)), startLifetime = life * UnityEngine.Random.Range(.7f, 1.2f), startColor = c, rotation = UnityEngine.Random.Range(kind is Bit.Note or Bit.Zed or Bit.Heart ? -18 : 0, kind is Bit.Note or Bit.Zed or Bit.Heart ? 18 : 360f), applyShapeToPosition = false }, 1);
            }
        }

        // ---- pieces on their way
        /// A piece out of somebody's hand to a mouth: taken up in an arc, bitten twice. `bite` is told each time, from where.
        internal void Eat(GameObject piece, int eater, float reach, Action<int, Vector3> bite, float delay = 0) { piece.transform.SetParent(Loose, true); StartCoroutine(Eating(piece, eater, reach, bite, delay)); }
        IEnumerator Eating(GameObject piece, int eater, float reach, Action<int, Vector3> bite, float delay)
        {
            for (float t = 0; t < delay; t += Time.unscaledDeltaTime) yield return null; if (!piece) yield break;
            var from = piece.transform.position; var turn = piece.transform.rotation; var whole = piece.transform.localScale; Vector3 mouth = from;
            for (float t = 0; t < 1 && piece; t += Time.unscaledDeltaTime / reach)
            {
                if (Pose(eater, out var h)) mouth = h.Lips; float e = t * t * (3 - 2 * t); var over = Vector3.up * (Mathf.Sin(e * Mathf.PI) * Mathf.Min(.07f, (mouth - from).magnitude * .25f));
                piece.transform.position = Vector3.LerpUnclamped(from, mouth, e) + over; piece.transform.rotation = Quaternion.Slerp(turn, h.Face * Quaternion.Euler(0, 90, 30), e); yield return null;
            }
            for (int k = 0; k < 2 && piece; k++)
            {
                bite?.Invoke(k, mouth); var now = piece.transform.localScale; var next = k == 0 ? whole * .58f : Vector3.zero;
                for (float t = 0; t < 1 && piece; t += Time.unscaledDeltaTime / (k == 0 ? .30f : .12f)) { if (Pose(eater, out var h)) { mouth = h.Lips; piece.transform.position = mouth + h.Face * new Vector3(0, -.008f * Mathf.Sin(t * Mathf.PI), .012f * (1 - k)); } piece.transform.localScale = Vector3.Lerp(now, next, Mathf.Clamp01(t * 4)); yield return null; }
            }
            if (piece) Destroy(piece);
        }
        /// Something that falls, turns over, comes to lie on the ground, and after `life` seconds is gone (it shrinks into it).
        internal void Fall(GameObject go, Vector3 speed, Vector3 spin, float life, float height, Action<float> lying = null, Action landed = null, float flutter = 0) { go.transform.SetParent(Loose, true); StartCoroutine(Falling(go, speed, spin, life, height, lying, landed, flutter)); }
        IEnumerator Falling(GameObject go, Vector3 v, Vector3 spin, float life, float height, Action<float> lying, Action landed, float flutter)
        {
            var at = go.transform.position; var scale = go.transform.localScale; float began = Time.unscaledTime; float floor = Floor(at, out var up); bool down = false; var rest = Quaternion.identity; float seen = UnityEngine.Random.value * 6;
            while (go)
            {
                float dt = Mathf.Min(.04f, Time.unscaledDeltaTime), age = Time.unscaledTime - began;
                if (!down)
                {
                    v += Vector3.down * ((flutter > 0 ? 1.5f : 9.81f) * dt); if (flutter > 0) { v *= 1 - 1.7f * dt; v += new Vector3(Mathf.Sin(age * 4.1f + seen), 0, Mathf.Cos(age * 3.3f + seen)) * (flutter * dt); }
                    at += v * dt; go.transform.rotation = Quaternion.Euler((flutter > 0 ? new Vector3(Mathf.Sin(age * 4.1f + seen) * 90, spin.y, Mathf.Cos(age * 3.3f) * 60) : spin) * dt) * go.transform.rotation;
                    if (Time.frameCount % 4 == 0) floor = Floor(at, out up);
                    if (at.y <= floor + height)
                    {
                        at.y = floor + height; if (v.y < -1.3f && flutter <= 0) { v = new Vector3(v.x * .45f, -v.y * .26f, v.z * .45f); spin *= .5f; }
                        else { down = true; began = Time.unscaledTime; var f = Vector3.ProjectOnPlane(go.transform.forward, up); rest = Quaternion.LookRotation(f.sqrMagnitude > .01f ? f : Vector3.Cross(up, Vector3.right), up); landed?.Invoke(); }
                    }
                }
                else
                {
                    go.transform.rotation = Quaternion.Slerp(go.transform.rotation, rest, dt * 14); lying?.Invoke(age); float out_ = Mathf.Clamp01((age - life) / .7f); if (out_ > 0) { go.transform.localScale = scale * (1 - out_ * out_); at.y -= dt * .01f; }
                    if (out_ >= 1) break;
                }
                go.transform.position = at; yield return null;
            }
            if (go) Destroy(go);
        }
        static readonly RaycastHit[] under = new RaycastHit[8];
        /// The ground under a place, passing over guests and what they carry.
        internal static float Floor(Vector3 at, out Vector3 up)
        {
            up = Vector3.up; float best = at.y - 4; int n = Physics.RaycastNonAlloc(at + Vector3.up * .25f, Vector3.down, under, 5, ~0, QueryTriggerInteraction.Ignore); bool any = false;
            for (int k = 0; k < n; k++) { var h = under[k]; if (h.rigidbody && !h.rigidbody.isKinematic || h.collider.GetComponentInParent<PlayerAvatar>() || h.collider.GetComponentInParent<PlayerController>() || h.collider.GetComponentInParent<NativeGuestView>()) continue; if (!any || h.point.y > best) { best = h.point.y; up = h.normal.y > .5f ? h.normal : Vector3.up; any = true; } }
            return best;
        }
        /// Juice where a fruit burst: wet, then dry, then gone.
        internal void Stain(Vector3 at, Vector3 normal, float size, float seconds, uint seed)
        {
            var mesh = GoodsArt.Mesh("stain quad", () => { var m = new Mesh { vertices = new[] { new Vector3(-.5f, 0, -.5f), new Vector3(.5f, 0, -.5f), new Vector3(-.5f, 0, .5f), new Vector3(.5f, 0, .5f) }, normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up }, uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one }, triangles = new[] { 0, 2, 1, 1, 2, 3 } }; m.RecalculateBounds(); return m; });
            var r = GoodsModels.Part(Loose, "Juice", mesh, GoodsModels.Stain); r.shadowCastingMode = ShadowCastingMode.Off; var up = normal.sqrMagnitude > .1f ? normal.normalized : Vector3.up;
            r.transform.SetPositionAndRotation(at + up * .006f, Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0, seed * 97 % 360, 0)); StartCoroutine(Drying(r, size, seconds, new Vector4(seed & 1, seed >> 1 & 1)));
        }
        IEnumerator Drying(MeshRenderer r, float size, float seconds, Vector4 tile)
        {
            var block = new MaterialPropertyBlock(); float began = Time.unscaledTime; block.SetVector("_Tile", tile);
            while (r) { float t = (Time.unscaledTime - began) / seconds; if (t >= 1) break; r.transform.localScale = Vector3.one * (size * (1 - Mathf.Exp(-t * seconds * 16))); block.SetFloat("_Dry", Mathf.Clamp01(t * 1.5f)); block.SetFloat("_Fade", Mathf.Clamp01((t - .72f) / .28f)); r.SetPropertyBlock(block); yield return null; }
            if (r) Destroy(r.gameObject);
        }

        /// Two lines of about the same length, parted at a space.
        static string Halved(string s)
        {
            if (s.Length < 26) return s; int best = -1; for (int i = 1; i < s.Length - 1; i++) if (s[i] == ' ' && (best < 0 || Mathf.Abs(i - s.Length * .5f) < Mathf.Abs(best - s.Length * .5f))) best = i; return best < 0 ? s : s.Substring(0, best) + "\n" + s.Substring(best + 1);
        }
        // ---- the words on a slip, set once for each fortune
        readonly Dictionary<uint, RenderTexture> slips = new();
        internal Texture Slip(uint fortune)
        {
            if (slips.TryGetValue(fortune, out var rt) && rt && rt.IsCreated()) return rt; const int Layer = 30, W = 1024, H = 206; if (!rt) { if (slips.Count > 24) { foreach (var old in slips.Values) if (old) { old.Release(); Destroy(old); } slips.Clear(); } rt = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32) { name = "Fortune", useMipMap = true, autoGenerateMips = true, anisoLevel = 6, wrapMode = TextureWrapMode.Clamp }; }
            var desk = new GameObject("Slip desk"); desk.transform.position = Vector3.down * 460; var active = RenderTexture.active;
            try
            {
                var cam = desk.AddComponent<Camera>(); cam.enabled = false; cam.orthographic = true; cam.orthographicSize = 1; cam.aspect = W / (float)H; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.955f, .925f, .845f, 1); cam.cullingMask = 1 << Layer; cam.nearClipPlane = .1f; cam.farClipPlane = 5; cam.allowHDR = false;
                var prompt = ItemInfoUI.instance ? ItemInfoUI.instance.GetComponent<TextMeshProUGUI>() : null; var font = DjHud.Alphabet(prompt ? prompt.font : null); float wide = 2f * W / H;
                TextMeshPro Text(string s, float size, Vector2 at, Vector2 box, Color c) { var t = new GameObject("Words") { layer = Layer }.AddComponent<TextMeshPro>(); t.transform.SetParent(desk.transform, false); t.transform.localPosition = new Vector3(at.x, at.y, 2); if (font) t.font = font; t.rectTransform.sizeDelta = box; t.alignment = TextAlignmentOptions.Center; t.enableAutoSizing = true; t.fontSizeMin = 2; t.fontSizeMax = size; t.textWrappingMode = TextWrappingModes.NoWrap; t.lineSpacing = -12; t.color = c; t.text = s; t.ForceMeshUpdate(true, true); return t; }
                Text(Halved(GoodsFortunes.Text(fortune)), 9f, new Vector2(0, 0), new Vector2(wide - 1.25f, 1.72f), new Color(.34f, .06f, .07f, 1)); foreach (int side in new[] { -1, 1 }) Text("*", 9, new Vector2(side * (wide * .5f - .30f), -.18f), new Vector2(.5f, 1.2f), new Color(.70f, .46f, .16f, 1));
                cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
            }
            finally { RenderTexture.active = active; DestroyImmediate(desk); }
            slips[fortune] = rt; return rt;
        }
        void ClearBits()
        {
            StopAllCoroutines(); if (loose) Destroy(loose.gameObject); loose = null; foreach (var ps in bits.Values) if (ps) ps.Clear();
        }
        void DropBits() { foreach (var s in slips.Values) if (s) { s.Release(); Destroy(s); } slips.Clear(); bits.Clear(); }
    }
}
