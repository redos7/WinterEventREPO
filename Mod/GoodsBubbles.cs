using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    // Soap bubbles in the hall and in the frost (goods_glass.rs, BubbleLook.cs): a tap is a string of small ones, a long breath a
    // big one, and one breath too long bursts it in one's face. Anybody may put a finger into one.
    internal sealed class BubblesKind : GoodsKind
    {
        internal BubblesKind() : base(Goods.Bubbles, L.T("Мыльные пузыри")) { }
        internal override string Line => L.T("на морозе они застывают и звенят");
        internal override string Tap(GoodsOne s) => L.T("Подуть");
        internal override string Hold(GoodsOne s) => L.T("большой пузырь");
        internal override bool HoldLasts => true;
        // (Not offered by the key: both its presses are for blowing. The world would hand the flask over, `give`.)
        internal override GoodsView View(GoodsStage stage, Transform parent, GoodsOne one) => new BubblesGoods(parent);
        internal override Quaternion Portrait => Quaternion.Euler(2, 12, -4);
        internal override GoodsOne Sample => new() { Kind = Kind, Uses = 30, Id = 1 };
        internal override void World(GoodsStage stage, GoodsDid d, bool fresh) { if (d.What == GoodsDid.Out && fresh) BubblesAbout.Blown(stage, d); }
        internal override bool Heard(GoodsStage stage, GoodsDid d) { if ((d.V & 15) != 2) return false; BubblesAbout.Popped(d.V >> 8, (int)(d.V >> 4 & 15)); return true; }
        internal override string Near(GoodsStage stage) => BubblesAbout.Aimed(stage) ? L.T("Лопнуть пузырь") : null;
        internal override void DoNear() => BubblesAbout.Poke();
    }
    internal sealed class BubblesGoods : GoodsView
    {
        /// When each guest last blew a string: the ring goes to the mouth for it.
        internal static readonly Dictionary<int, double> Blew = new(); BubbleWand wand; AudioSource breath; float held;
        internal BubblesGoods(Transform parent) { Root = new GameObject("Goods bubbles"); Root.transform.SetParent(parent, false); }
        internal override void Frame(in GoodsHand h)
        {
            wand ??= new BubbleWand(Root.transform, false); float clock = ShowTime.Clock(Stage);
            if (h.Actor < 0) { wand.Draw(3, 0, h.Grip, h.Turn, h.Grip, h.Turn, 99, 0); return; }
            float before = held; held = One.Hold > 0 ? Mathf.Max(.02f, Stage.Since(One.Hold)) : 0; float since = Blew.TryGetValue(h.Actor, out double at) ? (float)(Stage.Now - at) : 99;
            var mouth = h.Own ? h.Mouth + h.Face * new Vector3(.03f, -.01f, .26f) : h.Mouth + h.Face * new Vector3(0, -.02f, .20f); wand.Draw(clock, h.Dt, h.Grip - h.Turn * Vector3.up * .02f, h.Turn, mouth, h.Face, since, held);
            ShowTime.Loop(Stage, ref breath, wand.Root.transform, "show_breath", held > BubbleFlight.Lead ? .22f + .12f * BubbleWand.Swelling(held) : 0, 6, h.Far, .9f + .25f * BubbleWand.Swelling(held)); if (held > 0 && before == 0) Stage.Sound("show_dip", h.Grip, .22f, Random.Range(.94f, 1.08f));
        }
        internal override void Did(GoodsDid d) { if (d.What == GoodsDid.Cue && (d.V & 15) == 1) { BubblesAbout.Burst(Stage, wand != null ? wand.Mouth : d.At, .15f, false); } }
        internal override void Dispose() { wand?.Drop(); base.Dispose(); }
    }
    /// All that float, lie or have just broken: told once by the world, reckoned here to the end.
    internal static class BubblesAbout
    {
        sealed class Flight { internal BubbleFlight F; internal ulong Id, Start; internal Vector3 Wind; }
        static readonly List<Flight> all = new(); static Flight aimed; static int aimedAt; static float aimAt, bumpAt; internal static int Count => all.Count; const int Most = 90;
        static bool Under(Vector3 p, out float h) { bool ok = Physics.Raycast(p + Vector3.up * .3f, Vector3.down, out var hit, 9, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore); h = ok ? hit.point.y : 0; return ok; }
        internal static void Blown(GoodsStage stage, GoodsDid d)
        {
            if (all.Count >= Most) { all[0].F.Drop(); all.RemoveAt(0); } bool cold = (d.V & 1) != 0, big = (d.V & 2) != 0; float size = big ? Mathf.Max(.02f, (d.V >> 8 & 0xff) / 255f) : 0; var wind = cold ? ShowTime.Wind * .5f + new Vector3(.05f, 0, .02f) : new Vector3(.03f, 0, -.02f);
            // (The same wind for everybody: that of the moment they were blown.)
            var f = new Flight { Id = d.Id, Start = d.Start, Wind = wind, F = new BubbleFlight(stage.transform, d.At, d.Way, (d.V >> 16) / 65536f, cold, size, wind, Under) }; f.F.Broke = (k, at, r, ice, stands) => { if (stands) stage.Sound("show_stand", at, .16f, Mathf.Lerp(1.35f, .85f, r * 7)); else Burst(stage, at, r, ice); }; all.Add(f);
            if (!big) { BubblesGoods.Blew[d.Actor] = GoodsStage.Seconds(d.Start); stage.Sound("show_dip", d.At, .20f, Random.Range(.94f, 1.08f)); stage.Sound("show_puff", d.At, .24f, Random.Range(.95f, 1.05f)); }
        }
        internal static void Burst(GoodsStage stage, Vector3 at, float size, bool ice) => stage.Sound(ice ? "show_tinkle" : "show_plop", at, ice ? Mathf.Lerp(.14f, .42f, size * 7) : Mathf.Lerp(.10f, .26f, size * 7), Mathf.Lerp(1.45f, .82f, size * 7) * Random.Range(.94f, 1.07f));
        internal static void Popped(ulong low, int n) { foreach (var f in all) if ((f.Id & 0xffffff) == low) f.F.Pop(n, now - Sec(f)); }
        static float now; static float Sec(Flight f) => (float)(GoodsStage.Seconds(f.Start) % 3600);
        internal static void Tick(GoodsStage stage, VenueModel hall)
        {
            if (all.Count == 0) return; now = ShowTime.Clock(stage); var cam = Camera.main; var eye = cam ? cam.transform.position : Vector3.zero;
            for (int i = all.Count - 1; i >= 0; i--) { var f = all[i]; float age = stage.Since(f.Start); if (f.F.Over(age)) { f.F.Drop(); all.RemoveAt(i); continue; } f.F.Draw(now, age, f.Wind, eye, true); }
            // One's own nose is a finger too: a wet or thin one that drifts into the face bursts there.
            if (!cam || Time.unscaledTime < bumpAt) return; bumpAt = Time.unscaledTime + .12f; foreach (var f in all) for (int k = 0; k < f.F.All.Length; k++) if (f.F.Where(k, stage.Since(f.Start), f.Wind, out var at, out float size) && (at - eye).magnitude < size + .17f && stage.Since(f.Start) - f.F.All[k].Born > 1.2f) { Goods.Pop(f.Id, k); f.F.Pop(k, stage.Since(f.Start)); return; }
        }
        /// The one looked at within an arm's reach.
        internal static bool Aimed(GoodsStage stage)
        {
            if (all.Count == 0) return false; if (Time.unscaledTime < aimAt) return aimed != null; aimAt = Time.unscaledTime + .06f; aimed = null; var cam = Camera.main; if (!cam) return false; float best = 1e9f;
            foreach (var f in all) for (int k = 0; k < f.F.All.Length; k++) if (f.F.Where(k, stage.Since(f.Start), f.Wind, out var at, out float size)) { var to = at - cam.transform.position; float far = to.magnitude; if (far > 2.1f) continue; float off = Vector3.Cross(cam.transform.forward, to).magnitude; if (Vector3.Dot(cam.transform.forward, to) < 0 || off > size + .05f || far > best) continue; best = far; aimed = f; aimedAt = k; } return aimed != null;
        }
        internal static void Poke() { if (aimed == null) return; Goods.Pop(aimed.Id, aimedAt); aimed.F.Pop(aimedAt, now - Sec(aimed)); aimed = null; }
        internal static void Clear() { foreach (var f in all) f.F.Drop(); all.Clear(); aimed = null; }
    }
}
