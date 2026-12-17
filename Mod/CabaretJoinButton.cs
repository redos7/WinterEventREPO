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
        CanvasGroup fade;
        TextMeshProUGUI title;
        RawImage plate, snowflake, chevron;
        Sound chime;
        bool checking, revealed;
        float rotation, focus, sideCenter;

        internal static CabaretJoinButton Create(MenuPageMain menu)
        {
            var template = menu.tutorialButton;
            var staging = new GameObject("Event button setup");
            staging.SetActive(false);
            var copy = Instantiate(template.gameObject, staging.transform, false);
            copy.SetActive(false);
            copy.name = Title;
            foreach (var localizer in copy.GetComponentsInChildren<LocalizationChangedEvent>(true))
                DestroyImmediate(localizer);
            copy.transform.SetParent(menu.transform, false);
            copy.transform.SetAsLastSibling();

            var view = copy.AddComponent<CabaretJoinButton>();
            view.Build(menu, template.GetComponentInParent<Canvas>().rootCanvas);
            view.LinkLeftColumn(template.transform.parent);
            Destroy(staging);
            return view;
        }

        internal void Bind(UnityAction action)
        {
            Control.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
            Control.onClick.AddListener(action);
            gameObject.SetActive(true);
            nativeButton.colorNormal = IdleText;
        }

        void Build(MenuPageMain menu, Canvas rootCanvas)
        {
            page = menu.GetComponent<MenuPage>();
            holder = (RectTransform)menu.transform.parent;
            canvas = (RectTransform)rootCanvas.transform;
            hitArea = (RectTransform)transform;

            nativeButton = GetComponent<MenuButton>();
            nativeButton.buttonTextString = Title;
            nativeButton.rectTransformSelection = hitArea;
            nativeButton.resizeButton = false;
            nativeButton.customHoverArea = true;
            nativeButton.doButtonEffect = true;
            nativeButton.doHoverEffect = true;
            nativeButton.holdLogic = false;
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

            float width = Mathf.Max(title.GetPreferredValues(Title).x, title.GetPreferredValues(CheckingTitle).x);
            var size = new Vector2(Mathf.Ceil(width) + SideWidth * 2f + 10f, title.fontSize * 1.64f);
            sideCenter = (size.x - SideWidth) * .5f;
            SetRect(hitArea, size, Vector2.zero);
            Center();

            var content = Child("Join content", hitArea, size, Vector2.zero);
            fade = content.gameObject.AddComponent<CanvasGroup>();
            fade.alpha = 0f;
            fade.blocksRaycasts = false;
            plate = CreateGraphic("Plate", content, size, Vector2.zero, Color.white);
            title.rectTransform.SetParent(content, false);
            SetRect(title.rectTransform, new Vector2(width + 2f, size.y), Vector2.zero);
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
            foreach (var texture in textures)
                Destroy(texture);
            if (chime != null)
                Destroy(chime.Sounds[0], chime.Sounds[0].length);
        }
    }
}
