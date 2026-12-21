using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace StarlightCabaret
{
    internal sealed class CabaretJoinButton : MonoBehaviour
    {
        internal static string Title => L.T("Сервер событий");
        static string CheckingTitle => L.T("Проверяем сервер…");
        const float SideWidth = 36f;
        static readonly Color IdleText = new Color32(207, 214, 216, 255);
        static readonly Color IdleAmber = new Color32(250, 173, 78, 255);
        static readonly Color FocusAmber = new Color32(255, 218, 167, 255);
        static readonly Color IdleChevron = new Color32(154, 168, 175, 255);
        static readonly AccessTools.FieldRef<MenuButton, bool> Hovering =
            AccessTools.FieldRefAccess<MenuButton, bool>("hovering");
        static readonly AccessTools.FieldRef<MenuPage, MenuPage.PageState> PageState =
            AccessTools.FieldRefAccess<MenuPage, MenuPage.PageState>("currentPageState");

        readonly List<Texture2D> textures = new List<Texture2D>(3);
        internal UnityEngine.UI.Button Control { get; private set; }
        MenuPage page;
        MenuButton nativeButton;
        MenuSelectableElement selectable;
        RectTransform hitArea, holder, canvas;
        CanvasGroup fade, languages;
        MenuButton russian, english;
        Image russianMark, englishMark;
        TextMeshProUGUI title;
        RawImage plate, snowflake, chevron;
        Sound chime;
        bool checking, revealed;
        float rotation, focus, sideCenter;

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
            view.Build(menu, template.GetComponentInParent<Canvas>().rootCanvas);
            view.BuildLanguages(menu);
            view.LinkLeftColumn(template.transform.parent);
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
                CabaretPauseMenu.Fit(button, 18);
                text.alignment = TextAlignmentOptions.Midline;
                var size = new Vector2(90, 26);
                SetRect(rect, size, new Vector2(ru ? -48 : 48, 0));
                SetRect(text.rectTransform, size, Vector2.zero);
                var background = DeskKit.Box("Language plate", rect, 0, 0, 90, 26, new Color32(16, 25, 34, 215));
                background.raycastTarget = true;
                SetRect(background.rectTransform, size, Vector2.zero);
                background.transform.SetAsFirstSibling();
                mark = DeskKit.Box("Selected language", rect, 0, 0, 90, 2, IdleAmber);
                SetRect(mark.rectTransform, new Vector2(90, 2), Vector2.down * 12);
                DeskKit.Rebind(button, () => SelectLanguage(ru));
                copy.SetActive(true);
                return button;
            }
            russian = Choice("Русский", true, out russianMark); // loc:keep Both languages use their own names.
            english = Choice("English", false, out englishMark);
            var left = russian.GetComponent<MenuSelectableElement>();
            var right = english.GetComponent<MenuSelectableElement>();
            var a = left.navigation;
            a.selectOnUp = selectable;
            a.selectOnRight = right;
            left.navigation = a;
            var b = right.navigation;
            b.selectOnUp = selectable;
            b.selectOnLeft = left;
            right.navigation = b;
            RefreshLanguages();
        }

        void SelectLanguage(bool ru)
        {
            if (checking || !Control.IsInteractable() || PageState(page) != MenuPage.PageState.Active) return;
            L.ChooseLanguage(ru);
            name = nativeButton.buttonTextString = title.text = Title;
            FitTitle();
            RefreshLanguages();
        }

        void FitTitle()
        {
            float width = Mathf.Max(title.GetPreferredValues(Title).x, title.GetPreferredValues(CheckingTitle).x);
            // Keep the plate steady when switching between the two captions.
            var size = new Vector2(Mathf.Max(350f, Mathf.Ceil(width) + SideWidth * 2f + 10f), title.fontSize * 1.64f);
            hitArea.sizeDelta = plate.rectTransform.sizeDelta = ((RectTransform)fade.transform).sizeDelta = size;
            title.rectTransform.sizeDelta = new Vector2(width + 2, size.y);
            sideCenter = (size.x - SideWidth) * .5f;
        }

        void RefreshLanguages()
        {
            russianMark.enabled = L.Ru;
            englishMark.enabled = !L.Ru;
            DeskKit.Colour(russian, L.Ru ? FocusAmber : IdleText);
            DeskKit.Colour(english, L.Ru ? IdleText : FocusAmber);
            var nav = selectable.navigation;
            nav.selectOnDown = (L.Ru ? russian : english).GetComponent<MenuSelectableElement>();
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

            title = GetComponentInChildren<TextMeshProUGUI>(true);
            // (2.25) The event's button is lettered as the estate's signs are (painted script); the game's face if that cannot be made.
            if (!FestiveLettering.Restyle(title, Treatment.Painted, FestiveLettering.Seed("join button"), false)) title.fontStyle |= FontStyles.UpperCase;
            title.alignment = TextAlignmentOptions.Midline;
            title.enableAutoSizing = false;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.margin = Vector4.zero;
            title.raycastTarget = false;
            title.color = IdleText;

            SetRect(hitArea, Vector2.zero, Vector2.zero);
            Center();

            var content = Child("Join content", hitArea, Vector2.zero, Vector2.zero);
            fade = content.gameObject.AddComponent<CanvasGroup>();
            fade.alpha = 0f;
            fade.blocksRaycasts = false;
            plate = CreateGraphic("Plate", content, Vector2.zero, Vector2.zero, Color.white);
            title.rectTransform.SetParent(content, false);
            SetRect(title.rectTransform, Vector2.zero, Vector2.zero);
            FitTitle();
            snowflake = CreateGraphic("Snowflake", content, Vector2.one * 20f, Vector2.left * sideCenter, IdleAmber);
            chevron = CreateGraphic("Chevron", content, Vector2.one * 13f, Vector2.right * sideCenter, IdleChevron);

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

        void LinkLeftColumn(Transform column)
        {
            foreach (var other in column.GetComponentsInChildren<MenuSelectableElement>(true))
            {
                var navigation = other.navigation;
                if (navigation.mode == Navigation.Mode.None || navigation.selectOnRight)
                    continue;
                navigation.selectOnRight = selectable;
                other.navigation = navigation;
            }
        }

        internal void SetChecking(bool value)
        {
            checking = value;
            languages.gameObject.SetActive(!value);
            Control.interactable = selectable.interactable = !value;
            title.text = value ? CheckingTitle : Title;
            chevron.enabled = !value;
        }

        void LateUpdate()
        {
            Center();
            if (!revealed && PageState(page) == MenuPage.PageState.Active && Control.IsInteractable())
                revealed = true;
            if (!revealed)
                return;

            float dt = Time.unscaledDeltaTime;
            fade.alpha = Mathf.MoveTowards(fade.alpha, 1f, dt * 6f);
            languages.alpha = fade.alpha;
            focus = Mathf.MoveTowards(focus, Hovering(nativeButton) ? 1f : 0f, dt * 11f);
            // Let the stock blue selection and yellow click flash show through the plate.
            plate.color = new Color(1f, 1f, 1f, 1f - focus);
            snowflake.color = Color.Lerp(IdleAmber, FocusAmber, focus);
            chevron.color = Color.Lerp(IdleChevron, Color.white, focus);
            float lift = title.rectTransform.anchoredPosition.y;
            snowflake.rectTransform.anchoredPosition = new Vector2(-sideCenter, lift);
            chevron.rectTransform.anchoredPosition = new Vector2(sideCenter + 2f * focus, lift);
            rotation = checking ? Mathf.Repeat(rotation - 175f * dt, 360f) : 0f;
            snowflake.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rotation);
        }

        void Center()
        {
            // The game's main page can be a zero-sized rect at the lower left of the HUD.
            // Use the HUD midpoint in Menu Holder coordinates and let the page carry its own transitions.
            Vector3 center = holder.InverseTransformPoint(canvas.TransformPoint(canvas.rect.center));
            hitArea.localPosition = new Vector3(center.x, center.y, 0f);
            if (languages) languages.transform.localPosition = hitArea.localPosition - Vector3.up * (hitArea.sizeDelta.y / 2 + 20);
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
