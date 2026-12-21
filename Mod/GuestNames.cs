using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    // Project after the guest rigs and camera have moved. Only the player's HUD
    // sees these labels, so the projector and the booth's clean print stay clean.
    [DefaultExecutionOrder(16200)]
    internal sealed class GuestNames : MonoBehaviour
    {
        const float Height = 26, Gap = 3, IconSpace = 20;
        sealed class Plate
        {
            internal RectTransform box;
            internal TextMeshProUGUI text;
            internal Image icon;
            internal int actor;
            internal string name, role;
            internal Rect bounds;
        }

        static readonly HarmonyLib.AccessTools.FieldRef<MenuManager, MenuPage> Menu =
            HarmonyLib.AccessTools.FieldRefAccess<MenuManager, MenuPage>("currentMenuPage");
        readonly List<Plate> plates = new();
        readonly Dictionary<string, Sprite> icons = new();
        TextMeshProUGUI playerName;
        RectTransform screen;
        int used;

        // The same crown, notes and camera as the earlier badges, on a 16-unit grid.
        static bool Symbol(string role, float x, float y)
        {
            if (x < 0 || x > 16 || y < 0 || y > 16) return false;
            static bool Oval(float x, float y) => x*x + y*y <= 1;
            switch (role)
            {
                case "host":
                    float d = Mathf.Abs(x - 8);
                    return y >= 12.5f && y <= 14.5f && d <= 6 ||
                           y <= 11 && d <= 8 - .22f * (y - 4) && y >= Mathf.Min(1 + 1.45f*d, 12 - d);
                case "dj":
                    return Oval((x-3)/3, (y-13)/2.3f) || Oval((x-12)/3, (y-11)/2.3f) ||
                           x >= 4 && x <= 15 && y >= 4 - .22f*x &&
                           (y <= 7 - .22f*x || x <= 6 && y <= 13 || x >= 13 && y <= 11);
                case "operator":
                    float dx = Mathf.Max(0, Mathf.Abs(x-5.5f)-3.5f);
                    float dy = Mathf.Max(0, Mathf.Abs(y-8)-3);
                    return dx*dx + dy*dy <= 4 || x >= 12 && Mathf.Abs(y-8) <= x - 10.5f;
                default:
                    return false;
            }
        }

        Sprite RoleIcon(string role)
        {
            if (role is not ("host" or "dj" or "operator")) return null;
            if (icons.TryGetValue(role, out var sprite)) return sprite;

            // Tint the white shape with the nickname color. Keep the lower shadow black.
            const int scale = 4, width = 18 * scale, height = 20 * scale;
            var pixels = new Color32[width * height];
            for (int i = 0; i < pixels.Length; i++)
            {
                float x = (i % width + .5f) / scale - 1;
                float y = (height - i / width - .5f) / scale - 1;
                pixels[i] = Symbol(role, x, y) ? Color.white :
                    Symbol(role, x, y - 1.75f) ? Color.black : Color.clear;
            }
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true)
                { name = "Nickname " + role, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, mipMapBias = -.5f };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            sprite = Sprite.Create(texture, new Rect(0, 0, width, height), Vector2.one * .5f, 100 * scale, 0, SpriteMeshType.FullRect);
            icons.Add(role, sprite);
            return sprite;
        }

        void OnDestroy()
        {
            foreach (var sprite in icons.Values)
            {
                Destroy(sprite.texture);
                Destroy(sprite);
            }
        }

        // Borrow only the native lettering. The game's player-name component
        // also manages voice timers and follows a stock PlayerAvatar.
        static TextMeshProUGUI NameTemplate()
        {
            foreach (var label in Resources.FindObjectsOfTypeAll<WorldSpaceUIPlayerName>())
                if (label.TryGetComponent<TextMeshProUGUI>(out var text) && text.font) return text;
            return ItemInfoUI.instance ? ItemInfoUI.instance.GetComponent<TextMeshProUGUI>() : null;
        }

        Plate CreatePlate()
        {
            if (!screen)
            {
                var hud = new GameObject("Guest names", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                hud.layer = 5;
                hud.transform.SetParent(transform, false);
                screen = (RectTransform)hud.transform;
                var canvas = hud.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                // The game presents its whole frame on its own overlay canvas at order 1
                // (UI/Canvas, Render Texture Main), so the labels sort above that. The game's
                // menus are drawn inside that frame, so LateUpdate hides labels while one is open.
                canvas.sortingOrder = 2;
                var scaler = hud.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1280, 720);
                scaler.matchWidthOrHeight = 1;
                playerName = NameTemplate();
            }
            var box = DeskKit.Node("Nickname", screen, 0, 0, 0, Height);
            box.anchorMin = box.anchorMax = box.pivot = Vector2.zero;
            var text = DeskKit.Node("Name", box, 0, 0, 0, 0).gameObject.AddComponent<TextMeshProUGUI>();
            var rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.right;
            rect.pivot = Vector2.one * .5f;
            rect.sizeDelta = new Vector2(0, 40);
            // Keep the baseline just above the hat, with room for descenders.
            rect.anchoredPosition = Vector2.up * 4;
            if (playerName)
            {
                text.font = playerName.font;
                text.fontSharedMaterial = playerName.fontSharedMaterial;
                text.fontSize = playerName.fontSize;
                text.fontStyle = playerName.fontStyle;
                text.characterSpacing = playerName.characterSpacing;
            }
            else
            {
                var fallback = FestiveLettering.Face(Treatment.Enamel);
                if (fallback) text.font = fallback;
                text.fontSize = 21;
                text.fontStyle = FontStyles.UpperCase;
            }
            text.alignment = TextAlignmentOptions.Baseline;
            text.richText = text.parseCtrlCharacters = text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            return new Plate { box = box, text = text };
        }

        void LateUpdate()
        {
            used = 0;
            var camera = Camera.main;
            // Labels sit above the game's frame, so keep them off an open menu.
            if (MenuManager.instance && Menu(MenuManager.instance)) camera = null;
            if (camera && NativeCabaretClient.Active)
            {
                if (NativeCabaretClient.Viewing && !PartyGame.Blind)
                {
                    int me = CabaretNetwork.Actor;
                    int? wing = (int?)NativeCabaretClient.PlayerRow(me)?["wing"];
                    bool inside = NativeCabaretClient.InLibrary;
                    foreach (var pair in NativeCabaretClient.Guests)
                    {
                        var guest = pair.Value;
                        if (pair.Key == me || !guest || !guest.Valid || !guest.isActiveAndEnabled) continue;
                        var row = NativeCabaretClient.PlayerRow(pair.Key);
                        if (row == null || (bool?)row["removed"] == true || (bool?)row["role"]?["hidden"] == true ||
                            (int?)row["wing"] != wing || ((bool?)row["doorway"] == true) != inside ||
                            PartyGame.Concealed(pair.Key)) continue;
                        Show(camera, pair.Key, (string)row["name"], PlayerList.Role(row), guest.Head, guest.HeadPivot, guest);
                    }
                }
            }
            else if (camera && CabaretNetwork.Online && CabaretNetwork.Room != null)
            {
                foreach (var player in CabaretNetwork.Room.Players.Values)
                {
                    if (player.IsLocal || player.IsInactive) continue;
                    var avatar = SemiFunc.PlayerAvatarGetFromPhotonPlayer(player);
                    var rig = avatar ? avatar.playerAvatarVisuals : null;
                    if (!rig || !rig.isActiveAndEnabled) continue;
                    var eyes = rig.playerEyes;
                    var head = eyes && eyes.eyeLeft && eyes.eyeRight ? (eyes.eyeLeft.position + eyes.eyeRight.position) * .5f
                        : rig.transform.TransformPoint(Vector3.up);
                    Show(camera, player.ActorNumber, player.NickName, player.IsMasterClient ? "host" : "guest", head,
                        rig.headUpTransform ? rig.headUpTransform.position : head);
                }
            }
            for (int i = used; i < plates.Count; i++) DeskKit.Show(plates[i].box, false);
        }

        static float Top(Camera camera, Vector3 head, NativeGuestView guest)
        {
            var up = camera.transform.up;
            if (!guest) return camera.WorldToViewportPoint(head + up * .6f).y;
            float scale = guest.VisualScale;
            float top = camera.WorldToViewportPoint(head + up * (.28f * scale)).y;
            // Measure along the camera's up axis, including in the moon library.
            var axis = new Vector3(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z));
            foreach (var part in guest.Headwear)
            {
                if (!part || !part.enabled || !part.gameObject.activeInHierarchy) continue;
                var bounds = part.bounds;
                float height = Vector3.Dot(axis, bounds.extents) + .025f * scale;
                var point = camera.WorldToViewportPoint(bounds.center + up * height);
                if (point.z > camera.nearClipPlane) top = Mathf.Max(top, point.y);
            }
            return top;
        }

        void Show(Camera camera, int actor, string name, string role, Vector3 head, Vector3 pivot, NativeGuestView guest = null)
        {
            var eye = camera.WorldToViewportPoint(head);
            if (eye.z <= camera.nearClipPlane || eye.z > camera.farClipPlane ||
                eye.x < 0 || eye.x > 1 || eye.y < 0 || eye.y > 1) return;
            // Venue walls block a label, but other guests and hand-held props do not.
            if (Physics.Linecast(camera.transform.position, head, 1 << gameObject.layer, QueryTriggerInteraction.Ignore)) return;

            if (used == plates.Count) plates.Add(CreatePlate());
            var plate = plates[used];
            DeskKit.Show(plate.box, true);
            if (plate.actor != actor || plate.name != name || plate.role != role)
            {
                plate.actor = actor;
                plate.name = name;
                plate.role = role;
                var colour = PlayerList.RoleColour(role);
                var icon = RoleIcon(role);
                if (icon)
                {
                    if (!plate.icon) plate.icon = DeskKit.Box("Role", plate.box, 3, 5, 18, 20, colour);
                    plate.icon.sprite = icon;
                    plate.icon.color = colour;
                }
                DeskKit.Show(plate.icon, icon);
                // Reclaim the whole icon column when a pooled label returns to a guest.
                float inset = icon ? IconSpace : 0;
                plate.text.rectTransform.offsetMin = new Vector2(inset, plate.text.rectTransform.offsetMin.y);
                plate.text.color = colour;
                plate.text.text = PlayerList.DisplayName(actor, name);
                float width = Mathf.Clamp(Mathf.Ceil(plate.text.preferredWidth) + 8, 22, 260);
                plate.box.sizeDelta = new Vector2(width + inset, Height);
            }
            float top = Top(camera, head, guest);
            // Use the centre of the head for alignment, even when the eyes turn sideways.
            var centre = camera.WorldToViewportPoint(pivot);
            float anchorX = centre.z > camera.nearClipPlane ? Mathf.Clamp01(centre.x) : eye.x;
            var size = screen.rect.size;
            float w = plate.box.sizeDelta.x;
            float x = Mathf.Clamp(anchorX * size.x - w * .5f, Gap, size.x - w - Gap);
            float y = Mathf.Min(top * size.y + Gap, size.y - Height - Gap);
            var bounds = new Rect(x, y, w, Height);
            // Stack only guests whose labels would cover one another.
            bool below = false;
            for (int i = 0; i < used; i++)
            {
                var other = plates[i].bounds;
                if (!bounds.Overlaps(other)) continue;
                bounds.y = below ? other.yMin - Height - Gap : other.yMax + Gap;
                if (bounds.yMax > size.y) { below = true; bounds.y = y; }
                if (bounds.y < 0) { bounds.y = y; break; }
                i = -1;
            }
            // Keep the anchor relative to the viewport even on a canvas resize.
            var anchor = new Vector2(anchorX, top);
            plate.box.anchorMin = plate.box.anchorMax = anchor;
            plate.box.anchoredPosition = bounds.position - Vector2.Scale(anchor, size);
            plate.bounds = bounds;
            used++;
        }
    }
}
