using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    internal sealed class CabaretSkinPicker : MonoBehaviour
    {
        // Dimensions in the pause menu's native 720 × 405 canvas.
        const float Width = 284f, RowHeight = 31f, Gap = 3f, ListTop = 84f;
        static readonly Color Gold = new Color32(244, 206, 125, 255);
        static readonly Color Paper = new Color32(222, 229, 224, 255);
        static readonly Color Tile = new Color32(35, 46, 49, 255);
        static readonly Color SelectedTile = new Color32(55, 74, 66, 255);
        readonly MenuButton[] rows = new MenuButton[ChristmasWardrobe.Options.Count];
        readonly Image[] backgrounds = new Image[ChristmasWardrobe.Options.Count];
        readonly TextMeshProUGUI[] equipped = new TextMeshProUGUI[ChristmasWardrobe.Options.Count];
        Texture2D portraits;
        ChristmasWardrobe wardrobe;

        internal static void Open(ChristmasWardrobe wardrobe)
        {
            MenuManager.instance.PagePopUp("Christmas skins", Gold, "", "Back", false);
            var popup = MenuPagePopUp.instance;
            var picker = popup.gameObject.AddComponent<CabaretSkinPicker>();
            picker.wardrobe = wardrobe;
            picker.Build(popup);
        }

        void Build(MenuPagePopUp popup)
        {
            var page = popup.GetComponent<MenuPage>();
            popup.bodyTextMesh.raycastTarget = false;
            // The stock popup draws a framed message box behind its body text.
            var stockPanel = popup.transform.Find("Panel");
            if (stockPanel) stockPanel.gameObject.SetActive(false);
            var card = Graphic<Image>("Skin list panel", transform);
            Place(card.rectTransform, -Width / 2 - 10, -123, Width + 20, 246);
            card.color = new Color32(18, 26, 29, 255);
            // Keep the game's selection outline and header above the panel.
            var selectionBox = page.GetComponentInChildren<MenuSelectionBox>(true);
            if (selectionBox) card.transform.SetSiblingIndex(selectionBox.transform.GetSiblingIndex());

            var header = page.menuHeader;
            var headerGroup = (RectTransform)header.transform.parent;
            headerGroup.anchoredPosition = Vector2.up * 103f;
            header.fontSharedMaterial = header.font.material;
            header.margin = Vector4.zero;
            header.alignment = TextAlignmentOptions.Center;
            header.fontSize = 18;
            header.enableAutoSizing = false;

            using (var file = typeof(CabaretSkinPicker).Assembly.GetManifestResourceStream("Wardrobe.SkinPortraits.png"))
            using (var reader = new BinaryReader(file))
            {
                portraits = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = "Skin portraits" };
                ImageConversion.LoadImage(portraits, reader.ReadBytes((int)file.Length), true);
                portraits.wrapMode = TextureWrapMode.Clamp;
            }

            for (int i = 0; i < rows.Length; i++) BuildRow(popup.okButton, i);

            var back = popup.okButton;
            back.resizeButton = false;
            CabaretPauseMenu.SetAction(back, "Back", popup.ButtonEvent);
            Place((RectTransform)back.transform, -35f, -118f, 70f, 26f);
            var backText = back.GetComponentInChildren<TextMeshProUGUI>();
            backText.fontSharedMaterial = backText.font.material;
            backText.margin = Vector4.zero;
            backText.enableAutoSizing = false;
            backText.fontSize = 14;
            backText.alignment = TextAlignmentOptions.Center;
            back.colorNormal = Paper;
            WireNavigation(back);
            Refresh();
            if (selectionBox) selectionBox.transform.SetAsLastSibling();
        }

        void BuildRow(MenuButton template, int index)
        {
            var row = rows[index] = Instantiate(template, transform, false);
            row.name = "Skin " + index;
            row.resizeButton = false;
            row.customHoverArea = true;
            row.holdLogic = false;
            row.colorHover = Color.white;
            row.colorClick = Gold;
            Place((RectTransform)row.transform, -Width / 2, ListTop - RowHeight - index * (RowHeight + Gap), Width, RowHeight);
            var option = ChristmasWardrobe.Options[index];
            var title = option.Role.Length == 0 ? option.Name :
                option.Name + "\n<size=9><color=#BACAC3>" + option.Role + "</color></size>";
            CabaretPauseMenu.SetAction(row, title, () => { wardrobe.Select(index); Refresh(); });

            var label = row.GetComponentInChildren<TextMeshProUGUI>();
            label.fontSharedMaterial = label.font.material;
            label.enableAutoSizing = false;
            label.fontStyle = FontStyles.Normal;
            label.fontSize = 14;
            label.richText = true;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.margin = new Vector4(36, 0, 58, 0);
            label.raycastTarget = false;

            var fill = backgrounds[index] = Graphic<Image>("Row background", row.transform);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            fill.transform.SetAsFirstSibling();

            var portrait = Graphic<RawImage>("Portrait", row.transform);
            Place(portrait.rectTransform, -Width / 2 + 2, -RowHeight / 2 + 1, RowHeight - 2, RowHeight - 2);
            portrait.texture = portraits;
            portrait.uvRect = new Rect((float)index / rows.Length, 0, 1f / rows.Length, 1);

            var status = equipped[index] = Graphic<TextMeshProUGUI>("Equipped", row.transform);
            Place(status.rectTransform, Width / 2 - 58, -RowHeight / 2, 50, RowHeight);
            status.font = label.font;
            status.fontSize = 10;
            status.alignment = TextAlignmentOptions.MidlineRight;
            status.text = "Equipped";
            status.color = Gold;
        }

        void Refresh()
        {
            for (int i = 0; i < rows.Length; i++)
            {
                bool selected = i == wardrobe.Selected;
                rows[i].colorNormal = selected ? Gold : Paper;
                backgrounds[i].color = selected ? SelectedTile : Tile;
                equipped[i].enabled = selected;
            }
        }

        void WireNavigation(MenuButton back)
        {
            var controls = new MenuSelectableElement[rows.Length + 1];
            for (int i = 0; i < rows.Length; i++) controls[i] = rows[i].GetComponent<MenuSelectableElement>();
            controls[rows.Length] = back.GetComponent<MenuSelectableElement>();
            for (int i = 0; i < controls.Length; i++)
            {
                var nav = controls[i].navigation;
                nav.selectOnUp = controls[Mathf.Max(0, i - 1)];
                nav.selectOnDown = controls[Mathf.Min(controls.Length - 1, i + 1)];
                nav.selectOnLeft = nav.selectOnRight = controls[i];
                controls[i].navigation = nav;
            }
        }

        static T Graphic<T>(string name, Transform parent) where T : MaskableGraphic
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var graphic = go.AddComponent<T>();
            graphic.raycastTarget = false;
            return graphic;
        }

        static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = Vector2.one * .5f;
            rect.pivot = Vector2.zero;
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
        }

        void OnDestroy()
        {
            if (portraits) Destroy(portraits);
        }
    }
}
