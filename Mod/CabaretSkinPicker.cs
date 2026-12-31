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
        // Keep guest portraits at full height even when personal outfits join the public page.
        int Columns(int tab) => tab <= 1 ? Math.Max(GuestColumns, (Pages[tab].Length + 2) / 3)
                                         : Pages[tab].Length > 9 ? GuestColumns : 3;
        int Rows(int tab) => (Pages[tab].Length + Columns(tab) - 1) / Columns(tab);
        // A third row leaves no room for the description, which moves above the live preview.
        bool Compact(int tab) => Rows(tab) > 2;
        static (string Name, string Role, string Model) Option(int preset) => FineryKin.Any(preset) ? (FineryKin.Name(preset), FineryKin.Role(preset), "") : ChristmasWardrobe.Options[preset - 1];
        const float GridHeight = 226f, Gap = 6f, GridTop = 110f;
        static readonly AccessTools.FieldRef<MenuManager, RectTransform> Focused =
            AccessTools.FieldRefAccess<MenuManager, RectTransform>("currentMenuIDTransform");
        static readonly string[] Roles =
        {
            L.T("Щелкунчик-капельмейстер"), L.T("Пряничный пекарь"), L.T("Звёздная хористка"), L.T("Балерина-драже"), L.T("Заводной игрушечник"),
            L.T("Олений глашатай"), L.T("Фонарщица сияния"), L.T("Цветочница"), L.T("Рождественский дед"), L.T("Снегурочка"),
        };
        static readonly string[] TabNames = { L.T("Гости"), L.T("Гостьи"), "DJ", L.T("Оператор"), L.T("Ведущий"), L.T("Бармен") };
        int[][] Pages;
        static int[][] PublicPages() => Enumerable.Range(0, TabNames.Length).Select(tab =>
            Enumerable.Range(0, ChristmasWardrobe.Options.Count)
                .Where(i => ChristmasWardrobe.Exists(i + 1) && ChristmasWardrobe.Supported(i + 1) && ChristmasWardrobe.Category(i + 1) == tab).ToArray()).ToArray();
        static readonly AccessTools.FieldRef<MenuPage, MenuPage.PageState> PageState =
            AccessTools.FieldRefAccess<MenuPage, MenuPage.PageState>("currentPageState");
        static CabaretSkinPicker openPicker;
        MenuPage menuPage;
        readonly MenuButton[] cards = new MenuButton[ChristmasWardrobe.Options.Count];
        readonly TextMeshProUGUI[] equipped = new TextMeshProUGUI[ChristmasWardrobe.Options.Count];
        readonly Image[] plates = new Image[ChristmasWardrobe.Options.Count];
        readonly Image[] frames = new Image[ChristmasWardrobe.Options.Count];
        int category, previewPreset, hoveredPreset;
        float hoverSince;
        CabaretFittingPreview preview;
        RawImage previewImage;
        TextMeshProUGUI previewName, previewRole;
        MenuButton turnLeft, step, turnRight;
        bool livePreview; int tried;
        string observedRole; int observedWorn;
        void Update()
        {
            if (!popup) return;
            if (Closing) { ReleasePreview(); return; }
            var role = NativeCabaretClient.Active ? (string)StageRoles.Mine?["role"]?["kind"] : null;
            if (role != observedRole) { observedRole = role; Refresh(); }
            // One of the host's came in while its flat picture was up.
            if (!livePreview && preview && previewPreset != tried && HostSuits.Is(previewPreset) && HostSuits.Ready(previewPreset)) { int shown = tried = previewPreset; previewPreset = 0; ShowPreview(shown); }
            if (observedWorn != wardrobe.Worn) { observedWorn = wardrobe.Worn; Refresh(); }
        }
        readonly MenuButton[] tabs = new MenuButton[TabNames.Length];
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
            MenuManager.instance.PagePopUp(L.T("Костюмы"), Color.white, "", L.T("Назад"), false);
            var popup = MenuPagePopUp.instance;
            var picker = popup.gameObject.AddComponent<CabaretSkinPicker>();
            openPicker = picker;
            picker.wardrobe = wardrobe;
            picker.Build(popup);
        }

        void Build(MenuPagePopUp popup)
        {
            this.popup = popup;
            var own = Enumerable.Range(1, ChristmasWardrobe.Options.Count).Where(p => FineryKin.Any(p) && ChristmasWardrobe.Allowed(p) && FineryKin.Drawable(p)).Select(p => p - 1).ToArray();
            var suits = HostSuits.Known ? Enumerable.Range(HostSuits.First - 1, HostSuits.Count).ToArray() : Array.Empty<int>();
            // The winter pair stands first in the guests' rack.
            var frost = Enumerable.Range(HostSuits.Frost, HostSuits.Pair).Where(ChristmasWardrobe.Allowed).Select(p => p - 1).ToArray();
            Pages = PublicPages().Select((page, tab) => tab == 0 ? frost.Concat(page).Concat(own).ToArray() : tab == ChristmasWardrobe.Category(HostSuits.First) ? page.Concat(suits).ToArray() : page).ToArray();
            var page = menuPage = popup.GetComponent<MenuPage>();
            popup.bodyTextMesh.raycastTarget = false;
            // Stretch the native sliced dialog behind the grid. Keep its sprite, tint and scaling.
            var panel = (RectTransform)popup.transform.Find("Panel");
            float width = 692f, height = GridHeight + 144f;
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

            foreach (var indices in Pages)
                foreach (int i in indices) BuildCard(popup.okButton, i);
            float tabWidth = (GridWidth + Gap) / tabs.Length - Gap;
            for (int i=0;i<tabs.Length;i++) {
                int tab=i; var button=tabs[i]=Instantiate(popup.okButton,transform,false); button.resizeButton=false;
                Place((RectTransform)button.transform, GridLeft+i*(tabWidth+Gap),GridTop+10,tabWidth,26);
                CabaretPauseMenu.SetAction(button,TabNames[i],()=>SwitchCategory(tab));
            }

            var back = popup.okButton;
            back.resizeButton = false;
            Place((RectTransform)back.transform, GridLeft + GridWidth / 2 - 56f, GridTop - GridHeight - Gap - 35f, 112f, 30f);
            CabaretPauseMenu.SetAction(back, L.T("Назад"), popup.ButtonEvent);
            BuildPreview(back);
            SwitchCategory(ChristmasWardrobe.Allowed(wardrobe.Worn) ? ChristmasWardrobe.Category(wardrobe.Worn) : 0);
            if (selectionBox) selectionBox.transform.SetAsLastSibling();
            Transform Worn() => cards[previewPreset - 1].transform;
            var pad = PadPage.On(popup); pad.OwnWiring = true; pad.Start = Worn;
            pad.Tab = by => { SwitchCategory((category + by + tabs.Length) % tabs.Length); PadMenu.Want(Worn); };
        }

        void BuildCard(MenuButton template, int index)
        {
            var card = cards[index] = Instantiate(template, transform, false);
            int preset = index + 1;
            int tab = ChristmasWardrobe.Category(preset);
            int columns = Columns(tab);
            int rows = Rows(tab);
            float cardHeight = (GridHeight - (rows - 1) * Gap) / rows;
            float size = Compact(tab) ? 46f : 61f;
            int local = System.Array.IndexOf(Pages[tab], index), column = local % columns, row = local / columns;
            float cardWidth = (GridWidth - (columns - 1) * Gap) / columns;
            int rowCount = Math.Min(columns, Pages[tab].Length - row * columns);
            float rowLeft = GridLeft + (columns - rowCount) * (cardWidth + Gap) * .5f;
            card.name = "Skin " + preset;
            card.resizeButton = false;
            card.customHoverArea = true;
            card.holdLogic = false;
            Place((RectTransform)card.transform, rowLeft + column * (cardWidth + Gap), GridTop - cardHeight - row * (cardHeight + Gap), cardWidth, cardHeight);
            var option = Option(preset);
            CabaretPauseMenu.SetAction(card, FineryKin.Any(preset) ? FineryKin.Card(preset) : option.Name, () => { ShowPreview(preset); wardrobe.Select(preset); Refresh(); });

            // A thin frame behind the picture: gold on the costume that is on.
            var frame = frames[index] = new GameObject("Frame", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            frame.transform.SetParent(card.transform, false); frame.transform.SetAsFirstSibling(); frame.raycastTarget = false;
            Inside(frame.rectTransform, (cardWidth - size) / 2 - 3, cardHeight - size - 7, size + 6, size + 6);

            var portrait = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            portrait.transform.SetParent(card.transform, false);
            portrait.raycastTarget = false;
            Inside(portrait.rectTransform, (cardWidth - size) / 2, cardHeight - size - 4, size, size);
            portrait.texture = Picture(preset, out var part); portrait.uvRect = part;

            // The native button pins its label to the bottom. A three-row grid
            // keeps the description above the live preview to leave room for the portrait.
            var label = card.GetComponentInChildren<TextMeshProUGUI>();
            label.enableAutoSizing = true;
            label.fontSizeMin = columns > GuestColumns ? 8 : 11;
            label.fontSizeMax = 17;
            label.fontSize = 17;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            label.margin = Vector4.zero;
            Inside(label.rectTransform, 0, 0, cardWidth, 22);

            if (!Compact(tab))
            {
                var role = Instantiate(popup.bodyTextMesh, card.transform, false);
                role.name = "Costume role";
                Inside(role.rectTransform, 0, 27, cardWidth, 13);
                role.margin = Vector4.zero;
                role.enableAutoSizing = true; role.fontSizeMin = 7; role.fontSizeMax = 10.5f;
                role.color = new Color(.72f, .76f, .8f, 1);
                role.alignment = TextAlignmentOptions.Center;
                role.textWrappingMode = TextWrappingModes.NoWrap;
                role.raycastTarget = false;
                role.text = option.Role;
            }

            // A plate of its own behind the word: a text mark is drawn over its letters and hid the costume with them.
            var plate = plates[index] = new GameObject("Equipped plate", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            plate.transform.SetParent(card.transform, false); plate.raycastTarget = false; plate.color = new Color(0, 0, 0, .78f);
            Inside(plate.rectTransform, (cardWidth - size) / 2, cardHeight - size - 4, size, 11);
            var status = equipped[index] = Instantiate(popup.bodyTextMesh, card.transform, false);
            status.name = "Equipped";
            Inside(status.rectTransform, (cardWidth - size) / 2, cardHeight - size - 4, size, 11);
            status.margin = Vector4.zero;
            status.enableAutoSizing = true; status.fontSizeMin = 5; status.fontSizeMax = 10;
            status.textWrappingMode = TextWrappingModes.NoWrap;
            status.alignment = TextAlignmentOptions.Center;
            status.color = new Color(1f, .86f, .4f, 1);
            status.raycastTarget = false;
            status.text = Plain(L.T("<mark=#000000C0> НАДЕТ </mark>"));
        }

        static string Plain(string marked) => marked.Replace("<mark=#000000C0>", "").Replace("</mark>", "").Trim();
        Texture Picture(int preset, out Rect part)
        {
            bool suit = HostSuits.Is(preset), bar = BarOutfits.Is(preset), own = suit || bar || FineryKin.Any(preset);
            part = own ? new Rect(0, 0, 1, 1) : new Rect((float)ChristmasWardrobe.PortraitIndex(preset) / ChristmasWardrobe.Pictured, 0, 1f / ChristmasWardrobe.Pictured, 1);
            return suit ? HostSuits.Portrait(preset) : bar ? BarOutfits.Portrait(preset) : own ? FineryKin.Portrait(preset) : portraits;
        }

        void BuildPreview(MenuButton template)
        {
            previewImage = new GameObject("Live costume", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            previewImage.transform.SetParent(transform, false);
            previewImage.raycastTarget = false;
            previewName = Instantiate(popup.bodyTextMesh, transform, false);
            previewName.margin = Vector4.zero;
            previewName.enableAutoSizing = true;
            previewName.fontSizeMin = 12;
            previewName.fontSizeMax = 20;
            previewName.alignment = TextAlignmentOptions.Midline;
            previewName.raycastTarget = false;
            previewRole = Instantiate(previewName, transform, false);
            Place(previewRole.rectTransform, PreviewLeft, 104, PreviewWidth, 14);
            previewRole.fontSizeMin = 8;
            previewRole.fontSizeMax = 12;
            previewRole.color = new Color(.72f, .76f, .8f, 1);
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
            step = Control("Costume step", L.T("Шаг"), PreviewLeft + 50, PreviewWidth - 100, preview.Step);
            turnRight = Control("Turn costume right", "›", PreviewLeft + PreviewWidth - 46, 46, () => preview.Turn(35));
        }

        void SwitchCategory(int tab)
        {
            category = tab;
            hoveredPreset = 0;
            int selected = wardrobe.Worn;
            ShowPreview(Pages[tab].Contains(selected - 1) ? selected : Pages[tab][0] + 1);
            Refresh();
        }

        void ShowPreview(int preset)
        {
            if (previewPreset == preset) return;
            livePreview = false;
            if (preview && (!HostSuits.Is(preset) || HostSuits.Ready(preset)))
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
            var flat = Picture(preset, out var whole);
            previewImage.texture = livePreview ? (Texture)preview.Image : flat;
            previewImage.uvRect = livePreview ? new Rect(0,0,1,1) : whole;
            Place(previewImage.rectTransform, PreviewLeft, -101f, PreviewWidth, livePreview ? PreviewWidth * 400f / 384f : PreviewWidth);
            var option = Option(preset);
            bool compact = Compact(ChristmasWardrobe.Category(preset));
            previewName.text = option.Name;
            Place(previewName.rectTransform, PreviewLeft, compact ? 118 : 109, PreviewWidth, 23);
            previewRole.text = preset <= Roles.Length ? Roles[preset - 1] : option.Role;
            previewRole.enabled = compact;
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
                if (!cards[i]) continue;
                int group = ChristmasWardrobe.Category(i + 1);
                bool visible = group == category;
                cards[i].GetComponent<MenuSelectableElement>().interactable = visible;
                cards[i].gameObject.SetActive(visible);
                bool allowed=ChristmasWardrobe.Allowed(i+1);
                bool selected = i + 1 == wardrobe.Worn && allowed;
                equipped[i].text=Plain(allowed ? L.T("<mark=#000000C0> НАДЕТ </mark>") : L.T("<mark=#000000C0> НУЖНА РОЛЬ </mark>"));
                cards[i].colorNormal = selected ? popup.okButton.colorHover : allowed ? popup.okButton.colorNormal : new Color(.25f,.27f,.30f,1);
                equipped[i].enabled = plates[i].enabled = selected || !allowed;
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
                bool hasNextRow = (i / columns + 1) * columns < page.Length;
                nav.selectOnDown = hasNextRow ? Card(Math.Min(i + columns, page.Length - 1)) : back;
                element.navigation = nav;
            }
            for(int i=0;i<tabs.Length;i++) {
                var element=tabs[i].GetComponent<MenuSelectableElement>();var nav=element.navigation;
                nav.selectOnLeft=tabs[(i+tabs.Length-1)%tabs.Length].GetComponent<MenuSelectableElement>();nav.selectOnRight=tabs[(i+1)%tabs.Length].GetComponent<MenuSelectableElement>();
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
                previewImage.texture = Picture(previewPreset, out var part);
                previewImage.uvRect = part;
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
