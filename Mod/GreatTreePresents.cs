using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Shape = StarlightCabaret.GreatTreeStand.Shape;

namespace StarlightCabaret
{
    // The presents under the great tree (Server/src/presents.rs says which stands open, since when, whose thing was in it and when a new one lies there).
    // The key tapped at one shakes it: it wobbles, and a sound tells what kind of thing is in it. Held for a good second it is opened: the bow comes off,
    // the ribbon runs down the sides, the lid lifts and leans against the box, gold foil and warm light, and the thing rises into the hand.
    //
    // Twenty-four shut ones are one mesh, as they always were. Only one that moves or stands open is drawn in parts of its own, for so long its place in
    // the common mesh is empty. All of its way follows from the room's ticks: who comes late sees the same.
    [DefaultExecutionOrder(15625)]
    internal sealed class GreatTreePresents : MonoBehaviour
    {
        /// As in presents.rs: how long the thing needs to the hand, how long the snow falls; from here on it is on its way to him, out of the box before.
        internal const float Rises = 2.9f, Snows = 3, Leaves = Rises - .45f; internal const int From = -100;
        const float HoldFor = 1.1f, Tap = .26f, Far = 2.6f, Near = 2.15f, Lid = .75f, Puff = 1.15f, Leans = 73;
        static GreatTreePresents me; VenueModel hall;
        internal void Bind(VenueModel venue) { hall = venue; me = this; GreatTreeStand.PresentsApart = true; }
        internal static bool Supported => NativeCabaretClient.Implements("presents") && Goods.Supported;

        sealed class Box
        {
            internal int N, Paper, V, Vn, T, Tn; internal GreatTreeStand.Gift G; internal bool Away;                                      // (its place in the common mesh)
            internal bool Open; internal ulong Since, Until; internal int Actor, Kind, Next; internal float Was = -1, Left = 99;
            internal float Wobble = -9, Lean; internal Parts P; internal GoodsView Thing; internal GoodsOne One; internal bool Tried;
        }
        sealed class Parts { internal Transform Root, Body, Lid, Bow, Tissue, Glow, Snow; internal readonly Transform[] Top = new Transform[4], Side = new Transform[4]; internal readonly List<Mesh> Made = new(); internal int Paper; internal Vector3 Out, Along; internal float Deep, Wide, Rim, Shift; }
        readonly List<Box> boxes = new(); Shape all; int[] faces; Mesh mesh; Transform root; bool facesNew, paperNew; JToken from, shakesFrom; ulong heard; bool first = true; ulong epoch;

        // ---- the common mesh
        void Raise(GreatTreeLook look)
        {
            root = new GameObject("Presents").transform; root.SetParent(look.Root.transform, false); boxes.Clear(); all = new Shape(); from = shakesFrom = null; first = true;
            foreach (var g in GreatTreeStand.Presents()) { var b = new Box { N = boxes.Count, G = g, Paper = g.Paper, V = all.V.Count, T = all.T.Count }; GreatTreeStand.Present(all, g); b.Vn = all.V.Count - b.V; b.Tn = all.T.Count - b.T; boxes.Add(b); }
            faces = all.T.ToArray(); if (mesh) Destroy(mesh); mesh = all.Bake("Presents"); mesh.MarkDynamic(); Drawn(root, "Shut", mesh, look.Solid, true);
        }
        static Transform Drawn(Transform parent, string name, Mesh m, Material paint, bool shadow)
        {
            var go = new GameObject(name) { layer = parent.gameObject.layer }; go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = paint; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; r.receiveShadows = true; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; return go.transform;
        }
        /// Out of the common mesh, or back into it.
        void Take(Box b, bool away) { if (b.Away == away) return; b.Away = away; for (int k = 0; k < b.Tn; k++) faces[b.T + k] = away ? b.V : all.T[b.T + k]; facesNew = true; }
        /// Another paper on it. (Every present has the same number of corners.)
        void Wrap(Box b, int paper)
        {
            if (b.Paper == paper) return; b.Paper = b.G.Paper = paper; var s = new Shape(); GreatTreeStand.Present(s, b.G); if (s.V.Count != b.Vn) return;
            for (int k = 0; k < b.Vn; k++) { all.V[b.V + k] = s.V[k]; all.N[b.V + k] = s.N[k]; all.U[b.V + k] = s.U[k]; all.C[b.V + k] = s.C[k]; } paperNew = true;
        }
        void Upload() { if (paperNew) { mesh.SetVertices(all.V); mesh.SetNormals(all.N); mesh.SetUVs(0, all.U); mesh.SetColors(all.C); } if (facesNew) mesh.SetTriangles(faces, 0, false); facesNew = paperNew = false; }

        // ---- one in parts
        static readonly Color32 dust = new(255, 214, 140, 255), flakes = new(236, 244, 255, 235); static readonly Color flame = new(1, .62f, .24f), snowy = new(.80f, .86f, .95f);
        Parts Make(Box b)
        {
            if (b.P != null) { if (b.P.Paper == b.Paper) return b.P; Drop(b); }
            var paint = GreatTree.Look.Solid; var (ground, print, band) = GreatTreeStand.Papers[b.Paper]; var h = b.G.Half; var p = b.P = new Parts { Paper = b.Paper, Rim = Mathf.Min(h.y * .5f, .075f) }; var none = Quaternion.identity; float pack = GreatTreeStand.Pack(print), kind = b.Paper + .5f;
            p.Root = new GameObject("Present " + b.N).transform; p.Root.gameObject.layer = root.gameObject.layer; p.Root.SetParent(root, false); p.Root.localPosition = b.G.At; p.Root.localRotation = Quaternion.Euler(0, b.G.Turn, 0);
            Room(b, p);
            Transform Part(string name, Action<Shape> draw, bool shadow) { var s = new Shape(); draw(s); var m = s.Bake("Present, " + name); p.Made.Add(m); return Drawn(p.Root, name, m, paint, shadow); }
            const float wall = .006f; float tall = h.y - .003f; p.Body = Part("box", s =>
            {
                for (int k = -1; k <= 1; k += 2) { s.Box(new Vector3(0, -.0015f, k * (h.z - wall)), none, new Vector3(h.x, tall, wall), .004f, ground, GreatTreeStand.Paper, kind, pack); s.Box(new Vector3(k * (h.x - wall), -.0015f, 0), none, new Vector3(wall, tall, h.z - .002f), .004f, ground, GreatTreeStand.Paper, kind, pack); }
            }, true);
            p.Lid = Part("lid", s => s.Box(Vector3.zero, none, new Vector3(h.x + .0025f, p.Rim, h.z + .0025f), .008f, ground, GreatTreeStand.Paper, kind, pack), true);
            float w = Mathf.Min(h.x, h.z) * .17f; for (int k = 0; k < 4; k++)
            {
                bool lies = k < 2; float sign = k % 2 * 2 - 1, half = lies ? h.x : h.z; var way = lies ? new Vector3(sign, 0, 0) : new Vector3(0, 0, sign); var broad = lies ? new Vector3(0, 0, w) : new Vector3(w, 0, 0); var there = new Vector3(Mathf.Abs(way.x), 0, Mathf.Abs(way.z));
                // Each arm of the cross runs from the bow to the edge, then down the side; both are drawn from where they will be gathered.
                p.Top[k] = Part("ribbon", s => s.Box(-way * (half * .5f), none, there * (half * .5f) + broad + Vector3.up * .003f, .002f, band, GreatTreeStand.Satin), false); p.Top[k].localPosition = way * (half + .004f) + Vector3.up * (h.y + .003f);
                p.Side[k] = Part("ribbon", s => s.Box(Vector3.up * h.y, none, there * .003f + broad + Vector3.up * h.y, .002f, band, GreatTreeStand.Satin), false); p.Side[k].localPosition = way * (half + .004f) + Vector3.down * h.y;
            }
            p.Bow = Part("bow", s => GreatTreeStand.Bow(s, Vector3.zero, none, h, band, b.G.Seed), false); p.Bow.localPosition = Vector3.up * (h.y + .004f);
            // Crumpled tissue nearly up to the brim: one stands on an open box as on a shut one.
            p.Tissue = Part("tissue", s =>
            {
                const int n = 9; var paper = Color.Lerp(band, new Color(.95f, .88f, .74f), .72f); Vector3 P(int i, int j) => new Vector3(Mathf.Lerp(-1, 1, i / (float)n) * (h.x - wall), h.y - .034f + .026f * GreatTreeLook.GreatHash(b.G.Seed * 7.1f + i * 3.7f + j * 11.3f) * (i % n == 0 || j % n == 0 ? .3f : 1), Mathf.Lerp(-1, 1, j / (float)n) * (h.z - wall));
                for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) s.Quad(P(i, j + 1), P(i + 1, j + 1), P(i + 1, j), P(i, j), paper * (.82f + .3f * GreatTreeLook.GreatHash(i * 5.3f + j)), GreatTreeStand.Satin, .05f, .05f);
            }, false);
            // Light under it: it shines through the folds, and sinks.
            p.Glow = Part("light", s => { int i = s.V.Count; foreach (var c in new[] { new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1), new Vector2(-1, -1) }) s.Add(new Vector3(c.x * (h.x - .012f), 0, c.y * (h.z - .012f)), Vector3.up, new Vector4(.07f, 0, 0, 0), flame, GreatTreeStand.Glass); s.T.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 }); }, false);
            return p;
        }
        /// At which of its four sides, and how far along it, the lid leans when it is off: where no other present lies, rather away from the trunk.
        void Room(Box b, Parts p)
        {
            static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z); static Vector2[] Square(Vector2 c, Vector2 x, Vector2 z, float a, float b) => new[] { c + x * a + z * b, c + x * a - z * b, c - x * a - z * b, c - x * a + z * b };
            // How deep one lies in the other, level.
            static float Into(Vector2[] a, Vector2[] b)
            {
                float least = 9; for (int side = 0; side < 8; side++) { var q = side < 4 ? a : b; var e = (q[(side + 1) % 4] - q[side % 4]).normalized; var n = new Vector2(e.y, -e.x); float a0 = 9, a1 = -9, b0 = 9, b1 = -9; for (int k = 0; k < 4; k++) { float u = Vector2.Dot(a[k], n), w = Vector2.Dot(b[k], n); a0 = Mathf.Min(a0, u); a1 = Mathf.Max(a1, u); b0 = Mathf.Min(b0, w); b1 = Mathf.Max(b1, w); } least = Mathf.Min(least, Mathf.Min(a1, b1) - Mathf.Max(a0, b0)); } return least;
            }
            Vector2[] Foot(Box o) { var q = Quaternion.Euler(0, o.G.Turn, 0); return Square(Flat(o.G.At), Flat(q * Vector3.right), Flat(q * Vector3.forward), o.G.Half.x, o.G.Half.z); }
            var turn = Quaternion.Euler(0, b.G.Turn, 0); var h = b.G.Half; var from_ = Flat(b.G.At); var others = new List<Vector2[]>(); foreach (var o in boxes) if (o != b) others.Add(Foot(o)); float best = float.MaxValue;
            foreach (var way in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back }) foreach (float shift in new[] { 0, .25f, -.25f, .5f, -.5f, .75f, -.75f })
            {
                bool x = way.x != 0; float deep = x ? h.x : h.z, wide = x ? h.z : h.x, near = deep + .005f, far = deep + .012f + 2 * p.Rim + 2 * deep * Mathf.Cos(Leans * Mathf.Deg2Rad); var along = Vector3.Cross(Vector3.up, way); Vector2 o = Flat(turn * way), a = Flat(turn * along);
                var lid = Square(from_ + o * ((near + far) / 2) + a * (shift * wide), o, a, (far - near) / 2, wide); float hit = 0; foreach (var q in others) hit += Mathf.Max(0, Into(lid, q) - .005f); foreach (var q in lid) hit += Mathf.Max(0, .42f - q.magnitude) + Mathf.Max(0, q.magnitude - 2.75f);
                float worth = hit * 10 + Mathf.Abs(shift) * .35f + (1 - Vector2.Dot(o, from_.normalized)) * .30f; if (worth < best) { best = worth; p.Out = way; p.Along = along; p.Deep = deep; p.Wide = wide; p.Shift = shift * wide; }
            }
        }
        Transform Snow(Box b)
        {
            var p = Make(b); if (p.Snow) return p.Snow; var h = b.G.Half; float r = new Vector2(h.x, h.z).magnitude, tall = h.y * 2 + .05f; var s = new Shape(); s.Turned(Vector3.zero, Quaternion.identity, 22, snowy, GreatTreeStand.Snow, (r * 1.08f, -.01f), (r * 1.05f, tall * .16f), (r * 1.02f, tall * .52f), (r, tall * .93f), (r * .84f, tall * 1.10f), (r * .48f, tall * 1.20f), (0, tall * 1.23f));
            // The outline of the box itself, its corners rounded, everywhere a little outside its walls: uneven only outwards, or the walls would show through.
            static float Soft(float v) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), .3f);
            for (int k = 0; k < s.V.Count; k++) { int around = k % 23 % 22; float a = around * Mathf.PI * 2 / 22, f = new Vector2(s.V[k].x, s.V[k].z).magnitude / r * (1 + .035f * GreatTreeLook.GreatHash(around * 3.1f + b.N * 17) + .012f * (1 + Mathf.Sin(around / 22f * Mathf.PI * 6 + b.N))); s.V[k] = new Vector3((h.x + .05f) * Soft(Mathf.Cos(a)) * f, s.V[k].y, (h.z + .05f) * Soft(Mathf.Sin(a)) * f); }
            var m = s.Bake("Present, snow"); p.Made.Add(m); p.Snow = Drawn(p.Root, "snow", m, GreatTree.Look.Solid, false); p.Snow.localPosition = Vector3.down * h.y; return p.Snow;
        }
        void Drop(Box b) { b.Thing?.Dispose(); b.Thing = null; if (b.P == null) return; if (b.P.Root) Destroy(b.P.Root.gameObject); foreach (var m in b.P.Made) if (m) Destroy(m); b.P = null; }
        static void Seen(Transform t, bool on) { if (t && t.gameObject.activeSelf != on) t.gameObject.SetActive(on); }
        static float Span(float a, float b, float t) { t = Mathf.Clamp01((t - a) / (b - a)); return t * t * (3 - 2 * t); }

        // ---- shut, and moved
        /// How it stands: `pull` is how far my own key has loosened its bow.
        void Shut(Box b, float pull)
        {
            float age = Time.unscaledTime - b.Wobble; if (age > 1 && pull <= 0) { Take(b, false); Drop(b); return; }
            var p = Make(b); Take(b, true); Closed(b, p); bool large = Large(b); float swing = age < 1 ? (large ? 2.6f : 10) * Mathf.Exp(-age * 4.4f) * Mathf.Sin(age * 27) : 0; swing += pull * (large ? .35f : 1.3f) * Mathf.Sin(Time.unscaledTime * 43);
            var axis = Quaternion.Euler(0, b.Lean, 0) * Vector3.forward; var tilt = Quaternion.AngleAxis(swing, axis); float hop = large || age > .3f ? 0 : .018f * Mathf.Sin(Mathf.Clamp01(age / .3f) * Mathf.PI);
            // (Over its foot, not over its middle.)
            var foot = Vector3.down * b.G.Half.y; p.Root.localRotation = Quaternion.Euler(0, b.G.Turn, 0) * tilt; p.Root.localPosition = b.G.At + foot + Vector3.up * hop - Quaternion.Euler(0, b.G.Turn, 0) * tilt * foot;
            p.Bow.localScale = new Vector3(1 + .25f * pull, 1 - .3f * pull, 1 + .25f * pull); p.Bow.localRotation = Quaternion.Euler(0, 24 * pull, 0);
        }
        /// One of those that are solid.
        static bool Large(Box b) => b.G.Half.y > .2f;
        void Closed(Box b, Parts p)
        {
            foreach (var t in p.Top) { Seen(t, true); t.localScale = Vector3.one; } foreach (var t in p.Side) { Seen(t, true); t.localScale = Vector3.one; } Seen(p.Body, true); Seen(p.Lid, true); Seen(p.Bow, true); Seen(p.Tissue, false); Seen(p.Glow, false); Seen(p.Snow, false);
            p.Lid.localPosition = Vector3.up * (b.G.Half.y - p.Rim + .0015f); p.Lid.localRotation = Quaternion.identity; p.Bow.localPosition = Vector3.up * (b.G.Half.y + .004f);
        }

        // ---- opened
        void Opened(Box b, GoodsStage stage)
        {
            float t = Mathf.Max(0, stage.Since(b.Since)), left = (float)(GoodsStage.Seconds(b.Until) - stage.Now); bool fresh = b.Was >= 0 && t - b.Was < 1; float was = fresh ? b.Was : t; b.Was = t; float leftWas = b.Left; b.Left = left; bool Now(float at) => was < at && t >= at; var h = b.G.Half;
            var middle = root.TransformPoint(b.G.At); var top = middle + Vector3.up * h.y; float big = Large(b) ? 1 : .8f;
            // The snow: it falls, lies over everything, and when it has gone the new one is there.
            if (left < Snows)
            {
                var snow = Snow(b); float come = Span(Snows - .1f, 1.75f, left), go = Span(1.25f, .05f, left); Seen(snow, go < 1); // (It rises round the box from the floor; narrower than the box it would break through its walls.)
                snow.localScale = new Vector3(1 + .10f * go, Mathf.Max(.002f, come * (1 - go)), 1 + .10f * go);
                if (left > .9f && UnityEngine.Random.value < Time.unscaledDeltaTime * 45) stage.Throw(GoodsStage.Bit.Mist, top + Vector3.up * .55f + UnityEngine.Random.insideUnitSphere * (h.x * .9f), Vector3.down * .75f, .10f, 3, flakes, .030f, .95f);
                if (leftWas >= Snows && fresh) stage.Sound("show_leaf", top, .85f); if (left < 1.5f)
                {
                    if (leftWas >= 1.5f && fresh) stage.Sound("foley-snow", middle, .42f, 1.1f); b.Thing?.Dispose(); b.Thing = null; var q = b.P; foreach (Transform c in q.Root) if (c != q.Snow) Seen(c, false); Wrap(b, b.Next); q.Paper = b.Paper; Take(b, false); return;
                }
            }
            var p = Make(b); Take(b, true); p.Root.localPosition = b.G.At; p.Root.localRotation = Quaternion.Euler(0, b.G.Turn, 0); Seen(p.Body, true); Seen(p.Lid, true); Seen(p.Bow, true); Seen(p.Tissue, t > Lid);
            if (Now(.02f)) stage.Sound("goods_slip", top, .54f, 1.12f); if (Now(Lid)) stage.Sound("show_open", top, .58f, big == 1 ? .92f : 1.08f); if (Now(1.62f)) stage.Sound("goods_soft", middle, .38f, .82f);
            // The bow loosens, slides over the edge and stays lying at the foot.
            { float loose = Span(0, .34f, t), fall = Mathf.Clamp01((t - .34f) / .42f); var from_ = Vector3.up * (h.y + .004f); var to = p.Out * (p.Deep + .10f) + p.Along * (p.Wide * (p.Shift > 0 ? -.72f : .72f)) + Vector3.down * (h.y - .012f); p.Bow.localPosition = Vector3.Lerp(from_, to, fall) + Vector3.up * (.10f * Mathf.Sin(fall * Mathf.PI)); p.Bow.localScale = new Vector3(1 + .34f * loose, 1 - .52f * loose, 1 + .34f * loose); p.Bow.localRotation = Quaternion.Euler(0, 24 + 60 * loose + 90 * fall, 0); }
            // The ribbon runs back over the lid and down the sides, and is gone.
            for (int k = 0; k < 4; k++) { float over = 1 - Span(.18f + .03f * k, .50f + .03f * k, t), down = 1 - Span(.44f + .03f * k, .82f + .03f * k, t); var along = k < 2 ? new Vector3(over, 1, 1) : new Vector3(1, 1, over); Seen(p.Top[k], over > .01f); Seen(p.Side[k], down > .02f); p.Top[k].localScale = along; p.Side[k].localScale = new Vector3(1, Mathf.Max(.02f, down), 1); }
            // The lid: up, over, and against the outer side.
            {
                float s = Span(Lid, 1.62f, t), knock = t > 1.62f ? 3.2f * Mathf.Exp(-(t - 1.62f) * 7) * Mathf.Sin((t - 1.62f) * 30) : 0, lean = Leans + knock, a = lean * Mathf.Deg2Rad; var shut = Vector3.up * (h.y - p.Rim + .0015f); var rest = p.Along * p.Shift + p.Out * (p.Deep + .012f + p.Rim + p.Deep * Mathf.Cos(a)) + Vector3.up * (-h.y + p.Deep * Mathf.Sin(a) + p.Rim * Mathf.Cos(a));
                p.Lid.localPosition = Vector3.Lerp(shut, rest, s) + Vector3.up * (.40f * Mathf.Sin(s * Mathf.PI)) + p.Out * (.16f * Mathf.Sin(s * Mathf.PI)); p.Lid.localRotation = Quaternion.AngleAxis(s * lean, Vector3.Cross(Vector3.up, p.Out));
            }
            // Lid and bow go down with the snow; else they would be gone from one picture to the next.
            if (left < Snows) { float under = Span(2.5f, 1.55f, left); p.Lid.localPosition += Vector3.down * (under * (2 * p.Deep + .06f)); p.Bow.localPosition += Vector3.down * (under * .14f); }
            // Warm light out of the folds, gold dust and a handful of foil.
            float glow = t < Lid ? 0 : Mathf.Min(Span(Lid, Puff + .1f, t), 1 - Span(2.7f, 5.2f, t)); Seen(p.Glow, glow > 0); p.Glow.localPosition = Vector3.up * (h.y - .030f + .016f * glow); if (glow > 0) Shine(top + Vector3.up * .10f, glow, big);
            if (Now(Puff)) { FestiveShop.Foil(b.Since * 31 + (ulong)b.N, top + Vector3.up * .02f); stage.Sound("foley-puff", top, .42f, .9f); stage.Sound("stall-chime", top, .50f, Rare(b.Kind) ? .84f : 1); }
            if (t > Puff && t < 2.6f && fresh && UnityEngine.Random.value < Time.unscaledDeltaTime * 26) stage.Throw(GoodsStage.Bit.Mist, top + UnityEngine.Random.insideUnitSphere * (h.x * .55f), Vector3.up * .34f, .07f, 2, dust, .011f, 1.3f);
            Rise(b, stage, t);
        }
        static bool Rare(int kind) => kind == Goods.Glasses || kind > 40;
        /// Where the thing of box n waits over it before it goes to its guest.
        internal static Vector3 Hover(int n) { if (!me || !me.root || (uint)n >= me.boxes.Count) return Vector3.zero; return me.root.TransformPoint(me.Over(me.boxes[n])); }
        Vector3 Over(Box b) => new Vector3(b.G.At.x, Mathf.Max(b.G.At.y + b.G.Half.y + .34f, .74f), b.G.At.z);
        void Rise(Box b, GoodsStage stage, float t)
        {
            if (t < Puff || t > Rises + .05f) { if (b.Thing != null && t > Rises) { b.Thing.Dispose(); b.Thing = null; } return; }
            var held = GoodsStage.Has(b.Actor).Hand; bool hand = held != null && held.From == From - b.N && held.Kind == b.Kind; if (b.Thing == null)
            {
                if (b.Tried) return; b.Tried = true; var kind = Goods.Of(b.Kind); if (kind == null) return; b.One = hand ? held : kind.Sample; try { b.Thing = kind.View(stage, root, b.One); b.Thing.Stage = stage; b.Thing.Actor = 0; b.Thing.One = b.One; } catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Present: its thing cannot be drawn: " + e.Message); b.Thing = null; return; }
            }
            float up = 1 - Mathf.Pow(1 - Mathf.Clamp01((t - Puff) / (Leaves - .35f - Puff)), 3), go = Mathf.Clamp01((t - Leaves) / (Rises - Leaves)); var from_ = root.TransformPoint(b.G.At + Vector3.up * (b.G.Half.y - .10f)); var at = Vector3.Lerp(from_, root.TransformPoint(Over(b)), up) + Vector3.up * (.008f * Mathf.Sin(t * 5)); bool seen = true;
            // From here on it is the guest's: into the hand GoodsStage draws it, into the bag we do.
            if (go > 0) { if (hand || !stage.Pose(b.Actor, out var g)) seen = false; else { float e = go * go; at = Vector3.Lerp(at, g.Neck + g.Body * new Vector3(.26f, -.55f, .05f), e) + Vector3.up * (.10f * Mathf.Sin(e * Mathf.PI)); seen = go < .97f; } }
            var k = Goods.Of(b.Kind); var turn = Quaternion.Euler(0, 35 + t * 120, 0) * k.Portrait; if (seen) b.Thing.Frame(new GoodsHand { Actor = b.Kind == Goods.Bauble ? 0 : -1, Dt = Mathf.Min(.05f, Time.unscaledDeltaTime), Now = stage.Now, Grip = at, Turn = turn, Mouth = at + Vector3.up * 9, Lips = at + Vector3.up * 9, Neck = at, Face = Quaternion.identity, Body = turn, Scale = 1 }); Seen(b.Thing.Root ? b.Thing.Root.transform : null, seen);
        }

        // ---- three lamps for all of them
        readonly Light[] lamps = new Light[3]; int lit;
        void Shine(Vector3 at, float glow, float big)
        {
            if (lit >= lamps.Length) return; var l = lamps[lit]; if (!l) { l = lamps[lit] = new GameObject("Light out of a present").AddComponent<Light>(); l.transform.SetParent(root, false); l.type = LightType.Point; l.color = new Color(1, .70f, .34f); l.shadows = LightShadows.None; }
            lit++; l.transform.position = at; l.range = 2.6f * big; l.intensity = 1.5f * glow; l.enabled = true;
        }

        // ---- what the world tells
        void Read(GoodsStage stage)
        {
            // (A world that started anew counts its shakes from the beginning.)
            if (epoch != NativeCabaretClient.Epoch) { epoch = NativeCabaretClient.Epoch; heard = 0; first = true; foreach (var b in boxes) b.Since = 0; }
            var told = NativeCabaretClient.World?["presents"]; if (!ReferenceEquals(told, from) && told is JArray a && a.Count >= 2 && a[0] is JArray papers && a[1] is JArray open)
            {
                from = told; foreach (var b in boxes) b.Open = false;
                foreach (var r in open)
                {
                    if (r is not JArray o || o.Count < 6 || (uint)(int)o[0] >= boxes.Count) continue; var b = boxes[(int)o[0]]; ulong since = (ulong)o[1]; b.Open = true; b.Until = (ulong)o[2]; b.Actor = (int)o[3]; b.Kind = (int)o[4]; b.Next = Mathf.Clamp((int)o[5], 0, GreatTreeStand.Papers.Length - 1);
                    if (b.Since == since) continue; if (b.N < papers.Count) Wrap(b, Mathf.Clamp((int)papers[b.N], 0, GreatTreeStand.Papers.Length - 1)); b.Since = since; b.Tried = false; b.Thing?.Dispose(); b.Thing = null; b.Left = 99; float ago = stage.Since(since); bool fresh = ago < 1.5f; b.Was = fresh ? 0 : -1; if (fresh) Tell(b);
                }
                // (One that stands open keeps the paper it was opened in, whatever the list says of it.)
                foreach (var b in boxes) if (!b.Open && b.N < papers.Count) { b.Since = 0; Wrap(b, Mathf.Clamp((int)papers[b.N], 0, GreatTreeStand.Papers.Length - 1)); }
            }
            var shakes = NativeCabaretClient.World?["present_shakes"]; if (ReferenceEquals(shakes, shakesFrom) || shakes is not JArray list) return; shakesFrom = shakes;
            foreach (var r in list)
            {
                if (r is not JArray s || s.Count < 5 || (ulong)s[0] <= heard) continue; heard = (ulong)s[0]; int n = (int)s[1]; if (first || (uint)n >= boxes.Count || stage.Since((ulong)s[3]) > 1) continue; var b = boxes[n]; bool own = (int)s[2] == CabaretNetwork.Actor;
                // (Mine wobbles already since I let go of the key; what is in it only the world knows.)
                if (!own || Time.unscaledTime - b.Wobble > .8f) Rock(b, heard); Rattle(stage, b, (int)s[4], heard);
            }
            first = false;
        }
        static void Rock(Box b, ulong seed) { b.Wobble = Time.unscaledTime; b.Lean = GreatTreeLook.GreatHash(seed % 997) * 360; }
        static void Rattle(GoodsStage stage, Box b, int sound, ulong seed)
        {
            var at = me.root.TransformPoint(b.G.At); float any = GreatTreeLook.GreatHash(seed % 991 * 1.7f), deep = Large(b) ? .86f : 1; stage.Sound("shop-paper", at, .34f, (.95f + .12f * any) * deep);
            if (sound == 0) stage.Sound("show_tinkle", at, .66f, (.94f + .16f * any) * deep); else if (sound == 1) stage.Sound("goods_rustle", at, .66f, (.88f + .18f * any) * deep); else { stage.Sound("goods_knock", at, .62f, (.56f + .10f * any) * deep); me.StartCoroutine(me.Again(stage, at, (.50f + .10f * any) * deep)); }
            Debug.Log("[Starlight Cabaret] Present " + b.N + " shaken, sounds " + sound);
        }
        System.Collections.IEnumerator Again(GoodsStage stage, Vector3 at, float pitch) { yield return new WaitForSecondsRealtime(.17f); if (stage) stage.Sound("goods_knock", at, .48f, pitch); }

        // ---- words
        static string Thing(int kind) => kind switch
        {
            0 => L.T("хлопушку"), 1 => L.T("бенгальский огонь"), Goods.Mandarin => L.T("мандарин"), Goods.Cookie => L.T("печенье с предсказанием"), Goods.Lollipop => L.T("петушка на палочке"), Goods.Sushki => L.T("связку сушек"), Goods.Chestnuts => L.T("горячие каштаны"), Goods.Lantern => L.T("небесный фонарик"),
            Goods.Fountain => L.T("золотой фонтан"), Goods.Glasses => L.F("очки «{0}»", TheYear.Shown), Goods.Postcard => L.T("открытку"), Goods.Bubbles => L.T("мыльные пузыри"), Goods.Bauble => L.T("ёлочный шар со своим именем"), _ => kind > 40 ? L.T("фейерверк: ") + Goods.Name(kind) : Goods.Name(kind) ?? L.T("подарок")
        };
        void Tell(Box b)
        {
            Debug.Log("[Starlight Cabaret] Present " + b.N + " opened by " + b.Actor + ": " + b.Kind); var cam = Camera.main; if (!cam || (cam.transform.position - root.TransformPoint(b.G.At)).sqrMagnitude > 10 * 10) return; bool own = b.Actor == CabaretNetwork.Actor; string who = own ? null : PlayerList.DisplayName(b.Actor, NativeCabaretClient.NameFor(b.Actor) ?? "");
            StartCoroutine(Told(b, b.Since, own, who, b.Kind));
        }
        /// When it can be seen what it is, not before.
        System.Collections.IEnumerator Told(Box b, ulong since, bool own, string who, int kind)
        {
            yield return new WaitForSecondsRealtime(Puff + .5f); if (b.Since != since) yield break; string line = own ? L.T("Вы достаёте из подарка ") + Thing(kind) : who + L.T(" достаёт из подарка ") + Thing(kind), where = null;
            if (own && GoodsStage.Mine.Hand?.From != From - b.N) { string digit = BagBar.DigitOf(kind); where = Pad.On || digit.Length == 0 ? L.T("руки заняты: он в инвентаре") : L.T("руки заняты: он в инвентаре, клавиша ") + digit; }
            NoticeCards.Show(NoticeIcon.Gift, line, where, NoticeSound.None, key: own ? "present-own" : "present", seconds: 5);
        }
        JToken rowFrom; double due; bool extra, told; float toldAt = -1;
        /// My own row: from when on the next one is mine, and whether New Year's lies there for me.
        void Mine()
        {
            JToken row = null; if (NativeCabaretClient.FestivePlayers is { } rows) foreach (var r in rows) if ((int)r["actor"] == CabaretNetwork.Actor) { row = r["present"]; break; }
            if (!ReferenceEquals(row, rowFrom) && row is JArray a && a.Count >= 2) { rowFrom = row; due = GoodsStage.Seconds((ulong)a[0]); extra = (bool)a[1]; }
            // Told once, when the finale is over and there is an ear for it.
            if (!extra) { told = false; toldAt = -1; return; } if (told) return; if (toldAt < 0 || GreatTree.Fin > 0 || GreatTree.Phase != GreatTree.Lit) toldAt = Time.unscaledTime + 3; if (Time.unscaledTime < toldAt) return; told = true;
            NoticeCards.Show(NoticeIcon.Gift, L.T("Под ёлкой лежит подарок для вас"), L.T("новогодний, у большой ёлки во дворе"), key: "present-year", seconds: 9); Debug.Log("[Starlight Cabaret] Present: New Year's is told");
        }

        // ---- the key
        /// The box one looks at from near, -1: none. (For the checks.)
        internal static int Aimed { get; private set; } = -1;
        int pressN = -1; float heldFor, nextUse; bool wasDown; int lastFrame = -9;
        int Aim()
        {
            var cam = Camera.main; if (!cam || !root || !root.gameObject.activeInHierarchy) return -1; var eye = root.InverseTransformPoint(cam.transform.position); if (new Vector2(eye.x, eye.z).magnitude > GreatTreeStand.Radius + 2 || eye.y > 4) return -1; var way = root.InverseTransformDirection(cam.transform.forward); int best = -1; float far = Far;
            foreach (var b in boxes)
            {
                if (new Vector2(eye.x - b.G.At.x, eye.z - b.G.At.z).magnitude > Near) continue; var q = Quaternion.Inverse(Quaternion.Euler(0, b.G.Turn, 0)); float fat = Large(b) ? .03f : .06f; var o = q * (eye - b.G.At); var d = q * way; var box = new Bounds(Vector3.up * .03f, (b.G.Half + new Vector3(fat, .03f + fat, fat)) * 2);
                float t = box.Contains(o) ? 0 : box.IntersectRay(new Ray(o, d), out float hit) ? hit : 99; if (t < far) { far = t; best = b.N; }
            }
            // A basket of ornaments before it is meant itself.
            if (best >= 0) for (int k = 1; k <= GreatTreeOrnaments.Baskets; k++) { var to = GreatTreeOrnaments.Basket(k) + Vector3.up * .24f - eye; float along = Vector3.Dot(to, way); if (along > 0 && along < far + .1f && (to - way * along).magnitude < .24f) return -1; }
            return best;
        }
        /// The use key, if a present has it. Called where the hall gives out that key (CabaretPlugin.cs), before the thing in the hand gets it: whoever looks at a present means it,
        /// unless a friend stands before it whom he looks at.
        internal static bool Use(KeyCode key, out string hint) { hint = ""; if (!me || !me.root || !Supported || !GoodsStage.Active || StageRoles.Flying || GreatTree.Phase == GreatTree.Lever && GreatTree.AtLever || GoodsStage.Offering) { Aimed = -1; return false; } bool mine = me.Own(key, out hint); if (mine) GoodsStage.LastHint = hint; return mine; }
        bool Own(KeyCode key, out string hint)
        {
            hint = ""; bool down = !WorldKeys.Typing && (GoodsStage.Holding ?? Pad.KeyHeld(key)); if (Time.frameCount - lastFrame > 1) { pressN = -1; wasDown = down; } lastFrame = Time.frameCount; bool pressed = down && !wasDown, up = !down && wasDown; wasDown = down;
            int n = Aimed = Aim(); if (n < 0 || boxes[n].Open || NativeProps.InHand >= 0 || PhysGrabber.instance && PhysGrabber.instance.grabbed) { pressN = -1; if (n >= 0 && boxes[n].Open) Aimed = -1; return false; }
            float left = (float)(due - GoodsStage.Instance.Now); bool may = extra || left <= 0; string shake = key + "   " + L.T("Встряхнуть подарок") + "   •   ";
            hint = shake + (may ? L.T("удерживать — ") + (extra ? L.T("открыть новогодний") : L.T("открыть")) : left < 60 ? L.T("следующий подарок меньше чем через минуту") : L.T("следующий подарок через ") + L.N(Mathf.CeilToInt(left / 60), L.T("минуту|минуты|минут")));
            if (pressed && Time.unscaledTime >= nextUse) { pressN = n; heldFor = 0; } if (pressN >= 0 && pressN != n) pressN = -1; if (pressN < 0) return true;
            if (down)
            {
                // (A long frame counts as a short one: a hitch opens nothing.)
                heldFor += Mathf.Min(Time.unscaledDeltaTime, .1f); if (may && heldFor >= HoldFor) { pressN = -1; nextUse = Time.unscaledTime + .7f; Send("open", n); }
                return true;
            }
            if (up) { pressN = -1; nextUse = Time.unscaledTime + .42f; Rock(boxes[n], (ulong)(Time.frameCount % 997)); Send("shake", n); }
            return true;
        }
        static void Send(string op, int n) { FestiveShop.Asked(); NativeCabaretClient.QuestAction(new JObject { ["action"] = "quest", ["command"] = new JObject { ["do"] = "present", ["k"] = new JObject { ["op"] = op, ["n"] = n } } }); }

        void LateUpdate()
        {
            var look = GreatTree.Look; if (look == null || !look.Ready || !look.Solid) return; if (!root) Raise(look); if (!root.gameObject.activeInHierarchy) return;
            for (int k = 0; k < lit; k++) if (lamps[k]) lamps[k].enabled = false; lit = 0; var stage = GoodsStage.Active && Supported ? GoodsStage.Instance : null;
            if (stage) { Read(stage); Mine(); } else foreach (var b in boxes) b.Open = false;
            if (Time.frameCount - lastFrame > 1) pressN = -1; foreach (var b in boxes) if (b.Open) Opened(b, stage); else Shut(b, pressN == b.N && (extra || due <= GoodsStage.Instance.Now) ? Mathf.InverseLerp(Tap, HoldFor, heldFor) : 0); Upload();
        }
        void OnDestroy() { foreach (var b in boxes) Drop(b); if (mesh) Destroy(mesh); if (root) Destroy(root.gameObject); if (me == this) me = null; }
    }
}
