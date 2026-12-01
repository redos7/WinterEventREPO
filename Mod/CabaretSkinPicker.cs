using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    internal sealed class CabaretSkinPicker : MonoBehaviour
    {
        // Dimensions in the pause menu's native 720 × 405 canvas.
        const float Width = 278f, RowHeight = 32f, Gap = 2f, ListTop = 80f;
        const int CostumesPerPage = 5;
        readonly MenuButton[] rows = new MenuButton[ChristmasWardrobe.Options.Count];
        readonly TextMeshProUGUI[] equipped = new TextMeshProUGUI[ChristmasWardrobe.Options.Count];
        Texture2D portraits;
        ChristmasWardrobe wardrobe;
        MenuPagePopUp popup;
        MenuButton turnPage;
        TextMeshProUGUI pageNumber;
        int pageIndex;

        int PageCount => (rows.Length + CostumesPerPage - 1) / CostumesPerPage;

        internal static void Open(ChristmasWardrobe wardrobe)
        {
            MenuManager.instance.PagePopUp("Christmas skins", Color.white, "", "Back", false);
            var popup = MenuPagePopUp.instance;
            var picker = popup.gameObject.AddComponent<CabaretSkinPicker>();
            picker.wardrobe = wardrobe;
            picker.Build(popup);
        }

        void Build(MenuPagePopUp popup)
        {
            this.popup = popup;
            var page = popup.GetComponent<MenuPage>();
            popup.bodyTextMesh.raycastTarget = false;
            // Stretch the native sliced dialog behind the five rows. Keep its sprite,
            // tint and scaling, and the same header and footer typography as stock.
            var panel = (RectTransform)popup.transform.Find("Panel");
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 274f / panel.localScale.y);
            var selectionBox = page.GetComponentInChildren<MenuSelectionBox>(true);
            ((RectTransform)page.menuHeader.transform.parent).anchoredPosition = Vector2.up * 108f;

            using (var file = typeof(CabaretSkinPicker).Assembly.GetManifestResourceStream("Wardrobe.SkinPortraits.png"))
            using (var reader = new BinaryReader(file))
            {
                portraits = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = "Skin portraits" };
                ImageConversion.LoadImage(portraits, reader.ReadBytes((int)file.Length), true);
                portraits.wrapMode = TextureWrapMode.Clamp;
            }

            for (int i = 0; i < rows.Length; i++) BuildRow(popup.okButton, i);

            var back = popup.okButton;
            if (PageCount > 1)
            {
                turnPage = Instantiate(back, transform, false);
                turnPage.name = "Turn skin page";
                PlaceFooter(turnPage, 20f);
                CabaretPauseMenu.SetAction(turnPage, "Next page", () => ShowPage((pageIndex + 1) % PageCount));
                pageNumber = Instantiate(popup.bodyTextMesh, transform, false);
                pageNumber.name = "Skin page number";
                Place(pageNumber.rectTransform, -20, -125, 40, 30);
                pageNumber.fontSize = 16;
                pageNumber.enableAutoSizing = false;
                pageNumber.alignment = TextAlignmentOptions.Midline;
            }
            PlaceFooter(back, turnPage ? -132f : -56f);
            CabaretPauseMenu.SetAction(back, "Back", popup.ButtonEvent);
            ShowPage((wardrobe.Selected - 1) / CostumesPerPage);
            if (selectionBox) selectionBox.transform.SetAsLastSibling();
        }

        static void PlaceFooter(MenuButton button, float x)
        {
            button.resizeButton = false;
            Place((RectTransform)button.transform, x, -125f, 112f, 30f);
        }

        void BuildRow(MenuButton template, int index)
        {
            var row = rows[index] = Instantiate(template, transform, false);
            int preset = index + 1;
            row.name = "Skin " + preset;
            row.resizeButton = false;
            row.customHoverArea = true;
            row.holdLogic = false;
            int slot = index % CostumesPerPage;
            Place((RectTransform)row.transform, -Width / 2, ListTop - RowHeight - slot * (RowHeight + Gap), Width, RowHeight);
            var option = ChristmasWardrobe.Options[index];
            CabaretPauseMenu.SetAction(row, option.Name, () => { wardrobe.Select(preset); Refresh(); });

            var label = row.GetComponentInChildren<TextMeshProUGUI>();
            label.enableAutoSizing = false;
            label.fontSize = 23;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.margin = new Vector4(39, 0, 62, 12);
            label.raycastTarget = false;

            var role = Instantiate(popup.bodyTextMesh, row.transform, false);
            role.name = "Costume role";
            Place(role.rectTransform, -Width / 2 + 39, -RowHeight / 2, Width - 104, 13);
            role.margin = Vector4.zero;
            role.enableAutoSizing = false;
            role.fontSize = 14;
            role.color = template.colorNormal;
            role.alignment = TextAlignmentOptions.MidlineLeft;
            role.textWrappingMode = TextWrappingModes.NoWrap;
            role.text = option.Role;

            var portrait = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            portrait.transform.SetParent(row.transform, false);
            portrait.raycastTarget = false;
            Place(portrait.rectTransform, -Width / 2 + 2, -RowHeight / 2 + 1, RowHeight - 2, RowHeight - 2);
            portrait.texture = portraits;
            portrait.uvRect = new Rect((float)index / rows.Length, 0, 1f / rows.Length, 1);

            var status = equipped[index] = Instantiate(popup.bodyTextMesh, row.transform, false);
            status.name = "Equipped";
            Place(status.rectTransform, Width / 2 - 60, -RowHeight / 2, 56, RowHeight);
            status.fontSize = 16;
            status.enableAutoSizing = false;
            status.alignment = TextAlignmentOptions.MidlineRight;
            status.text = "Equipped";
        }

        void Refresh()
        {
            for (int i = 0; i < rows.Length; i++)
            {
                bool selected = i + 1 == wardrobe.Selected;
                rows[i].colorNormal = selected ? popup.okButton.colorHover : popup.okButton.colorNormal;
                equipped[i].enabled = selected;
            }
        }

        void ShowPage(int index)
        {
            pageIndex = index;
            int first = index * CostumesPerPage;
            int end = Mathf.Min(first + CostumesPerPage, rows.Length);
            // The game's focus search iterates registered selectables, including hidden rows.
            for (int i = 0; i < rows.Length; i++)
            {
                bool visible = i >= first && i < end;
                rows[i].GetComponent<MenuSelectableElement>().interactable = visible;
                rows[i].gameObject.SetActive(visible);
            }
            if (turnPage)
            {
                pageNumber.text = $"{index + 1}/{PageCount}";
                var title = index + 1 < PageCount ? "Next page" : (PageCount == 2 ? "Previous page" : "First page");
                turnPage.buttonTextString = title;
                turnPage.GetComponentInChildren<TextMeshProUGUI>().text = title;
            }
            WireNavigation(first, end);
            Refresh();
        }

        void WireNavigation(int first, int end)
        {
            var back = popup.okButton.GetComponent<MenuSelectableElement>();
            var controls = new MenuSelectableElement[1 + end - first];
            for (int i = first; i < end; i++) controls[i - first] = rows[i].GetComponent<MenuSelectableElement>();
            controls[controls.Length - 1] = back;
            for (int i = 0; i < controls.Length; i++)
            {
                var nav = controls[i].navigation;
                nav.selectOnUp = controls[Mathf.Max(0, i - 1)];
                nav.selectOnDown = controls[Mathf.Min(controls.Length - 1, i + 1)];
                nav.selectOnLeft = nav.selectOnRight = controls[i];
                controls[i].navigation = nav;
            }
            if (turnPage)
            {
                var paging = turnPage.GetComponent<MenuSelectableElement>();
                var nav = back.navigation;
                nav.selectOnRight = paging;
                back.navigation = nav;
                nav.selectOnLeft = back;
                nav.selectOnDown = nav.selectOnRight = paging;
                paging.navigation = nav;
            }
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
