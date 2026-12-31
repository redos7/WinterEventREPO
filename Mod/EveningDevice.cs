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
    internal sealed partial class EveningDevice : MonoBehaviour
    {
        internal enum Page { People, Stage, Poll, Bar }
        // Those that are there, in the order of the strip: the bar and the question may be missing.
        static bool There(Page p) => p == Page.Bar ? BarWorld.Supported : p != Page.Poll || EveningAsk.Supported;
        static Page PageAt(int i) => i < 2 ? (Page)i : i == 2 && BarWorld.Supported ? Page.Bar : Page.Poll;
        static int PlaceIn(Page p) => p == Page.Bar ? 2 : p == Page.Poll ? BarWorld.Supported ? 3 : 2 : (int)p;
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
        /// What of the game's own waits while the device is up; the pockets, the push and the wheel of faces among it.
        static readonly InputKey[] Off = { InputKey.Interact, InputKey.Tumble, InputKey.Inventory1, InputKey.Inventory2, InputKey.Inventory3, InputKey.PushPull, InputKey.Push, InputKey.Pull, InputKey.Rotate, InputKey.ExpressionWheel };
        /// What goes on whatever key it is on: one walks, talks and puts the device away. A page is not turned by a key that does one of these.
        static readonly InputKey[] Stays = { InputKey.Movement, InputKey.Jump, InputKey.Crouch, InputKey.Sprint, InputKey.Map, InputKey.PushToTalk, InputKey.ToggleMute, InputKey.Chat, InputKey.Menu, InputKey.Back };
        const string QKey = "<Keyboard>/q", EKey = "<Keyboard>/e", Mouse4 = "<Mouse>/backButton", Mouse5 = "<Mouse>/forwardButton", BumperL = "<Gamepad>/leftShoulder", BumperR = "<Gamepad>/rightShoulder";
        static readonly string[] Ours = { QKey, EKey, Mouse4, Mouse5, BumperL, BumperR, "<Keyboard>/r", "<Keyboard>/f", "<Keyboard>/m", "<Keyboard>/1", "<Keyboard>/2", "<Keyboard>/3", "<Keyboard>/4", "<Keyboard>/pageUp", "<Keyboard>/pageDown",
            "<Mouse>/leftButton", "<Mouse>/rightButton", "<Mouse>/middleButton", "<Gamepad>/buttonWest", "<Gamepad>/leftTrigger", "<Gamepad>/rightTrigger", "<Gamepad>/dpad/up", "<Gamepad>/dpad/down", "<Gamepad>/dpad/left", "<Gamepad>/dpad/right" };
        static readonly HarmonyLib.AccessTools.FieldRef<InputManager, Dictionary<InputKey, InputAction>> Actions = HarmonyLib.AccessTools.FieldRefAccess<InputManager, Dictionary<InputKey, InputAction>>("inputActions");
        static readonly HarmonyLib.AccessTools.FieldRef<PhysGrabber, bool> KeptInHand = HarmonyLib.AccessTools.FieldRefAccess<PhysGrabber, bool>("toggleGrab");
        static readonly List<InputKey> off = new(), rebound = new(); static readonly HashSet<string> taken = new();
        /// A guest may have put anything of the game's on our keys: looked up whenever the device comes out.
        static void Bindings()
        {
            rebound.Clear(); taken.Clear();
            foreach (var pair in Actions(InputManager.instance))
            {
                var key = pair.Key; if (key is InputKey.UINavigate or InputKey.UIClick or InputKey.UITabLeft or InputKey.UITabRight or InputKey.Scroll or InputKey.MouseInput or InputKey.MouseDelta or InputKey.Grab || Array.IndexOf(Off, key) >= 0) continue;
                foreach (var b in pair.Value.bindings)
                {
                    string path = b.effectivePath; if (string.IsNullOrEmpty(path) || Array.IndexOf(Ours, path) < 0) continue;
                    if (Array.IndexOf(Stays, key) >= 0) taken.Add(path); else if (!rebound.Contains(key)) rebound.Add(key);
                }
            }
        }
        /// The game's grab is HELD: switched off, it lets go of what is in the hand. So the button stays the game's while something is
        /// held by it (it is down then, and cannot be pressed); what stays in the hand by itself (grab as a switch, a thing just taken out) stays.
        static bool ByButton => PhysGrabber.instance && PhysGrabber.instance.grabbed && !KeptInHand(PhysGrabber.instance);
        static bool Down(InputKey key) => InputManager.instance.KeyHold(key, true);
        bool grabbing, turning, quiet;
        // The game counts this down in its fixed steps, before anybody asks for a key: a tenth of a second is over within one long frame, and Q,
        // which turns a page here, threw one down there. No frame counts for more than a third of a second.
        const float Longest = .4f;
        static readonly HarmonyLib.AccessTools.FieldRef<InputManager, float> OffFor = HarmonyLib.AccessTools.FieldRefAccess<InputManager, float>("disableControlsIncludeTimer");
        void Quiet(bool open)
        {
            if (open)
            {
                off.Clear(); off.AddRange(Off); off.AddRange(rebound); bool ours = !ByButton; if (ours) off.Add(InputKey.Grab); grabbing = ours && Down(InputKey.Grab); turning = Down(InputKey.Rotate);
                InputManager.instance.DisableControlsSpecific(.1f, off); OffFor(InputManager.instance) = Longest; quiet = true; return;
            }
            // Pressed here and still down when the device goes away: it takes and turns nothing until it is let go.
            grabbing = grabbing && Here && Down(InputKey.Grab); turning = turning && Here && Down(InputKey.Rotate);
            if (quiet) { quiet = false; OffFor(InputManager.instance) = Mathf.Min(OffFor(InputManager.instance), .02f); } if (!grabbing && !turning) return;
            off.Clear(); if (grabbing) off.Add(InputKey.Grab); if (turning) off.Add(InputKey.Rotate); InputManager.instance.DisableControlsSpecific(.1f, off);
        }
        static bool Free(string path) => !taken.Contains(path);
        /// The key at one end of the strip.
        static string TurnKey(int by)
        {
            if (Pad.On) return Free(by < 0 ? BumperL : BumperR) ? Pad.Word(by < 0 ? "leftShoulder" : "rightShoulder") : "";
            bool key = Free(by < 0 ? QKey : EKey) && (by < 0 || UseTurns), mouse = Free(by < 0 ? Mouse4 : Mouse5); return mouse && (ByMouse || !key) ? by < 0 ? Back4 : Ahead5 : key ? by < 0 ? "Q" : "E" : "";
        }
        /// Pages and sections were last turned with the mouse's side buttons (else with Q and E): the hints say so, here and on the
        /// host's desk, this evening and the next.
        internal static bool ByMouse
        {
            get => (byMouse ??= PlayerPrefs.GetInt(TurnedBy, 0)) == 1;
            set { if (ByMouse == value) return; byMouse = value ? 1 : 0; PlayerPrefs.SetInt(TurnedBy, byMouse.Value); }
        }
        static int? byMouse; const string TurnedBy = "StarlightCabaret.TurnedByMouse";
        string said = "", saidShort = ""; float saidAt = -100;
        void Say(string what, string shorter = "") { said = what; saidShort = shorter; saidAt = Now; painted = -1; }
        /// It cannot be done: the plate shakes, a small «no» of the menus, the reason in the last line.
        void No(int deed, string why) { Say(why); denied = deed; deniedAt = Now; pressed = 0; var mm = MenuManager.instance; if (mm) mm.MenuEffectClick(MenuManager.MenuClickEffectType.Deny, null, -1, Loud(mm.soundDeny) * NoLoud, true, false); }
        int denied; float deniedAt = -10; const float Shake = .3f, NoLoud = .5f;
        /// How far to the side the plate is just now.
        float Shaken(int deed) { float t = (Now - deniedAt) / Shake; return denied != deed || t < 0 || t >= 1 ? 0 : Mathf.Sin(t * Mathf.PI * 6) * 6 * (1 - t); }
        static float Now => Time.unscaledTime;
        static int Pages => 2 + (BarWorld.Supported ? 1 : 0) + (EveningAsk.Supported ? 1 : 0);
        bool wasOpen; int calledFor;
        void Awake() { Instance = this; }
        void OnDestroy() { PutAway(); Restore(); Clear(); if (Instance == this) Instance = null; }
        void Update()
        {
            bool open = Open; Held(open); if (Here) EveningAsk.Tick(open); Prepare();
            if (open && EveningAsk.Refused() is string why) No(why == L.T("Избранное уже подсчитано") ? 3 : 2, why);
            if (open && Prison.VisitRefused() is string shut) Say(shut);
            if (open) WishAnswers();
            if (open && !wasOpen) Bindings();
            if (open || grabbing || turning) Quiet(open);
            if (open && !wasOpen)
            {
                // What waits for me first: a question, then a call; else the page I left.
                Order(); bool call = !raised && EveningAsk.Caller != 0 && EveningAsk.Caller != calledFor; if (call) Picked = calledFor = EveningAsk.Caller;
                // (The notice of New Year is up: this key has asked for the way to the tree.)
                LightChosen(); if (raised) Shown = Page.Bar;
                else if (NewYearNight.Offers) { Picked = 0; Shown = Page.People; EveningTrail.To(EveningTrail.Tree); }
                else if (EveningAsk.Waiting) Shown = Page.Poll; else if (call) Shown = Page.People;
                else if (InTheBar) Shown = Page.Bar;
                else if (Shown == Page.Poll && EveningAsk.Poll == null && EveningAsk.Result == null) Shown = Page.People;
                said = ""; saidAt = -100;
                painted = -1;
            }
            wasOpen = open;
            if (open && !WorldKeys.Typing) Keys();
        }
        void Keys()
        {
            var k = Keyboard.current; var m = Mouse.current; var g = Pad.Device; int turn = 0, step = 0, act = 0; bool click = false;
            if (k != null)
            {
                if (k.qKey.wasPressedThisFrame && Free(QKey)) turn = -1; else if (k.eKey.wasPressedThisFrame && Free(EKey) && UseTurns) turn = 1; if (turn != 0) ByMouse = false;
                if (k.rKey.wasPressedThisFrame) { act = 2; click = ByButton; } else if (k.fKey.wasPressedThisFrame) act = 3; else if (k.mKey.wasPressedThisFrame) act = 4;
                var digits = new[] { k.digit1Key, k.digit2Key, k.digit3Key, k.digit4Key };
                for (int i = 0; i < 4; i++) if (digits[i].wasPressedThisFrame && EveningAsk.MayVote) { To(Page.Poll); EveningAsk.Vote(i); painted = -1; }
                if (k.pageDownKey.wasPressedThisFrame) step = Lines; else if (k.pageUpKey.wasPressedThisFrame) step = -Lines;
            }
            float wheel = Input.mouseScrollDelta.y; if (Mathf.Abs(wheel) < .01f && m != null) wheel = m.scroll.ReadValue().y;
            if (Mathf.Abs(wheel) > .01f && Now > nextStep) { step = wheel > 0 ? -1 : 1; if (m != null && m.middleButton.isPressed) step *= Lines; nextStep = Now + .03f; }
            if (m != null)
            {
                int side = m.backButton.wasPressedThisFrame && Free(Mouse4) ? -1 : m.forwardButton.wasPressedThisFrame && Free(Mouse5) ? 1 : 0; if (side != 0) { turn = side; ByMouse = true; }
                // The left finger calls, the right one finds (the game's own turning of a thing, on the right one, waits: so it finds whatever is held).
                if (m.leftButton.wasPressedThisFrame && !ByButton) { act = 2; click = true; } else if (m.rightButton.wasPressedThisFrame) act = 1;
            }
            if (g != null)
            {
                // The right thumb holds the game's own map button (B): the fingers turn and do, the left thumb picks.
                if (g.leftShoulder.wasPressedThisFrame && Free(BumperL)) turn = -1; else if (g.rightShoulder.wasPressedThisFrame && Free(BumperR)) turn = 1;
                int way = g.dpad.down.isPressed ? 1 : g.dpad.up.isPressed ? -1 : 0;
                if (way == 0) padHeld = 0; else if (g.dpad.down.wasPressedThisFrame || g.dpad.up.wasPressedThisFrame) { step = way; padHeld = Now + .38f; } else if (padHeld > 0 && Now > padHeld) { step = way; padHeld = Now + .09f; }
                if (g.rightTrigger.wasPressedThisFrame && !ByButton) { act = 1; click = true; } else if (g.buttonWest.wasPressedThisFrame && ByButton) { act = 1; click = true; } else if (g.leftTrigger.wasPressedThisFrame) act = 2; else if (g.dpad.right.wasPressedThisFrame) act = 3; else if (g.dpad.left.wasPressedThisFrame) act = 4;
            }
            bool use = UseActs && UsePressed; if (!There(Shown)) Shown = Page.People;
            if (turn != 0) { Turn(turn); wishing = false; }
            if (Shown == Page.Stage) { WishKeys(step, act); return; }
            if (Shown == Page.Bar) { BarKeys(step, turn == 0 && (use || act is 1 or 2)); return; }
            if (Shown == Page.Poll)
            {
                // A mouse has chosen nothing until its wheel has: the button alone answers no question by mistake. A pad begins at the first.
                int n = EveningAsk.Answers(EveningAsk.Poll).Length; if (answerOf != EveningAsk.PollN) { answerOf = EveningAsk.PollN; answer = -1; } if (answer < 0 && g != null || answer >= n) answer = 0;
                if (step != 0 && EveningAsk.MayVote) { int was = answer; answer = answer < 0 ? step > 0 ? 0 : n - 1 : Mathf.Clamp(answer + Math.Sign(step), 0, n - 1); painted = -1; if (answer != was) Sound(false); }
                if (click && answer >= 0 && EveningAsk.MayVote) { EveningAsk.Vote(answer); painted = -1; }
                return;
            }
            if (Shown != Page.People) return;
            if (step != 0) { var all = Rows(); int at = Picked == 0 ? 0 : all.FindIndex(r => (int)r["actor"] == Picked) + 1; at = Mathf.Clamp(at + step, 0, all.Count); int was = Picked; Picked = at == 0 ? 0 : (int)all[at - 1]["actor"]; painted = -1; if (Picked != was) Sound(false); }
            if (act == 0) return; pressed = act; pressedAt = Now; painted = -1;
            var row = Picked == 0 ? null : NativeCabaretClient.PlayerRow(Picked); string name = row == null ? "" : NameOf(row);
            if (Picked != 0 && row == null) { Picked = 0; return; }
            switch (act)
            {
                case 1:
                    if (Prison.AtTheBars) { Prison.Visit(0); Say(L.T("Возвращаемся")); break; }
                    if (EveningTrail.On && (Picked == 0 || EveningTrail.Goal == Picked || EveningTrail.Goal == EveningTrail.Tree)) { EveningTrail.Stop(""); Say(L.T("След погас")); break; }
                    if (Picked == 0) No(1, L.T("Сначала выберите гостя")); else if (Picked == CabaretNetwork.Actor) Myself();
                    else if (PartyGame.Running) No(1, L.T("Пока идёт игра, никого не ищут"));
                    else if (Prison.Visitable(Picked)) { Prison.Visit(Picked); Say(L.T("Идём к решётке: ") + name); }
                    // By one's own place alone, and at once; of the other one's place only the one sentence, after its while.
                    else if (EveningAsk.ShutHere is string here) No(1, EveningAsk.WhyNot(here, false));
                    else if (PrisonEscape.Secret(Picked)) Say(L.T("Беглеца ищите сами"));
                    else { sought = Picked; EveningTrail.To(Picked); saidAt = -100; painted = -1; }
                    break;
                case 2:
                    if (!EveningAsk.Supported) break;
                    if (Picked == 0 && !Hosting) No(2, L.T("Сначала выберите гостя"));   // everybody at once: the host only
                    else if (Picked == CabaretNetwork.Actor) Say(L.T("Это вы"));
                    else if ((bool?)StageRoles.Mine?["role"]?["hidden"] == true || StageRoles.Flying) No(2, L.T("Вас не видно: звать нельзя"));
                    else if (PartyGame.Running) No(2, L.T("Пока идёт игра, никого не зовут"));
                    else if (EveningAsk.ShutHere is string place) No(2, EveningAsk.WhyNot(place, true));
                    else if (EveningAsk.CallWait(Picked) is int left && left > 0) No(2, L.T("Позвать снова через ") + left + L.T(" с"));
                    else if (EveningAsk.Shut(Picked)) No(2, L.T("Сейчас не найти"));
                    else { EveningAsk.Call(Picked); if (Picked == 0) Say(L.T("Позвали всех")); else Say(name + L.T(" видит, что вы зовёте"), L.T("Позвали: ") + name); }
                    break;
                case 3:
                    if (!EveningAsk.Supported) break;
                    if (Picked == 0) Say(L.T("Сначала выберите гостя")); else if (Picked == CabaretNetwork.Actor) Say(L.T("Себя в избранное не добавить"));
                    else if (!EveningAsk.Give(Picked)) Say(L.T("Избранное уже подсчитано"));
                    else Say(EveningAsk.Star == 0 ? L.T("Убрано из избранного") : L.T("В избранном: ") + name);
                    break;
                case 4:
                    if (Picked != 0 && EveningAsk.Supported && EveningAsk.HasCalled(Picked)) Say(EveningAsk.Mute(Picked) ? L.T("Больше не слышно: ") + name : L.T("Снова слышно: ") + name);
                    break;
            }
        }
        /// (2.37) One's own line in the list: into prison of one's own accord, asked twice, and out again.
        float askedIn = -100; internal bool AskedIn => Now - askedIn < 4;
        void Myself()
        {
            if (!Prison.OwnKnown || Hosting) { Say(L.T("Это вы")); return; }
            if (Prison.Sits(CabaretNetwork.Actor)) { if (Prison.Own(CabaretNetwork.Actor)) { Prison.GoOut(); Say(L.T("Выходим на свободу")); } else No(1, L.T("Вас посадил ведущий: выпустит он или время")); return; }
            if (PartyGame.Running) { No(1, L.T("Сначала доиграйте")); return; }
            if (!AskedIn) { askedIn = Now; Say(L.T("Точно? Нажмите ещё раз. Выйти можно в любой момент")); return; }
            askedIn = -100; Prison.GoIn(); Say(L.T("Добро пожаловать за решётку"));
        }
        float nextStep, padHeld, nextSound; int answer = -1, answerOf, sought, pressed; float pressedAt = -10; const float Give = .13f; bool padWas;
        /// The menus' own two smallest sounds, quieter than there: a page, a guest.
        static readonly HarmonyLib.AccessTools.FieldRef<global::Sound, float> Loud = HarmonyLib.AccessTools.FieldRefAccess<global::Sound, float>("VolumeDefault");
        void Sound(bool page)
        {
            var mm = MenuManager.instance; if (!mm || Now < nextSound) return; nextSound = Now + .045f;
            if (page) mm.MenuEffectClick(MenuManager.MenuClickEffectType.Tick, null, -1, Loud(mm.soundTick) * PageLoud, true, false); else mm.MenuEffectHover(-1, Loud(mm.soundHover) * GuestLoud);
        }
        const float PageLoud = .6f, GuestLoud = .4f;

        // ---- a page turned: the strip goes round, the lit plate and the pages move together
        const float Slide = .15f; float at, from, to, begun = -10; bool moved;
        /// A second press goes on from where the first has got to.
        void Turn(int by) { from = at; to += by; begun = Now; Shown = On(to); painted = -1; Sound(true); }
        void To(Page page) { int by = PlaceIn(page) - PlaceIn(Shown), n = Pages; if (by == 0) return; if (by > n / 2) by -= n; else if (by < -(n / 2)) by += n; Turn(by); }
        static Page On(float where) => PageAt(Mathf.RoundToInt(Mathf.Repeat(Mathf.Round(where), Pages)) % Pages);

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

        // ---- the screen: our texture on the stock screen's own material (what stands on it: EveningScreen.cs)
        Camera eye; RenderTexture glass; Canvas canvas; EveningInk ink; EveningSheet bands, strip, last; readonly EveningSheet[] pages = new EveningSheet[4]; readonly float[] written = { -1, -1, -1, -1 };
        MeshRenderer panel; Material was, ours; int High = 512; float painted = -1;
        readonly List<UnityEngine.Object> made = new();

        void LateUpdate()
        {
            if (!Open) { if (panel && !Here) Restore(); if (Here) Folding(); return; }
            Lower();
            try
            {
                Fit(); if (padWas != Pad.On) { padWas = Pad.On; painted = -1; }
                // A plate that shakes is drawn every frame, for a moment.
                if (denied != 0) { painted = -1; if (Now - deniedAt >= Shake) denied = 0; }
                // A plate that gave way comes back.
                if (pressed != 0 && Now - pressedAt >= Give) { pressed = 0; painted = -1; }
                // Put on another page by something else than a key (the device came out, a question is asked): there at once.
                if (On(to) != Shown || Now < begun) { at = from = to = PlaceIn(Shown); begun = -10; painted = -1; }
                float t = Mathf.Clamp01((Now - begun) / Slide); at = t >= 1 ? to : Mathf.Lerp(from, to, 1 - (1 - t) * (1 - t) * (1 - t)); if (at == to) at = from = to = PlaceIn(Shown);
                bool moves = at != to, whole = painted < 0 || Now - painted > .2f; if (whole || moves || moved) Paint(whole); moved = moves;
            }
            catch (Exception e) { if (Now > complain) { complain = Now + 10; Debug.LogWarning("[Starlight Cabaret] Evening device: " + e); } }
            // The map itself is not drawn meanwhile: nobody sees it.
            if (Map.Instance && Map.Instance.ActiveParent && Map.Instance.ActiveParent.activeSelf) Map.Instance.ActiveParent.SetActive(false);
        }
        float complain, low;
        /// A prisoner's train with the time left stands at the top of the picture: the device is held lower, below it. The stock
        /// tool puts itself back at its place every frame, so only what is moved here is off it.
        void Lower()
        {
            var cam = Camera.main; Aside(cam); low = Mathf.MoveTowards(low, EveningAsk.Shut(CabaretNetwork.Actor) ? 1 : 0, Time.deltaTime * 3); if (low <= 0 || !cam) return;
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
            var root = (RectTransform)canvas.transform; root.SetParent(go.transform, false); root.sizeDelta = new Vector2(Wide, High); root.localPosition = Vector3.zero;
            ink = new EveningInk(Face(), root, layer);
            bands = new EveningSheet(ink, "Bands", root, Wide, High); for (int i = 0; i < pages.Length; i++) pages[i] = new EveningSheet(ink, ((Page)i).ToString(), root, Wide, High);
            strip = new EveningSheet(ink, "Strip", root, Wide, High); last = new EveningSheet(ink, "Last line", root, Wide, High);
        }

        /// One face for every letter and digit. The game's own (Teko) has no Russian: its words come from another face (Oswald), its Latin
        /// letters and digits from Teko, and the two stand side by side uneven. So the narrow bold the mod's enamel signs are written in,
        /// which has the whole alphabet; the game's own if that one cannot be made.
        internal static bool OwnFace = true;
        internal static TMP_FontAsset Face()
        {
            var own = OwnFace ? FestiveLettering.Face(Treatment.Waymark) : null; if (own) return own;
            var sample = LevelUI.instance ? LevelUI.instance.GetComponentInChildren<TextMeshProUGUI>(true) : null;
            if (!sample) sample = Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().First(t => t && t.font);
            return DjHud.Alphabet(sample.font);
        }
        /// All that the first look at the device would wait for is made ahead, once one is in the event: the letters, a few a frame, the
        /// shapes, one a frame, then the picture itself, drawn once unseen.
        bool ready;
        void Prepare() { if (ready || !Here || !MapToolController.instance || !LevelGenerator.Instance || !LevelGenerator.Instance.Generated) return; ready = true; StartCoroutine(MakeAhead()); }
        System.Collections.IEnumerator MakeAhead()
        {
            yield return FestiveLettering.WarmLetters(Treatment.Waymark, "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя", "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 «»·…—–-.,:;!?()%/\"'№+"); // loc:keep (the letters themselves)
            foreach (var _ in EveningInk.All()) yield return null; if (BarWorld.Supported) { BarHud.Ahead(); yield return null; }
            if (Open || canvas || !MapToolController.instance) yield break;
            try { var map = MapToolController.instance.DisplayMesh.sharedMaterial.mainTexture; if (map) High = Mathf.RoundToInt(Wide * (float)map.height / map.width); Build(); }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Evening device, ahead: " + e.Message); yield break; }
            for (int i = 0; i < Pages && !Open; i++) { yield return null; if (Open) yield break; at = from = to = i; try { Paint(true); } catch (Exception) { } }
            if (!Open) at = from = to = PlaceIn(Shown); painted = -1;
        }

        // ---- the picture: written anew five times a second; while a page is turned it is drawn every frame, and the pages only move
        /// For the checks: how many drawings of each kind, what they cost in all and at worst (milliseconds of this thread).
        internal static readonly int[] Drawn = new int[2]; internal static readonly double[] Cost = new double[2], Worst = new double[2]; static readonly System.Diagnostics.Stopwatch clock = new();
        void Paint(bool whole)
        {
            clock.Restart(); if (whole) { painted = Now; bands.Begin(); Bands(bands); bands.End(); last.Begin(); LastLine(last, On(at)); last.End(); }
            else if (On(at) != lastOf) { last.Begin(); LastLine(last, On(at)); last.End(); }
            lastOf = On(at); strip.Begin(); Strip(strip, at); strip.End();
            int n = Pages, left = Mathf.FloorToInt(at), right = Mathf.CeilToInt(at);
            for (int i = 0; i < pages.Length; i++)
            {
                int place = There((Page)i) ? PlaceIn((Page)i) : -1; bool l = (int)Mathf.Repeat(left, n) == place, r = (int)Mathf.Repeat(right, n) == place; pages[i].Show(l || r); if (!l && !r) continue; pages[i].Move(((l ? left : right) - at) * Wide);
                if (!whole && written[i] >= 0 && Now - written[i] < .25f) continue;
                written[i] = Now; pages[i].Begin(); if (i == 0) People(pages[i]); else if (i == 1) Stage(pages[i]); else if (i == 2) Poll(pages[i]); else Drinking(pages[i]); pages[i].End();
            }
            Canvas.ForceUpdateCanvases(); eye.Render();
            double ms = clock.Elapsed.TotalMilliseconds; int kind = whole ? 0 : 1; Drawn[kind]++; Cost[kind] += ms; if (ms > Worst[kind]) Worst[kind] = ms;
        }
        Page lastOf;
    }
}
