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
        enum Aim { None, Rack, Lever, Pipe, Door, Tally, Mouse, Bars }

        const float Lands = .11f;
        readonly Transform[,] cracks = new Transform[8, 4], seams = new Transform[8, 3];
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
                for (int k = 0; k < 4; k++) { cracks[i, k] = parts["Crack" + i + "." + (k + 1)]; cracks[i, k].gameObject.SetActive(false); }
                for (int k = 0; k < 3; k++) seams[i, k] = parts["Seam" + i + "." + k];
                cracked[i] = broke[i] = -99;
            }
            for (int i = 0; i < 6; i++) { piles[i] = parts["Pile" + i]; piles[i].gameObject.SetActive(false); piled[i] = -99; }
            cart = parts["Cart"].localPosition;
            guardNut = Thing("Nut", room); guardNut.localScale = Vector3.one * .11f; guardNut.gameObject.SetActive(false);
            chalk = QuestReplaceKit.Lit(new Color(.2f, .2f, .19f), 0, 0, new Color(.52f, .51f, .47f), owned);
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
            (shape, paint) = instance.props[IsNut(lump) ? "Nut" : "Lump" + lump % 3];
            return true;
        }
        internal static bool IsNut(int lump) => ((int?)State?["nut"] ?? -1) == lump;

        // ---- the use key
        static bool HasPick(int actor) => instance && instance.jail?["picks"] is JArray who && who.Any(a => (int)a == actor);
        static void Send(JObject k) => NativeCabaretClient.QuestAction(new JObject { { "action", "quest" }, { "command", new JObject { { "do", "jail_work" }, { "k", k } } } });
        readonly PrisonRules.Swing arm = new PrisonRules.Swing();
        bool wasDown, spent;
        int askedFrame;
        float nextAsk;

        // The key on either of the game's input paths, as PropThrow reads it.
        static bool Down(KeyCode key)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return Pad.KeyHeld(key) || kb != null && Enum.TryParse(key.ToString(), out UnityEngine.InputSystem.Key k) && k != UnityEngine.InputSystem.Key.None && kb[k].isPressed;
        }
        internal static bool Use(bool input, KeyCode key, out string hint)
        {
            hint = "";
            return instance && instance.ready && instance.jail != null && Camera.main && Contains(Camera.main.transform.position) && instance.UseHere(input, key, out hint);
        }
        /// Said beside the prompt of what one carries: where it belongs.
        internal static string Belongs()
        {
            int held = NativeProps.InHand, first = (int?)NativeCabaretClient.World?["snow"]?["first"] ?? -1;
            if (!instance || instance.jail == null || held < 0 || first < 0 || Snowmen.StateOf(held) != Snowmen.Coal) return "";
            return held - first == ((int?)instance.jail["nut"] ?? -1) ? L.T("Орех — Щелкунчику в окошко") : L.T("Уголь — в бункер");
        }
        bool UseHere(bool input, KeyCode key, out string hint)
        {
            hint = "";
            if (!Sentence(CabaretNetwork.Actor, out _, out _)) return false;
            bool down = input && !WorldKeys.Typing && Down(key), pressed = down && !wasDown;
            if (Time.frameCount - askedFrame > 1) { arm.Drop(); pressed = false; spent = down; }
            askedFrame = Time.frameCount; wasDown = down;
            if (!down) spent = false;
            var eye = Camera.main.transform;
            Vector3 from = eye.position - Middle, way = eye.forward;
            bool pick = HasPick(CabaretNetwork.Actor);
            var aim = Look(from, way, out int which, out var mark);
            int face = pick && aim == Aim.None ? Face(from, way, out _) : -1;

            string say = aim switch
            {
                Aim.Rack => pick ? L.T("   Повесить кирку") : L.T("   Взять кирку"),
                Aim.Lever => hopper >= 6 ? L.T("   Дёрнуть рычаг") : "",
                Aim.Pipe => L.T("   Стукнуть по трубе"),
                Aim.Door => L.T("   Потрясти дверь"),
                Aim.Tally => L.T("   Нацарапать чёрточку"),
                Aim.Mouse => L.T("   Поговорить с Мышиным королём"),
                Aim.Bars => L.T("   Провести кружкой по решётке"),
                _ => ""
            };
            if (aim == Aim.Lever && say.Length == 0) hint = L.T("В бункере угля: ") + Mathf.Max(0, hopper) + L.T(" из 6");
            else if (say.Length > 0) hint = key + say;
            else if (face >= 0) hint = key + L.T("   Держать — замах, отпустить — удар");
            else if (!pick && Face(from, way, out _) >= 0) hint = L.T("Нужна кирка: они висят слева от угля");

            if (pressed && !spent && arm.Raised <= 0 && aim != Aim.None)
            {
                spent = true;
                Act(aim, which, mark, pick);
            }
            if (down && spent && aim == Aim.Bars && Time.time >= nextAsk) Act(aim, which, mark, pick);

            var blow = arm.Step(pick && down && !spent, Time.unscaledTimeAsDouble);
            if (!pick) arm.Drop();
            if (blow != PrisonRules.Blow.None) Strike(from, way, blow == PrisonRules.Blow.Full);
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
        sealed class Swinger { internal float At = -9, Full; internal Transform Pick; internal int Seen; }
        readonly Dictionary<int, Swinger> swingers = new Dictionary<int, Swinger>();
        readonly Dictionary<int, float> mugs = new Dictionary<int, float>();
        void Strike(Vector3 from, Vector3 way, bool full)
        {
            Swings(CabaretNetwork.Actor).At = Time.time;
            int face = Face(from, way, out var at);
            if (face >= 0)
            {
                Send(new JObject { { "op", "strike" }, { "face", face }, { "full", full } });
                Soon(Lands, () => { Dig(at, full); Kick(full ? 2.4f : 1.2f); });
                return;
            }
            if (!Physics.Raycast(Middle + from, way, out var hit, 2.1f, 1, QueryTriggerInteraction.Ignore) || !hit.collider.name.StartsWith("Mine box", StringComparison.Ordinal)) return;
            Send(new JObject { { "op", "strike" }, { "full", full } });
            var place = hit.point - Middle; var back = hit.normal;
            Soon(Lands, () => { Ring(place, back); Kick(1.8f, .14f); });
        }
        Swinger Swings(int actor) { if (!swingers.TryGetValue(actor, out var s)) swingers[actor] = s = new Swinger(); return s; }
        void Dig(Vector3 at, bool full)
        {
            Play(full ? "heavy" : "coal", at, full ? 1 : .75f);
            if (full) { Sway(at, .16f); Soon(.12f, () => Shaken(at, .5f)); }
            Spark(at, Vector3.back, full ? 26 : 9, full ? 5.5f : 3.6f);
            Dust(at, Vector3.back * .9f, full ? 9 : 4, full ? .34f : .22f, full ? .42f : .3f);
            Chip(at, Vector3.back, full ? 9 : 3, .022f, full ? 3.1f : 2.1f);
        }
        void Ring(Vector3 at, Vector3 back)
        {
            Play("stone", at, .9f);
            Spark(at, back + Vector3.up * .3f, 34, 6.5f);
            Dust(at, back * .5f, 2, .16f, .2f);
        }

        // ---- what the server tells of
        void Happened(string kind, Vector3 at, int actor)
        {
            bool mine = actor == CabaretNetwork.Actor;
            switch (kind)
            {
                case "in": Play("slam", at + Vector3.up, .8f); Dust(at, Vector3.up * .3f, 8, .35f, .3f); break;
                case "bell": for (int i = 0; i < 3; i++) Soon(i * .55f, () => Play("bell", at + Vector3.up * 2, .9f, .8f)); break;
                case "pick": Play("stone", at, .3f, 1.5f); break;
                case "hit":
                case "blow":
                    if (mine) break;
                    Swings(actor).At = Time.time + .1f;
                    var spot = at + new Vector3(UnityEngine.Random.Range(-.25f, .25f), UnityEngine.Random.Range(-.2f, .2f), -.12f);
                    Soon(Lands + .1f, () => { Dig(spot, kind == "blow"); KickNear(spot, .7f, 5); });
                    break;
                case "ring":
                    if (mine) break;
                    Swings(actor).At = Time.time + .1f;
                    Soon(Lands + .1f, () => Ring(at, Vector3.up));
                    break;
                case "lump": Soon(mine ? 0 : Lands, () => Falls(at, false)); break;
                case "nut": Soon(mine ? 0 : Lands, () => Falls(at, true)); break;
                case "lever": pulled = Time.time; Play("bars", V(plan["lever"]), .6f, .8f); Soon(.35f, () => Play("chute", V(plan["hopper"]["at"]) + Vector3.up * .4f, 1)); break;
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
            }
        }
        void Falls(Vector3 at, bool golden)
        {
            int face = 0; float least = 99; var faces = (JArray)plan["faces"];
            for (int i = 0; i < faces.Count; i++) { float off = Mathf.Abs((float)faces[i]["at"][0] - at.x); if (off < least) { least = off; face = i; } }
            broke[face] = Time.time;
            Play("break", at, 1); Dust(at + Vector3.back * .15f, Vector3.back * .8f, 16, .42f, .5f, null, .3f, 3.4f); Chip(at, Vector3.back, 18, .034f, 2.8f);
            Shaken(at, .8f); Sway(at, .22f); KickNear(at, 2, 6);
            if (golden) { Play("bell", at, .8f, 1.5f); Spark(at + Vector3.back * .2f, Vector3.back, 40, 3, Gold, .02f); Flash(at + Vector3.back * .4f, Gold, 2.2f); }
        }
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
            else if (state == "point" || state == "clap") toward = V(plan["faces"][Mathf.Clamp(arg, 0, 7)]["at"]);
            else if (state == "tease") toward = guard.Figure.Root.localPosition;
            else if (state != "sleep") { var eye = Camera.main; if (eye && (eye.transform.position - Middle - MouseAt).magnitude < 5) toward = eye.transform.position - Middle; }
            mouse.Tick(new PrisonMouse.Now { State = state, From = (ulong)q[1], Until = (ulong)q[2], Arg = arg }, now, hz, MouseAt, toward, note >= 0 ? into : -1, dt);
            Speak(state == "talk" ? arg : -1, (float)((now - (ulong)q[1]) / hz));
        }
        void Working(double now, float hz, float dt)
        {
            float t = Time.time;
            if (jail["faces"] is JArray points) for (int i = 0; i < 8 && i < points.Count; i++)
            {
                int have = (int)points[i];
                if (have > dug[i]) cracked[i] = t;
                if (have != dug[i]) { dug[i] = have; for (int k = 0; k < 4; k++) cracks[i, k].gameObject.SetActive(k < have); }
                // A fresh blow jars what is loose; a lump gone leaves a hollow that the coal behind it fills under the dust.
                float jar = Mathf.Max(0, 1 - (t - cracked[i]) / .22f), gone = Mathf.Clamp01((t - broke[i]) / 1.5f);
                for (int k = 0; k < 3; k++)
                {
                    float back = k == 2 ? 0 : (1 - Mathf.SmoothStep(0, 1, gone)) * (k == 0 ? .30f : .16f);
                    seams[i, k].localPosition = V(plan["faces"][i]["at"]) + new Vector3(0, 0, back) + jar * (3 - k) * .004f * new Vector3(Mathf.Sin(t * 90 + k), Mathf.Cos(t * 80 + k), 0);
                }
            }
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
            if (have > hopper) for (int i = hopper; i < have && i < 6; i++) { piles[i].gameObject.SetActive(true); piled[i] = t; }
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
                else { float settle = Mathf.Clamp01((t - piled[i]) / .3f); piles[i].gameObject.SetActive(true); piles[i].localPosition = Vector3.up * .22f * (1 - settle) * (1 - settle); }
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
                s.Seen = Time.frameCount;
                bool shown = actor == CabaretNetwork.Actor ? OwnPick(s, t) : GuestPick(actor, s, t);
                if (s.Pick.gameObject.activeSelf != shown) s.Pick.gameObject.SetActive(shown);
            }
            List<int> gone = null;
            foreach (var pair in swingers) if (pair.Value.Pick && pair.Value.Seen != Time.frameCount) (gone ??= new List<int>()).Add(pair.Key);
            if (gone != null) foreach (int actor in gone) { Destroy(swingers[actor].Pick.gameObject); swingers.Remove(actor); }
            Mugs(t);
        }
        /// How far down the pick is: up to `raised` before the blow, 1 when it lands, back to 0 after it.
        static float Down(float age) => age < 0 ? 0 : age < Lands ? age / Lands * (age / Lands) : Mathf.Pow(Mathf.Clamp01(1 - (age - Lands) / .34f), 2);
        bool OwnPick(Swinger s, float t)
        {
            var eye = Camera.main;
            if (!eye || SemiFunc.IsSpectating()) return false;
            float up = arm.Raised, age = t - s.At, down = Down(age), sway = Mathf.Sin(t * 1.7f);
            bool slung = NativeProps.InHand >= 0;
            var at = Vector3.Lerp(new Vector3(.27f, -.34f + .006f * sway, .56f), new Vector3(.25f, -.06f, .40f), up);
            var turn = Quaternion.Slerp(Quaternion.Euler(24, -14, -16), Quaternion.Euler(-58, -8, -10), up);
            at = Vector3.Lerp(at, new Vector3(.10f, -.20f, .66f), down); turn = Quaternion.Slerp(turn, Quaternion.Euler(86, -10, -8), down);
            if (up > .99f) at += .003f * new Vector3(Mathf.Sin(t * 37), Mathf.Cos(t * 41), 0);
            s.Full = Mathf.MoveTowards(s.Full, slung ? 1 : 0, Time.deltaTime * 5);
            at = Vector3.Lerp(at, new Vector3(.45f, -.95f, .15f), s.Full);
            s.Pick.SetPositionAndRotation(eye.transform.TransformPoint(at), eye.transform.rotation * turn);
            return s.Full < .98f;
        }
        bool GuestPick(int actor, Swinger s, float t)
        {
            var guest = NativeCabaretClient.FindGuest(actor);
            if (!guest || !guest.gameObject.activeInHierarchy) return false;
            var view = guest.GetComponent<NativeGuestView>();
            if (Carries(actor)) { s.Pick.SetPositionAndRotation(guest.TransformPoint(0, .42f, -.24f), guest.rotation * Quaternion.Euler(0, 90, 38)); return true; }
            float age = t - s.At, up = age > -.12f && age < 0 ? 1 + age / .12f : age < 0 ? 0 : Mathf.Max(0, 1 - age / Lands), down = Down(age);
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
            if (line != saying) { saying = line; words.text = Line(line); }
            words.alpha = Mathf.Clamp01(age * 5) * Mathf.Clamp01((4 - age) * 3);
            var eye = Camera.main;
            if (!eye) return;
            var to = words.transform.position - eye.transform.position; to.y = 0;
            if (to.sqrMagnitude > .01f) words.transform.rotation = Quaternion.LookRotation(to);
        }
    }
}
