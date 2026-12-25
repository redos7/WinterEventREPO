using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    internal enum NoticeIcon { Wait, Arrive, Leave, Gift, Coin, Mail, Photo, Find, Solved, Firework, Stage, Title, Untitled, Song, Train, Hush, Barred, Trouble }
    internal enum NoticeSound { None, Arrive, Leave, News, Trouble }

    /// Short messages at the right edge, as pieces of the loading screen: a strip of night country with a rail along it.
    internal sealed class NoticeCards : MonoBehaviour
    {
        sealed class Scene
        {
            internal RectTransform Root, Words;
            internal NoticePicture Picture;
            internal TextMeshProUGUI Title, Detail, Count;
        }

        sealed class Card
        {
            internal string Key;
            internal NoticeIcon Icon;
            internal int Times;
            internal bool Passing, Gone;
            internal NoticeSound Rang;
            internal float Born, Changed, Touched = float.MinValue, Until, Height, Wide, ShownWide;
            internal RectTransform Root, Strip, Past;
            internal Image Ground, Lights;
            internal RawImage Near;
            internal CanvasGroup Group;
            internal Scene Now, Before;
            internal TextMeshProUGUI Title => Now.Title;
            internal TextMeshProUGUI Detail => Now.Detail;
        }

        const int Most = 3;
        // Lengths inside a strip are 1/400 of the screen's height, drawn at nine tenths; Unit turns them into canvas units.
        const float Unit = 1.62f, StripWide = 340, StripHigh = 48, Pitch = 43, WidestCard = 284, Edge = 17;
        const float TitleSize = 18.4f, TitleLeast = 12.4f, Shrink = .86f, DetailSize = 12.4f, SecondLine = 11, CountGap = 5;
        const float Below = 100, Gap = 10, SingerPanel = 340, Enter = .45f, Slide = .36f, Close = .25f, Again = .35f;
        const float Volume = .14f, SoundGap = .35f;
        static readonly Color Quiet = new Color32(0xB9, 0xB9, 0xB9, 0xFF);
        static readonly string[] Pauses = { " — ", ": ", " · ", "! ", ". " };

        static NoticeCards instance;
        readonly List<Card> cards = new List<Card>();
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        readonly Dictionary<string, Texture2D> art = new Dictionary<string, Texture2D>();
        readonly Dictionary<NoticeSound, AudioClip> clips = new Dictionary<NoticeSound, AudioClip>();
        readonly Dictionary<string, Sprite> strips = new Dictionary<string, Sprite>();
        TMP_FontAsset font;
        Material ink;
        AudioSource voice;
        float nextSound, top;

        internal static void Show(NoticeIcon icon, string title, string detail = null, NoticeSound sound = NoticeSound.News,
            string key = null, float seconds = 5.5f, bool passing = false)
        {
            try
            {
                if (!instance) instance = Build();
                var card = instance.Put(icon, title, detail, key, seconds, passing);
                if (card.Rang != sound && (passing || !QuestConsole.DeskOpen) && instance.Play(sound)) card.Rang = sound;
            }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Notice: " + e.Message); }
        }
        internal static bool Showing(string key) => instance && instance.cards.Any(c => !c.Gone && c.Key == key);
        internal static void Clear()
        {
            if (instance) Destroy(instance.gameObject);
            instance = null;
        }

        static NoticeCards Build()
        {
            var go = new GameObject("Notice cards", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler)) { layer = 5 };
            DontDestroyOnLoad(go);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 45;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 1;
            return go.AddComponent<NoticeCards>();
        }

        void Awake()
        {
            var sample = LoadingUI.instance ? LoadingUI.instance.levelNameText : null;
            if (!sample) sample = Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().FirstOrDefault(t => t && t.font);
            if (!sample) return;
            font = DjHud.Alphabet(sample.font);
            ink = sample.fontSharedMaterial;
        }

        void OnDestroy()
        {
            foreach (var o in owned) if (o) Destroy(o);
        }

        Card Put(NoticeIcon icon, string title, string detail, string key, float seconds, bool passing)
        {
            float now = Time.unscaledTime;
            bool counted = key == null;
            key ??= title + "\n" + detail;
            var card = cards.Find(c => !c.Gone && c.Key == key);
            bool fresh = card == null;
            if (fresh)
            {
                var live = cards.Where(c => !c.Gone).ToList();
                if (live.Count >= Most)
                {
                    var oldest = live.Find(c => c.Passing) ?? live[0];
                    oldest.Gone = true;
                    oldest.Until = Mathf.Min(oldest.Until, now + Slide);
                }
                if (cards.Count == 0) top = Top();
                cards.Add(card = Make(now));
            }
            card.Times = counted ? card.Times + 1 : 1;
            if (card.Times > 1) card.Rang = NoticeSound.None;
            if (!fresh && now - card.Changed > Again) card.Touched = now;
            if (fresh || card.Icon != icon) Stage(card, icon, now);
            card.Key = key;
            card.Passing = passing;
            card.Changed = now;
            card.Until = now + seconds;
            if (icon == NoticeIcon.Leave) card.Now.Picture.Departs = card.Until - Slide - NoticePicture.Departure;
            Write(card, title, detail);
            if (fresh) card.ShownWide = card.Wide;
            return card;
        }

        Card Make(float now)
        {
            var root = Node("Notice", transform);
            root.anchorMin = root.anchorMax = Vector2.one;
            root.pivot = new Vector2(0, 1);
            var card = new Card { Root = root, Born = now, Group = root.gameObject.AddComponent<CanvasGroup>() };
            card.Group.blocksRaycasts = card.Group.interactable = false;
            card.Group.alpha = 0;
            card.Strip = Node("Strip", root);
            card.Strip.localScale = Vector3.one * Unit;

            card.Ground = Layer("Ground", card.Strip);
            card.Lights = Layer("Lights", card.Strip);
            card.Near = Node("Near", card.Strip).gameObject.AddComponent<RawImage>();
            card.Near.raycastTarget = false;
            return card;
        }

        static Image Layer(string name, Transform parent)
        {
            var layer = Node(name, parent).gameObject.AddComponent<Image>();
            layer.type = Image.Type.Sliced;
            layer.raycastTarget = false;
            return layer;
        }

        // Cut between the horizon and the rail, so a second line of text only makes the ground taller.
        Sprite Strip(string name)
        {
            if (strips.TryGetValue(name, out var strip)) return strip;
            var texture = Art(name);
            float scale = texture.width / StripWide;
            owned.Add(strips[name] = strip = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.zero, 100 * scale, 0,
                SpriteMeshType.FullRect, new Vector4(0, 10 * scale, 0, 24 * scale)));
            return strip;
        }

        void Lay(Card card, string land)
        {
            card.Ground.sprite = Strip("Ground" + land);
            card.Lights.sprite = Strip("Lights" + land);
            var near = Art("Near" + land);
            card.Near.texture = near;
            card.Near.rectTransform.sizeDelta = new Vector2(StripHigh * near.width / near.height, StripHigh);
        }

        void Stage(Card card, NoticeIcon icon, float now)
        {
            Lay(card, NoticePicture.Land(icon));
            if (card.Now == null) card.Lights.color = NoticePicture.Tint(icon);
            if (card.Past) Destroy(card.Past.gameObject);
            card.Past = null;
            var before = card.Now;
            var scene = new Scene { Root = Node("Scene", card.Strip) };
            scene.Picture = new NoticePicture(icon, scene.Root, Art, now);
            scene.Words = Node("Words", scene.Root);
            scene.Words.gameObject.AddComponent<RectMask2D>();
            scene.Title = Label("Title", scene.Words, TitleSize, Color.white, FontStyles.Bold, 3);
            scene.Count = Label("Count", scene.Words, TitleSize, Color.white, FontStyles.Bold, 3);
            scene.Detail = Label("Detail", scene.Words, DetailSize, Quiet, FontStyles.Normal, 2.5f);
            scene.Detail.lineSpacing = -56;
            card.Icon = icon;
            card.Now = scene;
            card.Before = null;
            if (before == null) return;
            if (!scene.Picture.Rolls)
            {
                Destroy(before.Root.gameObject);
                return;
            }
            // What stood here stays until the train has passed in front of it.
            card.Before = before;
            card.Past = Node("Past", card.Strip);
            card.Past.gameObject.AddComponent<RectMask2D>();
            before.Root.SetParent(card.Past, false);
            scene.Root.SetAsLastSibling();
        }

        void Write(Card card, string title, string detail)
        {
            var scene = card.Now;
            title = Line(title);
            detail = Line(detail);
            float at = scene.Picture.TextAt, room = WidestCard - at - Edge, count = 0;
            scene.Count.text = card.Times > 1 ? "×" + card.Times : "";
            if (card.Times > 1) count = Measure(scene.Count, scene.Count.text) + CountGap;
            scene.Title.fontSize = TitleSize;
            float head = Measure(scene.Title, title);
            if (detail.Length == 0 && head * Shrink > room - count)
            {
                (title, detail) = Split(title, text => Measure(scene.Title, text) * Shrink <= room - count);
                head = Measure(scene.Title, title);
            }
            if (head > room - count)
            {
                scene.Title.fontSize = Mathf.Max(TitleLeast, TitleSize * (room - count - 1) / head);
                head = Mathf.Min(room - count, Measure(scene.Title, title));
            }
            scene.Title.text = title;
            scene.Detail.text = detail;
            float body = detail.Length > 0 ? Measure(scene.Detail, detail) : 0, grown = body > room ? SecondLine : 0;
            body = Mathf.Min(body, room);
            scene.Detail.gameObject.SetActive(detail.Length > 0);

            float middle = NoticePicture.Rail + (detail.Length > 0 ? 20.8f + grown : 14.5f);
            Box(scene.Title, at, middle, head, 40);
            Box(scene.Count, at + head + CountGap, middle, count, 40);
            Box(scene.Detail, at, NoticePicture.Rail + 7.7f + grown / 2, body, 26 + grown);

            card.Wide = Mathf.Max(card.Before == null ? card.Wide : 0, at + Mathf.Max(head + count, body) + Edge);
            card.Height = (Pitch + grown) * Unit;
            card.Root.sizeDelta = new Vector2(StripWide * Unit, card.Height);
            card.Ground.rectTransform.sizeDelta = card.Lights.rectTransform.sizeDelta = new Vector2(StripWide, StripHigh + grown);
        }

        static string Line(string text) => (text ?? "").Replace('\n', ' ').Trim();
        // A little more than it measures: a box of the exact width would already cut the last letter.
        static float Measure(TextMeshProUGUI label, string text) => label.GetPreferredValues(text, 9999, 0).x + 1.5f;
        static void Box(TextMeshProUGUI label, float x, float middle, float width, float height)
        {
            label.rectTransform.sizeDelta = new Vector2(width, height);
            label.rectTransform.anchoredPosition = new Vector2(x, middle);
        }

        // A long sentence becomes a title and a second line: at a pause if it has one, or else between two words,
        // near its middle and not right after a short one.
        static (string, string) Split(string text, Func<string, bool> fits)
        {
            var cuts = new List<(string Head, string Tail, float Cost)>();
            foreach (string pause in Pauses)
                for (int at = text.IndexOf(pause, StringComparison.Ordinal); at > 0; at = text.IndexOf(pause, at + 1, StringComparison.Ordinal))
                    Add(at + (pause[0] == '!' || pause[0] == '.' ? 1 : 0), at + pause.Length, 0);
            if (cuts.Count == 0)
                for (int at = text.IndexOf(' '); at > 0; at = text.IndexOf(' ', at + 1))
                    Add(at, at + 1, at - text.LastIndexOf(' ', at - 1) <= 5 ? 16 : 0);
            return cuts.Count == 0 ? (text, "") : cuts.OrderBy(c => c.Cost).Select(c => (c.Head, c.Tail)).First();

            void Add(int end, int next, float cost)
            {
                string first = text.Substring(0, end);
                if (fits(first)) cuts.Add((first, text.Substring(next).Trim(), cost + Mathf.Abs(end * 2 - text.Length)));
            }
        }

        internal static RectTransform Node(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)) { layer = 5 }.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = rect.sizeDelta = Vector2.zero;
            return rect;
        }

        TextMeshProUGUI Label(string name, Transform parent, float size, Color colour, FontStyles style, float spacing)
        {
            var label = Node(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            if (font) label.font = font;
            if (ink) label.fontSharedMaterial = ink;
            label.fontSize = size;
            label.fontStyle = style;
            label.color = colour;
            label.characterSpacing = spacing;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.textWrappingMode = name == "Detail" ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.richText = label.parseCtrlCharacters = false;
            label.raycastTarget = false;
            label.rectTransform.pivot = new Vector2(0, .5f);
            return label;
        }

        Texture2D Art(string name)
        {
            if (art.TryGetValue(name, out var texture)) return texture;
            var assembly = typeof(NoticeCards).Assembly;
            using var stream = assembly.GetManifestResourceStream("NoticeArt." + name + ".png")
                ?? assembly.GetManifestResourceStream("LoadingArt." + name + ".png") ?? throw new FileNotFoundException(name);
            using var reader = new BinaryReader(stream);
            texture = new Texture2D(2, 2, TextureFormat.RGBA32, true)
            {
                name = "Notice " + name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, mipMapBias = -.35f
            };
            owned.Add(texture);
            if (!ImageConversion.LoadImage(texture, reader.ReadBytes((int)stream.Length), true)) throw new InvalidDataException(name);
            return art[name] = texture;
        }

        void Update()
        {
            if (cards.Count == 0) return;
            float now = Time.unscaledTime, glide = 1 - Mathf.Exp(-14 * Time.unscaledDeltaTime);
            float y = top = Mathf.Lerp(top, Top(), glide);
            bool desk = QuestConsole.DeskOpen;
            for (int i = cards.Count - 1; i >= 0; i--)
            {
                var card = cards[i];
                float left = card.Until - now, age = now - card.Born;
                if (left <= 0)
                {
                    Destroy(card.Root.gameObject);
                    cards.RemoveAt(i);
                    continue;
                }
                bool hidden = desk && !card.Passing;
                card.Group.alpha = hidden ? 0 : 1;
                card.ShownWide = Mathf.Lerp(card.ShownWide, card.Wide, glide);
                float wide = card.ShownWide, off = 1 - Settle(age / Enter) + (left < Slide ? Mathf.Pow(1 - left / Slide, 2.4f) : 0);
                card.Root.anchoredPosition = new Vector2(-wide * Unit + off * (wide * Unit + 8), -y);
                card.Lights.color = Color.Lerp(card.Lights.color, NoticePicture.Tint(card.Icon), glide * .4f);
                Pose(card, now);
                if (!hidden) y += card.Height * Settle(age / .4f) * NoticePicture.Ease(left / Close);
            }
        }
        static float Settle(float t) => 1 - Mathf.Pow(1 - Mathf.Clamp01(t), 4);

        static void Pose(Card card, float now)
        {
            var scene = card.Now;
            float from = scene.Picture.Pose(now, card.ShownWide, now - card.Touched), high = card.Ground.rectTransform.sizeDelta.y;
            scene.Words.anchoredPosition = new Vector2(from, 0);
            scene.Words.sizeDelta = new Vector2(StripWide, high);
            float at = scene.Picture.TextAt - from;
            Shift(scene.Title, at);
            Shift(scene.Detail, at);
            Shift(scene.Count, at + scene.Title.rectTransform.sizeDelta.x + CountGap);
            if (card.Before == null) return;
            float front = scene.Picture.Front;
            card.Past.sizeDelta = new Vector2(Mathf.Max(0, front), high);
            card.Before.Picture.Pose(now, card.ShownWide, float.MaxValue);
            if (front > card.Before.Picture.TextAt / 2) return;
            Destroy(card.Past.gameObject);
            card.Past = null;
            card.Before = null;
        }
        static void Shift(TextMeshProUGUI label, float x) => label.rectTransform.anchoredPosition = new Vector2(x, label.rectTransform.anchoredPosition.y);

        static float Top()
        {
            float below = Below, bag = FestiveShop.BagBottom;
            if (bag > 0) below = Mathf.Max(below, bag + Gap);
            return Karaoke.OnStageMe ? Mathf.Max(below, SingerPanel) : below;
        }

        bool Play(NoticeSound sound)
        {
            if (sound == NoticeSound.None || Time.unscaledTime < nextSound || Karaoke.Phase == "singing" || QuestRooms.ByEar) return false;
            nextSound = Time.unscaledTime + SoundGap;
            if (!voice)
            {
                voice = gameObject.AddMapSound();
                voice.spatialBlend = 0;
                voice.ignoreListenerPause = true;
                voice.volume = Volume;
            }
            if (!clips.TryGetValue(sound, out var clip))
                clips[sound] = clip = EventFoley.Effect("notice-" + sound.ToString().ToLowerInvariant(), owned);
            voice.clip = clip;
            voice.Play();
            return true;
        }
    }
}
