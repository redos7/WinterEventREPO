using System.IO;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    internal sealed class CabaretSkinPicker : MonoBehaviour
    {
        // Dimensions in the pause menu's native 720 × 405 canvas.
        const float Width = 278f, RowHeight = 32f, Gap = 2f, ListTop = 80f;
        const float ListLeft = -252f, PreviewLeft = 40f, PreviewWidth = 212f;
        const int CostumesPerPage = 5;
        static readonly AccessTools.FieldRef<MenuManager, RectTransform> Focused =
            AccessTools.FieldRefAccess<MenuManager, RectTransform>("currentMenuIDTransform");
        readonly MenuButton[] rows = new MenuButton[ChristmasWardrobe.Options.Count];
        readonly TextMeshProUGUI[] equipped = new TextMeshProUGUI[ChristmasWardrobe.Options.Count];
        Texture2D portraits;
        ChristmasWardrobe wardrobe;
        MenuPagePopUp popup;
        MenuButton turnPage;
        TextMeshProUGUI pageNumber;
        CabaretFittingPreview preview;
        RawImage previewImage;
        TextMeshProUGUI previewName;
        MenuButton turnLeft, step, turnRight;
        int pageIndex, previewPreset, hoveredPreset;
        float hoverSince;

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
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 530f / panel.localScale.x);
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
            BuildPreview(back);
            if (PageCount > 1)
            {
                turnPage = Instantiate(back, transform, false);
                turnPage.name = "Turn skin page";
                PlaceFooter(turnPage, ListLeft + Width - 112f);
                CabaretPauseMenu.SetAction(turnPage, "Next page", () => ShowPage((pageIndex + 1) % PageCount));
                pageNumber = Instantiate(popup.bodyTextMesh, transform, false);
                pageNumber.name = "Skin page number";
                Place(pageNumber.rectTransform, ListLeft + (Width - 40f) / 2f, -125, 40, 30);
                pageNumber.fontSize = 16;
                pageNumber.enableAutoSizing = false;
                pageNumber.alignment = TextAlignmentOptions.Midline;
            }
            PlaceFooter(back, ListLeft);
            CabaretPauseMenu.SetAction(back, "Back", popup.ButtonEvent);
            ShowPage((wardrobe.Selected - 1) / CostumesPerPage);
            if (selectionBox) selectionBox.transform.SetAsLastSibling();
        }

        void BuildPreview(MenuButton template)
        {
            previewImage = new GameObject("Live costume", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            previewImage.transform.SetParent(transform, false);
            previewImage.raycastTarget = false;
            Place(previewImage.rectTransform, PreviewLeft, -90f, PreviewWidth, 160f);
            previewName = Instantiate(popup.bodyTextMesh, transform, false);
            Place(previewName.rectTransform, PreviewLeft, 70f, PreviewWidth, 21f);
            previewName.fontSize = 19;
            previewName.margin = Vector4.zero;
            previewName.enableAutoSizing = false;
            previewName.alignment = TextAlignmentOptions.Midline;

            preview = CabaretFittingPreview.Create(wardrobe);
            if (!preview) return;
            previewImage.texture = preview.Image;
            turnLeft = PreviewButton(template, "Turn costume left", "<", PreviewLeft, 45f, () => preview.Turn(-35f));
            step = PreviewButton(template, "Costume step", "Step", PreviewLeft + 47f, PreviewWidth - 94f, preview.Step);
            turnRight = PreviewButton(template, "Turn costume right", ">", PreviewLeft + PreviewWidth - 45f, 45f, () => preview.Turn(35f));
        }

        MenuButton PreviewButton(MenuButton template, string name, string label, float x, float width, UnityEngine.Events.UnityAction action)
        {
            var button = Instantiate(template, transform, false);
            button.name = name;
            button.resizeButton = false;
            button.holdLogic = false;
            Place((RectTransform)button.transform, x, -125f, width, 30f);
            CabaretPauseMenu.SetAction(button, label, action);
            return button;
        }

        void ShowPreview(int preset)
        {
            if (preset == previewPreset) return;
            if (preview) preview.Show(preset);
            else
            {
                previewImage.texture = portraits;
                previewImage.uvRect = new Rect((float)(preset - 1) / rows.Length, 0, 1f / rows.Length, 1);
                Place(previewImage.rectTransform, PreviewLeft + 26f, -88f, 160f, 160f);
            }
            previewName.text = ChristmasWardrobe.Options[preset - 1].Name;
            previewPreset = preset;
            if (preview) WirePreviewControls(preset);
        }

        void LateUpdate()
        {
            if (!popup || !MenuManager.instance) return;
            var focus = Focused(MenuManager.instance);
            int next = 0;
            for (int i = pageIndex * CostumesPerPage; focus && i < Mathf.Min((pageIndex + 1) * CostumesPerPage, rows.Length); i++)
                if (rows[i].rectTransformSelection == focus) { next = i + 1; break; }
            if (hoveredPreset != next) { hoveredPreset = next; hoverSince = Time.unscaledTime; }
            if (next > 0 && Time.unscaledTime - hoverSince >= .1f) ShowPreview(next);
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
            Place((RectTransform)row.transform, ListLeft, ListTop - RowHeight - slot * (RowHeight + Gap), Width, RowHeight);
            var option = ChristmasWardrobe.Options[index];
            CabaretPauseMenu.SetAction(row, option.Name, () => { ShowPreview(preset); wardrobe.Select(preset); Refresh(); });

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
            ShowPreview(wardrobe.Selected > first && wardrobe.Selected <= end ? wardrobe.Selected : first + 1);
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
            if (!preview) return;
            var left = turnLeft.GetComponent<MenuSelectableElement>();
            var footer = turnPage ? turnPage.GetComponent<MenuSelectableElement>() : back;
            for (int i = 0; i < end - first; i++) LinkRight(controls[i], left);
            LinkRight(footer, left);
        }

        void WirePreviewControls(int preset)
        {
            var row = rows[preset - 1].GetComponent<MenuSelectableElement>();
            var footer = (turnPage ? turnPage : popup.okButton).GetComponent<MenuSelectableElement>();
            var left = turnLeft.GetComponent<MenuSelectableElement>();
            var walk = step.GetComponent<MenuSelectableElement>();
            var right = turnRight.GetComponent<MenuSelectableElement>();
            PreviewNavigation(left, footer, walk, row);
            PreviewNavigation(walk, left, right, row);
            PreviewNavigation(right, walk, right, row);
        }

        static void LinkRight(MenuSelectableElement button, MenuSelectableElement target)
        {
            var nav = button.navigation;
            nav.selectOnRight = target;
            button.navigation = nav;
        }

        static void PreviewNavigation(MenuSelectableElement button, MenuSelectableElement left, MenuSelectableElement right, MenuSelectableElement up)
        {
            var nav = button.navigation;
            nav.selectOnLeft = left;
            nav.selectOnRight = right;
            nav.selectOnUp = up;
            nav.selectOnDown = button;
            button.navigation = nav;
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
            if (preview) { preview.gameObject.SetActive(false); Destroy(preview.gameObject); }
            if (portraits) Destroy(portraits);
        }

        void OnDisable() { if (preview) preview.gameObject.SetActive(false); }
        void OnEnable() { if (preview) preview.gameObject.SetActive(true); }
    }
}
