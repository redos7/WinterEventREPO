using UnityEngine;

namespace StarlightCabaret
{
    // The five treats as the keys and the stall know them; what each looks like is in its own file.
    internal sealed class MandarinKind : GoodsKind
    {
        internal const int Whole = 0, Peeling = 1, Peeled = 2;
        internal MandarinKind() : base(Goods.Mandarin, L.T("Мандарин")) { }
        internal override string Line => L.T("почистить, поделиться или бросить");
        internal override string Tap(GoodsOne s) => s.Phase == Whole ? L.T("Почистить") : s.Phase == Peeled ? L.T("Съесть дольку") : null;
        // (With a friend before one, holding the key gives; it is thrown at friends from further off.)
        internal override bool Throws(GoodsOne s) => s.Phase != Peeling && !GoodsStage.Offering;
        internal override void World(GoodsStage stage, GoodsDid d, bool fresh) { if (d.What == GoodsDid.Burst) MandarinView.Burst(stage, d, fresh); }
        internal override bool GivesHeld(GoodsOne s) => true;
        internal override string Offer(GoodsOne s) => s.Phase == Whole ? L.T("Отдать мандарин") : s.Phase == Peeled ? L.T("Угостить долькой") : null;
        internal override string Beg(GoodsOne s) => s.Phase == Peeled ? L.T("Взять дольку") : null;
        internal override GoodsView View(GoodsStage stage, Transform parent, GoodsOne one) => new MandarinView(parent);
        internal override GoodsOne Sample => new() { Kind = Kind, Uses = 8, Id = 1 };
    }
    internal sealed class CookieKind : GoodsKind
    {
        internal const int Whole = 0, Opens = 1, Read = 2, Slip = 3;
        internal CookieKind() : base(Goods.Cookie, L.T("Печенье с предсказанием")) { }
        internal override string Line => L.T("разломить и прочесть всем вокруг");
        internal override string Tap(GoodsOne s) => s.Phase == Whole ? L.T("Разломить") : s.Phase == Read ? L.T("Съесть половинку") : s.Phase == Slip ? L.T("Отпустить записку") : null;
        internal override bool GivesHeld(GoodsOne s) => true;
        internal override string Offer(GoodsOne s) => s.Phase == Whole ? L.T("Отдать печенье") : s.Phase == Read ? L.T("Угостить половинкой") : null;
        internal override string Beg(GoodsOne s) => s.Phase == Read ? L.T("Взять половинку") : null;
        internal override GoodsView View(GoodsStage stage, Transform parent, GoodsOne one) => new CookieView(parent);
        internal override GoodsOne Sample => new() { Kind = Kind, Uses = 2, Id = 1 };
    }
    internal sealed class LollipopKind : GoodsKind
    {
        internal LollipopKind() : base(Goods.Lollipop, L.T("Петушок на палочке")) { }
        internal override string Line => L.T("леденец, на котором можно свистеть");
        internal override string Tap(GoodsOne s) => s.Uses > 1 ? L.T("Лизнуть") : L.T("Разгрызть");
        internal override string Hold(GoodsOne s) => L.T("свистеть");
        internal override bool HoldLasts => true;
        internal override bool GivesHeld(GoodsOne s) => true;
        internal override string Offer(GoodsOne s) => s.Uses == Goods.Whole(Kind) ? L.T("Отдать петушка") : null;
        internal override GoodsView View(GoodsStage stage, Transform parent, GoodsOne one) => new LollipopView(parent, one != null && one.Which == 2);
        internal override GoodsOne Sample => new() { Kind = Kind, Uses = 16, Id = 1 };
        internal override Quaternion Portrait => Quaternion.Euler(0, 12, -14);
    }
    internal sealed class SushkiKind : GoodsKind
    {
        internal SushkiKind() : base(Goods.Sushki, L.T("Связка сушек")) { }
        internal override string Line => L.T("на шею: друзья откусывают тоже");
        internal override string Tap(GoodsOne s) => L.T("Откусить сушку");
        internal override string Hold(GoodsOne s) => L.T("надеть на шею");
        internal override bool GivesHeld(GoodsOne s) => true;
        internal override string Offer(GoodsOne s) => s.Uses == Goods.Whole(Kind) ? L.T("Отдать связку") : L.T("Угостить сушкой");
        internal override string Beg(GoodsOne s) => L.T("Откусить сушку");
        internal override GoodsView View(GoodsStage stage, Transform parent, GoodsOne one) => new SushkiView(parent);
        internal override GoodsOne Sample => new() { Kind = Kind, Uses = 9, Id = 1 };
        internal override Quaternion Portrait => Quaternion.identity;
    }
    internal sealed class ChestnutsKind : GoodsKind
    {
        internal ChestnutsKind() : base(Goods.Chestnuts, L.T("Горячие каштаны")) { }
        internal override string Line => L.T("греют руки, хватит на компанию");
        internal override string Tap(GoodsOne s) => L.T("Очистить и съесть");
        internal override bool GivesHeld(GoodsOne s) => true;
        internal override string Offer(GoodsOne s) => L.T("Угостить каштаном");
        internal override string Beg(GoodsOne s) => L.T("Взять каштан");
        internal override GoodsView View(GoodsStage stage, Transform parent, GoodsOne one) => new ChestnutsView(parent);
        internal override GoodsOne Sample => new() { Kind = Kind, Uses = 6, Id = 1 };
        internal override Quaternion Portrait => Quaternion.Euler(-24, 12, 6);
    }
}
