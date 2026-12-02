using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    internal enum LoadingSprite
    {
        Foreground, Midground, Background, Engine, Wagon, Wheel, CarryingWheel, SideRod,
        Steam, Track, DepotDoor, DepotInterior
    }

    internal sealed class CabaretLoadingArt : MonoBehaviour
    {
        static readonly string[] SpriteNames = Enum.GetNames(typeof(LoadingSprite));
        static readonly string[] VehicleBranches =
            { "TRUCK RIG", "___________________ hole back", "___________________ hole front", "[DEBRIS]" };
        // The final station position in the native 720 by 400 loading canvas.
        static readonly Vector2 StationCenter = new Vector2(56.777f, 70.38f);
        readonly Texture2D[] textures = new Texture2D[SpriteNames.Length];
        readonly Sprite[] sprites = new Sprite[SpriteNames.Length];
        readonly CanvasGroup[] masks = new CanvasGroup[VehicleBranches.Length + 3];
        readonly float[] originalAlpha = new float[VehicleBranches.Length + 3];
        readonly bool[] ownsMask = new bool[VehicleBranches.Length + 3];
        readonly Sprite[] nativeSprites = new Sprite[3];
        readonly Color[] nativeColors = new Color[3];
        Image[] scenery;
        CabaretLobbyCaption caption;
        RectTransform station;
        CabaretArrivalTrain train;
        bool showing, whistled;

        internal Sprite this[LoadingSprite sprite] => sprites[(int)sprite];

        internal static CabaretLoadingArt Select(LoadingUI screen, bool eventMap)
        {
            var art = screen.GetComponent<CabaretLoadingArt>();
            if (!art)
            {
                if (!eventMap) return null;
                art = screen.gameObject.AddComponent<CabaretLoadingArt>();
                try
                {
                    art.Initialize(screen);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[Starlight Cabaret] Using the original loading animation. " + ex.Message);
                    art.Release();
                }
            }
            if (!art.train) return null;
            art.SetVisible(eventMap);
            return eventMap ? art : null;
        }

        void Initialize(LoadingUI screen)
        {
            caption = new CabaretLobbyCaption(screen.levelNumberText, screen.levelNameText);
            scenery = new[] { screen.loadingGraphic01, screen.loadingGraphic02, screen.loadingGraphic03 };
            foreach (var image in scenery)
                if (!image) throw new InvalidOperationException("Loading scenery missing");
            var front = scenery[0].transform.parent.parent;
            for (int i = 0; i < VehicleBranches.Length; i++)
            {
                var branch = front.Find(VehicleBranches[i]);
                if (!branch) throw new InvalidOperationException("Loading rig missing " + VehicleBranches[i]);
                MaskNativeGraphic(i, branch.gameObject);
            }
            for (int i = 0; i < scenery.Length; i++)
                MaskNativeGraphic(VehicleBranches.Length + i, scenery[i].gameObject);
            for (int i = 0; i < SpriteNames.Length; i++) LoadSprite(i);
            var foreground = BuildStation(screen);
            train = CabaretArrivalTrain.Attach(screen, this, foreground);
            if (!train) throw new InvalidOperationException("Train could not be attached");
        }

        void MaskNativeGraphic(int index, GameObject target)
        {
            masks[index] = target.GetComponent<CanvasGroup>();
            if (masks[index]) return;
            masks[index] = target.AddComponent<CanvasGroup>();
            ownsMask[index] = true;
        }

        Image BuildStation(LoadingUI screen)
        {
            // The arriving train passes scenery fixed to the canvas, beneath the title
            // and screen fade. This same view is visible in the preceding idle state.
            station = (RectTransform)new GameObject("Cabaret Station", typeof(RectTransform)).transform;
            station.gameObject.SetActive(false);
            station.gameObject.layer = screen.gameObject.layer;
            station.SetParent(screen.transform, false);
            station.SetSiblingIndex(screen.fadeBehindImage.transform.GetSiblingIndex() + 1);
            station.anchorMin = station.anchorMax = station.pivot = new Vector2(.5f, .5f);
            station.sizeDelta = Vector2.zero;
            station.anchoredPosition = StationCenter;
            Image foreground = null;
            for (int i = scenery.Length - 1; i >= 0; i--)
            {
                var art = new GameObject(SpriteNames[i], typeof(RectTransform), typeof(Image));
                art.layer = station.gameObject.layer;
                var rect = (RectTransform)art.transform;
                rect.SetParent(station, false);
                rect.anchorMin = rect.anchorMax = rect.pivot = station.pivot;
                rect.sizeDelta = scenery[i].rectTransform.rect.size;
                rect.localScale = scenery[i].rectTransform.localScale;
                rect.anchoredPosition = Vector2.zero;
                var image = art.GetComponent<Image>();
                image.sprite = sprites[i];
                image.material = scenery[i].material;
                image.preserveAspect = scenery[i].preserveAspect;
                image.raycastTarget = false;
                if (i == 0) foreground = image;
            }
            station.gameObject.SetActive(true);
            return foreground;
        }

        void LoadSprite(int index)
        {
            string file = "LoadingArt." + SpriteNames[index] + ".png";
            using var stream = typeof(CabaretLoadingArt).Assembly.GetManifestResourceStream(file)
                ?? throw new FileNotFoundException(file);
            using var reader = new BinaryReader(stream);
            var texture = textures[index] = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                name = "Starlight Cabaret " + SpriteNames[index],
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            if (!ImageConversion.LoadImage(texture, reader.ReadBytes(checked((int)stream.Length)), true))
                throw new InvalidDataException(file);
            var bounds = new Rect(0, 0, texture.width, texture.height);
            sprites[index] = Sprite.Create(texture, bounds, new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
            sprites[index].name = texture.name;
        }

        internal void ApplyScenery()
        {
            caption.Show();
            for (int i = 0; i < scenery.Length; i++)
            {
                var image = scenery[i];
                if (image.sprite == sprites[i]) continue;
                nativeSprites[i] = image.sprite;
                nativeColors[i] = image.color;
                // LoadingUI sets an empty native layer's tint to clear.
                if (!image.sprite) image.color = Color.white;
                image.sprite = sprites[i];
            }
        }

        void SetVisible(bool visible)
        {
            if (visible == showing) return;
            showing = visible;
            // The Animator can keep moving and activating rig children beneath these masks.
            for (int i = 0; i < masks.Length; i++)
            {
                if (!masks[i]) continue;
                if (visible) originalAlpha[i] = masks[i].alpha;
                masks[i].alpha = visible ? 0f : originalAlpha[i];
            }
            if (station) station.gameObject.SetActive(visible);
            if (visible)
            {
                Canvas.preWillRenderCanvases += caption.Refresh;
                return;
            }
            Canvas.preWillRenderCanvases -= caption.Refresh;
            caption.Restore();
            whistled = false;
            for (int i = 0; i < scenery.Length; i++)
            {
                var image = scenery[i];
                if (!image || image.sprite != sprites[i]) continue;
                image.sprite = nativeSprites[i];
                if (!nativeSprites[i]) image.color = nativeColors[i];
            }
        }

        internal void Whistle()
        {
            if (whistled) return;
            whistled = true;
            train.PlayWhistle();
        }

        void OnDisable() => SetVisible(false);
        void OnDestroy() => Release();

        void Release()
        {
            SetVisible(false);
            train = null;
            if (station)
            {
                station.gameObject.SetActive(false);
                Destroy(station.gameObject);
            }
            for (int i = 0; i < masks.Length; i++)
                if (ownsMask[i] && masks[i]) Destroy(masks[i]);
            foreach (var sprite in sprites) if (sprite) Destroy(sprite);
            foreach (var texture in textures) if (texture) Destroy(texture);
        }
    }
}
