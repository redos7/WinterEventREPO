using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace StarlightCabaret
{
    // The keys for everything a guest has, one rule for all of it (RED, 30 Dec: one place, one way). A digit takes the thing of
    // that cell into the hand, the same digit puts it away. The use key tapped is one's own use of it; held it is the second
    // one: to the friend before one, else thrown, put on, set down. With empty hands it asks for a piece of a friend's.
    internal sealed partial class GoodsStage
    {
        internal const float Grace = .26f; const float Full = 1f, AskFar = 2.5f;
        float pressedAt = -1, heldFor, nextUse, nextBag; bool wasDown, lasting; int lastFrame = -9, friend; float friendLook; string friendName = "";
        /// For the checks: the use key as a check holds it down (null: the keyboard).
        internal static bool? Holding = null;
        internal static string LastHint = "";

        /// The guest one looks at from near, or 0.
        int Friend()
        {
            if (Time.unscaledTime < friendLook) return friend; friendLook = Time.unscaledTime + .08f; friend = 0;
            var cam = Camera.main; if (!cam) return 0; float best = .90f; var eye = cam.transform.position; var way = cam.transform.forward;
            foreach (var actor in guests.Keys)
            {
                if (actor == CabaretNetwork.Actor || !Pose(actor, out var h)) continue;
                var to = h.Mouth - h.Body * Vector3.up * .12f - eye; float far = to.magnitude; if (far > AskFar || far < .05f) continue;
                float look = Vector3.Dot(way, to / far) + (actor == friend ? .02f : 0); if (look > best) { best = look; friend = actor; }
            }
            if (friend != 0) { friendName = NativeCabaretClient.NameFor(friend) ?? ""; if (friendName.Length > 16) friendName = friendName.Substring(0, 15) + "…"; }
            return friend;
        }
        /// A friend stands before me whom I would treat.
        internal static bool Offering => Active && me.Friend() != 0;
        /// Who that is (0: nobody), where he has his mouth, and the hint that a held key gives him what one carries.
        internal static int Treats => Active ? me.Friend() : 0;
        internal static bool TreatsAt(out Vector3 mouth) { mouth = default; int who = Treats; if (who == 0 || !me.Pose(who, out var h)) return false; mouth = h.Mouth; return true; }
        internal static string TreatHint(KeyCode key, string offer) => key + L.T("   Удерживать — ") + char.ToLower(offer[0]) + offer.Substring(1) + ": " + me.friendName;
        static bool HandsBusy => NativeProps.InHand >= 0 || PhysGrabber.instance && PhysGrabber.instance.grabbed;

        /// The use key, if one of these has it. Called where the hall gives out that key (CabaretPlugin.cs).
        internal static bool Use(bool input, KeyCode key, out string hint)
        {
            hint = ""; if (!Active || !input || StageRoles.Flying || QuestRooms.PromptFrame >= Time.frameCount - 1) { if (me) me.LetGo(); return false; }
            bool mine = me.Own(key, out hint); LastHint = hint; return mine;
        }
        void LetGo() { if (lasting) Goods.Hold(false); lasting = false; pressedAt = -1; wasDown = Holding ?? Pad.KeyHeld(CabaretPlugin.UseKey); }
        /// What the hand has is still on its way out of a present (GreatTreePresents.cs): bar and hint say nothing of it before it can be seen.
        static bool Coming => Mine.Hand is { } h && h.From <= GreatTreePresents.From && me.Since(h.Since) < GreatTreePresents.Rises - .1f;
        bool Own(KeyCode key, out string hint)
        {
            hint = ""; if (Time.frameCount - lastFrame > 1) LetGo(); lastFrame = Time.frameCount; if (Coming) { LetGo(); return true; }
            var s = Mine.Hand; var kind = s != null ? Goods.Of(s.Kind) : null; int who = Friend(); string keyName = key.ToString(), away = kind != null ? Away(s.Kind) : "";
            bool down = !WorldKeys.Typing && (Holding ?? Pad.KeyHeld(key)), pressed = down && !wasDown, up = !down && wasDown; wasDown = down;
            if (kind == null)
            {
                if (lasting) LetGo(); pressedAt = -1; if (HandsBusy) return false;
                if (FestiveShop.OwnSpark)
                {
                    hint = keyName + "   " + L.T("Воткнуть горящий огонь") + Away(Classic.Sparkler); if (pressed && Time.unscaledTime >= nextUse) { nextUse = Time.unscaledTime + .35f; Goods.Plant(); } return true;
                }
                // Empty hands: a piece of a friend's, or of one's own necklace when one looks down at it.
                GoodsOne theirs = null; GoodsKind of = null; int owner = 0;
                if (who != 0) { var g = Has(who); foreach (var one in new[] { g.Hand }.Concat(g.Worn)) if (one != null && Goods.Of(one.Kind) is { } k && k.Beg(one) != null) { theirs = one; of = k; owner = who; break; } }
                else if (Camera.main && Camera.main.transform.forward.y < -.62f) foreach (var one in Mine.Worn) if (Goods.Of(one.Kind) is { } k && k.Beg(one) != null) { theirs = one; of = k; owner = CabaretNetwork.Actor; break; }
                if (theirs == null)
                {
                    foreach (var k in Goods.All)
                    {
                        if (k.Near(this) is not { } near) continue; hint = keyName + "   " + near;
                        if (pressed && Time.unscaledTime >= nextUse) { nextUse = Time.unscaledTime + .5f; k.DoNear(); } return true;
                    }
                    return false;
                }
                hint = keyName + "   " + of.Beg(theirs) + (owner == who ? L.T(" у ") + friendName : ""); if (pressed && Time.unscaledTime >= nextUse) { nextUse = Time.unscaledTime + .35f; Goods.Ask(owner, of.Kind); }
                return true;
            }
            string offer = who != 0 ? kind.Offer(s) : null; bool later = offer != null; string tap = later ? kind.Tap(s) : offer ?? kind.Tap(s), held = later ? char.ToLower(offer[0]) + offer.Substring(1) + ": " + friendName : kind.Hold(s) ?? (kind.Throws(s) ? L.T("бросить") : null); bool throws = !later && kind.Hold(s) == null && kind.Throws(s);
            var text = new StringBuilder(); if (tap == null && kind.Note(s) is { } note) text.Append(note); if (tap != null) text.Append(keyName).Append("   ").Append(tap); if (offer != null && !later) text.Append(": ").Append(friendName);
            if (held != null) { if (text.Length > 0) text.Append("   •   ").Append(L.T("удерживать — ")).Append(held); else text.Append(keyName).Append(L.T("   Удерживать — ")).Append(held); }
            hint = text.Append(away).ToString();
            if (pressed && Time.unscaledTime >= nextUse) { pressedAt = Time.unscaledTime; heldFor = 0; }
            // (A long frame counts as a short one: else a tap that fell into a hitch was a hold, and threw what one wanted to peel.)
            else if (pressedAt >= 0) heldFor += Mathf.Min(Time.unscaledDeltaTime, .1f);
            if (pressedAt < 0) return true;
            float age = heldFor;
            if (down)
            {
                if (age < Grace || held == null) { if (held == null && tap != null) { Tapped(who, offer != null && !later); } return true; }
                if (throws) { PropThrow.Strain(Mathf.Clamp01((age - Grace) / Full)); return true; }
                if (later) { Goods.Give(who); pressedAt = -1; nextUse = Time.unscaledTime + .6f; return true; }
                if (kind.HoldLasts) { if (!lasting) { lasting = true; Goods.Hold(true); } return true; }
                if (!kind.DoesHeld(s)) Goods.Hold(true); pressedAt = -1; nextUse = Time.unscaledTime + .6f; return true;
            }
            if (!up) { pressedAt = -1; return true; }
            if (lasting) { lasting = false; pressedAt = -1; Goods.Hold(false); return true; }
            if (age < Grace) { if (tap != null) Tapped(who, offer != null && !later); pressedAt = -1; return true; }
            if (throws) { PropThrow.Strain(0); Goods.Throw(Mathf.Clamp01((age - Grace) / Full), Camera.main ? Camera.main.transform.forward : Vector3.forward); nextUse = Time.unscaledTime + .5f; }
            pressedAt = -1; return true;
        }
        void Tapped(int who, bool offered) { pressedAt = -1; nextUse = Time.unscaledTime + .3f; if (offered) Goods.Give(who); else if (Mine.Hand is { } s && Goods.Of(s.Kind)?.Does(s) == true) { } else Goods.Use(); }

        // ---- the bar's keys
        /// What stands behind every hint of a thing in the hand: the digit that puts it away, in the same words for all.
        internal static string Away(int kind)
        {
            // (A cocktail's key changes how it is held: BarGlasses.cs. Held down it puts it away.)
            if (CocktailKind.Is(kind) && BarGlasses.Supported && (Pad.On ? BagBar.PadGlyph(kind) ?? Pad.Name(PadKey.Bag, true) : BagBar.DigitOf(kind)) is { Length: > 0 } cell) return "   •   " + cell + (BarGlasses.InMyHand == kind ? L.T("  В инвентарь") : L.T("  Взять рукой")) + (Pad.On ? "" : L.T(", держать — убрать"));
            if (Pad.On) return "   •   " + (BagBar.PadGlyph(kind) ?? Pad.Name(PadKey.Bag, true)) + L.T("  Убрать"); string digit = BagBar.DigitOf(kind); return digit.Length == 0 ? "" : "   •   " + digit + L.T("  Убрать");
        }
        /// The kind of what the grabber holds, if it can lie in the bag: a thing of the stall's or a cup. -1: something else, or nothing.
        internal static int Grabbed
        {
            get
            {
                int prop = NativeProps.InHand; if (prop < 0) return -1; var item = FestiveShop.WorldItem(prop); if (item != null) return Classic.OfProp((int)item["kind"]);
                int cup = CabaretDrinks.KindOfProp(prop); return cup < 0 ? BarGlasses.KindOfProp(prop) : Classic.Drink + cup;
            }
        }
        /// The same behind the hints of what is held with the grabber (a cup, a popper picked up).
        internal static string AwayGrabbed() => Active && Grabbed is var kind && kind >= 0 ? Away(kind) : "";

        /// Whether the digits are the bar's: not while a vote, a lens, the device on Tab or somebody's game has them.
        static bool Free => WorldKeys.Live && !EveningDevice.Open && !(Karaoke.CanVote && !Pad.On) && !Places.AtScope && !StageRoles.Flying && !SlotsTaken;
        // The game's own three are switched off by whoever needs them (the Mouse King's hands, a lens on a pad): so are ours.
        static readonly HarmonyLib.AccessTools.FieldRef<InputManager, List<InputKey>> OffList = HarmonyLib.AccessTools.FieldRefAccess<InputManager, List<InputKey>>("disableControlsIncludeList");
        static readonly HarmonyLib.AccessTools.FieldRef<InputManager, float> OffTimer = HarmonyLib.AccessTools.FieldRefAccess<InputManager, float>("disableControlsIncludeTimer");
        static bool SlotsTaken { get { var im = InputManager.instance; return !Pad.Layer && im && OffTimer(im) > 0 && OffList(im) is { } off && off.Contains(InputKey.Inventory1); } }
        static bool Here => !(MenuManager.instance && CurrentPage(MenuManager.instance)) && !SemiFunc.IsSpectating() && PlayerController.instance && PlayerController.instance.isActiveAndEnabled && PlayerAvatar.instance;

        /// For the checks: a digit pressed (0 the arrow), as if on the keyboard.
        internal static int Pressed = -1;
        static int Digit()
        {
            if (Pressed >= 0) { int d = Pressed; Pressed = -1; return d; }
            // (The first three by the game's own binding, whatever key a player has put them on, and by the pad's cross.)
            if (SemiFunc.InputDown(InputKey.Inventory1)) return 1; if (SemiFunc.InputDown(InputKey.Inventory2)) return 2; if (SemiFunc.InputDown(InputKey.Inventory3)) return 3;
            if (Pad.On) return -1; for (int d = 0; d <= 9; d++) if ((d == 0 || d > 3) && (Input.GetKeyDown(KeyCode.Alpha0 + d) || Input.GetKeyDown(KeyCode.Keypad0 + d))) return d; return -1;
        }
        /// For the checks: who has the digits now, in words; empty: the bar.
        internal static string Taken
        {
            get
            {
                var why = new List<string>(); var im = InputManager.instance; if (!WorldKeys.Live) why.Add("the cursor or a text"); if (EveningDevice.Open) why.Add("the device"); if (Karaoke.CanVote && !Pad.On) why.Add("a vote"); if (Places.AtScope) why.Add("a lens"); if (StageRoles.Flying) why.Add("flight");
                if (SlotsTaken) why.Add("slots off for " + OffTimer(im).ToString("0.00") + " s (" + string.Join(" ", OffList(im)) + ")"); if (MenuManager.instance && CurrentPage(MenuManager.instance)) why.Add("a menu page"); if (SemiFunc.IsSpectating()) why.Add("spectating"); if (!PlayerController.instance || !PlayerController.instance.isActiveAndEnabled || !PlayerAvatar.instance) why.Add("no player"); return string.Join(", ", why);
            }
        }
        int pageFor = -1;
        void Keys()
        {
            bool free = Free && Here; BagBar.DigitsFree = free || !WorldKeys.Live; if (!free) { Pressed = switching = -1; return; }
            // (The hint names the digit of the glass in the hand: one mixed or taken off the counter turns the bag to its page, or that digit would take what lies in the same place of the page shown.)
            int carried = BarGlasses.InMyHand is var glass && glass >= 0 ? glass : Mine.Hand?.Kind ?? -1; if (carried != pageFor && (!CocktailKind.Is(carried) || BagBar.DigitOf(carried).Length > 0)) { pageFor = carried; if (CocktailKind.Is(carried)) BagBar.ShowPageOf(carried); }
            if (Pad.On) Walk(); Switching(); int digit = Digit(); if (digit < 0 || Time.unscaledTime < nextBag) return; nextBag = Time.unscaledTime + .16f;
            if (digit == 0 && BagBar.Pages > 1) { BagBar.Turn(); return; }
            int kind = digit == 0 ? -1 : BagBar.KindOfDigit(digit); if (kind < 0) kind = Old(digit); lastDigit = !Pad.On && DigitHeld(digit) ? digit : -1; Press(kind, digit > 0); lastDigit = -1;
        }
        // ---- a cocktail: tapped, the key of its cell changes the glass of the world into the good in the hand and back; held down it puts it away
        const float PutsAway = .4f; int switching = -1, switchKind; float switchAt; bool switchOut;
        void Switch(int kind, bool real) { switching = lastDigit; switchKind = kind; switchAt = Time.unscaledTime; switchOut = real; if (!real || switching < 0) Goods.Glass(real); }
        void Switching()
        {
            if (switching < 0) return; bool down = DigitHeld(switching), mine = Mine.Hand?.Kind == switchKind || BarGlasses.InMyHand == switchKind; if (!mine && Time.unscaledTime - switchAt > 1.5f) { switching = -1; return; }
            if (down && Time.unscaledTime - switchAt < PutsAway) return;
            // (Into the hand it goes on letting go, so that a glass does not flash up only to be put away; out of the hand at once.)
            if (!down) { switching = -1; if (switchOut) Goods.Glass(true); return; }
            if (Mine.Hand?.Kind != switchKind) return; switching = -1; Goods.Stow();
        }
        int lastDigit = -1;
        static bool DigitHeld(int digit) => digit switch { 1 => SemiFunc.InputHold(InputKey.Inventory1), 2 => SemiFunc.InputHold(InputKey.Inventory2), 3 => SemiFunc.InputHold(InputKey.Inventory3), _ => Input.GetKey(KeyCode.Alpha0 + digit) || Input.GetKey(KeyCode.Keypad0 + digit) };
        /// The keys of the old bag still find their things while no cell has that digit (one evening's habit; the cells come first).
        internal static int Old(int digit)
        {
            int kind = digit == 5 ? Classic.Treat : digit == 0 ? Classic.Kit : digit >= 6 ? digit - 6 : -1; return kind >= 0 && Mine.Bag.ContainsKey(kind) ? kind : -1;
        }
        /// The cell of this kind was pressed (-1: an empty one). `cell`: a digit that may take what the grabber holds.
        internal void Press(int kind, bool cell = true)
        {
            int grabbed = Grabbed;
            if (grabbed >= 0)
            {
                if (NativeProps.Shared(NativeProps.InHand)) { FestiveShop.Say(L.T("Сначала остальные должны отпустить предмет")); return; }
                if (!cell && kind < 0) return; if (CocktailKind.Is(grabbed) && BarGlasses.Supported && (kind < 0 || kind == grabbed)) { BagBar.PutInto = kind < 0 ? BagBar.CellPressed : -1; Switch(grabbed, false); return; }
                Goods.Keep(); BagBar.PutInto = kind < 0 ? BagBar.CellPressed : -1; if (kind >= 0 && kind != grabbed) Goods.Take(kind); return;
            }
            if (kind < 0) return; if (HandsBusy) { FestiveShop.HandFull(); return; }
            if (Mine.Hand?.Kind == kind) { if (CocktailKind.Is(kind) && BarGlasses.Supported) Switch(kind, true); else Goods.Stow(); return; }
            if (kind == Classic.Sparkler && FestiveShop.OwnSpark && !Mine.Bag.ContainsKey(kind)) { Goods.Plant(); return; }
            if (!Mine.Bag.ContainsKey(kind) && !Mine.Worn.Any(w => w.Kind == kind)) return; BagBar.ShowPageOf(kind); Goods.Take(kind);
        }
        static readonly HarmonyLib.AccessTools.FieldRef<MenuManager, MenuPage> CurrentPage = HarmonyLib.AccessTools.FieldRefAccess<MenuManager, MenuPage>("currentMenuPage");

        // ---- on a gamepad: with the cross held down the bumpers walk the cells, over the page's edge as well, and one press takes
        void Walk()
        {
            if (Karaoke.CanVote) return; int by = Pad.Down(PadKey.BagNext) ? 1 : Pad.Down(PadKey.BagPrev) ? -1 : 0; if (by != 0) BagBar.Walk(by); if (!Pad.Down(PadKey.Bag)) return;
            int kind = BagBar.ChosenKind; if (Grabbed >= 0 && kind < 0) { Goods.Keep(); return; } if (kind >= 0) Press(kind);
        }
        /// For the pad's card: what the press would do. Null: nothing to take.
        internal static string PadSays
        {
            get
            {
                if (!Active) return null; int grabbed = Grabbed; if (grabbed >= 0) return L.T("Убрать: ") + Goods.Name(grabbed); int kind = BagBar.ChosenKind; if (kind < 0) return null;
                return (Mine.Hand?.Kind == kind ? L.T("Убрать: ") : L.T("Взять: ")) + Goods.Name(kind);
            }
        }

        internal static int HowMany(int kind) { var g = Mine; g.Bag.TryGetValue(kind, out var n); return n.all + (g.Hand?.Kind == kind ? 1 : 0); }
        /// What one has, for the bar: a cell a kind, the one in the hand and the one worn counted with it.
        internal static void Things(List<BagThing> into)
        {
            if (!Active) return; var g = Mine; int grabbed = Grabbed;
            foreach (var k in Goods.All)
            {
                bool some = g.Bag.TryGetValue(k.Kind, out var n), hand = g.Hand?.Kind == k.Kind && !Coming, worn = false, held = grabbed == k.Kind, burns = k.Kind == Classic.Sparkler && FestiveShop.OwnSpark; foreach (var w in g.Worn) worn |= w.Kind == k.Kind;
                if (some || hand || worn || held || burns) into.Add(new BagThing { Kind = k.Kind, Count = n.all + (hand ? 1 : 0) + (worn ? 1 : 0) + (held ? 1 : 0), Held = hand || held || burns, Worn = worn, Passing = held && !some && !hand && !worn });
            }
        }
    }
}
