using UnityEngine;

namespace StarlightCabaret
{
    // The baskets' ornaments in a guest's hand and on the tree (kind 32; Server/src/great_tree.rs): with empty hands one takes from
    // the basket one looks at, with one in the hand the nearest free place where one looks shows itself, E hangs it there.
    // Anybody's sets swinging and says whose it is; one's own comes down again.
    internal sealed class OrnamentKind : GoodsKind
    {
        internal OrnamentKind() : base(Goods.Ornament, L.T("Ёлочная игрушка")) { }
        internal override string Line => L.T("из корзин под большой ёлкой: повесить на ветку");
        static GoodsStage Stage => GoodsStage.Instance;
        /// Which figure of glass lies on top of the basket: one reads its name before one takes it.
        static int top = Random.Range(0, 60); static string Glass(int what, uint v) => what == 1 && GreatTreeToys.Here ? L.T(GreatTreeToys.Names[v % GreatTreeToys.Kinds]) : L.T(GreatTreeOrnaments.Names[Mathf.Clamp(what, 1, GreatTreeOrnaments.Kinds)]);
        internal override string Tap(GoodsOne s) => BaubleTree.AtTree(Stage) ? BaubleTree.Free(Stage) >= 0 ? L.T("Повесить на ёлку") + (s.Phase == 1 && GreatTreeToys.Here ? ": " + Glass(1, s.Which) : "") : null : null;
        internal override string Note(GoodsOne s) => BaubleTree.AtTree(Stage) ? BaubleTree.Free(Stage) >= 0 ? null : L.T("Посмотрите на свободную ветку поближе") : L.T("Место этой игрушке — на большой ёлке во дворе");
        internal override string Offer(GoodsOne s) => BaubleTree.AtTree(Stage) ? null : L.T("Подарить игрушку");
        internal override bool Does(GoodsOne s) { int seat = BaubleTree.Free(Stage); if (seat >= 0) Goods.Hang(seat); return true; }
        internal override string Near(GoodsStage stage)
        {
            if (GreatTree.Phase == GreatTree.Lever && GreatTree.AtLever) return GreatTree.Pushing ? L.T("Отпустить рычаг") : L.T("Взяться за рычаг: вместе легче");
            // What one looks at comes first: an ornament on its bough, a basket of them; the basket on the rope only when neither is meant.
            int k = BaubleTree.Aimed(stage); if (k < 0 || BaubleTree.What(k) < 1) { int what = Basket(); if (what > 0) return L.T("Взять из корзины") + ": " + Glass(what, (uint)top); return k >= 0 ? null : GreatTree.Hoist?.Hint(); }
            return BaubleTree.Own(k) ? L.T("Снять свою игрушку") : L.T("Качнуть игрушку") + " · " + BaubleTree.Whose(k);
        }
        internal override void DoNear() { if (GreatTree.Phase == GreatTree.Lever && GreatTree.AtLever) { GreatTree.LayHands(!GreatTree.Pushing); return; } int k = BaubleTree.Aimed(Stage), what = k >= 0 && BaubleTree.What(k) > 0 ? 0 : Basket(); if (what > 0) { GreatTree.TakeFrom(what, what == 1 ? top : Random.Range(0, 60)); if (what == 1) top = (top + Random.Range(1, 14)) % 56; Stage.Sound("tree_basket", Camera.main.transform.position + Camera.main.transform.forward * .8f, .5f); return; }
            if (k < 0) { GreatTree.Hoist?.Press(); return; } if (BaubleTree.What(k) < 1) return; if (BaubleTree.Own(k)) Goods.Unhang(k); else Goods.Touch(k); }
        internal override bool Heard(GoodsStage stage, GoodsDid d) { if ((d.V & 15) != 3) return false; BaubleTree.Ting(stage, d.Other, (d.V >> 4 & 1) != 0, d.Actor); return true; }
        internal override GoodsView View(GoodsStage stage, Transform parent, GoodsOne one) => new OrnamentGoods(parent);
        internal override GoodsOne Sample => new() { Kind = Kind, Uses = 1, Id = 1, Phase = 1, Which = 0 };
        /// The basket one looks at from close by (0: none).
        static int Basket()
        {
            var cam = Camera.main; if (!cam || GreatTree.Foot is not { } foot) return 0; var eye = cam.transform.position; int best = 0; float off = .30f;
            for (int k = 1; k <= GreatTreeOrnaments.Baskets; k++) { var to = foot + GreatTreeOrnaments.Basket(k) + Vector3.up * .28f - eye; float far = to.magnitude; if (far > 2.5f) continue; float o = Vector3.Cross(cam.transform.forward, to / far).magnitude; if (Vector3.Dot(cam.transform.forward, to) > 0 && o < off) { off = o; best = k; } }
            return best;
        }
    }
    /// Hangs from two fingers by its loop and swings with every step.
    internal sealed class OrnamentGoods : GoodsView
    {
        MeshFilter shape; int what = -1; uint which; Vector2 lean, speed; Vector3 was, going; bool began; Mesh made;
        internal OrnamentGoods(Transform parent) { Root = new GameObject("Goods ornament"); Root.transform.SetParent(parent, false); }
        internal override void Frame(in GoodsHand h)
        {
            bool glass = One.Phase == 1 && GreatTreeToys.Here; var paint = glass ? GreatTree.Look?.Toy : GreatTree.Look?.Solid; if (!paint) return; if (!shape) { var go = new GameObject("Ornament") { layer = Root.layer }; go.transform.SetParent(Root.transform, false); shape = go.AddComponent<MeshFilter>(); var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = paint; }
            if (what != One.Phase || which != One.Which) { what = One.Phase; which = One.Which; if (made) Object.Destroy(made); shape.GetComponent<MeshRenderer>().sharedMaterial = paint; if (glass) { shape.sharedMesh = made = GreatTreeToys.One(which); } else { var s = new GreatTreeStand.Shape(); GreatTreeOrnaments.Make(s, Mathf.Clamp(what, 1, GreatTreeOrnaments.Kinds), (int)which, Vector3.zero, Quaternion.identity); made = s.Bake("Ornament in a hand"); shape.sharedMesh = made; } }
            var top = h.Actor < 0 ? h.Grip + Vector3.up * .08f : h.Grip + h.Body * new Vector3(h.Own ? -.02f : 0, h.Own ? .12f : .16f, .04f); float dt = Mathf.Clamp(h.Dt, .001f, .05f); var v = (top - was) / dt; if (!began || v.magnitude > 9) { began = true; v = Vector3.zero; going = v; } var pull = Quaternion.Inverse(h.Body) * Vector3.ClampMagnitude((v - going) / dt, 30); was = top; going = v;
            // A candle stands on its clip, everything else is a pendulum of a hand's length.
            if (what != 7) for (int n = 0; n < 3; n++) { float q = dt / 3; speed += new Vector2(-pull.z, pull.x) * (q * 9) - lean * (q * 78) - speed * (q * 1.5f); lean = Vector2.ClampMagnitude(lean + speed * q, 58); }
            Root.transform.SetPositionAndRotation(top, h.Actor < 0 ? h.Turn : h.Body * Quaternion.Euler(0, h.Own ? 170 : 0, 0)); shape.transform.localRotation = Quaternion.Euler(lean.x, 0, lean.y);
        }
        internal override void Dispose() { if (made) Object.Destroy(made); base.Dispose(); }
    }
}
