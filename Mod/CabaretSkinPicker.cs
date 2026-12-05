using System;
using System.IO;
using HarmonyLib;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    // Native buttons preserve the game's hover, click, gamepad focus and sounds.
    // Each tab uses portrait order, even when the preset IDs are not contiguous.
    internal sealed class CabaretSkinPicker : MonoBehaviour
    {
        // Dimensions in the pause menu's native 720 × 405 canvas.
        const int GuestColumns = 5;
        const float GridLeft = -338f, GridWidth = 458f, PreviewLeft = 137f, PreviewWidth = 196f;
        static int Columns(int tab) => tab == 0 ? GuestColumns : 3;
        const float CardHeight = 110f, Gap = 6f, GridTop = 110f, Portrait = 61f;
        static readonly AccessTools.FieldRef<MenuManager, RectTransform> Focused =
            AccessTools.FieldRefAccess<MenuManager, RectTransform>("currentMenuIDTransform");
        static readonly string[] Roles =
        {
            "Щелкунчик-капельмейстер", "Пряничный пекарь", "Звёздная хористка", "Балерина-драже", "Заводной игрушечник",
            "Олений глашатай", "Фонарщица сияния", "Цветочница", "Рождественский дед", "Снегурочка",
        };
        static readonly int[][] Pages = Enumerable.Range(0, 4).Select(tab =>
            Enumerable.Range(0, ChristmasWardrobe.Options.Count)
                .Where(i => ChristmasWardrobe.Category(i + 1) == tab).ToArray()).ToArray();
        static readonly AccessTools.FieldRef<MenuPage, MenuPage.PageState> PageState =
            AccessTools.FieldRefAccess<MenuPage, MenuPage.PageState>("currentPageState");
        static CabaretSkinPicker openPicker;
        MenuPage menuPage;
        readonly MenuButton[] cards = new MenuButton[ChristmasWardrobe.Options.Count];
        readonly TextMeshProUGUI[] equipped = new TextMeshProUGUI[ChristmasWardrobe.Options.Count];
        readonly Image[] frames = new Image[ChristmasWardrobe.Options.Count];
        int category, previewPreset, hoveredPreset;
        float hoverSince;
        CabaretFittingPreview preview;
        RawImage previewImage;
        TextMeshProUGUI previewName;
        MenuButton turnLeft, step, turnRight;
        bool livePreview;
        string observedRole;
        void Update()
        {
            if (!popup) return;
            if (Closing) { ReleasePreview(); return; }
            var role = NativeCabaretClient.Active ? (string)StageRoles.Mine?["role"]?["kind"] : null;
            if (role != observedRole) { observedRole = role; Refresh(); }
        }
        readonly MenuButton[] tabs = new MenuButton[4];
        Texture2D portraits;
        ChristmasWardrobe wardrobe;
        MenuPagePopUp popup;

        bool Closing => menuPage && (PageState(menuPage) == MenuPage.PageState.Closing || PageState(menuPage) == MenuPage.PageState.Closed);

        internal static void Open(ChristmasWardrobe wardrobe)
        {
            // A second click cannot stack two preview cameras, including during the native close animation.
            if (openPicker)
            {
                if (!openPicker.Closing && openPicker.isActiveAndEnabled) return;
                openPicker.ReleasePreview();
            }
            MenuManager.instance.PagePopUp("Костюмы", Color.white, "", "Назад", false);
            var popup = MenuPagePopUp.instance;
            var picker = popup.gameObject.AddComponent<CabaretSkinPicker>();
            openPicker = picker;
            picker.wardrobe = wardrobe;
            picker.Build(popup);
        }

        void Build(MenuPagePopUp popup)
        {
            this.popup = popup;
            var page = menuPage = popup.GetComponent<MenuPage>();
            popup.bodyTextMesh.raycastTarget = false;
            // Stretch the native sliced dialog behind the grid. Keep its sprite, tint and scaling.
            var panel = (RectTransform)popup.transform.Find("Panel");
            float width = 692f, rows = 2, height = rows * CardHeight + (rows - 1) * Gap + 144f;
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width / panel.localScale.x);
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height / panel.localScale.y);
            var selectionBox = page.GetComponentInChildren<MenuSelectionBox>(true);
            var header = (RectTransform)page.menuHeader.transform.parent;
            header.anchoredPosition = Vector2.up * (GridTop + 58f);
            page.menuHeader.enableAutoSizing = false; page.menuHeader.fontSize *= .7f; page.menuHeader.textWrappingMode = TextWrappingModes.NoWrap;

            using (var file = typeof(CabaretSkinPicker).Assembly.GetManifestResourceStream("Wardrobe.SkinPortraits.png"))
            using (var reader = new BinaryReader(file))
            {
                portraits = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = "Skin portraits" };
                ImageConversion.LoadImage(portraits, reader.ReadBytes((int)file.Length), true);
                portraits.wrapMode = TextureWrapMode.Clamp;
            }

            for (int i = 0; i < cards.Length; i++) BuildCard(popup.okButton, i);
            string[] names = { "Гости", "DJ", "Оператор", "Ведущий" };
            for (int i=0;i<4;i++) {
                int tab=i; var button=tabs[i]=Instantiate(popup.okButton,transform,false); button.resizeButton=false;
                Place((RectTransform)button.transform, GridLeft+i*116,GridTop+10,110,26);
                CabaretPauseMenu.SetAction(button,names[i],()=>SwitchCategory(tab));
            }

            var back = popup.okButton;
            back.resizeButton = false;
            Place((RectTransform)back.transform, GridLeft + GridWidth / 2 - 56f, GridTop - rows * (CardHeight + Gap) - 35f, 112f, 30f);
            CabaretPauseMenu.SetAction(back, "Назад", popup.ButtonEvent);
            BuildPreview(back);
            SwitchCategory(ChristmasWardrobe.Allowed(wardrobe.Selected) ? ChristmasWardrobe.Category(wardrobe.Selected) : 0);
            if (selectionBox) selectionBox.transform.SetAsLastSibling();
        }

        void BuildCard(MenuButton template, int index)
        {
            var card = cards[index] = Instantiate(template, transform, false);
            int preset = index + 1;
            int tab = ChristmasWardrobe.Category(preset);
            int columns = Columns(tab);
            int local = System.Array.IndexOf(Pages[tab], index), column = local % columns, row = local / columns;
            float cardWidth = (GridWidth - (columns - 1) * Gap) / columns;
            card.name = "Skin " + preset;
            card.resizeButton = false;
            card.customHoverArea = true;
            card.holdLogic = false;
            Place((RectTransform)card.transform, GridLeft + column * (cardWidth + Gap), GridTop - CardHeight - row * (CardHeight + Gap), cardWidth, CardHeight);
            var option = ChristmasWardrobe.Options[index];
            CabaretPauseMenu.SetAction(card, option.Name, () => { ShowPreview(preset); wardrobe.Select(preset); Refresh(); });

            // A thin frame behind the picture: gold on the costume that is on.
            var frame = frames[index] = new GameObject("Frame", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            frame.transform.SetParent(card.transform, false); frame.transform.SetAsFirstSibling(); frame.raycastTarget = false;
            Inside(frame.rectTransform, (cardWidth - Portrait) / 2 - 3, CardHeight - Portrait - 7, Portrait + 6, Portrait + 6);

            var portrait = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            portrait.transform.SetParent(card.transform, false);
            portrait.raycastTarget = false;
            Inside(portrait.rectTransform, (cardWidth - Portrait) / 2, CardHeight - Portrait - 4, Portrait, Portrait);
            portrait.texture = portraits;
            portrait.uvRect = new Rect((float)index / cards.Length, 0, 1f / cards.Length, 1);

            // The button's own label is the name. The game keeps a button's text at the foot of the button whatever is asked of it, so the name stays there and the role goes between it and the picture.
            var label = card.GetComponentInChildren<TextMeshProUGUI>();
            label.enableAutoSizing = true;
            label.fontSizeMin = 11;
            label.fontSizeMax = 17;
            label.fontSize = 17;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            label.margin = Vector4.zero;
            Inside(label.rectTransform, 0, 0, cardWidth, 22);

            var role = Instantiate(popup.bodyTextMesh, card.transform, false);
            role.name = "Costume role";
            Inside(role.rectTransform, 0, 27, cardWidth, 13);
            role.margin = Vector4.zero;
            role.enableAutoSizing = true; role.fontSizeMin = 7; role.fontSizeMax = 10.5f;
            role.color = new Color(.72f, .76f, .8f, 1);
            role.alignment = TextAlignmentOptions.Center;
            role.textWrappingMode = TextWrappingModes.NoWrap;
            role.raycastTarget = false;
            role.text = index < Roles.Length ? Roles[index] : option.Role;

            var status = equipped[index] = Instantiate(popup.bodyTextMesh, card.transform, false);
            status.name = "Equipped";
            Inside(status.rectTransform, (cardWidth - Portrait) / 2, CardHeight - Portrait - 4, Portrait, 15);
            status.margin = Vector4.zero;
            status.fontSize = 11;
            status.enableAutoSizing = false;
            status.alignment = TextAlignmentOptions.Center;
            status.color = new Color(1f, .86f, .4f, 1);
            status.raycastTarget = false;
            status.text = "<mark=#000000C0> НАДЕТ </mark>";
        }

        void BuildPreview(MenuButton template)
        {
            previewImage = new GameObject("Live costume", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            previewImage.transform.SetParent(transform, false);
            previewImage.raycastTarget = false;
            previewName = Instantiate(popup.bodyTextMesh, transform, false);
            Place(previewName.rectTransform, PreviewLeft, 109, PreviewWidth, 23);
            previewName.margin = Vector4.zero;
            previewName.enableAutoSizing = true;
            previewName.fontSizeMin = 12;
            previewName.fontSizeMax = 20;
            previewName.alignment = TextAlignmentOptions.Midline;
            previewName.raycastTarget = false;
            try { preview = CabaretFittingPreview.Create(wardrobe); }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Fitting room: " + e.Message); }
            if (!preview) return;
            MenuButton Control(string name, string label, float x, float width, UnityEngine.Events.UnityAction action)
            {
                var button = Instantiate(template, transform, false);
                button.name = name;
                button.resizeButton = button.holdLogic = false;
                Place((RectTransform)button.transform, x, -137, width, 28);
                CabaretPauseMenu.SetAction(button, label, action);
                return button;
            }
            turnLeft = Control("Turn costume left", "‹", PreviewLeft, 46, () => preview.Turn(-35));
            step = Control("Costume step", "Шаг", PreviewLeft + 50, PreviewWidth - 100, preview.Step);
            turnRight = Control("Turn costume right", "›", PreviewLeft + PreviewWidth - 46, 46, () => preview.Turn(35));
        }

        void SwitchCategory(int tab)
        {
            category = tab;
            hoveredPreset = 0;
            int selected = wardrobe.Selected;
            ShowPreview(ChristmasWardrobe.Category(selected) == tab ? selected : Pages[tab][0] + 1);
            Refresh();
        }

        void ShowPreview(int preset)
        {
            if (previewPreset == preset) return;
            livePreview = false;
            if (preview)
            {
                try
                {
                    preview.gameObject.SetActive(isActiveAndEnabled);
                    preview.Show(preset);
                    livePreview = true;
                }
                catch (Exception e)
                {
                    preview.gameObject.SetActive(false);
                    Debug.LogWarning("[Starlight Cabaret] Fitting costume " + preset + ": " + e.Message);
                }
            }
            previewImage.texture = livePreview ? (Texture)preview.Image : portraits;
            previewImage.uvRect = livePreview ? new Rect(0,0,1,1) : new Rect((float)(preset-1)/cards.Length,0,1f/cards.Length,1);
            Place(previewImage.rectTransform, PreviewLeft, -101f, PreviewWidth, livePreview ? PreviewWidth * 400f / 384f : PreviewWidth);
            previewName.text = ChristmasWardrobe.Options[preset-1].Name;
            if (turnLeft)
                foreach (var control in new[] { turnLeft, step, turnRight })
                {
                    control.GetComponent<MenuSelectableElement>().interactable = livePreview;
                    control.gameObject.SetActive(livePreview);
                }
            previewPreset = preset;
            WireNavigation();
        }

        void LateUpdate()
        {
            if (!popup || Closing || !MenuManager.instance) return;
            var focus = Focused(MenuManager.instance);
            int target = 0;
            if (focus)
                foreach (int i in Pages[category])
                    if (cards[i].rectTransformSelection == focus) { target = i + 1; break; }
            if (target != hoveredPreset) { hoveredPreset = target; hoverSince = Time.unscaledTime; }
            if (target != 0 && Time.unscaledTime - hoverSince >= .1f) ShowPreview(target);
        }

        void Refresh()
        {
            for (int i = 0; i < cards.Length; i++)
            {
                int group = ChristmasWardrobe.Category(i + 1);
                bool visible = group == category;
                cards[i].GetComponent<MenuSelectableElement>().interactable = visible;
                cards[i].gameObject.SetActive(visible);
                bool allowed=ChristmasWardrobe.Allowed(i+1);
                bool selected = i + 1 == wardrobe.Selected && allowed;
                equipped[i].text=allowed ? "<mark=#000000C0> НАДЕТ </mark>" : "<mark=#000000C0> НУЖНА РОЛЬ </mark>";
                cards[i].colorNormal = selected ? popup.okButton.colorHover : allowed ? popup.okButton.colorNormal : new Color(.25f,.27f,.30f,1);
                equipped[i].enabled = selected || !allowed;
                frames[i].color = selected ? new Color(1f, .8f, .32f, 1) : new Color(1, 1, 1, .12f);
            }
            for(int i=0;i<tabs.Length;i++)tabs[i].colorNormal=i==category?popup.okButton.colorHover:popup.okButton.colorNormal;
            WireNavigation();
        }

        // Arrow keys and the stick walk the grid; down from the lower row is Back.
        void WireNavigation()
        {
            var back = popup.okButton.GetComponent<MenuSelectableElement>();
            var page = Pages[category];
            int columns = Columns(category);
            MenuSelectableElement Card(int position) => cards[page[position]].GetComponent<MenuSelectableElement>();
            for (int i = 0; i < page.Length; i++)
            {
                var element = Card(i);
                int column = i % columns;
                var nav = element.navigation;
                nav.selectOnLeft = column > 0 ? Card(i - 1) : element;
                nav.selectOnRight = column + 1 < columns && i + 1 < page.Length ? Card(i + 1)
                    : livePreview ? turnLeft.GetComponent<MenuSelectableElement>() : element;
                nav.selectOnUp = i >= columns ? Card(i - columns) : tabs[category].GetComponent<MenuSelectableElement>();
                nav.selectOnDown = i + columns < page.Length ? Card(i + columns) : back;
                element.navigation = nav;
            }
            for(int i=0;i<4;i++) {
                var element=tabs[i].GetComponent<MenuSelectableElement>();var nav=element.navigation;
                nav.selectOnLeft=tabs[(i+3)%4].GetComponent<MenuSelectableElement>();nav.selectOnRight=tabs[(i+1)%4].GetComponent<MenuSelectableElement>();
                nav.selectOnDown=Card(0);nav.selectOnUp=element;element.navigation=nav;
            }
            var last=back.navigation;last.selectOnUp=Card(page.Length - 1);last.selectOnDown=last.selectOnLeft=back;
            last.selectOnRight = livePreview ? turnLeft.GetComponent<MenuSelectableElement>() : back;
            back.navigation=last;
            if (livePreview)
            {
                var left = turnLeft.GetComponent<MenuSelectableElement>();
                var walk = step.GetComponent<MenuSelectableElement>();
                var right = turnRight.GetComponent<MenuSelectableElement>();
                var card = cards[previewPreset - 1].GetComponent<MenuSelectableElement>();
                void Control(MenuSelectableElement item, MenuSelectableElement prev, MenuSelectableElement next)
                {
                    var nav = item.navigation;
                    nav.selectOnUp = card; nav.selectOnDown = back;
                    nav.selectOnLeft = prev; nav.selectOnRight = next;
                    item.navigation = nav;
                }
                Control(left, card, walk); Control(walk, left, right); Control(right, walk, right);
            }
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

        void OnDisable() { if (preview) preview.gameObject.SetActive(false); }
        void OnEnable() { if (preview && livePreview) preview.gameObject.SetActive(true); }

        void ReleasePreview()
        {
            if (!preview) return;
            if (previewImage && previewPreset > 0)
            {
                previewImage.texture = portraits;
                previewImage.uvRect = new Rect((float)(previewPreset - 1) / cards.Length, 0, 1f / cards.Length, 1);
            }
            preview.DisposeStage();
            preview = null;
            livePreview = false;
        }
        void OnDestroy()
        {
            ReleasePreview();
            if (openPicker == this) openPicker = null;
            if (portraits) Destroy(portraits);
        }
    }
}
