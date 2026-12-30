using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    // The slate in the mine (Server/src/prison_chalk.rs): chalk in three colours and a wet rag on its ledge. One draws where one
    // looks, and sees it at once; the others see the line grow a moment later. Drawings are asked for by whoever has the slate
    // before their eyes and come as the reason of a refusal, the one thing the transport hands to a single player.
    internal sealed partial class Prison
    {
        static JObject duo;
        internal static JObject Duo
        {
            get
            {
                if (duo != null) return duo;
                using var stream = typeof(Prison).Assembly.GetManifestResourceStream("Prison.duo"); using var file = new StreamReader(stream);
                return duo = JObject.Parse(file.ReadToEnd());
            }
        }
        internal static bool Chalks => NativeCabaretClient.Implements("jail_chalk");
        const int Rag = 3;
        float chalkWide = 5.6f, chalkRun = 170; const float Handy = 2.45f, Send_ = .24f;
        static readonly Color[] Inks = { new Color(.93f, .92f, .87f), new Color(.95f, .50f, .38f), new Color(.52f, .77f, .98f) };
        static Vector3 SlateCorner; static Quaternion SlateTurn = Quaternion.identity; static int SlateWide, SlateTall;

        sealed class Sheet { internal Mesh Drawn; internal GameObject Node; internal readonly List<ChalkRules.Line> Lines = new List<ChalkRules.Line>(); internal bool Stale; }
        sealed class Stroke { internal uint Number; internal int Colour, Sent, Taken; internal List<ChalkRules.Spot> Points; internal float At; internal bool Over; }
        readonly ChalkRules.Known slate = new ChalkRules.Known(); readonly ChalkRules.Pen pen = new ChalkRules.Pen();
        readonly List<Sheet> sheets = new List<Sheet>(); readonly Dictionary<ChalkRules.Line, Sheet> sheetOf = new Dictionary<ChalkRules.Line, Sheet>();
        readonly Dictionary<ChalkRules.Line, float> growing = new Dictionary<ChalkRules.Line, float>(); readonly List<Stroke> strokes = new List<Stroke>();
        Sheet live; Transform slateAt; Material ink; bool slateUp, penOn, penHeld; uint strokeCount; int tool, toolBefore, lookedAt = -1;
        float sendAt, askAt, newsAt = -99, emptyAt = -99, penSpeed, scratched, atSlateAt = -9; int strokesMade; ulong slateEpoch; Vector2 gaze;
        readonly Transform[] pieces = new Transform[4], inHand = new Transform[4]; AudioSource scratch, rubbing;

        void BuildChalk()
        {
            slateUp = Chalks; if (!slateUp) return;
            // Where it stands is in the data; everything on it is counted from the writing surface's lower left corner: x to the
            // right as one looks at it, y up, z into the slate.
            var s = Duo["slate"]; float wide = (float)s["wide"], low = (float)s["low"], tall = (float)s["high"] - low; var stands = new Vector3((float)s["at"][0], 0, (float)s["at"][1]); SlateTurn = Quaternion.Euler(0, (float)s["yaw"], 0);
            SlateWide = Mathf.RoundToInt(wide / ChalkRules.Unit); SlateTall = Mathf.RoundToInt(tall / ChalkRules.Unit); SlateCorner = stands + SlateTurn * new Vector3(-wide / 2, low, -(float)s["ahead"]);
            var board = Part("Slate", () =>
            {
                var frame = new GameObject("Slate").transform; frame.SetParent(room, false); frame.localPosition = stands; frame.localRotation = SlateTurn; float mid = low + tall / 2;
                var dark = QuestReplaceKit.Lit(new Color(.12f, .15f, .145f), 0, .12f, new Color(.058f, .072f, .070f), owned); var wood = QuestReplaceKit.Lit(new Color(.36f, .24f, .14f), 0, .1f, new Color(.13f, .085f, .05f), owned);
                void Bit(Vector3 at, Vector3 size, Material paint) => QuestReplaceKit.Block(frame, PrimitiveType.Cube, at, size, Quaternion.identity, paint);
                Bit(new Vector3(0, mid, -.03f), new Vector3(wide, tall, .04f), dark); Bit(new Vector3(0, mid, .015f), new Vector3(wide, tall, .04f), wood);
                foreach (int k in new[] { -1, 1 })
                {
                    Bit(new Vector3(0, mid + k * (tall / 2 + .035f), -.02f), new Vector3(wide + .14f, .07f, .08f), wood); Bit(new Vector3(k * (wide / 2 + .035f), 1.05f, -.02f), new Vector3(.07f, 2.10f, .08f), wood);
                    Bit(new Vector3(k * (wide / 2 + .035f), .03f, 0), new Vector3(.08f, .06f, .60f), wood);
                }
                Bit(new Vector3(0, low - .06f, -.10f), new Vector3(wide, .02f, .10f), wood); return frame;
            });
            // The art's own is turned to the bars already, by 45 degrees.
            if (parts.ContainsKey("Slate")) { board.localPosition = stands; board.localRotation = Quaternion.Euler(0, (float)s["yaw"] + 45, 0); }
            slateAt = new GameObject("Drawings").transform; slateAt.SetParent(room, false); slateAt.localPosition = SlateCorner; slateAt.localRotation = SlateTurn;
            ink = new Material(Shader.Find("Sprites/Default")) { name = "Chalk", mainTexture = Grain() ?? Brush(), renderQueue = 2990 }; owned.Add(ink);
            live = NewSheet("Chalk now");
            for (int i = 0; i < 4; i++) { pieces[i] = Tool(i, "on the ledge"); inHand[i] = Tool(i, "in the hand"); inHand[i].gameObject.SetActive(false); }
            slate.Room = 3000; tool = 0;
        }
        /// A piece of chalk or the rag; chalk points along z.
        Transform Tool(int kind, string where)
        {
            string name = kind == Rag ? "Rag" : "Chalk"; Transform t;
            if (props.ContainsKey(name)) t = Thing(name, room);
            else
            {
                t = new GameObject("Mine " + name).transform; t.SetParent(room, false);
                var paint = QuestReplaceKit.Lit(kind == Rag ? new Color(.45f, .48f, .52f) : Inks[kind], 0, .1f, (kind == Rag ? new Color(.13f, .14f, .16f) : Inks[kind] * .42f), owned);
                if (kind == Rag) QuestReplaceKit.Block(t, PrimitiveType.Cube, Vector3.zero, new Vector3(.18f, .12f, .05f), Quaternion.identity, paint);
                else QuestReplaceKit.Block(t, PrimitiveType.Cylinder, Vector3.zero, new Vector3(.022f, .05f, .022f), Quaternion.Euler(90, 0, 0), paint);
                foreach (var r in t.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if (kind != Rag && props.ContainsKey(name)) { var block = new MaterialPropertyBlock(); block.SetColor("_EmissionColor", Inks[kind] * .8f); block.SetColor("_Color", Inks[kind] * .5f); t.GetComponent<MeshRenderer>().SetPropertyBlock(block); }
            t.name = name + " " + kind + " " + where; return t;
        }
        /// The art's own picture of a chalk line: 5 cm of it, both edges crumbling, wider than the line looks.
        Texture2D Grain()
        {
            using var from = typeof(Prison).Assembly.GetManifestResourceStream("PrisonArt.ChalkGrain.png"); if (from == null) return null;
            using var reader = new BinaryReader(from); var t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "Chalk line", wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 }; owned.Add(t);
            if (!ImageConversion.LoadImage(t, reader.ReadBytes((int)from.Length), true)) return null;
            chalkWide = 9; chalkRun = 25; return t;
        }
        /// Chalk on stone: full in the middle, torn at the edges, with holes where the slate is rough. Along x it goes round.
        Texture2D Brush()
        {
            const int W = 512, H = 32; var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "Chalk line", wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 }; owned.Add(t);
            var random = new System.Random(4117); var coarse = new float[W / 8, H / 4 + 2]; var fine = new float[W, H];
            for (int x = 0; x < W / 8; x++) for (int y = 0; y < H / 4 + 2; y++) coarse[x, y] = (float)random.NextDouble();
            for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) fine[x, y] = (float)random.NextDouble();
            var to = new Color32[W * H];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                float u = x / 8f, v = y / 4f; int a = (int)u, b = (int)v; float p = u - a, q = v - b; int c = (a + 1) % (W / 8);
                float slow = Mathf.Lerp(Mathf.Lerp(coarse[a, b], coarse[c, b], p), Mathf.Lerp(coarse[a, b + 1], coarse[c, b + 1], p), q);
                float quick = (fine[x, y] * 2 + fine[(x + 1) % W, y] + fine[x, (y + 1) % H]) / 4, edge = 1 - Mathf.Abs((y + .5f) / H * 2 - 1);
                float full = Mathf.SmoothStep(0, 1, edge * 2.6f - .55f * slow) * Mathf.SmoothStep(0, 1, (slow * .55f + quick * .75f + edge * .5f - .42f) / .34f);
                to[y * W + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(full * .96f)));
            }
            t.SetPixels32(to); t.Apply(true, true); return t;
        }
        Sheet NewSheet(string name)
        {
            var s = new Sheet { Drawn = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }, Node = new GameObject(name) }; s.Drawn.MarkDynamic(); owned.Add(s.Drawn);
            s.Node.transform.SetParent(slateAt, false); Show(s.Node, s.Drawn, ink).receiveShadows = false; return s;
        }

        /// What people bump into: the world has the same box.
        BoxCollider slateBox;
        void SlateSolid()
        {
            if (slateBox || !Chalks) return; var s = Duo["slate"]; var size = V(s["solid"]);
            var part = new GameObject("Mine box slate"); part.transform.SetParent(place, false); part.transform.localPosition = new Vector3((float)s["at"][0], size.y / 2, (float)s["at"][1]); part.transform.localRotation = Quaternion.Euler(0, (float)s["yaw"], 0);
            slateBox = part.AddComponent<BoxCollider>(); slateBox.size = size; CabaretGround.Mark(slateBox, transform, global::Materials.Type.Wood);
        }

        // ---- lines as they are seen
        static readonly List<(float x, float y)> bent = new List<(float, float)>();
        void Sketch(IReadOnlyList<ChalkRules.Spot> at, int from, int count, (float x, float y)? tip, int colour, uint seed)
        {
            if (count - from <= 0) return;
            IReadOnlyList<ChalkRules.Spot> some = at; if (from > 0) some = at.Skip(from).ToList();
            ChalkRules.Round(some, count - from, tip, bent);
            float run = seed * 37 % 512; var c = Inks[Mathf.Clamp(colour, 0, 2)];
            if (bent.Count == 1) bent.Add((bent[0].x + 1.4f, bent[0].y + .6f));
            int first = points.Count;
            for (int i = 0; i < bent.Count; i++)
            {
                var (x, y) = bent[i]; var b = bent[Mathf.Max(0, i - 1)]; var n = bent[Mathf.Min(bent.Count - 1, i + 1)];
                var came = new Vector2(x - b.x, y - b.y); var goes = new Vector2(n.x - x, n.y - y); if (i > 0) run += came.magnitude;
                came = came.sqrMagnitude > 0 ? came.normalized : goes.normalized; goes = goes.sqrMagnitude > 0 ? goes.normalized : came;
                var way = (came + goes).sqrMagnitude > .02f ? (came + goes).normalized : goes; float lean = Mathf.Clamp(1 / Mathf.Max(.62f, Vector2.Dot(way, goes)), 1, 1.6f);
                float half = chalkWide * .5f * lean * (.88f + .20f * Mathf.PerlinNoise(run * .031f, seed * .37f)); var side = new Vector2(-way.y, way.x) * half;
                var at2 = new Vector2(x, y); if (i == 0) at2 -= goes * 1.4f; else if (i == bent.Count - 1) at2 += came * 1.4f;
                float u = run / chalkRun; float z = -.0025f;
                points.Add(new Vector3((at2.x + side.x) * ChalkRules.Unit, (at2.y + side.y) * ChalkRules.Unit, z)); points.Add(new Vector3((at2.x - side.x) * ChalkRules.Unit, (at2.y - side.y) * ChalkRules.Unit, z));
                across.Add(new Vector2(u, 1)); across.Add(new Vector2(u, 0)); tints.Add(c); tints.Add(c);
                if (i == 0) continue;
                int k = first + 2 * i; corners.Add(k - 2); corners.Add(k); corners.Add(k - 1); corners.Add(k - 1); corners.Add(k); corners.Add(k + 1);
            }
        }
        void SketchLine(ChalkRules.Line l, int count)
        {
            if (l.Left == null) Sketch(l.Points, 0, count, null, l.Colour, l.Id);
            else foreach (var piece in l.Left) Sketch(piece, 0, piece.Count, null, l.Colour, l.Id);
        }
        static void Begin() { points.Clear(); tints.Clear(); across.Clear(); corners.Clear(); }
        void Finish(Sheet s)
        {
            s.Drawn.Clear(); s.Drawn.SetVertices(points); s.Drawn.SetColors(tints); s.Drawn.SetUVs(0, across); s.Drawn.SetTriangles(corners, 0, false);
            s.Drawn.bounds = new Bounds(new Vector3(SlateWide, SlateTall) * ChalkRules.Unit * .5f, new Vector3(SlateWide * ChalkRules.Unit + .1f, SlateTall * ChalkRules.Unit + .1f, .1f));
            if (s.Node.activeSelf != points.Count > 0) s.Node.SetActive(points.Count > 0);
        }
        void TakeOff(ChalkRules.Line l) { if (sheetOf.TryGetValue(l, out var s)) { s.Lines.Remove(l); s.Stale = true; sheetOf.Remove(l); } }
        void Lay(ChalkRules.Line l)
        {
            Sheet to = null; foreach (var s in sheets) if (s.Lines.Count < 24) { to = s; break; }
            if (to == null) sheets.Add(to = NewSheet("Chalk " + sheets.Count));
            to.Lines.Add(l); to.Stale = true; sheetOf[l] = to;
        }

        // ---- what the server says
        /// The reason of a refusal, before anybody else hears of it. True: it was the slate's.
        internal static bool SlateTold(string why)
        {
            if (why == null) return false;
            if (why.StartsWith("slatewho:", StringComparison.Ordinal)) { SlateNamed(why); return true; }
            if (why == "chalk_used_up") { if (instance) instance.UsedUp(); return true; }
            if (!why.StartsWith("slate:", StringComparison.Ordinal)) return false;
            if (instance && instance.slateUp) instance.News(why);
            return true;
        }
        void News(string text)
        {
            uint before = slate.Count; slate.Take(text); if (slate.Count == before && !slate.Whole) return;
            newsAt = Time.time;
            foreach (var l in slate.Gone) { TakeOff(l); growing.Remove(l); }
            foreach (var l in slate.Fresh)
            {
                TakeOff(l);
                // One's own is there already, a whole slate is not drawn before one's eyes, and what the rag has left does not grow.
                bool at_once = slate.Whole || l.By == slate.Mine || l.Piece; if (at_once) l.Shown = l.Points.Count; growing[l] = Time.time;
            }
            foreach (var s in strokes) if (s.Number < slate.Stroke) s.Taken = s.Sent; else if (s.Number == slate.Stroke) s.Taken = Mathf.Max(s.Taken, (int)slate.Taken);
            strokes.RemoveAll(s => s.Over && s.Taken >= s.Points.Count);
            foreach (var h in slate.Hands) { if (!drawers.TryGetValue(h.Actor, out var d)) drawers[h.Actor] = d = new Drawer { Now = Spot(h.At) }; d.Tool = h.Tool; d.To = Spot(h.At); d.At = Time.time; }
        }
        /// No chalk left: it crumbles in the hand, and what was drawn too much is not there.
        void UsedUp()
        {
            slate.Room = 0; emptyAt = Time.time; if (tool != Rag && penOn) { penOn = false; pen.End(); }
            strokes.Clear(); var at = OnSlate(gaze); if (!Play("chalkend", at, .8f)) Play("crumbs", at, .8f, 1.5f); Chip(at - AsSeen(0, 0, .03f), AsSeen(0, -1, -.4f), 9, .012f, .6f); Dust(at, Vector3.down * .3f, 6, .09f, .4f, Inks[tool == Rag ? 0 : tool], .02f, 1);
        }
        static Vector2 Spot(ChalkRules.Spot s) => new Vector2(s.X, s.Y);
        /// A place on it, `off` metres before it, in the mine; and a direction as one sees it there.
        static Vector3 OnSlate(Vector2 at, float off = 0) => SlateCorner + SlateTurn * new Vector3(at.x * ChalkRules.Unit, at.y * ChalkRules.Unit, -off);
        static Vector3 AsSeen(float right, float up, float into) => SlateTurn * new Vector3(right, up, into);
        static void Slate(JObject k) => Send(k);
        void Ask(float t)
        {
            var world = NativeCabaretClient.World; if (world == null) return;
            ulong epoch = (ulong?)world["epoch"] ?? 0; uint want = (uint?)world["chalk"] ?? 0;
            if (epoch != slateEpoch) { slateEpoch = epoch; slate.Forget(); foreach (var l in slate.Gone) TakeOff(l); growing.Clear(); strokes.Clear(); slate.Room = 3000; askAt = 0; }
            if (t < askAt) return;
            bool here = Sentence(CabaretNetwork.Actor, out _, out _) || AtTheBars, busy = strokes.Count > 0 || drawers.Values.Any(d => t - d.At < 2) || t - newsAt < 2 || here && AnyoneAtSlate();
            bool behind = want != slate.Count || slate.Count == 0 && want > 0;
            if (!(here ? behind || busy : behind)) { askAt = t + .25f; return; }
            askAt = t + (slate.Count == 0 && want > 0 ? 1.7f : !here ? 1 : strokes.Count > 0 ? .42f : .33f);
            Send(new JObject { { "op", "slate" }, { "have", slate.Count } });
        }
        bool AnyoneAtSlate()
        {
            if (!(jail["inside"] is JObject inside)) return false; var at = OnSlate(new Vector2(SlateWide / 2, 160), .8f);
            foreach (var row in inside) if (int.TryParse(row.Key, out int actor) && actor != CabaretNetwork.Actor && Eyes(actor) is Vector3 p && Mathf.Abs(p.x - at.x) < 1.7f && Mathf.Abs(p.z - at.z) < 1.7f) return true;
            return false;
        }

        // ---- the thumb: with the chalk down the stick turns the view as calmly as a hand draws, and does not gather speed
        const float Calm = .24f;
        static bool ChalkByPad => instance is Prison p && p.penOn && Pad.On && Time.time - p.atSlateAt < .3f;
        static void Calms(ref float ___gamepadAimAccelerationTime) { if (ChalkByPad) ___gamepadAimAccelerationTime = 0; }
        static void Calmed(ref Vector2 __result) { if (ChalkByPad) __result *= Calm; }
        internal static void CalmThumb(HarmonyLib.Harmony harmony)
        {
            var turns = HarmonyLib.AccessTools.Method(typeof(InputManager), "GamepadAimDeltaGet"); if (turns == null || HarmonyLib.AccessTools.Field(typeof(InputManager), "gamepadAimAccelerationTime") == null) return;
            harmony.Patch(turns, new HarmonyLib.HarmonyMethod(typeof(Prison), nameof(Calms)), new HarmonyLib.HarmonyMethod(typeof(Prison), nameof(Calmed)));
        }

        // ---- the hand
        /// Before the slate: takes a piece from the ledge, draws, wipes. True: the use key is spoken for.
        bool AtSlate(Vector3 from, Vector3 way, bool down, bool pressed, KeyCode key, out string hint)
        {
            hint = ""; lookedAt = -1;
            // The eye as the slate sees it.
            var eye = Quaternion.Inverse(SlateTurn) * (from - SlateCorner); var look = Quaternion.Inverse(SlateTurn) * way; float side = eye.x / ChalkRules.Unit;
            bool near = slateUp && NativeProps.InHand < 0 && look.z > .15f && eye.z < -.1f && eye.z > -Handy && side > -400 && side < SlateWide + 400;
            var hit = near ? eye + look * (-eye.z / look.z) : default; float u = hit.x / ChalkRules.Unit, v = hit.y / ChalkRules.Unit;
            // A line that runs over the edge goes on along it for a hand's breadth.
            float edge = penOn ? 80 : 26; bool on = near && u > -edge && u < SlateWide + edge && v > (penOn ? -60 : -12) && v < SlateTall + edge, ledge = near && !on && u > -edge && u < SlateWide + edge && v > -130 && v <= -12;
            if (!on && !ledge) { LiftPen(); return false; }
            atSlateAt = Time.time; penHeld = down;
            if (ledge && !penOn)
            {
                LiftPen(); int which = Mathf.Clamp(Mathf.FloorToInt(u / SlateWide * 4), 0, 3); lookedAt = which;
                hint = key + (which == Rag ? L.T("   Взять тряпку") : which == 0 ? L.T("   Взять белый мел") : which == 1 ? L.T("   Взять красный мел") : L.T("   Взять синий мел"));
                if (which == tool) hint = which == Rag ? L.T("Тряпка у вас в руке") : L.T("Этот мел у вас в руке");
                else if (pressed) { tool = which; Play("chalktap", OnSlate(new Vector2(u, -20)), .5f, 1.1f); }
                return true;
            }
            gaze = new Vector2(Mathf.Clamp(u, 0, SlateWide), Mathf.Clamp(v, 0, SlateTall)); bool pad = Pad.On;
            // With a pad the thumb that presses is the thumb that looks: a press sets the chalk down, another lifts it.
            bool wants = pad ? penOn ? !pressed : pressed : down && (penOn || pressed || !ledge);
            bool empty = tool != Rag && slate.Room - strokes.Sum(s => s.Points.Count - s.Taken) <= 0;
            if (Time.time - emptyAt < 4 || empty && down) hint = L.T("Мел кончился: сотрите что-нибудь тряпкой");
            else if (strokesMade < 4 && !penOn) hint = key + (tool == Rag ? pad ? L.T("   Стирать, ещё раз — убрать тряпку") : L.T("   Держать — стирать") : pad ? L.T("   Рисовать, ещё раз — поднять мел") : L.T("   Держать — рисовать"));
            if (wants && empty) { if (pressed) UsedUp(); wants = false; }
            if (!wants) { LiftPen(); return true; }
            if (!penOn)
            {
                penOn = true; toolBefore = tool; pen.Begin(gaze.x, gaze.y); sendAt = Time.time + Send_ * .5f; Play("chalktap", OnSlate(gaze), .45f);
                if (tool != Rag) strokes.Add(new Stroke { Number = ++strokeCount, Colour = tool, Points = pen.Points.ToList(), At = Time.time }); else { ragSent = 0; Rubs(gaze, gaze); }
                return true;
            }
            var before = new Vector2(pen.Tip.x, pen.Tip.y); pen.Move(gaze.x, gaze.y); var after = new Vector2(pen.Tip.x, pen.Tip.y); float went = (after - before).magnitude;
            penSpeed = Mathf.Lerp(penSpeed, went / Mathf.Max(.001f, Time.deltaTime), .35f); scratched += went;
            if (tool == Rag) { if (went > 0) Rubs(before, after); }
            else { var s = strokes[strokes.Count - 1]; s.Points = pen.Points; if (scratched > 34) { scratched = 0; Powdered(OnSlate(gaze), tool); } }
            if (Time.time >= sendAt) { sendAt = Time.time + Send_; pen.Settle(); Hand_over(); }
            return true;
        }
        int ragSent;
        void LiftPen()
        {
            if (!penOn) return;
            penOn = false; pen.End(); strokesMade++; penSpeed = 0; Hand_over();
            if (toolBefore != Rag && strokes.Count > 0) { var s = strokes[strokes.Count - 1]; s.Points = pen.Points.ToList(); s.Over = true; }
        }
        /// What has been drawn since the last time goes to the server; every parcel begins where the last one ended.
        void Hand_over()
        {
            if (toolBefore == Rag)
            {
                for (; ragSent == 0 || ragSent < pen.Points.Count;)
                {
                    int from = Mathf.Max(0, ragSent - 1), n = Mathf.Min(ChalkRules.LinePoints, pen.Points.Count - from); Send(new JObject { { "op", "rag" }, { "at", ChalkRules.Text(pen.Points.GetRange(from, n)) } }); ragSent = from + n;
                }
                return;
            }
            if (strokes.Count == 0) return;
            var s = strokes[strokes.Count - 1];
            while (s.Sent < pen.Points.Count)
            {
                int from = Mathf.Max(0, s.Sent - 1), n = Mathf.Min(ChalkRules.LinePoints, pen.Points.Count - from);
                Send(new JObject { { "op", "chalk" }, { "stroke", s.Number }, { "colour", s.Colour }, { "at", ChalkRules.Text(pen.Points.GetRange(from, n)) } }); s.Sent = from + n; s.At = Time.time;
            }
        }
        /// Under the rag it goes at once; the server says so a moment later.
        void Rubs(Vector2 a, Vector2 b)
        {
            var way = new List<ChalkRules.Spot> { new ChalkRules.Spot(Mathf.RoundToInt(a.x), Mathf.RoundToInt(a.y)) }; var end = new ChalkRules.Spot(Mathf.RoundToInt(b.x), Mathf.RoundToInt(b.y)); if (!end.Equals(way[0])) way.Add(end);
            foreach (var l in slate.Lines.Values)
            {
                bool touched = false; List<List<ChalkRules.Spot>> left = null;
                if (l.Left == null) { left = ChalkRules.Wiped(l.Points, way); touched = left != null; }
                else { left = new List<List<ChalkRules.Spot>>(); foreach (var piece in l.Left) { var rest = ChalkRules.Wiped(piece, way); if (rest == null) left.Add(piece); else { touched = true; left.AddRange(rest); } } }
                if (!touched) continue;
                l.Left = left; rubbedAt = Time.time; if (sheetOf.TryGetValue(l, out var s)) s.Stale = true;
            }
            if (scratched > 60) { scratched = 0; Dust(OnSlate(b, .03f), Vector3.down * .25f, 1, .08f, .22f, new Color(.8f, .8f, .78f), .03f, .9f); }
        }
        void Powdered(Vector3 at, int colour) => Dust(at - AsSeen(0, 0, .02f), Vector3.down * .22f, 1, .035f, .34f, Inks[colour], .008f, .7f);
        /// The pick hangs on the back while one stands before the slate.
        bool Chalky => Time.time - atSlateAt < .25f;

        // ---- every frame
        sealed class Drawer { internal int Tool; internal Vector2 Now, To; internal float At, Ran; internal Transform[] Has = new Transform[4]; }
        readonly Dictionary<int, Drawer> drawers = new Dictionary<int, Drawer>(); readonly List<ChalkRules.Line> settled = new List<ChalkRules.Line>(), stirred = new List<ChalkRules.Line>(); float rubbedAt = -99;
        void Slating(float t, float dt)
        {
            if (!slateUp) return;
            Ask(t); if (!Chalky) LiftPen();
            // Lines that change now are drawn every frame, the rest lies still in sheets.
            if (growing.Count > 0 || strokes.Count > 0 || live.Node.activeSelf)
            {
                Begin(); settled.Clear(); stirred.Clear(); stirred.AddRange(growing.Keys);
                foreach (var l in stirred)
                {
                    int full = l.Points.Count; if (l.Shown < full) l.Shown = Mathf.Min(full, l.Shown + dt * Mathf.Max(18, (full - l.Shown) / .30f));
                    SketchLine(l, Mathf.Max(1, Mathf.CeilToInt(l.Shown))); if (l.Shown >= full && t - growing[l] > .7f) settled.Add(l);
                }
                foreach (var s in strokes) Sketch(s.Points, Mathf.Max(0, s.Taken - 1), s.Points.Count, penOn && !s.Over && toolBefore != Rag && s == strokes[strokes.Count - 1] ? pen.Tip : ((float, float)?)null, s.Colour, s.Number + 7);
                Finish(live);
                foreach (var l in settled) { growing.Remove(l); Lay(l); }
                // What the server has not taken is not there.
                for (int i = strokes.Count - 1; i >= 0; i--) if (strokes[i].Over && t - strokes[i].At > 4) strokes.RemoveAt(i);
            }
            if (rubbedAt > 0 && t - rubbedAt > 3)
            {
                rubbedAt = -99; foreach (var l in slate.Lines.Values) if (l.Left != null) { l.Left = null; if (sheetOf.TryGetValue(l, out var s)) s.Stale = true; }
            }
            foreach (var s in sheets) if (s.Stale) { s.Stale = false; Begin(); foreach (var l in s.Lines) SketchLine(l, l.Points.Count); Finish(s); }
            ink.color = Color.Lerp(Color.white, new Color(.20f, .20f, .24f), dark);
            Tools(t, dt);
        }
        void Tools(float t, float dt)
        {
            bool mine = Chalky && Camera.main;
            for (int i = 0; i < 4; i++)
            {
                bool held = mine && tool == i; if (pieces[i].gameObject.activeSelf == held) pieces[i].gameObject.SetActive(!held); if (inHand[i].gameObject.activeSelf != held) inHand[i].gameObject.SetActive(held);
                float up = lookedAt == i && mine ? .012f + .004f * Mathf.Sin(t * 6) : 0;
                pieces[i].localPosition = OnSlate(new Vector2(SlateWide * (i + .5f) / 4, 0), .05f) + Vector3.up * (-.04f + (i == Rag ? .025f : .011f) + up); pieces[i].localRotation = SlateTurn * (i == Rag ? Quaternion.Euler(90, -8, 0) : Quaternion.Euler(0, 98 - 9 * i, 0));
                if (held) Hold(inHand[i], i, gaze, penOn, t);
            }
            // Others' chalk goes where they draw; one sees whose hand it is by who stands there.
            foreach (var pair in drawers)
            {
                var d = pair.Value; bool shown = t - d.At < 1.5f; var was = d.Now; d.Now = Vector2.Lerp(d.Now, d.To, 1 - Mathf.Exp(-dt * 7));
                for (int i = 0; i < 4; i++)
                {
                    bool on = shown && d.Tool == i; if (on && !d.Has[i]) d.Has[i] = Tool(i, "of " + pair.Key);
                    if (d.Has[i] && d.Has[i].gameObject.activeSelf != on) d.Has[i].gameObject.SetActive(on); if (on) Hold(d.Has[i], i, d.Now, true, t);
                }
                float ran = (d.Now - was).magnitude; d.Ran += ran; if (shown && d.Ran > 60) { d.Ran = 0; if (d.Tool != Rag) Powdered(OnSlate(d.Now), d.Tool); if (!scratch) Play("chalk", OnSlate(d.Now), .14f, 1.7f); }
                if (shown) Hears(d.Tool == Rag, OnSlate(d.Now), ran / Mathf.Max(.001f, dt), .8f);
            }
            if (penOn) Hears(toolBefore == Rag, OnSlate(gaze), penSpeed, 1);
            foreach (var s in new[] { scratch, rubbing }) if (s) { float want = t - heardAt < .1f && s == heard ? heardLoud : 0; s.volume = Mathf.MoveTowards(s.volume, want, dt * 6); if (s.volume > .005f && !s.isPlaying) s.Play(); else if (s.volume <= .005f && s.isPlaying) s.Pause(); }
        }
        AudioSource heard; float heardAt = -9, heardLoud, paperAt;
        void Hears(bool rag, Vector3 at, float pace, float near)
        {
            var s = rag ? rubbing : scratch; float loud = Mathf.Clamp01(pace / 420) * near;
            if (s) { heard = s; heardAt = Time.time; heardLoud = loud * (rag ? .55f : .6f); s.transform.localPosition = at; s.pitch = .9f + .25f * Mathf.Clamp01(pace / 700); }
            else if (loud > .08f && Time.time > paperAt) { paperAt = Time.time + .13f; Play("chalk", at, (rag ? .10f : .16f) * (.4f + loud), rag ? .8f : 1.7f); }
        }
        void Hold(Transform t, int kind, Vector2 at, bool touches, float time)
        {
            var place = OnSlate(at, touches ? .002f : .035f + .004f * Mathf.Sin(time * 2.3f));
            if (kind == Rag) { t.localPosition = place - AsSeen(0, 0, .026f); t.localRotation = SlateTurn * Quaternion.Euler(0, 0, 6 * Mathf.Sin(time * 3)); return; }
            // It comes from below on the right, as out of one's own hand, and gets shorter.
            var way = AsSeen(-.50f, .46f, .62f).normalized; float left = Mathf.Lerp(.45f, 1, Mathf.Clamp01(slate.Room / 2400f));
            t.localScale = new Vector3(1, 1, left); t.localRotation = Quaternion.LookRotation(way); t.localPosition = place - way * .05f * left;
        }

        // ---- the host's desk
        internal static string SlateBy = ""; static uint namedAt; static float namesAsked = -9;
        internal static bool SlateDrawn => Chalks && SlateBy.Length > 0;
        static void SlateNamed(string text)
        {
            var part = text.Split(new[] { ':' }, 3); if (part.Length < 3 || !uint.TryParse(part[1], out namedAt)) return;
            try { SlateBy = string.Join(", ", JArray.Parse(part[2]).Select(n => (string)n)); } catch (Newtonsoft.Json.JsonException) { }
        }
        /// Who has drawn is told to a host alone, and only when he looks at the desk.
        internal static void AskNames()
        {
            if (!Chalks || Time.unscaledTime - namesAsked < 2) return; uint now = (uint?)NativeCabaretClient.World?["chalk"] ?? 0; if (now == namedAt) return;
            namesAsked = Time.unscaledTime; Send(new JObject { { "op", "slate" }, { "who", true } });
        }
        internal static void WipeSlate() => NativeCabaretClient.QuestAction(new JObject { { "action", "quest" }, { "command", new JObject { { "do", "jail_wipe" } } } });
    }
}
