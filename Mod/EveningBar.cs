using UnityEngine;

namespace StarlightCabaret
{
    /// (2.37, owner: «выбор коктейлей для бармена и гостей в tab») The bar's page on the device in the hand: a short list that rolls, one line lit; what it is made of is drawn beside the device, where the
    /// bartender's panel stands (BarHud.cs). The bartender chooses here, wherever he is; the chosen one stays with him and is begun with the use key behind the counter (BarMix.cs). A guest only reads:
    /// what he would like he tells the bartender. At the counter the use key brings the device out by itself, open on this page.
    internal sealed partial class EveningDevice
    {
        // ---- out without its own key
        static bool raised; bool lowering, untoggle; float raisedAt; Vector3 raisedFrom;
        static readonly HarmonyLib.AccessTools.FieldRef<MapToolController, bool> Toggled = HarmonyLib.AccessTools.FieldRefAccess<MapToolController, bool>("mapToggled");
        static readonly HarmonyLib.AccessTools.FieldRef<Map, bool> AsIfHeld = HarmonyLib.AccessTools.FieldRefAccess<Map, bool>("debugActive");
        /// The stock device has a switch for «as if its key were held»: hand, motion and sounds are its own.
        internal static void Raise()
        {
            if (raised || !Here || !Instance || Open || !Map.Instance || !BarWorld.Supported) return; var me = Instance; raised = true; me.lowering = false; me.raisedAt = Now; me.raisedFrom = Camera.main ? Camera.main.transform.position : default; Shown = Page.Bar; AsIfHeld(Map.Instance) = true;
        }
        /// (And it no longer means to go down: left standing, that word kept every later choice on the bar's page from being taken. RED, 31 Dec.)
        static void PutAway() { raised = false; if (Instance) Instance.lowering = false; if (Map.Instance) AsIfHeld(Map.Instance) = false; }
        /// The use key puts it away and does the next thing as well: so it goes down when the fingers have let go.
        static bool Fingers { get { var m = UnityEngine.InputSystem.Mouse.current; var g = Pad.Device; return Input.GetKey(CabaretPlugin.UseKey) || m != null && (m.leftButton.isPressed || m.rightButton.isPressed) || g != null && (g.buttonWest.isPressed || g.rightTrigger.isPressed || g.leftTrigger.isPressed); } }
        void Held(bool open)
        {
            if (untoggle) { untoggle = false; if (MapToolController.instance) Toggled(MapToolController.instance) = false; } if (!raised) return; if (!Here) { PutAway(); return; }
            // Its own key, a menu, a run (the stock device goes down by itself then), a walk away.
            if (SemiFunc.InputDown(InputKey.Map)) { PutAway(); untoggle = InputManager.instance.InputToggleGet(InputKey.Map); return; }
            if (!WorldKeys.Locked || !open && Now - raisedAt > .8f || BarMix.Mixing || Camera.main && (Camera.main.transform.position - raisedFrom).sqrMagnitude > 1.5f * 1.5f) lowering = true; if (lowering && !Fingers) PutAway();
        }
        /// The use key as it is, whoever has it.
        internal static bool UseDown => Input.GetKey(CabaretPlugin.UseKey) || Pad.Device is { } g && g.buttonWest.isPressed;
        /// On this page, brought out by the use key, that key does what the page is for; else it turns the pages, as everywhere on the device.
        static bool UseActs => raised && Shown == Page.Bar; static bool UseTurns => !(UseActs && CabaretPlugin.UseKey == KeyCode.E);
        static bool UsePressed => Input.GetKeyDown(CabaretPlugin.UseKey) || Pad.Device is { } g && g.buttonWest.wasPressedThisFrame;
        static string ActKey => !UseActs ? KeyOf(Pad.On ? 1 : 2) : Pad.On ? Pad.Word("buttonWest") : CabaretPlugin.UseKey.ToString();

        // ---- the list
        /// Under the cocktails a guest finds one line more: a coin for the bartender, as long as there is one.
        static bool Tips => !BarWorld.Mine && BarWorld.Manned; static bool Tipping => Tips && Drink == TowerLine;
        /// The line that is lit: one of the cocktails, or the tower (the bartender's, while it is still to be built).
        internal static int Drink { get; private set; } internal const int TowerLine = CocktailLook.Count; int firstDrink;
        static int Drinks => BarWorld.Mine && BarWorld.State?["tower"] is not Newtonsoft.Json.Linq.JArray || Tips ? CocktailLook.Count + 1 : CocktailLook.Count;
        internal static bool InTheBar => BarWorld.Supported && GoodsStage.Instance && GoodsStage.Instance.Pose(CabaretNetwork.Actor, out var h) && StarlightCabaret.Bar.Within(h.Neck - CabaretPlugin.Origin);
        static void LightChosen() { if (BarMix.Chosen != 0) Drink = BarMix.Chosen - CocktailLook.First; }
        void BarKeys(int step, bool go)
        {
            int n = Drinks, was = Drink; Drink = Mathf.Clamp(Drink + step, 0, n - 1); if (was != Drink) { painted = -1; Sound(false); } if (!go || raised && lowering) return;
            if (Tipping) { pressed = 1; pressedAt = Now; painted = -1; if (!InTheBar) { No(1, L.T("Подойдите к бару")); return; } BarWorld.Tip(); Sound(true); return; }
            if (!BarMix.MayChoose)
            {
                // A guest puts a star to what he would like, or takes it back; the bartender finds it in his own list.
                if (!BarWorld.Manned) { if (raised) lowering = true; return; } int want = CocktailLook.First + Drink; bool mine = BarWorld.Asked == want; pressed = 1; pressedAt = Now; painted = -1; if (!mine && !InTheBar) { No(1, L.T("Подойдите к бару")); return; }
                if (mine) BarWorld.Unorder(); else BarWorld.Order(want); Sound(true); Say(mine ? L.T("Заказ снят") : L.T("Заказано: ") + Goods.Name(want), mine ? L.T("Заказ снят") : L.T("Заказано")); if (!mine) lowering = raised; return;
            }
            pressed = 1; pressedAt = Now; painted = -1;
            if (Drink == TowerLine) { if (!BarMix.StandsBehind) { No(1, L.T("Встаньте за стойку")); return; } BarWorld.BuildTower(); Sound(true); lowering = raised; return; }
            int kind = CocktailLook.First + Drink; bool back = BarMix.Chosen == kind; BarMix.Chosen = back ? 0 : kind; Sound(true); Say(back ? L.T("Выбор убран") : L.T("Выбрано: ") + Goods.Name(kind), L.T("Выбрано")); if (!back) lowering = raised;
        }
        const int Shelf = 6; const float ShelfHigh = 41, GlassHigh = 37, GlassWide = GlassHigh * 112 / 124;
        void Drinking(EveningSheet s)
        {
            int n = Drinks; Drink = Mathf.Clamp(Drink, 0, n - 1); firstDrink = Mathf.Clamp(firstDrink, Mathf.Max(0, Drink - Shelf + 2), Mathf.Max(0, Drink - 1)); firstDrink = Mathf.Clamp(firstDrink, 0, n - Shelf); const float right = Wide - Edge - 16;
            for (int i = 0; i < Shelf; i++)
            {
                int d = firstDrink + i; float y = Top + i * ShelfHigh, mid = y + ShelfHigh / 2 - 1; bool on = d == Drink, chosen = d < TowerLine && BarMix.Chosen == CocktailLook.First + d;
                if (on) { s.Plate(Side, y, right - Side + 8, ShelfHigh - 2, Chosen); s.Plate(Side, y, 5, ShelfHigh - 2, Lit); }
                if (d == TowerLine && Tips) s.Star(Edge + 2 + GlassWide / 2, mid, 13, Warm); else Glass(s, d == TowerLine ? 0 : d, Edge + 2, y + 1, on ? Lit : Mid); float x = Edge + GlassWide + 14; s.Text(d == TowerLine ? Tips ? L.T("Оставить на чай") : L.T("Башня бокалов") : Goods.Name(CocktailLook.First + d), x, mid, right - x - (chosen ? 24 : 0) - Starred(d) * 25, 32, chosen ? Warm : on ? Lit : Mid);
                // A star for everybody who waits for it: full while it is to be mixed, hollow when it stands ready. (More than three: one, and how many.)
                var (asked, ready) = d < TowerLine ? BarWorld.Waiting(CocktailLook.First + d) : (0, 0); int all = asked + ready, stars = Starred(d); if (all > 3) { s.Star(right - 12 - 50, mid, 11, Warm); s.Text("×" + all, right - 46, mid, 46, 28, Warm); } else for (int k = 0; k < stars; k++) s.Star(right - 12 - k * 25, mid, 11, Warm, k >= asked);
                if (chosen) s.Plate(right - 16 - stars * 25, mid - 5, 10, 10, Warm);
            }
            float h = ShelfHigh * Shelf - 4, w = h * Shelf / n; s.Plate(Wide - Edge - 5, Top, 6, h, Bar); s.Plate(Wide - Edge - 5, Top + (h - w) * firstDrink / (n - Shelf), 6, w, Lit);
            // What it does; then what one may do about it.
            float under = Top + ShelfHigh * Shelf + 3; s.Plate(Side, under, Full, 2, Dim); s.Lines(Tipping ? L.T("одна монета, и бармену приятно") : Drink == TowerLine ? L.T("тридцать бокалов для всего зала, раз за вечер") : Goods.Of(CocktailLook.First + Drink).Line, Edge, under + 4, Inner, 76, Words, Lit, TextAlignmentOptionsLeft, -26);
            const float high = 44; float at = Foot - high - 9;
            bool guest = !BarMix.MayChoose && !Tipping; if (guest && !BarWorld.Manned) { s.Lines(BarWorld.Open ? L.T("Встаньте за стойку") : L.T("Бармен скоро вернётся"), Side, at - 8, Full, 62, Words, Warm, Middle, -26); return; }
            bool tower = Drink == TowerLine, marked = !tower && (guest ? BarWorld.Asked : BarMix.Chosen) == CocktailLook.First + Drink, off = Tipping || guest && !marked ? !InTheBar : tower && !BarMix.StandsBehind, give = pressed == 1 && Now - pressedAt < Give; float px = Side + Shaken(1); if (give) at += 2;
            var plate = marked ? Spent : off ? Bar : Chosen; s.Plate(px, at, Full, high, give ? Color.Lerp(plate, Lit, .25f) : plate); Hint(s, ActKey, px + 9, at + (high - KeyHigh) / 2, off ? Dim : Cool); s.Text(off ? Tipping || guest ? L.T("Подойдите к бару") : L.T("Встаньте за стойку") : Tipping ? L.T("Оставить монету") : guest ? marked ? L.T("Снять заказ") : L.T("Заказать") : tower ? L.T("Построить башню") : marked ? L.T("Убрать выбор") : L.T("Выбрать"), px + KeyWide + 24, at + high / 2, Full - KeyWide - 34, 32, marked ? Warm : off ? Dim : Lit);
        }
        static int Starred(int line) { if (line >= TowerLine) return 0; var (asked, ready) = BarWorld.Waiting(CocktailLook.First + line); return Mathf.Min(3, asked + ready); }
        const TMPro.TextAlignmentOptions TextAlignmentOptionsLeft = TMPro.TextAlignmentOptions.TopLeft;
        /// The cocktail's own glass with its drink, small.
        static void Glass(EveningSheet s, int vessel, float x, float y, Color lines)
        {
            for (int k = 0; k < 2; k++) { var body = BarHud.Small(vessel, 1 + k, out float from, out float to); if (!body) return; var c = BarHud.Drink(vessel, k); c.a = .9f; s.Picture(body, x, y + GlassHigh * (1 - to), GlassWide, GlassHigh * (to - from), c); }
            s.Picture(BarHud.Small(vessel, 0, out _, out _), x, y, GlassWide, GlassHigh, lines);
        }
        void BarLine(EveningSheet s)
        {
            if (Answered(s)) return; if (raised && !BarMix.MayChoose && !Tipping && !BarWorld.Manned) { Footer(s, L.T("закрыть"), Mid, ActKey); return; }
            Footer(s, Pad.On ? L.T("крестовина: листать") : L.T("колесо: листать"), Mid);
        }

        // ---- beside the panel
        float aside; internal static float Beside = .967f;
        static bool Visible => MapToolController.instance && MapToolController.instance.VisualTransform && MapToolController.instance.VisualTransform.gameObject.activeSelf;
        /// Folding away it goes from where it is, and comes out again where it will stand.
        void Folding() { if (Visible) Lower(); else aside = BarHud.Stands ? 1 : 0; }
        /// The panel stands at the right edge, always at the same place; the device's rim would lie under it, so the device is held a little to the left while the panel is there. (Both are measured in heights of the
        /// screen: the rim ends .407 from the middle, the panel begins .549 from the right edge. A wide screen has room for both.)
        void Aside(Camera cam)
        {
            aside = Mathf.MoveTowards(aside, BarHud.Stands ? 1 : 0, Time.deltaTime * 4); if (aside <= 0 || !cam) return; float over = Beside - cam.aspect / 2; if (over <= 0) return;
            var top = MapToolController.instance.transform.parent; float deep = Vector3.Dot((panel ? panel.bounds.center : top.position) - cam.transform.position, cam.transform.forward); if (deep > 0) top.position -= cam.transform.right * (over * aside * aside * (3 - 2 * aside) * 2 * deep * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad / 2));
        }
    }
}
