using System;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    /// New Year for the whole room at one moment: midnight in Moscow by the world's own clock (Server/src/new_year.rs), told as a tick of the room. From it
    /// come the notices ten, five and one minute before, the small timer of the last minute, the tree's own steps and the greeting. What a guest's
    /// computer thinks the time is does not matter anywhere. A world that tells no moment has none of this.
    [DefaultExecutionOrder(15610)]
    internal sealed class NewYearNight : MonoBehaviour
    {
        const float Late = 75;
        static JToken from; static ulong tick, strike; static double now;
        internal static bool Told { get; private set; }
        /// By itself (else the host lights the tree by hand, and nothing is announced).
        internal static bool On { get; private set; }
        internal static int Year { get; private set; }
        /// Seconds until the moment, less than nothing: since it. Only while Told.
        internal static double Left => tick / (double)NativeCabaretClient.TickHz - now;
        /// The evening's own midnight, as far as the tree has a finale for it (0: none). An older world: whatever was struck.
        internal static ulong Strike => Told ? strike : (ulong?)NativeCabaretClient.Quest?["struck"] ?? 0;
        /// Seconds since the room's New Year; less than nothing: not now.
        internal static float Ago => Told && Left <= 0 && Left > -Late ? (float)-Left : -1;

        static void Read()
        {
            var t = NativeCabaretClient.Active ? NativeCabaretClient.World?["new_year"] : null; if (ReferenceEquals(t, from) && Told) return; from = t;
            if (t is not JArray a || a.Count < 4 || (ulong)a[0] == 0) { Told = On = false; return; }
            tick = (ulong)a[0]; Year = (int)a[1]; On = (bool)a[2]; strike = (ulong)a[3]; Told = true;
        }
        /// The tree's step by the clock: known here before the world's word for it has come, so that nobody sees or hears it late.
        internal static byte Step(byte told, ref ulong since)
        {
            if (!Told || !On) return told; double left = Left; ulong Before(float s) { ulong t = (ulong)(s * NativeCabaretClient.TickHz); return tick > t ? tick - t : 0; }
            if (left > 0 && left <= GreatTree.CountSeconds) { since = Before(GreatTree.CountSeconds); return GreatTree.Count; }
            if (left > 0 && left <= GreatTree.CountSeconds + GreatTree.HushSeconds) { since = Before(GreatTree.CountSeconds + GreatTree.HushSeconds); return GreatTree.Hush; }
            if (left <= 0 && left > -3 && (told == GreatTree.Count || told == GreatTree.Hush)) { since = tick; return GreatTree.Climb; }
            return told;
        }
        internal static bool Near => Told && On && Math.Abs(Left) < 60;
        /// The number the tree shows before the loud ten: 59 to 11 (0: none).
        internal static int Seconds { get { if (!Told || !On) return 0; double left = Left; return left > GreatTree.CountSeconds && left <= 59 ? (int)Math.Ceiling(left) : 0; } }

        // ---- the notices
        const string Card = "new-year"; string evening; double was = double.NaN; float here; bool greeted, late;
        static readonly int[] Marks = { 10, 5, 1 };
        /// The device comes out while the notice is up: that one key asks for the way.
        internal static bool Offers => Told && On && Left > 0 && NoticeCards.Showing(Card) && EveningAsk.ShutHere == null && !PartyGame.Running && !EveningTrail.On && GreatTree.Foot != null;
        void Say(int minutes)
        {
            bool way = EveningAsk.ShutHere == null && !PartyGame.Running && GreatTree.Foot != null; string where = L.T("Встречаем у большой ёлки");
            NoticeCards.Show(NoticeIcon.Firework, L.T("До Нового года ") + L.N(minutes, L.T("минута|минуты|минут")), way ? where + " · " + EveningDevice.KeyName + L.T(" — показать дорогу") : where, key: Card, seconds: 12);
            Debug.Log("[Starlight Cabaret] New Year: notice, " + minutes + " min, " + Left.ToString("F2") + " s to go");
        }
        void Notices(double left)
        {
            string who = NativeCabaretClient.RoomKey + "|" + NativeCabaretClient.World?["epoch"] + "|" + Year; if (who != evening) { evening = who; was = double.NaN; here = Time.unscaledTime; late = greeted = false; }
            if (!On) { was = left; return; }
            // Whoever comes in between is told once how long it still is, when he has looked round.
            if (double.IsNaN(was)) { was = left; late = left < 600 && left > 75; }
            if (late && Time.unscaledTime - here > 8) { late = false; if (left > 75) Say((int)Math.Ceiling(left / 60)); }
            foreach (int m in Marks) if (was > m * 60 && left <= m * 60 && left > m * 60 - 20) { late = false; Say(m); }
            was = left;
        }

        // ---- the timer and the greeting
        GameObject root; RectTransform plate; CanvasGroup plateGroup, wordsGroup; TextMeshProUGUI clock, words; Image ground; Sprite pill; int shown = -1, spoken = -1; float top = 12, wanted = 12, look;
        void Build()
        {
            root = new GameObject("New Year", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler)) { layer = 5 }; root.transform.SetParent(transform, false);
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 42; var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1280, 720); scaler.matchWidthOrHeight = 1;
            RectTransform Node(string name, Transform parent, Vector2 size) { var r = (RectTransform)new GameObject(name, typeof(RectTransform)) { layer = 5 }.transform; r.SetParent(parent, false); r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, 1); r.sizeDelta = size; return r; }
            TextMeshProUGUI Text(string name, Transform parent, Vector2 size, float points) { var t = Node(name, parent, size).gameObject.AddComponent<TextMeshProUGUI>(); t.raycastTarget = false; t.alignment = TextAlignmentOptions.Center; t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow; t.fontSize = points; return t; }
            plate = Node("Timer", root.transform, new Vector2(236, 34)); plateGroup = plate.gameObject.AddComponent<CanvasGroup>(); ground = plate.gameObject.AddComponent<Image>(); ground.sprite = pill = Pill(); ground.type = Image.Type.Sliced; ground.color = new Color(.03f, .05f, .12f, .66f); ground.raycastTarget = false;
            clock = Text("Time left", plate, new Vector2(236, 34), 22); var face = FestiveLettering.Face(Treatment.Waymark); if (face) clock.font = face; clock.color = new Color(.98f, .90f, .72f);
            words = Text("Greeting", root.transform, new Vector2(1000, 96), 66); words.enableAutoSizing = true; words.fontSizeMin = 30; words.fontSizeMax = 66; words.color = new Color(1, .93f, .76f); wordsGroup = words.gameObject.AddComponent<CanvasGroup>();
            FestiveLettering.Restyle(words, Treatment.Painted, FestiveLettering.Seed("new year"), false); plateGroup.alpha = wordsGroup.alpha = 0;
        }
        static Sprite Pill()
        {
            const int n = 34; var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "New Year pill", wrapMode = TextureWrapMode.Clamp }; var px = new Color32[n * n]; float c = (n - 1) / 2f;
            for (int i = 0; i < px.Length; i++) { float x = i % n - c, y = i / n - c; px[i] = new Color(1, 1, 1, Mathf.Clamp01(n / 2f - Mathf.Sqrt(x * x + y * y))); } t.SetPixels32(px); t.Apply(false, true);
            return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, Vector4.one * (n / 2f - 1));
        }
        /// Letters, plate and greeting are made a minute and a half ahead, a piece a frame: at the moment itself nothing is built any more.
        bool ahead;
        System.Collections.IEnumerator Ahead()
        {
            yield return FestiveLettering.WarmLetters(Treatment.Waymark, L.T("До Нового года "), "0123456789:"); yield return FestiveLettering.WarmUp(Treatment.Painted); yield return FestiveLettering.WarmLetters(Treatment.Painted, L.F("С Новым {0} годом!", Year));
            if (!root) { Build(); root.SetActive(false); }
        }
        static readonly Vector3[] corners = new Vector3[4]; readonly System.Collections.Generic.List<Canvas> edges = new(); readonly System.Collections.Generic.List<Graphic> marks = new(); float canvases;
        /// How far down the middle of the upper edge is taken already (a prisoner's train, a game's card, a singer's plate, a room's score): the timer stands
        /// under it. Whatever covers more than a third of the picture is no sign but a view.
        float Below()
        {
            float unit = Screen.height / 720f, half = 130 * unit, middle = Screen.width / 2f, low = 12;
            // (Only what lies flat on the screen: the guests' names and the boards of the hall are hundreds, and none of them can be in the way.)
            if (Time.unscaledTime > canvases) { canvases = Time.unscaledTime + 6; edges.Clear(); foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay && c.gameObject != root) edges.Add(c); }
            foreach (var c in edges) if (c && c.isActiveAndEnabled) { c.GetComponentsInChildren(false, marks); foreach (var g in marks)
            {
                if (!g.canvasRenderer || g.canvasRenderer.cull || g.color.a * g.canvasRenderer.GetInheritedAlpha() < .05f || g is TMP_Text t && string.IsNullOrEmpty(t.text)) continue;
                g.rectTransform.GetWorldCorners(corners); float l = corners[0].x, r = corners[2].x, b = corners[0].y, u = corners[2].y;
                if (r < middle - half || l > middle + half || u - b > Screen.height * .36f || u < Screen.height * .80f || b < Screen.height * .5f) continue; low = Mathf.Max(low, (Screen.height - b) / unit + 8);
            } }
            return low;
        }
        void Draw(double left)
        {
            // (There may be two in one evening: a test run from the panel, then the night's own.)
            if (left > Late && spoken >= 0) { spoken = -1; greeted = false; }
            bool runs = On && left > 0 && left <= 60, greets = On && left <= -1 && left > -7.6; if (!runs && !greets && (!root || !root.activeSelf)) return; if (!root) Build(); root.SetActive(true); float dt = Time.unscaledDeltaTime;
            if (Time.unscaledTime > look && (left > 11 || canvases == 0)) { look = Time.unscaledTime + .5f; wanted = Below(); } top = Mathf.Lerp(top, wanted, 1 - Mathf.Exp(-dt * 8)); plate.anchoredPosition = new Vector2(0, -top); bool covered = QuestConsole.DeskOpen;
            if (runs) { int s = Mathf.Clamp((int)Math.Ceiling(left) - (left > 59 ? 1 : 0), 0, 59); if (s != shown) { shown = s; clock.text = L.T("До Нового года ") + "<mspace=.5em>0:" + s.ToString("00") + "</mspace>"; } }
            plateGroup.alpha = Mathf.MoveTowards(plateGroup.alpha, runs && !covered ? 1 : 0, dt * (runs ? 1.5f : 5));
            if (greets)
            {
                if (spoken != Year) { spoken = Year; words.text = L.F("С Новым {0} годом!", Year); if (!greeted) { greeted = true; Debug.Log("[Starlight Cabaret] New Year: greeting, " + (-left).ToString("F2") + " s after"); } }
                float age = (float)(-left - 1), come = Mathf.Clamp01(age / .7f), soft = come * come * (3 - 2 * come); wordsGroup.alpha = (covered ? 0 : 1) * soft * Mathf.Clamp01((6.6f - age) / .6f); words.rectTransform.anchoredPosition = new Vector2(0, -Mathf.Max(22, top)); words.rectTransform.localScale = Vector3.one * (.94f + .06f * soft + .012f * age / 6);
            }
            else wordsGroup.alpha = 0;
            if (!runs && !greets && plateGroup.alpha <= 0) root.SetActive(false);
        }
        byte step = 255;
        void LateUpdate()
        {
            Read(); TheYear.Look(this, Told ? Left : 0); double told = NativeCabaretClient.FestiveTick / (double)NativeCabaretClient.TickHz; now += Time.unscaledDeltaTime; double off = told - now; now = Math.Abs(off) > .35 ? told : now + off * Mathf.Min(1, Time.unscaledDeltaTime * 3);
            if (!Told || !EveningDevice.Here) { if (root) root.SetActive(false); was = double.NaN; evening = null; return; }
            double left = Left; Notices(left); if (On && !ahead && left > 0 && left < 90) { ahead = true; StartCoroutine(Ahead()); } Draw(left);
            // (For whoever compares the guests' films: each step with the room's own second.)
            if (On && Math.Abs(left) < 60 && GreatTree.Phase != step) { step = GreatTree.Phase; Debug.Log("[Starlight Cabaret] New Year: the tree is at step " + step + ", " + left.ToString("+0.00;-0.00") + " s to go, room tick " + NativeCabaretClient.FestiveTick); }
        }
        void OnDestroy() { if (pill) { Destroy(pill.texture); Destroy(pill); } }
    }
}
