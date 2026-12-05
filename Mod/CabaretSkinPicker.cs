using System.IO;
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
        const float GridWidth = 604f;
        static int Columns(int tab) => tab == 0 ? GuestColumns : Pages[tab].Length;
        const float CardHeight = 120f, Gap = 6f, GridTop = 114f, Portrait = 72f;
        static readonly string[] Roles =
        {
            "Щелкунчик-капельмейстер", "Пряничный пекарь", "Звёздная хористка", "Балерина-драже", "Заводной игрушечник",
            "Олений глашатай", "Фонарщица сияния", "Цветочница", "Рождественский дед", "Снегурочка",
        };
        static readonly int[][] Pages = Enumerable.Range(0, 4).Select(tab =>
            Enumerable.Range(0, ChristmasWardrobe.Options.Count)
                .Where(i => ChristmasWardrobe.Category(i + 1) == tab).ToArray()).ToArray();
        readonly MenuButton[] cards = new MenuButton[ChristmasWardrobe.Options.Count];
        readonly TextMeshProUGUI[] equipped = new TextMeshProUGUI[ChristmasWardrobe.Options.Count];
        readonly Image[] frames = new Image[ChristmasWardrobe.Options.Count];
        int category;
        string observedRole;
        void Update() { var role=(string)StageRoles.Mine?["role"]?["kind"]; if(popup && role!=observedRole) { observedRole=role; Refresh(); } }
        readonly MenuButton[] tabs = new MenuButton[4];
        Texture2D portraits;
        ChristmasWardrobe wardrobe;
        MenuPagePopUp popup;

        internal static void Open(ChristmasWardrobe wardrobe)
        {
            MenuManager.instance.PagePopUp("Костюмы", Color.white, "", "Назад", false);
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
            // Stretch the native sliced dialog behind the grid. Keep its sprite, tint and scaling.
            var panel = (RectTransform)popup.transform.Find("Panel");
            float width = GridWidth + 30f, rows = 2, height = rows * CardHeight + (rows - 1) * Gap + 144f;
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
                Place((RectTransform)button.transform,-242+i*122,GridTop+10,116,26);
                CabaretPauseMenu.SetAction(button,names[i],()=>{category=tab;Refresh();});
            }

            var back = popup.okButton;
            back.resizeButton = false;
            Place((RectTransform)back.transform, -56f, GridTop - rows * (CardHeight + Gap) - 30f, 112f, 30f);
            CabaretPauseMenu.SetAction(back, "Назад", popup.ButtonEvent);
            Refresh();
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
            Place((RectTransform)card.transform, -GridWidth / 2 + column * (cardWidth + Gap), GridTop - CardHeight - row * (CardHeight + Gap), cardWidth, CardHeight);
            var option = ChristmasWardrobe.Options[index];
            CabaretPauseMenu.SetAction(card, option.Name, () => { wardrobe.Select(preset); Refresh(); });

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
            label.enableAutoSizing = tab != 0;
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

        void Refresh()
        {
            for (int i = 0; i < cards.Length; i++)
            {
                int group = ChristmasWardrobe.Category(i + 1);
                cards[i].gameObject.SetActive(group==category);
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
                nav.selectOnRight = column + 1 < columns && i + 1 < page.Length ? Card(i + 1) : element;
                nav.selectOnUp = i >= columns ? Card(i - columns) : tabs[category].GetComponent<MenuSelectableElement>();
                nav.selectOnDown = i + columns < page.Length ? Card(i + columns) : back;
                element.navigation = nav;
            }
            for(int i=0;i<4;i++) {
                var element=tabs[i].GetComponent<MenuSelectableElement>();var nav=element.navigation;
                nav.selectOnLeft=tabs[(i+3)%4].GetComponent<MenuSelectableElement>();nav.selectOnRight=tabs[(i+1)%4].GetComponent<MenuSelectableElement>();
                nav.selectOnDown=Card(0);nav.selectOnUp=element;element.navigation=nav;
            }
            var last=back.navigation;last.selectOnUp=Card(page.Length - 1);last.selectOnDown=last.selectOnLeft=last.selectOnRight=back;back.navigation=last;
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
            if (portraits) Destroy(portraits);
        }
    }
}
