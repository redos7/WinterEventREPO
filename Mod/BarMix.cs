using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Bit = StarlightCabaret.GoodsStage.Bit;

namespace StarlightCabaret
{
    // Mixing, with one key. Held down, the hands do step after step by themselves; whoever stops the bottle at the line and really shakes gets a
    // better one (stars in the glass), never a worse drink for not doing it. The world keeps the order and the shortest times (Server/src/bar.rs).
    internal static class BarMix
    {
        // ---- my own hands
        static int kind, step; static float done, shaken, askedAt = -9, lostAt; static bool mine, wasDown, fresh, running; static readonly List<int> marks = new();
        internal static bool Mixing => mine;
        /// For the checks: the use key as a check holds it down (null: the keyboard).
        internal static bool? Holding = null; internal static string LastHint = "";
        internal static float Progress => done;
        /// What the bartender has chosen on the device's page (EveningBar.cs), 0: nothing. It stays until he chooses another, puts it back or is no bartender any more.
        internal static int Chosen { get; set; }
        internal static bool StandsBehind => GoodsStage.Instance && GoodsStage.Instance.Pose(CabaretNetwork.Actor, out var h) && BarWorld.Behind(h.Neck);
        /// The bartender anywhere; with self-service whoever stands behind the counter.
        internal static bool MayChoose => BarWorld.Mine || BarWorld.SelfService && StandsBehind;
        /// For the panel (BarHud.cs), to read: what is mixed, the step, whether the hands are at it, the stars earned so far.
        internal static int Kind => kind; internal static int Step => step; internal static bool Working => running;
        internal static int Rated { get { if (marks.Count == 0) return 0; float sum = 0; for (int k = 0; k < marks.Count; k++) sum += marks[k]; float mean = sum / marks.Count; return mean >= 90 ? 3 : mean >= 70 ? 2 : mean >= 40 ? 1 : 0; } }
        internal static void Clear() { mine = ours = false; giveTo = 0; Chosen = 0; foreach (var m in mixers.Values) m.Drop(); mixers.Clear(); read = null; if (lit) Object.Destroy(lit.gameObject); lit = null; strong = 0; grille = -1; }

        /// The use key at the bar. True: it has it, and this is the hint.
        internal static bool Use(bool input, KeyCode key, out string hint)
        {
            // (While the device is up the key is the device's: the press that chooses there, or turns its page, begins nothing here, not even when it is still down as the device goes away.)
            bool device = EveningDevice.Open, held = !WorldKeys.Typing && input && (Holding ?? Pad.KeyHeld(key)); if (device && Holding == null) held |= EveningDevice.UseDown;
            hint = ""; bool down = held && !device, pressed = down && !wasDown, up = !down && wasDown; wasDown = held; if (!down) ours = false;
            if (!BarWorld.Supported || BarWorld.State == null || !GoodsStage.Instance || !GoodsStage.Instance.Pose(CabaretNetwork.Actor, out var h)) { mine = false; return false; }
            if (!input || device) return false;
            bool behind = BarWorld.Behind(h.Neck); if (mine) { if (!behind) { mine = false; BarWorld.Drop(); return false; } Hands(down, pressed, up, key, ref hint); LastHint = hint; return true; }
            if (!BarWorld.AtBar(h.Neck) && (h.Neck - BarWorld.Tower).sqrMagnitude > 9) return false;
            bool said = Idle(h, behind, down, pressed, key, ref hint); if (said) LastHint = hint; return said;
        }
        // A press that began at the counter ends there (`ours`): it is no gulp and no throw, wherever the eyes go meanwhile. And what is on its way from my hand to a guest's.
        static bool ours; static float heldFor; static int giveTo, giveKind; static float giveTill;
        static bool Idle(in GoodsHand h, bool behind, bool down, bool pressed, KeyCode key, ref string hint)
        {
            string name = key.ToString(); var held = GoodsStage.Mine.Hand;
            // The jar first, with a glass in the hand as well: that is when one feels like leaving something.
            int glass = BarGlasses.InMyHand; if (!BarWorld.Mine && !behind && (NativeProps.InHand < 0 || glass >= 0) && !GoodsStage.Offering && Looks(BarWorld.Jar + Vector3.up * .09f, 2.6f, held != null || glass >= 0 ? .972f : .955f) && Aim(BarWorld.Jar + Vector3.up * .09f) > Aim(BarWorld.Menu + Vector3.up * .10f)) { hint = name + "   " + L.T("Оставить монету бармену"); if (pressed) BarWorld.Tip(); return true; }
            if (held != null || glass >= 0)
            {
                // What the eyes rest on decides (RED's bartender, 1 Jan): on the counter one sets the glass down, whoever stands behind it; on a guest one treats him; elsewhere one drinks.
                int carried = glass >= 0 ? glass : held.Kind; if (!CocktailKind.Is(carried)) return false; bool works = behind && BarWorld.MayMix; if (Giving(held)) return true;
                int place = BarTop.FreeAt(works, out bool slide); if (place >= 0 && glass >= 0) BarGlasses.OverCounter(); bool someone = GoodsStage.Offering, counter = BarTop.OnCounter();
                if (place < 0 || someone && !counter)
                {
                    // (What a guest waits for is not drunk by whoever mixed it, as long as it can be given or set down.)
                    if (!works || !counter && !(someone && BarWorld.Wanted(carried))) return ours;
                    if (pressed) { ours = true; heldFor = 0; } else if (ours && heldFor >= 0) heldFor += Mathf.Min(Time.unscaledDeltaTime, .1f);
                    if (counter) { hint = L.T("Здесь уже стоит бокал") + GoodsStage.Away(carried); return true; }
                    hint = GoodsStage.TreatHint(key, L.T("Угостить коктейлем")) + GoodsStage.Away(carried); if (ours && heldFor >= GoodsStage.Grace) { heldFor = -1; giveTo = GoodsStage.Treats; giveKind = carried; giveTill = Time.unscaledTime + 2; if (glass >= 0) Goods.Glass(false); } return true;
                }
                hint = name + "   " + (slide ? L.T("Пустить бокал по стойке") : L.T("Поставить на стойку")) + GoodsStage.Away(carried); if (pressed) { ours = true; heldFor = -1; BarWorld.Serve(place, slide); } return true;
            }
            if (NativeProps.InHand >= 0) return false;
            int at = BarTop.Looked(out int whom, out int what);
            if (at >= 0)
            {
                bool others = whom != 0 && whom != CabaretNetwork.Actor && !BarWorld.Mine; string title = "«" + (Goods.Name(what) ?? "") + "»";
                if (others) { hint = title + L.T(" ждёт гостя: ") + (NativeCabaretClient.NameFor(whom) ?? ""); return true; }
                hint = name + "   " + L.T("Взять ") + title; if (pressed) BarWorld.Take(at); return true;
            }
            if (BarWorld.State["tower"] is JArray && Looks(BarWorld.Tower + Vector3.up * .3f, 2.6f, .88f)) { hint = name + "   " + L.T("Взять бокал с башни"); if (pressed) BarWorld.TakeFromTower(); return true; }
            if (behind && BarWorld.MayMix)
            {
                if (Chosen == 0) { hint = name + "   " + L.T("Карта коктейлей"); if (pressed) EveningDevice.Raise(); return true; }
                hint = name + "   " + L.T("Смешать") + " «" + Goods.Name(Chosen) + "»   •   " + EveningDevice.KeyName + "  " + L.T("выбрать другой"); if (pressed) Begin(Chosen); return true;
            }
            if (GoodsStage.Mine.Hand == null && !behind && Bar.Seat()) return false;      // (who looks at a stool wants to sit)
            if (!behind && Looks(BarWorld.Menu + Vector3.up * .10f, 3.2f, .955f)) { hint = name + "   " + L.T("Меню"); if (pressed) EveningDevice.Raise(); return true; }
            return false;
        }
        /// The glass on its way to a guest. One of the world's is first taken as in 2.37, and the world lets that go on only after a moment (0.35 s: Server/src/goods.rs goods_in_hand).
        static bool Giving(GoodsOne held)
        {
            if (giveTo == 0) return false; if (Time.unscaledTime > giveTill) { giveTo = 0; return false; }
            if (held != null && held.Kind == giveKind && GoodsStage.Instance.Since(held.Since) > .42f) { Goods.Give(giveTo); giveTo = 0; } return true;
        }
        /// How near the middle of the view (the card and the jar stand half a metre apart: the one looked at more is meant).
        static float Aim(Vector3 at) { var cam = Camera.main; return cam ? Vector3.Dot(cam.transform.forward, (at - cam.transform.position).normalized) : -1; }
        static bool Looks(Vector3 at, float far, float narrow) { var cam = Camera.main; if (!cam) return false; var to = at - cam.transform.position; float d = to.magnitude; return d < far && Vector3.Dot(cam.transform.forward, to / Mathf.Max(d, .01f)) > narrow; }

        static void Begin(int which) { kind = which; step = 0; done = shaken = 0; mine = true; running = false; fresh = false; marks.Clear(); askedAt = Time.unscaledTime; lostAt = 0; BarWorld.Mix(which); }
        static void Hands(bool down, bool pressed, bool up, KeyCode key, ref string hint)
        {
            float dt = Time.unscaledDeltaTime; var steps = BarRecipes.Of(kind);
            // The world has the last word: refused, or poured away by it.
            var told = (BarWorld.State["mix"] as JArray)?.FirstOrDefault(r => (int)r[0] == CabaretNetwork.Actor); if (told == null && step < steps.Length) { lostAt += dt; if (lostAt > 1.2f) { mine = false; return; } } else lostAt = 0;
            if (step >= steps.Length) { if (GoodsStage.Mine.Hand is { } g && g.Kind == kind || BarGlasses.InMyHand == kind || Time.unscaledTime - askedAt > 2) mine = false; hint = "«" + Goods.Name(kind) + "»  " + Stars(); return; }
            if (WorldKeys.Down(KeyCode.Q)) { mine = false; BarWorld.Drop(); return; }
            var s = steps[step]; bool holds = BarRecipes.Holds(s.What); if (pressed) fresh = true; if (pressed || down) running = true; else if (holds) running = false;
            // A little longer than the least the world takes, so that nothing is told too soon.
            float full = s.Seconds * 1.12f + .05f; string name = key.ToString();
            string word = BarRecipes.Word(s.What); hint = name + (holds ? L.T("   Удерживать — ") + char.ToLower(word[0]) + word.Substring(1) : "   " + word) + "   •   " + (step + 1) + "/" + steps.Length + "   •   " + (Pad.On ? Pad.Name(PadKey.Leave, true) : "Q") + "  " + L.T("Вылить"); if (running) done += dt / full;
            if (s.What == BarRecipes.Shake && down) { var move = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")).magnitude; if (Pad.On) move = Mathf.Max(move, Input.GetAxisRaw("Horizontal") * Input.GetAxisRaw("Horizontal")); shaken += Mathf.Min(move, 3) * dt * 1.6f; if (CameraAim.Instance) CameraAim.Instance.OverrideAimStop(); }
            float q = 72;
            if (s.What == BarRecipes.Pour)
            {
                // The line is at one. Whoever began this pour with a press of its own stops it by letting go; held on from before, it stops by itself.
                if (fresh && up && done > .55f) { q = Mathf.Clamp(103 - Mathf.Abs(done - 1) * 260, 45, 100); Next(q); return; }
                if (done < (fresh ? 1.16f : 1)) return; Next(fresh ? 55 : 72); return;
            }
            if (done < 1) return; if (s.What == BarRecipes.Shake) q = Mathf.Clamp(60 + shaken * 40, 60, 100); else if (!holds) q = 90; else if (fresh) q = 85; Next(q);
        }
        static void Next(float q) { BarWorld.Step(step, Mathf.RoundToInt(q)); marks.Add(Mathf.RoundToInt(q)); step++; done = 0; shaken = 0; fresh = false; running = false; askedAt = Time.unscaledTime; }
        static string Stars() => new('★', Rated);

        // ---- what comes next is lit: a warm pool of light under the tool whose turn it is, before the bottles for a pour; only for one's own eyes
        static float grille = -1; static Transform lit; static Light lamp; static Vector3 litAt; static float strong;
        static void Lit(GoodsStage stage)
        {
            Vector3 at = Vector3.zero; if (mine && step < BarRecipes.Of(kind).Length && BarWorld.Plan != null) { var s = BarRecipes.Of(kind)[step]; at = BarRecipes.Tool(s) is { } name ? BarWorld.Tool(name) : s.What == BarRecipes.Pour ? CabaretPlugin.Origin + new Vector3(s.Which % 14 < 7 ? 9.7f + s.Which % 14 * .18f : 13.6f + (s.Which % 14 - 7) * .18f, 1.32f, 3.52f) : Vector3.zero; }
            strong = Mathf.MoveTowards(strong, at != Vector3.zero && (at - litAt).sqrMagnitude < .0001f ? 1 : 0, Time.unscaledDeltaTime * 4); if (strong <= 0) litAt = at; if (!lit) { if (at == Vector3.zero) return; var r = GoodsArt.Part(stage.transform, "Bar: what comes next", GoodsArt.Mesh("bar pool", Pool), GoodsArt.Paint("bar pool", () => { var m = new Material(Shader.Find("Sprites/Default")) { mainTexture = GoodsArt.Own(Round()) }; return m; })); r.shadowCastingMode = ShadowCastingMode.Off; lit = r.transform; lamp = new GameObject("Its light").AddComponent<Light>(); lamp.transform.SetParent(lit, false); lamp.transform.localPosition = Vector3.up * .22f; lamp.type = LightType.Point; lamp.range = .75f; lamp.color = new Color(1, .80f, .46f); lamp.shadows = LightShadows.None; }
            bool on = strong > .01f; if (lit.gameObject.activeSelf != on) lit.gameObject.SetActive(on); if (!on) return; float breath = .82f + .18f * Mathf.Sin(Time.unscaledTime * 3.4f); lit.position = litAt + Vector3.up * .004f; pool.SetColor("_Color", new Color(1, .82f, .48f, .55f * strong * breath)); lit.GetComponent<Renderer>().SetPropertyBlock(pool); lamp.intensity = 1.1f * strong * breath;
        }
        static readonly MaterialPropertyBlock pool = new();
        static Mesh Pool() { const float r = .13f; var m = new Mesh { vertices = new[] { new Vector3(-r, 0, -r), new Vector3(r, 0, -r), new Vector3(-r, 0, r), new Vector3(r, 0, r) }, uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) }, triangles = new[] { 0, 2, 1, 1, 2, 3 } }; m.RecalculateNormals(); m.RecalculateBounds(); return m; }
        static Texture2D Round() { var t = new Texture2D(48, 48, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp }; for (int y = 0; y < 48; y++) for (int x = 0; x < 48; x++) { float d = new Vector2(x - 23.5f, y - 23.5f).magnitude / 23.5f, a = Mathf.Clamp01(1 - d); t.SetPixel(x, y, new Color(1, 1, 1, a * a * (3 - 2 * a))); } t.Apply(); return t; }

        /// The board with the fruit lies right under a lamp and is lifted to the brightest there is; it keeps less than half of that light, seen as some 40 % less. (Per material: the room writes the light of its things anew each frame.)
        static BarLook calm; static void Calm(BarLook room)
        {
            if (ReferenceEquals(calm, room)) return; calm = room; if (!room.Tools.TryGetValue("citrus board", out var t) || !t) return; var l = room.LightAt(t.localPosition + Vector3.up * .45f) * .45f; var b = new MaterialPropertyBlock(); b.SetVector("_Lit", new Vector4(l.r, l.g, l.b, 1));
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true)) r.SetPropertyBlock(b, 0);
        }

        // ---- everybody's hands, as all see them
        static readonly Dictionary<int, Mixer> mixers = new(); static readonly List<int> over = new(); static JToken read; static readonly Dictionary<int, (int kind, int step, ulong since)> told = new();
        internal static void Tick(GoodsStage stage)
        {
            if (!BarWorld.Supported || BarWorld.State is not { } state) { if (mixers.Count > 0) Clear(); return; }
            if (!ReferenceEquals(state["mix"], read)) { read = state["mix"]; told.Clear(); foreach (var r in read as JArray ?? new JArray()) told[(int)r[0]] = ((int)r[1], (int)r[2], (ulong)r[3]); }
            if (Chosen != 0 && !BarWorld.Mine && !BarWorld.SelfService) Chosen = 0;
            Lit(stage); if (Bar.Look is { } room) { Calm(room); float want = BarWorld.Open ? 1 : 0; if (grille < 0) room.Fold(grille = want); else if (grille != want) { if (Mathf.Abs(grille - want) > .98f) stage.Sound("bar_slide", BarWorld.Menu + Vector3.forward * 2.2f, .30f, .72f); grille = Mathf.MoveTowards(grille, want, Time.unscaledDeltaTime * .9f); room.Fold(grille * grille * (3 - 2 * grille)); } }
            // (One's own are shown from one's own hands, without the way to the world and back.)
            if (mine) told[CabaretNetwork.Actor] = (kind, step, 0); else if (told.ContainsKey(CabaretNetwork.Actor)) told.Remove(CabaretNetwork.Actor);
            over.Clear(); foreach (var a in mixers.Keys) if (!told.ContainsKey(a)) over.Add(a); foreach (int a in over) { mixers[a].Drop(); mixers.Remove(a); }
            foreach (var p in told)
            {
                if (!stage.Pose(p.Key, out var h) || h.Far > 16) { if (mixers.TryGetValue(p.Key, out var gone)) { gone.Drop(); mixers.Remove(p.Key); } continue; }
                if (!mixers.TryGetValue(p.Key, out var m) || m.Kind != p.Value.kind) { m?.Drop(); mixers[p.Key] = m = new Mixer(stage, p.Value.kind); }
                var steps = BarRecipes.Of(p.Value.kind); int n = p.Value.step; bool own = p.Key == CabaretNetwork.Actor && mine; float t = own ? done : n < steps.Length ? Mathf.Clamp01(stage.Since(p.Value.since) / (steps[n].Seconds * 1.25f)) : 1; m.Frame(h, n, t, own && running || !own);
            }
        }

        /// The glass on the counter before the one who mixes, and what his hands bring to it.
        sealed class Mixer
        {
            internal readonly int Kind; readonly GoodsStage stage; readonly Transform root; readonly CocktailGlass glass; readonly BarRecipes.Step[] steps; readonly bool shakes; readonly int pours;
            // The room's own shaker and spoon, if nobody else has them just now: carried, and set back where they stood.
            static readonly Dictionary<string, Mixer> taken = new(); readonly List<(string name, Transform t, Vector3 at, Quaternion turn)> lent = new(); readonly bool ownShaker = true, ownSpoon = true; readonly float tall = .205f;
            Transform Lend(string name) { if (taken.ContainsKey(name) || Bar.Look is not { } room || !room.Tools.TryGetValue(name, out var t) || !t) return null; taken[name] = this; lent.Add((name, t, t.position, t.rotation)); return t; }
            void Back(string name) { foreach (var l in lent) if (l.name == name && l.t) l.t.SetPositionAndRotation(l.at, l.turn); }
            readonly Transform bottle, shaker, spoon; readonly MeshRenderer glassware, flow, line, frost; readonly Transform[] ice = new Transform[3]; readonly MaterialPropertyBlock block = new(); Vector3 spot; int was = -1, dyed, beats; bool begun; float tone = 1; static float lastTone = .97f; float bits; bool rang; AudioSource voice;
            internal Mixer(GoodsStage stage, int kind)
            {
                this.stage = stage; Kind = kind; steps = BarRecipes.Of(kind); shakes = BarRecipes.Shaken(kind); pours = steps.Count(s => s.What == BarRecipes.Pour); root = new GameObject("Mixing " + kind).transform; root.SetParent(stage.transform, false); glass = new CocktailGlass(root, kind, 2 << 8); glass.Dress(false); glass.Root.SetActive(false);
                // (The counter's lamps hang on the guests' side: what the hands hold is lit from there only and is black for the bartender himself, so it has some light of its own.)
                Transform Tool(string name, System.Func<Mesh> mesh, Color c, float smooth, float metal, Color glow) { var r = GoodsArt.Part(root, name, GoodsArt.Mesh("bar tool " + name, mesh), CocktailArt.Part("tool " + name, c, smooth, metal, glow)); r.gameObject.SetActive(false); return r.transform; }
                glassware = GoodsArt.Part(root, "bottle", GoodsArt.Mesh("bar tool bottle", BarTools.Bottle), BarTools.Dyed(0)); bottle = glassware.transform; bottle.gameObject.SetActive(false); shaker = shakes ? Lend("shaker") : null; if (shaker) { ownShaker = false; tall = .240f; } else shaker = Tool("shaker", BarTools.Shaker, new Color(.80f, .82f, .86f), .88f, .5f, new Color(.42f, .36f, .28f)); spoon = steps.Any(x => x.What == BarRecipes.Stir) ? Lend("bar spoon") : null; if (spoon) ownSpoon = false; else spoon = Tool("spoon", BarTools.Spoon, new Color(.86f, .74f, .46f), .86f, .5f, new Color(.40f, .31f, .17f));
                frost = GoodsArt.Part(shaker, "frost", GoodsArt.Mesh("bar tool frost", BarTools.Frost), GoodsArt.Paint("bar frost", () => { var m = new Material(Shader.Find("Sprites/Default")); return m; })); frost.shadowCastingMode = ShadowCastingMode.Off; if (!ownShaker) frost.transform.localScale = new Vector3(1.075f, 1.04f, 1.075f);
                flow = GoodsArt.Part(root, "stream", GoodsArt.Mesh("bar stream", () => Garnish.Stick(1, 1)), GoodsArt.Paint("bar stream", () => new Material(Shader.Find("Sprites/Default")))); flow.shadowCastingMode = ShadowCastingMode.Off; flow.enabled = false;
                line = GoodsArt.Part(root, "line", GoodsArt.Mesh("bar line", () => Garnish.Band(0, 1, .012f)), GoodsArt.Paint("bar line", () => { var m = new Material(Shader.Find("Sprites/Default")) { color = new Color(1, .84f, .42f, .9f) }; return m; })); line.shadowCastingMode = ShadowCastingMode.Off; line.enabled = false;
                for (int k = 0; k < 3; k++) { ice[k] = GoodsArt.Part(root, "ice", GoodsArt.Mesh("bar cube", BarTools.Cube), CocktailArt.Part("cube", new Color(.84f, .93f, 1), .94f, 0, new Color(.05f, .08f, .11f))).transform; ice[k].gameObject.SetActive(false); }
            }
            static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3 - 2 * x); }
            internal void Frame(in GoodsHand h, int n, float t, bool working)
            {
                float dt = h.Dt; var o = CabaretPlugin.Origin; if (was < 0) spot = new Vector3(Mathf.Clamp(h.Neck.x, o.x + 10.1f, o.x + 14.8f), o.y + 1.04f, o.z + 1.70f);
                if (n != was) { if (was >= 0 && was < steps.Length) Ended(steps[was]); was = n; rang = false; begun = false; } if (n >= steps.Length) { n = steps.Length - 1; t = 1; } var s = steps[n]; var side = Vector3.right; var size = CocktailGlass.Size;
                // How full: by the pours into the glass, or by what is strained into it.
                float full = 0, inShaker = 0; int count = 0; for (int k = 0; k <= n; k++) { float part = k < n ? 1 : Mathf.Clamp(t, 0, 1.15f); if (steps[k].What == BarRecipes.Pour) { float run = k < n ? 1 : Mathf.InverseLerp(.18f, .95f, part) * Mathf.Max(1, part); if (shakes) inShaker += run / pours; else full = (count + run) / pours; count++; } if (steps[k].What == BarRecipes.Strain) full = k < n ? 1 : Mathf.InverseLerp(.2f, .9f, part); }
                if (!begun && working && t > .03f && t < .9f) { begun = true; Begun(s); }
                bool there = n > 0 || s.What != BarRecipes.Glass || t > .02f; glass.Root.SetActive(there); float drop = n == 0 ? 1 - Ease(t / .8f) : 0; glass.Frame(spot + Vector3.up * (.30f * drop), Quaternion.Euler(0, 180, 14 * drop), Mathf.Clamp(full, 0, 1.03f) * .999f, true, 8, dt, h.Far, true);
                if (n == 0 && t > .8f && !rang) { rang = true; Say("bar_set", spot, .28f, 1.03f); }
                var target = shakes ? spot + side * .16f : spot; float mouth = shakes ? tall : glass.Shape.Top * size; bool shaking = s.What == BarRecipes.Shake, straining = s.What == BarRecipes.Strain;
                // The shaker stands beside the glass until it is its turn.
                bool useShaker = shakes && n > 0 && !(n > 0 && Past(n, BarRecipes.Strain)); if (ownShaker) shaker.gameObject.SetActive(useShaker); else if (!useShaker) { Back("shaker"); frost.enabled = false; }
                if (useShaker)
                {
                    var stands = spot + side * .16f; if (shaking) { float e = Ease(t / .12f) * Ease((1 - t) / .10f), wave = Time.unscaledTime * 21; var to = h.Neck + h.Body * new Vector3(.05f, -.24f, .46f); shaker.SetPositionAndRotation(Vector3.Lerp(stands, to, e) + (h.Body * new Vector3(Mathf.Sin(wave) * .035f, Mathf.Cos(wave) * .055f, Mathf.Sin(wave * .5f) * .02f)) * (e * (working ? 1 : .1f)), Quaternion.Slerp(Quaternion.identity, h.Body * Quaternion.Euler(20 * Mathf.Sin(wave), 0, 68), e)); }
                    else if (straining) { float e = Ease(t / .22f) * Ease((1 - t) / .12f); var lip = spot + Vector3.up * (glass.Shape.Top * size + .055f); var turn = Quaternion.Euler(0, 0, 118 * e); shaker.SetPositionAndRotation(Vector3.Lerp(stands, lip - turn * new Vector3(0, tall, 0) + side * .01f, e), turn); }
                    else shaker.SetPositionAndRotation(stands, Quaternion.identity);
                    float cold = shaking ? t : Past(n, BarRecipes.Shake) ? 1 : 0; frost.enabled = cold > .02f; block.Clear(); block.SetColor("_Color", new Color(.88f, .95f, 1, .62f * cold)); frost.SetPropertyBlock(block);
                }
                Loop(shaking && working ? "bar_shake" : (s.What == BarRecipes.Pour && t > .18f && t < 1.15f || straining && t > .2f && t < .9f) && working ? "bar_pour" : s.What == BarRecipes.Stir && working ? "bar_stir" : null, spot, full, h.Far);
                // Bottle and stream.
                bool pouring = s.What == BarRecipes.Pour && t < 1.18f; bottle.gameObject.SetActive(pouring); flow.enabled = false; line.enabled = false;
                if (pouring)
                {
                    float e = Ease(t / .18f) * Ease((1.18f - t) / .10f); var lip = target + Vector3.up * (mouth + .050f) + side * .012f; var turn = Quaternion.Euler(0, 0, 104 * e); bottle.SetPositionAndRotation(Vector3.Lerp(target + side * .30f, lip - turn * new Vector3(0, .295f, 0), e), turn); var c = BarRecipes.Bottles[s.Which]; if (dyed != s.Which) glassware.sharedMaterial = BarTools.Dyed(dyed = s.Which); if (t > .16f && t < 1.12f && working) Stream(lip, target + Vector3.up * (shakes ? .06f : glass.Shape.LevelAt(Mathf.Clamp01(full)) * size), c, h.Far);
                    if (h.Own && !shakes) { line.enabled = true; float at = (float)Mathf.Max(1, CountTo(n)) / pours, y = glass.Shape.LevelAt(at); line.transform.position = spot + Vector3.up * (y * size); line.transform.localScale = Vector3.one * (RadiusAt(y) * size * 1.05f); }
                }
                if (straining && t > .2f && t < .92f && working) Stream(spot + Vector3.up * (glass.Shape.Top * size + .055f), spot + Vector3.up * (glass.Shape.LevelAt(full) * size), Color.Lerp(BarRecipes.Bottles[steps.First(x => x.What == BarRecipes.Pour).Which], Color.white, .25f), h.Far);
                // Ice falls in, one after the other.
                for (int k = 0; k < 3; k++) { bool falls = s.What == BarRecipes.Ice; float a = Mathf.Clamp01(t * 1.7f - k * .3f); ice[k].gameObject.SetActive(falls && a > 0 && a < 1); if (!falls || a <= 0) continue; var from = target + side * .22f + Vector3.up * .10f; var to = target + Vector3.up * (mouth * .55f); ice[k].position = Vector3.Lerp(from, to, a) + Vector3.up * (.20f * Mathf.Sin(a * Mathf.PI)); ice[k].rotation = Quaternion.Euler(a * 300 + k * 60, a * 200, 0); }
                if (s.What == BarRecipes.Ice && t > .45f && !rang) { rang = true; Say("bar_ice", target, .44f, 1); }
                bool stir = s.What == BarRecipes.Stir; if (ownSpoon) spoon.gameObject.SetActive(stir); else if (!stir) Back("bar spoon"); if (stir) { float e = Ease(t / .15f) * Ease((1 - t) / .12f), a = t * 26; spoon.SetPositionAndRotation(spot + Vector3.up * (glass.Shape.Bottom * size + .008f + .16f * (1 - e)) + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (glass.Shape.Widest * size * .32f), Quaternion.Euler(9 * Mathf.Sin(a), 0, -14 - 6 * Mathf.Cos(a)));
                    // (The room's spoon lies along its z, the bowl at the far end.)
                    if (!ownSpoon) { var upright = spoon.rotation; spoon.SetPositionAndRotation(spoon.position + upright * Vector3.up * .135f, upright * Quaternion.LookRotation(Vector3.down, Vector3.forward)); } }
                if (s.What == BarRecipes.Garnish) { glass.Dress(t > .35f); if (t > .35f && !rang) { rang = true; Say("bar_garnish", spot, .22f, 1); stage.Throw(Bit.Sugar, spot + Vector3.up * (glass.Shape.Top * size), Vector3.up * .25f, .18f, 6, new Color32(255, 244, 214, 255), .006f, .7f); } }
                if (s.What == BarRecipes.Touch && working && (bits -= dt) < 0) { bits = .035f; Last(s.Which, t, h); }
            }
            int CountTo(int n) { int c = 0; for (int k = 0; k <= n; k++) if (steps[k].What == BarRecipes.Pour) c++; return c; }
            bool Past(int n, int what) { for (int k = 0; k < n; k++) if (steps[k].What == what) return true; return false; }
            float RadiusAt(float y) { float f = Mathf.InverseLerp(glass.Shape.Bottom, glass.Shape.Top, y) * 32; int k = Mathf.Min((int)f, 31); return Mathf.Lerp(glass.Shape.Inner[k], glass.Shape.Inner[k + 1], f - k); }
            /// (Never twice the same: a little higher or lower, a little softer.)
            void Say(string name, Vector3 at, float loud, float pitch) => stage.Sound(name, at, loud * Random.Range(.88f, 1.05f), pitch * Random.Range(.95f, 1.06f));
            /// What begins and ends a step: the cork, the bottle set down again; the shaker closed, opened and put aside.
            void Begun(BarRecipes.Step s) { if (s.What == BarRecipes.Pour) Say("bar_cork", spot, .80f, 1.1f); else if (s.What == BarRecipes.Shake) Say("bar_set", spot + Vector3.right * .16f, .22f, 1.42f); }
            void Ended(BarRecipes.Step s) { if (s.What == BarRecipes.Garnish) glass.Dress(true); else if (s.What == BarRecipes.Pour) Say("bar_set", spot + Vector3.right * .28f, .19f, .80f); else if (s.What == BarRecipes.Shake) Say("bar_cork", spot + Vector3.right * .16f, .85f, .72f); else if (s.What == BarRecipes.Strain) Say("bar_set", spot + Vector3.right * .16f, .20f, .92f); }
            void Stream(Vector3 from, Vector3 to, Color c, float far)
            {
                float long_ = (from - to).magnitude; if (long_ < .004f) return; flow.enabled = true; flow.transform.position = to; flow.transform.rotation = Quaternion.FromToRotation(Vector3.up, from - to); float thin = .0036f * (1 + .18f * Mathf.Sin(Time.unscaledTime * 41)); flow.transform.localScale = new Vector3(thin, long_, thin); c.a = .86f; block.Clear(); block.SetColor("_Color", c); flow.SetPropertyBlock(block);
                if (far < 6 && Time.frameCount % 5 == 0) stage.Throw(Bit.Juice, to, Vector3.up * .35f, .16f, 1, (Color32)c, .0045f, .25f);
            }
            /// The last touch: a breath of frost, a sprinkle of glitter, gold leaf, a match, dry ice, a picture sieved onto the foam, an alarm clock stopped with a tap, pink neon that runs round the rim.
            void Last(int which, float t, in GoodsHand h)
            {
                var top = spot + Vector3.up * (glass.Shape.Top * CocktailGlass.Size); var way = (top - h.Lips).normalized;
                switch (which)
                {
                    case 0: stage.Throw(Bit.Mist, h.Lips + way * .06f, way * 1.1f, .10f, 1, new Color32(228, 242, 255, 120), .032f, .5f); stage.Throw(Bit.Sugar, h.Lips + way * .08f, way * 1.3f, .14f, 2, new Color32(214, 238, 255, 255), .0055f, .55f); break;
                    case 1: stage.Throw(Bit.Sugar, top + Vector3.up * .11f, Vector3.down * .15f, .06f, 3, new Color32(170, 255, 214, 255), .0055f, .7f); break;
                    case 2: stage.Throw(Bit.Sugar, top + Vector3.up * .11f, Vector3.down * .10f, .05f, 2, new Color32(255, 208, 96, 255), .0085f, .9f); break;
                    case 3: if (t < .5f) stage.Throw(Bit.Spark, top + Vector3.right * (.10f * (1 - t * 2)) + Vector3.up * .02f, Vector3.up * .3f, .15f, 3, new Color32(255, 176, 72, 255), .008f, .25f); break;
                    case 4: stage.Throw(Bit.Mist, top, new Vector3(Mathf.Sin(t * 30), -.2f, Mathf.Cos(t * 30)) * .22f, .05f, 2, new Color32(232, 244, 250, 110), .06f, 1.1f); break;
                    case 6: int beat = (int)(t * 14); if (t < .72f && beat != beats) { beats = beat; stage.Sound("bar_coin", top, .20f, (beat & 1) == 0 ? 1.62f : 1.76f); } if (t > .8f && beats != -1) { beats = -1; stage.Sound("bar_set", top, .28f, 1.3f); } break;
                    case 7: { float a = t * 13; var edge = top + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (glass.Shape.Inner[32] * CocktailGlass.Size); stage.Throw(Bit.Spark, edge, Vector3.up * .25f, .10f, 3, new Color32(255, 84, 176, 255), .008f, .35f); break; }
                    default: stage.Throw(Bit.Sugar, top + Vector3.up * .09f, Vector3.down * .12f, .03f, 2, new Color32(120, 134, 200, 255), .0045f, .6f); break;
                }
                if (!rang && which != 6) { rang = true; Say(which == 3 ? "bar_match" : which is 0 or 4 ? "bar_breath" : "bar_glitter", top, which == 3 ? .30f : which is 0 or 4 ? .40f : .20f, 1); }
            }
            string playing; void Loop(string name, Vector3 at, float full, float far)
            {
                if (name != playing) { if (voice) Object.Destroy(voice.gameObject); voice = name != null && far < 9 ? stage.Looped(name, at) : null; playing = name;
                    // (No two pours alike: from another place in the sound, and its tone moves on by a step each time.)
                    if (voice && voice.clip) { voice.time = Random.Range(0, voice.clip.length * .8f); tone = lastTone = .93f + Mathf.Repeat(lastTone - .93f + Random.Range(.04f, .10f), .14f); } }
                // (Poured, it sounds higher the fuller the glass is.)
                if (voice) { voice.volume = Mathf.MoveTowards(voice.volume, name == "bar_shake" ? .52f : name == "bar_stir" ? .62f : .42f, Time.unscaledDeltaTime * 4); voice.pitch = tone * (name == "bar_pour" ? .92f + .38f * full : 1); voice.transform.position = at; }
            }
            internal void Drop() { foreach (var l in lent) { Back(l.name); taken.Remove(l.name); } if (!ownShaker && frost) Object.Destroy(frost.gameObject); lent.Clear(); if (voice) Object.Destroy(voice.gameObject); if (root) Object.Destroy(root.gameObject); }
        }
    }

    /// The bartender's tools as simple turned shapes, until the room's own are taken into the hand.
    internal static class BarTools
    {
        static Mesh Turned(string name, params float[] mm) { var o = new Vector2[mm.Length / 2]; for (int i = 0; i < o.Length; i++) o[i] = new Vector2(mm[i * 2], mm[i * 2 + 1]) * .001f; var k = new ShapeKit(); k.Turn(ShapeKit.Smooth(o, 40), 32, 0); return k.Done(name); }
        internal static Mesh Bottle() => Turned("Bottle", 0, .2f, 0, 34, 3, 37, 12, 38, 150, 38, 180, 34, 205, 21, 225, 14.5f, 280, 13.5f, 283, 16, 294, 16, 295, .2f).Facing(.295f);
        /// For a paint that knows the height, and how far a face looks along z: towards the bartender or the guests (1), or to the side (0). Bottles are tipped round z, so that stays true while they pour.
        static Mesh Facing(this Mesh m, float high) { var at = m.vertices; var way = m.normals; var uv = new Vector2[at.Length]; for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(Mathf.Abs(way[i].z), at[i].y / high); m.uv = uv; return m; }
        /// The bottle of each drink: its colour, deeper at the edges as glass is, thinner above the drink; a pale label with two gilt lines; a steel spout. The same picture is its own light.
        internal static Material Dyed(int which) => GoodsArt.Paint("bar bottle " + which, () =>
        {
            var m = CocktailArt.Part("bottle paint " + which, Color.white, .82f, 0, Color.white * Shine); const int w = 32, h = 128; var t = GoodsArt.Own(new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "bar bottle " + which, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 }); var skin = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) skin[y * w + x] = Glass(BarRecipes.Bottles[which], (x + .5f) / w, (y + .5f) / h); t.SetPixels(skin); t.Apply(true, true); m.mainTexture = t; if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", t); return m;
        });
        /// (A third, as first meant, comes out of the game's grading as less than a tenth.)
        internal const float Shine = .80f;
        internal static Color Glass(Color drink, float facing, float high)
        {
            if (high > .955f) return new Color(.62f, .60f, .56f) * (.55f + .45f * facing); var c = Color.Lerp(drink * Mathf.Max(1, .88f / Mathf.Max(drink.r, drink.g, drink.b)), Color.white, .12f); float round = .50f + .50f * Mathf.SmoothStep(0, 1, facing * 1.25f);
            if (high > .20f && high < .47f) { bool gilt = high is < .222f or > .448f; return (gilt ? new Color(.86f, .62f, .26f) : Color.Lerp(new Color(1, .95f, .84f), drink, .16f)) * (.62f + .38f * facing); }
            // (A streak of the lamps along the glass, a little beside the middle.)
            float streak = Mathf.Clamp01(1 - Mathf.Abs(facing - .86f) / .05f) * .22f; return Color.Lerp(c * (round * (high > .62f ? .74f : 1)), Color.white, streak);
        }
        internal static Mesh Shaker() => Turned("Shaker", 0, .2f, 0, 29, 3, 31, 60, 36, 128, 42, 130, 43.5f, 134, 43.5f, 136, 41, 158, 34, 172, 24, 174, 25.5f, 178, 25.5f, 200, 20, 206, .2f);
        internal static Mesh Frost() { var k = new ShapeKit(); k.Turn(ShapeKit.Smooth(new[] { new Vector2(.010f, .0320f), new Vector2(.060f, .0368f), new Vector2(.126f, .0427f) }, 12), 32, 0); return k.Done("Frost"); }
        internal static Mesh Spoon() { var k = new ShapeKit(); var way = new Vector3[60]; for (int i = 0; i < 60; i++) { float t = i / 59f, a = t * 60; way[i] = new Vector3(Mathf.Cos(a) * .0006f, .012f + t * .25f, Mathf.Sin(a) * .0006f); } k.Tube(way, t => .0016f, 6); k.Tube(new[] { new Vector3(0, 0, 0), new Vector3(0, .008f, 0), new Vector3(0, .018f, 0), new Vector3(0, .026f, 0) }, t => .0085f * Mathf.Sin(Mathf.PI * Mathf.Clamp(t, .06f, .94f)) + .001f, 10); return k.Done("Spoon"); }
        internal static Mesh Cube() { var k = new ShapeKit(); const float r = .013f; var c = new Vector3[8]; for (int i = 0; i < 8; i++) c[i] = new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1) * r; foreach (var f in new[] { new[] { 0, 2, 1, 3 }, new[] { 4, 5, 6, 7 }, new[] { 0, 1, 4, 5 }, new[] { 2, 6, 3, 7 }, new[] { 0, 4, 2, 6 }, new[] { 1, 3, 5, 7 } }) k.Sheet(new[,] { { c[f[0]], c[f[1]] }, { c[f[2]], c[f[3]] } }, (j, i) => new Vector2(i, j), false); return k.Done("Cube"); }
    }
}
