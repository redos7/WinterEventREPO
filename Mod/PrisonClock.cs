using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    // How long one still sits: the loading screen's train stopped at a red signal, the time in the window of its last car.
    // Lengths are those of the drawing (Authoring/prison/clock.py), 860 by 330, down from its upper left corner.
    // Also the notices in the hall of who was sent to prison and who is out.
    internal sealed class PrisonClock : MonoBehaviour
    {
        const float Wide = 860, High = 330, Scale = .44f, FromTop = 5, Arrives = 2.4f, Leaves = 3.4f, Home = 34;
        static readonly Color Dark = new Color32(0x17, 0x18, 0x1b, 0xff), Red = new Color32(0xff, 0x34, 0x23, 0xff), Dead = new Color32(0x3a, 0x3d, 0x45, 0xff);

        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        readonly Dictionary<string, Texture2D> art = new Dictionary<string, Texture2D>();
        readonly PrisonRules.Serials news = new PrisonRules.Serials();
        readonly List<(RectTransform turn, float across)> wheels = new List<(RectTransform, float)>();
        readonly Graphic[] steam = new Graphic[5];
        readonly RectTransform[] eyes = new RectTransform[2], pupils = new RectTransform[2];
        GameObject root;
        CanvasGroup group;
        float risen;
        RectTransform panel, train, arm, note, slip;
        Graphic lamp, glow;
        TextMeshProUGUI time, head, said, taken;
        TMP_FontAsset font;
        Material ink;
        AudioSource voice;
        Sprite round, halo;

        bool sitting, broken;
        ulong until;
        uint told;
        int ticked = -1;
        float shown, began, ended = -1, noteAt = -99, beat = -9, rolled, wasAt, blink = 2, glance = 1, look, lookTo, puffed;
        string sentHome;

        void OnDestroy() => Drop();
        void Drop()
        {
            if (root) Destroy(root);
            root = null; wheels.Clear(); art.Clear();
            foreach (var o in owned) if (o) Destroy(o);
            owned.Clear();
        }

        void Update()
        {
            if (broken) return;
            try { Follow(); }
            catch (Exception e) { broken = true; Drop(); Debug.LogWarning("[Starlight Cabaret] Prison clock: " + e); }
        }
        void Follow()
        {
            var jail = Prison.State;
            var director = GameDirector.instance;
            bool loading = director && (director.currentState == GameDirector.gameState.Load || director.currentState == GameDirector.gameState.Start);
            if (jail == null || loading) { news.Forget(); told = 0; sitting = false; rest = addAt = -1; if (root) Drop(); return; }
            Tell(jail);
            bool now = Prison.Sentence(CabaretNetwork.Actor, out ulong end, out _) && !PrisonEscape.Runs(CabaretNetwork.Actor);
            float hz = NativeCabaretClient.TickHz;
            if (now && !sitting)
            {
                if (root) Drop();
                Build();
                sitting = true; began = Time.unscaledTime; ended = -1; until = end; ticked = -1; sentHome = null;
                shown = PrisonRules.Left(end, Prison.Now, hz);
                told = Sent(jail);
                Sound(QuestReplaceKit.Slam, .5f);
                // Back from outside: what stood there when one flew out, and then what being caught has cost.
                int cost = rest >= 0 && restTold == told ? Mathf.RoundToInt(shown - rest) : 0; if (cost > 1) { addBy = cost; addAt = Time.unscaledTime + Arrives + .25f; }
            }
            else if (now)
            {
                if (addAt > 0 && Time.unscaledTime >= addAt) { addAt = -1; Adds(addBy); }
                uint tells = Sent(jail);
                int cut = PrisonRules.Cut(until, end, told, tells, hz);
                if (cut > 0) Took(cut, jail);
                int more = PrisonRules.Added(until, end, told, tells, hz); if (more > 0) Adds(more);
                told = tells; until = end;
            }
            else if (sitting)
            {
                sitting = false; ended = Time.unscaledTime; if (!PrisonEscape.Runs(CabaretNetwork.Actor)) shown = 0;
                Note(null, PrisonEscape.Runs(CabaretNetwork.Actor) ? L.T("Побег!") : sentHome == "freed" ? L.T("Вас выпустили!") : L.T("Свобода!"));
                Sound(EventFoley.Effect("whistle", owned), .4f);
            }
            // Outside it stands still: what is left of it when the minute is over.
            if (jail["escape"]?["run"] is JObject run && PrisonEscape.Runs(CabaretNetwork.Actor) && Prison.Sentence(CabaretNetwork.Actor, out ulong stands, out _)) { rest = (stands - (double)(ulong)run["until"] is var ticks && ticks > 0) ? (float)(ticks / hz) : 0; restTold = Sent(jail); }
            else if (sitting && addAt < 0) rest = -1;
            if (!sitting) addAt = -1;
            if (root) Draw(hz);
        }
        /// The serial of the news of one's own being sent here, as long as it is told.
        uint Sent(JObject jail)
        {
            uint best = told;
            if (jail["news"] is JArray rows) foreach (var r in rows) if ((string)r[1] == "in" && Mine(r) && (uint)r[0] > best) best = (uint)r[0];
            return best;
        }
        static bool Mine(JToken news) => (int)news[4] == CabaretNetwork.Actor;

        // ---- the hall's notices
        void Tell(JObject jail)
        {
            if (!(jail["news"] is JArray rows) || news.Old(rows.Count, rows.Count > 0 ? (uint)rows[rows.Count - 1][0] : 0)) return;
            foreach (uint serial in news.Fresh(rows.Select(r => (uint)r[0])))
            {
                var r = rows.First(x => (uint)x[0] == serial);
                string kind = (string)r[1], name = (string)r[2];
                if (Mine(r)) { sentHome = kind; continue; }
                if (PrisonEscape.Told(kind, name)) continue;
                if (kind == "in") NoticeCards.Show(NoticeIcon.Barred, L.F("{0} — в тюрьме", name), Prison.Own((int)r[4]) ? L.T("по собственному желанию") : L.T("срок: ") + Span((int)r[3]));
                else if (kind == "left") NoticeCards.Show(NoticeIcon.Arrive, L.F("{0} — на свободе", name), L.T("насиделся"));
                else NoticeCards.Show(NoticeIcon.Arrive, L.F("{0} — на свободе", name), kind == "freed" ? L.T("выпустили раньше срока") : L.T("срок вышел"));
            }
        }
        internal static string Span(int seconds)
            => seconds >= 60 && seconds % 60 == 0 ? L.N(seconds / 60, L.T("минута|минуты|минут")) : PrisonRules.Clock(seconds);

        // ---- time taken off
        void Took(int seconds, JObject jail)
        {
            string why = "";
            if (jail["events"] is JArray rows) foreach (var e in rows)
                why = (string)e[2] switch { "lever" => L.T("полный бункер"), "tune" => L.T("песенка на трубах"), "crack" => L.T("золотой орех"), _ => why };
            wasAt = shown; rolled = Time.unscaledTime;
            // (He who is found in the cart fills the bunker with its coal: what that takes off is not said over what being found has cost.)
            if (costs && Time.unscaledTime < noteAt + noteFor) late = ("−" + seconds + L.T(" с"), why); else Note("−" + seconds + L.T(" с"), why);
            Sound(QuestReplaceKit.Ding, .55f);
        }
        /// Caught in the act: the clock jumps up, and says by how much.
        void Adds(int seconds)
        {
            wasAt = shown; rolled = Time.unscaledTime;
            Note("+" + PrisonRules.Clock(seconds), "", true);
            Sound(QuestReplaceKit.Clang, .5f, .8f);
        }
        float noteFor = 4.5f, rest = -1, addAt = -1; int addBy; uint restTold;
        /// What it costs is nearly twice as large as what is taken off, white on red, and stands for three seconds.
        const float Large = 1.8f, Stands = 3, Fades = .4f, Pops = .15f;
        static readonly Color Cost = new Color32(0xd3, 0x1c, 0x12, 0xff);
        bool costs; (string much, string why)? late;
        void Note(string much, string text, bool cost = false)
        {
            noteAt = Time.unscaledTime; costs = cost; late = null; noteFor = cost ? Stands + Fades : 4.5f;
            slip.GetComponent<Image>().color = cost ? Cost : Color.white; taken.color = cost ? Color.white : Dark; taken.fontSize = cost ? 33 * Large : 33;
            taken.text = much ?? ""; said.text = text;
            // A label that has never been on measures nothing.
            note.gameObject.SetActive(true); slip.gameObject.SetActive(true);
            float a = much == null ? 0 : taken.GetPreferredValues(taken.text, 999, 0).x + (cost ? 20 * Large : 20), b = said.GetPreferredValues(text, 999, 0).x + 4, gap = much == null ? 0 : 9, left = (Wide - a - gap - b) / 2;
            At(slip, left, 0, a, cost ? 38 * Large : 38); At(said.rectTransform, left + a + gap, 0, b, 38);
            // (It grows from its middle.)
            if (cost) { slip.pivot = new Vector2(.5f, .5f); slip.anchoredPosition = new Vector2(left + a / 2, -19 * Large); }
            slip.gameObject.SetActive(much != null);
        }

        // ---- every frame
        void Draw(float hz)
        {
            float t = Time.unscaledTime, dt = Time.unscaledDeltaTime, age = t - began, gone = ended < 0 ? 0 : t - ended;
            if (gone > Leaves + .4f) { Drop(); return; }
            float left = sitting ? PrisonRules.Left(until, Prison.Now, hz) : sentHome == null && PrisonEscape.Runs(CabaretNetwork.Actor) ? shown : 0;
            if (addAt > 0) left = Mathf.Max(0, left - addBy);
            shown = t - rolled < .8f ? Mathf.Lerp(wasAt, left, Mathf.SmoothStep(0, 1, (t - rolled) / .8f)) : left;
            string clock = PrisonRules.Clock(shown);
            int colon = clock.IndexOf(':');
            time.text = "<mspace=.54em>" + clock.Substring(0, colon) + "</mspace>:<mspace=.54em>" + clock.Substring(colon + 1) + "</mspace>";

            int second = Mathf.CeilToInt(left);
            if (sitting && second <= 10 && second > 0 && second != ticked) { ticked = second; beat = t; Sound(QuestReplaceKit.Tick, .30f + .03f * (10 - second), second % 2 == 0 ? 1 : .88f); }
            time.rectTransform.localScale = Vector3.one * (1 + .16f * Mathf.Pow(Mathf.Clamp01(1 - (t - beat) / .35f), 2) + .10f * Mathf.Pow(Mathf.Clamp01(1 - (t - rolled) / .9f), 2));

            // It rolls in and brakes at the signal; let go, it waits for the arm and pulls away to the right.
            float come = Mathf.Clamp01(age / Arrives), pull = Mathf.Max(0, gone - .75f), x = Home - 760 * (1 - come) * (1 - come) + 165 * pull * pull, was = train.anchoredPosition.x;
            float jolt = come >= 1 ? 4 * Mathf.Exp(-(age - Arrives) * 7) * Mathf.Sin((age - Arrives) * 26) : 0;
            train.anchoredPosition = new Vector2(x + jolt, -84);
            // At the dice it would stand before the Mouse King's face: it is drawn up for as long as they roll (not in the last seconds).
            risen = Mathf.MoveTowards(risen, sitting && left > 11 && Prison.AtTable ? 1 : 0, Time.deltaTime * 2.6f);
            panel.anchoredPosition = new Vector2(0, -FromTop + (FromTop + 290 * Scale) * risen * risen * (3 - 2 * risen));
            foreach (var w in wheels) w.turn.localRotation = Quaternion.Euler(0, 0, -(x - Home) / w.across * Mathf.Rad2Deg);
            float raise = Mathf.Clamp01((gone - .15f) / .3f);
            arm.localRotation = Quaternion.Euler(0, 0, ended < 0 ? 0 : -38 * (raise + .18f * Mathf.Sin(raise * Mathf.PI) * (raise < 1 ? 1 : 0)));
            float alarm = sitting && second <= 10 ? .5f + .5f * Mathf.Cos((t - beat) * 6) : .75f + .12f * Mathf.Sin(t * 2.1f);
            lamp.color = ended < 0 ? Red : Color.Lerp(Red, Dead, gone / .2f);
            glow.color = new Color(1, .2f, .14f, ended < 0 ? .62f * alarm : 0);
            Puff(t, dt, Mathf.Abs(x - was) / Mathf.Max(dt, .001f));
            Eyes(t, dt, second);

            if (late is var (much, why) && t >= noteAt + noteFor) Note(much, why);
            float word = t - noteAt, flies = costs ? 1 : 1 - Mathf.Pow(1 - Mathf.Clamp01(word / .32f), 3), small = 1 - Mathf.Clamp01(word / Pops);
            bool stays = ended >= 0 || word < noteFor;
            note.gameObject.SetActive(stays);
            note.anchoredPosition = new Vector2(0, -(costs ? 305 : 299) - 46 * (1 - flies));
            // It comes large and is at rest in no time: nothing swings after that.
            slip.localScale = Vector3.one * (costs ? 1 + .4f * small * small : 1);
            note.GetComponent<CanvasGroup>().alpha = Mathf.Clamp01(word / (costs ? .05f : .18f)) * (ended >= 0 ? 1 : Mathf.Clamp01((noteFor - word) / Fades));
            group.alpha = (QuestConsole.DeskOpen ? 0 : 1) * Mathf.Clamp01(age / .4f) * Mathf.Clamp01((Leaves + .3f - gone) / .5f);
        }
        void Puff(float t, float dt, float pace)
        {
            puffed += dt * (.32f + Mathf.Min(pace, 500) * .0035f);
            for (int i = 0; i < steam.Length; i++)
            {
                float a = Mathf.Repeat(puffed + i / (float)steam.Length, 1), size = Mathf.Lerp(34, 100, a);
                var r = steam[i].rectTransform;
                r.sizeDelta = new Vector2(size, size * .75f);
                r.anchoredPosition = new Vector2(630 - 60 * a * (1 + pace * .004f) + 5 * Mathf.Sin(a * 9 + i), 6 + 62 * a);
                steam[i].color = new Color(1, 1, 1, .85f * Mathf.Clamp01(a * 8) * Mathf.Pow(1 - a, 1.3f));
            }
        }
        void Eyes(float t, float dt, int second)
        {
            if (t > glance) { glance = t + UnityEngine.Random.Range(.7f, 2.8f); lookTo = UnityEngine.Random.value < .3f ? 0 : UnityEngine.Random.Range(-7f, 7f); }
            if (t > blink + .13f) blink = t + UnityEngine.Random.Range(1.8f, 6);
            bool wide = sitting && second <= 10 || ended >= 0;
            look = Mathf.MoveTowards(look, wide ? 0 : lookTo, dt * 60);
            for (int i = 0; i < 2; i++)
            {
                eyes[i].anchoredPosition = new Vector2(44 + 9.5f + 26 * i + look, -91 - 10.5f);
                eyes[i].localScale = new Vector3(wide ? 1.1f : 1, t > blink && !wide ? .12f : wide ? 1.14f : 1, 1);
                pupils[i].anchoredPosition = new Vector2(.45f * look, t - noteAt < 2 && ended < 0 ? -4 : 0);
            }
        }

        // ---- the drawing
        void Build()
        {
            var sample = LoadingUI.instance ? LoadingUI.instance.levelNameText : null;
            if (sample) { font = DjHud.Alphabet(sample.font); ink = sample.fontSharedMaterial; }
            root = new GameObject("Prison clock", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup)) { layer = 5 };
            DontDestroyOnLoad(root);
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 44;
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1280, 720); scaler.matchWidthOrHeight = 1;
            group = root.GetComponent<CanvasGroup>(); group.alpha = 0; group.interactable = group.blocksRaycasts = false;
            round = Disc("Disc", 64, d => Mathf.Clamp01((1 - d) * 32)); halo = Disc("Halo", 64, d => Mathf.Pow(Mathf.Clamp01(1 - d), 2.4f));

            panel = Node("Panel", root.transform);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, 1);
            panel.anchoredPosition = new Vector2(0, -FromTop); panel.sizeDelta = new Vector2(Wide, High); panel.localScale = Vector3.one * Scale;

            var land = Window("Country", 0, Wide, 120);
            Tiled("Forest", land, 104, 178, 1220, 60); Tiled("Track", land, 282, 16, 614, 0);
            var post = Node("Signal", panel); At(post, 0, 0, Wide, High);
            Plain(post, Color.white, 786, 118, 7, 172); Plain(post, new Color32(0xc6, 0xc6, 0xc6, 0xff), 793, 118, 4, 172); Plain(post, new Color32(8, 9, 11, 255), 786, 260, 11, 8); Plain(post, Color.white, 780, 282, 23, 8);

            // The train goes in and out at the ends of its rail as through a mist.
            var rails = Window("Rails", -10, Wide + 20, 34);
            train = Node("Train", rails); At(train, Home, 84, 700, 208);
            for (int i = 0; i < steam.Length; i++) { steam[i] = Picture("Steam", train, 0, 0, 1, 1); steam[i].rectTransform.pivot = new Vector2(.5f, .5f); }
            Picture("Wagon", train, 0, 0, 336, 208); Picture("Engine", train, 348, 0, 352, 208);
            foreach (var (x, y, w) in new[] { (374f, 135f, 64f), (454f, 135f, 64f), (534f, 135f, 64f), (614f, 159f, 40f), (35f, 145f, 54f), (247f, 145f, 54f) })
            {
                var wheel = Picture("Wheel", train, x, y, w, w).rectTransform;
                wheel.pivot = new Vector2(.5f, .5f); wheel.anchoredPosition = new Vector2(x + w / 2, -y - w / 2);
                wheels.Add((wheel, w / 2));
            }
            Plain(train, new Color32(0x54, 0x54, 0x54, 0xff), 332, 147, 22, 7);
            for (int i = 0; i < 2; i++)
            {
                eyes[i] = Blob(train, round, Color.white, 19, 21); pupils[i] = Blob(eyes[i], round, new Color32(6, 6, 7, 255), 8, 8);
                pupils[i].anchorMin = pupils[i].anchorMax = new Vector2(.5f, .5f);
            }
            Picture("Bars", train, 34, 76, 64, 52);
            head = Label("Heading", train, 27, Dark, 4, L.T("ВЫ В ТЮРЬМЕ")); At(head.rectTransform, 16, 35, 304, 28); head.enableAutoSizing = true; head.fontSizeMax = 30; head.fontSizeMin = 14;
            time = Label("Time", train, 60, Color.white, 0, ""); At(time.rectTransform, 121, 75, 182, 54); time.rectTransform.pivot = new Vector2(.5f, .5f); time.rectTransform.anchoredPosition = new Vector2(212, -102); time.richText = true;

            glow = Blob(post, halo, Red, 150, 150).GetComponent<Graphic>(); glow.rectTransform.anchoredPosition = new Vector2(791, -133);
            arm = Node("Arm", post); arm.pivot = new Vector2(64 / 66f, .5f); arm.anchorMin = arm.anchorMax = new Vector2(0, 1); arm.sizeDelta = new Vector2(66, 18); arm.anchoredPosition = new Vector2(790, -133);
            Plain(arm, Color.white, 0, 0, 66, 18); Plain(arm, new Color32(8, 9, 11, 255), 8, 0, 10.5f, 18);
            Blob(post, round, Color.white, 22, 22).anchoredPosition = new Vector2(791, -133);
            lamp = Blob(post, round, Red, 15, 15).GetComponent<Graphic>(); lamp.rectTransform.anchoredPosition = new Vector2(791, -133);

            note = Node("Note", panel); note.gameObject.AddComponent<CanvasGroup>(); At(note, 0, 299, Wide, 38); note.gameObject.SetActive(false); noteAt = -99; costs = false; late = null;
            slip = Node("Taken off", note); slip.gameObject.AddComponent<Image>().raycastTarget = false; slip.gameObject.SetActive(false);
            taken = Label("Seconds", slip, 33, Dark, 1, ""); taken.rectTransform.anchorMin = Vector2.zero; taken.rectTransform.anchorMax = Vector2.one; taken.rectTransform.sizeDelta = taken.rectTransform.anchoredPosition = Vector2.zero;
            said = Label("For what", note, 36, Color.white, 1, "");
        }
        static RectTransform Node(string name, Transform parent)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)) { layer = 5 }.transform;
            r.SetParent(parent, false);
            return r;
        }
        static void At(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h);
        }
        RectTransform Window(string name, float x, float w, int soft)
        {
            var r = Node(name, panel); At(r, x, 0, w, High);
            var mask = r.gameObject.AddComponent<RectMask2D>(); mask.softness = new Vector2Int(soft, 0);
            var inner = Node("Inside", r); At(inner, -x, 0, Wide, High);
            return inner;
        }
        static Image Plain(Transform parent, Color colour, float x, float y, float w, float h)
        {
            var r = Node("Bar", parent); At(r, x, y, w, h);
            var i = r.gameObject.AddComponent<Image>(); i.color = colour; i.raycastTarget = false;
            return i;
        }
        static RectTransform Blob(Transform parent, Sprite shape, Color colour, float w, float h)
        {
            var r = Node("Blob", parent); r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(.5f, .5f); r.sizeDelta = new Vector2(w, h);
            var i = r.gameObject.AddComponent<Image>(); i.sprite = shape; i.color = colour; i.raycastTarget = false;
            return r;
        }
        RawImage Picture(string name, Transform parent, float x, float y, float w, float h)
        {
            var r = Node(name, parent); At(r, x, y, w, h);
            var i = r.gameObject.AddComponent<RawImage>(); i.texture = Art(name); i.raycastTarget = false;
            return i;
        }
        void Tiled(string name, Transform parent, float y, float h, float pitch, float from)
        {
            var i = Picture(name, parent, 0, y, Wide, h);
            i.texture.wrapMode = TextureWrapMode.Repeat; i.uvRect = new Rect(from / pitch, 0, Wide / pitch, 1);
        }
        TextMeshProUGUI Label(string name, Transform parent, float size, Color colour, float spacing, string text)
        {
            var l = Node(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            if (font) l.font = font;
            if (ink) l.fontSharedMaterial = ink;
            l.fontSize = size; l.color = colour; l.characterSpacing = spacing; l.fontStyle = FontStyles.Bold; l.alignment = TextAlignmentOptions.Center;
            l.textWrappingMode = TextWrappingModes.NoWrap; l.overflowMode = TextOverflowModes.Overflow; l.raycastTarget = false; l.text = text;
            return l;
        }
        Sprite Disc(string name, int size, Func<float, float> alpha)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Prison " + name, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
                t.SetPixel(x, y, new Color(1, 1, 1, alpha(new Vector2(x + .5f - size / 2f, y + .5f - size / 2f).magnitude / (size / 2f - 1))));
            t.Apply(true, true); owned.Add(t);
            var s = Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(.5f, .5f)); owned.Add(s);
            return s;
        }
        Texture2D Art(string name)
        {
            if (art.TryGetValue(name, out var t)) return t;
            var from = typeof(PrisonClock).Assembly;
            using var stream = from.GetManifestResourceStream("PrisonArt." + name + ".png") ?? from.GetManifestResourceStream("LoadingArt." + name + ".png") ?? throw new FileNotFoundException(name);
            using var reader = new BinaryReader(stream);
            t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "Prison " + name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, mipMapBias = -.35f };
            owned.Add(t);
            if (!ImageConversion.LoadImage(t, reader.ReadBytes((int)stream.Length), true)) throw new InvalidDataException(name);
            return art[name] = t;
        }
        void Sound(AudioClip clip, float loud, float pitch = 1)
        {
            if (!clip) return;
            if (!voice) { voice = gameObject.AddMapSound(); voice.spatialBlend = 0; }
            voice.pitch = pitch; voice.PlayOneShot(clip, loud);
        }
    }
}
