using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    // What the stall sold before there were newer goods, as things of the same one bag (Server/src/goods_classics.rs): the same
    // keys, the same hints, the same cell in the bar. In the hand none of them is a prop of the world, except a drink: a cup is
    // spilled, poured and drunk by its body, so it is a prop as long as it is out and a record while it is in the bag.
    internal static class Classic
    {
        internal const int Popper = 0, Sparkler = 1, Confetti = 2, Marshmallow = 3, Drink = 4, Drinks = 6, Cracker = 10, Ticket = 11, Kit = 12, Treat = 13, Count = 14;
        internal static bool IsDrink(int kind) => kind >= Drink && kind < Drink + Drinks;
        /// Our number of what the shop's props call by theirs (FestiveInventory.cs): 4 a firecracker, 5 a ticket.
        internal static int OfProp(int festive) => festive == FestiveShop.Petard ? Cracker : festive == FestiveShop.TrainTicket ? Ticket : festive;

        /// The marshmallow's phase: how far it is roasted in twentieths, and whether it burns.
        internal const int Burning = 64; internal static float Roast(GoodsOne s) => (s.Phase & 63) * .05f; internal static bool OnFire(GoodsOne s) => (s.Phase & Burning) != 0;

        static readonly Dictionary<int, GameObject> patterns = new(); static readonly List<Object> owned = new();
        /// The model of one, made once and copied.
        internal static GameObject Model(int kind, Transform parent)
        {
            var art = FestiveShop.Art; if (art == null) return null;
            switch (kind)
            {
                case Cracker: return art.Model(FestiveItemArt.Firecracker, parent);
                case Ticket: return art.Model(FestiveItemArt.TrainTicket, parent);
                case Kit: case Treat:
                    if (!patterns.TryGetValue(kind, out var p) || !p) { p = kind == Kit ? FestiveShop.KitBundle(null) : CatTreatArt.Model(null, owned); p.SetActive(false); Object.DontDestroyOnLoad(p); patterns[kind] = p; }
                    var go = Object.Instantiate(p, parent, false); go.SetActive(true); return go;
            }
            return IsDrink(kind) ? CabaretDrinks.Vessel(kind - Drink, parent) : art.Model(kind, parent);
        }
        internal static void Forget() { foreach (var p in patterns.Values) if (p) Object.Destroy(p); patterns.Clear(); foreach (var o in owned) if (o) Object.Destroy(o); owned.Clear(); }
    }

    /// One of them in a hand (or in its picture).
    internal sealed class ClassicView : GoodsView
    {
        readonly int kind; GameObject model; float colour = -1, steam; Vector3 middle; Quaternion lean = Quaternion.identity; float size = 1, reach; AudioSource hiss;
        internal ClassicView(int kind, Transform parent) { this.kind = kind; Root = new GameObject("Goods classic " + kind); Root.transform.SetParent(parent, false); Make(); }
        void Make()
        {
            model = Classic.Model(kind, Root.transform); if (!model) return; model.transform.localPosition = Vector3.zero;
            // Those with a handle are held by it (their origin); the others round the middle.
            if (kind >= Classic.Confetti && kind != Classic.Marshmallow) { var f = model.GetComponentInChildren<MeshFilter>(); if (f && f.sharedMesh) middle = f.sharedMesh.bounds.center; }
            if (kind == Classic.Ticket) lean = Quaternion.Euler(-20, 0, 0); if (kind == Classic.Treat) lean = Quaternion.Euler(-14, 0, 18); if (kind == Classic.Kit) size = .72f;
        }
        internal override void Frame(in GoodsHand h)
        {
            if (!model) { Make(); if (!model) return; }
            // The skewer is held out where the world says there is a fire for it (goods_classics.rs, SKEWER_OUT).
            reach = Mathf.MoveTowards(reach, kind == Classic.Marshmallow && One != null && One.Hold > 0 ? 1 : 0, h.Dt * 4);
            var turn = h.Turn * lean; if (reach > 0) turn = Quaternion.Slerp(turn, h.Face * Quaternion.Euler(78, 0, 0), .75f * reach); Root.transform.SetPositionAndRotation(h.Grip - (h.Actor < 0 ? Vector3.zero : h.Turn * Vector3.up * .05f) + h.Face * Vector3.forward * (.22f * reach), turn); model.transform.localRotation = Quaternion.identity; model.transform.localScale = Vector3.one * size; model.transform.localPosition = -middle * size;
            if (kind == Classic.Cracker && One != null && h.Actor >= 0) Fuse(h);
            if (kind != Classic.Marshmallow || One == null || FestiveShop.Art == null) return;
            float look = FestiveItemArt.RoastLook(Classic.Roast(One)); if (Mathf.Abs(look - colour) > .004f) { colour = colour < 0 ? look : Mathf.MoveTowards(colour, look, Mathf.Max(h.Dt * .5f, .004f)); FestiveShop.Art.Toast(model, colour); }
            if (h.Actor >= 0 && One.Hold > 0 && h.Far < 12) FestiveShop.Art.RoastSteam(model, colour, ref steam);
        }
        /// The fuse burns down in the hand as it does on a thrown one (FestivePetards.cs).
        void Fuse(in GoodsHand h)
        {
            float gone = One.Phase == 0 ? 0 : Mathf.Clamp01(Stage.Since(One.Since) / 2.8f); FestiveShop.Art?.FuseHeat(model, Mathf.Lerp(.058f, .012f, gone), One.Phase != 0);
            ShowTime.Loop(Stage, ref hiss, Root.transform, "fx_petard_fuse_hiss", One.Phase != 0 ? .34f : 0, 9, h.Far); if (One.Phase != 0) model.transform.localRotation = Quaternion.Euler(Random.insideUnitSphere * (1 + 3 * gone));
        }
        internal override void Did(GoodsDid d) { if (d.What == GoodsDid.Bite) FestiveShop.Art?.CookSound(Tip, true); }
        /// Where it burns, goes off, is lit: the end away from the hand.
        internal Vector3 Tip => model ? model.transform.TransformPoint(0, kind == Classic.Sparkler ? .316f : kind == Classic.Popper ? .140f : kind == Classic.Marshmallow ? .29f : .1f, 0) : Root.transform.position;
    }

    internal class ClassicKind : GoodsKind
    {
        readonly string line, tap; readonly Quaternion portrait;
        internal ClassicKind(int kind, string name, string line, string tap, Quaternion? portrait = null) : base(kind, name) { this.line = line; this.tap = tap; this.portrait = portrait ?? Quaternion.Euler(12, -14, -28); }
        internal override string Line => line;
        internal override string Tap(GoodsOne s) => tap;
        internal override bool Throws(GoodsOne s) => Kind != Classic.Kit && Kind != Classic.Treat;
        internal override string Offer(GoodsOne s) => L.T("Отдать");
        internal override GoodsView View(GoodsStage stage, Transform parent, GoodsOne one) => new ClassicView(Kind, parent);
        internal override Quaternion Portrait => portrait;
        internal override GoodsOne Sample => new() { Kind = Kind, Uses = 1, Id = 1 };
        /// Where its far end is, held in one's own hand.
        protected static Vector3 Tip { get { var cam = Camera.main; return cam ? cam.transform.TransformPoint(0, -.05f, .5f) : Vector3.zero; } }
    }
    internal sealed class SparklerKind : ClassicKind
    {
        internal SparklerKind(string line) : base(Classic.Sparkler, FestiveShop.Names[1], line, null, Quaternion.Euler(12, -14, -34)) { }
        internal override string Tap(GoodsOne s) => FestiveShop.FlameNear(Tip) ? L.T("Зажечь от огня") : L.T("Зажечь бенгальский огонь");
        // One burns in the other hand: held, the key sticks that one into the snow.
        internal override string Hold(GoodsOne s) => FestiveShop.OwnSpark ? L.T("воткнуть горящий") : null;
        internal override bool DoesHeld(GoodsOne s) { Goods.Plant(); return true; }
    }
    internal sealed class MarshmallowKind : ClassicKind
    {
        internal MarshmallowKind(string line) : base(Classic.Marshmallow, FestiveShop.Names[3], line, null, Quaternion.Euler(12, -14, -34)) { }
        internal override string Tap(GoodsOne s) => !Classic.OnFire(s) && Classic.Roast(s) >= .349f ? L.T("Съесть маршмеллоу") : null;
        internal override string Note(GoodsOne s) => Classic.OnFire(s) ? L.T("Горит! Встряхните, чтобы задуть") : Classic.Roast(s) >= .349f ? null : Classic.Roast(s) > .04f ? L.T("Маршмеллоу ") + FestiveShop.RoastStage(Classic.Roast(s)) + L.T("  •  держите над огнём") : L.T("Поднесите маршмеллоу к огню");
    }
    internal sealed class CrackerKind : ClassicKind
    {
        internal CrackerKind(string line) : base(Classic.Cracker, FestiveShop.Names[4], line, null, Quaternion.Euler(10, -20, -38)) { }
        internal override string Tap(GoodsOne s) => s.Phase != 0 ? L.T("Бросить!") : FestiveShop.FlameNear(Tip) ? L.T("Поджечь фитиль") : null;
        internal override string Note(GoodsOne s) => s.Phase == 0 && !FestiveShop.FlameNear(Tip) ? L.T("Поднесите фитиль к огню") : null;
        internal override string Offer(GoodsOne s) => s.Phase == 0 ? L.T("Отдать") : null;
    }
    internal sealed class DrinkKind : ClassicKind
    {
        internal DrinkKind(int cup) : base(Classic.Drink + cup, CabaretDrinks.Russian[cup], L.T("глоток за глотком, или одним махом"), null, Quaternion.Euler(14, -24, 0)) { }
    }
}
