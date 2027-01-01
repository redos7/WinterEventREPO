using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Bit = StarlightCabaret.GoodsStage.Bit;

namespace StarlightCabaret
{
    // The bar's cocktails as things of the world (2.38, RED: «коктейли надо чтобы можно было хватать просто рукой с физикой»): a glass is taken with the game's own grabber, carried, turned, // loc:keep
    // tilted till it pours, set down, thrown, drunk from, like the cups of the hall. The world has some blank ones (props of the kind `cocktail`) and says in `glasses` which of them
    // are out and what they are; here each gets its cylinder (NativeProps.Shape), its look (CocktailGlass) and what is in it (GlassFill). The key of its cell in the bag changes it
    // into a good in the hand, as cocktails were until 2.37 (CocktailGoods.cs), and back: GoodsKeys.cs.
    // A row: [prop, kind, which one, thousandths of a full glass, number, for whom it was made or 0, out since, made at, 1: slid along the counter, 0 or what it is mixed of: [[kind, hundredths]...]].
    internal static class BarGlasses
    {
        /// `OnPlace`: no farther from a place of the counter than this it stands on it (Server/src/bar_glasses.rs GLASS_ON_PLACE).
        internal const string Prop = "cocktail"; const float Size = CocktailGlass.Size, Near = 30, OnPlace = .13f;
        internal static bool Supported => NativeCabaretClient.Implements("glasses");
        sealed class One
        {
            internal int Index, Kind, Whom, Holder; internal uint Which; internal ulong Id, Out, Born; internal bool Slid, Seen, Shown; internal float Told; internal JArray Mix; internal CocktailGlass View; internal Light Glow; internal readonly GlassFill Fill = new();
            internal GlassShape Shape; internal DrinkPour Pour; internal Vector3 Middle, Rough, Smooth, Foot, Up; internal Quaternion Turn; internal bool Moved, Slides; internal float Spark, Steady = -9, Jolt; internal Color Colour;
        }
        static readonly Dictionary<int, One> all = new(); static readonly List<int> over = new(); static JToken read; static Transform root; static float errorSeen;
        internal static int Count { get { Read(); return all.Count; } }
        internal static void Clear() { foreach (var g in all.Values) g.View?.Drop(); all.Clear(); read = null; if (root) Object.Destroy(root.gameObject); root = null; mouth = 0; }

        // ---- what the world says
        static void Read()
        {
            var told = Supported ? NativeCabaretClient.World?["glasses"] : null; if (ReferenceEquals(told, read)) return; read = told; foreach (var g in all.Values) g.Seen = false;
            float now = Time.time, way = (NativeCabaretClient.Client?.LoadBalancingPeer?.RoundTripTime ?? 0) / 2000f + .03f;
            if (told is JArray rows) foreach (var r in rows)
            {
                if (r is not JArray a || a.Count < 10) continue; int prop = (int)a[0], kind = (int)a[1]; ulong id = (ulong)a[4]; if (!CocktailKind.Is(kind)) continue; float amount = (int)a[3] / 1000f;
                if (!all.TryGetValue(prop, out var g) || g.Id != id)
                {
                    g?.View?.Drop(); int n = kind - CocktailLook.First; all[prop] = g = new One { Index = prop, Id = id, Kind = kind, Which = (uint)a[2], Shape = CocktailLook.Glass(kind), Pour = DrinkPour.OfGlass(n), Told = amount }; g.Fill.Set(amount);
                }
                else if (g.Told != amount) { g.Told = amount; g.Fill.Told(amount, now, way); }
                g.Whom = (int)a[5]; g.Out = (ulong)a[6]; g.Born = (ulong)a[7]; bool slid = (int)a[8] == 1; g.Slides |= slid && !g.Slid; g.Slid = slid; g.Mix = a[9] as JArray; g.Colour = ColourOf(g); g.Seen = true;
            }
            over.Clear(); foreach (var g in all) if (!g.Value.Seen) over.Add(g.Key); foreach (int k in over) { all[k].View?.Drop(); all.Remove(k); }
        }
        /// Whether this blank is a glass now, and since which tick (its pose is that glass's from then on).
        internal static bool Out(int prop, out ulong since)
        {
            Read(); since = 0; if (!all.TryGetValue(prop, out var g)) return false; since = g.Out; var (half, radius) = g.Shape.Body(Size); NativeProps.Shape(prop, half, radius); return true;
        }
        internal static int KindOfProp(int prop) { Read(); return prop >= 0 && all.TryGetValue(prop, out var g) ? g.Kind : -1; }
        static One Own => NativeProps.InHand is var hand && hand >= 0 && all.TryGetValue(hand, out var g) ? g : null;
        /// The kind of the glass one holds with the grabber, or -1.
        internal static int InMyHand { get { Read(); return Own?.Kind ?? -1; } }
        /// Served and not yet with its guest: how many of this kind (`all`: everybody's, else one's own only).
        internal static int Ready(int kind, bool everybody) { Read(); int n = 0, me = CabaretNetwork.Actor; foreach (var g in all.Values) if (g.Kind == kind && g.Whom != 0 && (everybody || g.Whom == me)) n++; return n; }
        /// The glass that stands on this spot of the counter: for whom, and what it is.
        internal static bool Stands(Vector3 at, out int whom, out int kind)
        {
            whom = kind = 0; foreach (var g in all.Values) if (g.Shown && g.Holder == 0 && g.Up.y > .9f && Mathf.Abs(g.Foot.y - at.y) < .12f && new Vector2(g.Foot.x - at.x, g.Foot.z - at.z).sqrMagnitude < OnPlace * OnPlace) { whom = g.Whom; kind = g.Kind; return true; } return false;
        }

        /// Whether a glass takes this spot of the counter from another, standing or fallen over (as the world has it: bar_place_blocked). Not one in a hand.
        internal static bool Taken(Vector3 at)
        {
            foreach (var g in all.Values) { if (!g.Shown || g.Holder != 0) continue; var d = g.Foot + g.Up * g.Shape.Body(Size).half - at; if (d.y > -.05f && d.y < .4f && d.x * d.x + d.z * d.z < OnPlace * OnPlace) return true; } return false;
        }

        // ---- shown
        internal static void Tick(GoodsStage stage)
        {
            if (!Supported) { if (root || all.Count > 0) Clear(); return; } Read(); Refused(); Again(); var cam = Camera.main; if (!cam) return; if (!root) { root = new GameObject("Bar: glasses about").transform; root.SetParent(stage.transform, false); }
            var eye = cam.transform.position; float dt = Mathf.Min(Time.deltaTime, .05f), time = Time.time; if (all.Count > 0) CocktailGlass.Clock((float)(stage.Now % 3600));
            foreach (var g in all.Values)
            {
                bool there = NativeProps.Drawn(g.Index, out var at, out bool asleep, out int holder); float away = there ? (at.position - eye).magnitude : 99; there &= away < Near;
                if (!there) { if (g.Shown) { g.Shown = false; g.View?.Root.SetActive(false); } g.Moved = false; continue; }
                if (g.View == null) { g.View = new CocktailGlass(root, g.Kind, g.Which); g.Glow = CocktailView.Lamp(g.View); } if (!g.Shown) { g.Shown = true; g.View.Root.SetActive(true); g.Moved = false; }
                g.Holder = holder; g.Turn = at.rotation; g.Up = at.up; g.Foot = at.position - g.Up * g.Shape.Body(Size).half; if (holder != 0) g.Steady = time + 1.5f;
                Pushed(g, dt); Runs(g, dt, time); if (g.Fill.Sipped) { g.Fill.Sipped = false; Heard(stage, g, holder); }
                g.View.Frame(g.Foot, g.Turn, Mathf.Clamp01(g.Fill.Now), asleep && holder == 0 && g.Up.y > .98f, stage.Since(g.Born) + 8, dt, away, true);
                if (g.Glow) { g.Glow.intensity = CocktailView.Glows(g.Kind, stage.Since(g.Born)) * Mathf.Clamp01(g.Fill.Now); g.Glow.enabled = g.Fill.Now > 0; if (g.Glow.enabled) ShowTime.Ask(g.Glow, away); }
                if (g.Slides) { g.Slides = false; if (stage.Since(g.Out) < 1) stage.Sound("bar_slide", g.Foot, .32f, Random.Range(.96f, 1.05f)); }
                if (g.Kind == CocktailLook.Firebird && g.Fill.Now > .02f && stage.Since(g.Born) < 40 && away < 9 && (g.Spark -= dt) < 0) { g.Spark = .06f; stage.Throw(Bit.Spark, g.View.Spark, Vector3.up * .25f, .9f, 2, new Color32(255, 196, 96, 255), .006f, .35f); }
            }
            Mouth();
        }
        /// Somebody else has drunk of it: heard and seen at the mouth.
        static void Heard(GoodsStage stage, One g, int who)
        {
            if (who == 0 || who == CabaretNetwork.Actor) return; stage.Sound("bar_gulp", g.Foot, .30f, Random.Range(.94f, 1.07f)); if (g.Told <= GlassFill.Dregs) stage.Sound("bar_empty", g.Foot, .22f, Random.Range(.97f, 1.04f)); GoodsStage.Gape(who, .55f);
        }
        /// How hard the drink in it is pushed (DrinkLiquid.cs: two filters of 30 ms, so that a shaking picture pushes nothing).
        static void Pushed(One g, float dt)
        {
            var now = g.Foot + g.Up * (g.Shape.Level * Size); if (dt <= 0) return;
            if (!g.Moved || (now - g.Middle).sqrMagnitude > Mathf.Max(.0004f, 400 * dt * dt)) { g.Moved = true; g.Middle = now; g.Rough = g.Smooth = Vector3.zero; g.Jolt = 0; return; }
            var v = (now - g.Middle) / dt; float span = dt / .03f, keep = Mathf.Exp(-span); var before = g.Smooth; g.Smooth = v + (g.Smooth - v + (g.Rough - v) * span) * keep; g.Rough = v + (g.Rough - v) * keep; g.Middle = now; g.Jolt = (g.Smooth - before).magnitude / dt;
        }
        /// What stands over the lowest point of the lip runs off (pour.rs, the same rule).
        static void Runs(One g, float dt, float time)
        {
            float lean = Vector3.Angle(g.Up, Vector3.up) * Mathf.Deg2Rad, have = g.Fill.Now, runs = g.Pour.Runs(have, lean, dt); bool slops = runs <= 0 && time < g.Steady; if (slops) runs = Mathf.Min(have, g.Pour.Slops(have, g.Jolt) * dt);
            runs = g.Fill.Step(dt, time, runs); if (runs <= 0) return;
            var side = Vector3.ProjectOnPlane(Vector3.down, g.Up); side = side.sqrMagnitude > 1e-8f ? side.normalized : g.Turn * Vector3.right; float over = Mathf.Sqrt(Mathf.Clamp01(g.Pour.Flow(have, lean) * .45f));
            var lip = g.Foot + g.Up * (g.Shape.Top * Size) + side * (g.Shape.Inner[32] * Size); var pace = g.Smooth + (slops ? g.Up * .9f + side * .7f : (Vector3.down + side * .9f).normalized * (1.1f * (.25f + .75f * over)));
            CabaretDrinks.GlassRuns(g.Index, g.Holder, lip, pace, runs, runs * g.Pour.Full, g.Colour, dt, g.Up.y < .1f);
        }
        /// A stream that passes from `a` to `b` in a moment comes down in this glass (not `self`): its prop, or -1.
        internal static int Catch(int self, Vector3 a, Vector3 b)
        {
            foreach (var g in all.Values)
            {
                if (g.Index == self || !g.Shown || g.Up.y < .35f) continue; var opening = g.Foot + g.Up * (g.Shape.Top * Size); if ((opening - b).sqrMagnitude > .16f) continue;
                float above = Vector3.Dot(a - opening, g.Up), below = Vector3.Dot(b - opening, g.Up); if (above < 0 || below >= 0) continue; if ((Vector3.Lerp(a, b, above / (above - below)) - opening).magnitude <= g.Shape.Inner[32] * Size) return g.Index;
            }
            return -1;
        }
        /// So much (m³) comes in from elsewhere: where it lands and how full it is then. False: that glass is gone.
        internal static bool TakeIn(int prop, float volume, out Vector3 into, out float full)
        {
            into = default; full = -1; if (!all.TryGetValue(prop, out var g) || !g.Shown) return false; g.Fill.TakeIn(volume / g.Pour.Full); full = g.Fill.Now; into = g.Foot + g.Up * (g.Shape.Top * Size - .02f); return true;
        }
        /// The colour a cocktail runs in: of its two bottles, or a surprise's own.
        internal static Color Runny(int kind, uint which)
        {
            Color c; if (kind == CocktailLook.Surprise) c = Color.HSVToRGB(((int)which & 0xf0) / 255f, .72f, .95f); else { int n = kind - CocktailLook.First; c = (BarHud.Drink(n, 0) + BarHud.Drink(n, 1)) / 2; }
            c.a = kind is CocktailLook.SnowFire or CocktailLook.MoonMilk or CocktailLook.FiveMinutes ? 1 : .82f; return c;
        }
        static Color ColourOf(One g)
        {
            var own = Runny(g.Kind, g.Which); if (g.Mix == null) return own; var c = Color.clear; float sum = 0;
            foreach (var m in g.Mix) { int kind = (int)m[0], part = (int)m[1]; c += (kind == g.Kind ? own : CocktailKind.Is(kind) ? Runny(kind, 0) : CabaretDrinks.ColourOfKind(kind)) * part; sum += part; } return sum > 0 ? c / sum : own;
        }
        /// The world would not let one take it: somebody else's, still kept for him. The hand opens at once, with the words. Or all of them are out: the cocktail stays a good in the hand.
        static void Refused()
        {
            float at = NativeCabaretClient.LastErrorAt; if (at <= errorSeen) return; errorSeen = at; string why = NativeCabaretClient.LastError; if (why == "glasses_out") BagBar.Say(BarWorld.Refusal(why)); if (why == "goods_busy" && at - asked < 1) Later(); if (why != "kept_for_guest") return; BagBar.Say(BarWorld.Refusal(why)); var grabber = PhysGrabber.instance; if (grabber && grabber.grabbed && NativeProps.InHand < 0) grabber.ReleaseObject(-1, .5f);
        }

        // The key of the cell pressed while the cocktail is still on its way into the hand, or at the lips: the world takes no change then (`goods_busy`). The press is not lost and not passed over in
        // silence: it is said, and asked again until the movement is over (a gulp takes 1.3 s). Pressed anew, put away or taken otherwise meanwhile, it is forgotten.
        static float asked = -9, again = -1; static int tries, waitsFor;
        internal static void Asks() { asked = Time.unscaledTime; if (again < 0) { tries = 0; waitsFor = GoodsStage.InMyHand ?? 0; } again = -1; }
        static void Later() { if (tries++ == 0) BagBar.Say(L.T("Секунду: бокал ещё в движении")); if (tries <= 6) again = Time.unscaledTime + .3f; }
        static void Again()
        {
            if (again < 0 || Time.unscaledTime < again) return; bool still = CocktailKind.Is(waitsFor) && GoodsStage.InMyHand == waitsFor && NativeProps.InHand < 0; if (!still) { again = -1; tries = 0; return; }
            Goods.Glass(true);
        }

        // ---- the use key with one in the hand: a gulp; held, a throw; looking up, gulp after gulp (as with a cup: CabaretDrinks.Use)
        const float LooksUp = -14, Window = .45f, Raise = .95f; const float Part = 1f / CocktailKind.Gulps;
        static bool keyWas, toMouth, atIt, gulped; static float keyAt, nextGulp, mouthTill = -9, mouth; static int useFrame = -9; static ulong mouthOf;
        internal static bool Use(bool input, KeyCode key, out string hint)
        {
            hint = ""; Read(); var g = Own; if (g == null || !input) return false; if (Time.frameCount - useFrame > 1) keyWas = toMouth = atIt = false; useFrame = Time.frameCount;
            int left = Mathf.CeilToInt(g.Fill.Now * CocktailKind.Gulps - .12f); if (g.Fill.Now > GlassFill.Dregs) left = Mathf.Max(1, left); bool some = left > 0, down = PropThrow.Down(input, key), up = NativeCabaretClient.InputPitch < LooksUp; float now = Time.unscaledTime;
            if (down && !keyWas) { keyAt = now; toMouth = atIt = gulped = false; } float held = now - keyAt; if (down && !toMouth && up && some && held < Window) toMouth = true;
            if (down && toMouth && !atIt && held > .2f) atIt = true; if (down && atIt && some) { mouthTill = now + .3f; mouthOf = g.Id; if (now >= nextGulp && mouth > .8f) { gulped = true; Gulp(g); } }
            // (Let go before the glass had come to the mouth it is a gulp all the same.)
            bool tapped = !down && keyWas && toMouth && !gulped; keyWas = down; if (tapped && some && now >= nextGulp) { mouthTill = now + Raise; mouthOf = g.Id; Gulp(g); }
            string gulp = some ? key + "   " + L.T("Сделать глоток") + " (" + left + ")" : L.T("Пусто"), swing = "   •   " + L.T("удерживать — ");
            if (toMouth && (down || tapped)) { PropThrow.Leave(); if (!down) toMouth = false; hint = some ? gulp + swing + L.T("пить до дна") : gulp; return true; }
            toMouth = false; var gesture = PropThrow.Hand(input, key, some ? Window : 0); if (gesture == PropThrow.Gesture.Tap && some && now >= nextGulp) { mouthTill = now + Raise; mouthOf = g.Id; Gulp(g); }
            hint = gesture == PropThrow.Gesture.Gathering ? PropThrow.Gathering(key) : gulp + swing + (some ? L.T("бросить, глядя вверх — пить") : L.T("бросить")); return true;
        }
        static void Gulp(One g)
        {
            nextGulp = Time.unscaledTime + CocktailKind.GulpSeconds; g.Fill.Swallow(Part); BarWorld.Sip(); var stage = GoodsStage.Instance; if (!stage) return; stage.Sound("bar_gulp", g.Foot, .30f, Random.Range(.94f, 1.07f)); if (g.Fill.Now - Part < GlassFill.Dregs) stage.Sound("bar_empty", g.Foot, .22f, Random.Range(.97f, 1.04f));
        }
        /// How far the glass in the hand is drawn in from over the row on the counter (0 to 1: GlassHold.cs), and the word that one looks at a place there (BarMix.cs, every frame).
        internal static float Clears { get; private set; } static float overTill = -9;
        internal static void OverCounter() => overTill = Time.unscaledTime + .2f;
        /// The glass comes to the mouth and leans as far as what is in it allows, and goes down again (NativeProps.Pulling does the way). Here, not in Use: another key's hint may take that turn away in the middle of a gulp.
        static void Mouth()
        {
            var g = Own; Clears = g != null && FestiveShop.KeepsItself(g.Index) ? Mathf.MoveTowards(Clears, Time.unscaledTime < overTill ? 1 : 0, Time.unscaledDeltaTime * 8) : 0; if (g == null) { mouth = 0; return; } bool drinks = g.Id == mouthOf && Time.unscaledTime < mouthTill; float dt = Time.unscaledDeltaTime; mouth = Mathf.MoveTowards(mouth, drinks ? 1 : 0, dt * (drinks ? 2.8f : 2.6f));
            float tip = Mathf.Clamp(g.Pour.Lean(Mathf.Max(.02f, g.Fill.Now)) * Mathf.Rad2Deg - 2, 6, 82); NativeProps.AtMouth = mouth; NativeProps.MouthTip = Mathf.Lerp(NativeProps.MouthTip, drinks && mouth > .7f ? tip : 0, 1 - Mathf.Exp(-dt * 9));
        }
    }
}
