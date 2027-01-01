using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Bit = StarlightCabaret.GoodsStage.Bit;

namespace StarlightCabaret
{
    // The bar as the world tells of it (Server/src/bar.rs: `bar`, `bar_orders`), where its things are (Server/data/bar.json, the room's own file)
    // and what is asked of it. What the bartender's hands do is in BarMix.cs.
    internal static class BarWorld
    {
        internal static bool Supported => NativeCabaretClient.Implements("bar") && Plan != null;
        internal static JObject State => NativeCabaretClient.World?["bar"] as JObject;
        internal static bool SelfService => (bool?)State?["self"] == true;
        static string RoleOf(int actor) => (string)(NativeCabaretClient.World?["players"] as JArray)?.FirstOrDefault(p => (int)p["actor"] == actor)?["role"]?["kind"];
        internal static bool IsBartender(int actor) => RoleOf(actor) == "bartender";
        internal static bool Mine => (string)StageRoles.Mine?["role"]?["kind"] == "bartender";
        internal static bool Host => (string)StageRoles.Mine?["role"]?["kind"] == "host";
        internal static bool MayMix => Mine || SelfService;
        /// Somebody keeps the bar this evening, or everybody may: the grille is up.
        /// Somebody is at work here (whom a coin in the jar goes to).
        internal static bool Manned => (NativeCabaretClient.World?["players"] as JArray)?.Any(p => (string)p["role"]?["kind"] == "bartender") == true;
        internal static bool Open => SelfService || (NativeCabaretClient.World?["players"] as JArray)?.Any(p => (string)p["role"]?["kind"] == "bartender") == true;

        static JObject plan; static bool read;
        internal static JObject Plan
        {
            get
            {
                if (read) return plan; read = true; using var s = typeof(BarWorld).Assembly.GetManifestResourceStream("Bar.plan.json"); if (s == null) return null;
                using var r = new StreamReader(s); try { plan = JObject.Parse(r.ReadToEnd()); } catch (System.Exception e) { Debug.LogWarning("[Starlight Cabaret] Bar plan: " + e.Message); } return plan;
            }
        }
        /// [x, y, z(, turn)] in the map's measure.
        internal static Vector3 At(JToken p) => CabaretPlugin.Origin + new Vector3((float)p[0], (float)p[1], (float)p[2]);
        static (Vector3 at, float face)[] places;
        internal static (Vector3 at, float face)[] Places => places ??= ((JArray)Plan["counter"]["places"]).Select(p => (At(p), (float)p[3])).ToArray();
        internal static Vector3 Jar => At(Plan["jar"]);
        internal static Vector3 Menu => At(Plan["menu"]);
        /// Where a tool of the room stands (its name in the plan).
        internal static Vector3 Tool(string name) { foreach (var t in Plan["tools"]) if ((string)t[0] == name) return CabaretPlugin.Origin + new Vector3((float)t[1], (float)t[2], (float)t[3]); return Vector3.zero; }
        /// The round table in the middle, its top.
        internal static Vector3 Tower { get { var t = Plan["tables"][1]; return CabaretPlugin.Origin + new Vector3((float)t["x"], .745f, (float)t["z"]); } }
        internal static bool Behind(Vector3 at) { var b = Plan["counter"]["behind"]; at -= CabaretPlugin.Origin; return at.x >= (float)b["x"][0] && at.x <= (float)b["x"][1] && at.z >= (float)b["z"][0] && at.z <= (float)b["z"][1]; }
        internal static bool AtBar(Vector3 at, float reach = 2.4f) { foreach (var p in Places) { var d = p.at - at; d.y = 0; if (d.sqrMagnitude < reach * reach) return true; } return false; }

        static void Say(JObject k) => NativeCabaretClient.QuestAction(new JObject { { "action", "quest" }, { "command", new JObject { { "do", "bar" }, { "k", k } } } });
        internal static void Mix(int kind) => Say(new JObject { { "op", "mix" }, { "kind", kind } });
        internal static void Step(int n, int q) => Say(new JObject { { "op", "step" }, { "n", n }, { "q", Mathf.Clamp(q, 0, 100) } });
        internal static void Drop() => Say(new JObject { { "op", "drop" } });
        internal static void Serve(int place, bool slide) { FestiveShop.CupServed(); Say(new JObject { { "op", "serve" }, { "place", place }, { "slide", slide } }); }
        /// (By the key it comes to the hand as a good, as ever; with the grabber one takes the glass itself: BarGlasses.cs.)
        internal static void Take(int place) => Say(new JObject { { "op", "take" }, { "place", place } });
        /// A gulp of the glass one holds with the grabber.
        internal static void Sip() => Say(new JObject { { "op", "sip" } });
        internal static void Order(int kind) => Say(new JObject { { "op", "order" }, { "kind", kind } });
        internal static void Unorder() => Say(new JObject { { "op", "unorder" } });
        static JArray Orders => NativeCabaretClient.World?["bar_orders"] as JArray;
        /// What I have asked for and nobody has mixed yet (0: nothing).
        internal static int Asked => (int?)Orders?.FirstOrDefault(r => (int)r[1] == CabaretNetwork.Actor)?[2] ?? 0;
        /// Somebody else has asked for this one and has not got it yet.
        internal static bool Wanted(int kind) => Orders?.Any(r => (int)r[2] == kind && (int)r[1] != CabaretNetwork.Actor) == true;
        /// How many guests wait for this one (RED, 31 Dec: a star for each until he has it): not mixed yet, and ready on the counter. A guest sees his own only.
        internal static (int Asked, int Ready) Waiting(int kind)
        {
            int asked = 0, ready = 0, me = CabaretNetwork.Actor; bool all = Mine; if (Orders is { } o) foreach (var r in o) if ((int)r[2] == kind && (all || (int)r[1] == me)) asked++;
            if (State?["top"] is JArray top) foreach (var r in top) if ((int)r[1] == kind && (int)r[5] is var whom && whom != 0 && (all || whom == me)) ready++; return (asked, ready + (BarGlasses.Supported ? BarGlasses.Ready(kind, all) : 0));
        }
        static int slip = -1;
        /// A new slip: whoever is at work is told what and for whom.
        internal static void Slips() { int last = 0; if (Orders is { } o) foreach (var r in o) { int id = (int)r[0]; last = Mathf.Max(last, id); if (slip >= 0 && id > slip && Mine && (int)r[1] != CabaretNetwork.Actor) BagBar.Say(L.T("Заказ: ") + Goods.Name((int)r[2]) + ", " + (NativeCabaretClient.NameFor((int)r[1]) ?? "")); } slip = Mathf.Max(slip, last); }
        internal static void Tip() => Say(new JObject { { "op", "tip" } });
        internal static void BuildTower() => Say(new JObject { { "op", "tower" } });
        internal static void TakeFromTower() => Say(new JObject { { "op", "tower_take" } });
        internal static void LetAll(bool on) => Say(new JObject { { "op", "open" }, { "on", on } });

        /// What the world would not do, in words; null: not one of the bar's.
        internal static string Refusal(string code) => code switch
        {
            "not_for_sale" => L.T("Коктейли не продаются и не дарятся: их наливает бармен"),
            "invalid_cocktail" => L.T("Такого коктейля нет в карте"),
            "bar_closed" => L.T("Бар сегодня закрыт"),
            "bartender_required" => L.T("Наливает только бармен"),
            "bartenders_full" => L.T("За стойкой уже два бармена"),
            "behind_the_bar" => L.T("Для этого нужно встать за стойку"),
            "bar_crowded" => L.T("За стойкой уже смешивают четверо"),
            "not_mixing" or "wrong_step" => L.T("Начните коктейль заново"),
            "no_bartender" => L.T("Бармен скоро вернётся"),
            "kept_for_guest" => L.T("Этот бокал ждёт своего гостя"),
            "glasses_out" => L.T("Все бокалы сейчас на руках у гостей"),
            "place_taken" => L.T("Здесь уже стоит бокал"),
            "own_jar" => L.T("Это ваши чаевые"),
            "jar_full" => L.T("Банка полна"),
            "tower_once" => L.T("Башню бокалов строят раз за вечер"),
            "tower_stands" => L.T("Башня бокалов уже стоит"),
            "tower_fills" => L.T("Башня ещё наполняется"),
            "tower_had" => L.T("Вы уже взяли бокал с этой башни"),
            "no_tower" => L.T("Башни бокалов сейчас нет"),
            _ => null
        };
    }

    /// What stands about in the bar for everybody to see: the glasses on the counter, the coins, the tower.
    internal static class BarTop
    {
        sealed class Glass { internal CocktailGlass View; internal ulong Id, Since; internal int Place, Kind, Uses, Whom; internal bool Slid; internal float Slide; internal int Seen; }
        static readonly Dictionary<ulong, Glass> glasses = new(); static readonly List<ulong> over = new(); static JToken topRead; static int rang = -1; static Transform root; static Tower tower;
        internal static int Standing => glasses.Count;
        internal static void Clear() { foreach (var g in glasses.Values) g.View.Drop(); glasses.Clear(); tower = null; if (root) Object.Destroy(root.gameObject); root = null; topRead = null; rang = -1; }
        internal static void Tick(GoodsStage stage)
        {
            if (!BarWorld.Supported || BarWorld.State is not { } state) { if (root) Clear(); return; }
            var cam = Camera.main; if (!cam) return; var eye = cam.transform.position; if (!root) { root = new GameObject("Bar: what stands about").transform; root.SetParent(stage.transform, false); }
            // Nobody sees the counter from across the grounds.
            bool near = (eye - BarWorld.Menu).sqrMagnitude < 26 * 26; if (root.gameObject.activeSelf != near) root.gameObject.SetActive(near); if (!near) return; float dt = Time.unscaledDeltaTime; CocktailGlass.Clock((float)(stage.Now % 3600));
            if (!ReferenceEquals(state["top"], topRead)) ReadTop(stage, topRead = state["top"]);
            foreach (var g in glasses.Values)
            {
                var (at, face) = BarWorld.Places[g.Place]; float away = (eye - at).magnitude;
                if (g.Slid && g.Slide < 1)
                {
                    // Along the counter from its western end: quick, then slowing on the wood, with a ring of the glass where it stops.
                    float was = g.Slide; g.Slide = Mathf.Clamp01(stage.Since(g.Since) / Mathf.Lerp(.5f, 1.5f, g.Place / 23f)); float e = 1 - (1 - g.Slide) * (1 - g.Slide), run = e * g.Place; int k = Mathf.Min((int)run, 22); at = Vector3.Lerp(BarWorld.Places[k].at, BarWorld.Places[Mathf.Min(k + 1, 23)].at, run - k); if (was < 1 && g.Slide >= 1) { stage.Sound("bar_set", at, .3f, Random.Range(1.0f, 1.1f)); foreach (var o in glasses.Values) if (o != g && Mathf.Abs(o.Place - g.Place) == 1) { stage.Sound("bar_set", at, .20f, Random.Range(1.55f, 1.7f)); break; } }
                }
                g.View.Frame(at, Quaternion.Euler(0, face, 0), g.Uses / (float)CocktailKind.Gulps, true, stage.Since(g.Since) + 8, dt, away);
                if (g.Kind == CocktailLook.Firebird && stage.Since(g.Since) < 30 && away < 8 && Time.frameCount % 4 == 0) stage.Throw(Bit.Spark, g.View.Spark, Vector3.up * .25f, .9f, 2, new Color32(255, 196, 96, 255), .006f, .35f);
            }
            BarWorld.Slips(); int now = (int?)state["rang"]?[0] ?? 0; if (rang < 0) rang = now; if (now != rang) { rang = now; stage.Sound("bar_coin", BarWorld.Jar, .5f, Random.Range(.96f, 1.05f)); stage.Throw(Bit.Sugar, BarWorld.Jar + Vector3.up * .16f, Vector3.up * .5f, .3f, 7, new Color32(255, 214, 110, 255), .008f, .8f);
                int from = (int?)state["rang"]?[1] ?? 0; if (from == CabaretNetwork.Actor) BagBar.Say(L.T("Монета в банке: бармен благодарит")); else if (BarWorld.Mine && from != 0) BagBar.Say(L.T("Чаевые, монета от ") + (NativeCabaretClient.NameFor(from) ?? "")); }
            if (state["tower"] is JArray t) { tower ??= new Tower(root); tower.Frame(stage, (ulong)t[0], (int)t[1], eye); } else if (tower != null) { tower.Drop(); tower = null; }
        }
        static void ReadTop(GoodsStage stage, JToken top)
        {
            int now = Time.frameCount; if (top is JArray rows) foreach (var r in rows)
            {
                ulong id = (ulong)r[4]; if (!glasses.TryGetValue(id, out var g) || g.Place != (int)r[0])
                {
                    g?.View.Drop(); glasses[id] = g = new Glass { Id = id, Place = (int)r[0], Kind = (int)r[1], View = new CocktailGlass(root, (int)r[1], (uint)r[2]), Slid = (int)r[7] == 1 }; ulong since = (ulong)r[6]; if (stage.Since(since) < 1) stage.Sound(g.Slid ? "bar_slide" : "bar_set", BarWorld.Places[g.Slid ? 0 : g.Place].at, .32f, Random.Range(.96f, 1.05f));
                }
                g.Uses = (int)r[3]; g.Whom = (int)r[5]; g.Since = (ulong)r[6]; g.Seen = now;
            }
            over.Clear(); foreach (var p in glasses) if (p.Value.Seen != now) over.Add(p.Key); foreach (var id in over) { stage.Sound("bar_set", BarWorld.Places[glasses[id].Place].at, .15f, Random.Range(1.18f, 1.28f)); glasses[id].View.Drop(); glasses.Remove(id); }
        }
        /// The glass one looks at from near: its place, whose it is, its name. -1: none.
        internal static int Looked(out int whom, out int kind)
        {
            whom = kind = 0; var cam = Camera.main; if (!cam) return -1; int best = -1; float most = .965f; var eye = cam.transform.position;
            if (BarGlasses.Supported) for (int k = 0; k < BarWorld.Places.Length; k++) { var to = BarWorld.Places[k].at + Vector3.up * .11f - eye; float far = to.magnitude; if (far > 2.3f) continue; float look = Vector3.Dot(cam.transform.forward, to / Mathf.Max(far, .01f)); if (look > most && BarGlasses.Stands(BarWorld.Places[k].at, out int his, out int what)) { most = look; best = k; whom = his; kind = what; } }
            foreach (var g in glasses.Values) { var to = BarWorld.Places[g.Place].at + Vector3.up * .11f - eye; float far = to.magnitude; if (far > 2.3f) continue; float look = Vector3.Dot(cam.transform.forward, to / Mathf.Max(far, .01f)); if (look > most) { most = look; best = g.Place; whom = g.Whom; kind = g.Kind; } } return best;
        }
        /// Whether the eyes rest on the counter: on its wood, or on a glass that stands on it, and nobody stands between. (Who stands behind it is looked at only over the wood, and then the wood is not met.)
        internal static bool OnCounter()
        {
            var cam = Camera.main; if (!cam) return false; var eye = cam.transform.position; var way = cam.transform.forward; bool someone = GoodsStage.TreatsAt(out var mouth);
            var c = BarWorld.Plan["counter"]; float high = CabaretPlugin.Origin.y + (float)c["high"], far = way.y < -.02f ? (high - eye.y) / way.y : -1; bool wood = far > 0 && far < 7 && Wood(eye + way * far - CabaretPlugin.Origin, c);
            if (!someone) return wood; var to = mouth - eye; float flat = new Vector2(way.x, way.z).magnitude;
            if (wood)
            {
                // (A neighbour's face or shoulder, with the counter somewhere behind it: that is he.)
                float near = flat < .01f ? -1 : (to.x * way.x + to.z * way.z) / (flat * flat); var by = eye + way * near; return !(near > 0 && near < far && new Vector2(by.x - mouth.x, by.z - mouth.z).magnitude < .3f && by.y < mouth.y + .4f);
            }
            int at = Looked(out _, out _); return at >= 0 && Vector3.Dot(way, (BarWorld.Places[at].at + Vector3.up * .11f - eye).normalized) > Vector3.Dot(way, to.normalized);
        }
        /// The top of the counter seen from above (Server/data/bar.json): a straight piece, the bend, and a straight one along the side.
        static bool Wood(Vector3 p, JToken c)
        {
            var line = c["line"]; float half = (float)c["half"] + .03f, z = (float)line["z"], west = (float)line["west"], bend = (float)line["bend"], turn = (float)line["turn"], off;
            if (p.z > z + turn) off = p.z < z + turn + (float)c["length"][2] ? Mathf.Abs(p.x - bend - turn) : 9; else if (p.x > bend) off = Mathf.Abs(new Vector2(p.x - bend, p.z - z - turn).magnitude - turn); else off = p.x > west - .03f ? Mathf.Abs(p.z - z) : 9; return off < half;
        }
        /// Where one looks on the counter to set a glass down: the free place nearest to it. -1: none.
        internal static int FreeAt(bool far, out bool slide)
        {
            slide = false; var cam = Camera.main; if (!cam) return -1; int best = -1; float most = far ? .90f : .93f; var eye = cam.transform.position;
            for (int k = 0; k < BarWorld.Places.Length; k++) { bool taken = false; foreach (var g in glasses.Values) taken |= g.Place == k; if (taken || BarGlasses.Supported && BarGlasses.Taken(BarWorld.Places[k].at)) continue; var to = BarWorld.Places[k].at - eye; float way = to.magnitude; if (way > (far ? 7 : 2.4f)) continue; float look = Vector3.Dot(cam.transform.forward, to / Mathf.Max(way, .01f)); if (look > most) { most = look; best = k; slide = way > 2.4f; } } return best;
        }

        /// Thirty coupes in four storeys, filled from the top: gold runs down from glass to glass.
        sealed class Tower
        {
            const float Fills = 14; static readonly int[] Rows = { 16, 9, 4, 1 }; readonly Transform home; readonly List<(Transform t, int storey)> all = new(); bool built;
            internal Tower(Transform on)
            {
                home = new GameObject("Tower of glasses").transform; home.SetParent(on, false); home.position = BarWorld.Tower; var body = CocktailArt.Body(CocktailLook.Star, true); var gold = CocktailArt.Drink(CocktailLook.Star, 0, 2); float wide = .102f, high = .150f;
                for (int s = 0; s < 4; s++) { int side = 4 - s; for (int n = 0; n < side * side; n++) { var r = GoodsArt.Part(home, "Coupe", body, gold); r.shadowCastingMode = ShadowCastingMode.Off; r.transform.localPosition = new Vector3((n % side - (side - 1) / 2f) * wide, s * high, (n / side - (side - 1) / 2f) * wide); all.Add((r.transform, s)); } }
            }
            internal void Frame(GoodsStage stage, ulong since, int left, Vector3 eye)
            {
                float t = stage.Since(since); if (!built) { built = true; if (t < 2) stage.Sound("bar_tower", home.position, .6f); }
                // Built up one after the other, then filled from above; whoever takes one takes it from the top.
                for (int k = 0; k < all.Count; k++) { var (g, storey) = all[k]; float comes = storey * .9f + (k % 16) * .05f; bool there = t > comes && k < left + all.Count - 30; if (g.gameObject.activeSelf != there) g.gameObject.SetActive(there); if (t < comes + .4f) { var p = g.localPosition; p.y = storey * .150f + .10f * Mathf.Pow(1 - Mathf.Clamp01((t - comes) / .35f), 2); g.localPosition = p; } }
                if (t > 4.5f && t < Fills && (eye - home.position).sqrMagnitude < 150 && Time.frameCount % 2 == 0) { float down = (t - 4.5f) / (Fills - 4.5f), a = t * 9; var at = home.position + new Vector3(Mathf.Cos(a) * .05f * (1 + 3 * down), .150f * (4 - 3 * down), Mathf.Sin(a) * .05f * (1 + 3 * down)); stage.Throw(Bit.Juice, at, Vector3.down * .5f, .12f, 4, new Color32(190, 226, 255, 220), .010f, .5f); stage.Throw(Bit.Sugar, at, Vector3.up * .2f, .2f, 2, new Color32(230, 244, 255, 255), .008f, .8f); }
            }
            internal void Drop() { if (home) Object.Destroy(home.gameObject); }
        }
    }
}
