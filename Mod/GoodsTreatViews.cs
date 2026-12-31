using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Bit = StarlightCabaret.GoodsStage.Bit;

namespace StarlightCabaret
{
    // How the five treats look in a hand and what one sees of what is done with them. Everything follows the world's own seconds
    // (`Since`), so that all who stand round see the same moment of it; bites and bursts come as events.

    internal sealed class MandarinView : GoodsView
    {
        internal const float PeelSeconds = 2.8f; static readonly Color32 Oil = new(255, 226, 150, 90), Juice = new(255, 150, 28, 235);
        readonly MandarinBody body; float mist, off; bool fell, tore; Vector3 lastGrip, carried;
        internal MandarinView(Transform parent) { body = new MandarinBody(parent); Root = body.Root.gameObject; }
        internal override void Frame(in GoodsHand h)
        {
            float t = One.Phase == MandarinKind.Peeling ? Stage.Since(One.Since) : 0; carried = Vector3.Lerp(carried, (h.Grip - lastGrip) / Mathf.Max(h.Dt, .001f), .2f); lastGrip = h.Grip;
            // Begun gently, torn off quickly in the middle, the last turn slowly.
            float want = One.Phase == MandarinKind.Whole ? 0 : One.Phase == MandarinKind.Peeled ? 1 : Mathf.Max(.015f, Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / PeelSeconds)) * .997f);
            bool working = want > 0 && want < 1; var grip = h.Grip; var turn = h.Turn;
            if (working)
            {
                // The free hand pulls: a small tug with every quarter turn. Held out a little, the curl beside it.
                float tug = Mathf.Sin(want * 3.6f * 4 * Mathf.PI) * .5f + .5f; grip += h.Body * new Vector3(-.018f, .012f + .006f * tug, 0); turn = h.Body * Quaternion.Euler(14 + 5 * tug, 0, 6 - 5 * tug);
                if (!tore) { tore = true; DropLeaf(grip, h.Turn); Stage.Sound("goods_peel", grip, .34f, Random.Range(.96f, 1.05f)); }
                mist -= h.Dt; if (mist <= 0 && h.Far < 9) { mist = .085f; var at = grip + turn * (new Vector3(.034f, .010f - want * .03f, -.012f) * GoodsModels.Size); Stage.Throw(Bit.Mist, at, turn * new Vector3(.24f, .26f, -.12f), .13f, tug > .6f ? 5 : 2, Oil, .0048f, .95f); }
            }
            body.Far(h.Far > 3.4f); body.Peeled(want, One.Uses); body.Root.SetPositionAndRotation(grip, turn);
            if (want >= 1 && off > 0 && off < 1 && !fell) { fell = true; DropPeel(grip, turn, h.Body); }
            off = want;
        }
        /// The twig with its leaves comes away first.
        void DropLeaf(Vector3 at, Quaternion turn)
        {
            var leaf = GoodsModels.Piece(Stage.Loose, "Leaf", "mandarin leaf", GoodsModels.Leaf).gameObject; leaf.transform.SetPositionAndRotation(at, turn); Stage.Fall(leaf, turn * new Vector3(-.25f, .75f, .1f), new Vector3(160, 90, 220), 11, .004f, null, null, 1.1f);
        }
        void DropPeel(Vector3 at, Quaternion turn, Quaternion side)
        {
            var strip = new MandarinBody(Stage.Loose); strip.Loose(); strip.Pose(1); strip.Root.SetPositionAndRotation(at, turn); float lay = 1;
            Stage.Fall(strip.Root.gameObject, side * new Vector3(.35f, .25f, .12f), new Vector3(40, 90, 20), 14, .003f, age => { lay = Mathf.MoveTowards(lay, 2, Time.unscaledDeltaTime * 5); strip.Pose(lay); strip.Dry(Mathf.Clamp01(age / 14)); }, () => Stage.Sound("goods_drop", strip.Root.position, .16f));
        }
        internal override void Did(GoodsDid d)
        {
            if (d.What != GoodsDid.Bite || !Root) return; int k = Mathf.Clamp((int)(d.V & 0xff) - 1, 0, 7); var place = body.Fruit.rotation * Quaternion.Euler(0, -k * 45f - 22.5f, 0);
            var piece = GoodsModels.Piece(Stage.Loose, "Segment", "segment", GoodsModels.Flesh).gameObject; piece.transform.SetPositionAndRotation(body.Root.position + place * Vector3.right * .004f, place); int eater = d.Other; var stage = Stage;
            stage.Sound("goods_segment", body.Root.position, .16f, Random.Range(.94f, 1.08f)); stage.Throw(Bit.Mist, body.Root.position + place * Vector3.right * .03f, place * Vector3.right * .2f, .1f, 3, Oil, .004f, .6f);
            stage.Eat(piece, eater, eater == d.Actor ? .36f : .52f, (n, mouth) => { stage.Sound("goods_juicy", mouth, n == 0 ? .30f : .18f, Random.Range(.92f, 1.1f)); stage.Throw(Bit.Juice, mouth, Vector3.down * .2f, .42f, n == 0 ? 7 : 3, Juice, .0055f, .55f); });
        }
        internal override void Dispose() { body.Dispose(); base.Dispose(); }
        /// It bursts where it hit: juice in the air and on the wall, segments that roll away, a rag of peel.
        internal static void Burst(GoodsStage stage, GoodsDid d, bool fresh)
        {
            float left = (float)(GoodsStage.Seconds(d.Until) - stage.Now); if (left <= .5f) return; var n = d.Way.sqrMagnitude > .1f ? d.Way.normalized : Vector3.up; uint seed = (uint)(d.Id * 2654435761u >> 7);
            if (d.Other == 0) stage.Stain(d.At, n, .46f, left, seed); if (!fresh) return;
            stage.Sound("goods_splat", d.At, .5f, Random.Range(.92f, 1.08f)); stage.Throw(Bit.Juice, d.At + n * .02f, n * 1.5f + Vector3.up * .5f, 1.3f, 26, Juice, .010f, .75f); stage.Throw(Bit.Mist, d.At + n * .03f, n * .5f, .45f, 16, new Color32(255, 200, 110, 110), .02f, .8f);
            for (int k = 0; k < 5; k++)
            {
                var piece = GoodsModels.Piece(stage.Loose, "Segment", "segment far", GoodsModels.Flesh).gameObject; piece.transform.SetPositionAndRotation(d.At + n * .03f, Random.rotationUniform); piece.transform.localScale *= Random.Range(.75f, 1f);
                stage.Fall(piece, n * Random.Range(.5f, 1.4f) + Random.insideUnitSphere * .9f + Vector3.up * .9f, Random.insideUnitSphere * 700, 7 + k * .6f, .010f);
            }
            var rag = new MandarinBody(stage.Loose); rag.Loose(); rag.Pose(2); rag.Root.SetPositionAndRotation(d.At + n * .05f, Random.rotationUniform); rag.Root.localScale *= .8f; stage.Fall(rag.Root.gameObject, n * .8f + Vector3.up * .8f, Random.insideUnitSphere * 300, 9, .003f, age => rag.Dry(Mathf.Clamp01(age / 9)));
        }
    }

    internal sealed class CookieView : GoodsView
    {
        internal const float Seconds = 2.4f; readonly CookieBody body; bool cracked, rustled, told; float near; static readonly Color32 Crumbs = new(214, 158, 86, 255);
        internal CookieView(Transform parent) { body = new CookieBody(parent); Root = body.Root.gameObject; }
        internal override void Frame(in GoodsHand h)
        {
            float t = One.Phase == CookieKind.Whole ? 0 : One.Phase == CookieKind.Opens ? Stage.Since(One.Since) : 9; var cam = Camera.main; bool open = One.Phase != CookieKind.Whole;
            // To read it one holds it up before the eyes; to everybody else the words are turned their way.
            near = Mathf.MoveTowards(near, open ? 1 : 0, h.Dt * 2.6f); float e = near * near * (3 - 2 * near); var grip = h.Grip; var turn = h.Turn;
            if (cam)
            {
                var eye = cam.transform; var there = h.Own ? eye.TransformPoint(0, -.095f, .40f) : h.Lips + h.Body * new Vector3(0, -.20f, .16f); grip = Vector3.Lerp(grip, there, e);
                var way = grip - eye.position; turn = Quaternion.Slerp(turn, h.Own ? eye.rotation * Quaternion.Euler(6, 0, 0) : Quaternion.LookRotation(way.sqrMagnitude > .001f ? way : h.Body * Vector3.back, Vector3.up), e);
            }
            // Pressed between two thumbs, it bends, it holds, it gives.
            float strain = Mathf.Clamp01(t / .34f); if (t < .34f && open) grip += Random.insideUnitSphere * (.0012f * strain);
            if (open && t >= .34f && !cracked) { cracked = true; if (t < 1.4f) { Stage.Sound("goods_crack", grip, .46f, Random.Range(.94f, 1.07f)); Stage.Throw(Bit.Crumb, grip, Vector3.up * .35f + h.Body * Vector3.forward * .2f, .55f, 16, Crumbs, .0062f, 3.2f); } }
            if (t >= .85f && !rustled) { rustled = true; if (t < 2) Stage.Sound("goods_slip", grip, .26f); }
            if (t >= 1.5f && !told) { told = true; if (Stage.Since(One.Since) < 4 && h.Far < 6) Tell(); }
            body.Root.SetPositionAndRotation(grip, turn); float apart = Mathf.Clamp01((t - .34f) / .5f), roll = Mathf.Clamp01((t - .85f) / 1.15f);
            body.Open(apart, 1 - Mathf.Pow(1 - roll, 2.2f), open && h.Far < 9 ? Stage.Slip(One.Which) : null);
            bool slipOnly = One.Phase == CookieKind.Slip; GoodsModels.Show(body.Left, !slipOnly && One.Uses >= 2); GoodsModels.Show(body.Right, !slipOnly && One.Uses >= 1);
        }
        /// The fortune on a card for whoever is near enough to hear it read.
        void Tell() => NoticeCards.Show(NoticeIcon.Gift, Actor == CabaretNetwork.Actor ? L.T("Ваше предсказание") : L.T("Предсказание: ") + (NativeCabaretClient.NameFor(Actor) ?? ""), GoodsFortunes.Text(One.Which));
        internal override void Did(GoodsDid d)
        {
            var stage = Stage; if (!Root) return;
            if (d.What == GoodsDid.Cue)
            {
                // The slip flutters down.
                var paper = new CookieBody(stage.Loose); paper.Open(1, .8f, stage.Slip(d.V >> 8)); GoodsModels.Show(paper.Left, false); GoodsModels.Show(paper.Right, false); paper.Root.SetPositionAndRotation(body.Root.position, body.Root.rotation); GoodsModels.Show(body.Slip, false);
                stage.Fall(paper.Root.gameObject, Vector3.up * .12f, Vector3.up * 60, 12, .004f, null, null, 1.5f); stage.Sound("goods_slip", body.Root.position, .16f, 1.2f); return;
            }
            bool left = (d.V & 0xff) >= 2; var half = left ? body.Left : body.Right; var piece = GoodsModels.Piece(stage.Loose, "Half", left ? "cookie left" : "cookie right", GoodsModels.Wafer, GoodsModels.CookieSize).gameObject; piece.transform.SetPositionAndRotation(half.position, half.rotation);
            stage.Eat(piece, d.Other, d.Other == d.Actor ? .40f : .55f, (n, mouth) => { stage.Sound("goods_crunch", mouth, n == 0 ? .38f : .24f, Random.Range(.94f, 1.1f)); stage.Throw(Bit.Crumb, mouth, Vector3.down * .15f, .35f, n == 0 ? 9 : 5, Crumbs, .0052f, 2.6f); });
        }
        internal override bool Lingers => false;
    }

    internal sealed class LollipopView : GoodsView
    {
        readonly LollipopBody body; float worn = -1, lick = -9, wet, blow, noteAt, bitten = -9; AudioSource whistle; bool crunched; readonly bool amber;
        internal LollipopView(Transform parent, bool amber) { this.amber = amber; body = new LollipopBody(parent, amber); Root = body.Root.gameObject; }
        Color32 Shard => amber ? new Color32(255, 176, 60, 220) : new Color32(236, 46, 28, 220);
        internal override void Frame(in GoodsHand h)
        {
            int whole = 16; float want = One.Uses <= 0 ? 1 : 1 - (One.Uses - 1) / (float)(whole - 1); worn = worn < 0 ? want : Mathf.MoveTowards(worn, want, h.Dt * .12f);
            float t = Time.unscaledTime - lick; bool licking = t < .9f, blowing = One.Hold != 0 && One.Uses > 0; blow = Mathf.MoveTowards(blow, blowing ? 1 : 0, h.Dt * 5); wet = Mathf.MoveTowards(wet, licking && t > .25f && t < .7f ? 1 : 0, h.Dt * (licking ? 5 : .16f));
            // Up to the mouth, one long lick from below, and back into the hand.
            float up = licking ? Mathf.Sin(Mathf.Clamp01(t / .9f) * Mathf.PI) : 0; up = Mathf.Max(Mathf.SmoothStep(0, 1, up * 1.5f), blow); var grip = h.Grip; var turn = h.Turn;
            var lips = h.Lips + h.Face * new Vector3(0, -.042f + (licking ? Mathf.Lerp(.022f, -.028f, Mathf.Clamp01((t - .22f) / .45f)) : .004f), h.Own ? .11f : .012f);
            grip = Vector3.Lerp(grip, lips, up); turn = Quaternion.Slerp(turn, h.Face * Quaternion.Euler(h.Own ? 18 : -12, 0, licking ? Mathf.Lerp(-10, 14, t) : 4), up);
            body.Far(h.Far > 3.2f); body.Licked(worn, wet); body.Root.SetPositionAndRotation(grip, turn);
            Whistle(h, grip, blowing);
        }
        /// A thin sugary note while the key is held; one looks up for a higher one, down for a lower. The smaller he is, the higher he sings.
        void Whistle(in GoodsHand h, Vector3 at, bool on)
        {
            if (on && !whistle && h.Far < 13) whistle = Stage.Looped("goods_whistle", at);
            if (!whistle) return; float look = h.Own ? (Camera.main ? Camera.main.transform.forward.y : 0) : GoodsStage.LookUp(Actor); float tone = Mathf.Clamp(look, -.8f, .8f) * 9 + worn * 3 + Mathf.Sin(Time.unscaledTime * 34) * .16f;
            whistle.transform.position = at; whistle.pitch = Mathf.MoveTowards(whistle.pitch, Mathf.Pow(2, tone / 12), h.Dt * 3.2f); whistle.volume = Mathf.MoveTowards(whistle.volume, on ? .24f : 0, h.Dt * 2.4f);
            if (on && Time.unscaledTime > noteAt) { noteAt = Time.unscaledTime + Random.Range(.28f, .5f); Stage.Throw(Bit.Note, at + Vector3.up * .05f, Vector3.up * .22f + h.Face * new Vector3(Random.Range(-.2f, .2f), 0, .2f), .05f, 1, amber ? new Color32(255, 205, 110, 235) : new Color32(255, 140, 120, 235), .034f, 1.3f); }
            if (!on && whistle.volume <= 0) { Object.Destroy(whistle.gameObject); whistle = null; }
        }
        internal override void Did(GoodsDid d)
        {
            if (!Root) return; lick = Time.unscaledTime; if ((d.V & 0xff) > 1) { Stage.Sound("goods_lick", body.Root.position, .22f, Random.Range(.94f, 1.1f)); return; }
            bitten = Time.unscaledTime; crunched = true;
        }
        /// The last of it is crunched, and the stick let go.
        internal override bool Lingers
        {
            get
            {
                if (!crunched || !Root) return false; float t = Time.unscaledTime - bitten; if (t < .42f) return true; if (!body.HasSugar) return false; body.Gone(); var at = body.Root.position;
                Stage.Sound("goods_shatter", at, .42f, Random.Range(.95f, 1.08f)); Stage.Throw(Bit.Sugar, at + Vector3.up * .01f, Vector3.down * .1f, .6f, 14, Shard, .0055f, 2.8f);
                var stick = GoodsModels.Piece(Stage.Loose, "Stick", "stick", GoodsModels.Wood).gameObject; stick.transform.SetPositionAndRotation(at, body.Root.rotation); Root.SetActive(false);
                Stage.Fall(stick, body.Root.right * .5f + Vector3.up * .7f, new Vector3(420, 60, 300), 9, .0025f, null, () => Stage.Sound("goods_tick", stick ? stick.transform.position : at, .16f)); return false;
            }
        }
        internal override void Dispose() { if (whistle) Object.Destroy(whistle.gameObject); base.Dispose(); }
    }

    /// Nine rings on a string. In the hand they hang in a loop; round the neck the string lies on the ledge under the jaw and they hang in a
    /// row over the breast, faces outward, so that one knows them across the hall. They swing, turn and knock.
    internal sealed class SushkiView : GoodsView
    {
        const int Nodes = 22, Back = 16; const float InHand = .50f, OnBreast = .78f, Ledge = .270f, Drum = .298f, Side = 64;
        readonly Vector3[] at = new Vector3[Nodes], was = new Vector3[Nodes]; readonly List<MeshRenderer> rings = new(); readonly LineRenderer cord; readonly Vector3[] line = new Vector3[Nodes + Back];
        bool set; float on = -1, knock, lastSwing; Vector3 last;
        internal SushkiView(Transform parent)
        {
            Root = new GameObject("String of sushki"); Root.transform.SetParent(parent, false);
            cord = new GameObject("Cord").AddComponent<LineRenderer>(); cord.transform.SetParent(Root.transform, false); cord.sharedMaterial = GoodsArt.Plain("thread", new Color(.86f, .80f, .68f), .1f); cord.positionCount = line.Length; cord.loop = true; cord.widthMultiplier = .0050f; cord.numCornerVertices = 2; cord.useWorldSpace = true;
            for (int k = 0; k < 9; k++) rings.Add(SushkaBody.Make(Root.transform, k));
        }
        static Vector3 Collar(in GoodsHand h, float degrees) { float a = degrees * Mathf.Deg2Rad; return h.Neck + h.Body * new Vector3(Mathf.Sin(a) * Ledge * h.Scale, .006f, Mathf.Cos(a) * Ledge * h.Scale); }
        internal override void Frame(in GoodsHand h)
        {
            bool worn = Actor > 0 && GoodsStage.Has(Actor).Worn.Contains(One); if (on < 0 || !set) on = worn ? 1 : 0; on = Mathf.MoveTowards(on, worn ? 1 : 0, h.Dt * 1.5f); float e = on * on * (3 - 2 * on), size = Mathf.Lerp(1, h.Scale, e);
            // Both ends of the part that hangs: in the fist, or on the ledge at either side; between the two it goes up and over the head.
            var up = h.Body * Vector3.up; var fist = h.Grip + (h.Own ? h.Face * new Vector3(.02f, .135f, .02f) : up * .05f); var over = up * (Mathf.Sin(e * Mathf.PI) * .42f);
            Vector3 left = Vector3.Lerp(fist + h.Body * Vector3.left * .012f, Collar(h, -Side), e) + over, right = Vector3.Lerp(fist + h.Body * Vector3.right * .012f, Collar(h, Side), e) + over; float link = Mathf.Lerp(InHand, OnBreast * size, e) / (Nodes - 1);
            if (!set || (left - last).sqrMagnitude > 2) { for (int i = 0; i < Nodes; i++) { float t = i / (Nodes - 1f); at[i] = was[i] = Vector3.Lerp(left, right, t) + (-up * .85f + h.Body * Vector3.forward * .4f * e) * (link * Nodes * .42f * Mathf.Sin(t * Mathf.PI)); } }
            last = left; Swing(h, left, right, link, e, size);
            for (int i = 0; i < Nodes; i++) line[i] = at[i]; for (int i = 0; i < Back; i++) line[Nodes + i] = Vector3.Lerp(fist, Collar(h, Side + (360 - 2 * Side) * (i + 1f) / (Back + 1)), e) + over; cord.SetPositions(line);
            Rings(h, up, link, e, size); set = true;
        }
        /// The same whatever the frame rate: small steps of time, as many as fit.
        void Swing(in GoodsHand h, Vector3 left, Vector3 right, float link, float e, float size)
        {
            float time = Mathf.Min(.1f, Mathf.Max(h.Dt, .001f)); int steps = Mathf.Clamp(Mathf.CeilToInt(time / .012f), 1, h.Far > 9 ? 2 : 8); float dt = time / steps, keep = Mathf.Pow(.18f, dt), wide = Drum * size + .012f; var fall = Vector3.down * (9.81f * dt * dt); var up = h.Body * Vector3.up;
            for (int s = 0; s < steps; s++)
            {
                for (int i = 1; i < Nodes - 1; i++) { var v = Vector3.ClampMagnitude((at[i] - was[i]) * keep, .05f); was[i] = at[i]; at[i] += v + fall; }
                at[0] = left; at[Nodes - 1] = right;
                for (int r = 0; r < 7; r++)
                {
                    for (int i = 0; i + 1 < Nodes; i++) { var d = at[i + 1] - at[i]; float l = d.magnitude; if (l < 1e-5f || l <= link && l > link * .5f) continue; var c = d * ((l - (l > link ? link : link * .5f)) / l); bool a = i > 0, b = i + 2 < Nodes; if (a && b) { at[i] += c * .5f; at[i + 1] -= c * .5f; } else if (a) at[i] += c; else if (b) at[i + 1] -= c; }
                    if (e < .6f) continue;
                    for (int i = 1; i < Nodes - 1; i++) { var d = at[i] - h.Neck; float high = Vector3.Dot(d, up); if (high > .02f) continue; d -= up * high; float l = d.magnitude; if (l >= wide || l < 1e-4f) continue; at[i] += d * ((wide - l) / l); was[i] = Vector3.Lerp(was[i], at[i], .10f); }
                }
            }
        }
        void Rings(in GoodsHand h, Vector3 up, float link, float e, float size)
        {
            int left = Mathf.Clamp(One.Uses, 0, 9); bool far = h.Far > 4.5f; float gap = Mathf.Lerp(.046f, .068f * size, e) / link, mid = (Nodes - 1) * .5f, swing = 0, ease = set ? 1 - Mathf.Exp(-Mathf.Max(h.Dt, .001f) * 16) : 1, scale = SushkaBody.Size * size; var front = h.Own ? -(h.Face * Vector3.forward) : h.Body * Vector3.forward;
            for (int k = 0; k < rings.Count; k++)
            {
                GoodsModels.Show(rings[k], k < left); if (k >= left) continue; float s = Mathf.Clamp(mid + (k - (left - 1) * .5f) * gap, 0, Nodes - 1.001f); int i = (int)s; var a = at[i]; var b = at[i + 1]; var p = Vector3.Lerp(a, b, s - i); var along = (b - a).normalized;
                var out_ = p - h.Neck; out_ -= up * Vector3.Dot(out_, up); out_ = Vector3.Slerp(front, out_.sqrMagnitude > 1e-4f ? out_.normalized : front, e);
                // Faces outward, every other one leaning on its neighbour; it hangs from the string by its inner edge.
                var axis = (out_ * .86f + along * (k % 2 == 0 ? .50f : -.50f)).normalized; var hang = (up - axis * Vector3.Dot(up, axis)).normalized; var turn = Quaternion.LookRotation(axis, hang) * Quaternion.Euler(0, 0, k * 71); var where = p - hang * (.0116f * scale) + out_ * ((k % 2 == 0 ? .0045f : .0100f) * scale);
                var t = rings[k].transform; swing = Mathf.Max(swing, (where - t.position).magnitude / Mathf.Max(h.Dt, .004f)); t.SetPositionAndRotation(where, Quaternion.Slerp(t.rotation, turn, ease)); t.localScale = Vector3.one * scale; if (Time.frameCount % 20 == k) SushkaBody.Far(rings[k], k, far);
            }
            // They knock when the swing turns, not all the time.
            float hard = Mathf.Abs(swing - lastSwing); lastSwing = Mathf.Lerp(lastSwing, swing, .35f); knock -= h.Dt; if (set && hard > .22f && knock <= 0 && left > 1 && h.Far < 7) { knock = Random.Range(.10f, .24f); Stage.Sound(Random.value < .5f ? "goods_knock" : "goods_knock2", at[Nodes / 2], Mathf.Clamp01(hard * .4f) * .28f, Random.Range(.9f, 1.16f)); }
        }
        internal override void Did(GoodsDid d)
        {
            if (d.What != GoodsDid.Bite || !Root) return; int k = Mathf.Clamp((int)(d.V & 0xff) - 1, 0, 8); var stage = Stage; var from = rings[k].transform; var piece = SushkaBody.Make(stage.Loose, k).gameObject; piece.transform.SetPositionAndRotation(from.position, from.rotation); piece.transform.localScale = from.localScale;
            // The string is let go again: it jumps.
            for (int i = 4; i < Nodes - 4; i++) was[i] += Random.insideUnitSphere * .006f + Vector3.up * .007f; stage.Sound("goods_snap", piece.transform.position, .22f, Random.Range(.94f, 1.1f));
            stage.Eat(piece, d.Other, d.Other == d.Actor ? .34f : .5f, (n, mouth) => { stage.Sound("goods_crunch", mouth, n == 0 ? .42f : .28f, Random.Range(.80f, .94f)); stage.Throw(Bit.Crumb, mouth, Vector3.down * .15f, .36f, n == 0 ? 10 : 5, new Color32(226, 170, 96, 255), .0066f, 2.8f); });
        }
    }

    internal sealed class ChestnutsView : GoodsView
    {
        internal const float Cools = 260; readonly ChestnutsBody body; float puff, pop, glow; Light warm;
        internal ChestnutsView(Transform parent) { body = new ChestnutsBody(parent); Root = body.Root.gameObject; }
        internal override void Frame(in GoodsHand h)
        {
            float heat = Actor < 0 ? .8f : Mathf.Lerp(.10f, 1, Mathf.Exp(-Stage.Since(One.Born) / (Cools * .45f))); 
            // A bag of nuts is held upright, wherever one looks.
            var turn = Actor < 0 ? h.Turn : h.Body * Quaternion.Euler(10, 0, h.Own ? 7 : 4); if (h.Own) turn = Quaternion.Slerp(turn, h.Turn, .25f); var grip = h.Grip + turn * Vector3.down * .012f;
            body.Far(h.Far > 3.2f); body.Left(One.Uses); glow = Mathf.Lerp(glow, 1, h.Dt * 3); body.Warm(heat * (.85f + .15f * glow)); body.Root.SetPositionAndRotation(grip, turn); if (Actor < 0) return;
            var mouth = grip + turn * Vector3.up * (.062f * GoodsModels.Size); puff -= h.Dt;
            if (puff <= 0 && h.Far < 14) { puff = Mathf.Lerp(.42f, .095f, heat) * (h.Far > 6 ? 2 : 1); Stage.Throw(Bit.Steam, mouth + Random.insideUnitSphere * .024f, Vector3.up * .15f, .030f, 1, new Color32(235, 238, 246, (byte)(44 + 96 * heat)), .078f, 2.1f); }
            pop -= h.Dt; if (pop <= 0) { pop = Random.Range(1.1f, 3.6f) / Mathf.Max(.3f, heat); if (h.Far < 7 && One.Uses > 0 && heat > .22f) { glow = 2.4f; Stage.Sound("goods_pop", mouth, .20f * heat + .05f, Random.Range(.85f, 1.25f)); Stage.Throw(Bit.Spark, mouth, Vector3.up * .55f, .32f, Random.Range(1, 5), new Color32(255, 170, 70, 255), .0060f, .55f); } }
            bool light = h.Far < 4 && heat > .15f; if (light && !warm) { warm = new GameObject("Warmth").AddComponent<Light>(); warm.transform.SetParent(body.Root, false); warm.transform.localPosition = Vector3.up * .075f; warm.type = LightType.Point; warm.color = new Color(1, .56f, .22f); warm.range = .75f; warm.shadows = LightShadows.None; }
            if (warm) { warm.enabled = light; warm.intensity = heat * (.42f + .10f * Mathf.Sin(Time.unscaledTime * 2.3f) + .22f * (glow - 1)); }
        }
        internal override void Did(GoodsDid d)
        {
            if (d.What != GoodsDid.Bite || !Root) return; int left = (int)(d.V & 0xff); var stage = Stage; float heat = Mathf.Exp(-stage.Since(One.Born) / (Cools * .45f)); var nut = GoodsModels.Piece(stage.Loose, "Chestnut", "chestnut", GoodsModels.Nut).gameObject;
            nut.transform.SetPositionAndRotation(body.Root.TransformPoint(ChestnutsBody.Top(left)), body.Root.rotation); stage.Sound("goods_rustle", nut.transform.position, .22f, Random.Range(.95f, 1.1f)); stage.StartCoroutine(Peel(stage, nut, d.Actor, d.Other, heat));
        }
        /// Out of the bag, turned over once in the fingers, cracked open: the shell falls, the kernel steams and is eaten.
        static System.Collections.IEnumerator Peel(GoodsStage stage, GameObject nut, int owner, int eater, float heat)
        {
            var from = nut.transform.position; var turn = nut.transform.rotation; Vector3 at = from; GoodsHand h = default;
            for (float t = 0; t < 1 && nut; t += Time.unscaledDeltaTime / .55f)
            {
                if (stage.Pose(eater, out h)) at = h.Own ? h.Lips + h.Face * new Vector3(.02f, .025f, .20f) : h.Lips + h.Body * new Vector3(.05f, -.10f, .10f); float e = t * t * (3 - 2 * t); nut.transform.position = Vector3.Lerp(from, at, e) + Vector3.up * (Mathf.Sin(e * Mathf.PI) * .05f);
                nut.transform.rotation = Quaternion.Slerp(turn, h.Face * Quaternion.Euler(-8, 180, 0), e) * Quaternion.Euler(0, 0, Mathf.Sin(e * Mathf.PI) * 50); yield return null;
            }
            for (float t = 0; t < .28f && nut; t += Time.unscaledDeltaTime) { nut.transform.position += Random.insideUnitSphere * .0009f; yield return null; } if (!nut) yield break;
            stage.Sound("goods_nut", at, .40f, Random.Range(.94f, 1.1f)); var kernel = GoodsModels.Piece(stage.Loose, "Kernel", "kernel", GoodsModels.Nut).gameObject; var block = new MaterialPropertyBlock(); block.SetFloat("_Kernel", 1); block.SetFloat("_Heat", 0); kernel.GetComponent<MeshRenderer>().SetPropertyBlock(block); kernel.transform.SetPositionAndRotation(nut.transform.position, nut.transform.rotation);
            foreach (int side in new[] { -1, 1 })
            {
                var half = GoodsModels.Piece(stage.Loose, "Shell", "shell", GoodsModels.Nut).gameObject; half.transform.SetPositionAndRotation(nut.transform.position, nut.transform.rotation * Quaternion.Euler(0, side < 0 ? 180 : 0, 0)); half.GetComponent<MeshRenderer>().SetPropertyBlock(null);
                stage.Fall(half, nut.transform.rotation * new Vector3(side * .45f, .5f, .1f), new Vector3(300, 120 * side, 260 * side), 10, .006f, null, side > 0 ? () => stage.Sound("goods_tick", half ? half.transform.position : at, .12f, .8f) : null);
            }
            stage.Throw(Bit.Crumb, at, Vector3.up * .2f, .35f, 5, new Color32(92, 44, 20, 255), .0045f, 2.4f); Object.Destroy(nut); for (int k = 0; k < 4; k++) stage.Throw(Bit.Steam, at, Vector3.up * .12f, .03f, 1, new Color32(240, 240, 246, (byte)(40 + 70 * heat)), .045f, 1.5f);
            for (float t = 0; t < .34f && kernel; t += Time.unscaledDeltaTime) { kernel.transform.rotation = Quaternion.AngleAxis(Time.unscaledDeltaTime * 160, h.Face * Vector3.up) * kernel.transform.rotation; yield return null; }
            if (kernel) stage.Eat(kernel, eater, .26f, (n, mouth) => { stage.Sound("goods_soft", mouth, n == 0 ? .30f : .18f, Random.Range(.94f, 1.08f)); if (n == 0) stage.Throw(Bit.Crumb, mouth, Vector3.down * .1f, .2f, 4, new Color32(236, 190, 110, 255), .0045f, 2); if (n == 1 && heat > .3f) stage.Throw(Bit.Steam, mouth, stage.Pose(eater, out var e) ? e.Face * new Vector3(0, .02f, .28f) : Vector3.up * .1f, .03f, 4, new Color32(240, 242, 250, 70), .05f, 1.2f); });
        }
    }
}
