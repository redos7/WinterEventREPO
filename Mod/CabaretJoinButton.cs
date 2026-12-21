using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace StarlightCabaret
{
    // (2.34.19) The event's entry in the game's own main menu: one more line of the vanilla column, set above its first entry on the
    // same left edge and row pitch, in the game's own letters, warm amber, with a small snowflake hung in the margin and two short
    // language tags «RU EN» after it. Hover/focus/click are the game's own (blue selection box, white text, yellow flash). Chosen out of
    // five candidates rendered in game (centred frost plate, gold script plate, bulb marquee, bare title with a snow line, this one);
    // their art generator is Authoring/join_button.py's history. The join itself (NativeCabaretClient / CabaretServerJoin) is unchanged.
    internal sealed class CabaretJoinButton : MonoBehaviour
    {
        internal static string Title => L.T("Сервер событий");
        static string CheckingTitle => L.T("Проверяем сервер…");
        static readonly Color IdleText = new Color32(246, 196, 120, 255);
        static readonly Color IdleAmber = new Color32(250, 173, 78, 255);
        static readonly Color FocusAmber = new Color32(255, 218, 167, 255);
        static readonly Color DimTag = new Color32(150, 160, 166, 255);
        const float Pad = 6f, IconSize = 15f;
        static readonly AccessTools.FieldRef<MenuButton, bool> Hovering =
            AccessTools.FieldRefAccess<MenuButton, bool>("hovering");
        static readonly AccessTools.FieldRef<MenuPage, MenuPage.PageState> PageState =
            AccessTools.FieldRefAccess<MenuPage, MenuPage.PageState>("currentPageState");

        readonly List<Texture2D> textures = new List<Texture2D>(1);
        internal UnityEngine.UI.Button Control { get; private set; }
        MenuPage page;
        MenuButton nativeButton;
        MenuSelectableElement selectable;
        RectTransform hitArea, holder, canvas, content, column;
        CanvasGroup fade, languages;
        MenuButton russian, english;
        Image russianMark, englishMark;
        TextMeshProUGUI title;
        RawImage snowflake;
        Sound chime;
        bool checking, revealed;
        float rotation, focus;

        static GameObject CopyButton(MenuPageMain menu, Transform parent, string label)
        {
            // Instantiate under an inactive parent so the tutorial's bindings never run.
            var copy = Instantiate(menu.tutorialButton.gameObject, parent, false);
            copy.SetActive(false);
            copy.name = label;
            foreach (var localizer in copy.GetComponentsInChildren<LocalizationChangedEvent>(true))
                DestroyImmediate(localizer);
            var button = copy.GetComponent<MenuButton>();
            button.buttonTextString = label;
            button.rectTransformSelection = (RectTransform)copy.transform;
            button.resizeButton = false;
            button.customHoverArea = true;
            button.holdLogic = false;
            return copy;
        }

        internal static CabaretJoinButton Create(MenuPageMain menu)
        {
            var template = menu.tutorialButton;
            var staging = new GameObject("Event button setup");
            staging.SetActive(false);
            var copy = CopyButton(menu, staging.transform, Title);
            copy.transform.SetParent(menu.transform, false);
            copy.transform.SetAsLastSibling();

            var view = copy.AddComponent<CabaretJoinButton>();
            view.column = (RectTransform)template.transform.parent;
            view.Build(menu, template.GetComponentInParent<Canvas>().rootCanvas);
            view.BuildLanguages(menu);
            view.LinkNavigation();
            Destroy(staging);
            return view;
        }

        internal void Bind(UnityAction action)
        {
            Control.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
            Control.onClick.AddListener(action);
            gameObject.SetActive(true);
            languages.gameObject.SetActive(true);
            nativeButton.colorNormal = IdleText;
            nativeButton.colorHover = Color.white;
        }

        void BuildLanguages(MenuPageMain menu)
        {
            // Siblings of Join, so picking a language cannot also start a connection.
            var row = Child("Event languages", (RectTransform)menu.transform, Vector2.zero, Vector2.zero);
            row.gameObject.SetActive(false);
            languages = row.gameObject.AddComponent<CanvasGroup>();
            languages.alpha = 0;
            MenuButton Choice(string label, bool ru, out Image mark)
            {
                var copy = CopyButton(menu, row, label);
                var button = copy.GetComponent<MenuButton>();
                var rect = (RectTransform)copy.transform;
                rect.localScale = Vector3.one;
                var text = copy.GetComponentInChildren<TextMeshProUGUI>(true);
                text.text = label;
                text.fontStyle = FontStyles.Normal;
                text.raycastTarget = false;
                CabaretPauseMenu.Fit(button, 15);
                text.alignment = TextAlignmentOptions.Midline;
                var size = new Vector2(34, 22);
                SetRect(rect, size, new Vector2(ru ? -19 : 19, 0));
                SetRect(text.rectTransform, size, Vector2.zero);
                var hit = DeskKit.Box("Language hit", rect, 0, 0, 34, 22, new Color(0, 0, 0, 0));
                hit.raycastTarget = true;
                SetRect(hit.rectTransform, size, Vector2.zero);
                hit.transform.SetAsFirstSibling();
                mark = DeskKit.Box("Selected language", rect, 0, 0, 16, 2, IdleAmber);
                SetRect(mark.rectTransform, new Vector2(16, 2), Vector2.down * 10);
                DeskKit.Rebind(button, () => SelectLanguage(ru));
                copy.SetActive(true);
                return button;
            }
            russian = Choice("RU", true, out russianMark); // loc:keep Language tags.
            english = Choice("EN", false, out englishMark); // loc:keep
        }

        void LinkNavigation()
        {
            // Join is the column's new first line: down goes into the column, right to the language tags, and the column's first
            // entry goes up to Join.
            var left = russian.GetComponent<MenuSelectableElement>();
            var right = english.GetComponent<MenuSelectableElement>();
            var top = VanillaColumn().FirstOrDefault()?.GetComponent<MenuSelectableElement>();
            Navigation Nav(Selectable up, Selectable down, Selectable l, Selectable r) =>
                new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down, selectOnLeft = l, selectOnRight = r };
            left.navigation = Nav(null, top, selectable, right);
            right.navigation = Nav(null, top, left, null);
            selectable.navigation = Nav(null, top, null, left);
            if (top)
            {
                var n = top.navigation;
                if (n.mode == Navigation.Mode.Explicit) { n.selectOnUp = selectable; top.navigation = n; }
            }
            RefreshLanguages();
        }

        static TextMeshProUGUI Label(MenuButton b) => b.GetComponentInChildren<TextMeshProUGUI>(true);

        List<MenuButton> VanillaColumn() => column.GetComponentsInChildren<MenuButton>(false)
            .Where(b => b && !b.transform.IsChildOf(transform) && !(languages && b.transform.IsChildOf(languages.transform)) && Label(b))
            .OrderByDescending(b => b.transform.position.y).ToList();

        void SelectLanguage(bool ru)
        {
            if (checking || !Control.IsInteractable() || PageState(page) != MenuPage.PageState.Active) return;
            L.ChooseLanguage(ru);
            Relabel();
        }

        internal void Relabel()
        {
            name = nativeButton.buttonTextString = title.text = checking ? CheckingTitle : Title;
            FitTitle();
            RefreshLanguages();
        }

        void FitTitle()
        {
            float width = Mathf.Ceil(title.GetPreferredValues(title.text).x);
            var size = new Vector2(width + Pad * 2f, Mathf.Round(title.fontSize * 1.3f));
            hitArea.sizeDelta = content.sizeDelta = size;
            title.rectTransform.sizeDelta = new Vector2(width + 2, size.y);
        }

        void RefreshLanguages()
        {
            russianMark.enabled = L.Ru;
            englishMark.enabled = !L.Ru;
            DeskKit.Colour(russian, L.Ru ? FocusAmber : DimTag);
            DeskKit.Colour(english, L.Ru ? DimTag : FocusAmber);
            var nav = selectable.navigation;
            nav.selectOnRight = (L.Ru ? russian : english).GetComponent<MenuSelectableElement>();
            selectable.navigation = nav;
        }

        void Build(MenuPageMain menu, Canvas rootCanvas)
        {
            page = menu.GetComponent<MenuPage>();
            holder = (RectTransform)menu.transform.parent;
            canvas = (RectTransform)rootCanvas.transform;
            hitArea = (RectTransform)transform;

            nativeButton = GetComponent<MenuButton>();
            nativeButton.doButtonEffect = true;
            nativeButton.doHoverEffect = true;
            nativeButton.customColors = false;

            Control = GetComponent<UnityEngine.UI.Button>();
            Control.transition = Selectable.Transition.None;
            Control.navigation = new Navigation { mode = Navigation.Mode.None };
            selectable = GetComponent<MenuSelectableElement>();

            // The game's own face and size, as its other entries.
            title = GetComponentInChildren<TextMeshProUGUI>(true);
            title.fontStyle |= FontStyles.UpperCase;
            title.alignment = TextAlignmentOptions.Midline;
            title.enableAutoSizing = false;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.margin = Vector4.zero;
            title.raycastTarget = false;
            title.color = IdleText;
            title.text = Title;

            SetRect(hitArea, Vector2.zero, Vector2.zero);
            content = Child("Join content", hitArea, Vector2.zero, Vector2.zero);
            fade = content.gameObject.AddComponent<CanvasGroup>();
            fade.alpha = 0f;
            fade.blocksRaycasts = false;
            title.rectTransform.SetParent(content, false);
            SetRect(title.rectTransform, Vector2.zero, Vector2.zero);
            snowflake = CreateGraphic("Snowflake", content, Vector2.one * IconSize, Vector2.zero, IdleAmber);
            FitTitle();
            Place();

            using var file = OpenArt("JoinChime.wav");
            using var reader = new BinaryReader(file);
            chime = new Sound
            {
                Sounds = new[] { EventFoley.ReadPcm(reader, "Starlight Join Chime") },
                SpatialBlend = 0f,
                Volume = .18f,
                VolumeRandom = 0f,
                PitchRandom = 0f,
            };
        }

        internal void PlayChime()
        {
            var manager = MenuManager.instance;
            if (manager)
            {
                chime.Type = manager.soundAction.Type;
                chime.Play(transform.position);
            }
        }

        internal void SetChecking(bool value)
        {
            checking = value;
            languages.gameObject.SetActive(!value);
            Control.interactable = selectable.interactable = !value;
            title.text = value ? CheckingTitle : Title;
            FitTitle();
        }

        void LateUpdate()
        {
            Place();
            if (!revealed && PageState(page) == MenuPage.PageState.Active && Control.IsInteractable())
                revealed = true;
            if (!revealed)
                return;

            float dt = Time.unscaledDeltaTime;
            fade.alpha = Mathf.MoveTowards(fade.alpha, 1f, dt * 6f);
            languages.alpha = fade.alpha;
            focus = Mathf.MoveTowards(focus, Hovering(nativeButton) ? 1f : 0f, dt * 11f);
            snowflake.color = Color.Lerp(IdleAmber, FocusAmber, focus);
            // Hung in the margin, so the letters keep the column's left edge.
            snowflake.rectTransform.anchoredPosition = new Vector2(-(hitArea.sizeDelta.x * .5f + IconSize * .5f + 4f), title.rectTransform.anchoredPosition.y);
            rotation = checking ? Mathf.Repeat(rotation - 175f * dt, 360f) : 0f;
            snowflake.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rotation);
        }

        void Place()
        {
            if (PlaceInColumn()) return;
            // Fallback (no column found): the HUD midpoint in Menu Holder coordinates; the page carries its own transitions.
            Vector3 center = holder.InverseTransformPoint(canvas.TransformPoint(canvas.rect.center));
            hitArea.localPosition = new Vector3(center.x, center.y, 0f);
            if (languages) languages.transform.localPosition = hitArea.localPosition - Vector3.up * (hitArea.sizeDelta.y / 2 + 20);
        }

        bool PlaceInColumn()
        {
            // One row above the game's first entry, its letters on the same left edge; followed every frame, so the page's own
            // slide-in and out carry it with the column.
            var vanilla = VanillaColumn();
            if (vanilla.Count < 2) return false;
            var first = Label(vanilla[0]);
            var second = Label(vanilla[1]);
            var bounds = first.textBounds;
            if (bounds.size.x <= 0f) return false;
            Vector3 left = first.transform.TransformPoint(new Vector3(bounds.min.x, bounds.center.y, 0));
            float row = first.transform.position.y - second.transform.position.y;
            var parent = (RectTransform)hitArea.parent;
            Vector3 local = parent.InverseTransformPoint(left + Vector3.up * row);
            hitArea.localPosition = new Vector3(local.x + hitArea.sizeDelta.x * .5f - Pad, local.y, 0f);
            if (languages) languages.transform.localPosition = hitArea.localPosition + Vector3.right * (hitArea.sizeDelta.x * .5f + 48f);
            return true;
        }

        RawImage CreateGraphic(string name, RectTransform parent, Vector2 size, Vector2 position, Color color)
        {
            var image = Child(name, parent, size, position).gameObject.AddComponent<RawImage>();
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                name = "Join " + name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            textures.Add(texture);
            using var file = OpenArt(name + ".png");
            using var reader = new BinaryReader(file);
            if (!ImageConversion.LoadImage(texture, reader.ReadBytes((int)file.Length), true))
                throw new InvalidDataException(name);
            image.texture = texture;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static Stream OpenArt(string fileName) =>
            typeof(CabaretJoinButton).Assembly.GetManifestResourceStream("JoinArt." + fileName)
            ?? throw new FileNotFoundException(fileName);

        static RectTransform Child(string name, RectTransform parent, Vector2 size, Vector2 position)
        {
            var child = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer };
            var rect = (RectTransform)child.transform;
            rect.SetParent(parent, false);
            SetRect(rect, size, position);
            return rect;
        }

        static void SetRect(RectTransform rect, Vector2 size, Vector2 position)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = size;
            rect.anchoredPosition3D = position;
        }

        void OnDestroy()
        {
            if (languages) Destroy(languages.gameObject);
            foreach (var texture in textures)
                Destroy(texture);
            if (chime != null)
                Destroy(chime.Sounds[0], chime.Sounds[0].length);
        }
    }
}
