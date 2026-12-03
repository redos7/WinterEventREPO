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
        const int Columns = 3, Kinds = 6;
        const float CardWidth = 150f, CardHeight = 118f, Gap = 6f, GridTop = 100f, Picture = 66f;
        static readonly HarmonyLib.AccessTools.FieldRef<MenuPage, MenuPage> Under = HarmonyLib.AccessTools.FieldRefAccess<MenuPage, MenuPage>("pageUnderThisPage");
        static readonly HarmonyLib.AccessTools.FieldRef<MenuManager, MenuPage> Current = HarmonyLib.AccessTools.FieldRefAccess<MenuManager, MenuPage>("currentMenuPage");
        static CabaretStallMenu shown;
        readonly MenuButton[] cards = new MenuButton[Kinds];
        readonly TextMeshProUGUI[] notes = new TextMeshProUGUI[Kinds];
        MenuPagePopUp popup; CabaretDrinks drinks; TextMeshProUGUI purse; CanvasGroup beneath; float beneathAlpha, refreshed;
        internal static bool Shown => shown;

        internal static void Open(CabaretDrinks drinks)
        {
            if (shown || !MenuManager.instance) return;
            // A pop-up stands on a page; in the middle of the game there is none, so the pause page is put under it
            // (unseen), and leaving the stall leaves both.
            if (!Current(MenuManager.instance)) MenuManager.instance.PageOpen(MenuPageIndex.Escape);
            MenuManager.instance.PagePopUp("Лавка", Color.white, "", "Назад", false);
            var popup = MenuPagePopUp.instance;
            var menu = popup.gameObject.AddComponent<CabaretStallMenu>();
            menu.drinks = drinks;
            menu.Build(popup);
        }

        void Build(MenuPagePopUp popup)
        {
            this.popup = popup; shown = this;
            var page = popup.GetComponent<MenuPage>();
            popup.bodyTextMesh.raycastTarget = false;
            var under = Under(page); beneath = under ? under.GetComponent<CanvasGroup>() : null;
            if (beneath) { beneathAlpha = beneath.alpha; beneath.alpha = 0; }
            // Stretch the native sliced dialog behind the grid. Keep its sprite, tint and scaling.
            var panel = (RectTransform)popup.transform.Find("Panel");
            float rows = Mathf.Ceil(Kinds / (float)Columns), width = Columns * CardWidth + (Columns - 1) * Gap + 30f, height = rows * CardHeight + (rows - 1) * Gap + 118f;
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width / panel.localScale.x);
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height / panel.localScale.y);
            var selectionBox = page.GetComponentInChildren<MenuSelectionBox>(true);
            var header = (RectTransform)page.menuHeader.transform.parent;
            header.anchoredPosition = Vector2.up * (GridTop + 44f);
            page.menuHeader.enableAutoSizing = false; page.menuHeader.fontSize *= .7f; page.menuHeader.textWrappingMode = TextWrappingModes.NoWrap;

            // What one has to spend, under the title.
            purse = Instantiate(popup.bodyTextMesh, transform, false);
            purse.name = "Purse";
            Place(purse.rectTransform, -width / 2, GridTop + 4f, width, 16f);
            purse.margin = Vector4.zero; purse.enableAutoSizing = false; purse.fontSize = 13; purse.alignment = TextAlignmentOptions.Center;
            purse.textWrappingMode = TextWrappingModes.NoWrap; purse.raycastTarget = false; purse.color = new Color(1f, .86f, .4f, 1);

            for (int i = 0; i < Kinds; i++) BuildCard(popup.okButton, i);

            var back = popup.okButton;
            back.resizeButton = false;
            Place((RectTransform)back.transform, -56f, GridTop - rows * (CardHeight + Gap) - 30f, 112f, 30f);
            CabaretPauseMenu.SetAction(back, "Назад", Leave);
            WireNavigation();
            Refresh();
            if (selectionBox) selectionBox.transform.SetAsLastSibling();
        }

        void BuildCard(MenuButton template, int kind)
        {
            var card = cards[kind] = Instantiate(template, transform, false);
            int column = kind % Columns, row = kind / Columns;
            card.name = "Drink " + (kind + 1);
            card.resizeButton = false;
            card.customHoverArea = true;
            card.holdLogic = false;
            float total = Columns * CardWidth + (Columns - 1) * Gap;
            Place((RectTransform)card.transform, -total / 2 + column * (CardWidth + Gap), GridTop - CardHeight - row * (CardHeight + Gap), CardWidth, CardHeight);
            CabaretPauseMenu.SetAction(card, CabaretDrinks.Russian[kind], () => Buy(kind));

            var picture = drinks.Picture(kind);
            if (picture)
            {
                var image = new GameObject("Picture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                image.transform.SetParent(card.transform, false);
                image.raycastTarget = false;
                Inside(image.rectTransform, (CardWidth - Picture) / 2, CardHeight - Picture - 3, Picture, Picture);
                image.texture = picture;
            }

            // The button's own label is the name; the game keeps a button's text at the foot of the button.
            var label = card.GetComponentInChildren<TextMeshProUGUI>();
            label.enableAutoSizing = true; label.fontSizeMin = 10; label.fontSizeMax = 16;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            label.margin = Vector4.zero;
            Inside(label.rectTransform, 4, 0, CardWidth - 8, 22);

            var note = notes[kind] = Instantiate(popup.bodyTextMesh, card.transform, false);
            note.name = "Price";
            Inside(note.rectTransform, 0, 26, CardWidth, 13);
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

        void Refresh()
        {
            refreshed = Time.unscaledTime;
            int tokens = NativeCabaretClient.Tokens;
            purse.text = "В кошельке: " + MapCoins.Count(tokens) + "   •   напиток — 1 монета";
            for (int kind = 0; kind < Kinds; kind++)
            {
                bool away = drinks.StallCupInHand(kind);
                notes[kind].text = away ? "сейчас у другого гостя" : tokens > 0 ? "1 монета" : "нет монет";
                notes[kind].color = away || tokens == 0 ? new Color(.72f, .76f, .8f, 1) : new Color(1f, .86f, .4f, 1);
            }
        }

        void Buy(int kind)
        {
            if (NativeCabaretClient.Tokens <= 0 || drinks.StallCupInHand(kind)) { Refresh(); return; }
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
            for (int i = 0; i < Kinds; i++)
            {
                var element = cards[i].GetComponent<MenuSelectableElement>(); int column = i % Columns;
                var nav = element.navigation;
                nav.selectOnLeft = column > 0 ? cards[i - 1].GetComponent<MenuSelectableElement>() : element;
                nav.selectOnRight = column < Columns - 1 && i + 1 < Kinds ? cards[i + 1].GetComponent<MenuSelectableElement>() : element;
                nav.selectOnUp = i >= Columns ? cards[i - Columns].GetComponent<MenuSelectableElement>() : element;
                nav.selectOnDown = i + Columns < Kinds ? cards[i + Columns].GetComponent<MenuSelectableElement>() : back;
                element.navigation = nav;
            }
            var last = back.navigation;
            last.selectOnUp = cards[Kinds - Columns + 1].GetComponent<MenuSelectableElement>();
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
