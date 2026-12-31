using System.IO;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    // The bartender's panel (2.37, owner: «какой коктейль из чего готовится, показывай графически, что сейчас уже налито»): a drawing, not a list. The glass of this very cocktail, large, with what is
    // really in it (a layer in each bottle's colour, the one being poured grows up to a gold line, what is still to come is dashed); beside it the shaker, if there is shaking; under it the recipe as a
    // row of signs: done with a tick, now in a gold ring that closes, to come plain. Words: the cocktail's name, one for the present step, and before it is begun the names of its bottles.
    // It shows what is lit on the device's page «БАР» (EveningBar.cs) while that is up, for guests as well; what is being mixed; and else what the bartender has chosen, wherever he is, paler away from
    // the counter. Always at one place, where the DJ's stands (nobody is both). The keys are said by the game's own prompt line. The signs are one sheet of white shapes, tinted here (Authoring/Bar/hud_icons.py makes it and prints the table of the vessels). Built once; a frame only
    // moves the growing layer.
    internal sealed class BarHud
    {
        const float Width = 300, Tall = 230, Edge = 20, Bottom = 150, Scale = 1.25f, Pad = 8, Head = 198, Hero = 70, Row = 46, WordAt = 7, CellWide = 112, CellHigh = 124;
        /// Of each vessel, in units of its cell: the foot of the hollow, the line it is full at, half its width half way and there, the rim's height and half width, its axis. The glasses, then the shaker.
        static readonly float[][] Vessels =
        {
            new[] { 53.4f, 88.68f, 37.43f, 43.98f, 97.38f, 46, 56 }, new[] { 12.22f, 102.1f, 23.4f, 24.37f, 119, 25.89f, 56 }, new[] { 34.97f, 101.94f, 14.29f, 14.67f, 119, 14.91f, 56 }, new[] { 9.81f, 43.04f, 32.1f, 34.66f, 60.66f, 37, 49 },
            new[] { 50.18f, 104.04f, 28.55f, 30.62f, 119, 31.72f, 56 }, new[] { 17.71f, 101.46f, 17.73f, 16.52f, 119, 20.65f, 56 }, new[] { 17.44f, 71.47f, 40.56f, 42.14f, 97.14f, 46, 56 }, new[] { 6.18f, 63.43f, 31.53f, 31.06f, 70.59f, 32.2f, 49 },
            new[] { 9.15f, 96.85f, 18.18f, 22.21f, 109.15f, 25, 76 }, new[] { 17.85f, 101.37f, 28.26f, 27.52f, 119, 34.34f, 56 }, new[] { 7.6f, 53.23f, 33.65f, 31.34f, 66.63f, 32.48f, 48 }, new[] { 16.1f, 102.78f, 15.29f, 17.12f, 119, 19.02f, 56 },
            new[] { 5.11f, 62.22f, 17.62f, 19.96f, 111.92f, 0, 56 },
        };
        const int Shaker = CocktailLook.Count;
        // The signs in the order of the sheet.
        const int Bottle = 0, GlassSign = 4, IceSign = 5, CrushedSign = 6, ShakerSign = 7, SpoonSign = 8, StrainerSign = 9, Garnish = 10, Touch = 19, Tick = 27, Star = 28, Ring = 29, Dash = 31, Glint = 32, Dot = 33, Stop = 34;
        static readonly int[] BottleShape = { 0, 1, 2, 1, 3, 2, 0, 3, 0, 1, 2, 1, 2, 3, 2, 1, 0 };
        static readonly Color[] GarnishTint = { new(.75f, .92f, 1), new(.96f, .86f, .25f), new(1, .82f, .40f), new(1, .86f, .55f), new(.98f, .80f, .90f), new(1, .62f, .16f), new(.98f, .42f, .52f), new(1, .92f, .96f), new(.95f, .16f, .30f) },
            TouchTint = { new(.80f, .93f, 1), new(.60f, 1, .82f), new(1, .80f, .36f), new(1, .62f, .22f), new(.85f, .92f, .95f), new(.92f, .90f, .98f), new(1, .80f, .42f), new(1, .38f, .72f) };
        static readonly Color Ink = DeskKit.Ink, Gold = DeskKit.Gold, Go = DeskKit.Go, OnPlate = new(.06f, .07f, .10f), Unlit = new(.16f, .18f, .23f), Track = new(.20f, .23f, .30f), Off = new(.30f, .33f, .40f), Thread = new(.34f, .38f, .46f),
            Cold = new(.86f, .96f, 1, .92f), Steel = new(.85f, .87f, .90f);
        static string BottleName(int which) => which switch
        {
            0 => L.T("Ледяной тоник"), 1 => L.T("Голубой лимонад"), 2 => L.T("Сироп фиалки"), 3 => L.T("Мятный сироп"), 4 => L.T("Ночная черника"), 5 => L.T("Золотое игристое"), 6 => L.T("Кокосовые сливки"),
            7 => L.T("Морозный личи"), 8 => L.T("Манго-апельсин"), 9 => L.T("Сок клюквы"), 10 => L.T("Сок мандарина"), 11 => L.T("Ванильное молоко"), 12 => L.T("Малиновый сироп"), 13 => L.T("Тархун с лаймом"), 14 => L.T("Цветочный мёд"), 15 => L.T("Лавандовое молоко"), _ => L.T("Вишня без градуса")
        };
        static string Word(BarRecipes.Step s) => s.What switch
        {
            BarRecipes.Glass => L.T("Бокал"), BarRecipes.Ice => s.Which == 1 ? L.T("Колотый лёд") : L.T("Лёд"), BarRecipes.Pour => BottleName(s.Which), BarRecipes.Shake => L.T("Взбить"), BarRecipes.Stir => L.T("Размешать"), BarRecipes.Strain => L.T("Процедить"),
            BarRecipes.Garnish => s.Which switch { 0 => L.T("Звезда изо льда"), 1 => L.T("Карамбола"), 2 => L.T("Стрелка часов"), 3 => L.T("Бенгальский огонёк"), 4 => L.T("Кувшинка"), 5 => L.T("Мандарин и мята"), 6 => L.T("Зонтик"), 7 => L.T("Зефирная подушка"), _ => L.T("Лепесток розы") },
            _ => s.Which switch { 0 => L.T("Морозное дыхание"), 1 => L.T("Блёстки сияния"), 2 => L.T("Сусальное золото"), 3 => L.T("Живой огонь"), 4 => L.T("Дымка"), 5 => L.T("Рисунок на пене"), 6 => L.T("Будильник"), _ => L.T("Розовый неон") }
        };
        static (int sign, Color tint) SignOf(BarRecipes.Step s) => s.What switch
        {
            BarRecipes.Glass => (GlassSign, new Color(.88f, .93f, .98f)), BarRecipes.Ice => (s.Which == 1 ? CrushedSign : IceSign, new Color(.80f, .93f, 1)), BarRecipes.Pour => (Bottle + BottleShape[s.Which], Lift(BarRecipes.Bottles[s.Which], .04f)), BarRecipes.Shake => (ShakerSign, Steel),
            BarRecipes.Stir => (SpoonSign, new Color(.94f, .82f, .56f)), BarRecipes.Strain => (StrainerSign, Steel), BarRecipes.Garnish => (Garnish + s.Which, GarnishTint[s.Which]), _ => (Touch + s.Which, TouchTint[s.Which])
        };
        /// A dark drink is still seen on the dark panel; and the bright edge a layer ends in.
        static Color Lift(Color c, float white) { float m = Mathf.Max(c.r, c.g, c.b); c *= Mathf.Max(m, .86f) / m; c = Color.Lerp(c, Color.white, white); c.a = 1; return c; }
        static Color Glow(Color c, float a) => new(Mathf.Min(1, c.r * .55f + .45f), Mathf.Min(1, c.g * .55f + .45f), Mathf.Min(1, c.b * .55f + .45f), a);

        // ---- the sheet
        const float SheetWide = 2048, SheetHigh = 1024, SignSide = 112, VesselWide = 224, VesselHigh = 248; static Texture2D sheet; static Sprite ringSprite;
        static bool Sheet()
        {
            if (sheet) return true; using var s = typeof(BarHud).Assembly.GetManifestResourceStream("Bar.hud.png"); if (s == null) return false; using var m = new MemoryStream(); s.CopyTo(m);
            sheet = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "Bartender's panel", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp }; if (!ImageConversion.LoadImage(sheet, m.ToArray(), true)) { Object.Destroy(sheet); return false; }
            var c = Cut(Ring); ringSprite = Sprite.Create(sheet, new Rect(c.x * SheetWide, c.y * SheetHigh, c.width * SheetWide, c.height * SheetHigh), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect); return true;
        }
        static Rect Cut(int sign) => new((sign % 18 * SignSide + 1) / SheetWide, 1 - (3 * VesselHigh + (sign / 18 + 1) * SignSide - 1) / SheetHigh, (SignSide - 2) / SheetWide, (SignSide - 2) / SheetHigh);
        /// Of a vessel its lines (0) or its hollow (1), from this height to that one (units of the cell).
        static Rect Cut(int vessel, int what, float from, float to) { int j = vessel * 2 + what; return new Rect(j % 9 * VesselWide / SheetWide, 1 - ((j / 9 + 1) * VesselHigh - from / CellHigh * VesselHigh) / SheetHigh, VesselWide / SheetWide, (to - from) / CellHigh * VesselHigh / SheetHigh); }

        /// Made ahead, before the first look at the device (EveningDevice.MakeAhead): reading the sheet takes a moment.
        internal static void Ahead() => Sheet();
        static readonly Sprite[] small = new Sprite[Vessels.Length * 3]; static Color[] drinks;
        /// For the list on the device: a glass's lines (0), the lower and the upper half of what is in it (1, 2), and from where to where of its height that is.
        internal static Sprite Small(int vessel, int part, out float from, out float to)
        {
            var v = Vessels[vessel]; float mid = (v[0] + v[1]) / 2, a = part == 0 ? 0 : part == 1 ? v[0] : mid, b = part == 0 ? CellHigh : part == 1 ? mid : v[1]; from = a / CellHigh; to = b / CellHigh; if (!Sheet()) return null; int n = vessel * 3 + part; if (small[n]) return small[n];
            var c = Cut(vessel, part == 0 ? 0 : 1, a, b); return small[n] = Sprite.Create(sheet, new Rect(c.x * SheetWide, c.y * SheetHigh, c.width * SheetWide, c.height * SheetHigh), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
        }
        /// The drink in that half: its bottle's colour, or the mixed one of what is shaken.
        internal static Color Drink(int vessel, int half)
        {
            if (drinks == null) { drinks = new Color[CocktailLook.Count * 2]; for (int d = 0; d < CocktailLook.Count; d++) { int seen = 0; Color a = Color.white, b = Color.white; foreach (var s in BarRecipes.All[d]) if (s.What == BarRecipes.Pour) { var c = Lift(BarRecipes.Bottles[s.Which], .10f); if (seen++ == 0) a = b = c; else b = c; } if (BarRecipes.Shaken(CocktailLook.First + d)) { a = (a + b) / 2; b = a; } drinks[d * 2] = a; drinks[d * 2 + 1] = b; } }
            return drinks[vessel * 2 + half];
        }

        // ---- the pieces
        static readonly AccessTools.FieldRef<MenuManager, MenuPage> Page = AccessTools.FieldRefAccess<MenuManager, MenuPage>("currentMenuPage");
        readonly GameObject root; readonly RectTransform home; readonly CanvasGroup veil; readonly TMP_FontAsset caps, words; readonly Material ink;
        readonly Image plate, stream, ringFill; readonly TextMeshProUGUI title, word; readonly RawImage[] stars = new RawImage[3], wave = new RawImage[4], dot = new RawImage[2]; readonly TextMeshProUGUI[] name = new TextMeshProUGUI[2]; readonly RawImage arrow, garnish, touch, ringTrack;
        readonly RawImage[] icon = new RawImage[7], tick = new RawImage[7]; readonly Image[] thread = new Image[6]; readonly Vessel glass, shaker;
        static void Show(Component c, bool on) { if (c.gameObject.activeSelf != on) c.gameObject.SetActive(on); }
        static void Place(RectTransform r, float x, float y, float w, float h) { r.anchorMin = r.anchorMax = r.pivot = Vector2.zero; r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h); }
        static void Centre(Graphic g, float x, float y, float size) => Place(g.rectTransform, x - size / 2, y - size / 2, size, size);
        static T Made<T>(string name, Transform on, Color c) where T : Graphic { var go = new GameObject(name, typeof(RectTransform)); go.layer = 5; go.transform.SetParent(on, false); var g = go.AddComponent<T>(); g.color = c; g.raycastTarget = false; return g; }
        Image Box(string name, float x, float y, float w, float h, Color c) { var i = Made<Image>(name, root.transform, c); Place(i.rectTransform, x, y, w, h); return i; }
        static RawImage Sign(string name, Transform on, int sign, Color c) { var r = Made<RawImage>(name, on, c); r.texture = sheet; r.uvRect = Cut(sign); return r; }
        TextMeshProUGUI Text(string name, float x, float y, float w, float h, float size, Color c, TMP_FontAsset face) { var t = Made<TextMeshProUGUI>(name, root.transform, c); if (face) t.font = face; if (face == caps && ink) t.fontSharedMaterial = ink; t.fontSize = size; t.richText = false; t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow; t.alignment = TextAlignmentOptions.Center; t.verticalAlignment = VerticalAlignmentOptions.Middle; t.margin = Vector4.zero; Place(t.rectTransform, x, y, w, h); return t; }

        /// A glass or the shaker: its lines, and what is in it.
        sealed class Vessel
        {
            internal readonly RectTransform Home; readonly RawImage lines, ice, left, right; readonly RawImage[] fill = new RawImage[2], glint = new RawImage[2], ghost = new RawImage[2], dash = new RawImage[2]; readonly Image line; internal float[] V; int which = -1; internal float At;
            internal Vessel(Transform on, string name)
            {
                Home = (RectTransform)new GameObject(name, typeof(RectTransform)).transform; Home.gameObject.layer = 5; Home.SetParent(on, false); Place(Home, 0, Hero, 0, 0); RawImage Raw(string n) { var r = Made<RawImage>(n, Home, Color.white); r.texture = sheet; return r; }
                for (int k = 0; k < 2; k++) { ghost[k] = Raw("To come"); dash[k] = Sign("Dashes", Home, Dash, Color.white); dash[k].uvRect = new Rect(dash[k].uvRect.x, dash[k].uvRect.center.y - 6 / SheetHigh, dash[k].uvRect.width, 12 / SheetHigh); }
                for (int k = 0; k < 2; k++) { fill[k] = Raw("Layer"); glint[k] = Sign("Bright edge", Home, Glint, Color.white); }
                ice = Sign("Ice", Home, IceSign, Cold); lines = Raw("Lines"); line = Made<Image>("Line to stop at", Home, Gold); left = Sign("Mark", Home, Stop, Gold); right = Sign("Mark", Home, Stop, Gold); right.uvRect = new Rect(right.uvRect.xMax, right.uvRect.y, -right.uvRect.width, right.uvRect.height);
            }
            internal void Stand(int vessel, float x) { At = x; Home.anchoredPosition = new Vector2(x, Hero); if (which == vessel) return; which = vessel; V = Vessels[vessel]; Place(lines.rectTransform, -V[6], 0, CellWide, CellHigh); lines.uvRect = Cut(vessel, 0, 0, CellHigh); }
            internal void Lines(Color c) => DeskKit.Tint(lines, c);
            internal float Up(float f) => Mathf.LerpUnclamped(V[0], V[1], f); float Half(float f) => Mathf.LerpUnclamped(V[2], V[3], (f - .5f) * 2);
            void Part(RawImage body, RawImage top, float a, float b, Color c, Color edge, float thick) { bool on = b - a > .004f; Show(body, on); Show(top, on); if (!on) return; float y0 = Up(a), y1 = Up(b), r = Half(b); Place(body.rectTransform, -V[6], y0, CellWide, y1 - y0); body.uvRect = Cut(which, 1, y0, y1); DeskKit.Tint(body, c); Place(top.rectTransform, -r, y1 - thick / 2, 2 * r, thick); DeskKit.Tint(top, edge); }
            internal void Layer(int k, float a, float b, Color c) { var body = c; body.a = .95f; Part(fill[k], glint[k], a, b, body, Glow(c, .9f), 5); }
            internal void ToCome(int k, float a, float b, Color c) { var body = c; body.a = .28f; Part(ghost[k], dash[k], a, b, body, Glow(c, .95f), 3); }
            internal void Mark(float f) { bool on = f > 0; Show(line, on); Show(left, on); Show(right, on); if (!on) return; float y = Up(f), r = Half(f); Place(line.rectTransform, -r, y - .6f, 2 * r, 1.2f); Centre(left, -r - 9, y, 11); Centre(right, r + 9, y, 11); }
            internal void Ice(int sign, float top) { Show(ice, sign >= 0); if (sign < 0) return; var cut = Cut(sign); if (ice.uvRect != cut) ice.uvRect = cut; Centre(ice, 0, Mathf.Max(Up(top) - 7, V[0] + 11), Mathf.Min(30, V[2] * 1.5f)); }
        }

        internal BarHud(TextMeshProUGUI help)
        {
            var prompt = ItemInfoUI.instance ? ItemInfoUI.instance.GetComponent<TextMeshProUGUI>() : null; caps = DjHud.Alphabet(prompt ? prompt.font : help.font); ink = prompt ? prompt.fontSharedMaterial : null;
            var menu = Resources.FindObjectsOfTypeAll<MenuButton>().Select(b => b ? b.GetComponentInChildren<TextMeshProUGUI>(true) : null).FirstOrDefault(t => t && t.font); words = menu ? menu.font : caps; Sheet();
            root = new GameObject("Bartender's panel", typeof(RectTransform)); root.layer = 5; root.transform.SetParent(help.transform.parent, false); home = (RectTransform)root.transform; home.anchorMin = home.anchorMax = home.pivot = new Vector2(1, 0); home.sizeDelta = new Vector2(Width, Tall); home.anchoredPosition = new Vector2(-Edge, Bottom); home.localScale = Vector3.one * Scale; veil = root.AddComponent<CanvasGroup>(); veil.blocksRaycasts = veil.interactable = false;
            Box("Edge", 0, 0, Width, Tall, new Color(.55f, .68f, .9f, .28f)); Box("Backing", 1, 1, Width - 2, Tall - 2, new Color(.04f, .05f, .08f, .84f));
            plate = Box("Plate", Pad, Head + 3, 96, 19, Gold); title = Text("Cocktail", Pad, Head + 3, 96, 19, 12.5f, OnPlate, caps); for (int k = 0; k < 3; k++) { stars[k] = Sign("Star", root.transform, Star, Off); Centre(stars[k], Width - Pad - 9 - (2 - k) * 19, Head + 12.5f, 17); }
            stream = Box("Stream", 0, 0, 2, 10, Color.white); shaker = new Vessel(root.transform, "Shaker"); glass = new Vessel(root.transform, "Glass"); arrow = Sign("Into the glass", root.transform, Stop, Off); var turned = arrow.uvRect; arrow.uvRect = new Rect(turned.xMax, turned.y, -turned.width, turned.height); Centre(arrow, 154, Hero + 44, 18);
            for (int k = 0; k < 4; k++) { wave[k] = Sign("Shaken", root.transform, Ring, Gold); var all = wave[k].uvRect; float w = 22 / SheetWide; wave[k].uvRect = new Rect(k < 2 ? all.x : all.xMax - w, all.y, w, all.height); }
            garnish = Sign("Garnish", root.transform, Garnish, Color.white); touch = Sign("Last touch", root.transform, Touch, Color.white);
            for (int k = 0; k < 6; k++) thread[k] = Box("Thread", 0, 0, 10, 1.5f, Thread); for (int k = 0; k < 7; k++) { icon[k] = Sign("Step", root.transform, GlassSign, Color.white); tick[k] = Sign("Tick", root.transform, Tick, Go); }
            ringTrack = Sign("Ring", root.transform, Ring, Track); ringFill = Made<Image>("Ring closing", root.transform, Gold); ringFill.sprite = ringSprite; ringFill.type = Image.Type.Filled; ringFill.fillMethod = Image.FillMethod.Radial360; ringFill.fillOrigin = (int)Image.Origin360.Top; ringFill.fillClockwise = true;
            word = Text("Step", 0, WordAt, 200, 16, 14, Gold, words); for (int k = 0; k < 2; k++) { dot[k] = Sign("Bottle's colour", root.transform, Dot, Color.white); name[k] = Text("Bottle", 0, WordAt, 120, 16, 12.5f, Ink, words); name[k].alignment = TextAlignmentOptions.MidlineLeft; }
            root.SetActive(false);
        }

        // ---- what it shows
        internal enum Mode { None, Choosing, Mixing, Done }
        internal static Mode Now { get; private set; } static int kind, doneKind; static float doneAt = -9; const float Stays = 2.5f;
        internal static bool Stands { get; private set; }
        static bool OnPage => EveningDevice.Open && EveningDevice.Shown == EveningDevice.Page.Bar;
        /// Whether whoever plays here has any use for it now: the bartender always, a guest while he reads the page or mixes for himself.
        internal static bool Wanted(string role) => (role == "bartender" || BarMix.Mixing || BarMix.Chosen != 0 || OnPage) && BarWorld.Supported;
        static Mode Look()
        {
            bool page = OnPage; if (!BarMix.Mixing && !page && BarMix.Chosen == 0 && Time.unscaledTime - doneAt >= Stays || !BarWorld.Supported || BarWorld.State == null) return Mode.None;
            if (BarMix.Mixing) { kind = BarMix.Kind; if (BarMix.Step < BarRecipes.Of(kind).Length) return Mode.Mixing; doneKind = kind; doneAt = Time.unscaledTime; return Mode.Done; }
            if (page && EveningDevice.Drink != EveningDevice.TowerLine) { doneAt = -9; kind = CocktailLook.First + EveningDevice.Drink; return Mode.Choosing; }
            if (Time.unscaledTime - doneAt < Stays) { kind = doneKind; return Mode.Done; }
            if (BarMix.Chosen != 0 && BarMix.MayChoose) { kind = BarMix.Chosen; return Mode.Choosing; } return Mode.None;
        }
        (Mode mode, int kind, int step, int stars, bool chosen) drawn = (Mode.None, 0, 0, 0, false); float drawnAt = -1; BarRecipes.Step[] steps; readonly int[] pours = new int[2]; int poured, stirs, strains, ices; bool shaken; readonly Color[] tint = new Color[2]; Color mean;

        internal void Frame()
        {
            Now = Look(); bool show = Now != Mode.None && sheet && NativeCabaretClient.Viewing && !QuestConsole.DeskOpen && !BaubleDesk.Shown && !PostcardDesk.Shown && !(MenuManager.instance && Page(MenuManager.instance)); Stands = show; if (root.activeSelf != show) root.SetActive(show); if (!show) return;
            int step = Now == Mode.Choosing ? 0 : BarMix.Mixing ? BarMix.Step : BarRecipes.Of(kind).Length; var want = (Now, kind, step, Now == Mode.Choosing ? 0 : BarMix.Rated, kind == BarMix.Chosen); bool fresh = drawn != want; if (fresh) { drawn = want; Write(); }
            float clear = Now != Mode.Choosing || OnPage || BarMix.StandsBehind ? 1 : .70f; if (veil.alpha != clear) veil.alpha = Mathf.MoveTowards(veil.alpha, clear, Time.unscaledDeltaTime * 3);
            float t = Now == Mode.Mixing ? BarMix.Progress : 1; if (fresh || t != drawnAt) { drawnAt = t; Fill(t); }
            if (Now == Mode.Mixing && steps[step].What == BarRecipes.Shake) { float beat = Time.unscaledTime * 44, much = BarMix.Working ? 1 : 0; shaker.Home.anchoredPosition = new Vector2(shaker.At + Mathf.Sin(beat) * 1.8f * much, Hero + Mathf.Cos(beat * .7f) * 1.1f * much); for (int k = 0; k < 4; k++) { var c = Gold; c.a = (k % 2 == 0 ? .85f : .5f) * (much > 0 ? .55f + .45f * Mathf.Sin(beat * .35f - k % 2 * 1.4f) : .3f); wave[k].color = c; } }
        }
        /// All that stays as it is until the next step.
        void Write()
        {
            var (mode, _, step, rated, chosen) = drawn; bool choosing = mode == Mode.Choosing, done = mode == Mode.Done; steps = BarRecipes.Of(kind); poured = 0; stirs = strains = ices = -1; shaken = false; int garnishAt = -1, touchAt = -1;
            for (int i = 0; i < steps.Length; i++) switch (steps[i].What) { case BarRecipes.Pour: if (poured < 2) { tint[poured] = Lift(BarRecipes.Bottles[steps[i].Which], .10f); pours[poured++] = i; } break; case BarRecipes.Shake: shaken = true; stirs = i; break; case BarRecipes.Stir: stirs = i; break; case BarRecipes.Strain: strains = i; break; case BarRecipes.Ice: ices = i; break; case BarRecipes.Garnish: garnishAt = i; break; case BarRecipes.Touch: touchAt = i; break; }
            mean = poured > 1 ? (tint[0] + tint[1]) / 2 : tint[0]; mean.a = 1;
            string called = Goods.Name(kind)?.ToUpperInvariant() ?? ""; if (title.text != called) title.text = called; float wide = Mathf.Clamp(Mathf.Ceil(title.GetPreferredValues(called).x) + 16, 96, 216); plate.rectTransform.sizeDelta = title.rectTransform.sizeDelta = new Vector2(wide, 19); bool lit = !choosing || chosen; DeskKit.Tint(plate, done ? Go : lit ? Gold : Unlit); DeskKit.Tint(title, lit ? OnPlate : Gold);
            for (int k = 0; k < 3; k++) DeskKit.Tint(stars[k], k < rated ? Gold : Off);
            glass.Stand(kind - CocktailLook.First, shaken ? 92 : 150); shaker.Stand(Shaker, 214); Show(shaker.Home, shaken); Show(arrow, shaken); bool straining = mode == Mode.Mixing && step == strains; DeskKit.Tint(arrow, straining ? Gold : Off); shaker.Lines(shaken && !choosing && step > strains ? Off : Ink); glass.Lines(Ink);
            bool shaking = mode == Mode.Mixing && steps[step].What == BarRecipes.Shake; for (int k = 0; k < 4; k++) { Show(wave[k], shaking); if (shaking) { float side = k < 2 ? -1 : 1, far = k % 2; Place(wave[k].rectTransform, 214 + side * (31 + far * 7) - 4, Hero + 30 - far * 6, 7, 44 + far * 12); } }
            var v = glass.V; Put(garnish, garnishAt, 1, 28, -3); Put(touch, touchAt, -1, 25, -2); void Put(RawImage r, int at, float side, float size, float up) { bool on = at >= 0 && (choosing || at < step); Show(r, on); if (!on) return; var (sign, c) = SignOf(steps[at]); r.uvRect = Cut(sign); r.color = c; Centre(r, glass.At + side * v[5] * .92f - (side < 0 ? 3 : 0), Hero + v[4] + up, size); }
            // The row of signs.
            int n = steps.Length; float pitch = Mathf.Min(46, (Width - 2 * Pad - 8) / n); float X(int i) => Width / 2 + (i - (n - 1) / 2f) * pitch;
            for (int i = 0; i < 7; i++) { bool there = i < n, past = !choosing && i < step; Show(icon[i], there); Show(tick[i], there && past); if (!there) continue; var (sign, c) = SignOf(steps[i]); icon[i].uvRect = Cut(sign); if (past) c.a = .40f; icon[i].color = c; Centre(icon[i], X(i), Row, i == step && !choosing ? 28 : 27); Centre(tick[i], X(i) + 8, Row - 8, 15); }
            for (int i = 0; i < 6; i++) { bool there = i < n - 1; Show(thread[i], there); if (!there) continue; Place(thread[i].rectTransform, X(i) + 15, Row - .75f, pitch - 30, 1.5f); DeskKit.Tint(thread[i], !choosing && i < step ? Go : Thread); }
            bool present = mode == Mode.Mixing; Show(ringTrack, present); Show(ringFill, present); if (present) { Centre(ringTrack, X(step), Row, 44); Centre(ringFill, X(step), Row, 44); }
            // The one word; or the bottles by name, with their colours.
            Show(word, !choosing); if (!choosing) { string s = done ? L.T("Готово") : Word(steps[step]); if (word.text != s) word.text = s; DeskKit.Tint(word, done ? Go : Gold); float w = Mathf.Ceil(word.GetPreferredValues(s).x) + 2; Place(word.rectTransform, Mathf.Clamp((done ? Width / 2 : X(step)) - w / 2, Pad, Width - Pad - w), WordAt, w, 16); }
            float sum = 0; for (int k = 0; k < 2; k++) { bool there = choosing && k < poured; Show(dot[k], there); Show(name[k], there); if (!there) continue; string s = BottleName(steps[pours[k]].Which); if (name[k].text != s) name[k].text = s; float w = Mathf.Ceil(name[k].GetPreferredValues(s).x) + 2; name[k].rectTransform.sizeDelta = new Vector2(w, 16); sum += w + 13 + (k > 0 ? 14 : 0); }
            if (choosing) { float x = (Width - sum) / 2; for (int k = 0; k < poured; k++) { float w = name[k].rectTransform.sizeDelta.x; dot[k].color = tint[k]; Centre(dot[k], x + 4, WordAt + 8, 8); name[k].rectTransform.anchoredPosition = new Vector2(x + 13, WordAt); x += w + 27; } }
        }
        /// What is in the vessels at this moment.
        void Fill(float t)
        {
            var (mode, _, step, _, _) = drawn; bool choosing = mode == Mode.Choosing, whole = mode != Mode.Mixing; float run = Mathf.Clamp01(t); if (ringFill.gameObject.activeSelf) ringFill.fillAmount = run;
            float mixed = choosing || stirs < 0 ? 0 : step > stirs ? 1 : step == stirs ? run : 0, over = !shaken ? 0 : choosing || step > strains ? 1 : step == strains ? run : 0, keep = choosing ? 1 : 1 - over, top = 0, mark = 0, falls = -1; var tank = shaken ? shaker : glass; Color runs = Color.white;
            for (int k = 0; k < 2; k++)
            {
                if (k >= poured) { tank.Layer(k, 0, 0, mean); tank.ToCome(k, 0, 0, mean); continue; } float a = k / (float)poured, b = (k + 1) / (float)poured, part = whole || pours[k] < step ? 1 : pours[k] == step ? run : 0, end = a + (b - a) * part;
                tank.Layer(k, a * keep, end * keep, Color.Lerp(tint[k], mean, mixed)); tank.ToCome(k, end, b, tint[k]); if (part > 0) top = end * keep; if (!whole && pours[k] == step) { mark = b; if (run > 0) { falls = end; runs = tint[k]; } }
            }
            bool iced = ices >= 0 && (choosing || ices < step); tank.Ice(iced ? steps[ices].Which == 1 ? CrushedSign : IceSign : -1, top); tank.Mark(mark);
            if (shaken) { glass.Layer(0, 0, over, mean); glass.Layer(1, 0, 0, mean); glass.ToCome(0, over, 1, mean); glass.ToCome(1, 0, 0, mean); glass.Ice(-1, 0); glass.Mark(!whole && step == strains ? 1 : 0); }
            Show(stream, falls >= 0); if (falls >= 0) { float y = Hero + tank.Up(falls); Place(stream.rectTransform, tank.At - 1, y, 2, Head - 1 - y); runs.a = .95f; DeskKit.Tint(stream, runs); }
        }
    }
}
