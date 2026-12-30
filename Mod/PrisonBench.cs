using System;
using System.IO;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;

namespace StarlightCabaret
{
    // The small workbench between the rack and the coal, its hooks towards the coal: when a new pick has a free place on its handle, three charms hang here on hooks. One
    // looks at them, holds the key, and one of them is tied on. Everybody sees only their own three.
    internal sealed partial class Prison
    {
        const float Tie = .62f, HookOff = .31f, HookUp = 1.67f, HookCord = .09f, HookSize = .104f, HookOut = .02f;
        static JObject bench; static JObject Bench { get { if (bench == null) { using var stream = typeof(Prison).Assembly.GetManifestResourceStream("Prison.bench"); using var file = new StreamReader(stream); bench = JObject.Parse(file.ReadToEnd()); } return bench; } }
        BoxCollider benchBox; Transform benchRoom; Light benchLight; TextMeshPro benchWords; Material hookPaint;
        readonly Hung[] offered = new Hung[3]; int[] offer = None; JToken offerTold; float offeredAt = -99, tying; int looked = -1, wished = -1; float wishedAt = -99, newPlace = -99;
        Vector3 BenchAt => V(Bench["at"]); Quaternion BenchTurn => Quaternion.Euler(0, (float)Bench["yaw"], 0);
        Vector3 HookAt(int i) => BenchAt + BenchTurn * new Vector3(HookOff * (i - 1), HookUp, HookOut);

        /// People bump into it only where the world has it too.
        void BenchSolid()
        {
            if (benchBox || !Charmed) return; var size = V(Bench["solid"]);
            var part = new GameObject("Mine box bench"); part.transform.SetParent(place, false); part.transform.localPosition = BenchAt + Vector3.up * size.y / 2; part.transform.localRotation = BenchTurn;
            benchBox = part.AddComponent<BoxCollider>(); benchBox.size = size; CabaretGround.Mark(benchBox, transform, global::Materials.Type.Wood);
        }
        void BuildBench()
        {
            benchRoom = new GameObject("Workbench").transform; benchRoom.SetParent(room, false); benchRoom.localPosition = BenchAt; benchRoom.localRotation = BenchTurn;
            var size = V(Bench["solid"]); var wood = Plain(new Color(.40f, .27f, .16f)); var dark = Plain(new Color(.27f, .18f, .11f)); hookPaint = Plain(new Color(.36f, .34f, .33f));
            void Box(Vector3 at, Vector3 by, Material paint) => QuestReplaceKit.Block(benchRoom, PrimitiveType.Cube, at, by, Quaternion.identity, paint, "Bench");
            if (parts.TryGetValue("Bench", out var made)) { made.SetParent(benchRoom, false); made.localPosition = Vector3.zero; made.localRotation = Quaternion.identity; }
            else
            {
                Box(new Vector3(0, size.y - .04f, 0), new Vector3(size.x, .08f, size.z), wood); foreach (float x in new[] { -.42f, .42f }) foreach (float z in new[] { -.14f, .14f }) Box(new Vector3(x, .38f, z), new Vector3(.08f, .76f, .08f), dark);
                Box(new Vector3(0, .24f, 0), new Vector3(.84f, .05f, .30f), dark); foreach (float x in new[] { -.46f, .46f }) Box(new Vector3(x, 1.28f, -.10f), new Vector3(.07f, 1.0f, .07f), wood); Box(new Vector3(0, 1.76f, -.10f), new Vector3(1.06f, .08f, .10f), wood);
                // Boards behind the hooks, so that one sees the three and nothing else.
                var board = Plain(new Color(.30f, .21f, .14f), .25f); for (int i = 0; i < 4; i++) Box(new Vector3(0, 1.18f + .150f * i, -.135f), new Vector3(.86f, .142f, .025f), i % 2 == 0 ? board : wood);
                Box(new Vector3(-.30f, .87f, -.04f), new Vector3(.16f, .10f, .18f), hookPaint); Box(new Vector3(.30f, .83f, .02f), new Vector3(.24f, .03f, .05f), hookPaint);
            }
            for (int i = 0; i < 3; i++) Box(new Vector3(HookOff * (i - 1), HookUp + .02f, -.04f), new Vector3(.018f, .05f, .14f), hookPaint);
            benchLight = Shine("Bench light", benchRoom, new Vector3(0, 1.82f, .62f), new Color(1, .82f, .58f), 0, 2.4f);
            var sample = LoadingUI.instance ? LoadingUI.instance.levelNameText : null;
            benchWords = QuestReplaceKit.Text(place, "Name of a charm", Middle + BenchAt + Vector3.up * 1.2f, Quaternion.identity, new Vector2(1.5f, .42f), .95f, new Color(1, .90f, .70f), sample ? DjHud.Alphabet(sample.font) : null, owned); benchWords.transform.SetParent(room, true); benchWords.gameObject.SetActive(false);
        }
        internal static string CharmName(int charm) => charm switch
        {
            0 => L.T("Колокольчик-эхо"), 1 => L.T("Подкова-магнит"), 2 => L.T("Лисий нос"), 3 => L.T("Камертон"), 4 => L.T("Искра"), 5 => L.T("Тяжёлая рука"), 6 => L.T("Варежки на верёвочке"), 7 => L.T("Сосулька"), 8 => L.T("Мышиный хвост"), _ => L.T("Звезда")
        };
        internal static string CharmSays(int charm) => charm switch
        {
            0 => L.T("бьёт ещё раз, а попадёшь в его звон — и третий"), 1 => L.T("уголь сам летит в тележку"), 2 => L.T("рукоять греется рядом с находкой"), 3 => L.T("прощает один промах"), 4 => L.T("чистый удар зажигает два блика"), 5 => L.T("просто держи клавишу: копает и без прицела"),
            6 => L.T("рядом с другом оба бьют сильнее"), 7 => L.T("после обвала стена хрупкая"), 8 => L.T("иногда король бросает ложку"), _ => L.T("твой ряд продолжит друг")
        };
        /// The key at the bench: looked at and held, a charm comes off its hook towards the pick; let go too early it goes back.
        bool AtBench(Vector3 from, Vector3 way, bool down, bool pressed, KeyCode key, out string hint)
        {
            hint = ""; int was = looked; looked = -1; if (benchRoom == null || offer.Length == 0 || (Quaternion.Inverse(BenchTurn) * (from - BenchAt)).z < .1f) { tying = 0; return false; } // (from behind one sees boards)
            float best = 1; for (int i = 0; i < offer.Length; i++) if (On(from, way, HookAt(i) + Vector3.down * (HookCord + HookSize), 1.95f, .15f, .30f, ref best)) looked = i;
            if (looked < 0) return false;
            if (looked != was) { tying = 0; if (Time.time - wishedAt > 1.5f) wished = -1; offered[looked].Kick = 1.6f; Play("clean", HookAt(looked), .13f, .8f + .12f * looked, true); }
            if (!HasPick(CabaretNetwork.Actor)) { hint = L.T("Нужна кирка: они висят слева от угля"); return true; }
            hint = key + L.T("   Держать — привязать к кирке");
            if (pressed && wished < 0) wished = looked;
            if (!down && tying < 1) { if (tying > .12f) offered[looked].Kick = 3; wished = -1; }
            return true;
        }
        void Benching(float t, float dt)
        {
            if (benchRoom == null) return; int me = CabaretNetwork.Actor; var told = jail["hooks"]?[me.ToString()];
            if (!ReferenceEquals(told, offerTold))
            {
                offerTold = told; var now = told is JArray ? told.ToObject<int[]>() : None; bool other = now.Length != offer.Length; for (int i = 0; !other && i < now.Length; i++) other = now[i] != offer[i];
                if (other)
                {
                    for (int i = 0; i < 3; i++) if (offered[i] != null) { Drop(offered[i]); offered[i] = null; }
                    offer = now; tying = 0; wished = -1; looked = -1;
                    for (int i = 0; i < offer.Length && i < 3; i++) { offered[i] = new Hung { Charm = offer[i], One = CharmModel(offer[i], room), Cord = QuestReplaceKit.Block(room, PrimitiveType.Cube, Vector3.zero, Vector3.one, Quaternion.identity, cordPaint, "Cord").transform, Kick = 4, Turn = 90 }; offered[i].One.localScale = Vector3.one * HookSize; }
                    // Three little notes from over there: something hangs for you.
                    if (offer.Length > 0) { offeredAt = t; newPlace = t; for (int i = 0; i < 3; i++) { int n = i; Soon(1.9f + .16f * i, () => { Play("step" + (n == 0 ? 3 : n == 1 ? 5 : 6), HookAt(n), .55f, 1, true); Spark(HookAt(n) + Vector3.down * .2f, Vector3.down, 6, .8f, Gold, .012f); }); } }
                }
            }
            var eye = Camera.main; bool near = eye && (eye.transform.position - Middle - BenchAt).magnitude < 7;
            if (Time.unscaledTime - benchLookedAt > .2f) looked = -1; pickAside = Mathf.MoveTowards(pickAside, looked >= 0 && tying < .05f ? 1 : 0, dt * 4.5f);
            benchLight.intensity = Mathf.MoveTowards(benchLight.intensity, offer.Length > 0 && t > offeredAt + 1.8f ? (looked >= 0 ? 1.7f : 1.35f + .25f * Mathf.Sin(t * 2.6f)) : 0, dt * 2.2f);
            bool holds = wished >= 0 && wished == looked && wished < offer.Length; bool sent = tying >= 1;
            if (!sent) tying = holds ? tying + dt / Tie : Mathf.MoveTowards(tying, 0, dt * 4);
            if (!sent && tying >= 1) { wishedAt = t; Send(new JObject { { "op", "tie" }, { "charm", offer[wished] } }); }
            // The world has not answered: it goes back to its hook.
            if (sent && t - wishedAt > 1.5f) { tying = 0; wished = -1; }
            for (int i = 0; i < offer.Length && i < 3; i++)
            {
                var c = offered[i]; float k = i == wished || i == looked ? Mathf.SmoothStep(0, 1, tying) : 0; bool seen = near && t > offeredAt + .4f; if (c.One.gameObject.activeSelf != seen) { c.One.gameObject.SetActive(seen); c.Cord.gameObject.SetActive(seen); c.Was = Vector3.zero; } if (!seen) continue;
                float big = HookSize * (looked == i ? 1.16f : looked >= 0 ? .92f : 1); c.One.localScale = Vector3.one * Mathf.Lerp(c.One.localScale.x, Mathf.Lerp(big, CharmSize, k), 1 - Mathf.Exp(-dt * 12)); c.Turn += dt * (looked == i ? 70 : 0) + dt * Mathf.DeltaAngle(c.Turn, looked == i ? c.Turn : 90) * 2;
                var from = Middle + HookAt(i); var mine = Swings(me); if (k > 0 && mine.Pick) from = Vector3.Lerp(from, mine.Pick.TransformPoint(Places[Mathf.Min(2, Charms(me).Length)]), k) + Vector3.up * .10f * Mathf.Sin(k * Mathf.PI);
                Swing(c, from, BenchTurn, Mathf.Lerp(HookCord, CordLong, k), dt);
                if (k > .02f && UnityEngine.Random.value < dt * 30 * k) Spark(c.One.position - Middle, Vector3.up, 1, .6f, Gold, .010f);
            }
            bool words = looked >= 0 && looked < offer.Length && tying < .9f; if (benchWords.gameObject.activeSelf != words) benchWords.gameObject.SetActive(words); if (!words || !eye) return;
            string say = CharmName(offer[looked]) + "\n<size=66%>" + CharmSays(offer[looked]); if (benchWords.text != say) benchWords.text = say;
            // So far under the charm that one reads it from two steps away and from right before it as well; smaller the nearer.
            float off = Vector3.Distance(eye.transform.position, Middle + HookAt(looked)), drop = Mathf.Clamp(.27f * off, .20f, .50f); benchWords.transform.localScale = Vector3.one * Mathf.Clamp(off / 1.25f, .58f, 1.1f);
            var put = Middle + BenchAt + BenchTurn * new Vector3(HookOff * (looked - 1) * .55f, HookUp - HookCord - HookSize - drop, .16f); benchWords.transform.position = put; var to = put - eye.transform.position; if (to.sqrMagnitude > .01f) benchWords.transform.rotation = Quaternion.LookRotation(to); benchWords.alpha = 1;
        }
        float benchLookedAt = -9, pickAside;
        /// One's own pick goes out of the way while one looks at what hangs there, and comes back for the tying.
        Vector3 Aside => Mathf.SmoothStep(0, 1, pickAside) * new Vector3(.13f, -.20f, -.03f);
        /// It hangs on the pick now: a chord, a turn before one's eyes, and its own voice once.
        void Tied(int actor, int charm)
        {
            var s = Swings(actor); var at = s.Pick ? s.Pick.TransformPoint(0, .2f, 0) - Middle : BenchAt + Vector3.up; bool mine = actor == CabaretNetwork.Actor; float loud = mine ? .7f : .4f;
            s.GrewAt = Time.time; Play("step1", at, loud, 1, true); Play("step3", at, loud * .8f, 1, true); Play("step5", at, loud * .8f, 1, true); Spark(at, Vector3.up, 26, 1.8f, Gold, .014f); Glow(at, Gold, 1.2f);
            Soon(.55f, () => { Swung(actor, charm, 8); switch (charm) { case CharmRules.Bell: Play("step5", at, loud, 1.5f, true); Play("step8", at, loud * .5f, 1.5f, true); break; case CharmRules.Magnet: Play("stop", at, loud * .7f, 1.4f); break; case CharmRules.Fork: Hums(actor); break; case CharmRules.Spark: Play("clean", at, loud, 1); Spark(at, Vector3.up, 30, 3, new Color(1, .72f, .30f), .016f); break; case CharmRules.Icicle: Play("step8", at, loud, 2, true); break; default: Play("step6", at, loud, 1, true); break; } });
        }
    }
}
