using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StarlightCabaret
{
    /// The stock tool brings the caption «LEVEL n» up with it. There are no levels here: in the event it stays away.
    [HarmonyLib.HarmonyPatch(typeof(SemiUI), "Show")]
    internal static class EveningLevelCaption { static bool Prefix(SemiUI __instance) => !(__instance is LevelUI) || !EveningDevice.Here; }

    /// Hold Tab in the event's level: the game's own map device comes out as it always does (its hand, its motion, its sounds
    /// are the stock MapToolController's, untouched), and the evening is on its screen instead of the map. Only the picture on
    /// the screen is ours: a small canvas drawn into a texture that takes the map's place on the stock screen's material.
    /// In every other level nothing here does anything.
    [DefaultExecutionOrder(-510)]
    internal sealed class EveningDevice : MonoBehaviour
    {
        internal enum Page { People, Stage, Poll }
        internal static EveningDevice Instance { get; private set; }
        internal static bool Here => NativeCabaretClient.Active && NativeCabaretClient.Viewing && CabaretLevel.Selected;
        /// The device is in the hand with our picture on it: the keys below are its own and nobody else's.
        internal static bool Open => Here && MapToolController.instance && Out(MapToolController.instance);
        static readonly HarmonyLib.AccessTools.FieldRef<MapToolController, bool> Out = HarmonyLib.AccessTools.FieldRefAccess<MapToolController, bool>("Active");
        internal static Page Shown = Page.People;
        static bool Hosting => (string)StageRoles.Mine?["role"]?["kind"] == "host";
        internal static int Picked;                 // an actor; 0: everybody
        internal static string KeyName => Pad.On ? Pad.MapButton : Keyed(InputKey.Map, "TAB");
        static string Keyed(InputKey key, string plain) { try { var s = InputManager.instance.InputDisplayGet(key, KeyType.InputKey, MovementDirection.Up); return string.IsNullOrEmpty(s) ? plain : s.ToUpperInvariant(); } catch (Exception) { return plain; } }

        // ---- who may be looked for and called
        internal static string RoleOf(JObject row) => PlayerList.Role(row);
        /// An operator is behind the camera, whether seen or not, so that the words cannot tell which it is.
        internal static bool Behind(JObject row) => RoleOf(row) == "operator" || (bool?)row?["role"]?["hidden"] == true || (bool?)row?["role"]?["flying"] == true;
        internal static bool Findable(JObject row) => !PartyGame.Running && !Behind(row) && EveningPlaces.Public(row) && (row["wing"] == null || row["wing"].Type == JTokenType.Null);
        internal static string PlaceOf(JObject row) => PartyGame.Running ? "" : PrisonEscape.Secret((int)row["actor"]) ? L.T("в бегах") : Behind(row) ? L.T("за камерой") : EveningPlaces.Word(row);

        // ---- keys
        static readonly List<InputKey> Off = new() { InputKey.Interact, InputKey.Tumble, InputKey.Inventory1, InputKey.Inventory2, InputKey.Inventory3, InputKey.PushPull, InputKey.Push, InputKey.Pull, InputKey.Rotate, InputKey.ExpressionWheel };
        static readonly List<InputKey> OffPad = Off.Concat(new[] { InputKey.Grab }).ToList();
        string said = ""; float saidAt = -100;
        void Say(string what) { said = what; saidAt = Time.unscaledTime; painted = -1; }
        bool wasOpen; int calledFor;
        void Awake() { Instance = this; }
        void OnDestroy() { Restore(); Clear(); if (Instance == this) Instance = null; }
        void Update()
        {
            bool open = Open; if (Here) EveningAsk.Tick(open);
            if (open && EveningAsk.Refused() is string why) Say(why);
            if (open && Prison.VisitRefused() is string shut) Say(shut);
            if (open) InputManager.instance.DisableControlsSpecific(.1f, Pad.On ? OffPad : Off);
            if (open && !wasOpen)
            {
                // What waits for me first: a question, then a call; else the page I left.
                Order(); bool call = EveningAsk.Caller != 0 && EveningAsk.Caller != calledFor; if (call) Picked = calledFor = EveningAsk.Caller;
                if (EveningAsk.Waiting) Shown = Page.Poll; else if (call) Shown = Page.People;
                else if (Shown == Page.Poll && EveningAsk.Poll == null && EveningAsk.Result == null) Shown = Page.People;
                said = ""; saidAt = -100;
                painted = -1;
            }
            wasOpen = open;
            if (open && !WorldKeys.Typing) Keys();
        }
        void Keys()
        {
            var k = Keyboard.current; var g = Pad.Device; int turn = 0, step = 0, act = 0;
            if (k != null)
            {
                if (k.qKey.wasPressedThisFrame) turn = k.shiftKey.isPressed ? -1 : 1;
                if (k.eKey.wasPressedThisFrame) act = 1; else if (k.rKey.wasPressedThisFrame) act = 2; else if (k.fKey.wasPressedThisFrame) act = 3; else if (k.mKey.wasPressedThisFrame) act = 4;
                var digits = new[] { k.digit1Key, k.digit2Key, k.digit3Key, k.digit4Key };
                for (int i = 0; i < 4; i++) if (digits[i].wasPressedThisFrame && EveningAsk.MayVote) { Shown = Page.Poll; EveningAsk.Vote(i); painted = -1; }
            }
            if (k != null) { if (k.pageDownKey.wasPressedThisFrame) step = Lines; else if (k.pageUpKey.wasPressedThisFrame) step = -Lines; }
            float wheel = Input.mouseScrollDelta.y; if (Mathf.Abs(wheel) < .01f && Mouse.current != null) wheel = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Abs(wheel) > .01f && Time.unscaledTime > nextStep) { step = wheel > 0 ? -1 : 1; if (Mouse.current != null && Mouse.current.middleButton.isPressed) step *= Lines; nextStep = Time.unscaledTime + .03f; }
            if (g != null)
            {
                if (g.dpad.right.wasPressedThisFrame) turn = 1; else if (g.dpad.left.wasPressedThisFrame) turn = -1;
                int way = g.dpad.down.isPressed ? 1 : g.dpad.up.isPressed ? -1 : 0;
                if (way == 0) padHeld = 0; else if (g.dpad.down.wasPressedThisFrame || g.dpad.up.wasPressedThisFrame) { step = way; padHeld = Time.unscaledTime + .38f; } else if (padHeld > 0 && Time.unscaledTime > padHeld) { step = way; padHeld = Time.unscaledTime + .09f; }
                // The right thumb holds the game's own map button (B): the other hand turns and picks, the fingers do.
                if (g.rightTrigger.wasPressedThisFrame) act = 1; else if (g.leftTrigger.wasPressedThisFrame) act = 2; else if (g.rightShoulder.wasPressedThisFrame) act = 3; else if (g.leftShoulder.wasPressedThisFrame) act = 4;
            }
            int pages = EveningAsk.Supported ? 3 : 2; if ((int)Shown >= pages) Shown = Page.People;
            if (turn != 0) { Shown = (Page)(((int)Shown + turn + pages) % pages); painted = -1; }
            if (Shown == Page.Poll)
            {
                if (step != 0 && EveningAsk.MayVote) { answer = Mathf.Clamp(answer + step, 0, EveningAsk.Answers(EveningAsk.Poll).Length - 1); painted = -1; }
                if (act == 1 && g != null) { EveningAsk.Vote(answer); painted = -1; }
                return;
            }
            if (Shown != Page.People) return;
            if (step != 0) { var all = Rows(); int at = Picked == 0 ? 0 : all.FindIndex(r => (int)r["actor"] == Picked) + 1; at = Mathf.Clamp(at + step, 0, all.Count); Picked = at == 0 ? 0 : (int)all[at - 1]["actor"]; painted = -1; }
            if (act == 0) return;
            var row = Picked == 0 ? null : NativeCabaretClient.PlayerRow(Picked); string name = row == null ? "" : NameOf(row);
            if (Picked != 0 && row == null) { Picked = 0; return; }
            switch (act)
            {
                case 1:
                    if (Prison.AtTheBars) { Prison.Visit(0); Say(L.T("Возвращаемся")); break; }
                    if (EveningTrail.On) { EveningTrail.Stop(""); Say(L.T("След погас")); break; }
                    if (Picked == 0) Say(L.T("Сначала выберите гостя")); else if (Picked == CabaretNetwork.Actor) Say(L.T("Это вы"));
                    else if (PartyGame.Running) Say(L.T("Пока идёт игра, никого не ищут"));
                    else if (Prison.Visitable(Picked)) { Prison.Visit(Picked); Say(L.T("Идём к решётке: ") + name); }
                    else if (PrisonEscape.Secret(Picked)) Say(L.T("Беглеца ищите сами"));
                    else { EveningTrail.To(Picked); saidAt = -100; painted = -1; }
                    break;
                case 2:
                    if (!EveningAsk.Supported) break;
                    if (Picked == 0 && !Hosting) Say(L.T("Сначала выберите гостя"));   // everybody at once: the host only
                    else if (Picked == CabaretNetwork.Actor) Say(L.T("Это вы"));
                    else if ((bool?)StageRoles.Mine?["role"]?["hidden"] == true || StageRoles.Flying) Say(L.T("Вас не видно: звать нельзя"));
                    else if (PartyGame.Running) Say(L.T("Пока идёт игра, никого не зовут"));
                    else if (EveningAsk.CallWait(Picked) is int left && left > 0) Say(L.T("Позвать снова через ") + left + L.T(" с"));
                    else if (EveningAsk.Shut(CabaretNetwork.Actor) || EveningAsk.Shut(Picked)) Say(L.T("Сейчас не найти"));
                    else { EveningAsk.Call(Picked); Say(Picked == 0 ? L.T("Позвали всех") : L.T("Позвали: ") + name); }
                    break;
                case 3:
                    if (!EveningAsk.Supported) break;
                    if (Picked == 0) Say(L.T("Сначала выберите гостя")); else if (Picked == CabaretNetwork.Actor) Say(L.T("Себе звезду не дают"));
                    else if (!EveningAsk.Give(Picked)) Say(L.T("Звёзды уже подсчитаны"));
                    else Say(EveningAsk.Star == 0 ? L.T("Звезда снова у вас") : L.T("Звезда отдана: ") + name);
                    break;
                case 4:
                    if (Picked != 0 && EveningAsk.Supported && EveningAsk.HasCalled(Picked)) Say(EveningAsk.Mute(Picked) ? L.T("Больше не слышно: ") + name : L.T("Снова слышно: ") + name);
                    break;
            }
        }
        float nextStep, padHeld; int answer;

        // ---- the guests, as the Esc list has them: the staff first, then by points
        static readonly Dictionary<int, string> names = new();
        static string NameOf(JObject row) => PlayerList.DisplayName((int)row["actor"], (string)row["name"]);
        static readonly List<int> order = new();
        /// Who comes first is settled when the device comes out: who has called me, who speaks, my team, then points. While it
        /// is up nobody changes places under the hand: who comes in is added at the end, who leaves is gone.
        static void Order()
        {
            var teams = PlayerList.Teams; int me = CabaretNetwork.Actor, mine = PlayerList.TeamOf(teams, me), caller = EveningAsk.Caller;
            order.Clear(); order.AddRange(All().OrderBy(r => (int)r["actor"] == caller ? 0 : 1).ThenBy(r => (int)r["actor"] != me && Speaks((int)r["actor"]) ? 0 : 1)
                .ThenBy(r => mine != 0 && PlayerList.TeamOf(teams, (int)r["actor"]) == mine ? 0 : 1).ThenByDescending(r => PlayerList.Points((int)r["actor"]) ?? -1).ThenBy(NameOf, StringComparer.OrdinalIgnoreCase).Select(r => (int)r["actor"]));
        }
        static IEnumerable<JObject> All() => ((NativeCabaretClient.World?["players"] as JArray)?.OfType<JObject>() ?? Enumerable.Empty<JObject>()).Where(r => r["actor"] != null && (bool?)r["removed"] != true);
        static List<JObject> Rows()
        {
            var here = new Dictionary<int, JObject>(); foreach (var r in All()) here[(int)r["actor"]] = r;
            order.RemoveAll(a => !here.ContainsKey(a)); foreach (int a in here.Keys) if (!order.Contains(a)) order.Add(a);
            return order.Select(a => here[a]).ToList();
        }
        static bool Speaks(int actor)
        {
            if (actor == CabaretNetwork.Actor) return NativeVoicePresentation.LocalLevel > .01f;
            var v = NativeCabaretVoice.Current; return v && v.LevelOf(actor) > .01f;
        }

        // ---- the screen: our texture on the stock screen's own material
        const int Wide = 512;                       // the picture's own units and pixels are one
        Camera eye; RenderTexture glass; Canvas canvas; RectTransform root; TMP_FontAsset font; Material ink;
        MeshRenderer panel; Material was, ours; int High = 512; float painted = -1;
        readonly List<UnityEngine.Object> made = new();
// The stock map's own inks: its green, the truck's cyan, the cart's orange.
        internal static readonly Color Back = new(.004f, .016f, .006f), Lit = new(.34f, 1f, .26f), Mid = new(.20f, .74f, .17f), Dim = new(.12f, .50f, .11f), Warm = new(1f, .56f, .16f), Cool = new(.30f, .92f, .90f), Bar = new(.03f, .17f, .035f);

        void LateUpdate()
        {
            if (!Open) { if (panel && !Here) Restore(); return; }
            Lower();
            try { Fit(); if (painted < 0 || Time.unscaledTime - painted > .2f) Paint(); }
            catch (Exception e) { if (Time.unscaledTime > complain) { complain = Time.unscaledTime + 10; Debug.LogWarning("[Starlight Cabaret] Evening device: " + e); } }
            // The map itself is not drawn meanwhile: nobody sees it.
            if (Map.Instance && Map.Instance.ActiveParent && Map.Instance.ActiveParent.activeSelf) Map.Instance.ActiveParent.SetActive(false);
        }
        float complain, low;
        /// A prisoner's train with the time left stands at the top of the picture: the device is held lower, below it. The stock
        /// tool puts itself back at its place every frame, so only what is moved here is off it.
        void Lower()
        {
            var cam = Camera.main; low = Mathf.MoveTowards(low, EveningAsk.Shut(CabaretNetwork.Actor) ? 1 : 0, Time.deltaTime * 3); if (low <= 0 || !cam) return;
            var top = MapToolController.instance.transform.parent; top.position -= cam.transform.up * (Under * low);
        }
        internal static float Under = .078f;
        void Fit()
        {
            var tool = MapToolController.instance;
            if (panel == tool.DisplayMesh && ours && panel.sharedMaterial == ours) return;
            Restore();
            panel = tool.DisplayMesh; was = panel.sharedMaterial;
            var map = was.mainTexture; if (map) High = Mathf.RoundToInt(Wide * (float)map.height / map.width);
            if (!canvas) Build();
            ours = new Material(was) { name = "Evening device", mainTexture = glass };
            if (ours.HasProperty("_EmissionMap") && ours.GetTexture("_EmissionMap")) ours.SetTexture("_EmissionMap", glass);
            panel.sharedMaterial = ours; painted = -1;
        }
        void Restore() { if (panel && was && panel.sharedMaterial == ours) panel.sharedMaterial = was; if (ours) Destroy(ours); ours = null; panel = null; was = null; }
        void Clear() { foreach (var o in made) if (o) Destroy(o); made.Clear(); if (glass) glass.Release(); }
        void Build()
        {
// No smaller copies of the picture: the far, steep top of the curved glass took one of them, and the tabs and the first
            // names went soft. As it is the letters have the grain of the stock map (which is a 200-pixel picture itself).
            glass = new RenderTexture(Wide * 5 / 4, High * 5 / 4, 16) { name = "Evening device", filterMode = FilterMode.Bilinear, useMipMap = false, autoGenerateMips = false, antiAliasing = 4 }; made.Add(glass);
            int layer = LayerMask.NameToLayer("UI");
            var go = new GameObject("Evening device picture"); DontDestroyOnLoad(go); go.transform.position = new Vector3(0, -3000, 0); made.Add(go);
            eye = new GameObject("Eye").AddComponent<Camera>(); eye.transform.SetParent(go.transform, false); eye.transform.localPosition = Vector3.back * 10;
            eye.enabled = false; eye.orthographic = true; eye.orthographicSize = High / 2f; eye.nearClipPlane = 1; eye.farClipPlane = 20; eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = Back; eye.cullingMask = 1 << layer; eye.targetTexture = glass; eye.allowHDR = false; eye.allowMSAA = true;
            canvas = new GameObject("Canvas", typeof(RectTransform)) { layer = layer }.AddComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace; canvas.worldCamera = eye;
            root = (RectTransform)canvas.transform; root.SetParent(go.transform, false); root.sizeDelta = new Vector2(Wide, High); root.localPosition = Vector3.zero;
            var sample = LevelUI.instance ? LevelUI.instance.GetComponentInChildren<TextMeshProUGUI>(true) : null;
            if (!sample) sample = Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().First(t => t && t.font);
            font = DjHud.Alphabet(sample.font); ink = font.material;
        }

        // ---- the picture: written anew five times a second from a few kept labels and plates
        readonly List<TextMeshProUGUI> labels = new(); readonly List<Image> plates = new(); int label, plate;
        void Paint()
        {
            painted = Time.unscaledTime; label = plate = 0;
            Tabs();
            switch (Shown) { case Page.People: People(); break; case Page.Stage: Stage(); break; default: Poll(); break; }
            for (int i = label; i < labels.Count; i++) labels[i].enabled = false;
            for (int i = plate; i < plates.Count; i++) plates[i].enabled = false;
            Canvas.ForceUpdateCanvases(); eye.Render();
        }
        Image Plate(float x, float y, float w, float h, Color c)
        {
            if (plate == plates.Count) { var g = new GameObject("Plate", typeof(RectTransform)) { layer = root.gameObject.layer }; g.transform.SetParent(root, false); plates.Add(g.AddComponent<Image>()); g.transform.SetAsFirstSibling(); }
            var p = plates[plate++]; p.enabled = true; p.color = c; p.sprite = null; p.transform.SetSiblingIndex(plate - 1); Put(p.rectTransform, x, y, w, h); return p;
        }
        TextMeshProUGUI Text(string s, float x, float y, float w, float size, Color c, TextAlignmentOptions how = TextAlignmentOptions.MidlineLeft, float h = 0, bool wrap = false, float least = 0)
        {
            if (label == labels.Count)
            {
                var g = new GameObject("Words", typeof(RectTransform)) { layer = root.gameObject.layer }; g.transform.SetParent(root, false);
                var made = g.AddComponent<TextMeshProUGUI>(); made.font = font; made.fontSharedMaterial = ink; made.raycastTarget = false; made.richText = false; made.parseCtrlCharacters = false; labels.Add(made);
            }
            var t = labels[label++]; t.enabled = true; t.enableAutoSizing = least > 0; t.fontSize = size; if (least > 0) { t.fontSizeMax = size; t.fontSizeMin = least; }
            t.color = c; t.alignment = how; t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Ellipsis; t.lineSpacing = 0; t.richText = false; t.fontStyle = FontStyles.Normal;
            t.margin = Vector4.zero; if (t.text != s) t.text = s;
            // The stock face's line is half as high again as its letters: a line that does not fit its box is not drawn at all.
            if (h > 0) Put(t.rectTransform, x, y, w, h); else Put(t.rectTransform, x, y - size * .3f, w, size * 1.7f); return t;
        }
        /// Width of words at a size, for what stands behind them.
        readonly Dictionary<(string, float), float> widths = new(); TextMeshProUGUI ruler;
        float Measure(string s, float size)
        {
            if (widths.TryGetValue((s, size), out float w)) return w; if (widths.Count > 600) widths.Clear();
            // A label of its own, never drawn: the drawn ones keep their words from one drawing to the next.
            if (!ruler) { var g = new GameObject("Ruler", typeof(RectTransform)) { layer = root.gameObject.layer }; g.transform.SetParent(root, false); ruler = g.AddComponent<TextMeshProUGUI>(); ruler.font = font; ruler.fontSharedMaterial = ink; ruler.richText = false; ruler.textWrappingMode = TextWrappingModes.NoWrap; ruler.enabled = false; }
            ruler.fontSize = size; return widths[(s, size)] = ruler.GetPreferredValues(s).x;
        }
        /// x from the left, y from the top, in the picture's units.
        void Put(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h);
        }

        // Every size hangs on these: the lines a small screen can carry at 1280x720 (a unit is about 0.66 of a pixel there).
        const float Big = 56, Small = 36, Line = 34, Edge = 28; const int Lines = 7;
        const float Top = 73, Row = 36, Panel = Top + Row * Lines + 6; float Foot => High - 58;
        string[] TabNames => new[] { L.T("ГОСТИ"), L.T("СЦЕНА"), L.T("ОПРОС") };
        void Tabs()
        {
            // The slow bands of the stock screen.
            float roll = Time.unscaledTime * 6 % 34; for (float y = roll - 34; y < High; y += 34) Plate(0, y, Wide, 12, new Color(.10f, .5f, .10f, .08f));
            var tabs = TabNames; int count = EveningAsk.Supported ? 3 : 2; float x = 54, room = Wide - 108 - 40;
            for (int i = 0; i < count; i++)
            {
                bool on = i == (int)Shown, news = !on && (i == 2 ? EveningAsk.Waiting : i == 0 && EveningAsk.Caller != 0 && EveningAsk.Caller != Picked); string word = tabs[i] + (news ? " !" : "");
                float w = Mathf.Min(room / count, Measure(word, Line + 2) + 30);
                if (on) Plate(x, 25, w, 40, Lit); else Plate(x, 61, w, 3, news ? Warm : Dim);
                var tab = Text(word, x + 2, 25, w - 4, Line + 2, on ? Back : news ? Warm : Mid, TextAlignmentOptions.Midline, 0, false, 26); tab.fontStyle = FontStyles.Bold; x += room / count;
            }
            Text(Pad.On ? "< >" : "Q", Wide - 112, 25, 44, Line, Cool, TextAlignmentOptions.MidlineRight);
        }
        /// The last line: what just came of a key, else what one may do.
        void Footer(string words, Color c, bool keys = false) { Plate(Edge + 14, Foot - 3, Wide - (Edge + 14) * 2, 2, Dim); Text(words, 50, Foot + 3, Wide - 100, Small, c, TextAlignmentOptions.Midline, 0, false, 26).richText = keys; }
        bool Answered()
        {
            string words = Time.unscaledTime - saidAt < 3.2f ? said : EveningTrail.Said.Length > 0 && Time.unscaledTime - EveningTrail.SaidAt < 3.2f ? EveningTrail.Said : null;
            if (words == null) return false; Footer(words, Warm); return true;
        }
        int first;
        void People()
        {
            var all = Rows(); var teams = PlayerList.Teams; int me = CabaretNetwork.Actor, count = all.Count + 1;
            int at = Picked == 0 ? 0 : all.FindIndex(r => (int)r["actor"] == Picked) + 1; if (at == 0) Picked = 0;
            // The rows stand still; the list moves only when the picked one would leave it (one row of what comes is kept in sight).
            first = Mathf.Clamp(first, Mathf.Max(0, at - Lines + 2), Mathf.Max(0, at - 1)); first = Mathf.Clamp(first, 0, Mathf.Max(0, count - Lines));
            bool more = count > Lines; float right = Wide - Edge - (more ? 16 : 0);
            for (int i = 0; i < Lines && first + i < count; i++)
            {
                int n = first + i; float y = Top + i * Row; bool on = n == at; if (on) Plate(Edge - 8, y, right - Edge + 14, Row - 2, Bar * 1.35f);
                Color Ink(Color c) => on && c == Mid ? Lit : c;
                if (n == 0) { Text(L.T("Все гости"), Edge + 28, y, 260, Line, on ? Lit : Mid); Text(all.Count.ToString(), right - 90, y, 90, Line, Ink(Mid), TextAlignmentOptions.MidlineRight); continue; }
                var row = all[n - 1]; int actor = (int)row["actor"]; string kind = RoleOf(row);
                // "!" has called me, a lit block speaks.
                if (actor == EveningAsk.Caller) Text("!", Edge, y, 24, Line, Ink(Warm), TextAlignmentOptions.Midline);
                else if (Speaks(actor)) Plate(Edge + 7, y + 8, 12, 19, Cool);
                string score = PlayerList.Points(actor)?.ToString() ?? "", side = kind == "guest" ? PlaceOf(row) : RoleWord(kind);
                float sw = 62; Text(score, right - sw, y, sw, Line, Ink(Mid), TextAlignmentOptions.MidlineRight);
                float pw = side.Length > 0 ? Mathf.Min(128, Measure(side, 31) + 6) : 0; Text(side, right - sw - 6 - pw, y + 1, pw, 31, Ink(kind == "guest" ? Mid : Warm), TextAlignmentOptions.MidlineRight, 0, false, 21);
                float x = Edge + 28, room = right - sw - 14 - pw - x; if (EveningAsk.Star == actor) { Star(x + 13, y + 17, 14, Ink(Warm)); x += 32; room -= 32; }
                string you = actor == me ? " (" + L.T("вы") + ")" : ""; float yw = you.Length > 0 ? Measure(you, Line) + 2 : 0; string name = NameOf(row); float nw = Mathf.Min(room - yw, Measure(name, Line) + 3);
                var c = Ink(actor == me ? Cool : kind != "guest" ? Warm : on ? Lit : Mid); Text(name, x, y, nw, Line, c); if (yw > 0) Text(you, x + nw, y, yw, Line, c);
            }
            if (more) { float h = Row * Lines - 4, w = Mathf.Max(22, h * Lines / count); Plate(Wide - Edge - 5, Top, 6, h, Bar); Plate(Wide - Edge - 5, Top + (h - w) * first / Mathf.Max(1, count - Lines), 6, w, Lit); }
            // Under the list, always at the same place: the picked one, and what may be done.
            Plate(Edge - 8, Panel, Wide - (Edge - 8) * 2, 2, Dim); float py = Panel + 5; float half = (Wide - Edge * 2) / 2;
            Text(at == 0 ? "" : at + L.T(" из ") + all.Count, Wide - Edge - 110, py, 110, 30, Mid, TextAlignmentOptions.MidlineRight, 0, false, 22);
            if (at == 0)
            {
                Text(L.T("Кого ищете?"), Edge, py, 320, Line, Lit); Text(Pad.On ? L.T("крестовина: выбрать гостя") : L.T("колесо: выбрать гостя"), Edge, py + 35, Wide - Edge * 2, 32, Mid, TextAlignmentOptions.MidlineLeft, 0, false, 24);
                if (EveningAsk.Supported && Hosting) Act(2, L.T("позвать всех ко мне"), 0, py + 70, half * 2, EveningAsk.CallWait(0));
            }
            else
            {
                var row = all[at - 1]; string kind = RoleOf(row); int team = PlayerList.TeamOf(teams, Picked); var title = Titles.Of(Picked);
                var words = new List<string>(); string place = PlaceOf(row); if (place.Length > 0) words.Add(place); if (kind != "guest") words.Add(RoleWord(kind)); if (team != 0) words.Add(PlayerList.TeamLabel(teams, team)); if (title != null) words.Add("«" + title.Text + "»");
                Text(NameOf(row) + (words.Count > 0 ? " · " + string.Join(" · ", words) : ""), Edge, py, Wide - Edge * 2 - 114, 32, Lit, TextAlignmentOptions.MidlineLeft, 0, false, 24);
                if (Picked == me) Text(L.T("это вы: друзья видят вас в этом списке"), Edge, py + 38, Wide - Edge * 2, 32, Mid, TextAlignmentOptions.MidlineLeft, 0, false, 22);
                else
                {
                    bool led = EveningTrail.On && EveningTrail.Goal == Picked, quiet = PartyGame.Running;
                    bool atBars = Prison.AtTheBars, shut = Prison.Visitable(Picked);
                    Act(1, atBars ? L.T("вернуться") : led ? L.T("погасить след") : shut ? L.T("навестить") : L.T("найти"), 0, py + 35, half, 0, quiet && !atBars);
                    if (EveningAsk.Supported)
                    {
                        Act(2, L.T("позвать"), half, py + 35, half, EveningAsk.CallWait(Picked), quiet);
                        Act(3, EveningAsk.Star == Picked ? L.T("забрать звезду") : L.T("дать звезду"), 0, py + 70, half, 0, EveningAsk.Result != null);
                        if (EveningAsk.HasCalled(Picked)) Act(4, EveningAsk.Muted(Picked) ? L.T("снова слышать") : L.T("не слышать"), half, py + 70, half);
                    }
                }
            }
            if (Answered()) return;
            if (EveningTrail.Thinking) Footer(L.T("Ищу дорогу…"), Mid);
            else if (EveningTrail.On) Footer(L.T("Идите по огонькам: ") + Mathf.RoundToInt(EveningTrail.Length) + L.T(" м"), Warm);
            else if (PartyGame.Running) Footer(L.T("Идёт игра: искать и звать нельзя"), Mid);
            else if (EveningAsk.Caller != 0 && EveningAsk.Caller == Picked) Footer(L.T("Зовёт ") + EveningPlaces.Towards(EveningAsk.CallPlace) + ": " + Key(1), Warm, true);
            else if (EveningAsk.Result != null && Picked != 0) Footer(L.T("Звёзды уже подсчитаны"), Mid);
            else Footer((Pad.On ? "< >" : "Q") + ": " + L.T("другая страница"), Dim);
        }
        /// One thing to do: its key, the whole word beside it; dim, with the wait, while it cannot be done.
        void Act(int key, string word, float x, float y, float w, int wait = 0, bool off = false)
        {
            string cap = KeyOf(key); float kw = cap.Length > 1 ? 42 : 24; x += Edge; bool can = wait <= 0 && !off;
            Text(cap, x, y, kw, 34, can ? Cool : Dim, TextAlignmentOptions.MidlineLeft, 0, false, 24);
            Text(word + (wait > 0 ? " · " + wait + L.T(" с") : ""), x + kw + 9, y, w - kw - 14, 33, can ? Lit : Dim, TextAlignmentOptions.MidlineLeft, 0, false, 23);
        }
        static string RoleWord(string kind) => kind == "host" ? L.T("ведущий") : kind == "dj" ? L.T("диджей") : kind == "operator" ? L.T("оператор") : kind == "jury" ? L.T("жюри") : "";
        /// A five-pointed star (the stock face has none), drawn once.
        void Star(float x, float y, float r, Color c)
        {
            if (!star)
            {
                const int n = 96; var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Evening star", wrapMode = TextureWrapMode.Clamp }; var px = new Color32[n * n];
                for (int i = 0; i < px.Length; i++)
                {
                    float u = (i % n - n / 2f + .5f) / (n / 2f), v = (i / n - n / 2f + .5f) / (n / 2f), angle = Mathf.Atan2(u, v), part = Mathf.PI * 2 / 5, a = Mathf.Abs(Mathf.Repeat(angle + part / 2, part) - part / 2);
                    // The edge from a point (radius 1) to the notch beside it (.46).
                    var tip = new Vector2(1, 0); var notch = new Vector2(Mathf.Cos(part / 2), Mathf.Sin(part / 2)) * .46f; var p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Mathf.Sqrt(u * u + v * v); var e = notch - tip; var d = p - tip;
                    float inside = (e.x * d.y - e.y * d.x) / e.magnitude; px[i] = new Color(1, 1, 1, Mathf.Clamp01(.5f - inside * n / 2f * -1f));
                }
                tex.SetPixels32(px); tex.Apply(true, true); star = Sprite.Create(tex, new Rect(0, 0, n, n), Vector2.one * .5f); made.Add(tex); made.Add(star);
            }
            Plate(x - r, y - r, r * 2, r * 2, c).sprite = star;
        }
        Sprite star;
        static string Key(int n) => "<color=#" + ColorUtility.ToHtmlStringRGB(Cool) + ">" + KeyOf(n) + "</color>";
        static string KeyOf(int n) => Pad.On ? Pad.Word(n == 1 ? "rightTrigger" : n == 2 ? "leftTrigger" : n == 3 ? "rightShoulder" : "leftShoulder") : n == 1 ? "E" : n == 2 ? "R" : n == 3 ? "F" : "M";

        void Stage()
        {
            float y = Top; string who = null, what = L.T("Сцена пока свободна"); double at = 0, whole = 0; var ink = Lit;
            var run = Karaoke.Run; var play = ScreenConsole.Play; var queue = NativeCabaretClient.World?["screen"]?["queue"] as JArray;
            string TitleOf(int item) { var q = queue?.OfType<JObject>().FirstOrDefault(x => (int?)x["item"] == item); string t = (string)q?["title"]; return string.IsNullOrEmpty(t) ? L.T("видео") : t; }
            if (run != null)
            {
                who = Karaoke.Title(Karaoke.RunSong); what = (string)run["name"] + " · " + Karaoke.PhaseLabel(Karaoke.Phase);
                if (Karaoke.Phase == "singing") { whole = (double?)Karaoke.RunSong?["duration"] ?? 0; at = Karaoke.ResultAge; }
            }
            else if (play != null) { who = TitleOf((int?)play["item"] ?? 0); what = (bool?)play["playing"] == true ? L.T("на экране зала") : L.T("на экране · пауза"); at = ScreenConsole.Position(play); whole = (double?)play["duration"] ?? 0; }
            else
            {
                var dj = Rows().FirstOrDefault(r => RoleOf(r) == "dj");
                if (dj != null) { who = NameOf(dj); what = L.T("за пультом диджея"); }
            }
            const float tiny = 32; float full = Wide - Edge * 2; y += 4;
            if (who != null)
            {
                Text(L.T("СЕЙЧАС"), Edge, y, full, tiny, Mid); y += 38;
                var big = Text(who, Edge, y, full, Big, ink, TextAlignmentOptions.TopLeft, 112, true, 34); big.lineSpacing = -26; y += big.GetPreferredValues(who, full, 0).y > 80 && big.fontSize > 40 ? 112 : 70;
                Text(what, Edge, y, full, 40, Warm, TextAlignmentOptions.MidlineLeft, 0, false, 28); y += 48;
            }
            else { Text(what, Edge, y + 14, full, 48, Lit, TextAlignmentOptions.Midline, 0, false, 34); Text(L.T("Спойте первым: Esc, «Караоке»"), Edge, y + 76, full, 36, Mid, TextAlignmentOptions.Midline, 0, false, 26); y += 150; }
            if (whole > 0)
            {
                Plate(Edge, y + 4, full, 20, Bar * 1.5f); Plate(Edge, y + 4, full * Mathf.Clamp01((float)(at / whole)), 20, Lit); y += 28;
                Text(Karaoke.Clock(Math.Min(at, whole)), Edge, y, 150, tiny, Lit); Text(L.T("осталось ") + Karaoke.Clock(Math.Max(0, whole - at)), Edge, y, full, tiny, Mid, TextAlignmentOptions.MidlineRight); y += 42;
            }
            Plate(Edge, y, full, 2, Dim); y += 6;
            var asks = (Karaoke.State?["asks"] as JArray)?.OfType<JObject>().ToList() ?? new List<JObject>();
            string next, by = ""; if (asks.Count > 0) { next = Karaoke.Title(Karaoke.Song((int?)asks[0]["song"] ?? 0)); by = PlayerList.DisplayName(0, (string)asks[0]["name"]); }
            else { int item = ScreenConsole.NextItem; next = item != 0 ? TitleOf(item) : L.T("пока ничего"); }
            Text(L.T("ДАЛЬШЕ") + (by.Length > 0 ? " · " + by : ""), Edge, y, full, tiny, Mid); y += 36;
            Text(next, Edge, y, full, 42, Lit, TextAlignmentOptions.MidlineLeft, 0, false, 28);
            // Singers wait and a film as well: both are said (a song's own video in the queue is the song, not a film).
            int film = asks.Count > 0 ? ScreenConsole.NextItem : 0;
            if (film != 0 && !((Karaoke.State?["songs"] as JArray)?.Any(q => (int?)q["item"] == film) ?? false)) Text(L.T("на экран: ") + TitleOf(film), Edge, y + 48, full, 36, Mid, TextAlignmentOptions.MidlineLeft, 0, false, 26);
            int mine = asks.FindIndex(a => (int?)a["actor"] == CabaretNetwork.Actor);
            Footer(mine >= 0 ? L.T("Караоке: вы ") + (mine + 1) + L.T("-й из ") + asks.Count : asks.Count > 0 ? L.T("В очереди караоке: ") + asks.Count : L.T("Очередь караоке пуста"), mine >= 0 ? Warm : Dim);
        }

        void Poll()
        {
            var p = EveningAsk.Poll; float y = Top, full = Wide - Edge * 2;
            if (p == null) { Text(EveningAsk.Result != null ? L.T("Любимец вечера: ") + EveningAsk.Names(EveningAsk.Winners) : L.T("Ведущий пока ни о чём не спрашивает"), Edge, y + 40, full, 52, EveningAsk.Result != null ? Warm : Mid, TextAlignmentOptions.Midline, 220, true, 34); return; }
            var answers = EveningAsk.Answers(p); var votes = EveningAsk.Votes(p); int n = answers.Length; if (n == 0 || votes.Length != n) return;
            bool see = EveningAsk.Shares, over = EveningAsk.Over; int sum = votes.Sum(), all = Mathf.Max(1, sum), most = votes.Max(), my = EveningAsk.Mine;
            float line = Mathf.Min(66, (Foot - 10 - Top - 76) / n), room = Foot - 10 - line * n - y;
            // At the end the one with the most votes is on top.
            var rows = Enumerable.Range(0, n).ToArray(); if (over) rows = rows.OrderByDescending(i => votes[i]).ToArray();
            var ask = Text(Titles.Plain((string)p["text"]), Edge, y - 8, full, 50, Lit, TextAlignmentOptions.MidlineLeft, room + 8, true, 34); ask.lineSpacing = -28; y += room;
            foreach (int i in rows)
            {
                bool mine = my == i, won = over && votes[i] == most && sum > 0; float share = (float)votes[i] / all;
                Plate(Edge, y, full, line - 6, Bar); if (see) Plate(Edge, y, full * share, line - 6, won ? new Color(.46f, .25f, .06f) : new Color(.07f, .36f, .06f));
                if (Pad.On && i == answer && EveningAsk.MayVote) Plate(Edge - 12, y, 7, line - 6, Warm);
                float size = Mathf.Min(48, line * .8f), ty = y + (line - 6 - size * 1.1f) / 2; var c = mine ? Warm : Lit;
                if (won) Star(Edge + 24, y + (line - 6) / 2, 17, Warm); else Text((i + 1).ToString(), Edge + 7, ty, 34, size, mine ? Warm : EveningAsk.MayVote ? Cool : Mid, TextAlignmentOptions.Midline); Text(answers[i], Edge + 50, ty, full - 50 - (see ? 112 : 8), size, c, TextAlignmentOptions.MidlineLeft, 0, false, 32);
                if (see) Text(Mathf.RoundToInt(share * 100) + "%", Wide - Edge - 118, ty, 108, size, c, TextAlignmentOptions.MidlineRight);
                y += line;
            }
            string clock = Karaoke.Clock(Mathf.CeilToInt(EveningAsk.Left));
            if (over) Footer(L.T("Итог · голосов: ") + sum + (my >= 0 ? " · " + L.T("ваш: ") + answers[my] : ""), Warm);
            else if (!EveningAsk.MayVote) Footer(L.T("Ответили: ") + sum + " · " + L.T("осталось ") + clock, Mid);
            else if (my >= 0) Footer(L.T("Ваш ответ: ") + answers[my] + " · " + clock, Warm);
            else Footer((Pad.On ? KeyOf(1) : "1–" + n) + " " + L.T("ответить") + " · " + L.T("осталось ") + clock, Warm);
        }
    }
}
