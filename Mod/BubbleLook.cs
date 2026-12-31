using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // Soap bubbles. A tap blows a string of small ones, a long breath one big one. Under the sky the frost takes them as they
    // float: they freeze from below, sink, and break on the snow or stand there for a while; in the hall they stay wet, wander
    // and burst. Where each is at a moment follows from who blew it, where and when: the same for everybody.
    internal sealed class BubbleFlight
    {
        internal const int Small = 9; internal const float Lead = .34f; // seconds from the key to the breath
        static readonly int State = Shader.PropertyToID("_State"), Kind = Shader.PropertyToID("_Kind"), T = Shader.PropertyToID("_T"), Inside = Shader.PropertyToID("_Inside");
        static Mesh round, shards, roundSmall, shardsSmall; static readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        internal static Mesh Round => round ? round : round = Ball(34, 22, false); static Mesh Shards => shards ? shards : shards = Ball(30, 18, true);
        // (A small one is never larger on the screen than a coin.)
        static Mesh RoundSmall => roundSmall ? roundSmall : roundSmall = Ball(16, 11, false); static Mesh ShardsSmall => shardsSmall ? shardsSmall : shardsSmall = Ball(16, 11, true);
        internal static Material Skin(bool inside) => ShowArt.Paint("FrostBubble", inside ? "bubble in the hall" : "bubble", m => { m.SetTexture("_Frost", ShowArt.Sheet("frost.jpg", true)); m.SetFloat(Inside, inside ? 1 : 0); m.enableInstancing = true; if (inside && BaubleLook.Hall) m.SetTexture("_Hall", BaubleLook.Hall); });
        static Mesh Ball(int wide, int tall, bool pieces)
        {
            var at = new List<Vector3>(); var uv = new List<Vector2>(); var of = new List<Vector4>(); var tri = new List<int>(); Vector3 P(int i, int j) { float a = i * 2 * Mathf.PI / wide, b = j * Mathf.PI / tall; return new Vector3(Mathf.Sin(b) * Mathf.Cos(a), -Mathf.Cos(b), Mathf.Sin(b) * Mathf.Sin(a)); }
            if (!pieces) { for (int j = 0; j <= tall; j++) for (int i = 0; i <= wide; i++) { at.Add(P(i, j)); uv.Add(new Vector2(i / (float)wide, j / (float)tall)); of.Add(Vector4.zero); } for (int j = 0; j < tall; j++) for (int i = 0; i < wide; i++) { int a = j * (wide + 1) + i, b = a + wide + 1; tri.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); } }
            else
            {
                // Some fifty plates of uneven size: each small face belongs to the nearest of the scattered middles.
                const int n = 52; var mid = new Vector3[n]; for (int k = 0; k < n; k++) { float y = 1 - 2 * (k + .5f) / n, a = k * 2.39996f + ShowArt.Hash(k * 3.1f) * .9f, r = Mathf.Sqrt(1 - y * y); mid[k] = new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a)); }
                for (int j = 0; j < tall; j++) for (int i = 0; i < wide; i++) foreach (var c in new[] { new[] { (i, j), (i, j + 1), (i + 1, j) }, new[] { (i + 1, j), (i, j + 1), (i + 1, j + 1) } }) { var m = (P(c[0].Item1, c[0].Item2) + P(c[1].Item1, c[1].Item2) + P(c[2].Item1, c[2].Item2)) / 3; int best = 0; float d = 9; for (int k = 0; k < n; k++) { float e = (mid[k] - m).sqrMagnitude; if (e < d) { d = e; best = k; } } foreach (var (x, y) in c) { tri.Add(at.Count); at.Add(P(x, y)); uv.Add(new Vector2(x / (float)wide, y / (float)tall)); of.Add(new Vector4(mid[best].x, mid[best].y, mid[best].z, ShowArt.Hash(best * 1.7f + 5))); } }
            }
            var mesh = new Mesh { name = pieces ? "Bubble in pieces" : "Bubble" }; mesh.SetVertices(at); mesh.SetNormals(at); mesh.SetUVs(0, uv); mesh.SetUVs(1, of); mesh.SetTriangles(tri, 0); mesh.bounds = new Bounds(Vector3.zero, Vector3.one * (pieces ? 12 : 2.6f)); return mesh;
        }

        /// The same plates for something else that breaks (a bauble).
        internal static MeshRenderer Pieces(Transform parent, Material paint) { var go = new GameObject("Shards"); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = Shards; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = paint; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.localBounds = new Bounds(Vector3.zero, Vector3.one * 40); return r; }
        /// Ground under a point: its height. False: none.
        internal delegate bool Ground(Vector3 over, out float height);
        internal struct One { internal float Born, Size, Land, End; internal bool Whole; internal float PopAt, Floor; }
        internal readonly GameObject Root; readonly MeshRenderer[] drawn; readonly MeshFilter[] shape; internal readonly One[] All; readonly Vector3 from, way; readonly float seed; readonly bool cold, big; readonly bool[] broke, touched;
        /// Told as each breaks: where, how large, ice or water, whether it only came to stand.
        internal System.Action<int, Vector3, float, bool, bool> Broke;
        internal BubbleFlight(Transform parent, Vector3 from, Vector3 way, float seed, bool cold, float big, Vector3 wind, Ground ground)
        {
            this.from = from; this.way = way.normalized; this.seed = seed; this.cold = cold; this.big = big > 0; int n = big > 0 ? 1 : Small; Root = new GameObject("Bubbles"); Root.transform.SetParent(parent, false); Root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); // (its places are the world's, the hall does not stand at the middle of it)
            drawn = new MeshRenderer[n]; shape = new MeshFilter[n]; All = new One[n]; broke = new bool[n]; touched = new bool[n];
            for (int k = 0; k < n; k++)
            {
                float r = H(k, 1), q = H(k, 2); var o = new One { Born = big > 0 ? 0 : Lead + .10f + k * .125f + .05f * r, Size = big > 0 ? Mathf.Lerp(.060f, .165f, big) : Mathf.Lerp(.018f, .046f, r * r), PopAt = float.MaxValue, Land = float.MaxValue, Floor = -99 };
                float most = cold ? 34 : big > 0 ? 9 + 3 * q : 4 + 4 * q; o.End = most;
                // Where it comes down, felt out once: the ground under its way, every tenth of a second.
                float height = 0; bool have = false; Vector3 last = Vector3.one * 999; for (float t = .3f; t < 26 && o.Land > 1e6f; t += .1f) { var p = Way(k, t, o.Size, wind); if ((new Vector2(p.x - last.x, p.z - last.z)).sqrMagnitude > .04f) { have = ground(p, out height); last = p; } if (have && p.y - o.Size * .97f <= height) { o.Land = t; o.Floor = height; } }
                if (o.Land < most) { o.Whole = cold && Frozen(k, o.Land) > .97f && q < (big > 0 ? .62f : .42f); o.End = o.Whole ? Mathf.Min(o.Land + 11 + 12 * r, 38) : o.Land; }
                All[k] = o; var go = new GameObject("Bubble"); go.transform.SetParent(Root.transform, false); go.layer = Root.layer; shape[k] = go.AddComponent<MeshFilter>(); shape[k].sharedMesh = big > 0 ? Round : RoundSmall; var m = drawn[k] = go.AddComponent<MeshRenderer>(); m.sharedMaterial = Skin(!cold); m.shadowCastingMode = ShadowCastingMode.Off; m.receiveShadows = false; m.lightProbeUsage = LightProbeUsage.Off; m.reflectionProbeUsage = ReflectionProbeUsage.Off; m.enabled = false;
            }
        }
        float H(int k, int i) => ShowArt.Hash(seed * 91.7f + k * 12.31f + i * 5.17f);
        /// How far one is frozen, seconds after it left the ring: small ones quickly, a big one slowly enough to watch.
        internal float Frozen(int k, float t) => !cold ? 0 : big ? Mathf.Clamp01((t - 1.1f) / 4.4f) : Mathf.Clamp01((t - .7f - .9f * H(k, 3)) / 1.7f);
        Vector3 Way(int k, float t, float size, Vector3 wind)
        {
            float drag = big ? 1.1f : 1.9f, run = (1 - Mathf.Exp(-drag * t)) / drag; var aside = new Vector3(H(k, 4) - .5f, H(k, 5) - .5f, H(k, 6) - .5f); var v = (way + aside * (big ? .05f : .42f)) * (big ? .75f : 1.7f + 1.1f * H(k, 7)); var p = from + v * run + new Vector3(wind.x, 0, wind.z) * (.42f * (t - run));
            p.y += .20f * (1 - Mathf.Exp(-t * .9f)) - (.055f + 1.1f * size) * t; float mid = big ? 4.2f : 1.7f + .9f * H(k, 3), s = Mathf.Max(0, t - mid); if (cold) p.y -= .62f * (s - 1.1f * (1 - Mathf.Exp(-s / 1.1f))); // ice is heavier than the breath in it
            float loose = 1 - Frozen(k, t) * .7f; p += new Vector3(Mathf.Sin(t * 1.7f + k * 2.1f + seed * 30), .7f * Mathf.Sin(t * 1.23f + k), Mathf.Cos(t * 1.45f + k * 1.3f + seed * 20)) * ((big ? .035f : .028f) * loose * Mathf.Min(1, t)); return p;
        }
        internal bool Over(float age) { foreach (var o in All) if (age - o.Born < Mathf.Min(o.End, o.PopAt) + 4) return false; return true; }
        /// Where one is now and how large; false: not there (not blown yet, broken).
        internal bool Where(int k, float age, Vector3 wind, out Vector3 at, out float size) { var o = All[k]; float t = age - o.Born; size = o.Size; at = default; if (t < 0 || t >= Mathf.Min(o.End, o.PopAt)) return false; at = Way(k, Mathf.Min(t, o.Land), o.Size, wind); if (t > o.Land) at.y = o.Floor + o.Size * .95f; return true; }
        internal void Pop(int k, float age) { if ((uint)k < All.Length && All[k].PopAt > 1e6f) All[k].PopAt = Mathf.Max(0, age - All[k].Born); }

        internal void Draw(float clock, float age, Vector3 wind, Vector3 eye, bool heard)
        {
            for (int k = 0; k < All.Length; k++)
            {
                var o = All[k]; float t = age - o.Born, end = Mathf.Min(o.End, o.PopAt); var m = drawn[k]; bool there = t >= 0 && t < end + (cold ? 4.6f : .7f); if (m.enabled != there) m.enabled = there; if (!there) continue;
                float at = Mathf.Min(t, Mathf.Min(end, o.Land)), ice = Frozen(k, at), grown = big ? 1 : ShowArt.Ease(t / .16f); bool gone = t >= end; var p = Way(k, at, o.Size, wind); if (at >= o.Land) p.y = o.Floor + o.Size * .95f;
                if (at >= o.Land && !touched[k]) { touched[k] = true; if (o.Whole && heard && t - o.Land < .5f) Broke?.Invoke(k, p, o.Size, true, true); }
                if (gone && !broke[k]) { broke[k] = true; shape[k].sharedMesh = big ? Shards : ShardsSmall; m.localBounds = new Bounds(Vector3.zero, Vector3.one * 14); if (heard && t - end < .5f) Broke?.Invoke(k, p, o.Size, ice > .5f, false); }
                float stop = 1 - ShowArt.Span(.55f, 1, ice), turn = 25 * (H(k, 8) - .5f) * at; m.transform.localPosition = p; m.transform.localRotation = Quaternion.Euler(0, turn, 0); m.transform.localScale = Vector3.one * (o.Size * grown);
                float shaken = big ? 1 + 1.7f * Mathf.Exp(-t * 1.3f) : 1.2f + 1.5f * Mathf.Exp(-t * 2.4f); block.Clear(); block.SetVector(State, new Vector4(ice, gone ? t - end : -1, H(k, 9), shaken * stop)); block.SetVector(Kind, new Vector4(0, 0, p.y - (o.Floor > -90 ? o.Floor : p.y - 1.6f), 0)); block.SetFloat(T, clock); m.SetPropertyBlock(block);
            }
        }
        internal void Drop() { if (Root) { Root.SetActive(false); Object.Destroy(Root); } }
    }

    /// The flask and the ring on its stem: the ring is dipped, comes up to the mouth, a breath, and back it goes.
    internal sealed class BubbleWand
    {
        internal const float Greedy = 2.9f; // a breath longer than this bursts what it blows
        internal readonly GameObject Root; readonly Transform flask, ring; readonly MeshRenderer film, growing; readonly MaterialPropertyBlock block = new MaterialPropertyBlock(); readonly bool cold; float up; internal Vector3 Mouth { get; private set; }
        internal BubbleWand(Transform parent, bool cold)
        {
            this.cold = cold; Root = new GameObject("Soap bubbles"); Root.transform.SetParent(parent, false); Root.layer = parent ? parent.gameObject.layer : 0; flask = new GameObject("Flask").transform; flask.SetParent(Root.transform, false); ShowArt.Part(flask, "Glass", "B flask", ShowArt.Solids("bubbles", "B flask")); ring = new GameObject("Ring").transform; ring.SetParent(Root.transform, false); ShowArt.Part(ring, "Gold", "B wand", ShowArt.Solids("bubbles", "B wand"));
            film = ShowArt.Glow(ring, "Film", "B film", BubbleFlight.Skin(!cold), new Bounds(Vector3.zero, Vector3.one * .05f)); var go = new GameObject("Growing"); go.transform.SetParent(ring, false); go.AddComponent<MeshFilter>().sharedMesh = BubbleFlight.Round; growing = go.AddComponent<MeshRenderer>(); growing.sharedMaterial = BubbleFlight.Skin(!cold); growing.shadowCastingMode = ShadowCastingMode.Off; growing.receiveShadows = false; growing.enabled = false;
        }
        internal static float Swelling(float held) => ShowArt.Ease((held - BubbleFlight.Lead) / (Greedy - BubbleFlight.Lead));
        internal static float Size(float held) => Mathf.Lerp(.022f, .165f, Mathf.Pow(Swelling(held), .8f));
        /// tapped: seconds since the last string was blown; held: seconds a big one has been growing (0: none).
        internal void Draw(float clock, float dt, Vector3 grip, Quaternion turn, Vector3 before, Quaternion face, float tapped, float held)
        {
            bool blowing = held > 0 || tapped < 1.75f; up = Mathf.MoveTowards(up, blowing ? 1 : 0, dt / (blowing ? .30f : .45f)); float e = ShowArt.Ease(up), lift = Mathf.Sin(e * Mathf.PI) * .05f;
            flask.SetPositionAndRotation(grip + turn * new Vector3(0, .035f, 0), turn * Quaternion.Euler(4 * Mathf.Sin(clock * 1.1f) * (1 - e), 0, 0)); var rest = flask.TransformPoint(0, .046f, 0); var stand = flask.rotation * Quaternion.Euler(0, 20, 7);
            var hold = before; Mouth = hold; ring.SetPositionAndRotation(Vector3.Lerp(rest, hold, e) + Vector3.up * lift, Quaternion.Slerp(stand, face * Quaternion.Euler(0, 180, 0), e)); film.enabled = up > .15f || !blowing; float blow = held > 0 ? Swelling(held) : 0; film.enabled &= blow <= 0;
            block.Clear(); block.SetVector("_State", new Vector4(0, -1, .37f, 0)); block.SetVector("_Kind", new Vector4(0, 0, 1, 0)); block.SetFloat("_T", clock); film.SetPropertyBlock(block);
            growing.enabled = held > BubbleFlight.Lead; if (!growing.enabled) return; float r = Size(held); growing.transform.localPosition = new Vector3(0, 0, -r * .90f); growing.transform.localScale = Vector3.one * r; block.SetVector("_State", new Vector4(0, -1, .61f, .5f + .8f * blow)); block.SetVector("_Kind", new Vector4(.55f * (1 - blow * .6f), 1, 1, 0)); growing.SetPropertyBlock(block);
        }
        internal void Drop() { if (Root) { Root.SetActive(false); Object.Destroy(Root); } }
    }
}
