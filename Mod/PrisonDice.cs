using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    // Dice with the Mouse King on the box under his grate. The world says what is thrown (Server/src/prison_dice.rs); how the
    // dice get there is worked out here: two cubes let go over the box, bouncing off its boards, its rim and one another. Which
    // face of a cube is called what is settled only when it lies, so the roll is a real one and the number is the world's.
    internal sealed partial class Prison
    {
        const float DiceLaid = .35f, DiceThrow = 3.3f, DiceHis = 1.65f, DiceShake = .55f, DieSize = .085f;
        const int KnockFlourish = 1, KnockDice = 2, Secrets = 21;
        readonly Transform[] dies = new Transform[4];
        readonly Vector3[] liesAt = new Vector3[4]; readonly Quaternion[] liesHow = new Quaternion[4];
        Transform cup; JArray dice; Vector3 table;
        uint rolledN; int rolledK = -1; DiceRoll roll; Task<DiceRoll[]> worked; int rollSide; int struckHits; int secretFor;
        Transform prize; float prizeAt = -9; Vector3 prizeFrom;
        /// Since when the round is decided (below 0: it is not), and whether the prisoner has won it.
        float decided = -1; bool ourWin; int joys; Light onHim, onTable;

        void BuildDice()
        {
            table = L3("dice");
            Mesh cube = null; if (!props.ContainsKey("Die")) { cube = DieMesh(); owned.Add(cube); }
            for (int i = 0; i < 4; i++)
            {
                string name = i < 2 ? "Die" : "DieKing"; Transform die;
                if (props.ContainsKey(name)) die = Thing(name, lifeRoom);
                else { die = new GameObject(name).transform; die.SetParent(lifeRoom, false); Show(die.gameObject, cube, DiePaint(i >= 2), true); }
                die.localScale = Vector3.one * DieSize; dies[i] = die;
                liesAt[i] = new Vector3(i < 2 ? -.20f : .20f, DieSize / 2, -.32f + .12f * (i % 2)); liesHow[i] = Quaternion.Euler(0, 11 + i * 47, 0) * Quaternion.Euler(0, 0, 90 * i);
            }
            onHim = Shine("Dice light on him", lifeRoom, V(plan["mouse"]) + new Vector3(-.62f, .52f, -.22f), new Color(1, .74f, .44f), 0, 2.4f);
            onTable = Shine("Dice light", lifeRoom, table + new Vector3(.04f, .55f, -.12f), new Color(1, .80f, .52f), 0, 1.7f);
            if (props.ContainsKey("DiceCup")) cup = Thing("DiceCup", lifeRoom);
            else { cup = new GameObject("DiceCup").transform; cup.SetParent(lifeRoom, false); QuestReplaceKit.Block(cup, PrimitiveType.Cylinder, Vector3.up * .075f, new Vector3(.13f, .075f, .13f), Quaternion.identity, Plain(new Color(.55f, .54f, .52f))); }
        }
        static readonly Vector3 CupRests = new Vector3(-.235f, 0, .36f), HisCup = new Vector3(.30f, .34f, -.16f), OurCup = new Vector3(-.33f, .38f, -.18f);

        bool AtDice()
        {
            if (!lifeUp || !Camera.main) return false; var eye = Camera.main.transform; float best = 1;
            return On(eye.position - Middle, eye.forward, table + Vector3.up * .06f, 2.0f, .46f, .36f, ref best);
        }
        /// There is a lump in the cart to play for.
        bool CartStake => jail?["cart"] is JArray c && c.Count > 6 && (int)c[0] != 2 && ((JArray)c[6]).Count > 0;

        void Dicing(float t, float dt)
        {
            dice = jail["dice"] as JArray; decided = -1;
            if (dice != null)
            {
                uint n = (uint)dice[0]; int by = (int)dice[1]; float age = (float)((Now - (ulong)dice[2]) / NativeCabaretClient.TickHz) - DiceLaid; var rolls = (JArray)dice[5];
                int k = Mathf.Clamp(Mathf.FloorToInt(age / DiceThrow), 0, rolls.Count - 1); float into = age - k * DiceThrow; int side = into >= DiceHis ? 1 : 0; into -= side * DiceHis;
                var last = rolls[rolls.Count - 1]; decided = age - DiceThrow * rolls.Count; ourWin = (int)last[0] + (int)last[1] > (int)last[2] + (int)last[3];
                if (n != rolledN) { rolledN = n; rolledK = -1; joys = 0; worked = Thrown((int)n, rolls); }
                if (age >= 0 && into < DiceThrow && worked != null && worked.IsCompleted && !worked.IsFaulted)
                {
                    int turn = k * 2 + side;
                    if (turn != rolledK)
                    {
                        rolledK = turn; rollSide = side; struckHits = 0; roll = worked.Result[turn];
                        if (into < .3f) Rattle(side == 1 ? table + HisCup : table + OurCup);
                    }
                    Rolling(into, by, t);
                }
            }
            else if (roll != null && rolledK >= 0) { Settle(); rolledK = -1; }
            for (int i = 0; i < 4; i++) { Hop(i, out var up, out var spin); dies[i].SetPositionAndRotation(Middle + table + liesAt[i] + Vector3.up * up, spin * liesHow[i]); }
            Cup(t); Prize(t); Lit(dt); Lean();
        }
        /// Every throw of the round, worked out beside the game before the first of them leaves the cup.
        Task<DiceRoll[]> Thrown(int n, JArray rolls)
        {
            var told = new int[rolls.Count, 4]; for (int k = 0; k < rolls.Count; k++) for (int i = 0; i < 4; i++) told[k, i] = (int)rolls[k][i];
            var lie = (Vector3[])liesAt.Clone();
            return Task.Run(() =>
            {
                var all = new DiceRoll[told.GetLength(0) * 2];
                for (int turn = 0; turn < all.Length; turn++)
                {
                    int k = turn / 2, side = turn % 2; var r = all[turn] = DiceRoll.Make(n * 64 + turn, side == 1, told[k, side * 2], told[k, side * 2 + 1], lie[2 - side * 2], lie[3 - side * 2]);
                    for (int i = 0; i < 2; i++) lie[side * 2 + i] = r.At[i][DiceRoll.Frames - 1];
                }
                return all;
            });
        }
        /// The dice in the cup, for as long as it is shaken.
        AudioSource shaker;
        void Rattle(Vector3 at)
        {
            if (Have("prison-dice-shake"))
            {
                if (!shaker) { shaker = Voice("Dice in the cup", place, 12, .55f); shaker.loop = true; shaker.clip = Recording("prison-dice-shake"); }
                shaker.transform.localPosition = at; shaker.pitch = UnityEngine.Random.Range(.95f, 1.08f); shaker.Play(); Soon(DiceShake - .04f, () => shaker.Stop()); return;
            }
            for (int i = 0; i < 6; i++) Soon(i * .085f, () => Play("clack", at, .22f, 1.9f));
        }
        // ---- who has won is seen and heard, not read: the winner's two dice jump for joy, twice, in a golden light
        const float Joy = .34f;
        void Hop(int die, out float up, out Quaternion spin)
        {
            up = 0; spin = Quaternion.identity; float a = decided - .10f - .05f * (die % 2);
            if (decided < 0 || (die < 2) != ourWin || a < 0 || a >= Joy * 2) return;
            float k = a % Joy / Joy; bool second = a >= Joy; up = (second ? .055f : .125f) * 4 * k * (1 - k); spin = Quaternion.Euler(0, (second ? 90 : 270) * Mathf.SmoothStep(0, 1, k) + (second ? 270 : 0), 0);
        }
        void Lit(float dt)
        {
            float him = 0, on = 0; var tint = new Color(1, .80f, .52f);
            if (dice != null)
            {
                him = 1.25f; on = .55f;
                if (decided >= 0 && ourWin) { on = decided < 1.1f ? 1.7f : .8f; tint = new Color(1, .80f, .34f); him = decided < 1.1f ? .55f : 1.25f; }
                // Lost: over the table it grows dark for a moment, he stands in the light.
                else if (decided >= 0) { on = decided < 1.3f ? .06f : .4f; him = 1.9f; }
                if (decided >= .10f && decided < .10f + Joy * 2 + .1f)
                {
                    int due = decided >= .10f + Joy * 2 ? 3 : decided >= .10f + Joy ? 2 : 1;
                    while (joys < due) { var at = table + (liesAt[ourWin ? 0 : 2] + liesAt[ourWin ? 1 : 3]) / 2; if (joys > 0) Play("dice", at, joys == 1 ? .45f : .3f, 1.1f); else Spark(at, Vector3.up, ourWin ? 26 : 12, 2.2f, Gold, .012f); joys++; }
                }
            }
            float quick = 1 - Mathf.Exp(-dt * 7); onHim.intensity = Mathf.Lerp(onHim.intensity, him, quick); onTable.intensity = Mathf.Lerp(onTable.intensity, on, quick); onTable.color = Color.Lerp(onTable.color, tint, quick);
        }
        /// Whoever plays leans in: the game's own zoom, so that the dice and his face are both in the picture (right at the box that
        /// is a little back), and as little as the player's own setting for the camera's moves says.
        static readonly HarmonyLib.AccessTools.FieldRef<GameplayManager, float> Moves = HarmonyLib.AccessTools.FieldRefAccess<GameplayManager, float>("cameraAnimation");
        /// I am the one who throws, and I am looking there; or I stand before the slate.
        internal static bool AtTable => instance && (instance.Chalky || instance.dice != null && Time.unscaledTime - instance.leanAt < .35f);
        float leanAt = -9;
        void Lean()
        {
            if (dice == null || (int)dice[1] != CabaretNetwork.Actor || !Camera.main || !CameraZoom.Instance || SemiFunc.IsSpectating()) return;
            var eye = Camera.main.transform; var from = eye.position - Middle; var low = table + new Vector3(-.26f, 0, -.16f) - from; var high = V(plan["mouse"]) + Vector3.up * .62f - from;
            float between = Vector3.Angle(low, high); if (low.magnitude > 2.6f || Vector3.Angle(eye.forward, low.normalized + high.normalized) > 30) return;
            leanAt = Time.unscaledTime;
            float usual = CameraZoom.Instance.playerZoomDefault, near = Mathf.Clamp(between + 14, 40, usual + 9); float want = Mathf.Lerp(usual, near, GameplayManager.instance ? Moves(GameplayManager.instance) : 1);
            if (Mathf.Abs(want - usual) > 1) CameraZoom.Instance.OverrideZoomSet(want, .12f, 1.7f, 1.3f, gameObject, 120);
        }
        void Settle() { for (int i = 0; i < 2; i++) { liesAt[rollSide * 2 + i] = roll.At[i][DiceRoll.Frames - 1]; liesHow[rollSide * 2 + i] = roll.How[i][DiceRoll.Frames - 1]; } }
        void Rolling(float into, int by, float t)
        {
            float fly = into - DiceShake; bool shown = fly >= 0;
            for (int i = 0; i < 2; i++)
            {
                int d = rollSide * 2 + i; if (dies[d].gameObject.activeSelf != shown) dies[d].gameObject.SetActive(shown);
                if (!shown) continue;
                float f = Mathf.Clamp(fly * DiceRoll.Rate, 0, DiceRoll.Frames - 1); int a = (int)f, b = Mathf.Min(a + 1, DiceRoll.Frames - 1);
                liesAt[d] = Vector3.Lerp(roll.At[i][a], roll.At[i][b], f - a); liesHow[d] = Quaternion.Slerp(roll.How[i][a], roll.How[i][b], f - a);
            }
            while (shown && struckHits < roll.Hits.Count && roll.Hits[struckHits].at <= fly)
            {
                var (at, where, hard) = roll.Hits[struckHits++]; if (fly - at > .12f) continue;
                float loud = Mathf.Clamp(.10f + hard * .26f, .10f, .85f);
                if (!Play(hard > .55f ? "dice" : "dicesoft", table + where, loud, 1)) Play("clack", table + where, loud * .8f, 1.55f + .25f * UnityEngine.Random.value);
            }
        }
        /// The tin cup: on the box, or in the hand of whoever throws.
        bool cupHeld; Vector3 cupAt = CupRests; Quaternion cupHow = Quaternion.identity;
        void Cup(float t)
        {
            var at = CupRests; var how = Quaternion.identity; bool held = false;
            if (dice != null && rolledK >= 0 && rollSide == 0)
            {
                float into = (float)((Now - (ulong)dice[2]) / NativeCabaretClient.TickHz) - DiceLaid - (rolledK / 2) * DiceThrow;
                if (into < DiceShake + .34f)
                {
                    held = true; int by = (int)dice[1]; Vector3 hand = table + OurCup; var turn = Quaternion.identity;
                    if (by == CabaretNetwork.Actor) { var eye = Camera.main; if (eye) hand = eye.transform.TransformPoint(.20f, -.20f, .52f) - Middle; }
                    else { var guest = NativeCabaretClient.FindGuest(by); if (guest) { var view = guest.GetComponent<NativeGuestView>(); hand = (view ? view.FestiveGrip() : guest.TransformPoint(.27f, .45f, .27f)) - Middle; } }
                    float over = Mathf.SmoothStep(0, 1, (into - .30f) / .22f), tip = Mathf.SmoothStep(0, 1, (into - .42f) / .16f) * (1 - Mathf.SmoothStep(0, 1, (into - .72f) / .16f)), shake = 1 - over;
                    hand += new Vector3(Mathf.Sin(t * 47), Mathf.Cos(t * 53) * 1.4f, Mathf.Sin(t * 41)) * .014f * shake;
                    at = Vector3.Lerp(hand - table, OurCup + new Vector3(-.03f, -.02f, 0), over); how = Quaternion.Euler(0, 0, -118 * tip + 10 * Mathf.Sin(t * 44) * shake) * turn;
                }
            }
            float quick = 1 - Mathf.Exp(-Time.deltaTime * (held ? 26 : 9)); if (cupHeld && !held) Soon(.22f, () => Play("dicecup", table + CupRests, .45f)); cupHeld = held; cupAt = Vector3.Lerp(cupAt, at, quick); cupHow = Quaternion.Slerp(cupHow, how, quick);
            cup.SetPositionAndRotation(Middle + table + cupAt, cupHow);
        }
        /// A lump he has won flies to him and is gone under his coat.
        void Prize(float t)
        {
            if (!prize) return; const float Slide = .38f; float slid = Mathf.Clamp01((t - prizeAt) / Slide), k = Mathf.Max(0, (t - prizeAt - Slide) / .5f);
            // Over the cloth to his side first, then up through the grate.
            if (k <= 0) { prize.localPosition = prizeFrom + Vector3.right * .30f * slid * slid; prize.localScale = Vector3.one * .14f; prize.localRotation = Quaternion.Euler(0, 50 * slid, 0); return; }
            if (k >= 1) { Destroy(prize.gameObject); prize = null; Play("load", MouseAt, .35f, 1.5f); return; }
            var to = MouseAt + new Vector3(-.12f, .34f, 0); float e = Mathf.SmoothStep(0, 1, k);
            prize.localPosition = Vector3.Lerp(prizeFrom + Vector3.right * .30f, to, e) + Vector3.up * .22f * Mathf.Sin(k * Mathf.PI); prize.localScale = Vector3.one * Mathf.Lerp(.14f, .06f, e * e); prize.localRotation = Quaternion.Euler(140 * k, 220 * k, 0);
        }
        void Slides(Vector3 at) => Play("hatch", at, .55f, 1.35f);
        bool DiceHappened(string kind, Vector3 at, int actor, int n)
        {
            switch (kind)
            {
                case "stake": Play("load", at, .6f, 1.2f); Dust(at, Vector3.up * .2f, 3, .16f, .25f, Powder); return true;
                case "lost": if (prize) Destroy(prize.gameObject); prize = Thing("Lump0", lifeRoom); prizeFrom = at; prizeAt = Time.time + .10f; prize.localPosition = at; Slides(at); foreach (var (after, step) in new[] { (.05f, "step4"), (.27f, "step2"), (.52f, "step1") }) Soon(after, () => Play(step, table + Vector3.up * .2f, .42f, .5f, true)); return true;
                case "won": Slides(at); foreach (var (after, step) in new[] { (.02f, "step1"), (.13f, "step3"), (.24f, "step5"), (.42f, "step8") }) Soon(after, () => Play(step, table + Vector3.up * .2f, .55f, 1, true)); return true;
                case "spoon": Dust(at + Vector3.back * .3f, Vector3.back * .5f, 8, .3f, .4f, Powder); Play("crumbs", at, .8f); return true;
                case "secret": secretFor = actor; return true;
                case "flourish": return true;
            }
            return false;
        }

        // ---- him
        static readonly int[] FlourishNotes = { 0, 1, 2, 2, 1, 2, 0, 1, 0, 2 }; static readonly float[] FlourishAt = { 0, .16f, .32f, .56f, .72f, .88f, 1.12f, 1.28f, 1.44f, 1.68f };
        int flourished; ulong flourishFrom;
        /// What he does with his mug for the dice and for his own little tune, by the movement he knocks with. False: neither.
        bool MouseDice(string state, int arg, ulong from, double now, float hz, ref Vector3? toward, ref float into)
        {
            if (dice != null && state != "talk" && state != "hide" && state != "tease") toward = table + Vector3.up * .1f;
            if (state != "knock" || arg == 0) return false;
            float age = Mathf.Max(0, (float)((now - from) / hz));
            if (arg == KnockDice) { toward = table + Vector3.up * .1f; into = age < DiceShake - .06f ? .05f + .045f * Mathf.Sin(age * 40) : age < DiceShake + .16f ? 0 : .3f; return true; }
            if (from != flourishFrom) { flourishFrom = from; flourished = 0; }
            while (flourished < FlourishNotes.Length && age >= FlourishAt[flourished]) { if (age - FlourishAt[flourished] < .2f) Rings(FlourishNotes[flourished], .75f); flourished++; }
            int note = Mathf.Max(0, flourished - 1); toward = V(plan["pipes"][FlourishNotes[note]]); into = Mathf.Min(age - FlourishAt[note], .3f); return true;
        }
        static string Secret(int n) => (n - Secrets) switch
        {
            0 => L.T("Никому! Деревянный боится белок."),
            1 => L.T("Между нами: сыр кончился ещё в октябре. Царствую на запахе."),
            2 => L.T("Тс-с. Ночью он поёт. Фальшиво. Про лес."),
            3 => L.T("Я однажды выиграл в кости дворец. Вот этот. С решёткой."),
            4 => L.T("Кости мои, честные. Сам грыз."),
            _ => L.T("По секрету: по пятницам я добрый. Только никому, а то придут.")
        };

        // ---- plain dice, until the carved ones are there
        Material DiePaint(bool king)
        {
            const int s = 64; var t = new Texture2D(s * 6, s, TextureFormat.RGB24, true) { name = king ? "Plain king die" : "Plain die", wrapMode = TextureWrapMode.Clamp }; owned.Add(t);
            Color face = king ? new Color(.86f, .62f, .20f) : new Color(.86f, .82f, .72f), pip = new Color(.09f, .07f, .06f);
            int[][] at = { new[] { 4 }, new[] { 0, 8 }, new[] { 0, 4, 8 }, new[] { 0, 2, 6, 8 }, new[] { 0, 2, 4, 6, 8 }, new[] { 0, 2, 3, 5, 6, 8 } };
            for (int n = 0; n < 6; n++) for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
            {
                bool dot = false; foreach (int k in at[n]) { float dx = x - s * (.25f + .25f * (k % 3)), dy = y - s * (.25f + .25f * (k / 3)); dot |= dx * dx + dy * dy < s * s * .0095f; }
                t.SetPixel(n * s + x, y, dot ? pip : face);
            }
            t.Apply(true); var m = QuestReplaceKit.Lit(Color.white, 0, .2f, Color.white * .42f, owned); m.mainTexture = t; if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", t); return m;
        }
        static Mesh DieMesh()
        {
            var at = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int f = 1; f <= 6; f++)
            {
                var o = DiceRoll.Axis(f); var u = Mathf.Abs(o.y) > .5f ? Vector3.right : Vector3.up; var w = Vector3.Cross(o, u); int b = at.Count;
                foreach (var (i, j) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }) { at.Add((o + u * i + w * j) * .5f); n.Add(o); uv.Add(new Vector2((f - 1 + (i + 1) * .5f) / 6, (j + 1) * .5f)); }
                bool right = Vector3.Dot(Vector3.Cross(at[b + 1] - at[b], at[b + 2] - at[b]), o) > 0;
                tris.AddRange(right ? new[] { b, b + 1, b + 2, b, b + 2, b + 3 } : new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
            }
            var m = new Mesh { name = "Plain die" }; m.SetVertices(at); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tris, 0); m.RecalculateBounds(); return m;
        }
    }

    /// Two dice let go over the box: worked out in one go, always the same for the same number, and tried again until both lie flat
    /// on the board, apart from each other and from the two that lie there already. Metres from the middle of the box's top.
    internal sealed class DiceRoll
    {
        internal const float Rate = 60; internal const int Frames = 67;
        const float Half = .0425f, Left = -.27f, Right = .27f, Back = -.385f, Front = .06f, Step = 1 / 240f, Rim = .05f;
        internal readonly Vector3[][] At = { new Vector3[Frames], new Vector3[Frames] };
        internal readonly Quaternion[][] How = { new Quaternion[Frames], new Quaternion[Frames] };
        internal readonly List<(float at, Vector3 where, float hard)> Hits = new List<(float, Vector3, float)>();
        internal int Tries;

        internal static Vector3 Axis(int face) => face switch { 1 => Vector3.up, 6 => Vector3.down, 2 => Vector3.right, 5 => Vector3.left, 3 => Vector3.forward, _ => Vector3.back };
        internal static DiceRoll Make(int seed, bool his, int a, int b, Vector3 lies0, Vector3 lies1)
        {
            DiceRoll best = null;
            for (int i = 0; i < 80; i++)
            {
                var r = new DiceRoll { Tries = i }; best = r;
                if (r.Run(new System.Random(seed * 7919 + i * 104729), his, lies0, lies1)) break;
            }
            best.Name(0, a); best.Name(1, b); return best;
        }
        bool Run(System.Random chance, bool his, Vector3 lies0, Vector3 lies1)
        {
            float R(float lo, float hi) => lo + (hi - lo) * (float)chance.NextDouble();
            var p = new Vector3[2]; var v = new Vector3[2]; var w = new Vector3[2]; var q = new Quaternion[2]; var last = new float[2]; float way = his ? -1 : 1;
            for (int i = 0; i < 2; i++)
            {
                p[i] = new Vector3(-way * R(.27f, .31f), R(.31f, .38f), -.22f + i * .10f + R(-.02f, .02f)); v[i] = new Vector3(way * R(.65f, 1.15f), R(-.2f, .5f), R(-.35f, .25f));
                q[i] = Quaternion.Euler(R(0, 360), R(0, 360), R(0, 360)); w[i] = new Vector3(R(-1, 1), R(-.5f, .5f), R(-1, 1)).normalized * R(11, 20); last[i] = -1;
            }
            const float inertia = 4 * Half * Half / 6; int per = Mathf.RoundToInt(1 / (Rate * Step)), steps = per * (Frames - 1);
            for (int s = 0; s <= steps; s++)
            {
                if (s % per == 0) for (int i = 0; i < 2; i++) { At[i][s / per] = p[i]; How[i][s / per] = q[i]; }
                for (int i = 0; i < 2; i++)
                {
                    v[i] += Vector3.down * 9.81f * Step; float deep = 0; var push = Vector3.zero;
                    for (int c = 0; c < 8; c++)
                    {
                        var r = q[i] * new Vector3((c & 1) == 0 ? -Half : Half, (c & 2) == 0 ? -Half : Half, (c & 4) == 0 ? -Half : Half); var at = p[i] + r;
                        if (at.y < 0) { deep = Mathf.Max(deep, -at.y); Struck(i, r, Vector3.up, .40f, s * Step, at); }
                        if (at.y > Rim) continue;
                        if (at.x < Left && p[i].x > Left - .02f) { push.x = Mathf.Max(push.x, Left - at.x); Struck(i, r, Vector3.right, .35f, s * Step, at); }
                        if (at.x > Right && p[i].x < Right + .02f) { push.x = Mathf.Min(push.x, Right - at.x); Struck(i, r, Vector3.left, .35f, s * Step, at); }
                        if (at.z < Back) { push.z = Mathf.Max(push.z, Back - at.z); Struck(i, r, Vector3.forward, .35f, s * Step, at); }
                        if (at.z > Front) { push.z = Mathf.Min(push.z, Front - at.z); Struck(i, r, Vector3.back, .35f, s * Step, at); }
                    }
                    p[i] += Vector3.up * deep * .5f + push * .5f;
                    Apart(i, lies0); Apart(i, lies1); Apart(i, p[1 - i]);
                    p[i] += v[i] * Step; float turn = w[i].magnitude; if (turn > 1e-4f) q[i] = (Quaternion.AngleAxis(turn * Step * Mathf.Rad2Deg, w[i] / turn) * q[i]).normalized;
                    if (s > steps / 2 && (p[i].x < Left - .02f || p[i].x > Right + .02f || p[i].y > .5f)) return false;
                    bool slow = p[i].y < Half * 1.8f && v[i].sqrMagnitude < .09f; w[i] *= 1 - (slow ? 7f : .5f) * Step; if (slow) v[i] *= 1 - 5 * Step;
                }
            }
            void Struck(int i, Vector3 r, Vector3 n, float bounce, float when, Vector3 where)
            {
                var at = v[i] + Vector3.Cross(w[i], r); float into = Vector3.Dot(at, n); if (into >= 0) return;
                var rn = Vector3.Cross(r, n); float j = -(1 + (into < -.35f ? bounce : 0)) * into / (1 + rn.sqrMagnitude / inertia);
                v[i] += n * j; w[i] += rn * (j / inertia);
                var slip = at - n * into; float fast = slip.magnitude;
                if (fast > 1e-3f) { var t = slip / -fast; var rt = Vector3.Cross(r, t); float f = Mathf.Min(.38f * j, fast / (1 + rt.sqrMagnitude / inertia)); v[i] += t * f; w[i] += rt * (f / inertia); }
                if (into < -.30f && when - last[i] > .035f) { last[i] = when; Hits.Add((when, where, -into)); }
            }
            void Apart(int i, Vector3 other)
            {
                var off = p[i] - other; float far = off.magnitude; const float near = 2.35f * Half; if (far >= near || far < 1e-4f) return;
                off /= far; p[i] += off * (near - far) * .25f; float into = Vector3.Dot(v[i], off); if (into < 0) v[i] -= off * into * 1.25f;
            }
            for (int i = 0; i < 2; i++)
            {
                var up = Up(q[i]); if (Vector3.Dot(q[i] * up, Vector3.up) < .985f || Mathf.Abs(p[i].y - Half) > .012f || w[i].magnitude > 1.2f || v[i].magnitude > .12f) return false;
                if (p[i].x < Left + Half || p[i].x > Right - Half || p[i].z < Back + Half || p[i].z > Front - Half) return false;
                foreach (var o in new[] { lies0, lies1, p[1 - i] }) if (new Vector2(p[i].x - o.x, p[i].z - o.z).magnitude < Half * 2.5f) return false;
            }
            return true;
        }
        /// Which of its own sides looks up.
        static Vector3 Up(Quaternion q)
        {
            var best = Vector3.up; float most = -2; for (int f = 1; f <= 6; f++) { float d = Vector3.Dot(q * Axis(f), Vector3.up); if (d > most) { most = d; best = Axis(f); } }
            return best;
        }
        /// The side that ends on top is called `face`; the last moments ease into lying quite flat.
        void Name(int i, int face)
        {
            var end = How[i][Frames - 1]; var up = Up(end); var flat = Quaternion.FromToRotation(end * up, Vector3.up) * end; var level = new Vector3(At[i][Frames - 1].x, Half, At[i][Frames - 1].z);
            var from = Axis(face); float same = Vector3.Dot(from, up);
            var called = same > .9f ? Quaternion.identity : same < -.9f ? Quaternion.AngleAxis(180, Mathf.Abs(up.y) > .5f ? Vector3.right : Vector3.up) : Quaternion.AngleAxis(90, Vector3.Cross(from, up));
            for (int f = 0; f < Frames; f++)
            {
                float k = Mathf.SmoothStep(0, 1, (f - (Frames - 14)) / 12f);
                How[i][f] = Quaternion.Slerp(How[i][f], flat, k) * called; At[i][f] = Vector3.Lerp(At[i][f], level, k);
            }
        }
    }
}
