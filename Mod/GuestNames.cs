using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    // Project after the guest rigs and camera have moved. The labels live inside the
    // game's own world-space HUD (WorldSpaceUIParent, where WorldSpaceUIPlayerName
    // lives), which the UI camera draws into the low-resolution frame texture. So they
    // get the same pixel softness as the world, sit beneath the mod's overlay panels,
    // fade with the game's HUD, and the projector and booth's clean print never see them.
    [DefaultExecutionOrder(16200)]
    internal sealed class GuestNames : MonoBehaviour
    {
        const float Height = 26, Gap = 3, IconSpace = 20;
        // The host's title under the name, in one block with it (PlayerTitles.cs).
        const float TitleHeight = 14, TitleSize = .64f;
        // Every name keeps its place right above its own costume, whoever stands beside it. Where two cross, the nearer guest's
        // lies on top and the farther one fades, down to this much of itself.
        const float Covered = .42f;
        // Two guests about as far away as each other do not swap over at every step.
        const float SwapMetres = .3f;
        // A name is as large as the guest it belongs to: from three metres on it shrinks with the distance as the costume does.
        // Nearer than that it stays as it is, and far off, where it could not be read any more, it eases into its least size.
        internal const float Full = 3, MinScale = .5f, MaxScale = 1.15f, FadeFrom = 34, FadeTo = 48;
        internal static float ScaleAt(float depth)
        {
            float natural = MaxScale * Full / Mathf.Max(depth, Full);
            return Mathf.Sqrt(Mathf.Sqrt(Mathf.Pow(natural, 4) + Mathf.Pow(MinScale, 4) * (1 - Mathf.Pow(natural / MaxScale, 4))));
        }
        // Half a hat, in metres.
        const float Brim = .16f;
        internal static float AlphaAt(float metres) => 1 - Mathf.Clamp01((metres - FadeFrom) / (FadeTo - FadeFrom));
        sealed class Plate
        {
            internal RectTransform box;
            internal TextMeshProUGUI text, below;
            internal Titles.Title title;
            internal float height = Height;
            internal Image icon;
            internal int actor;
            internal string name, role;
            internal Rect bounds;
            internal CanvasGroup fade;
            internal float metres, alpha, cover;
            internal int frame = -1;
        }

        static readonly HarmonyLib.AccessTools.FieldRef<MenuManager, MenuPage> Menu =
            HarmonyLib.AccessTools.FieldRefAccess<MenuManager, MenuPage>("currentMenuPage");
        readonly List<Plate> plates = new();
        // The names in view, the farthest first: the order they are drawn in, kept from frame to frame.
        readonly List<Plate> shown = new();
        readonly Dictionary<string, Sprite> icons = new();
        TextMeshProUGUI playerName;
        RectTransform screen;
        bool logged;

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
                case "jury":
                    float along = (x + y - 10) * .707f, across = Mathf.Abs(x - y) * .707f;
                    return Mathf.Abs(along) <= 2.6f && across <= 4.4f || Mathf.Abs(along) <= 3.4f && across >= 3.6f && across <= 5.6f ||
                           along >= 0 && along <= 13 && across <= 1.4f;
                case "bartender":
                    // A cocktail glass: the open cone, its stem, the foot; an olive on a pick.
                    float mid = Mathf.Abs(x - 8.5f);
                    return y >= 8 && y <= 15 && mid <= (y - 7) * .95f && !(y >= 11.5f && y <= 13.5f && mid <= (y - 9.5f) * .8f) || mid <= .8f && y >= 2 && y <= 8 || mid <= 3.8f && y >= .8f && y <= 2.2f || Oval((x-13.5f)/1.7f, (y-16.5f)/1.7f);
                default:
                    return false;
            }
        }

        Sprite RoleIcon(string role)
        {
            if (role is not ("host" or "dj" or "operator" or "jury" or "bartender")) return null;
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

        // The game's world-space HUD layer, rebuilt with each level's UI.
        RectTransform Container()
        {
            var parent = WorldSpaceUIParent.instance ? WorldSpaceUIParent.instance.transform as RectTransform : null;
            if (screen && screen.parent == parent) { Fit(); return screen; }
            if (screen) Destroy(screen.gameObject);
            screen = null;
            plates.Clear();
            shown.Clear();
            if (!parent) return null;
            var layer = new GameObject("Guest names", typeof(RectTransform));
            layer.layer = parent.gameObject.layer;
            screen = (RectTransform)layer.transform;
            screen.SetParent(parent, false);
            // Behind the game's own floating texts (value lost, TTS), like its player names.
            screen.SetAsFirstSibling();
            screen.anchorMin = screen.anchorMax = screen.pivot = Vector2.one * .5f;
            screen.anchoredPosition = Vector2.zero;
            Fit();
            playerName = NameTemplate();
            if (!logged)
            {
                logged = true;
                var canvas = parent.GetComponentInParent<Canvas>();
                var root = canvas ? canvas.rootCanvas : null;
                var eye = root ? root.worldCamera : null;
                var target = eye ? eye.targetTexture : null;
                Debug.Log($"[Starlight Cabaret] Guest names: in {parent.name} (layer {parent.gameObject.layer}) on canvas {(root ? root.name : "-")} mode {(root ? root.renderMode.ToString() : "-")} " +
                    $"camera {(eye ? eye.name : "-")} target {(target ? target.width + "x" + target.height : "screen")} size {screen.rect.size}");
            }
            return screen;
        }

        // WorldSpaceUIParent is a small box at the HUD's centre; the game places its
        // floating texts across the whole HUD canvas (SemiFunc.UIWorldToCanvasPosition).
        void Fit()
        {
            var hud = HUDCanvas.instance ? HUDCanvas.instance.transform as RectTransform : null;
            if (hud && screen.sizeDelta != hud.sizeDelta) screen.sizeDelta = hud.sizeDelta;
        }

        // The name keeps its own size and stands over the title; the icon stays beside the name.
        void LayTitle(Plate plate, Titles.Title title, float inset, float width)
        {
            plate.title = title;
            if (title != null && !plate.below)
            {
                var below = plate.below = DeskKit.Node("Title", plate.box, 0, 0, 0, 0).gameObject.AddComponent<TextMeshProUGUI>();
                below.font = plate.text.font;
                below.fontSharedMaterial = plate.text.fontSharedMaterial;
                below.fontStyle = plate.text.fontStyle;
                below.characterSpacing = plate.text.characterSpacing;
                below.fontSize = plate.text.fontSize * TitleSize;
                below.alignment = TextAlignmentOptions.Baseline;
                below.richText = below.parseCtrlCharacters = below.raycastTarget = false;
                below.textWrappingMode = TextWrappingModes.NoWrap;
                below.overflowMode = TextOverflowModes.Ellipsis;
                below.gameObject.layer = plate.box.gameObject.layer;
                var place = below.rectTransform;
                place.anchorMin = Vector2.zero;
                place.anchorMax = Vector2.right;
                place.pivot = Vector2.one * .5f;
                place.sizeDelta = new Vector2(0, 30);
                place.anchoredPosition = Vector2.up * 4;
            }
            DeskKit.Show(plate.below, title != null);
            float block = width + inset, whole = block;
            if (title != null)
            {
                plate.below.color = title.Tint;
                plate.below.text = title.Text;
                whole = Mathf.Max(block, Mathf.Min(260, Mathf.Ceil(plate.below.preferredWidth) + 8));
            }
            float side = (whole - block) * .5f, lift = title != null ? TitleHeight : 0;
            plate.height = Height + lift;
            plate.box.sizeDelta = new Vector2(whole, plate.height);
            var name = plate.text.rectTransform;
            name.sizeDelta = new Vector2(-inset - 2 * side, 40);
            name.anchoredPosition = new Vector2(inset * .5f, 4 + lift);
            if (plate.icon) DeskKit.Put(plate.icon.rectTransform, 3 + side, 5, 18, 20);
        }

        Plate CreatePlate()
        {
            var box = DeskKit.Node("Nickname", screen, 0, 0, 0, Height);
            var fade = box.gameObject.AddComponent<CanvasGroup>();
            fade.interactable = fade.blocksRaycasts = false;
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
            foreach (var part in box.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = screen.gameObject.layer;
            return new Plate { box = box, text = text, fade = fade };
        }

        void LateUpdate()
        {
            var camera = Camera.main;
            // Labels sit above the game's frame, so keep them off an open menu.
            if (MenuManager.instance && Menu(MenuManager.instance)) camera = null;
            if (!Container()) camera = null;
            if (camera && NativeCabaretClient.Active)
            {
                if (NativeCabaretClient.Viewing && !PartyGame.Blind)
                {
                    int me = CabaretNetwork.Actor;
                    int? wing = (int?)NativeCabaretClient.PlayerRow(me)?["wing"];
                    foreach (var pair in NativeCabaretClient.Guests)
                    {
                        var guest = pair.Value;
                        if (pair.Key == me || !guest || !guest.Valid || !guest.isActiveAndEnabled) continue;
                        var row = NativeCabaretClient.PlayerRow(pair.Key);
                        if (row == null || (bool?)row["removed"] == true || (bool?)row["role"]?["hidden"] == true ||
                            (int?)row["wing"] != wing || !Places.NameInView(camera.transform.position, guest.Head, (bool?)row["doorway"] == true) ||
                            PartyGame.Concealed(pair.Key) || Places.BehindGate(guest.transform.position)) continue;
                        Show(camera, pair.Key, (string)row["name"], PlayerList.Role(row), guest.Head, guest);
                    }
                    int small = Places.MiniatureLook(camera.transform, out var at);
                    if (small > 0 && NativeCabaretClient.PlayerRow(small) is JObject who)
                        Show(camera, small, (string)who["name"], PlayerList.Role(who), at, null, true);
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
                    Show(camera, player.ActorNumber, player.NickName, player.IsMasterClient ? "host" : "guest", head);
                }
            }
            foreach (var plate in plates) if (plate.frame != Time.frameCount && plate.box) DeskKit.Show(plate.box, false);
            Arrange();
        }

        void Arrange()
        {
            for (int i = shown.Count - 1; i >= 0; i--) if (shown[i].frame != Time.frameCount) shown.RemoveAt(i);
            // In order already, but for whoever has walked past somebody since the last frame.
            for (int i = 1; i < shown.Count; i++)
            {
                var plate = shown[i];
                int k = i - 1;
                for (; k >= 0 && shown[k].metres < plate.metres - SwapMetres; k--) shown[k + 1] = shown[k];
                shown[k + 1] = plate;
            }
            float ease = 1 - Mathf.Exp(-Time.unscaledDeltaTime * 8);
            for (int i = 0; i < shown.Count; i++)
            {
                var plate = shown[i];
                if (plate.box.GetSiblingIndex() != i) plate.box.SetSiblingIndex(i);
                var a = plate.bounds;
                float cover = 0;
                for (int k = i + 1; k < shown.Count; k++)
                {
                    var b = shown[k].bounds;
                    float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin), h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                    if (w > 0 && h > 0) cover = Mathf.Max(cover, w * h / Mathf.Max(1, a.width * a.height));
                }
                // Touching corners are nothing; with a third of it covered the two cannot both be read.
                cover = Mathf.InverseLerp(.05f, .33f, cover);
                plate.cover = plate.cover < 0 ? cover : Mathf.Lerp(plate.cover, cover, ease);
                plate.fade.alpha = plate.alpha * Mathf.Lerp(1, Covered, plate.cover);
            }
        }

        // A guest keeps their own plate while in view, so the order and the fade belong to them, not to a place in the list.
        Plate PlateOf(int actor)
        {
            Plate free = null;
            foreach (var plate in plates)
            {
                if (plate.actor == actor && plate.frame != Time.frameCount) return plate;
                if (free == null && plate.frame < Time.frameCount - 1) free = plate;
            }
            if (free == null) plates.Add(free = CreatePlate());
            return free;
        }

        // The point on the body's axis over the costume, and the hat's breadth over that when it is seen from above or below.
        static Vector3 Above(Camera camera, Vector3 head, NativeGuestView guest)
        {
            var up = camera.transform.up;
            if (!guest) return head + up * .6f;
            float level = Vector3.Dot(up, guest.BodyUp);
            return guest.Crown + up * (Brim * guest.VisualScale * Mathf.Sqrt(Mathf.Max(0, 1 - level * level)));
        }

        void Show(Camera camera, int actor, string name, string role, Vector3 head, NativeGuestView guest = null, bool model = false)
        {
            var eye = camera.WorldToViewportPoint(head);
            if (eye.z <= camera.nearClipPlane || eye.z > camera.farClipPlane ||
                eye.x < 0 || eye.x > 1 || eye.y < 0 || eye.y > 1) return;
            // Venue walls block a label, but other guests and hand-held props do not.
            // (The small world hangs beyond a railing, whose body is taller than it looks.)
            if (!model && Physics.Linecast(camera.transform.position, head, 1 << gameObject.layer, QueryTriggerInteraction.Ignore)) return;
            float metres = Vector3.Distance(camera.transform.position, head);
            float alpha = AlphaAt(metres);
            if (alpha <= .01f) return;

            var plate = PlateOf(actor);
            if (plate.frame != Time.frameCount - 1) plate.cover = -1;
            plate.frame = Time.frameCount;
            plate.metres = metres;
            plate.alpha = alpha;
            DeskKit.Show(plate.box, true);
            var title = Prison.Knighted(actor, Titles.Of(actor));
            if (plate.actor != actor || plate.name != name || plate.role != role || !ReferenceEquals(plate.title, title))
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
                plate.text.color = colour;
                plate.text.text = PlayerList.DisplayName(actor, name);
                float width = Mathf.Clamp(Mathf.Ceil(plate.text.preferredWidth) + 8, 22, 260);
                LayTitle(plate, title, inset, width);
            }
            var centre = camera.WorldToViewportPoint(Above(camera, head, guest));
            if (centre.z <= camera.nearClipPlane) centre = eye;
            // The HUD's units follow the frame texture, so size against a 720-line screen.
            float scale = ScaleAt(centre.z) * screen.rect.height / 720;
            plate.box.localScale = new Vector3(scale, scale, 1);
            float top = centre.y, anchorX = Mathf.Clamp01(centre.x);
            var size = screen.rect.size;
            float w = plate.box.sizeDelta.x * scale, h = plate.height * scale, gap = Gap * scale;
            float x = Mathf.Clamp(anchorX * size.x - w * .5f, gap, size.x - w - gap);
            float y = Mathf.Min(top * size.y + gap, size.y - h - gap);
            var bounds = new Rect(x, y, w, h);
            // Keep the anchor relative to the viewport even on a canvas resize.
            var anchor = new Vector2(anchorX, top);
            plate.box.anchorMin = plate.box.anchorMax = anchor;
            plate.box.anchoredPosition = bounds.position - Vector2.Scale(anchor, size);
            plate.bounds = bounds;
            if (!shown.Contains(plate)) shown.Add(plate);
        }
    }
}
