using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Bit = StarlightCabaret.GoodsStage.Bit;

namespace StarlightCabaret
{
    // The twelve cocktails as goods in a hand (Server/src/bar.rs; shapes and colours: CocktailShapes.cs). Nobody buys one and no host gives one:
    // they come from the hands of whoever mixes at the bar.
    internal sealed class CocktailKind : GoodsKind
    {
        internal const int Gulps = 6; internal const float GulpSeconds = 1.3f;
        internal static readonly string[] Names = { L.T("Полярная звезда"), L.T("Северное сияние"), L.T("Золотая полночь"), L.T("Огненный снег"), L.T("Снежная королева"), L.T("Жар-птица"), L.T("Туман над прудом"), L.T("Мандариновый джаз"), L.T("Лунное молоко"), L.T("Сюрприз бармена"), L.T("5 минуточек"), L.T("Приятная эротика") };
        static readonly string[] Lines =
        {
            L.T("звезда изо льда, дыхание искрится"), L.T("слои бродят, ленты света на плечах"), L.T("сусальное золото и пять последних ударов часов"), L.T("голубой огонёк на пене, один огненный выдох"), L.T("иней цветёт на бокале и на вас"),
            L.T("рассвет в бокале, искры на каждом шагу"), L.T("туман течёт через край и идёт за вами"), L.T("колотый лёд, шаги звучат как щётка по барабану"), L.T("рисунок на пене, десять секунд лунной походки"), L.T("что нальют, то и будет"), L.T("тихое «Z-z-z» и облачка, а потом будильник"),
            L.T("неоновые сердечки и лепестки, щёки горят"),
        };
        internal CocktailKind(int n) : base(CocktailLook.First + n, Names[n]) { }
        internal static bool Is(int kind) => kind >= CocktailLook.First && kind < CocktailLook.First + CocktailLook.Count;
        internal override string Line => Lines[Kind - CocktailLook.First];
        internal override string Tap(GoodsOne s) => L.T("Сделать глоток");
        internal override string Hold(GoodsOne s) => L.T("пить до дна");
        internal override bool HoldLasts => true;
        internal override string Offer(GoodsOne s) => L.T("Угостить коктейлем");
        internal override GoodsView View(GoodsStage stage, Transform parent, GoodsOne one) => new CocktailView(parent, Kind, one?.Which ?? 0);
        internal override Quaternion Portrait => Quaternion.Euler(-9, 24, 0);
        internal override GoodsOne Sample => new() { Kind = Kind, Uses = Gulps, Id = 1, Which = 3 << 8 | 1 };
    }

    /// Meshes and paints of the bar, made once and shared by all who hold one.
    internal static class CocktailArt
    {
        static Shader drink, mist, flame; static bool asked;
        static void Shaders() { if (asked) return; asked = true; FestiveShaders.Late("CabaretShaders.cocktail"); drink = FestiveShaders.Find("StarlightCabaret/Cocktail", null); mist = FestiveShaders.Find("StarlightCabaret/CocktailMist", null); flame = FestiveShaders.Find("StarlightCabaret/CocktailFlame", null); }
        /// Without our own shader (another renderer than the game's) the drink is a coloured body in the glass.
        internal static bool Clear { get { Shaders(); return drink; } }
        internal static Mesh Body(int kind, bool far) => GoodsArt.Mesh("cocktail " + kind + (far ? " far" : ""), () => CocktailLook.Glass(kind).Body(far ? 26 : 60, far ? 22 : 52));
        internal static Material Drink(int kind, int own, int stars)
        {
            // (A surprise has sixteen colours, the picture in the foam three.)
            own = kind == CocktailLook.Surprise ? own & 0xf0 : kind == CocktailLook.MoonMilk ? own % 3 : 0; Shaders();
            return GoodsArt.Paint("cocktail " + kind + "/" + own + "/" + stars, () => { var m = new Material(drink ? drink : WardrobeModels.LitShader()); if (drink) CocktailLook.Paint(m, kind, own, stars, 0); else m.color = new Color(.6f, .8f, .9f); return m; });
        }
        internal static Material Mist() { Shaders(); return mist ? GoodsArt.Paint("cocktail mist", () => new Material(mist)) : null; }
        /// A texture holds nothing over one: what the paint has over it goes into the colour of the part.
        static void Fit(Color[] skin, ref Color colour) { var most = new Color(1, 1, 1); foreach (var c in skin) { most.r = Mathf.Max(most.r, c.r); most.g = Mathf.Max(most.g, c.g); most.b = Mathf.Max(most.b, c.b); } for (int i = 0; i < skin.Length; i++) skin[i] = new Color(skin[i].r / most.r, skin[i].g / most.g, skin[i].b / most.b, 1); colour = new Color(colour.r * most.r, colour.g * most.g, colour.b * most.b, colour.a); }
        internal static Material Flame() { Shaders(); return flame ? GoodsArt.Paint("cocktail flame", () => new Material(flame)) : null; }
        internal static Material Part(string name, Color colour, float smooth, float metal, Color glow)
        {
            var m = GoodsArt.Plain("bar " + name, colour, smooth, metal); if (!m.mainTexture && GarnishPaint.Of(name) is { } skin) { var t = GoodsArt.Own(new Texture2D(GarnishPaint.Size, GarnishPaint.Size, TextureFormat.RGBA32, true) { name = "bar " + name, anisoLevel = 4 }); Fit(skin, ref colour); t.SetPixels(skin); t.Apply(true, true); m.mainTexture = t; m.color = colour; } if (glow != Color.black && m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", glow); } return m;
        }
    }

    /// One glass drawn: in a hand, on the counter, in the bartender's fingers. It stands where it is put; the drink in it swings by itself.
    internal sealed class CocktailGlass
    {
        internal const float Size = GlassShape.Drawn; const float FarAway = 5.5f;
        static readonly int PlaneId = Shader.PropertyToID("_Plane"), StateId = Shader.PropertyToID("_State"), StandId = Shader.PropertyToID("_Stand"), BurnId = Shader.PropertyToID("_Burn"), ClockId = Shader.PropertyToID("_CocktailClock");
        internal readonly GameObject Root; internal readonly int Kind; internal readonly GlassShape Shape; readonly MeshFilter body; readonly MeshRenderer paint, fog, fire; float burns = 1; readonly List<GameObject> small = new(); readonly MaterialPropertyBlock block = new(), foggy = new();
        readonly Vector4 state; Vector2 tilt, spin; Vector3 last, pace; float stir, full = 1, stand = 1; bool begun, far, dressed = true;
        internal CocktailGlass(Transform parent, int kind, uint which)
        {
            Kind = kind; Shape = CocktailLook.Glass(kind); Root = new GameObject("Cocktail " + kind); Root.transform.SetParent(parent, false); Root.transform.localScale = Vector3.one * Size;
            var drink = CocktailArt.Drink(kind, (int)(which & 0xff), (int)(which >> 8 & 3)); state = CocktailArt.Clear ? drink.GetVector(StateId) : Vector4.zero;
            paint = GoodsArt.Part(Root.transform, "Glass", CocktailArt.Body(kind, false), drink); paint.shadowCastingMode = ShadowCastingMode.Off; body = paint.GetComponent<MeshFilter>();
            CocktailDress.Put(kind, (name, mesh, colour, smooth, metal, glow, at, turn, size) => { var r = GoodsArt.Part(Root.transform, name, GoodsArt.Mesh("bar " + name, mesh), CocktailArt.Part(name, colour, smooth, metal, glow)); r.transform.localPosition = at; r.transform.localRotation = turn; r.transform.localScale = Vector3.one * size; if (name is not ("Copper mug" or "Glass boot")) small.Add(r.gameObject); });
            // Made as well as can be: a small gilded star on the rim.
            if ((which >> 8 & 3) == 3) { var pin = GoodsArt.Part(Root.transform, "Star pin", GoodsArt.Mesh("bar Star pin", Garnish.Starfruit), CocktailArt.Part("Star pin", new Color(1, .78f, .34f), .88f, 1, new Color(.10f, .065f, .015f))); float r = Shape.Inner[32] + .0012f; pin.transform.localPosition = new Vector3(-.82f * r, Shape.Top + .0035f, -.57f * r); pin.transform.localRotation = Quaternion.Euler(0, 55, 10); pin.transform.localScale = Vector3.one * .24f; small.Add(pin.gameObject); }
            if (kind == CocktailLook.Fog && CocktailArt.Mist() is { } m) { fog = GoodsArt.Part(Root.transform, "Mist", GoodsArt.Mesh("cocktail mist", () => Shape.Mist(56)), m); fog.shadowCastingMode = ShadowCastingMode.Off; fog.receiveShadows = false; }
            if (kind == CocktailLook.SnowFire && CocktailArt.Flame() is { } f) { fire = GoodsArt.Part(Root.transform, "Flame", GoodsArt.Mesh("cocktail flame", Shape.Flame), f); fire.shadowCastingMode = ShadowCastingMode.Off; fire.receiveShadows = false; }
        }
        /// So far it may lean before what is in it comes to the lip, two degrees less (an empty one any way).
        internal float Leans => full <= .01f ? 180 : Mathf.Max(3, Mathf.Atan2(Shape.Top - Shape.LevelAt(full) - (Kind is CocktailLook.SnowFire or CocktailLook.MoonMilk or CocktailLook.FiveMinutes ? .0075f : 0), Shape.Inner[32]) * Mathf.Rad2Deg - 2);
        /// Blown out by the first gulp.
        internal bool Burning => fire && fire.enabled;
        /// `part`: how much is left (0 to 1); `standing`: on wood, where the mist can spread; `stood`: seconds since it was made.
        /// Its garnish on or not yet (at the mixing).
        internal void Dress(bool on) { dressed = on; foreach (var g in small) if (g.activeSelf != on) g.SetActive(on); }
        internal void Frame(Vector3 at, Quaternion turn, float part, bool standing, float stood, float dt, float away, bool quick = false)
        {
            Root.transform.SetPositionAndRotation(at, turn); full = begun && !quick ? Mathf.MoveTowards(full, part, dt * .28f) : part;
            if (away > FarAway != far) { far = !far; body.sharedMesh = CocktailArt.Body(Kind, far); foreach (var g in small) if (g.name is "Sugar" or "Red sugar") g.SetActive(!far && dressed); }
            if (dt > 0)
            {
                // The surface: a damped spring under what the glass is pushed by. Someone's jump to another place is no push.
                var now = begun ? (at - last) / dt : Vector3.zero; if (now.sqrMagnitude > 400) now = pace; var push = begun ? Vector3.ClampMagnitude((now - pace) / Mathf.Max(dt, .008f), 40) : Vector3.zero; last = at; pace = Vector3.Lerp(pace, now, .5f); begun = true;
                var want = Vector2.ClampMagnitude(new Vector2(push.x, push.z) / 9.81f, .45f); float w = Mathf.Lerp(20, 13, Mathf.InverseLerp(.02f, .045f, Shape.Widest)), step = Mathf.Min(dt, .05f) / 4;
                for (int k = 0; k < 4; k++) { spin += ((want - tilt) * w * w - spin * .26f * w) * step; tilt += spin * step; } tilt = Vector2.ClampMagnitude(tilt, .6f); stir = Mathf.Lerp(stir, Mathf.Clamp01(spin.magnitude * .45f), 1 - Mathf.Exp(-dt * 6));
            }
            float level = Shape.LevelAt(full); foreach (var g in small) if (g.name is "Lily pad" or "Lily flower" or "Crushed ice" or "Twist" or "Mint" or "Pillow" or "Eyes" or "Rose petal") { var p = g.transform.localPosition; g.transform.localPosition = new Vector3(p.x, Height(g.name) + level - Shape.Level, p.z); bool there = dressed && full > .04f; if (g.activeSelf != there) g.SetActive(there); }
            if (!CocktailArt.Clear) return;
            var up = Quaternion.Inverse(turn) * new Vector3(tilt.x, 1, tilt.y).normalized;
            // It never stands over the lowest point of the lip.
            var side = new Vector2(up.x, up.z); var low = side.sqrMagnitude > 1e-6f ? side.normalized * -Shape.Inner[32] : Vector2.zero; float d = Mathf.Min(up.y * level, up.x * low.x + up.y * (Shape.Top - .0015f) + up.z * low.y);
            var s = state; s.x = stir; if (Kind == CocktailLook.SnowQueen) s.z = Mathf.Lerp(.55f, 1.05f, Mathf.Clamp01(stood / 45)); block.SetVector(PlaneId, new Vector4(up.x, up.y, up.z, d)); block.SetVector(StateId, s); paint.SetPropertyBlock(block);
            if (fire) { burns = Mathf.MoveTowards(burns, part < .99f || stood > 90 ? 0 : 1, dt * 2.5f); foggy.SetVector(BurnId, new Vector4(burns, 0, .075f, 0)); fire.SetPropertyBlock(foggy); if (fire.enabled != burns > .01f) fire.enabled = burns > .01f; }
            if (fog) { stand = Mathf.MoveTowards(stand, standing ? 1 : 0, dt * 2.2f); foggy.SetFloat(StandId, stand); fog.SetPropertyBlock(foggy); bool seen = full > .02f && stood < 240 && away < 14; if (fog.enabled != seen) fog.enabled = seen; }
        }
        float Height(string name) => name switch { "Lily pad" => Shape.Level + .0006f, "Lily flower" => Shape.Level + .0011f, "Crushed ice" => Shape.Level + .001f, "Twist" => Shape.Level + .010f, "Pillow" => Shape.Level + .0108f, "Eyes" => Shape.Level + .0078f, "Rose petal" => Shape.Level + .0024f, _ => Shape.Level + .016f };
        /// One clock for all of them, the world's, small enough for a float.
        internal static void Clock(float seconds) => Shader.SetGlobalFloat(ClockId, seconds + 1);
        internal Vector3 Spark => Root.transform.TransformPoint(CocktailDress.Spark);
        internal void Drop() { if (Root) Object.Destroy(Root); }
    }

    internal sealed class CocktailView : GoodsView
    {
        readonly CocktailGlass glass; readonly Light glow; readonly HandTurn hand = new(); float raised, gulp = -9, spark; int left = CocktailKind.Gulps;
        internal CocktailView(Transform parent, int kind, uint which)
        {
            glass = new CocktailGlass(parent, kind, which); Root = glass.Root;
            glow = Lamp(glass);
        }
        /// The soft light some of them give (null: none of its own). Whoever shows the glass says how strong, and asks for its place among the lights (ShowTime.Ask).
        /// (ForceVertex: the wood under it is lit as before, but it is no lamp for the OTHER glasses: each was drawn once more for every lamp that reached it.)
        internal static Light Lamp(CocktailGlass glass)
        {
            var c = Shine(glass.Kind); if (c == Color.black) return null; var l = new GameObject("Its light").AddComponent<Light>(); l.transform.SetParent(glass.Root.transform, false); l.transform.localPosition = Vector3.up * glass.Shape.Level * .8f; l.type = LightType.Point; l.color = c; l.range = 1.5f; l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForceVertex; l.enabled = false; return l;
        }
        internal static float Glows(int kind, float stood) => kind == CocktailLook.Firebird && stood > 40 ? .15f : .55f;
        static Color Shine(int kind) => kind switch { CocktailLook.Star => new Color(.62f, .86f, 1), CocktailLook.Aurora => new Color(.34f, .92f, .66f), CocktailLook.Firebird => new Color(1, .62f, .26f), _ => Color.black };
        float Ago => Time.unscaledTime - gulp;
        internal override void Frame(in GoodsHand h)
        {
            CocktailGlass.Clock((float)(h.Now % 3600)); float middle = glass.Shape.Top * .52f * CocktailGlass.Size; if (h.Actor >= 0) left = Mathf.Min(left, One.Uses); float part = left / (float)CocktailKind.Gulps, stood = One.Born > 0 && h.Actor >= 0 ? Stage.Since(One.Born) : 20;
            if (h.Actor < 0) { glass.Frame(h.Grip - h.Turn * Vector3.up * middle, h.Turn, 1, false, 60, 0, 0); return; }
            // Carried upright, whatever its guest looks at; to the lips it rises, tips further the less is in it, and comes down again.
            raised = Mathf.MoveTowards(raised, Ago < .95f || One.Hold > 0 && left > 0 ? 1 : 0, h.Dt * 3.2f); float e = raised * raised * (3 - 2 * raised), swallow = Mathf.Clamp01(1 - Mathf.Abs(Ago - .55f) / .45f);
            // (Turned by hand it stays so until it has been at the lips.)
            if (raised >= 1) hand.Forget(); var level = hand.Of(h, h.Body * Quaternion.Euler(0, 24, 0), glass.Leans, raised <= 0); float lean = Mathf.Lerp(18, 76, 1 - part) + 12 * swallow; var tipped = h.Body * Quaternion.Euler(-lean, 0, 0); var turn = Quaternion.Slerp(level, tipped, e);
            var held = h.Grip - turn * Vector3.up * middle; var atLips = h.Lips - turn * new Vector3(0, glass.Shape.Top, -glass.Shape.Outer) * CocktailGlass.Size;
            glass.Frame(Vector3.Lerp(held, atLips, e), turn, Mathf.Max(part, 0), false, stood, h.Dt, h.Far);
            if (Kind == CocktailLook.Firebird && stood < 40 && h.Far < 9 && (spark -= h.Dt) < 0) { spark = .05f; Stage.Throw(Bit.Spark, glass.Spark, Vector3.up * .25f, .9f, 2, new Color32(255, 196, 96, 255), .006f, .35f); }
            if (glow) { glow.intensity = Glows(One.Kind, stood) * part; glow.enabled = true; ShowTime.Ask(glow, h.Far); }
        }
        int Kind => glass.Kind;
        internal override void Did(GoodsDid d)
        {
            if (d.What != GoodsDid.Bite) return; gulp = Time.unscaledTime; left = Mathf.Min(left, (int)(d.V & 0xff) - 1); Stage.Sound("bar_gulp", Root.transform.position, .30f, Random.Range(.94f, 1.07f));
            if (left <= 0) Stage.Sound("bar_empty", Root.transform.position, .22f, Random.Range(.97f, 1.04f));
        }
        /// The last gulp is drunk to its end, then the empty glass is put away.
        internal override bool Lingers => Ago < CocktailKind.GulpSeconds;
        internal override void Dispose() { glass.Drop(); base.Dispose(); }
    }
}
