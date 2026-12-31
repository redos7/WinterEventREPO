using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    // The market stall's bill of fare, on the game's own pop-up page: three departments (drinks and treats, for the evening, fireworks),
    // each a page of cards. A card is a stock menu button (hover, click, gamepad focus and sound are the game's) with a picture of the real
    // thing and its price; what one does with it stands in one line below, for the card one looks at.
    internal sealed class CabaretStallMenu : MonoBehaviour
    {
        /// What a card sells. `Goods`: the newer things, kinds of 20 and up (Goods.cs).
        enum Shop { Drink, Festive, Kit, Treat, Goods }
        readonly struct Item { internal readonly Shop Shop; internal readonly int Kind; internal Item(Shop shop, int kind = 0) { Shop = shop; Kind = kind; } }
        // Dimensions in the menu's native 720 × 405 canvas.
        const int Drinks = CabaretDrinks.Stock, Columns = 5, Rows = 3, Departments = 3;
        const float CardWidth = 131f, CardHeight = 86f, Gap = 5f, GridTop = 126f, Picture = 56f;
        static readonly HarmonyLib.AccessTools.FieldRef<MenuPage, MenuPage> Under = HarmonyLib.AccessTools.FieldRefAccess<MenuPage, MenuPage>("pageUnderThisPage");
        static readonly HarmonyLib.AccessTools.FieldRef<MenuManager, MenuPage> Current = HarmonyLib.AccessTools.FieldRefAccess<MenuManager, MenuPage>("currentMenuPage");
        static CabaretStallMenu shown; static int lastDepartment;
        readonly List<Item> items = new List<Item>(); readonly List<(int page, int row, int column, int inRow)> places = new List<(int, int, int, int)>(); readonly List<int> departmentOf = new List<int>();
        MenuButton[] cards, tabs; TextMeshProUGUI[] notes; RawImage[] pictures; MenuButton more; int page; bool wants;
        MenuPagePopUp popup; CabaretDrinks drinks; TextMeshProUGUI purse, line; CanvasGroup beneath; float beneathAlpha, refreshed, nextBuy;
        internal static bool Shown => shown;
        /// For the checks: every card's department, name and what stands under it; and a department opened.
        internal static string[] Cards => shown ? shown.cards.Select((c, i) => shown.departmentOf[shown.places[i].page] + " " + shown.NameOf(shown.items[i]) + " | " + shown.notes[i].text + " | " + shown.LineOf(shown.items[i]) + (shown.pictures[i].enabled ? "" : " | no picture")).ToArray() : new string[0];
        internal static void Department(int which) { if (shown) shown.OpenDepartment(which); }

        internal static void Open(CabaretDrinks drinks)
        {
            if (shown || !MenuManager.instance) return;
            // A pop-up stands on a page; in the middle of the game there is none, so the pause page is put under it
            // (unseen), and leaving the stall leaves both.
            if (!Current(MenuManager.instance)) MenuManager.instance.PageOpen(MenuPageIndex.Escape);
            MenuManager.instance.PagePopUp(L.T("Лавка"), Color.white, "", L.T("Назад"), false);
            var popup = MenuPagePopUp.instance;
            var menu = popup.gameObject.AddComponent<CabaretStallMenu>();
            menu.drinks = drinks;
            menu.Build(popup);
        }

        /// Where one of the newer goods stands. A number that nobody has named here is something for the evening.
        internal static int DepartmentOf(int kind) => kind >= 20 && kind <= 24 || kind == 29 ? 0 : kind == Goods.Fountain || kind >= 40 && kind < 60 ? 2 : 1;
        /// The departments as this world stocks them, fifteen cards to a page.
        void Stock()
        {
            int stock = FestiveShop.StockKinds; var rows = new[] { new List<Item>(), new List<Item>(), new List<Item>() };
            for (int k = 0; k < Drinks; k++) rows[0].Add(new Item(Shop.Drink, k));
            if (stock > 3) rows[0].Add(new Item(Shop.Festive, 3));
            foreach (int k in new[] { 0, 1, 2, 4 }) if (k < stock) rows[2].Add(new Item(Shop.Festive, k));
            foreach (var g in Goods.OnSale) rows[DepartmentOf(g.Kind)].Add(new Item(Shop.Goods, g.Kind));
            if (FestiveShop.KitPrice > 0) rows[1].Add(new Item(Shop.Kit)); if (FestiveShop.TreatPrice > 0) rows[1].Add(new Item(Shop.Treat));
            for (int d = 0; d < Departments; d++)
                for (int from = 0; from < rows[d].Count; from += Columns * Rows)
                {
                    int count = Mathf.Min(Columns * Rows, rows[d].Count - from), sheet = departmentOf.Count; departmentOf.Add(d);
                    for (int i = 0; i < count; i++) { int row = i / Columns; items.Add(rows[d][from + i]); places.Add((sheet, row, i % Columns, Mathf.Min(Columns, count - row * Columns))); }
                }
        }

        void Build(MenuPagePopUp popup)
        {
            this.popup = popup; shown = this; Stock();
            cards = new MenuButton[items.Count]; notes = new TextMeshProUGUI[items.Count]; pictures = new RawImage[items.Count]; tabs = new MenuButton[Departments];
            var page = popup.GetComponent<MenuPage>();
            popup.bodyTextMesh.raycastTarget = false;
            var under = Under(page); beneath = under ? under.GetComponent<CanvasGroup>() : null;
            if (beneath) { beneathAlpha = beneath.alpha; beneath.alpha = 0; }
            // Stretch the native sliced dialog behind the grid. Keep its sprite, tint and scaling.
            var panel = (RectTransform)popup.transform.Find("Panel");
            float width = Columns * CardWidth + (Columns - 1) * Gap + 24f, height = 392f;
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width / panel.localScale.x);
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height / panel.localScale.y);
            var selectionBox = page.GetComponentInChildren<MenuSelectionBox>(true);
            var header = (RectTransform)page.menuHeader.transform.parent;
            header.anchoredPosition = Vector2.up * 187f;
            page.menuHeader.enableAutoSizing = false; page.menuHeader.fontSize *= .55f; page.menuHeader.textWrappingMode = TextWrappingModes.NoWrap;

            TextMeshProUGUI Words(string name, float y, float size, Color colour)
            {
                var t = Instantiate(popup.bodyTextMesh, transform, false); t.name = name; Place(t.rectTransform, -width / 2, y, width, size + 3); t.margin = Vector4.zero; t.enableAutoSizing = false; t.fontSize = size;
                t.alignment = TextAlignmentOptions.Center; t.textWrappingMode = TextWrappingModes.NoWrap; t.raycastTarget = false; t.color = colour; t.text = ""; return t;
            }
            // What one has to spend, under the title; what the card one looks at is for, under the cards.
            purse = Words("Purse", 151.5f, 11.5f, new Color(1f, .86f, .4f, 1)); line = Words("What it is for", GridTop - Rows * (CardHeight + Gap) - 14f, 11.5f, new Color(.86f, .90f, .95f, 1));

            string[] names = { L.T("Напитки и угощения"), L.T("Для вечера"), L.T("Фейерверки") }; float[] wide = { 236f, 176f, 176f }; float at = -(wide.Sum() + 2 * 8) / 2;
            for (int d = 0; d < Departments; d++)
            {
                int which = d; var tab = tabs[d] = Instantiate(popup.okButton, transform, false); tab.name = "Department " + (d + 1); tab.resizeButton = false; tab.customHoverArea = true; tab.holdLogic = false;
                Place((RectTransform)tab.transform, at, GridTop + 5f, wide[d], 21f); at += wide[d] + 8; CabaretPauseMenu.SetAction(tab, names[d], () => OpenDepartment(which));
                var label = tab.GetComponentInChildren<TextMeshProUGUI>(); label.enableAutoSizing = true; label.fontSizeMin = 9; label.fontSizeMax = 15; label.alignment = TextAlignmentOptions.Center; label.textWrappingMode = TextWrappingModes.NoWrap; label.margin = Vector4.zero; Inside(label.rectTransform, 0, 0, wide[d], 21f);
            }
            for (int i = 0; i < items.Count; i++) BuildCard(popup.okButton, i);

            var back = popup.okButton; float foot = GridTop - Rows * (CardHeight + Gap) - 46f;
            back.resizeButton = false;
            Place((RectTransform)back.transform, -56f, foot, 112f, 27f);
            CabaretPauseMenu.SetAction(back, L.T("Назад"), Leave);
            if (departmentOf.Count > departmentOf.Distinct().Count())
            {
                more = Instantiate(popup.okButton, transform, false); more.name = "More of this"; more.resizeButton = false;
                Place((RectTransform)more.transform, width / 2 - 190f, foot, 170f, 27f); CabaretPauseMenu.SetAction(more, L.T("Ещё товары"), () => Leaf(1));
            }
            OpenDepartment(departmentOf.Contains(lastDepartment) ? lastDepartment : 0);
            Refresh();
            var pad=PadPage.On(popup);pad.OwnWiring=true;pad.Start=()=>cards[First()].transform;pad.Back=()=>{Leave();return true;};pad.Tab=by=>Step(by);pad.Turn=Leaf;
            // The game's blue box lies behind its words; over the cards it hid just the thing one was about to buy. So it stands between the panel and the cards.
            if (selectionBox) { if (panel && selectionBox.transform.parent == panel.parent) selectionBox.transform.SetSiblingIndex(panel.GetSiblingIndex() + (selectionBox.transform.GetSiblingIndex() < panel.GetSiblingIndex() ? 0 : 1)); else selectionBox.transform.SetAsLastSibling(); } wants = true;
        }
        int First() => places.FindIndex(p => p.page == page);
        void Step(int by) { int d = departmentOf[page]; for (int k = 0; k < Departments; k++) { d = (d + by + Departments) % Departments; if (departmentOf.Contains(d)) break; } OpenDepartment(d); }
        void OpenDepartment(int d) { int first = departmentOf.IndexOf(d); if (first >= 0) Turn(first); }
        /// The next page of the same department, or back to its first.
        void Leaf(int by) { int d = departmentOf[page], first = departmentOf.IndexOf(d), count = departmentOf.Count(x => x == d); Turn(first + (page - first + by + count) % count); }
        void Turn(int to)
        {
            page = to; int d = lastDepartment = departmentOf[page];
            for (int i = 0; i < cards.Length; i++) cards[i].gameObject.SetActive(places[i].page == page);
            for (int k = 0; k < Departments; k++) { tabs[k].gameObject.SetActive(departmentOf.Contains(k)); DeskKit.Colour(tabs[k], k == d ? DeskKit.Gold : DeskKit.Ink); }
            if (more) more.gameObject.SetActive(departmentOf.Count(x => x == d) > 1);
            WireNavigation(); line.text = ""; if (wants) PadMenu.Want(() => cards[First()].transform);
        }

        string NameOf(Item it) => it.Shop switch
        {
            Shop.Drink => CabaretDrinks.Russian[it.Kind], Shop.Festive => FestiveShop.Names[it.Kind], Shop.Kit => L.T("Набор для костра"), Shop.Treat => L.T("Кошачье печенье"), _ => Goods.Name(it.Kind)
        };
        string LineOf(Item it) => it.Shop switch
        {
            Shop.Drink => FestiveShop.Older ? L.T("кружка встанет на прилавок") : L.T("сразу в руку, а если занята — в инвентарь"), Shop.Kit => L.T("костёр на пять минут, погреться всем"), Shop.Treat => L.T("угостить кота у лавки"), Shop.Goods => Goods.Of(it.Kind)?.Line ?? "",
            _ => it.Kind switch { 0 => L.T("дёрнуть за нитку: хлопок и серпантин"), 1 => L.T("горит двенадцать секунд, втыкается в снег"), 2 => L.T("горсть бумажного снега"), 3 => L.T("поджарить у огня и съесть"), _ => L.T("поджечь, бросить и отойти") }
        };
        Texture PictureOf(Item it) => it.Shop switch
        {
            Shop.Drink => drinks.Picture(it.Kind), Shop.Festive => FestiveShop.Picture(it.Kind), Shop.Kit => FestiveShop.KitIcon, Shop.Treat => FestiveShop.TreatIcon, _ => Goods.Picture(it.Kind)
        };

        void BuildCard(MenuButton template, int i)
        {
            var card = cards[i] = Instantiate(template, transform, false); var (_, row, column, inRow) = places[i];
            card.name = "Stall item " + (i + 1);
            card.resizeButton = false;
            card.customHoverArea = true;
            card.holdLogic = false;
            const float w = CardWidth; float total = inRow * w + (inRow - 1) * Gap;
            Place((RectTransform)card.transform, -total / 2 + column * (w + Gap), GridTop - CardHeight - row * (CardHeight + Gap), w, CardHeight);
            var it = items[i]; CabaretPauseMenu.SetAction(card, NameOf(it), () => Buy(i));

            var image = pictures[i] = new GameObject("Picture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            image.transform.SetParent(card.transform, false);
            image.raycastTarget = false;
            Inside(image.rectTransform, (w - Picture) / 2, CardHeight - Picture, Picture, Picture);
            image.texture = PictureOf(it); image.enabled = image.texture;

            // The button's own label is the name; the game keeps a button's text at the foot of the button.
            var label = card.GetComponentInChildren<TextMeshProUGUI>();
            label.enableAutoSizing = true; label.fontSizeMin = 8f; label.fontSizeMax = 14;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            label.margin = Vector4.zero;
            Inside(label.rectTransform, 3, 0, w - 6, 18);

            var note = notes[i] = Instantiate(popup.bodyTextMesh, card.transform, false);
            note.name = "Price";
            Inside(note.rectTransform, 0, 17, w, 13);
            note.margin = Vector4.zero;
            note.enableAutoSizing = true; note.fontSizeMin = 7; note.fontSizeMax = 10.5f;
            note.alignment = TextAlignmentOptions.Center;
            note.textWrappingMode = TextWrappingModes.NoWrap;
            note.raycastTarget = false;
        }

        void Update()
        {
            if (Time.unscaledTime - refreshed > .25f) Refresh();
            for (int i = 0; i < cards.Length; i++)
                if (places[i].page == page && (Pad.On ? PadMenu.Holds((RectTransform)cards[i].transform) : DeskKit.Over((RectTransform)cards[i].transform))) { DeskKit.Say(line, LineOf(items[i])); return; }
        }

        // (Only by an older world: a bag has room for any number of them.)
        static bool SparklerRefused => FestiveShop.BagFull && !FestiveShop.FreeSparklers;
        /// What stands under a card, and whether it can be bought now.
        (string note, bool can) State(Item it, int tokens)
        {
            string Need(int price) => L.T("нужно ") + price + L.T(" мон.");
            switch (it.Shop)
            {
                case Shop.Drink:
                    if (FestiveShop.Older && drinks.StallCupInHand(it.Kind)) return (L.T("сейчас у другого гостя"), false);
                    return tokens >= FestiveShop.DrinkPrice ? (FestiveShop.DrinkPrice + L.T(" мон. "), true) : (Need(FestiveShop.DrinkPrice), false);
                case Shop.Kit: case Shop.Treat:
                    int cost = it.Shop == Shop.Treat ? FestiveShop.TreatPrice : FestiveShop.KitPrice;
                    return FestiveShop.BagFull ? (L.T("сумка полна (6 / 6)"), false) : (it.Shop == Shop.Treat ? MapCoins.Count(cost) : cost + L.T(" мон. • 5 мин"), tokens >= cost);
                case Shop.Goods:
                    int coins = Goods.Price(it.Kind); var g = GoodsStage.Mine; g.Bag.TryGetValue(it.Kind, out var bag); int have = bag.all + (g.Hand?.Kind == it.Kind ? 1 : 0);
                    return tokens >= coins ? (coins + L.T(" мон.") + (have > 0 ? L.T("  • есть ") + have : ""), true) : (Need(coins), false);
            }
            int item = it.Kind, price = FestiveShop.Price(item);
            if (!FestiveShop.Older) { if (FestiveShop.Disabled(item)) return (L.T("отключены ведущим"), false); int mine = GoodsStage.HowMany(Classic.OfProp(item)); return tokens >= price ? (price + L.T(" мон.") + (mine > 0 ? L.T("  • есть ") + mine : ""), true) : (Need(price), false); }
            if (item >= FestiveShop.StockKinds || FestiveShop.Disabled(item) || FestiveShop.SoldOut(item)) return (FestiveShop.Disabled(item) ? L.T("отключены ведущим") : L.T("нет в продаже"), false);
            // Out of physical ones: a hand sparkler, into the bag (2.34.28).
            if (item == 1 && FestiveShop.SparklerToBag) return SparklerRefused ? (L.T("сумка полна (6 / 6)"), false) : tokens >= price ? (price + L.T(" мон.  • в сумку"), true) : (Need(price), false);
            if (!FestiveShop.PhysicalStock && FestiveShop.BagFull) return (L.T("сумка полна (6 / 6)"), false);
            return tokens >= price ? (price + L.T(" мон. ") + (FestiveShop.PhysicalStock ? L.T(" • на прилавок") : L.T(" • с собой: ") + FestiveShop.Count(item)), true) : (Need(price), false);
        }
        void Refresh()
        {
            refreshed = Time.unscaledTime;
            int tokens = NativeCabaretClient.Tokens;
            purse.text = L.T("В кошельке: ") + MapCoins.Count(tokens);
            for (int i = 0; i < items.Count; i++)
            {
                var (note, can) = State(items[i], tokens); notes[i].text = note; notes[i].color = can ? new Color(1f, .86f, .4f, 1) : new Color(.72f, .76f, .8f, 1);
                // (A picture is taken in the first seconds of the visit: whoever is quicker sees it come.)
                if (!pictures[i].enabled) { pictures[i].texture = PictureOf(items[i]); pictures[i].enabled = pictures[i].texture; }
            }
        }

        void Buy(int i)
        {
            if(Time.unscaledTime<nextBuy)return;nextBuy=Time.unscaledTime+.4f;
            var it = items[i]; if (!State(it, NativeCabaretClient.Tokens).can) { Refresh(); return; }
            switch (it.Shop)
            {
                case Shop.Drink: if (!FestiveShop.Older) { Goods.Buy(Classic.Drink + it.Kind); break; } NativeCabaretClient.Buy(it.Kind); drinks.Bought(it.Kind); break;
                case Shop.Kit: if (!FestiveShop.Older) { Goods.Buy(Classic.Kit); break; } NativeCabaretClient.FestiveAction("festive_buy", FestiveShop.Bonfire); break;
                case Shop.Treat: if (!FestiveShop.Older) { Goods.Buy(Classic.Treat); break; } NativeCabaretClient.FestiveAction("festive_buy", FestiveShop.CatTreat); break;
                case Shop.Goods: Goods.Buy(it.Kind); break;
                default:
                    if (FestiveShop.PhysicalStock) { FestiveShop.Order(it.Kind); break; }
                    NativeCabaretClient.FestiveAction("festive_buy", it.Kind); Refresh(); return;
            }
            Leave();
        }

        void Leave()
        {
            if (MenuManager.instance) MenuManager.instance.PageCloseAll();
        }

        // Arrow keys and the stick walk the cards; up from the first row are the departments, down from the last is Back.
        void WireNavigation()
        {
            MenuSelectableElement El(MenuButton b) => b.GetComponent<MenuSelectableElement>(); float Middle(int k) => ((RectTransform)cards[k].transform).anchoredPosition.x;
            var back = El(popup.okButton); var tab = El(tabs[departmentOf[page]]); int rows = 0; for (int i = 0; i < places.Count; i++) if (places[i].page == page) rows = Mathf.Max(rows, places[i].row + 1);
            // The nearest card of another row, by where they stand (a short row stands in the middle).
            MenuSelectableElement Across(int row, float x)
            {
                int best = -1; float near = 1e9f; for (int k = 0; k < items.Count; k++) if (places[k].page == page && places[k].row == row) { float d = Mathf.Abs(Middle(k) - x); if (d < near) { near = d; best = k; } }
                return El(cards[best]);
            }
            for (int i = 0; i < items.Count; i++)
            {
                var (sheet, row, column, inRow) = places[i]; if (sheet != page) continue;
                var element = El(cards[i]); var nav = element.navigation;
                nav.selectOnLeft = column > 0 ? El(cards[i-1]) : element;
                nav.selectOnRight = column+1 < inRow ? El(cards[i+1]) : element;
                nav.selectOnUp = row > 0 ? Across(row-1, Middle(i)) : tab;
                nav.selectOnDown = row+1 < rows ? Across(row+1, Middle(i)) : back;
                element.navigation = nav;
            }
            for (int d = 0; d < Departments; d++)
            {
                var element = El(tabs[d]); var nav = element.navigation; int l = d, r = d; for (int k = d - 1; k >= 0; k--) if (departmentOf.Contains(k)) { l = k; break; } for (int k = d + 1; k < Departments; k++) if (departmentOf.Contains(k)) { r = k; break; }
                nav.selectOnLeft = El(tabs[l]); nav.selectOnRight = El(tabs[r]); nav.selectOnUp = element; nav.selectOnDown = Across(0, ((RectTransform)tabs[d].transform).anchoredPosition.x); element.navigation = nav;
            }
            bool leaf = more && more.gameObject.activeSelf; var last = back.navigation; var next = leaf ? El(more) : back;
            last.selectOnUp = Across(rows-1, 0); last.selectOnDown = last.selectOnLeft = back; last.selectOnRight = next; back.navigation = last;
            if (leaf) { var n = next.navigation; n.selectOnUp = Across(rows-1, 200); n.selectOnDown = n.selectOnRight = next; n.selectOnLeft = back; next.navigation = n; }
        }

        static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = Vector2.one * .5f;
            rect.pivot = Vector2.zero;
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
        }

        // A part of a card, measured from the card's own lower-left corner whatever the card's pivot is.
        static void Inside(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
        }

        void OnDestroy()
        {
            if (beneath) beneath.alpha = beneathAlpha;
            if (shown == this) shown = null;
        }
    }
}
