using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // The one place for everything a guest has: a row of the game's own inventory cells where its three stand. The cells are
    // copies of the game's (its type, frame, colours), and move as its do: a spring when something changes, the empty ones
    // sunk by twenty. The game's own three are not touched, only not drawn meanwhile; where the world knows nothing of our
    // things (a visit without our server, the truck) there is no bar at all, and the stock inventory is as it was.
    [DefaultExecutionOrder(16100)]
    internal sealed class BagBar : MonoBehaviour
    {
        internal static BagBar Instance { get; private set; }
        internal readonly BagCells Cells = new();
        readonly List<BagThing> things = new();
        internal IReadOnlyList<BagThing> Things => things;
        /// For the checks and the first look: [kind, how many, 1 in the hand + 2 worn] one after another. Null: what one really has.
        internal static int[] Shown;
        internal static int PageNow { get; private set; }
        int pages = 1; internal static int Pages => Instance ? Instance.pages : 1;
        /// The cell the gamepad stands on (counted over all pages).
        internal static int Chosen = -1;
        internal static int ChosenKind => Instance && Instance.Cells.KindAt(Chosen) is var k && k >= 0 && Instance.things.Any(t => t.Kind == k) ? k : -1;
        /// The next cell with something in it, over the edge of the page as well.
        internal static void Walk(int by)
        {
            if (!Instance) return; var all = Instance.things.Select(t => Instance.Cells.CellOf(t.Kind)).Where(c => c >= 0).OrderBy(c => c).ToList(); if (all.Count == 0) { Chosen = -1; return; }
            int at = all.IndexOf(Chosen); if (at < 0) at = by > 0 ? all.FindIndex(c => c > Chosen) is var n && n >= 0 ? n : 0 : all.FindLastIndex(c => c < Chosen) is var m && m >= 0 ? m : all.Count - 1; else at = (at + by + all.Count) % all.Count;
            Chosen = all[at]; PageNow = Chosen / BagCells.Page;
        }
        /// What is put away next goes into this cell (its digit was pressed); and the last digit's cell.
        internal static int PutInto = -1, CellPressed = -1;

        sealed class Cell
        {
            internal RectTransform Root; internal Image Icon, Glow, Mark; internal TMP_Text Digit, Empty, Many; internal CanvasGroup Fade;
            internal int At, Kind = -2, Count = -1, Way = -1; internal bool Held, Worn, Wanted, Arrow; internal string Said = "", Number = "", Like, One;
            internal float X, FromX, ToX, Slide = 1, Sink, FromSink, ToSink, Sinking = 1, Spring = 9, Come, Lit;
        }
        readonly List<Cell> cells = new(); Cell arrow; GameObject nursery; InventoryUI ui; InventorySpot[] stock; CanvasGroup[] veils; float centre, spacing = 40, digitsOn = 1, turned = -9;
        static readonly AccessTools.FieldRef<SemiUI, Vector3> OwnScale = AccessTools.FieldRefAccess<SemiUI, Vector3>("originalScale");
        static readonly Dictionary<int, Sprite> icons = new(); static Sprite glow, dot;
        const float WordUp = 66, Sunk = -20, Raised = 5, SpringTime = .2f, Hidden = -46;

        void OnEnable() => Instance = this;
        void OnDisable() { Drop(); if (Instance == this) Instance = null; }
        void OnDestroy() { foreach (var s in icons.Values) if (s) { Destroy(s.texture); Destroy(s); } icons.Clear(); cooking.Clear(); if (glow) { Destroy(glow.texture); Destroy(glow); } if (dot) { Destroy(dot.texture); Destroy(dot); } glow = dot = null; }

        static bool Wanted => Shown != null || GoodsStage.Active;
        /// The bar stands in for the game's own three.
        internal static bool Mine => Instance && Instance.stock != null;
        /// Whether the digits are the bar's now (not a game's, a vote's, a lens'...).
        internal static bool DigitsFree = true;

        void Read()
        {
            things.Clear();
            if (Shown != null) { for (int i = 0; i + 2 < Shown.Length; i += 3) things.Add(new BagThing { Kind = Shown[i], Count = Shown[i + 1], Held = (Shown[i + 2] & 1) != 0, Worn = (Shown[i + 2] & 2) != 0 }); return; }
            GoodsStage.Things(things);
        }
        Func<int, bool> foreign;
        /// A stock item lies in this one of the game's slots: that cell stays the game's.
        bool Foreign(int cell) => cell < 3 && stock != null && stock[cell] && stock[cell].IsOccupied();

        void LateUpdate()
        {
            if (!Wanted || !InventoryUI.instance) { Drop(); return; }
            if (!Built()) return;
            Ahead(); Read(); bool changed = Cells.Update(things, Time.unscaledTime, foreign ??= Foreign); if (PutInto >= 0) { int k = things.FindIndex(t => t.Passing); if (k >= 0) changed |= Cells.Move(things[k].Kind, PutInto, things); PutInto = -1; } if (changed && Shown == null) BagMemory.Keep(Cells);
            if (Pad.On && ChosenKind < 0) { int held = things.FindIndex(t => t.Held); if (held >= 0) Chosen = Cells.CellOf(things[held].Kind); else if (things.Count > 0) Walk(1); }
            int now = Mark(); if (now != laid) { laid = now; Layout(); } bool seen = !ui.isHidden; float dt = Mathf.Min(Time.deltaTime, .05f);
            digitsOn = Mathf.MoveTowards(digitsOn, DigitsFree ? 1 : 0, dt * 6);
            for (int i = cells.Count - 1; i >= 0; i--) if (!Move(cells[i], dt, seen)) { Destroy(cells[i].Root.gameObject); cells.RemoveAt(i); }
            if (arrow != null && !Move(arrow, dt, seen)) { Destroy(arrow.Root.gameObject); arrow = null; }
            Word(dt);
        }

        /// What the row was laid out for: nothing is made anew while it stays the same.
        int laid = -1;
        int Mark()
        {
            unchecked
            {
                int h = 17 * 31 + PageNow; h = h * 31 + spacing.GetHashCode(); h = h * 31 + centre.GetHashCode(); for (int i = 0; i < 3; i++) h = h * 31 + (Foreign(i) ? 1 : 0); bool pictures = true;
                foreach (var t in things) { h = h * 31 + t.Kind; h = h * 31 + t.Count; h = h * 31 + (t.Held ? 1 : 0) + (t.Worn ? 2 : 0); h = h * 31 + Cells.CellOf(t.Kind); pictures &= icons.TryGetValue(t.Kind, out var s) && s; }
                // (Pictures are taken in the first seconds of the visit: until all are there it looks again.)
                return pictures ? h : h * 31 + Time.frameCount / 20;
            }
        }

        // ---- the row
        void Layout()
        {
            int top = -1; foreach (var t in things) top = Mathf.Max(top, Cells.CellOf(t.Kind)); pages = top < BagCells.Page ? 1 : top / BagCells.Page + 1; PageNow = Mathf.Clamp(PageNow, 0, pages - 1);
            int first = PageNow * BagCells.Page; foreach (var c in cells) c.Wanted = false; int shown = 0;
            for (int i = 0; i < BagCells.Page; i++)
            {
                int at = first + i, kind = Cells.KindAt(at); BagThing? has = null; foreach (var t in things) if (t.Kind == kind) has = t;
                bool foreign = PageNow == 0 && Foreign(i); if (has == null && i >= 3 && !foreign) continue;
                var c = cells.FirstOrDefault(q => q.At == at); if (c == null) { cells.Add(c = Make(at)); c.X = c.ToX = float.NaN; }
                c.Wanted = true; c.Number = (i + 1).ToString(); Fill(c, foreign ? -1 : has?.Kind ?? -1, has?.Count ?? 0, has?.Held ?? false, has?.Worn ?? false); c.Root.gameObject.name = "Cabaret cell " + (at + 1); shown++;
            }
            if (pages > 1) { arrow ??= Make(-1); arrow.Arrow = arrow.Wanted = true; arrow.Number = "0"; arrow.Many.text = (PageNow + 1) + "/" + pages; shown++; } else if (arrow != null) arrow.Wanted = false;
            // Where each stands: the row keeps its middle where the game's three have theirs.
            int k = 0; foreach (var c in cells.OrderBy(q => q.At)) if (c.Wanted) Stand(c, centre + (k++ - (shown - 1) * .5f) * spacing); if (arrow != null && arrow.Wanted) Stand(arrow, centre + (k - (shown - 1) * .5f) * spacing);
        }
        static void Stand(Cell c, float x) { if (float.IsNaN(c.X)) { c.X = c.FromX = c.ToX = x; c.Slide = 1; return; } if (Mathf.Abs(c.ToX - x) > .01f) { c.FromX = c.X; c.ToX = x; c.Slide = 0; } }
        void Fill(Cell c, int kind, int count, bool held, bool worn)
        {
            if (c.Kind == kind && c.Count == count && c.Held == held && c.Worn == worn && (kind < 0 || c.Icon.enabled)) return;
            var icon = kind >= 0 ? Icon(kind) : null; bool first = c.Kind == -2; c.Kind = kind; c.Count = count; c.Held = held; c.Worn = worn;
            c.Icon.sprite = icon; c.Icon.enabled = icon; c.Empty.enabled = !icon; c.Many.text = count > 1 ? Times(c.Many) + count : ""; c.Mark.enabled = worn; if (!first) c.Spring = 0;
        }
        static string Times(TMP_Text t) => t.font && t.font.HasCharacter('×', true) ? "×" : "x";
        /// As the game's own: InventorySpot.UpdateUI and StateEmpty, SemiUI's spring and its ease of a quarter of a second.
        bool Move(Cell c, float dt, bool seen)
        {
            var ease = AssetManager.instance ? AssetManager.instance.animationCurveInOut : null; float E(float t) => ease != null ? ease.Evaluate(t) : Mathf.SmoothStep(0, 1, t);
            c.Come = Mathf.MoveTowards(c.Come, c.Wanted ? 1 : 0, dt * 4); if (!c.Wanted && c.Come <= 0) return false;
            c.Slide = Mathf.Min(1, c.Slide + dt * 4); if (!float.IsNaN(c.FromX)) c.X = Mathf.LerpUnclamped(c.FromX, c.ToX, E(c.Slide));
            bool chosen = Pad.Layer && !c.Arrow && c.At == Chosen; float sink = c.Arrow ? 0 : c.Kind < 0 ? Sunk : c.Held || chosen ? Raised : 0; if (c.ToSink != sink) { c.FromSink = c.Sink; c.ToSink = sink; c.Sinking = 0; } c.Sinking = Mathf.Min(1, c.Sinking + dt * 4); c.Sink = Mathf.LerpUnclamped(c.FromSink, c.ToSink, E(c.Sinking));
            float spring = 0; if (c.Spring < SpringTime) { float t = c.Spring / SpringTime; spring = .5f * Mathf.Sin(2 * (1 - t) * t * Mathf.PI * 2) * (1 - t); c.Spring += dt; }
            var own = stock[0] ? OwnScale(stock[0]) : Vector3.one; float come = E(c.Come); if (own == Vector3.zero) own = Vector3.one; c.Root.localScale = own * ((1 + spring) * Mathf.Lerp(.6f, 1, come));
            c.Root.localPosition = new Vector3(c.X, rest + c.Sink + Mathf.Lerp(Hidden, 0, come), 0); c.Fade.alpha = come;
            c.Lit = Mathf.MoveTowards(c.Lit, c.Held ? 1 : 0, dt * 5); c.Glow.enabled = c.Lit > 0; if (c.Lit > 0) c.Glow.color = new Color(1, .80f, .42f, .50f * E(c.Lit));
            Label(c); if (c.Root.gameObject.activeSelf != seen) c.Root.gameObject.SetActive(seen); return true;
        }

        // ---- what the shop has to say («Сначала освободите руку»), above the hint and as long as it is news // loc:keep
        TMP_Text word; float wordTill = -9; string wordSaid = "";
        internal static void Say(string what) { if (!Instance) return; Instance.wordSaid = what ?? ""; Instance.wordTill = Time.unscaledTime + Mathf.Clamp(1.4f + Instance.wordSaid.Length * .035f, 2, 4.5f); }
        void Word(float dt)
        {
            float left = wordTill - Time.unscaledTime; if (left <= 0) { if (word && word.gameObject.activeSelf) word.gameObject.SetActive(false); return; }
            if (!word)
            {
                var like = ItemInfoUI.instance ? ItemInfoUI.instance.GetComponent<TextMeshProUGUI>() : null; if (!like) return;
                var go = new GameObject("Cabaret words", typeof(RectTransform), typeof(TextMeshProUGUI)) { layer = ui.gameObject.layer }; go.transform.SetParent(ui.transform, false); word = go.GetComponent<TextMeshProUGUI>();
                word.font = DjHud.Alphabet(like.font); word.fontSize = 13; word.alignment = TextAlignmentOptions.Center; word.color = new Color(1, .88f, .58f); word.textWrappingMode = TextWrappingModes.NoWrap; word.overflowMode = TextOverflowModes.Overflow; word.raycastTarget = false; word.rectTransform.sizeDelta = new Vector2(420, 18); Edge(word);
            }
            if (!word.gameObject.activeSelf) word.gameObject.SetActive(true); string caps = wordSaid.ToUpperInvariant(); if (word.text != caps) word.text = caps;
            word.rectTransform.localPosition = new Vector3(centre, rest + WordUp, 0); word.alpha = Mathf.Clamp01(left * 4);
        }
        /// A dark rim, for snow and bright rugs behind it.
        static void Edge(TMP_Text t) { var m = t.fontMaterial; if (m.HasProperty(ShaderUtilities.ID_OutlineWidth)) { m.EnableKeyword(ShaderUtilities.Keyword_Outline); m.SetFloat(ShaderUtilities.ID_OutlineWidth, .22f); m.SetColor(ShaderUtilities.ID_OutlineColor, new Color(.02f, .02f, .04f, .9f)); } }

        // ---- the digit of a cell, or the button of the pad that has it
        static readonly AccessTools.FieldRef<InventoryUI, TMP_Text[]> StockDigits = AccessTools.FieldRefAccess<InventoryUI, TMP_Text[]>("bindingLabels");
        TMP_Text[] digits; float rest;
        void Label(Cell c)
        {
            int place = c.Arrow ? 9 : c.At % BagCells.Page; var like = digits != null && place < digits.Length ? digits[place] : digits?[0]; if (!like) return;
            bool chosen = Pad.On && !c.Arrow && c.At == Chosen && Pad.Layer; int way = chosen ? 2 : Pad.On ? 1 : 0;
            if (c.Way != way || !ReferenceEquals(c.Like, like.text) || !ReferenceEquals(c.One, digits[0].text))
            {
            c.Way = way; c.Like = like.text; c.One = digits[0].text; string text; if (Pad.On) text = chosen ? Pad.Word("buttonWest") : place < 3 && !c.Arrow ? like.text : ""; else text = place < 3 ? like.text : digits[0].text.Contains("1") ? digits[0].text.Replace("1", c.Number) : c.Number;
            if (c.Said != text) { c.Said = text; c.Digit.text = text; }
            }
            if (c.Digit.fontSize != like.fontSize) c.Digit.fontSize = like.fontSize; if (c.Many.fontSize != like.fontSize) c.Many.fontSize = like.fontSize;
            float on = Pad.On ? 1 : digitsOn; if (Mathf.Abs(c.Digit.alpha - on) > .004f) c.Digit.alpha = on;
        }

        // ---- made of the game's own
        bool Built()
        {
            if (ui == InventoryUI.instance && stock != null && stock[0]) { Measure(); return true; }
            Drop(); ui = InventoryUI.instance; digits = StockDigits(ui); var spots = ui.GetComponentsInChildren<InventorySpot>(true).OrderBy(s => s.inventorySpotIndex).ToArray();
            if (spots.Length < 3 || digits == null || digits.Any(d => !d) || spots.Any(s => !s.noItem) || !LevelGenerator.Instance || !LevelGenerator.Instance.Generated) { ui = null; return false; }
            stock = spots; nursery = new GameObject("Cabaret cells"); nursery.SetActive(false); nursery.transform.SetParent(transform, false); veils = new CanvasGroup[3];
            for (int i = 0; i < 3; i++) { veils[i] = spots[i].gameObject.GetComponent<CanvasGroup>() ?? spots[i].gameObject.AddComponent<CanvasGroup>(); veils[i].alpha = 0; }
            if (Shown == null) BagMemory.Recall(Cells); Measure(); return true;
        }
        void Measure() { spacing = Mathf.Abs(stock[2].transform.localPosition.x - stock[0].transform.localPosition.x) * .5f; if (spacing < 20) spacing = 40; centre = stock[1].transform.localPosition.x; rest = stock[0].showPosition.y; }
        /// Everything as it was: the cells gone, the game's own three drawn again.
        void Drop()
        {
            foreach (var c in cells) if (c.Root) Destroy(c.Root.gameObject); cells.Clear(); if (arrow != null && arrow.Root) Destroy(arrow.Root.gameObject); arrow = null; if (nursery) Destroy(nursery); if (word) Destroy(word.gameObject);
            if (veils != null) foreach (var v in veils) if (v) { v.alpha = 1; Destroy(v); } veils = null; stock = null; ui = null; digits = null; laid = -1;
        }
        Cell Make(int at)
        {
            var from = stock[Mathf.Clamp(at < 0 ? 1 : at % BagCells.Page, 0, 2)]; var go = Instantiate(from.gameObject, nursery.transform, false); var spot = go.GetComponent<InventorySpot>(); var c = new Cell { At = at, Empty = spot.noItem };
            c.Icon = go.GetComponentInChildren<Image>(true); c.Digit = go.GetComponentsInChildren<InputGlyphText>(true).Select(g => g.GetComponent<TMP_Text>()).FirstOrDefault(t => t && t != c.Empty);
            foreach (var b in go.GetComponentsInChildren<BatteryVisualLogic>(true)) DestroyImmediate(b.gameObject); foreach (var g in go.GetComponentsInChildren<InputGlyphText>(true)) DestroyImmediate(g);
            DestroyImmediate(spot); foreach (var v in go.GetComponentsInChildren<Photon.Pun.PhotonView>(true)) DestroyImmediate(v);
            c.Fade = go.GetComponent<CanvasGroup>(); if (!c.Fade) c.Fade = go.AddComponent<CanvasGroup>(); c.Fade.alpha = 0; c.Root = (RectTransform)go.transform; c.Empty.gameObject.SetActive(true); c.Icon.gameObject.SetActive(true); c.Icon.preserveAspect = true; c.Icon.color = Color.white;
            var on = c.Icon.transform.parent; var size = c.Icon.rectTransform.rect.size; var place = c.Icon.rectTransform.localPosition;
            Image Add(string name, Sprite s, Vector2 much, Vector3 where, int order) { var i = new GameObject(name, typeof(RectTransform), typeof(Image)) { layer = go.layer }.GetComponent<Image>(); i.transform.SetParent(on, false); i.sprite = s; i.raycastTarget = false; i.rectTransform.sizeDelta = much; i.transform.localPosition = where; i.transform.localScale = c.Icon.transform.localScale; if (order >= 0) i.transform.SetSiblingIndex(order); i.enabled = false; return i; }
            c.Glow = Add("Light behind", Soft(), size * 1.7f, place, 0); c.Mark = Add("Worn", Dot(), size * .20f, place + (Vector3)Vector2.Scale(new Vector2(size.x * .40f, size.y * .40f), c.Icon.transform.localScale), -1); c.Mark.color = new Color(1, .83f, .42f);
            // The cell's digit and how many there are stand inside it, on the strip the picture leaves free: the digit always at the left,
            // the count always at the right, one size, and nothing over an edge or over the picture.
            c.Many = Instantiate(c.Digit.gameObject, c.Digit.transform.parent, false).GetComponent<TMP_Text>(); c.Many.name = "How many"; c.Many.text = ""; var box = c.Root.rect;
            void Low(TMP_Text t, bool right)
            {
                t.alignment = right ? TextAlignmentOptions.BaselineRight : TextAlignmentOptions.BaselineLeft; t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow;
                t.rectTransform.pivot = new Vector2(right ? 1 : 0, .5f); t.rectTransform.localPosition = new Vector3(right ? box.xMax - 2.4f : box.xMin + 2.4f, box.yMin + 2.6f, 0); Edge(t);
            }
            Low(c.Digit, false); Low(c.Many, true);
            if (at < 0) { c.Arrow = true; c.Empty.text = "›"; if (c.Empty.font && !c.Empty.font.HasCharacter('›', true)) c.Empty.text = ">"; c.Icon.enabled = false; c.Empty.enabled = true; c.X = float.NaN; }
            go.transform.SetParent(ui.transform, false); go.SetActive(true); return c;
        }

        static int madeAt = -1; static readonly Dictionary<int, System.Threading.Tasks.Task<BagIcon.Dish>> cooking = new();
        /// One picture at a time, long before it is asked for.
        static void Ahead() { if (Time.frameCount % 3 != 0) return; foreach (var k in Goods.All) if (!icons.ContainsKey(k.Kind) && Goods.Picture(k.Kind)) { Icon(k.Kind); return; } }
        static Sprite Icon(int kind)
        {
            // Read here, worked out on another thread, made a picture here: one step a frame, nobody feels it.
            if (icons.TryGetValue(kind, out var s) && s) return s; if (Time.frameCount == madeAt) return null;
            if (cooking.TryGetValue(kind, out var pot)) { if (!pot.IsCompleted) return null; madeAt = Time.frameCount; cooking.Remove(kind); if (pot.IsFaulted) { Debug.LogWarning("[Starlight Cabaret] picture for the bar " + kind + ": " + pot.Exception?.InnerException?.Message); return icons[kind] = BagIcon.Plain(Goods.Picture(kind), kind); } return icons[kind] = BagIcon.Serve(pot.Result, kind); }
            var t = Goods.Picture(kind); if (!t) return null; madeAt = Time.frameCount; var raw = t.GetPixels32(); int w = t.width; cooking[kind] = System.Threading.Tasks.Task.Run(() => BagIcon.Cook(raw, w, kind == Classic.Sparkler)); return null;
        }
        /// Its picture is another one now (TheYear.cs): worked out anew, and put where the old one stands.
        internal static void Again(int kind)
        {
            cooking.Remove(kind); var t = Goods.Picture(kind); if (!Instance || !t || !icons.ContainsKey(kind)) return; var raw = t.GetPixels32(); int w = t.width; Instance.StartCoroutine(Put(kind, System.Threading.Tasks.Task.Run(() => BagIcon.Cook(raw, w, false))));
        }
        static System.Collections.IEnumerator Put(int kind, System.Threading.Tasks.Task<BagIcon.Dish> pot)
        {
            while (!pot.IsCompleted) yield return null; if (pot.IsFaulted) { Debug.LogWarning("[Starlight Cabaret] picture for the bar " + kind + ": " + pot.Exception?.InnerException?.Message); yield break; } if (!icons.TryGetValue(kind, out var old)) yield break; var s = icons[kind] = BagIcon.Serve(pot.Result, kind);
            foreach (var c in Instance.cells) if (c.Icon.sprite == old) c.Icon.sprite = s; if (old) { Destroy(old.texture); Destroy(old); }
        }
        static Sprite Round(string name, int n, Func<float, float> of)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp }; var p = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float r = new Vector2(x + .5f - n * .5f, y + .5f - n * .5f).magnitude / (n * .5f); p[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(of(r)))); }
            t.SetPixels32(p); t.Apply(false, true); return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
        }
        static Sprite Soft() => glow ? glow : glow = Round("Light behind a cell", 64, r => Mathf.Pow(Mathf.Clamp01(1 - r), 1.6f));
        static Sprite Dot() => dot ? dot : dot = Round("Worn", 32, r => Mathf.Clamp01((.92f - r) * 12));

        // ---- the page
        internal static void Turn(int by = 1) { if (Pages > 1) { PageNow = (PageNow + by + Pages) % Pages; if (Instance) { Instance.turned = Time.unscaledTime; if (Instance.arrow != null) Instance.arrow.Spring = 0; } } }
        internal static void ShowPageOf(int kind) { if (Instance && Instance.Cells.CellOf(kind) is var at && at >= 0) PageNow = at / BagCells.Page; }
        /// The kind a digit of this page takes (1 to 9), or -1.
        internal static int KindOfDigit(int digit) { if (!Instance) return -1; CellPressed = PageNow * BagCells.Page + digit - 1; int k = Instance.Cells.KindAt(PageNow * BagCells.Page + digit - 1); return k >= 0 && Instance.things.Any(t => t.Kind == k) ? k : -1; }
        /// Whether pressing this digit now does something in the bar.
        internal static bool Has(int digit) => Instance && DigitsFree && digit >= 0 && (digit == 0 ? Pages > 1 || GoodsStage.Old(0) >= 0 : Instance.Cells.KindAt(PageNow * BagCells.Page + digit - 1) is var k && k >= 0 && Instance.things.Any(t => t.Kind == k) || GoodsStage.Old(digit) >= 0);
        /// The cross's own arrow for one of the first three cells of this page, as the game draws it; null: it is walked to.
        internal static string PadGlyph(int kind) { int at = Instance ? Instance.Cells.CellOf(kind) : -1, place = at % BagCells.Page; return at >= 0 && at / BagCells.Page == PageNow && place < 3 && Instance.digits != null ? Instance.digits[place].text : null; }
        internal static string DigitOf(int kind) { int at = Instance ? Instance.Cells.CellOf(kind) : -1; return at < 0 ? "" : (at % BagCells.Page + 1).ToString(); }

        /// For the checks: what stands on the screen, one line a cell; and how the game's own slot is made.
        internal static string Seen()
        {
            if (!Instance || Instance.stock == null) return "no bar"; var b = new StringBuilder("page " + (PageNow + 1) + "/" + Pages + " spacing " + Instance.spacing.ToString("0.0") + " digits " + Instance.digitsOn.ToString("0.0") + (GoodsStage.Taken is { Length: > 0 } why ? " TAKEN BY " + why : ""));
            foreach (var c in Instance.cells.OrderBy(q => q.At)) b.Append("\n  cell ").Append(c.At + 1).Append(" «").Append(c.Said).Append("» kind ").Append(c.Kind).Append(" ×").Append(c.Count).Append(c.Held ? " held" : "").Append(c.Worn ? " worn" : "").Append(c.Icon.enabled ? "" : " EMPTY").Append(" x ").Append(c.X.ToString("0")).Append(" y ").Append(c.Root.localPosition.y.ToString("0"));
            return b.ToString();
        }
        internal static string Made()
        {
            var u = InventoryUI.instance; if (!u) return "no inventory"; var b = new StringBuilder(); void Walk(Transform t, int deep)
            {
                b.Append(' ', deep * 2).Append(t.name).Append(t.gameObject.activeSelf ? "" : " (off)").Append(" at ").Append(t.localPosition.ToString("0.0")).Append(" scale ").Append(t.localScale.ToString("0.00")); if (t is RectTransform r) b.Append(" size ").Append(r.rect.size.ToString("0.0"));
                foreach (var c in t.GetComponents<Component>()) if (!(c is Transform)) { b.Append(" | ").Append(c.GetType().Name); if (c is TMP_Text x) b.Append(" «").Append(x.text).Append("» ").Append(x.font ? x.font.name : "-").Append(' ').Append(x.fontSize).Append(' ').Append(x.color).Append(x.enabled ? "" : " off").Append(' ').Append(x.alignment); if (c is Image i) b.Append(' ').Append(i.sprite ? i.sprite.name : "-").Append(' ').Append(i.color).Append(i.enabled ? "" : " off"); }
                b.Append('\n'); if (deep < 4) foreach (Transform c in t) Walk(c, deep + 1);
            }
            Walk(u.transform, 0); var canvas = u.GetComponentInParent<Canvas>(); if (canvas) b.Append("canvas ").Append(canvas.name).Append(' ').Append(canvas.renderMode).Append(" scale ").Append(canvas.scaleFactor).Append(" size ").Append(((RectTransform)canvas.transform).rect.size); return b.ToString();
        }
    }

    /// The cells of this evening outlive a lost connection and a restart of the game: the hand has learned them.
    internal static class BagMemory
    {
        const string Key = "StarlightCabaret.BagCells"; static string kept;
        static string Evening => (string)NativeCabaretClient.World?["room"] + "|" + DateTime.Now.AddHours(-9).ToString("yyyyMMdd");
        internal static void Keep(BagCells cells) { string now = Evening + "|" + cells.Save(); if (now == kept) return; kept = now; PlayerPrefs.SetString(Key, now); }
        internal static void Recall(BagCells cells) { cells.Clear(); var parts = PlayerPrefs.GetString(Key, "").Split('|'); if (parts.Length == 3 && parts[0] + "|" + parts[1] == Evening) cells.Load(parts[2]); }
    }

    /// The game asks how many of its slots are taken to know how high its hint line stands. With the bar in their place it is told what
    /// lies in the bar; else the line would run through the cells.
    [HarmonyPatch(typeof(Inventory), nameof(Inventory.InventorySpotsOccupied))]
    internal static class BagBarOccupied { static void Postfix(ref int __result) { if (BagBar.Mine && BagBar.Instance.Things.Count > 0) __result = Mathf.Max(__result, 1); } }

    /// 5 to 9 and 0 are the game's faces as well, and those stay on until pressed again: whoever took the thing out of cell five made a
    /// face at everybody. One press is one thing: a digit with a thing in the bar is the bar's, any other makes its face as ever, and so does the wheel.
    /// Only a face that is on already may always be switched off by its digit, whatever has come to lie there since.
    [HarmonyPatch]
    internal static class BagFaces
    {
        static readonly AccessTools.FieldRef<InputManager, Dictionary<InputKey, UnityEngine.InputSystem.InputAction>> Actions = AccessTools.FieldRefAccess<InputManager, Dictionary<InputKey, UnityEngine.InputSystem.InputAction>>("inputActions");
        static readonly int[] digits = new int[6]; static float read = -99;
        static readonly AccessTools.FieldRef<PlayerExpression, List<PlayerExpression.ToggleExpressionInput>> Faces = AccessTools.FieldRefAccess<PlayerExpression, List<PlayerExpression.ToggleExpressionInput>>("inputToggleList");
        static bool On(InputKey key)
        {
            var mine = PlayerAvatar.instance ? PlayerAvatar.instance.playerExpression : null; if (!mine) return false; foreach (var f in Faces(mine)) if (f.inputKey == key && f.active) return true; return false;
        }
        /// The digit a player has this face on now (they can be put on other keys), or -1.
        static int Digit(InputKey key)
        {
            if (Time.unscaledTime - read > 1)
            {
                read = Time.unscaledTime; for (int i = 0; i < digits.Length; i++)
                { digits[i] = -1; if (Actions(InputManager.instance).TryGetValue(InputKey.Expression1 + i, out var a) && a.bindings.Count > 0 && a.bindings[0].effectivePath is { } p && p.StartsWith("<Keyboard>/") && int.TryParse(p.Substring(11), out int d) && d <= 9) digits[i] = d; }
            }
            return digits[key - InputKey.Expression1];
        }
        static bool Prefix(InputKey key, ref bool __result)
        {
            if (key < InputKey.Expression1 || key > InputKey.Expression6 || !BagBar.Mine || Pad.On || !InputManager.instance || !BagBar.Has(Digit(key)) || On(key)) return true; __result = false; return false;
        }
        static IEnumerable<System.Reflection.MethodBase> TargetMethods() { yield return AccessTools.Method(typeof(SemiFunc), nameof(SemiFunc.InputDown)); yield return AccessTools.Method(typeof(SemiFunc), nameof(SemiFunc.InputHold)); }
    }

    /// A picture for a cell as small as a thumb: the photograph of the real thing (GoodsStage.cs), cut to the thing itself, as bright
    /// as the others, with a breath of light round it, so that wine and glass are seen in a dark hall and tin on the snow.
    internal static class BagIcon
    {
        const int Room = 28; // round the photograph, for the light
        internal struct Dish { internal Color32[] Pixels; internal int N; internal Rect Cut; }
        internal static Dish Cook(Color32[] p, int w, bool spark)
        {
            int n = w + 2 * Room; var c = new Vector4[n * n]; var many = new int[256]; int solid = 0;
            for (int y = 0; y < w; y++) for (int x = 0; x < w; x++)
            {
                var q = p[y * w + x]; int top = Mathf.Max(q.r, Mathf.Max(q.g, q.b)); if (q.a > 60) { many[top]++; solid++; }
                // (What is clear as glass has hardly any cover of its own: what shines on it is seen all the same.)
                c[(y + Room) * n + x + Room] = new Vector4(q.r, q.g, q.b, Mathf.Max(q.a, Mathf.Min(255, top * 1.25f))) / 255f;
            }
            int bright = 255, over = solid / 12; for (; bright > 1 && over > 0; bright--) over -= many[bright]; float gain = Mathf.Clamp(225f / bright, 1, 2.8f);
            for (int i = 0; i < c.Length; i++) { var q = c[i]; if (q.w <= 0) continue; for (int k = 0; k < 3; k++) q[k] = Mathf.Pow(Mathf.Min(1, q[k] * gain), .86f); c[i] = q; }
            if (spark) Star(c, n);
            int left = n, right = 0, low = n, high = 0; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) if (c[y * n + x].w > .10f) { if (x < left) left = x; if (x > right) right = x; if (y < low) low = y; if (y > high) high = y; }
            if (right <= left) { left = low = 0; right = high = n - 1; }
            var soft = new float[n * n]; for (int i = 0; i < soft.Length; i++) soft[i] = c[i].w; for (int round = 0; round < 3; round++) Blur(soft, n, Mathf.Max(2, n / 70));
            var o = new Color32[n * n]; var light = new Vector3(1, .93f, .80f);
            for (int i = 0; i < o.Length; i++)
            {
                float a = c[i].w, halo = Mathf.Clamp01(soft[i] * 1.8f) * .38f * (1 - a), all = a + halo; if (all <= .002f) { o[i] = new Color32(255, 238, 205, 0); continue; }
                var mix = ((Vector3)c[i] * a + light * halo) / all; o[i] = new Color(mix.x, mix.y, mix.z, all);
            }
            // Square, round the thing, so that a long one and a round one fill their cells alike.
            float size = Mathf.Min(n, Mathf.Max(right - left, high - low) + n * .07f), x0 = Mathf.Clamp((left + right) * .5f - size * .5f, 0, n - size), y0 = Mathf.Clamp((low + high) * .5f - size * .5f, 0, n - size);
            return new Dish { Pixels = o, N = n, Cut = new Rect(x0, y0, size, size) };
        }
        internal static Sprite Serve(Dish d, int kind)
        {
            var t = new Texture2D(d.N, d.N, TextureFormat.RGBA32, true) { name = "Bag " + kind, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, mipMapBias = -.5f }; t.SetPixels32(d.Pixels); t.Apply(true, false);
            var s = Sprite.Create(t, d.Cut, new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect); s.name = t.name; return s;
        }
        /// The photograph as it is, should the work on it ever fail.
        internal static Sprite Plain(Texture2D from, int kind)
        {
            var t = new Texture2D(from.width, from.height, TextureFormat.RGBA32, true) { name = "Bag " + kind, wrapMode = TextureWrapMode.Clamp }; t.SetPixels32(from.GetPixels32()); t.Apply(true, false);
            var s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect); s.name = t.name; return s;
        }
        /// A sparkler is known by its spark, not by its wire.
        static void Star(Vector4[] c, int n)
        {
            int at = -1; for (int i = c.Length - 1; i >= 0 && at < 0; i--) if (c[i].w > .4f) at = i; if (at < 0) return; float cx = at % n, cy = at / n - n * .05f, r = n * .21f;
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float dx = x - cx, dy = y - cy, d = Mathf.Sqrt(dx * dx + dy * dy) / r; if (d > 1.2f) continue; float a = Mathf.Atan2(dy, dx), ray = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 4 + .3f)), 14) * Mathf.Clamp01(1.05f - d) + Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 5 + 1.1f)), 22) * Mathf.Clamp01(.8f - d) + Mathf.Clamp01(1 - d * 3.4f) * 1.6f;
                float s = Mathf.Clamp01(ray); if (s <= .02f) continue; var q = c[y * n + x]; var hot = Vector4.Lerp(new Vector4(1, .72f, .30f, 1), new Vector4(1, .98f, .88f, 1), Mathf.Clamp01(1.3f - d * 1.6f)); float all = Mathf.Max(q.w, s); var mixed = Vector4.Lerp(q, hot, s); mixed.w = all; c[y * n + x] = mixed;
            }
        }
        static void Blur(float[] v, int n, int r)
        {
            var line = new float[n]; float share = 1f / (2 * r + 1);
            for (int way = 0; way < 2; way++) for (int j = 0; j < n; j++)
            {
                float sum = 0; for (int i = -r; i <= r; i++) sum += i < 0 || i >= n ? 0 : v[way == 0 ? j * n + i : i * n + j];
                for (int i = 0; i < n; i++) { line[i] = sum * share; int a = i + r + 1, b = i - r; if (a < n) sum += v[way == 0 ? j * n + a : a * n + j]; if (b >= 0) sum -= v[way == 0 ? j * n + b : b * n + j]; }
                for (int i = 0; i < n; i++) v[way == 0 ? j * n + i : i * n + j] = line[i];
            }
        }
    }
}
