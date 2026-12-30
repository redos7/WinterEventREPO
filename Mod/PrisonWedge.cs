using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;

namespace StarlightCabaret
{
    // The piece for two (Server/src/prison_wedge.rs): a block that stands out of the wall, the wedge one holds and another strikes,
    // and the five big things behind such blocks, which stand about the mine afterwards and do something. Grey boxes where the art
    // has not brought its own.
    internal sealed partial class Prison
    {
        internal static bool Pairs => NativeCabaretClient.Implements("jail_pair");
        const float BlockOut = .16f, BlockDeep = .10f, StepIn = .022f; const int Steps = 8, Bigs = 5;
        static readonly Vector3 WedgeOff = new Vector3(-.57f, 0, 0);
        bool pairUp; int pairFace = -1, pairStep, pairHolder; ulong pairFrom, pairDown; float blockOut, pairSeen = -99, drivenAt = -99, jumpAt = -99, setAt = -99, setSent = -99, brokeAt = -99, backAt = -99; bool pairSet, pairLies, holding, leans, foretold; string pairHint = "";
        const float shardLow = .25f; int pairKind = -1, blowsHere, heldHere; Vector3 wedgeAt, jumpFrom; Quaternion wedgeTurn = Quaternion.identity;
        Transform block, wedge, niche, joint, cornerLamp; readonly Transform[] shards = new Transform[5]; readonly Vector3[] shardAt = new Vector3[5]; readonly bool[] landed = new bool[5];
        Mesh split; GameObject splitDrawn; int splitTo = -1; Light pairLight, starry, corner; SpriteLike wedgeStar; Material jointGold, stoneDark;
        readonly List<Vector2[]> runs = new List<Vector2[]>();
        static Vector3 Place(int big) => V(Duo["big"][big]);

        void BuildPair()
        {
            pairUp = Pairs; if (!pairUp) return;
            stoneDark = QuestReplaceKit.Lit(new Color(.20f, .19f, .22f), 0, .15f, new Color(.060f, .058f, .070f), owned); var iron = QuestReplaceKit.Lit(new Color(.42f, .43f, .46f), .2f, .3f, new Color(.13f, .13f, .145f), owned);
            jointGold = new Material(Shader.Find("Sprites/Default")) { name = "Light in the joint", color = new Color(1.6f, 1.1f, .45f, .9f) }; owned.Add(jointGold);
            block = Part("Wedge.block", () => { var b = Hollow("Wedge.block"); QuestReplaceKit.Block(b, PrimitiveType.Cube, new Vector3(0, 0, .15f), new Vector3(1.10f, 1.15f, .50f), Quaternion.identity, stoneDark); return b; });
            joint = Part("Wedge.joint", () =>
            {
                var j = Hollow("Wedge.joint"); foreach (int k in new[] { -1, 1 }) { QuestReplaceKit.Block(j, PrimitiveType.Cube, new Vector3(k * .565f, 0, -.15f), new Vector3(.03f, 1.20f, .02f), Quaternion.identity, jointGold); QuestReplaceKit.Block(j, PrimitiveType.Cube, new Vector3(0, k * .59f, -.15f), new Vector3(1.16f, .03f, .02f), Quaternion.identity, jointGold); }
                return j;
            });
            niche = Part("Wedge.niche", () =>
            {
                var n = Hollow("Wedge.niche"); var rough = QuestReplaceKit.Lit(new Color(.16f, .13f, .11f), 0, .05f, new Color(.10f, .066f, .03f), owned);
                QuestReplaceKit.Block(n, PrimitiveType.Cube, new Vector3(0, 0, .95f), new Vector3(1.1f, 1.15f, .04f), Quaternion.identity, rough);
                foreach (int k in new[] { -1, 1 }) { QuestReplaceKit.Block(n, PrimitiveType.Cube, new Vector3(k * .58f, 0, .42f), new Vector3(.10f, 1.25f, 1.1f), Quaternion.identity, rough); QuestReplaceKit.Block(n, PrimitiveType.Cube, new Vector3(0, k * .60f, .42f), new Vector3(1.2f, .10f, 1.1f), Quaternion.identity, rough); }
                return n;
            });
            for (int i = 0; i < 5; i++)
            {
                int n = i; shardAt[i] = i < 4 ? new Vector3(i % 2 == 0 ? -.28f : .27f, i < 2 ? .29f : -.29f, .15f) : new Vector3(0, 0, -.02f);
                shards[i] = Part("Wedge.block." + i, () => { var s = Hollow("Wedge.block." + n); QuestReplaceKit.Block(s, PrimitiveType.Cube, Vector3.zero, n < 4 ? new Vector3(.53f, .55f, .46f) : new Vector3(.34f, .32f, .16f), Quaternion.Euler(4 * n, 7 * n, 3), stoneDark); return s; }); if (parts.ContainsKey("Wedge.block." + i)) shardAt[i] = shards[i].localPosition - new Vector3(0, 1.25f, 6.40f); shards[i].gameObject.SetActive(false);
            }
            if (props.ContainsKey("Wedge")) wedge = Thing("Wedge", room);
            else
            {
                wedge = Hollow("Wedge"); QuestReplaceKit.Block(wedge, PrimitiveType.Cube, new Vector3(0, 0, .02f), new Vector3(.085f, .085f, .05f), Quaternion.identity, iron); QuestReplaceKit.Block(wedge, PrimitiveType.Cube, new Vector3(0, 0, .12f), new Vector3(.06f, .06f, .18f), Quaternion.identity, iron);
                QuestReplaceKit.Block(wedge, PrimitiveType.Cube, new Vector3(0, 0, .26f), new Vector3(.055f, .028f, .16f), Quaternion.identity, iron); QuestReplaceKit.Block(wedge, PrimitiveType.Cylinder, new Vector3(-.24f, -.03f, .06f), new Vector3(.032f, .22f, .032f), Quaternion.Euler(0, 0, 84), Plain(new Color(.44f, .30f, .18f)));
            }
            split = new Mesh { name = "Cracks of the block" }; split.MarkDynamic(); owned.Add(split); splitDrawn = new GameObject("Cracks of the block"); splitDrawn.transform.SetParent(block, false); Show(splitDrawn, split, fissure).receiveShadows = false;
            pairLight = Shine("Light behind the block", room, Vector3.zero, Gold, 0, 2.6f); wedgeStar = Star("Wedge is set", room, (Texture2D)starDrawn.Paint.mainTexture);
            foreach (var t in new[] { block, joint, niche, wedge }) t.gameObject.SetActive(false);
            BuildBigs();
        }
        Transform Hollow(string name) { var t = new GameObject(name).transform; t.SetParent(room, false); return t; }

        // ---- the hands
        bool BlockAt(int face) => pairUp && face == pairFace && pairDown == 0;
        /// Somebody holds the wedge and has not set it yet, or only just: the raised pick waits for the hand that lets it go.
        bool AwaitsWedge => pairHolder != 0 && pairHolder != CabaretNetwork.Actor && (!pairSet || Time.time - setSeen < .8f);
        float setSeen = -99; bool setWas;
        /// The wedge: one takes it, holds it to the joint with the key, and sets it again after every blow. True: the key is spoken for.
        bool AtWedge(Vector3 from, Vector3 way, bool down, bool pressed, KeyCode key, out string hint)
        {
            hint = ""; pairHint = "";
            if (!pairUp || pairFace < 0 || pairDown > 0 || NativeProps.InHand >= 0) { LetGo(false); Lean(false); return false; }
            int me = CabaretNetwork.Actor; float t = Time.time; bool mine = pairHolder == me || t - setSent < .6f; var face = FaceAt(pairFace); var front = new Vector3(face.x, face.y, face.z - BlockDeep - blockOut);
            if ((front - from).magnitude > 2.5f) { LetGo(true); Lean(false); return false; }
            // The server has not taken it, or has given it free: the hand is empty again.
            if (holding && !mine && t - setSent > 1.2f) holding = false;
            float best = 1; bool at = On(from, way, wedgeAt, 2.4f, mine ? .80f : .27f, mine ? .85f : .34f, ref best);
            if (mine)
            {
                if (!at && !holding) return false;
                if (pressed || down && !pairSet && !holding && t - drivenAt > 1.05f && t - setSent > 1.05f && heldHere > 0) SetWedge();
                else if (!down && holding) LetGo(true);
                if (heldHere < 5) hint = holding || pairSet ? L.T("Держите: сейчас ударят") : key + L.T("   Поставить клин ещё раз");
                return true;
            }
            if (pairHolder == 0 && at)
            {
                hint = key + L.T("   Держать клин"); if (pressed && t - jumpAt > .9f) SetWedge(); return true;
            }
            float side = 1; bool edge = pairHolder != 0 && On(from, way, front + new Vector3(.40f, -.05f, 0), 2.3f, .17f, .60f, ref side);
            if (edge) { hint = key + L.T("   Навалиться на глыбу"); Lean(down); return true; }
            Lean(false);
            if (blowsHere < 5) pairHint = pairHolder == 0 ? L.T("Один не сдвинет: пусть кто-то держит клин") : pairSet ? L.T("Клин стоит — бейте!") : L.T("Ждите, пока клин поставят");
            return false;
        }
        void SetWedge()
        {
            holding = true; setSent = setAt = Time.time; heldHere++; Send(new JObject { { "op", "wedge" }, { "on", true } }); Seats();
        }
        void LetGo(bool tell) { if (!holding) return; holding = false; if (tell) Send(new JObject { { "op", "wedge" }, { "on", false } }); }
        void Lean(bool on) { if (leans == on) return; leans = on; if (pairFace >= 0) Send(new JObject { { "op", "lean" }, { "on", on } }); }
        void Seats() { if (!Play("wedgeset", wedgeAt, .6f)) Play("stone", wedgeAt, .34f, 1.75f); }
        /// One's own blow: it lands on one's own screen when the pick does.
        void StrikeBlock(Vector3 from, Vector3 way, bool full, bool clean)
        {
            // Clean is what comes right after the wedge was set.
            clean = full && pairSet && Time.time - setSeen < .5f;
            var s = Swings(CabaretNetwork.Actor); s.Blow(Time.time, clean, 0); row = 0; glintFace = -1; blowsHere++; bool good = pairHolder != 0 && pairSet; foretold = good;
            var face = FaceAt(pairFace); s.Into = Middle + (pairHolder != 0 ? wedgeAt : from + way * ((face.z - BlockDeep - blockOut - from.z) / Mathf.Max(.2f, way.z)));
            Send(new JObject { { "op", "strike" }, { "face", pairFace }, { "full", full }, { "clean", clean }, { "at", new JArray(0, 0) } });
            Soon(Lands, () => { if (good) Drives(Mathf.Min(Steps, pairStep + 1), 1, clean); else Dull(); Kick(clean ? 1.8f : 2.2f); });
        }
        void Dull() { var at = pairHolder != 0 ? wedgeAt : FaceAt(Mathf.Max(0, pairFace)) + Vector3.back * .3f; Play("stone", at, .5f, .8f); Spark(at, Vector3.back, 5, 2); }
        /// The wedge goes in a step, each deeper in tone than the last.
        void Drives(int step, float near, bool clean)
        {
            var at = wedgeAt; int n = Mathf.Clamp(step, 1, Steps);
            if (!Play("wedgehit" + n, at, near)) { Play("stone", at, .8f * near, 1.30f - .075f * n); Play("heavy", at, .55f * near, 1.05f - .05f * n); Play("step" + (Steps + 1 - n), at, .42f * near, .5f, true, ToTheBeat()); }
            if (n >= 3 && n % 2 == 1 && n != crackSaid) { crackSaid = n; Play("blockcrack" + (n - 1) / 2, at + new Vector3(.4f, 0, .2f), .7f * near); }
            Worked(true, n); Spark(at, Vector3.back + Vector3.up * .3f, clean ? 34 : 22, 4.6f, new Color(1, .78f, .42f), .018f); Dust(at + new Vector3(.3f, 0, 0), Vector3.back * .8f, 9, .30f, .42f, Powder, .3f);
            Chip(at + new Vector3(.25f, -.2f, 0), Vector3.back, 7, .026f, 2.2f); Glow(at + Vector3.back * .3f, Gold, .7f + .12f * n); Shaken(at, .3f + .06f * n); shudder = Time.time;
        }
        float shudder = -99; int crackSaid;

        // ---- what the server tells of
        bool PairHappened(string kind, Vector3 at, int actor, int n)
        {
            bool mine = actor == CabaretNetwork.Actor; float t = Time.time;
            switch (kind)
            {
                case "block": if (!Play("grind", at, 1)) { Play("rumble", at, .8f, 1.15f); Play("chute", at, .4f, .6f); } KickNear(at, 1.6f, 9); Shaken(at, 1); return true;
                case "wedgeset": if (!mine) Seats(); return true;
                case "blockring": if (!mine) { Swings(actor).Blow(t + .1f, false, 0); Soon(Lands + .1f, Dull); } return true;
                case "drive":
                    int step = n & 15; holding = false;
                    if (mine) { if (!foretold) Drives(step, 1, false); foretold = false; drivenAt = t; return true; }
                    Swings(actor).Blow(t + .1f, false, 0); Swings(actor).Into = Middle + wedgeAt; drivenAt = t + Lands + .1f;
                    Soon(Lands + .1f, () => { Drives(step, .85f, false); KickNear(wedgeAt, .8f, 4); }); return true;
                case "dzing": jumpAt = t; jumpFrom = wedgeAt; holding = false; foretold = false; if (!Play("dzing", at, .9f)) { Play("stone", at, .7f, 2.1f); Play("step8", at, .5f, 1.5f, true); Soon(.62f, () => Play("stone", wedgeAt, .35f, 2.4f)); Soon(.80f, () => Play("stone", wedgeAt, .22f, 2.7f)); } return true;
                case "blockfall": holding = leans = false; pairKind = n < Bigs ? n : -1; brokeAt = t + (mine ? 0 : Lands + .1f); Breaks(); return true;
                case "blockback": if (n == 0) { backAt = t; Play("rumble", at, .5f, 1.3f); } return true;
                case "toy": Toy(n, actor == 0); return true;
            }
            return false;
        }

        // ---- every frame
        void Pairing(double now, float hz, float t, float dt)
        {
            if (!pairUp) return;
            var p = jail["pair"] as JArray; int was = pairFace;
            if (p != null && p.Count >= 10)
            {
                pairFace = (int)p[0]; pairFrom = (ulong)p[1]; int step = (int)p[2]; pairHolder = (int)p[4]; pairSet = (ulong)p[5] > 0 || pairHolder == CabaretNetwork.Actor && holding && t - setSent < .7f; pairLies = (bool)p[6]; pairDown = (ulong)p[7];
                if (pairSet && !setWas) setSeen = t; setWas = pairSet;
                if (pairDown > 0) pairKind = (int)p[8];
                if (step != pairStep && (step < pairStep || t >= drivenAt)) pairStep = step;
                if (was != pairFace) { blowsHere = heldHere = crackSaid = 0; pairStep = step; splitTo = -1; Cracked(); blockOut = (now - pairFrom) / hz > 2 ? BlockOut : 0; for (int i = 0; i < 5; i++) landed[i] = false; if (pairDown > 0) brokeAt = t - (float)((now - pairDown) / hz); else brokeAt = -99; }
                pairSeen = t;
            }
            else if (pairFace >= 0 && (pairDown > 0 || t - backAt > 1.4f)) { Closed(); return; }
            if (pairFace < 0) return;
            float age = t - brokeAt; bool down = pairDown > 0 && age >= 0, stands = !down || age < .45f; var face = FaceAt(pairFace);
            blockOut = Mathf.MoveTowards(blockOut, p == null ? 0 : BlockOut, dt * (p == null ? .13f : .11f)); float grinds = blockOut > .001f && blockOut < BlockOut - .001f ? 1 : 0, jolt = Mathf.Max(grinds * .5f, Mathf.Clamp01(1 - (t - shudder) / .16f));
            var at = new Vector3(face.x, face.y, face.z - blockOut) + new Vector3(Mathf.Sin(t * 91), Mathf.Cos(t * 77), 0) * .004f * jolt;
            float lean = pairStep * .35f + (down ? 11 * Mathf.Pow(Mathf.Clamp01(age / .45f), 2.4f) : 0); var turn = Quaternion.Euler(-lean, 0, 0); var foot = new Vector3(0, -.575f, -.1f);
            Set(block, stands); if (stands) { block.localPosition = at + foot - turn * foot; block.localRotation = turn; }
            Set(joint, stands && blockOut > .02f); joint.localPosition = new Vector3(face.x, face.y, face.z);
            Set(niche, down); niche.localPosition = new Vector3(face.x, face.y, face.z);
            // Behind it there is a hollow and not a wall of coal.
            foreach (int k in Behind) Set(seams[pairFace, k], false);
            // The gold in the seam breathes, stronger with every step; the stones about it are too black to show it.
            if (glows.TryGetValue("joint", out var glowing)) glowing.paint.SetColor(Emits, glowing.glow * (.45f + .09f * pairStep + .16f * Mathf.Sin(t * 2.2f)));
            else if (joint.gameObject.activeSelf && joint.TryGetComponent<MeshRenderer>(out var seam)) { seamGold ??= new MaterialPropertyBlock(); seamGold.SetColor(Emits, Warmed * (.75f + .05f * pairStep + .15f * Mathf.Sin(t * 2.2f))); seam.SetPropertyBlock(seamGold); }
            if (splitTo != pairStep) Splits();
            Wedging(at, stands && p != null, t, dt);
            float warm = down ? Mathf.SmoothStep(0, 3.0f, (age - .40f) / .5f) * (1 - Mathf.SmoothStep(0, 1, (age - 7.6f) / 1.2f)) : blockOut / BlockOut * (.55f + .13f * pairStep + .15f * Mathf.Sin(t * 2.2f));
            pairLight.intensity = warm; pairLight.transform.localPosition = new Vector3(face.x, face.y, down ? 6.55f : 5.95f);
            if (stands && UnityEngine.Random.value < dt * (1.5f + pairStep)) Dust(at + new Vector3(UnityEngine.Random.Range(-.5f, .5f), .55f, -.05f), Vector3.down * .5f, 1, .16f, .26f, Powder, .05f, 1.4f);
            if (down) { Tumbles(face, age, dt); if (pairKind >= 0) Brings(face, age, t); }
        }
        static readonly int[] Behind = { 0, 3, 4 };
        static void Set(Transform t, bool on) { if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on); }
        void Wedging(Vector3 at, bool there, float t, float dt)
        {
            Set(wedge, there); bool star = there && pairSet; Set(wedgeStar.Drawn.transform, star); if (!there) return;
            var front = at + new Vector3(WedgeOff.x, 0, -BlockDeep); float far = t - jumpAt;
            var goal = front + new Vector3(0, 0, .10f - .34f + StepIn * pairStep); var turn = pairSet ? Quaternion.identity : Quaternion.Euler(pairHolder != 0 ? 9 : 17, pairHolder != 0 ? 5 : 11, 0);
            if (!pairSet) goal += new Vector3(-.01f, -.035f, -.02f);
            if (pairLies) { goal = new Vector3(front.x - .12f, .05f, front.z - .42f); turn = Quaternion.Euler(4, 118, 88); }
            if (far < .9f)
            {
                // Up and over, spinning like a coin, and it hops once.
                float k = Mathf.Clamp01(far / .72f), hop = far > .72f ? Mathf.Sin((far - .72f) / .18f * Mathf.PI) * .07f : 0; goal = Vector3.Lerp(jumpFrom, new Vector3(front.x - .12f, .05f, front.z - .42f), k) + Vector3.up * (4 * .62f * k * (1 - k) + hop);
                wedgeAt = goal; wedgeTurn = Quaternion.Euler(-900 * k, 118 * k, 88 * k);
            }
            else { wedgeAt = Vector3.Lerp(wedgeAt, goal, 1 - Mathf.Exp(-dt * 22)); wedgeTurn = Quaternion.Slerp(wedgeTurn, turn, 1 - Mathf.Exp(-dt * 20)); if ((wedgeAt - goal).sqrMagnitude > 1) wedgeAt = goal; }
            wedge.localPosition = wedgeAt; wedge.localRotation = wedgeTurn;
            // Set: its head shines, that is the word for the other one.
            var eye = Camera.main; if (!star || !eye) return;
            var s = wedgeStar.Drawn.transform; s.position = Middle + wedgeAt + Vector3.back * .05f; s.rotation = eye.transform.rotation * Quaternion.Euler(0, 0, t * 40); s.localScale = Vector3.one * (.30f + .05f * Mathf.Sin(t * 9)); wedgeStar.Paint.color = new Color(1, .93f, .74f, .95f);
        }
        MaterialPropertyBlock seamGold;
        /// The block's front in its own metres, as Authoring/prison/block_shape.py cuts it: a few tilted planes, and a crooked outline.
        static float Front(float x, float y) => Mathf.Max(-.096f + .020f * x - .016f * y, -.1376f - .2344f * x + .0164f * y, -.1891f - .0742f * x + .3215f * y, -.1667f + .2316f * x + .1745f * y, -.2080f + .3383f * x - .1231f * y, -.1430f + .0593f * x - .2067f * y, -.2360f - .2624f * x - .3019f * y);
        static readonly Vector2[] Outline = { new Vector2(-.44f, -.52f), new Vector2(.13f, -.572f), new Vector2(.54f, -.33f), new Vector2(.455f, .25f), new Vector2(.17f, .572f), new Vector2(-.39f, .455f), new Vector2(-.545f, -.06f) };
        static bool OnFront(Vector2 p)
        {
            for (int i = 0; i < Outline.Length; i++) { var a = Outline[i]; var b = Outline[(i + 1) % Outline.Length]; if ((b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x) < 0) return false; }
            return true;
        }
        /// Cracks run from the wedge across the block, two more with every step.
        void Cracked()
        {
            var random = new System.Random((int)(pairFrom & 0x7fffffff) * 31 + pairFace); float R() => (float)random.NextDouble(); runs.Clear();
            for (int n = 0; n < Steps * 2; n++)
            {
                var way = new List<Vector2>(); float a = (R() - .5f) * 2.2f, step = .085f + .05f * R(); var p = n < 4 || runs.Count == 0 ? new Vector2(-.525f, -.04f + (R() - .5f) * .08f) : runs[random.Next(Mathf.Min(runs.Count, 8))] is var r ? r[random.Next(1, r.Length)] : default; way.Add(p);
                for (int i = 0; i < 5 + n / 2; i++) { a = a * .72f + (R() - .5f) * 1.7f; p += new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * step; if (!OnFront(p)) break; way.Add(p); }
                if (way.Count < 2) way.Add(way[0] + (new Vector2(0, -.02f) - way[0]).normalized * .06f);
                // In short steps, so that it lies on the stone where two of its facets meet.
                var fine = new List<Vector2>(); for (int i = 1; i < way.Count; i++) { int k = Mathf.CeilToInt((way[i] - way[i - 1]).magnitude / .018f); for (int j = i == 1 ? 0 : 1; j <= k; j++) fine.Add(Vector2.Lerp(way[i - 1], way[i], j / (float)k)); }
                runs.Add(fine.ToArray());
            }
        }
        void Splits()
        {
            splitTo = pairStep; Begin(); int most = Mathf.Min(runs.Count, pairStep * 2); float glow = pairStep / (float)Steps;
            void Run(Vector2[] way, float wide, Color c, float over)
            {
                int first = points.Count;
                for (int i = 0; i < way.Length; i++)
                {
                    var go = (way[Mathf.Min(way.Length - 1, i + 1)] - way[Mathf.Max(0, i - 1)]).normalized; var side = new Vector2(-go.y, go.x) * wide * (1 - .7f * i / (way.Length - 1f));
                    var one = way[i] + side; var two = way[i] - side; points.Add(new Vector3(one.x, one.y, Front(one.x, one.y) - over)); points.Add(new Vector3(two.x, two.y, Front(two.x, two.y) - over)); across.Add(new Vector2(0, .5f)); across.Add(new Vector2(1, .5f)); tints.Add(c); tints.Add(c);
                    if (i > 0) { int k = first + 2 * i; corners.Add(k - 2); corners.Add(k); corners.Add(k - 1); corners.Add(k - 1); corners.Add(k); corners.Add(k + 1); }
                }
            }
            for (int n = 0; n < most; n++) { Run(runs[n], .020f, new Color(0, 0, 0, .95f), .005f); Run(runs[n], .009f, new Color(1.9f, 1.25f, .45f, .25f + .75f * glow), .008f); }
            split.Clear(); split.SetVertices(points); split.SetColors(tints); split.SetUVs(0, across); split.SetTriangles(corners, 0, false); split.bounds = new Bounds(Vector3.zero, Vector3.one * 2); splitDrawn.SetActive(most > 0);
        }
        /// A breath of silence while it leans, then it is down.
        void Breaks()
        {
            var at = FaceAt(Mathf.Max(0, pairFace)); float wait = Mathf.Max(0, brokeAt - Time.time);
            Soon(wait + .04f, () => Play("creak", at, .8f, .6f));
            Soon(wait + .36f, () => { if (!Play("blockfall", at, 1, 1, true)) { Play("collapse", at, .85f, 1.08f); Play("break", at, .9f, .6f); } }); Soon(wait + .45f, () => { Dust(at + Vector3.back * .3f, Vector3.back * 1.6f, 34, .75f, .62f, Powder, .5f, 3); Spark(at + Vector3.back * .3f, Vector3.back + Vector3.up * .4f, 70, 5, Gold, .02f); });
            Soon(wait + .80f, () => { var floor = new Vector3(at.x, .1f, at.z - .8f); KickNear(floor, 5, 13); Sway(floor, .4f); Shaken(at, 1); Shaken(floor, 1); Dust(floor, Vector3.back * 1.7f, 26, .8f, .55f, Powder, .6f, 3); for (int i = 0; i < 20; i++) Crumb(new Vector3(at.x + UnityEngine.Random.Range(-.6f, .6f), .6f, at.z - .5f), UnityEngine.Random.Range(.03f, .09f), new Vector3(UnityEngine.Random.Range(-1f, 1f), 1.2f, -1.4f)); });
        }
        void Tumbles(Vector3 face, float age, float dt)
        {
            for (int i = 0; i < 5; i++)
            {
                float a = age - .45f - .035f * i; bool shown = age >= .45f && age < 4.4f; Set(shards[i], shown); if (!shown) continue;
                float half = shardLow, out_ = -1.0f - .22f * (i * 7 % 5) * .5f, x = (shardAt[i].x > 0 ? .5f : -.5f) * (.6f + .15f * i), fall = Mathf.Max(0, a);
                var p = face + shardAt[i] + new Vector3(0, 0, -BlockOut) + new Vector3(x * Mathf.Min(fall, .62f), .5f * fall - 5.4f * fall * fall, out_ * Mathf.Min(fall, .62f)); var spin = new Vector3(-190 - 40 * i, 30 * (i - 2), 60 * (2 - i)) * Mathf.Min(fall, .55f);
                if (p.y < half) { p.y = half; if (!landed[i]) { landed[i] = true; if (!takes.ContainsKey("blockfall")) Play("thud", p, .7f, .8f + .06f * i); Dust(p, Vector3.up * .4f, 5, .4f, .4f, Powder, .2f, 2); } }
                float gone = Mathf.SmoothStep(0, 1, (age - 3.4f - .12f * i) / .7f); if (gone > 0 && gone < 1 && UnityEngine.Random.value < dt * 22) { Dust(p, Vector3.up * .3f, 1, .3f, .35f, Powder, .2f, 1.6f); Chip(p, Vector3.up, 1, .03f, .8f); }
                shards[i].localPosition = p + Vector3.down * half * gone; shards[i].localRotation = Quaternion.Euler(spin); shards[i].localScale = Vector3.one * (1 - .96f * gone);
            }
        }
        void Closed()
        {
            foreach (var t in new[] { block, joint, niche, wedge, wedgeStar.Drawn.transform }) Set(t, false); foreach (var s in shards) Set(s, false);
            for (int k = 0; k < 5; k++) seams[pairFace, k].gameObject.SetActive(true);
            if (pairDown > 0) { var at = FaceAt(pairFace); Dust(at + Vector3.back * .2f, Vector3.back * .5f, 16, .5f, .5f, Powder, .5f, 2.2f); Play("rumble", at, .4f, 1.4f); }
            cuts[pairFace].Clear(); told[pairFace] = null; drawn[pairFace] = Time.time; dug[pairFace] = 0; pairLight.intensity = 0; pairFace = -1; pairStep = 0; pairDown = 0; pairKind = -1; pairHolder = 0; blockOut = 0; pairSet = holding = leans = false;
        }

        // ---- the five
        readonly Transform[] bigs = new Transform[Bigs]; readonly Transform[] moves = new Transform[Bigs]; readonly float[] toyAt = { -99, -99, -99, -99, -99 }; readonly bool[] arrived = new bool[Bigs]; AudioSource boxTune; TextMeshPro bigPlate; int bigNamed = -1; float bigNamedAt = -99, starOn; int noteDue;
        static readonly string[] BigNames = { "Big.Box", "Big.Star", "Big.Horn", "Big.Horse", "Big.Bell" };
        static string BigCalled(int k) => k switch { 0 => L.T("музыкальная шкатулка"), 1 => L.T("звёздный фонарь"), 2 => L.T("граммофонная труба"), 3 => L.T("лошадка-качалка"), _ => L.T("корабельная рында") };
        static string BigUse(int k) => k switch { 0 => L.T("   Завести шкатулку"), 1 => L.T("   Зажечь или погасить звезду"), 2 => L.T("   Дунуть в трубу"), 3 => L.T("   Качнуть лошадку"), _ => L.T("   Ударить в рынду") };
        void BuildBigs()
        {
            var wood = Plain(new Color(.46f, .28f, .17f)); var brass = Plain(new Color(.86f, .62f, .26f), .5f); var red = Plain(new Color(.62f, .16f, .13f), .4f); var glass = Plain(new Color(1, .78f, .36f), .9f);
            Transform Grey(int k, params (PrimitiveType type, Vector3 at, Vector3 size, Material paint, bool moves)[] bits)
            {
                var t = Hollow(BigNames[k]); var m = new GameObject("moves").transform; m.SetParent(t, false); moves[k] = m;
                foreach (var b in bits) QuestReplaceKit.Block(b.moves ? m : t, b.type, b.at, b.size, Quaternion.identity, b.paint);
                return t;
            }
            for (int k = 0; k < Bigs; k++)
            {
                int n = k; string whole = k == 4 ? "Big.Bell.frame" : BigNames[k]; dressed5[k] = parts.ContainsKey(whole);
                if (dressed5[k])
                {
                    // Every moving part stands in the file where it belongs in its whole.
                    bigs[k] = Hollow("Big " + k); Kid(whole, k);
                    foreach (string more in Kids) if (more != whole && more.StartsWith(BigNames[k], StringComparison.Ordinal) && parts.ContainsKey(more)) kids[more] = Kid(more, k);
                    bigs[k].gameObject.SetActive(false); continue;
                }
                bigs[k] = Part(BigNames[k], () => n switch
                {
                    0 => Grey(0, (PrimitiveType.Cube, new Vector3(0, .11f, 0), new Vector3(.46f, .22f, .34f), wood, false), (PrimitiveType.Capsule, new Vector3(-.05f, .33f, 0), new Vector3(.06f, .09f, .06f), red, true), (PrimitiveType.Capsule, new Vector3(.05f, .33f, 0), new Vector3(.06f, .09f, .06f), brass, true)),
                    1 => Grey(1, (PrimitiveType.Cube, new Vector3(0, .5f, 0), new Vector3(.012f, 1.0f, .012f), brass, false), (PrimitiveType.Sphere, new Vector3(0, -.28f, 0), new Vector3(.42f, .42f, .42f), glass, true)),
                    2 => Grey(2, (PrimitiveType.Cube, new Vector3(0, .12f, 0), new Vector3(.42f, .24f, .42f), wood, false), (PrimitiveType.Sphere, new Vector3(0, .52f, -.12f), new Vector3(.46f, .46f, .22f), brass, true)),
                    3 => Grey(3, (PrimitiveType.Cube, new Vector3(0, .50f, 0), new Vector3(.24f, .28f, .66f), red, true), (PrimitiveType.Cube, new Vector3(0, .78f, -.32f), new Vector3(.16f, .30f, .22f), red, true), (PrimitiveType.Cube, new Vector3(0, .05f, 0), new Vector3(.32f, .05f, .90f), wood, true)),
                    _ => Grey(4, (PrimitiveType.Cube, new Vector3(0, .04f, 0), new Vector3(.30f, .04f, .06f), wood, false), (PrimitiveType.Cylinder, new Vector3(0, -.14f, 0), new Vector3(.28f, .14f, .28f), brass, true))
                });
                bigs[k].gameObject.SetActive(false);
            }
            if (parts.TryGetValue("Big.Plate", out var spare)) spare.gameObject.SetActive(false);
            // A lamp on a nail between box and horn: the side place is nearly black by itself.
            cornerLamp = Hollow("Lamp over the box and the horn"); QuestReplaceKit.Block(cornerLamp, PrimitiveType.Cube, CornerNail + new Vector3(0, .02f, .05f), new Vector3(.02f, .02f, .24f), Quaternion.Euler(-8, 0, 0), Plain(new Color(.30f, .29f, .30f)));
            var hangs = Thing("Lamp", cornerLamp); hangs.localPosition = CornerNail + new Vector3(0, 0, .14f); hangs.localRotation = Quaternion.Euler(0, 20, 0); cornerLamp.gameObject.SetActive(false);
            corner = Shine("Light over the box and the horn", room, CornerNail + new Vector3(0, -.26f, .42f), new Color(1, .70f, .38f), 0, 4.6f);
            starry = Shine("Star lantern", room, Place(1) + new Vector3(0, -.3f, 0), new Color(1, .82f, .50f), 0, 6.5f);
            var sample = LoadingUI.instance ? LoadingUI.instance.levelNameText : null;
            bigPlate = QuestReplaceKit.Text(place, "Name of a big find", Middle, Quaternion.identity, new Vector2(1.9f, .34f), .9f, new Color(1, .90f, .70f), sample ? DjHud.Alphabet(sample.font) : null, owned); bigPlate.transform.SetParent(room, true); bigPlate.gameObject.SetActive(false);
        }
        static readonly string[] Kids = { "Big.Box.crank", "Big.Box.drum", "Big.Box.lid", "Big.Box.pair", "Big.Star.chain", "Big.Star.glass", "Big.Horn.crank", "Big.Horn.plate", "Big.Bell", "Big.Bell.clapper" };
        readonly bool[] dressed5 = new bool[Bigs]; readonly Dictionary<string, Transform> kids = new Dictionary<string, Transform>(); MaterialPropertyBlock glassy;
        Transform Kid(string name, int of) { var t = parts[name]; var at = t.localPosition; t.SetParent(bigs[of], false); t.localPosition = at; return t; }
        /// What of them moves, `age` seconds after it was last used.
        void BigMoves(int k, float age, float t, float dt)
        {
            switch (k)
            {
                case 0:
                    float wound = Mathf.Clamp01(age / 1.9f), runs = age > 1.8f && age < 23.4f ? Mathf.Clamp01((23.4f - age) / 1.8f) : 0, open = Mathf.SmoothStep(0, 1, (age - .3f) / .9f) * (1 - Mathf.SmoothStep(0, 1, (age - 23.0f) / .9f));
                    kids["Big.Box.lid"].localRotation = Quaternion.Euler(105 * open, 0, 0); kids["Big.Box.crank"].localRotation = Quaternion.Euler(age < 1.9f ? 2880 * wound : -14 * age, 0, 0);
                    kids["Big.Box.drum"].localRotation *= Quaternion.Euler(-38 * runs * dt, 0, 0); kids["Big.Box.pair"].localRotation *= Quaternion.Euler(0, 84 * runs * dt, 0); break;
                case 1:
                    bigs[1].localRotation = Quaternion.Euler(1.8f * Mathf.Sin(t * .9f), 0, 1.4f * Mathf.Sin(t * .7f));
                    glassy ??= new MaterialPropertyBlock(); glassy.SetColor(Emits, Color.white * Mathf.Lerp(.22f, 1.35f + .06f * Mathf.Sin(t * 1.9f), starOn)); kids["Big.Star.glass"].GetComponent<MeshRenderer>().SetPropertyBlock(glassy); break;
                case 2:
                    if (age < 2.2f) { float turn = 230 * dt * Mathf.Clamp01((2.2f - age) / .7f); kids["Big.Horn.plate"].localRotation *= Quaternion.Euler(0, turn, 0); kids["Big.Horn.crank"].localRotation *= Quaternion.Euler(turn, 0, 0); } break;
                case 3:
                    // On its runners it rolls: they are arcs about a place 1.10 above the floor.
                    float a = 11 * Mathf.Deg2Rad * Mathf.Cos((age - .02f) / 1.2f * Mathf.PI * 2) * Mathf.Clamp01(age / .15f) * Mathf.Clamp01(1 - age / 4.9f); var lean = Quaternion.Euler(a * Mathf.Rad2Deg, 0, 0);
                    bigs[3].localRotation = lean; bigs[3].localPosition = Place(3) + new Vector3(0, 1.10f, 1.10f * a) - lean * new Vector3(0, 1.10f, 0); break;
                case 4:
                    float ring = Mathf.Exp(-age * .9f), sway = Mathf.Sin(age / .34f * Mathf.PI) * ring; kids["Big.Bell"].localRotation = Quaternion.Euler(20 * sway, 0, 0); kids["Big.Bell.clapper"].localRotation = Quaternion.Euler(20 * sway + 13 * Mathf.Sin((age - .08f) / .34f * Mathf.PI) * ring, 0, 0); break;
            }
        }
        /// The two on crate and barrel stand in the side place, where one comes in from the coal: they look that way.
        static float Faces(int k) => k switch { 0 => 146, 2 => 142, _ => 0 };
        static readonly Vector3 CornerNail = new Vector3(6.87f, 2.06f, 3.40f);
        bool HasBig(int k) => (jail["big"] as JObject)?[k.ToString()] != null;
        /// Out of the hollow: it stands in its light, then it goes to where it belongs, and says its first word there.
        void Brings(Vector3 face, float age, float t)
        {
            int k = pairKind; var b = bigs[k]; Set(b, age > .55f); if (age <= .55f) return;
            var home = Place(k); var stands = new Vector3(face.x, .815f + (k == 1 ? .64f : k == 4 ? .52f : 0), face.z + .55f); float go = Mathf.SmoothStep(0, 1, (age - 3.7f) / 2.6f);
            var over = new Vector3((face.x + home.x) / 2, 2.2f, Mathf.Min(4.2f, home.z)); var at = (1 - go) * (1 - go) * stands + 2 * go * (1 - go) * over + go * go * home; bool still = go >= 1;
            b.localPosition = at + (go > 0 && !still ? Vector3.up * .03f * Mathf.Sin(t * 5) : Vector3.zero); b.localRotation = Quaternion.Euler(0, still ? Faces(k) : ((k == 3 ? 90 : 0) + 16 * Mathf.Sin(t * .9f)) * (1 - go) + (360 + Faces(k)) * go, 0);
            if (age < .8f && !arrived[k] && noteDue != 100 + k) { noteDue = 100 + k; if (!Play("bigfound", at, .9f)) { foreach (var (after, step) in new[] { (.1f, 1), (.28f, 3), (.46f, 5), (.70f, 8) }) Soon(after, () => Play("step" + step, at, .6f, 1, true)); } }
            if (UnityEngine.Random.value < Time.deltaTime * (go > 0 && !still ? 40 : 14)) Spark(at + Vector3.up * .3f + Scatter(.35f), Vector3.up, 1, .4f, Gold, .014f);
            if (!still || arrived[k]) return;
            arrived[k] = true; Play("stop", home, .7f, 1.1f); Dust(home, Vector3.up * .3f, 8, .3f, .35f, Powder, .25f); bigNamed = k; bigNamedAt = t; Soon(.35f, () => Toy(k, false));
        }
        void Belongings(float t, float dt)
        {
            if (!pairUp) return; bool onway = pairDown > 0 && pairKind >= 0;
            for (int k = 0; k < Bigs; k++)
            {
                bool there = HasBig(k); if (onway && k == pairKind && !arrived[k]) continue; Set(bigs[k], there); if (!there) { arrived[k] = false; continue; }
                arrived[k] = true; bigs[k].localPosition = Place(k); bigs[k].localRotation = Quaternion.Euler(0, Faces(k), 0); float age = t - toyAt[k];
                if (dressed5[k]) { BigMoves(k, age, t, dt); continue; }
                if (!moves[k]) continue;
                switch (k)
                {
                    case 0: if (age > 1.8f && age < 23) moves[0].localRotation *= Quaternion.Euler(0, 95 * dt * Mathf.Clamp01((23 - age) / 1.8f), 0); break;
                    case 1: moves[1].localRotation = Quaternion.Euler(2.2f * Mathf.Sin(t * .9f), 0, 1.6f * Mathf.Sin(t * .7f)); break;
                    case 2: moves[2].localScale = Vector3.one * (age < 1.4f ? 1 + .06f * Mathf.Abs(Mathf.Sin(age * 14)) : 1); break;
                    case 3: moves[3].localRotation = Quaternion.Euler(13 * Mathf.Cos((age - .02f) / 1.2f * Mathf.PI * 2) * Mathf.Clamp01(age / .12f) * Mathf.Clamp01(1 - age / 4.9f), 0, 0); break;
                    case 4: moves[4].localRotation = Quaternion.Euler(24 * Mathf.Sin(age * 5.2f) * Mathf.Exp(-age * .9f), 0, 0); break;
                }
            }
            bool lit = HasBig(1) && (bool?)jail["star"] == true && dark < .5f; starOn = Mathf.MoveTowards(starOn, lit ? 1 : 0, dt * 2.5f); starry.intensity = starOn * (2.3f + .14f * Mathf.Sin(t * 1.9f));
            bool hung = HasBig(0) && arrived[0] || HasBig(2) && arrived[2]; Set(cornerLamp, hung); corner.intensity = Mathf.MoveTowards(corner.intensity, hung && dark < .5f ? 3.7f + .12f * Mathf.Sin(t * 2.7f) + .07f * Mathf.Sin(t * 7.1f) : 0, dt * 3);
            // Whose it is: when it has come, and when one looks at it.
            int at = t - bigNamedAt < 5 ? bigNamed : bigLooked; bool shown = at >= 0 && HasBig(at); if (bigPlate.gameObject.activeSelf != shown) bigPlate.gameObject.SetActive(shown); bigLooked = -1; if (!shown) return;
            bool low = Faces(at) != 0; string words = (low ? "<size=78%>" : "") + BigCalled(at) + (low ? "\n<size=56%>" : "\n<size=70%>") + L.F("нашли: {0}", Together(((JArray)jail["big"][at.ToString()]).Select(n => (string)n).ToArray())); if (bigPlate.text != words) bigPlate.text = words;
            var eye = Camera.main; if (!eye) return; // (Those on crate and barrel have theirs before the wood they stand on: over them hangs the clock.)
            bigPlate.transform.localPosition = Place(at) + (low ? Quaternion.Euler(0, Faces(at), 0) * new Vector3(0, -.13f, -.47f) : new Vector3(0, at == 1 ? -.86f : at == 4 ? .42f : 1.10f, at == 4 ? -.34f : 0));
            // From near by it would slip under the clock or behind the key's hint: it stays in the band between the two.
            var seen = eye.WorldToViewportPoint(bigPlate.transform.position); if (seen.z > .2f) { seen.y = Mathf.Clamp(seen.y, .25f, .73f); bigPlate.transform.position = eye.ViewportToWorldPoint(seen); }
            var to = bigPlate.transform.position - eye.transform.position; to.y = 0; if (to.sqrMagnitude > .01f) bigPlate.transform.rotation = Quaternion.LookRotation(to);
        }
        int bigLooked = -1;
        static string Together(string[] who) => who.Length == 0 ? L.T("кто-то давно") : who.Length == 1 ? who[0] : string.Join(", ", who.Take(who.Length - 1)) + L.T(" и ") + who[who.Length - 1];
        bool AtToy(Vector3 from, Vector3 way, bool pressed, KeyCode key, out string hint)
        {
            hint = ""; if (!pairUp || NativeProps.InHand >= 0) return false; float best = 1; int which = -1;
            for (int k = 0; k < Bigs; k++) if (HasBig(k) && arrived[k] && On(from, way, Place(k) + new Vector3(0, k == 1 ? -.3f : k == 4 ? -.12f : k == 3 ? .5f : .3f, 0), 2.3f, k == 3 ? .5f : .34f, k == 3 ? .5f : .4f, ref best)) which = k;
            if (which < 0) return false;
            hint = key + BigUse(which); bigLooked = which; if (pressed && Time.time >= nextAsk) { nextAsk = Time.time + .5f; Send(new JObject { { "op", "toy" }, { "which", which } }); }
            return true;
        }
        /// `itself`: nobody has touched it. The horn does not blow by itself over a work tune that is awake; used by hand, or the bell
        /// for somebody who goes free, the tune steps back for as long as it sounds.
        void Toy(int k, bool itself)
        {
            if (k < 0 || k >= Bigs || k == 2 && itself && TuneAwake) return; if (k == 2) StepAside(1.7f); else if (k == 4) StepAside(2.4f); float t = Time.time; var at = Place(k); if (k != 1) toyAt[k] = t;
            switch (k)
            {
                case 0:
                    Play("boxwind", at, .5f);
                    if (boxTune)
                    {
                        // Along with the work tune when that is awake: the same eight bars, so it comes in on one of them.
                        double now = AudioSettings.dspTime, start = now + 2, into = 0; if (playing >= 0) { double bar = Beat * 4; start = downbeat + Math.Ceiling((now + 1.9 - downbeat) / bar) * bar; into = (start - downbeat) % Whole; }
                        boxTune.Stop(); boxTune.loop = true; boxTune.timeSamples = (int)(into * boxTune.clip.frequency) % boxTune.clip.samples; boxTune.PlayScheduled(start); boxTune.SetScheduledEndTime(start + Whole); Soon((float)(start + Whole - now) - .05f, () => Play("boxend", at, .5f, 1, true));
                    }
                    else for (int i = 0; i < 32; i++) { int n = new[] { 0, 2, 4, 7, 4, 2, 5, 4, 1, 3, 5, 6, 5, 3, 2, 1 }[i % 16]; Soon(.7f + i * Beat, () => Play("step" + (n + 1), at, .22f, 2, true)); }
                    break;
                case 1: if (!Play("starswitch", at, .5f)) Play("keys", at, .3f, 1.8f); break;
                case 2: if (!Play("horn", at, .8f)) foreach (var (after, pitch) in new[] { (0f, .56f), (.22f, .56f), (.40f, .70f), (.62f, .84f) }) Soon(after, () => Play("pipe", at, .6f, pitch, true)); break;
                case 3: if (takes.ContainsKey("horse")) for (int i = 0; i < 4; i++) { int n = i; Soon(1.2f * i, () => Play("horse", at + Vector3.up * .1f, .9f - .18f * n, 1, true)); } else for (int i = 0; i < 4; i++) { int n = i; Soon(.6f * i, () => Play("creak", at + Vector3.up * .1f, .28f - .05f * n, 1.7f + .1f * (n % 2))); } break;
                case 4: if (!Play("shipbell", at, .9f)) foreach (float after in new[] { 0f, .42f }) Soon(after, () => Play("bell", at, .8f, 1.18f, true)); break;
            }
        }
    }
}
