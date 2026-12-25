using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    // The market stall's bill of fare, on the game's own pop-up page: six drinks as cards, three to a row,
    // each a stock menu button (hover, click, gamepad focus and sound are the game's). A token a cup; what
    // is bought is set on the counter by the server, a thing of the world like the cups on the tables.
    internal sealed class CabaretStallMenu : MonoBehaviour
    {
        // Dimensions in the menu's native 720 × 405 canvas.
        const int Drinks = CabaretDrinks.Stock, DrinkColumns = 3;
        int kinds, festiveColumns;
        // The two bag items are advertised separately from the physical stock.
        int kitCard = -1, treatCard = -1;
        float FestiveCard => festiveColumns > 4 ? Mathf.Floor((680f - (festiveColumns-1)*Gap) / festiveColumns) : CardWidth;
        const float CardWidth = 150f, CardHeight = 86f, Gap = 6f, GridTop = 126f, Picture = 43f;
        static readonly HarmonyLib.AccessTools.FieldRef<MenuPage, MenuPage> Under = HarmonyLib.AccessTools.FieldRefAccess<MenuPage, MenuPage>("pageUnderThisPage");
        static readonly HarmonyLib.AccessTools.FieldRef<MenuManager, MenuPage> Current = HarmonyLib.AccessTools.FieldRefAccess<MenuManager, MenuPage>("currentMenuPage");
        static CabaretStallMenu shown;
        MenuButton[] cards;
        TextMeshProUGUI[] notes;
        MenuPagePopUp popup; CabaretDrinks drinks; TextMeshProUGUI purse; CanvasGroup beneath; float beneathAlpha, refreshed, nextBuy;
        internal static bool Shown => shown;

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

        void Build(MenuPagePopUp popup)
        {
            this.popup = popup; shown = this;
            festiveColumns = FestiveShop.StockKinds;
            kitCard = FestiveShop.KitPrice > 0 ? Drinks + festiveColumns : -1;
            if (kitCard >= 0) festiveColumns++;
            treatCard = FestiveShop.TreatPrice > 0 ? Drinks + festiveColumns : -1;
            if (treatCard >= 0) festiveColumns++;
            kinds = Drinks + festiveColumns;
            cards = new MenuButton[kinds]; notes = new TextMeshProUGUI[kinds];
            var page = popup.GetComponent<MenuPage>();
            popup.bodyTextMesh.raycastTarget = false;
            var under = Under(page); beneath = under ? under.GetComponent<CanvasGroup>() : null;
            if (beneath) { beneathAlpha = beneath.alpha; beneath.alpha = 0; }
            // Stretch the native sliced dialog behind the grid. Keep its sprite, tint and scaling.
            var panel = (RectTransform)popup.transform.Find("Panel");
            int rows = festiveColumns > 0 ? 3 : 2;
            float width = Mathf.Max(DrinkColumns * CardWidth + (DrinkColumns - 1) * Gap, festiveColumns * FestiveCard + (festiveColumns - 1) * Gap) + 30f, height = rows * CardHeight + (rows - 1) * Gap + 108f;
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width / panel.localScale.x);
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height / panel.localScale.y);
            var selectionBox = page.GetComponentInChildren<MenuSelectionBox>(true);
            var header = (RectTransform)page.menuHeader.transform.parent;
            header.anchoredPosition = Vector2.up * (GridTop + 36f);
            page.menuHeader.enableAutoSizing = false; page.menuHeader.fontSize *= .7f; page.menuHeader.textWrappingMode = TextWrappingModes.NoWrap;

            // What one has to spend, under the title.
            purse = Instantiate(popup.bodyTextMesh, transform, false);
            purse.name = "Purse";
            Place(purse.rectTransform, -width / 2, GridTop + 4f, width, 16f);
            purse.margin = Vector4.zero; purse.enableAutoSizing = false; purse.fontSize = 13; purse.alignment = TextAlignmentOptions.Center;
            purse.textWrappingMode = TextWrappingModes.NoWrap; purse.raycastTarget = false; purse.color = new Color(1f, .86f, .4f, 1);

            for (int i = 0; i < kinds; i++) BuildCard(popup.okButton, i);

            var back = popup.okButton;
            back.resizeButton = false;
            Place((RectTransform)back.transform, -56f, GridTop - rows * (CardHeight + Gap) - 30f, 112f, 30f);
            CabaretPauseMenu.SetAction(back, L.T("Назад"), Leave);
            WireNavigation();
            Refresh();
            var pad=PadPage.On(popup);pad.OwnWiring=true;pad.Start=()=>cards[0].transform;pad.Back=()=>{Leave();return true;};
            if (selectionBox) selectionBox.transform.SetAsLastSibling();
        }

        void BuildCard(MenuButton template, int kind)
        {
            var card = cards[kind] = Instantiate(template, transform, false);
            int columns = kind < Drinks ? DrinkColumns : festiveColumns, column = kind < Drinks ? kind % DrinkColumns : kind - Drinks, row = kind < Drinks ? kind / DrinkColumns : 2;
            card.name = "Stall item " + (kind + 1);
            card.resizeButton = false;
            card.customHoverArea = true;
            card.holdLogic = false;
            float w = kind < Drinks ? CardWidth : FestiveCard;
            float total = columns * w + (columns - 1) * Gap;
            Place((RectTransform)card.transform, -total / 2 + column * (w + Gap), GridTop - CardHeight - row * (CardHeight + Gap), w, CardHeight);
            CabaretPauseMenu.SetAction(card, (kind < Drinks ? CabaretDrinks.Russian[kind] : kind == treatCard ? L.T("Кошачье печенье") : kind == kitCard ? L.T("Набор для костра") : FestiveShop.Names[kind-Drinks]), () => Buy(kind));

            var picture = kind < Drinks ? drinks.Picture(kind) : kind == treatCard ? FestiveShop.TreatIcon : kind == kitCard ? FestiveShop.KitIcon : FestiveShop.Picture(kind-Drinks);
            if (picture)
            {
                var image = new GameObject("Picture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                image.transform.SetParent(card.transform, false);
                image.raycastTarget = false;
                Inside(image.rectTransform, (w - Picture) / 2, CardHeight - Picture - 2, Picture, Picture);
                image.texture = picture;
            }

            // The button's own label is the name; the game keeps a button's text at the foot of the button.
            var label = card.GetComponentInChildren<TextMeshProUGUI>();
            label.enableAutoSizing = true; label.fontSizeMin = w < 100 ? 8 : 10; label.fontSizeMax = 16;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            label.margin = Vector4.zero;
            Inside(label.rectTransform, 4, 0, w - 8, 22);

            var note = notes[kind] = Instantiate(popup.bodyTextMesh, card.transform, false);
            note.name = "Price";
            Inside(note.rectTransform, 0, 26, w, 13);
            note.margin = Vector4.zero;
            note.enableAutoSizing = true; note.fontSizeMin = 7; note.fontSizeMax = 10.5f;
            note.alignment = TextAlignmentOptions.Center;
            note.textWrappingMode = TextWrappingModes.NoWrap;
            note.raycastTarget = false;
        }

        void Update()
        {
            if (Time.unscaledTime - refreshed > .25f) Refresh();
        }

        // (Only by an older world: a bag has room for any number of them.)
        static bool SparklerRefused => FestiveShop.BagFull && !FestiveShop.FreeSparklers;
        void Refresh()
        {
            refreshed = Time.unscaledTime;
            int tokens = NativeCabaretClient.Tokens;
            purse.text = L.T("В кошельке: ") + MapCoins.Count(tokens) + (treatCard >= 0 && kitCard >= 0 ? L.T("   •   Печенье и набор для костра попадут в сумку") : FestiveShop.PhysicalStock ? L.T("   •   покупки ждут на прилавке") : festiveColumns==4 ? L.T("   •   6 / 7 / 9 — взять или убрать, 8 — рассыпать конфетти") : festiveColumns==3 ? L.T("   •   праздничные вещи: клавиши 6 / 7 / 8") : "");
            bool physical=FestiveShop.PhysicalStock,full = !physical && FestiveShop.BagFull;
            for (int kind = 0; kind < kinds; kind++)
            {
                if (kind == kitCard || kind == treatCard)
                {
                    int cost = kind == treatCard ? FestiveShop.TreatPrice : FestiveShop.KitPrice;
                    notes[kind].text = FestiveShop.BagFull ? L.T("сумка полна (6 / 6)") : kind == treatCard ? MapCoins.Count(cost) : cost + L.T(" мон. • 5 мин");
                    notes[kind].color = FestiveShop.BagFull || tokens < cost ? new Color(.72f,.76f,.8f) : new Color(1,.86f,.4f);
                    continue;
                }
                bool away = kind < Drinks && drinks.StallCupInHand(kind);
                int price = kind < Drinks ? FestiveShop.DrinkPrice : FestiveShop.Price(kind - Drinks);
                if (kind >= Drinks && (kind - Drinks >= FestiveShop.StockKinds || FestiveShop.Disabled(kind - Drinks) || FestiveShop.SoldOut(kind - Drinks)))
                {
                    notes[kind].text = FestiveShop.Disabled(kind - Drinks) ? L.T("отключены ведущим") : L.T("нет в продаже");
                    notes[kind].color = new Color(.72f, .76f, .8f, 1);
                    continue;
                }
                bool toBag = kind == Drinks + 1 && FestiveShop.SparklerToBag;
                if (toBag)
                {
                    // Out of physical ones: a hand sparkler, into the bag (2.34.28).
                    notes[kind].text = SparklerRefused ? L.T("сумка полна (6 / 6)") : tokens >= price ? price + L.T(" мон.  • в сумку") : L.T("нужно ") + price + L.T(" мон.");
                    notes[kind].color = SparklerRefused || tokens < price ? new Color(.72f, .76f, .8f, 1) : new Color(1f, .86f, .4f, 1);
                    continue;
                }
                notes[kind].text = kind>=Drinks&&full ? L.T("сумка полна (6 / 6)") : away ? L.T("сейчас у другого гостя") : tokens >= price ? price + L.T(" мон. ") + (kind < Drinks ? "" : physical ? L.T(" • на прилавок") : L.T(" • с собой: ") + FestiveShop.Count(kind-Drinks)) : L.T("нужно ") + price + L.T(" мон.");
                notes[kind].color = kind>=Drinks&&full || away || tokens < price ? new Color(.72f, .76f, .8f, 1) : new Color(1f, .86f, .4f, 1);
            }
        }

        void Buy(int kind)
        {
            if(Time.unscaledTime<nextBuy)return;nextBuy=Time.unscaledTime+.4f;
            if (kind == kitCard || kind == treatCard)
            {
                int price = kind == treatCard ? FestiveShop.TreatPrice : FestiveShop.KitPrice;
                if (price <= 0 || NativeCabaretClient.Tokens < price || FestiveShop.BagFull) { Refresh(); return; }
                NativeCabaretClient.FestiveAction("festive_buy", kind == treatCard ? FestiveShop.CatTreat : FestiveShop.Bonfire);
                Leave();
                return;
            }
            if (kind >= Drinks)
            {
                int item = kind - Drinks;
                if (item >= FestiveShop.StockKinds || FestiveShop.Disabled(item) || FestiveShop.SoldOut(item) || NativeCabaretClient.Tokens < FestiveShop.Price(item))
                {
                    Refresh();
                    return;
                }
                if (item == 1 && FestiveShop.SparklerToBag && SparklerRefused) { Refresh(); return; }
                if (FestiveShop.PhysicalStock) { FestiveShop.Order(item); Leave(); return; }
                if (!FestiveShop.BagFull) NativeCabaretClient.FestiveAction("festive_buy", item);
                Refresh();
                return;
            }
            if (NativeCabaretClient.Tokens < FestiveShop.DrinkPrice || drinks.StallCupInHand(kind)) { Refresh(); return; }
            NativeCabaretClient.Buy(kind);
            drinks.Bought(kind);
            Leave();
        }

        void Leave()
        {
            if (MenuManager.instance) MenuManager.instance.PageCloseAll();
        }

        // Arrow keys and the stick walk the grid; down from the lower row is Back.
        void WireNavigation()
        {
            var back = popup.okButton.GetComponent<MenuSelectableElement>();
            for (int i = 0; i < kinds; i++)
            {
                var element = cards[i].GetComponent<MenuSelectableElement>();
                int start = i < Drinks ? (i / DrinkColumns) * DrinkColumns : Drinks;
                int col = i-start, width = i < Drinks ? DrinkColumns : festiveColumns;
                var nav = element.navigation;
                nav.selectOnLeft = col > 0 ? cards[i-1].GetComponent<MenuSelectableElement>() : element;
                nav.selectOnRight = col+1 < width ? cards[i+1].GetComponent<MenuSelectableElement>() : element;
                nav.selectOnUp = start==0 ? element : cards[start==Drinks ? DrinkColumns + Mathf.Min(col,DrinkColumns-1) : i-DrinkColumns].GetComponent<MenuSelectableElement>();
                nav.selectOnDown = start==0 ? cards[i+DrinkColumns].GetComponent<MenuSelectableElement>() :
                    start==DrinkColumns && festiveColumns>0 ? cards[Drinks + Mathf.Min(col,festiveColumns-1)].GetComponent<MenuSelectableElement>() : back;
                element.navigation = nav;
            }
            var last = back.navigation;
            last.selectOnUp = cards[festiveColumns>0 ? Drinks + (festiveColumns-1)/2 : DrinkColumns+1].GetComponent<MenuSelectableElement>();
            last.selectOnDown = last.selectOnLeft = last.selectOnRight = back;
            back.navigation = last;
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
