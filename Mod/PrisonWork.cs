using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;

namespace StarlightCabaret
{
    // What there is to do in the mine: what the use key means where one looks, and how the work shows.
    internal sealed partial class Prison
    {
        enum Aim { None, Rack, Lever, Pipe, Door, Tally, Mouse, Bars, Dice }

        const float Lands = .11f;
        /// Of each place: the piece that works loose, the ring round it, the rest, the hollow behind, what glows.
        readonly Transform[,] seams = new Transform[8, 5];
        readonly int[] dug = new int[8];
        readonly float[] cracked = new float[8], broke = new float[8];
        readonly Transform[] piles = new Transform[6];
        readonly float[] piled = new float[6];
        readonly List<Transform> marks = new List<Transform>();
        Material chalk;
        Transform mug, guardNut;
        Vector3 cart;
        int hopper = -1;
        float pulled = -99, shaken = -9, doorAt;
        bool doorWas;

        void BuildWork()
        {
            for (int i = 0; i < 8; i++)
            {
                for (int k = 1; k < 5; k++) parts["Crack" + i + "." + k].gameObject.SetActive(false);
                cracked[i] = broke[i] = -99;
            }
            BuildSeams();
            for (int i = 0; i < 6; i++) { piles[i] = parts["Pile" + i]; piles[i].gameObject.SetActive(false); Darker(piles[i], .34f); piled[i] = -99; }
            cart = parts["Cart"].localPosition;
            guardNut = Thing("Nut", room); guardNut.localScale = Vector3.one * .11f; guardNut.gameObject.SetActive(false);
            chalk = QuestReplaceKit.Lit(new Color(.2f, .2f, .19f), 0, 0, new Color(.52f, .51f, .47f), owned);
        }
        /// The first mine's coal is paler than what is dug now.
        static void Darker(Transform part, float by)
        {
            var block = new MaterialPropertyBlock(); block.SetColor("_EmissionColor", Warmed * by); part.GetComponent<MeshRenderer>().SetPropertyBlock(block);
        }
        void GiveMug()
        {
            mug = Thing("Mug", mouse.Paw);
            mug.localRotation = Quaternion.Euler(0, 90, 0);
            mug.localScale = Vector3.one * .82f;
        }

        /// What a lump the mine has is drawn as; false until the mine is loaded.
        internal static bool Dressed(int lump, out Mesh shape, out Material paint)
        {
            shape = null; paint = null;
            if (!instance || !instance.ready) return false;
            return instance.ShapeOf(lump, out shape, out paint);
        }
        internal static bool IsNut(int lump) => ((int?)State?["nut"] ?? -1) == lump;

        // ---- the use key
        static bool HasPick(int actor) => instance && instance.jail?["picks"] is JArray who && who.Any(a => (int)a == actor);
        static void Send(JObject k) => NativeCabaretClient.QuestAction(new JObject { { "action", "quest" }, { "command", new JObject { { "do", "jail_work" }, { "k", k } } } });
        readonly PrisonRules.Swing arm = new PrisonRules.Swing();
        bool wasDown, spent;
        int askedFrame;
        float nextAsk;

        // Down and up again within one long frame: "is it down now" never sees that.
        static bool Tapped(KeyCode key)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return kb != null && Enum.TryParse(key.ToString(), out UnityEngine.InputSystem.Key k) && k != UnityEngine.InputSystem.Key.None && kb[k].wasPressedThisFrame && !kb[k].isPressed;
        }
        // The key on either of the game's input paths, as PropThrow reads it.
        static bool Down(KeyCode key)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return Pad.KeyHeld(key) || kb != null && Enum.TryParse(key.ToString(), out UnityEngine.InputSystem.Key k) && k != UnityEngine.InputSystem.Key.None && kb[k].isPressed;
        }
        internal static bool Use(bool input, KeyCode key, out string hint)
        {
            hint = "";
            return instance && instance.ready && instance.jail != null && Camera.main && Contains(Camera.main.transform.position) && (instance.lifeUp && AtTheBars ? instance.GuestUse(input && !WorldKeys.Typing && instance.Pressed(key), key, out hint) : instance.UseHere(input, key, out hint));
        }
        /// Said beside the prompt of what one carries: where it belongs.
        internal static string Belongs()
        {
            int held = NativeProps.InHand, first = (int?)NativeCabaretClient.World?["snow"]?["first"] ?? -1;
            if (!instance || instance.jail == null || held < 0 || first < 0 || Snowmen.StateOf(held) != Snowmen.Coal) return "";
            if (BelongsTo(held - first) is string shelf) return shelf;
            return held - first == ((int?)instance.jail["nut"] ?? -1) ? L.T("Орех — Щелкунчику в окошко") : L.T("Уголь — в бункер");
        }
        bool guestDown = true;
        bool Pressed(KeyCode key) { bool down = Down(key), pressed = down && !guestDown || Tapped(key); guestDown = down; return pressed; }
        bool UseHere(bool input, KeyCode key, out string hint)
        {
            hint = ""; guestDown = true;
            if (!Sentence(CabaretNetwork.Actor, out _, out _)) return false;
            bool down = input && !WorldKeys.Typing && Down(key), pressed = down && !wasDown || input && !WorldKeys.Typing && Tapped(key);
            if (Time.frameCount - askedFrame > 1) { arm.Drop(); pressed = false; spent = down; }
            askedFrame = Time.frameCount; wasDown = down;
            if (!down) spent = false;
            var eye = Camera.main.transform;
            Vector3 from = eye.position - Middle, way = eye.forward;
            bool pick = HasPick(CabaretNetwork.Actor);
            if (AtHole(from, way, down, pressed, key, out hint) || AtWays(from, way, down, pressed, key, out hint) || AtSlate(from, way, down, pressed, key, out hint) || AtWedge(from, way, down, pressed, key, out hint) || AtToy(from, way, pressed, key, out hint)) { arm.Drop(); spent = down; return true; }
            if (AtBench(from, way, down, pressed, key, out hint)) { benchLookedAt = Time.unscaledTime; arm.Drop(); spent = down; return true; }
            if (AtCrack(from, way, down, key, out hint)) { arm.Drop(); spent = down; return true; }
            var aim = Look(from, way, out int which, out var mark);
            if (aim != Aim.Mouse) LeaveHim();
            int face = pick && aim == Aim.None ? Face(from, way, out _) : -1;

            string say = aim switch
            {
                Aim.Rack => pick ? L.T("   Повесить кирку") : L.T("   Взять кирку"),
                Aim.Lever => hopper >= 6 ? L.T("   Дёрнуть рычаг") : "",
                Aim.Pipe => L.T("   Стукнуть по трубе"),
                Aim.Door => L.T("   Потрясти дверь"),
                Aim.Tally => L.T("   Нацарапать чёрточку"),
                Aim.Mouse => happens == 3 ? L.T("   Попросить уголёк назад") : L.T("   Поговорить с Мышиным королём"),
                Aim.Bars => L.T("   Провести кружкой по решётке"),
                Aim.Dice => CartStake ? L.T("   Сыграть в кости на уголёк") : "",
                _ => ""
            };
            if (aim == Aim.Lever && say.Length == 0) hint = L.T("В бункере угля: ") + Mathf.Max(0, hopper) + L.T(" из 6");
            else if (aim == Aim.Dice && say.Length == 0) hint = L.T("Кости: ставка — уголёк, из рук или из тележки");
            else if (aim == Aim.Mouse && PlayWith(down, key) is string play) { hint = play; spent = down; return true; }
            else if (say.Length > 0) hint = key + say;
            else if (face >= 0 && Time.time > newCracker && Time.time - newCracker < 7) hint = L.T("В кармане петарда: в трещину между глыбами");
            else if (face >= 0 && Time.time - newPlace > 2 && Time.time - newPlace < 9 && offer.Length > 0) hint = L.T("На рукояти свободное место: загляните к верстаку");
            else if (face >= 0 && struckSoFar < 4) hint = key + L.T("   Держать — замах, отпустить — удар");
            else if (!pick && Face(from, way, out _) >= 0) hint = L.T("Нужна кирка: они висят слева от угля");

            if (pairHint.Length > 0 && aim == Aim.None && face == pairFace) hint = pairHint;

            if (pressed && !spent && arm.Raised <= 0 && aim != Aim.None)
            {
                spent = true;
                Act(aim, which, mark, pick);
            }
            if (down && spent && aim == Aim.Bars && Time.time >= nextAsk) Act(aim, which, mark, pick);

            var blow = arm.Step(pick && down && !spent, Time.unscaledTimeAsDouble, face >= 0 && BlockAt(face) && AwaitsWedge);
            if (!pick) arm.Drop();
            if (blow != PrisonRules.Blow.None) Strike(from, way, blow);
            return hint.Length > 0 || arm.Raised > 0;
        }
        void Act(Aim aim, int which, Vector2 mark, bool pick)
        {
            if (Time.time < nextAsk) return;
            nextAsk = Time.time + (aim == Aim.Pipe ? .15f : aim == Aim.Tally ? .42f : .82f);
            switch (aim)
            {
                case Aim.Rack: Send(new JObject { { "op", "pick" }, { "on", !pick } }); nextAsk = Time.time + .4f; break;
                case Aim.Lever: if (hopper >= 6) Send(new JObject { { "op", "lever" } }); break;
                case Aim.Pipe: Send(new JObject { { "op", "pipe" }, { "pipe", which } }); Rings(which, .9f); struckPipe = Time.time; break;
                case Aim.Door: Send(new JObject { { "op", "shake" } }); break;
                case Aim.Tally: Send(new JObject { { "op", "tally" }, { "at", new JArray(mark.x, mark.y) } }); break;
                case Aim.Mouse: Send(new JObject { { "op", "talk" } }); break;
                case Aim.Bars: Send(new JObject { { "op", "rattle" } }); break;
                case Aim.Dice: if (CartStake) Send(new JObject { { "op", "dice" } }); break;
            }
        }
        float struckPipe = -9;

        /// Whether the eye rests on something that stands at a place: within so much of it to the side and up or down.
        static bool On(Vector3 from, Vector3 way, Vector3 at, float reach, float wide, float tall, ref float best)
        {
            var to = new Vector3(at.x - from.x, 0, at.z - from.z);
            float far = to.magnitude;
            if (far > reach || far < .05f) return false;
            var n = to / far;
            float ahead = Vector3.Dot(way, n);
            if (ahead < .15f) return false;
            var p = from + way * (far / ahead) - at;
            float miss = Mathf.Max(Mathf.Abs(Vector3.Dot(p, new Vector3(n.z, 0, -n.x))) / wide, Mathf.Abs(p.y) / tall);
            if (miss >= best) return false;
            best = miss;
            return true;
        }
        Aim Look(Vector3 from, Vector3 way, out int which, out Vector2 mark)
        {
            which = 0; mark = default;
            var aim = Aim.None; float best = 1;
            if (On(from, way, V(plan["rack"]), 1.9f, .95f, .75f, ref best)) aim = Aim.Rack;
            if (On(from, way, V(plan["lever"]), 1.9f, .28f, .5f, ref best)) aim = Aim.Lever;
            if (On(from, way, V(plan["door"]) + Vector3.up * 1.2f, 1.8f, .62f, 1.05f, ref best)) aim = Aim.Door;
            if (On(from, way, V(plan["mouse"]) + Vector3.up * .25f, 2.5f, .55f, .5f, ref best)) aim = Aim.Mouse;
            if (lifeUp && dice == null && happens != 3 && On(from, way, table + Vector3.up * .06f, 2.0f, .46f, .36f, ref best)) aim = Aim.Dice;
            var tubes = (JArray)plan["pipes"];
            for (int i = 0; i < tubes.Count; i++) if (On(from, way, V(tubes[i]), 2.1f, .2f, .95f, ref best)) { aim = Aim.Pipe; which = i; }
            var slate = V(plan["tally"]);
            if (way.x < -.2f && new Vector2(from.x - slate.x, from.z - slate.z).magnitude < 1.9f)
            {
                var p = from + way * ((slate.x + .1f - from.x) / way.x) - slate;
                if (Mathf.Abs(p.z) < .70f && Mathf.Abs(p.y) < .46f) { mark = new Vector2(p.z, p.y); return Aim.Tally; }
            }
            if (aim == Aim.None && from.z < -3.05f && way.z < -.35f && from.x < 1.9f) aim = Aim.Bars;
            return aim;
        }
        int Face(Vector3 from, Vector3 way, out Vector3 at)
        {
            at = default;
            if (way.z < .2f) return -1;
            var faces = (JArray)plan["faces"];
            at = from + way * ((6.3f - from.z) / way.z);
            int best = -1; float least = 1.05f;
            for (int i = 0; i < faces.Count; i++)
            {
                var f = V(faces[i]["at"]);
                float off = new Vector2(at.x - f.x, at.y - f.y).magnitude;
                if (off < least && (f - from).magnitude < 2.5f) { least = off; best = i; }
            }
            return best;
        }

        // ---- the blow: one's own lands when the pick comes down, not when the server has said so
        sealed class Swinger
        {
            internal float At = -9, Full, Stuck, Roll, Side, RowAt = -9, Heat, White, GrewAt = -9; internal int Seen, Row, Tier, On = -9; internal Vector3? Into; internal Transform Pick; internal MeshRenderer Edge;
            /// Every blow a little different, and a clean one sticks in the coal for a blink: the pick does, nothing else.
            internal void Blow(float at, bool clean, int row) { At = at; Stuck = clean ? .085f : .012f; Roll = UnityEngine.Random.Range(-7f, 7f); Side = UnityEngine.Random.Range(-.045f, .045f); Row = row; RowAt = at; Into = null; }
        }
        readonly Dictionary<int, Swinger> swingers = new Dictionary<int, Swinger>();
        readonly Dictionary<int, float> mugs = new Dictionary<int, float>();
        void Strike(Vector3 from, Vector3 way, PrisonRules.Blow blow)
        {
            bool clean = blow == PrisonRules.Blow.Clean, full = clean || blow == PrisonRules.Blow.Full;
            int face = Face(from, way, out _);
            if (face >= 0 && BlockAt(face)) { BellForgets(); StrikeBlock(from, way, full, clean); return; }
            if (face >= 0)
            {
                var hit = Struck(face, from, way); bool glinted = Glinted(face, ref hit); int streak = glinted ? row : 0;
                Swings(CabaretNetwork.Actor).Blow(Time.time, clean, streak); struckSoFar++;
                Swings(CabaretNetwork.Actor).Into = Middle + OnWall(face, hit, -.015f);
                var k = new JObject { { "op", "strike" }, { "face", face }, { "full", full } };
                if (Deep) { k["clean"] = clean; k["glint"] = glinted; k["at"] = new JArray(Math.Round(hit.x, 2), Math.Round(hit.y, 2)); }
                Send(k); BellHears(face, hit, full, streak);
                Soon(Lands, () => { Dig(face, hit, full, clean, streak, 1, TierOf(CabaretNetwork.Actor)); CharmDug(CabaretNetwork.Actor, face, hit, full, streak > 0, 1); Kick(clean ? 1.7f : full ? 2.2f : 1.1f); });
                // The blow that brings it all down begins the scale anew.
                if (full && Charged(CabaretNetwork.Actor)) { row = 0; streaks.Used(); twinOn = false; } else NextGlint(face, hit, clean, glinted);
                return;
            }
            Swings(CabaretNetwork.Actor).Blow(Time.time, false, 0); row = 0; glintFace = -1; streaks.Used(); twinOn = false;
            if (!Physics.Raycast(Middle + from, way, out var struck, 2.1f, 1, QueryTriggerInteraction.Ignore) || !struck.collider.name.StartsWith("Mine box", StringComparison.Ordinal)) return;
            Send(new JObject { { "op", "strike" }, { "full", full } });
            var place = struck.point - Middle; var back = struck.normal; Swings(CabaretNetwork.Actor).Into = struck.point;
            Soon(Lands, () => { Ring(place, back); Kick(1.8f, .14f); });
        }
        Swinger Swings(int actor) { if (!swingers.TryGetValue(actor, out var s)) swingers[actor] = s = new Swinger(); return s; }
        /// After a few blows nobody needs to be told how any more.
        int struckSoFar;
        /// A blow lands on the coal, `streak` glints in a row; `near`: 1 one's own, less for somebody else's.
        void Dig(int face, Vector2 hit, bool full, bool clean, int streak, float near, int tier)
        {
            var at = OnWall(face, hit); var away = (Front(face).Out(hit.x, hit.y) + Vector3.back).normalized;
            Run(face, hit, Time.time, tier > 0 ? 1.3f : 1); Jar(face, hit, clean ? 1.25f : full ? 1 : .55f);
            float hot = Mathf.Clamp01(streak / 7f);
            Play(Of(full ? "heavy" : "coal", face), at, (full ? 1 : .72f) * near); flare[face] = Mathf.Max(flare[face], full ? .55f + .45f * hot : .3f); chipDepth = deep[face];
            Worked(full, streak);
            if (streak > 0) Play("step" + (PrisonRules.Step(streak) + 1), at, (.50f + .16f * hot) * near, 1, true, ToTheBeat());
            if (clean) { Play("clean", at, .55f * near); RingOfDust(at, away); }
            if (full) { Sway(at, .16f); Soon(.12f, () => Shaken(at, .4f + .3f * hot)); }
            var warm = deep[face] switch { 2 => new Color(.77f, .92f, 1), 1 => new Color(.94f, .77f, .76f), _ => Color.Lerp(new Color(1, .70f, .30f), new Color(1, .84f, .52f), hot) };
            Spark(at, away, (int)((full ? 18 : 8) * (1 + (streak > 0 ? .8f + 1.3f * hot : 0))), (full ? 5.2f : 3.6f) * (1 + .25f * hot), warm, .015f * (1 + .35f * hot));
            Dust(at, away * 1.0f + Vector3.up * .15f, full ? 10 : 5, full ? .34f : .24f, full ? .50f : .36f, Powder);
            Chip(at, away, full ? 11 + (int)(7 * hot) : 4, .026f, full ? 3.0f : 2.1f); chipDepth = 0;
            if (streak > 0 || clean) Glow(at + away * .22f, warm, (clean ? .7f : .35f) + .8f * hot);
        }
        /// A clean blow throws the dust off the wall in a ring.
        void RingOfDust(Vector3 at, Vector3 away)
        {
            var side = Vector3.Cross(away, Vector3.up).normalized; var up = Vector3.Cross(side, away);
            for (int i = 0; i < 30; i++)
            {
                float a = (i + UnityEngine.Random.value * .8f) * Mathf.PI * 2 / 30; var way = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                var c = new Color(.78f, .70f, .60f, UnityEngine.Random.Range(.20f, .34f));
                dust.Emit(new ParticleSystem.EmitParams { position = Middle + at + away * .05f + way * .05f, velocity = way * UnityEngine.Random.Range(2.3f, 2.8f) + away * .35f, startSize = UnityEngine.Random.Range(.16f, .27f), startLifetime = UnityEngine.Random.Range(.4f, .75f), startColor = c, rotation = UnityEngine.Random.Range(0, 360) }, 1);
            }
        }
        void Ring(Vector3 at, Vector3 back)
        {
            Play("stone", at, .9f);
            Spark(at, back + Vector3.up * .3f, 34, 6.5f);
            Dust(at, back * .5f, 2, .16f, .2f);
        }

        // ---- what the server tells of
        void Happened(string kind, Vector3 at, int actor, int streak)
        {
            bool mine = actor == CabaretNetwork.Actor;
            if (lifeUp && LifeHappened(kind, at, actor, streak)) return;
            if (Charmed && CharmHappened(kind, at, actor, streak) || Growing && GrowthHappened(kind, at, actor, streak)) return;
            switch (kind)
            {
                case "in": Play("slam", at + Vector3.up, .8f); Dust(at, Vector3.up * .3f, 8, .35f, .3f); break;
                case "bell": for (int i = 0; i < 3; i++) Soon(i * .55f, () => Play("bell", at + Vector3.up * 2, .9f, .8f)); break;
                case "pick": Play("stone", at, .3f, 1.5f); break;
                case "hit":
                case "blow":
                case "clean":
                    if (mine) break;
                    int on = Nearest(at); var hit = Deep ? new Vector2(at.x - FaceAt(on).x, at.y - FaceAt(on).y) : new Vector2(UnityEngine.Random.Range(-.25f, .25f), UnityEngine.Random.Range(-.2f, .2f));
                    Swings(actor).Blow(Time.time + .1f, kind == "clean", streak);
                    Soon(Lands + .1f, () => { Dig(on, hit, kind != "hit", kind == "clean", streak, .8f, TierOf(actor)); CharmDug(actor, on, hit, kind != "hit", streak > 0, .7f); KickNear(FaceAt(on), .7f, 5); });
                    break;
                case "ring":
                    if (mine) break;
                    Swings(actor).Blow(Time.time + .1f, false, 0);
                    Soon(Lands + .1f, () => Ring(at, Vector3.up));
                    break;
                case "lump": case "nut":
                    // The cracks and the piece stay as they are until the pick is there.
                    int place = Nearest(at); loose[place].Coming = true; Soon(Falling(actor), () => Comes(place, kind == "nut")); break;
                case "find": int where = Nearest(at); loose[where].Coming = true; Soon(Falling(actor), () => Revealed(where, streak)); break;
                case "shelf": PutOnShelf(streak); break;
                case "crowned": Crowned(); break;
                case "deeper": Deeper(); break;
                case "together":
                    // Two picks as one: a chord, a great ring of dust, and the weight of both.
                    int joint = Nearest(at); var both = new Vector2(at.x - FaceAt(joint).x, at.y - FaceAt(joint).y);
                    Soon(Lands, () =>
                    {
                        var on2 = OnWall(joint, both); var out2 = Vector3.back; Play("step1", on2, .7f, 1, true); Play("step3", on2, .6f, 1, true); Play("step5", on2, .6f, 1, true); Play("thud", on2, .8f, .9f);
                        RingOfDust(on2, out2); Soon(.06f, () => RingOfDust(on2, out2)); Spark(on2, out2, 46, 6.4f, new Color(1, .86f, .56f), .02f); Glow(on2 + out2 * .3f, Gold, 1.9f); flare[joint] = 1; Shaken(on2, 1); KickNear(on2, 1.6f, 4); Jar(joint, both, 1.5f);
                    });
                    break;
                case "grown": Soon(.5f, () => Grew(actor, streak, at)); break;
                case "ripe": Ripens(); break;
                case "heart": Soon(Falling(actor), () => HeartOpens(at)); break;
                case "charged": if (mine) streaks.Charged(); Soon(mine ? 0 : Lands, () => Charge(at, actor)); break;
                case "collapse": foreach (int f in Beside(streak)) loose[f].Coming = true; Soon(Falling(actor), () => Collapse(streak, at, mine)); break;
                case "found": Soon(.62f, () => Reveal(Nearest(at), streak)); break;
                case "swept": Dust(at, Vector3.up * .3f, 6, .26f, .4f, Powder, .1f, 1.8f); Chip(at, Vector3.up, 8, .03f, 1); break;
                case "caught": Play("keys", at, .7f, .62f); Play("stop", at, .5f, 1.1f); break;
                case "vein": var rich = FaceAt(Nearest(at)); foreach (var (after, step) in new[] { (0f, "step1"), (.13f, "step3"), (.26f, "step5"), (.39f, "step8") }) Soon(after, () => Play(step, rich, .5f, 1, true)); break;
                case "dark": Play("creak", at, .5f, 1.5f); Sway(at + Vector3.left, .3f); break;
                case "stolen": Stolen(); break;
                case "tip": spilled = 0; Play("tip", at, 1); Sway(at, .2f); break;
                case "stop": Play("stop", at, .8f); Dust(at, Vector3.up * .3f, 5, .25f, .3f, Powder); KickNear(at, .8f, 4); break;
                case "load": Play("load", at, .9f); Dust(at + Vector3.up * .3f, Vector3.up * .5f, 9, .3f, .45f, Powder, .25f, 2); Chip(at + Vector3.up * .3f, Vector3.up, 8, .022f, 1.6f); break;
                case "lever": pulled = Time.time; Sinks(); Play("bars", V(plan["lever"]), .6f, .8f); Soon(.35f, () => Play("chute", V(plan["hopper"]["at"]) + Vector3.up * .4f, 1)); break;
                case "knock":
                    if (mine && Time.time - struckPipe < 1) break;
                    int near = 0; float least = 99; var tubes = (JArray)plan["pipes"];
                    for (int i = 0; i < tubes.Count; i++) if ((V(tubes[i]) - at).magnitude < least) { least = (V(tubes[i]) - at).magnitude; near = i; }
                    Rings(near, .9f);
                    break;
                case "wrong": Play("squeak", at, .8f, .62f); break;
                case "tune": for (int i = 0; i < 4; i++) { int n = i % 3; Soon(.25f + i * .11f, () => Rings(n, .6f)); } break;
                case "rattle": mugs[actor] = Time.time; Play("mug", at, .9f); break;
                case "shake": shaken = Time.time; Play("bars", at + Vector3.up * 1.2f, .9f, .9f); break;
                case "tally": Play("chalk", at, .4f, 1.8f); break;
                case "hopper": Play("hopper", at, .9f); Dust(at, Vector3.up * .5f, 7, .28f, .4f); break;
                case "given": Play("keys", at, .7f); Spark(at, Vector3.up, 14, 1.6f, Gold); break;
                case "crack": Bang(); break;
                case "break": Play("break", at, .9f); Dust(at, Vector3.up * .4f, 9, .3f, .42f); Chip(at, Vector3.up, 12, .03f, 2.6f); break;
                default: if (!PairHappened(kind, at, actor, streak)) EscapeHappened(kind, at, actor, streak); break;
            }
        }
        /// The digging place nearest to a point.
        int Nearest(Vector3 at)
        {
            int face = 0; float least = 99; var faces = (JArray)plan["faces"];
            for (int i = 0; i < faces.Count; i++) { float off = Mathf.Abs((float)faces[i]["at"][0] - at.x); if (off < least) { least = off; face = i; } }
            return face;
        }
        /// Never before the pick that did it has landed.
        float Falling(int actor) => Mathf.Max(0, Swings(actor).At + Lands + .02f - Time.time);
        void Bang()
        {
            var at = guard.Figure["jaw"].position - Middle + Vector3.forward * .2f;
            guardNut.gameObject.SetActive(false);
            Play("jaw", at, 1, .62f); Play("thud", at, 1, .8f); Play("break", at, .9f, 1.3f); Soon(.12f, () => Play("bell", at, .8f, 1.7f));
            Flash(at, Gold, 5); Spark(at, Vector3.forward + Vector3.up * .4f, 130, 6.5f, Gold, .024f); Dust(at, Vector3.forward, 14, .5f, .4f, new Color(.95f, .72f, .32f), .15f, 2.2f);
            Shaken(new Vector3(0, 0, 0), 1); Shaken(new Vector3(-4, 0, 1), 1); Sway(at, .5f); KickNear(at, 6, 16);
        }
        static readonly float[] Pitches = { .56f, .70f, .84f };
        void Rings(int pipe, float loud)
        {
            var at = V(plan["pipes"][pipe]);
            Play("pipe", at, loud, Pitches[pipe]);
            Dust(at + Vector3.up * .5f, Vector3.down * .3f, 1, .12f, .2f);
        }

        // ---- every frame
        int noted = -1; ulong notedFrom;
        void Mousing(JArray q, double now, float hz, float dt)
        {
            string state = (string)q[0];
            int arg = (int)q[3];
            var tune = jail["tune"];
            var notes = (JArray)tune["notes"];
            ulong from = (ulong)tune["from"];
            int note = PrisonRules.Note(now, from, notes.Count, hz, out float into);
            if (from != notedFrom) { notedFrom = from; noted = -1; }
            if (note >= 0 && note != noted) { noted = note; if (into < .25f) Rings((int)notes[note], .85f); }
            Vector3? toward = null;
            if (state == "knock" && note >= 0) toward = V(plan["pipes"][(int)notes[note]]);
            else if (state == "point" || state == "clap") toward = arg == 8 ? Hole : arg == 9 ? Latch : arg == 10 ? CartNose : V(plan["faces"][Mathf.Clamp(arg, 0, 7)]["at"]);
            else if (state == "tease") toward = guard.Figure.Root.localPosition;
            else if (state != "sleep") { var eye = Camera.main; if (eye && (eye.transform.position - Middle - MouseAt).magnitude < 5) toward = eye.transform.position - Middle; }
            if (lifeUp && MouseDice(state, arg, (ulong)q[1], now, hz, ref toward, ref into)) note = 0;
            if (Kinging(state, arg, (ulong)q[1], (ulong)q[2], now, hz, dt, toward, note >= 0 ? into : -1)) return;
            mouse.Tick(new PrisonMouse.Now { State = state, From = (ulong)q[1], Until = (ulong)q[2], Arg = arg }, now, hz, MouseAt, toward, note >= 0 ? into : -1, dt);
            Speak(state == "talk" ? arg : -1, (float)((now - (ulong)q[1]) / hz));
        }
        void Working(double now, float hz, float dt)
        {
            float t = Time.time;
            if (jail["faces"] is JArray points) for (int i = 0; i < 8 && i < points.Count; i++)
            {
                int have = (int)points[i];
                if (have != dug[i] && t - broke[i] > .1f && !loose[i].Coming)
                {
                    // Down without a word of it (one came to look only now).
                    if (have < dug[i]) { cuts[i].Clear(); told[i] = null; }
                    dug[i] = have; drawn[i] = t;
                }
                Loosen(i, t, dt); Cracking(i, t);
            }
            Glinting(t, dt);
            Carting(now, t, dt);
            Tuning(dt); Depth(); Happening(now, t, dt); Charging(t, dt); Heaps(t); Tumble(t, dt); Hearting(now, t, dt); Shines(t, dt); Gleams(t, dt); Carried(t, dt); Shelved(t);
            Hopper((int?)jail["hopper"] ?? 0, t);
            Marks(jail["tally"] as JArray);
            bool nut = (bool?)jail["shelf"] == true;
            if (guardNut.gameObject.activeSelf != nut) guardNut.gameObject.SetActive(nut);
            if (nut)
            {
                bool bites = (string)jail["guard"]?[0] == "crack";
                guardNut.localPosition = bites ? Vector3.Lerp(V(plan["hatch"]), guard.Figure["jaw"].position - Middle + guard.Figure.Root.forward * .14f, Mathf.SmoothStep(0, 1, (float)((now - (ulong)jail["guard"][1]) / hz) / .8f)) : V(plan["hatch"]) + Vector3.up * .02f;
            }
        }
        void Hopper(int have, float t)
        {
            if (hopper < 0) { hopper = have; for (int i = 0; i < 6; i++) piles[i].gameObject.SetActive(i < have); }
            // Out of the cart it comes all at once: the heap grows under the stream.
            if (have > hopper) for (int i = hopper; i < have && i < 6; i++) { piles[i].gameObject.SetActive(true); piled[i] = t + (have - hopper > 1 ? .10f * (i - hopper) : 0); }
            if (have >= 6 && hopper < 6 && spilled > 0) peakAt = t + .35f;
            Peak(t, t - pulled);
            hopper = have;
            // Pulled: the floor drops, the coal goes after it, the cart rolls off under the hill and comes back.
            float age = t - pulled, open = Mathf.SmoothStep(0, 1, (age - .25f) / .18f) * (1 - Mathf.SmoothStep(0, 1, (age - 2.6f) / .6f));
            parts["Flap0"].localRotation = Quaternion.Euler(0, 0, -82 * open); parts["Flap1"].localRotation = Quaternion.Euler(0, 0, 82 * open);
            parts["LeverArm"].localRotation = Quaternion.Euler(46 * Mathf.SmoothStep(0, 1, age / .22f) * (1 - Mathf.SmoothStep(0, 1, (age - 2.6f) / .9f)), 0, 0);
            for (int i = 0; i < 6; i++)
            {
                if (age < 1.6f)
                {
                    float fall = Mathf.Max(0, age - .32f - (i % 3) * .05f);
                    piles[i].gameObject.SetActive(fall < .5f); piles[i].localPosition = Vector3.down * 4.9f * fall * fall;
                }
                else if (i >= hopper) { if (piles[i].gameObject.activeSelf) piles[i].gameObject.SetActive(false); piles[i].localPosition = Vector3.zero; }
                else { float settle = Mathf.Clamp01((t - piled[i]) / .3f); piles[i].gameObject.SetActive(true); piles[i].localPosition = Vector3.up * .22f * (1 - settle) * (1 - settle) * (spilled > 0 ? -1.4f : 1); }
            }
            var at = V(plan["hopper"]["at"]);
            if (age > .4f && age < 1.5f) { if (UnityEngine.Random.value < Time.deltaTime * 40) { Dust(at + new Vector3(0, .5f, -.9f), new Vector3(0, .6f, -.5f), 1, .5f, .4f, null, .4f); Chip(at + new Vector3(0, .8f, -1.1f), Vector3.back, 1, .03f, 1.4f); } if (UnityEngine.Random.value < Time.deltaTime * 6) KickNear(at, 1.2f, 6); }
            float away = Mathf.SmoothStep(0, 1, (age - 1.9f) / 3.6f) * (1 - Mathf.SmoothStep(0, 1, (age - 9) / 4.5f)), rattle = age > .5f && age < 1.8f ? 1 : away > .01f && away < .99f ? .5f : 0;
            parts["Cart"].localPosition = cart + new Vector3(7.5f * away, .008f * rattle * Mathf.Sin(t * 61), .006f * rattle * Mathf.Sin(t * 47));
        }
        void Open(float age)
        {
            float open = age < 0 ? 0 : Mathf.SmoothStep(0, 1, (age - .85f) / .45f) * (1 - Mathf.SmoothStep(0, 1, (age - 2.05f) / .35f));
            bool now = open > .01f;
            if (now != doorWas) { doorWas = now; Play(now ? "creak" : "slam", V(plan["door"]) + Vector3.up, now ? .7f : .9f); if (!now) Sway(V(plan["door"]), .12f); }
            float jar = Mathf.Max(0, 1 - (Time.time - shaken) / .5f);
            doorAt = -86 * open + 1.6f * jar * Mathf.Sin(Time.time * 70);
            parts["Door"].localRotation = Quaternion.Euler(0, doorAt, 0);
        }
        void Marks(JArray told)
        {
            int count = told?.Count ?? 0;
            for (int i = 0; i < count; i++)
            {
                if (i >= marks.Count) { var m = QuestReplaceKit.Block(room, PrimitiveType.Cube, Vector3.zero, new Vector3(.004f, .15f, .011f), Quaternion.identity, chalk, "Mark"); marks.Add(m.transform); }
                float along = (float)told[i][0], up = (float)told[i][1];
                marks[i].localPosition = V(plan["tally"]) + new Vector3(.105f, up, along);
                marks[i].localRotation = Quaternion.Euler(4 * Mathf.Sin(i * 7.3f), 0, 0);
                if (!marks[i].gameObject.activeSelf) marks[i].gameObject.SetActive(true);
            }
            for (int i = count; i < marks.Count; i++) if (marks[i].gameObject.activeSelf) marks[i].gameObject.SetActive(false);
        }

        // ---- picks and the mug in people's hands
        void LateUpdate()
        {
            if (!ready || jail == null || !room.gameObject.activeSelf) return;
            float t = Time.time;
            if (jail["picks"] is JArray who) foreach (var one in who)
            {
                int actor = (int)one;
                var s = Swings(actor);
                if (!s.Pick) { s.Pick = Thing("Pick", room); if (actor == CabaretNetwork.Actor) OwnShadow.Carry(s.Pick.gameObject); }
                s.Seen = Time.frameCount; Fit(s, TierOf(actor));
                bool shown = !Spooning(actor) && (actor == CabaretNetwork.Actor ? OwnPick(s, t) : GuestPick(actor, s, t));
                if (s.Pick.gameObject.activeSelf != shown) s.Pick.gameObject.SetActive(shown);
                if (shown) HeatEdge(s, Time.deltaTime, Charged(actor)); Dangle(actor, s, shown, Time.deltaTime);
                if (!shown && actor == CabaretNetwork.Actor && tip.Drawn.gameObject.activeSelf) tip.Drawn.gameObject.SetActive(false);
            }
            List<int> gone = null;
            foreach (var pair in swingers) if (pair.Value.Pick && pair.Value.Seen != Time.frameCount) (gone ??= new List<int>()).Add(pair.Key);
            if (gone != null) foreach (int actor in gone) { Destroy(swingers[actor].Pick.gameObject); swingers.Remove(actor); }
            Handles(); Mugs(t); Spoons(t);
        }
        /// How far down the pick is: up to `raised` before the blow, 1 when it lands, for as long as it sticks, back to 0 after it.
        static float Down(float age, float stuck) => age < 0 ? 0 : age < Lands ? Mathf.Pow(age / Lands, 2.4f) : age < Lands + stuck ? 1 : Mathf.Pow(Mathf.Clamp01(1 - (age - Lands - stuck) / .34f), 2);
        bool OwnPick(Swinger s, float t)
        {
            var eye = Camera.main;
            if (!eye || SemiFunc.IsSpectating()) return false;
            float raised = arm.Raised, up = 1 - (1 - raised) * (1 - raised), age = t - s.At, down = Down(age, s.Stuck), sway = Mathf.Sin(t * 1.7f);
            bool slung = NativeProps.InHand >= 0 || Chalky || pairUp && pairHolder == CabaretNetwork.Actor || leans || dice != null && (int)dice[1] == CabaretNetwork.Actor;
            var at = Vector3.Lerp(new Vector3(.27f, -.34f + .006f * sway, .56f), new Vector3(.27f, -.22f, .54f), up);
            // At the top the point of the pick stays in the corner of the eye: that is where one sees when to let go.
            var turn = Quaternion.Slerp(Quaternion.Euler(24, -14, -16), Quaternion.Euler(-34, -14, -9), up);
            // The point goes into the very place one struck, the handle leans in after it.
            var hits = Quaternion.Euler(36, -7 + s.Side * 150, -7 + s.Roll); var into = new Vector3(s.Side, -.02f, 1.5f);
            if (s.Into is Vector3 place) { into = eye.transform.InverseTransformPoint(place); into = into.normalized * Mathf.Clamp(into.magnitude, 1, 1.9f); }
            at = Vector3.Lerp(at, into - hits * Point, down); turn = Quaternion.Slerp(turn, hits, down);
            // Pulled out of the coal it gives a little jerk; held too long at the top the arms begin to shake.
            float free = age - Lands - s.Stuck; if (free > 0 && free < .16f && s.Stuck > .05f) turn *= Quaternion.Euler(0, 0, 9 * Mathf.Sin(free / .16f * Mathf.PI));
            float over = Mathf.Clamp01((float)(arm.Top - PrisonRules.Swing.Late) / .1f); if (over > 0) at += .004f * over * new Vector3(Mathf.Sin(t * 37), Mathf.Cos(t * 41), 0);
            // Grown: one turns it once before one's eyes, unless one is already at work again.
            float show = t - s.GrewAt; if (show < 1.7f)
            {
                float k = Mathf.SmoothStep(0, 1, show / .3f) * (1 - Mathf.SmoothStep(0, 1, (show - 1.35f) / .35f)) * (1 - up) * (1 - down);
                at = Vector3.Lerp(at, new Vector3(.03f, -.30f, .66f), k); turn = Quaternion.Slerp(turn, Quaternion.Euler(6, 90 + 360 * Mathf.SmoothStep(0, 1, show / 1.4f), 8), k);
            }
            at += Nosy(t) + Aside;
            s.Full = Mathf.MoveTowards(s.Full, slung ? 1 : 0, Time.deltaTime * 5);
            at = Vector3.Lerp(at, new Vector3(.45f, -.95f, .15f), s.Full);
            s.Pick.SetPositionAndRotation(eye.transform.TransformPoint(at), eye.transform.rotation * turn);
            Shining(s.Pick, eye.transform, t);
            return s.Full < .98f;
        }
        /// The front point of the pick, from its middle.
        static readonly Vector3 Point = new Vector3(0, .30f, .335f);
        /// Just at the top the light runs over the point of the pick: now.
        void Shining(Transform pick, Transform eye, float t)
        {
            double top = arm.Top; float k = top < -.03 || top > .20 ? 0 : Mathf.Sin(Mathf.Clamp01((float)(top + .03) / .23f) * Mathf.PI);
            if (top >= -.03 && !topped) { topped = true; Play("ready", pick.position - Middle, .10f); }
            if (top < -.1) topped = false;
            var shine = tip.Drawn.gameObject; if (shine.activeSelf != k > .01f) shine.SetActive(k > .01f);
            if (k <= .01f) return;
            shine.transform.position = pick.TransformPoint(Point) - eye.forward * .03f; shine.transform.rotation = eye.rotation * Quaternion.Euler(0, 0, t * 60);
            shine.transform.localScale = Vector3.one * .15f * (.5f + .5f * k); tip.Paint.color = new Color(1, .96f, .88f, .95f * k);
        }
        bool topped;
        bool GuestPick(int actor, Swinger s, float t)
        {
            var guest = NativeCabaretClient.FindGuest(actor);
            if (!guest || !guest.gameObject.activeInHierarchy) return false;
            var view = guest.GetComponent<NativeGuestView>();
            if (Carries(actor) || pairUp && pairHolder == actor) { s.Pick.SetPositionAndRotation(guest.TransformPoint(0, .42f, -.24f), guest.rotation * Quaternion.Euler(0, 90, 38)); return true; }
            float age = t - s.At, up = age > -.12f && age < 0 ? 1 + age / .12f : age < 0 ? 0 : Mathf.Max(0, 1 - age / Lands), down = Down(age, s.Stuck);
            var turn = Quaternion.Slerp(Quaternion.Euler(16, 0, -8), Quaternion.Euler(-62, 0, -6), up);
            turn = Quaternion.Slerp(turn, Quaternion.Euler(94, 0, -4), down);
            var grip = view ? view.FestiveGrip() : guest.TransformPoint(.27f, .45f, .27f);
            s.Pick.SetPositionAndRotation(grip + guest.rotation * turn * Vector3.up * .22f, guest.rotation * turn);
            return true;
        }
        static bool Carries(int actor)
        {
            int first = (int?)NativeCabaretClient.World?["snow"]?["first"] ?? -1, count = (NativeCabaretClient.World?["snow"]?["lumps"] as JArray)?.Count ?? 0;
            for (int i = 0; i < count; i++) if (Snowmen.StateOf(first + i) == Snowmen.Coal && NativeProps.HeldBy(first + i, actor)) return true;
            return false;
        }
        readonly Dictionary<int, Transform> tin = new Dictionary<int, Transform>();
        void Mugs(float t)
        {
            foreach (var pair in mugs)
            {
                float age = t - pair.Value;
                if (!tin.TryGetValue(pair.Key, out var cup) || !cup) tin[pair.Key] = cup = Thing("Mug", room);
                bool shown = age < 1.1f;
                Vector3 at = default; var turn = Quaternion.identity;
                float slide = Mathf.Sin(age * 7) * .22f;
                if (shown && pair.Key == CabaretNetwork.Actor)
                {
                    var eye = Camera.main; shown = eye;
                    if (eye) { at = eye.transform.TransformPoint(slide, -.22f, .55f); turn = eye.transform.rotation * Quaternion.Euler(70, 0, slide * 60); }
                }
                else if (shown)
                {
                    var guest = NativeCabaretClient.FindGuest(pair.Key); shown = guest;
                    if (guest) { var view = guest.GetComponent<NativeGuestView>(); at = (view ? view.FestiveGrip() : guest.TransformPoint(.27f, .45f, .27f)) + guest.right * slide; turn = guest.rotation * Quaternion.Euler(70, 0, 0); }
                }
                if (shown) cup.SetPositionAndRotation(at, turn);
                if (cup.gameObject.activeSelf != shown) cup.gameObject.SetActive(shown);
            }
        }

        // ---- the Mouse King's lines
        TextMeshPro words;
        int saying = -1;
        static string Line(int n) => n switch
        {
            0 => L.T("Я тут не сижу. Я тут царствую."),
            1 => L.T("За что я здесь? За сыр. За ОЧЕНЬ большой сыр."),
            2 => L.T("Копай, копай. Я двести лет копаю. Ложкой."),
            3 => L.T("Деревянный меня боится. Видишь, решётку поставил!"),
            4 => L.T("Стучишь фальшиво. У меня во дворце за это… тоже стучали."),
            5 => L.T("Золотой орех увидишь — неси деревянному. У него зубы, у нас срок."),
            6 => L.T("Семь голов у меня было. Осталась самая умная."),
            7 => L.T("Уголь на Рождество? Поздравляю, ты в списке плохих."),
            8 => L.T("Полный бункер — и срок короче. Арифметика!"),
            9 => L.T("Тише! Он сейчас уснёт у печки, и я покажу ему язык."),
            10 => L.T("Корона настоящая. Из-под шпрот."),
            12 => L.T("Моя! Третья слева. Она была умная, но невесёлая."),
            13 => L.T("Эту голову я потерял в карты. Корона, видишь, вернулась."),
            14 => L.T("Осторожно! Эту я носил только по субботам."),
            15 => L.T("Нашлась! А голова говорила: «Подержи, я сейчас»…"),
            16 => L.T("Эта жала. Зато какая походка была!"),
            17 => L.T("Самая первая! Ещё с маминым кусочком сыра внутри."),
            19 => L.T("Этот уголёк теперь мой. Попроси вежливо."),
            20 => L.T("Ладно, забирай. Я всё равно ем только сыр."),
            18 => L.T("Все шесть! Двести лет ждал. Деревянный, ЧЕСТЬ отдай!"),
            _ => L.T("Выйдешь — передай наверху: трон мой, сыр мой, я вернусь.")
        };
        void BuildBubble()
        {
            var sample = LoadingUI.instance ? LoadingUI.instance.levelNameText : null;
            // Under something that is on: a label woken later goes back to its own sizes.
            words = QuestReplaceKit.Text(place, "Mouse King's words", Middle + V(plan["mouse"]) + new Vector3(-1.2f, .85f, 0), Quaternion.Euler(0, 90, 0), new Vector2(1.5f, .42f), 1.05f, new Color(1, .93f, .78f), sample ? DjHud.Alphabet(sample.font) : null, owned);
            words.transform.SetParent(room, true); words.gameObject.SetActive(false);
        }
        void Speak(int line, float age)
        {
            bool shown = line >= 0 && age < 4;
            if (words.gameObject.activeSelf != shown) words.gameObject.SetActive(shown);
            if (!shown) { saying = -1; return; }
            if (line != saying)
            {
                saying = line;
                // What he tells at the box is read over the box: one's eyes are there, and higher up the time left is in the way.
                words.transform.localPosition = V(plan["mouse"]) + (line < Secrets ? new Vector3(-1.2f, .85f, 0) : new Vector3(-1.14f, .22f, 0));
                words.text = line < Secrets ? Line(line) : secretFor == CabaretNetwork.Actor ? Secret(line) : L.T("(шепчет что-то на ухо)");
            }
            words.alpha = Mathf.Clamp01(age * 5) * Mathf.Clamp01((4 - age) * 3);
            var eye = Camera.main;
            if (!eye) return;
            var to = words.transform.position - eye.transform.position; to.y = 0;
            if (to.sqrMagnitude > .01f) words.transform.rotation = Quaternion.LookRotation(to);
        }
    }
}
