using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    // Friends at the bars, what they pass in through the hatch, and the robes going on and off (Server/src/prison_life.rs).
    // A world without "jail_life" has the prison as it was: nothing of this is there.
    internal sealed partial class Prison
    {
        internal static bool Life => NativeCabaretClient.Implements("jail_life");
        const int Hatch = -1;
        Transform lifeWalls, lifeRoom, leaf;
        bool lifeUp;
        float leafAt = -9;

        Vector3 L3(string key) => V(plan["life"][key]);
        /// What came after 2.34.93 and people bump into: only where the world has it too.
        void LifeWalls()
        {
            if (lifeWalls || !Life) return;
            lifeWalls = new GameObject("Mine walls, later").transform; lifeWalls.SetParent(place, false);
            foreach (var row in (JArray)plan["life"]["solids"])
            {
                var part = new GameObject("Mine box life"); part.transform.SetParent(lifeWalls, false); part.transform.localPosition = V(row);
                var box = part.AddComponent<BoxCollider>(); box.size = new Vector3((float)row[3], (float)row[4], (float)row[5]);
                CabaretGround.Mark(box, transform, global::Materials.Type.Wood);
            }
        }
        Material Plain(Color colour, float glow = .30f) => QuestReplaceKit.Lit(colour, 0, .1f, colour * glow, owned);
        void BuildLife()
        {
            lifeUp = true;
            lifeRoom = new GameObject("Mine life").transform; lifeRoom.SetParent(room, false);
            var wood = Plain(new Color(.42f, .30f, .19f)); var iron = Plain(new Color(.30f, .28f, .27f)); var warm = Plain(new Color(.9f, .62f, .30f), .9f);
            // Grey boxes for whatever the art has not brought.
            void Stand(string part, Vector3 at, Vector3 size, Material paint) { if (!parts.ContainsKey(part)) QuestReplaceKit.Block(lifeRoom, PrimitiveType.Cube, at, size, Quaternion.identity, paint, part); }
            var dice = L3("dice"); Stand("DiceBox", dice + Vector3.down * dice.y / 2, new Vector3(.62f, dice.y, .86f), wood);
            var shelf = L3("shelf"); Stand("HatchShelf", shelf + Vector3.down * .015f, new Vector3(.58f, .03f, .72f), iron);
            var tin = L3("tin"); Stand("TreatTin", tin + Vector3.up * .08f, new Vector3(.34f, .16f, .24f), warm);
            var way = L3("way_out");
            if (parts.TryGetValue("VisitDoor.leaf", out leaf)) { }
            else
            {
                leaf = new GameObject("VisitDoor.leaf").transform; leaf.SetParent(lifeRoom, false); leaf.localPosition = way + new Vector3(-.475f, 0, .04f);
                QuestReplaceKit.Block(leaf, PrimitiveType.Cube, new Vector3(.475f, 1.02f, 0), new Vector3(.95f, 2.04f, .06f), Quaternion.identity, wood); QuestReplaceKit.Block(leaf, PrimitiveType.Sphere, new Vector3(.84f, 1.0f, .05f), Vector3.one * .07f, Quaternion.identity, iron);
            }
            BuildDice();
        }
        void Lively(float t, float dt)
        {
            float age = t - leafAt, open = Mathf.SmoothStep(0, 1, (age - .08f) / .26f) * (1 - Mathf.SmoothStep(0, 1, (age - .50f) / .28f));
            if (leaf) leaf.localRotation = Quaternion.Euler(0, -72 * open, 0);
            Robes(t); Overhead(t); Dicing(t, dt);
        }

        // ---- the robe going on and off: a heavy flap of cloth and a puff of dust, where they stand
        /// Whose robe has just been put on, and when: seen as soon as they stand here and the mine is there to be seen.
        static readonly Dictionary<int, float> dressing = new Dictionary<int, float>();
        internal static void Dress(int actor) => dressing[actor] = Time.time;
        readonly List<int> dressed = new List<int>();
        void Robes(float t)
        {
            if (dressing.Count == 0) return; dressed.Clear();
            foreach (var one in dressing)
            {
                if (t - one.Value < .18f) continue;
                if (!(Eyes(one.Key) is Vector3 at)) { if (t - one.Value > 60) dressed.Add(one.Key); continue; }
                dressed.Add(one.Key); if (PrisonRobe.On(NativeCabaretClient.PlayerRow(one.Key)) > 0) Dressed(at, one.Key == CabaretNetwork.Actor);
            }
            foreach (int actor in dressed) dressing.Remove(actor);
        }
        void Dressed(Vector3 eyes, bool mine)
        {
            var at = eyes + Vector3.down * .45f;
            Play("robe", at, .9f); Soon(.40f, () => Falls(at, mine));
            if (mine) over = Time.time;
        }
        // One's own comes down over one's head: for a moment there is nothing but stripes before the eyes.
        float over = -9; Transform sack;
        void Overhead(float t)
        {
            float age = t - over, k = age / .62f; var eye = Camera.main; bool shown = age >= 0 && k < 1 && eye && !SemiFunc.IsSpectating();
            if (!shown) { if (sack) { Destroy(sack.gameObject); sack = null; } return; }
            if (!sack)
            {
                var (gown, _, cloth) = PrisonRobe.Thrown; sack = new GameObject("Robe over the head").transform; sack.SetParent(place, false);
                Show(sack.gameObject, gown, cloth);
            }
            // Falls, sticks on the nose, is tugged down.
            float down = k < .45f ? Mathf.SmoothStep(0, .62f, k / .45f) : k < .68f ? .62f - .05f * Mathf.Sin((k - .45f) / .23f * Mathf.PI * 2) : Mathf.Lerp(.62f, 1, (k - .68f) / .32f * ((k - .68f) / .32f));
            sack.position = eye.transform.position + Vector3.up * Mathf.Lerp(.95f, -.75f, down); sack.rotation = Quaternion.Euler(4 * Mathf.Sin(age * 31), eye.transform.eulerAngles.y + 14 * Mathf.Sin(age * 23), 4 * Mathf.Cos(age * 27)); sack.localScale = new Vector3(.78f, 1, .78f);
        }
        void Falls(Vector3 at, bool mine)
        {
            for (int i = 0; i < 14; i++) { float a = i * Mathf.PI * 2 / 14; var way = new Vector3(Mathf.Cos(a), .15f, Mathf.Sin(a)); Dust(at + way * .38f, way * 1.1f, 1, .34f, mine ? .22f : .46f, Powder, .06f, 1.5f); }
            Dust(at + Vector3.up * .5f, Vector3.up * .7f, 6, .26f, mine ? .16f : .34f, Powder, .22f, 1.3f);
        }

        /// The flap of a robe coming off, wherever that is: the mine's own voices are only heard in it.
        AudioSource flap; AudioClip flapped;
        internal static void Sound(float loud, Vector3 world)
        {
            var self = instance; if (!self || !Have("prison-robe-off")) return;
            if (!self.flap) { self.flapped = self.Recording("prison-robe-off"); self.flap = Voice("Robe off", self.transform, 18, 1); self.flap.clip = self.flapped; }
            self.flap.transform.position = world; self.flap.volume = loud; self.flap.pitch = UnityEngine.Random.Range(.95f, 1.06f); self.flap.Play();
        }

        // ---- somebody at the bars
        /// Whom a friend may be let in to, and how that goes, for the device.
        internal static bool Visitable(int actor) => Life && Sentence(actor, out _, out _) && !PrisonEscape.Runs(actor) && !Sentence(CabaretNetwork.Actor, out _, out _);
        internal static bool AtTheBars
        {
            get { var me = StageRoles.Mine; var v = me?["role"]?["visit"]; return Known && v != null && v.Type == JTokenType.Integer && Title(v) != null && Title(me["wing"]) != null && !Sentence(CabaretNetwork.Actor, out _, out _); }
        }
        static float callAt = -9, errorSeen = -9; static bool calling;
        internal static void Visit(int actor) { calling = actor != 0; callAt = Time.unscaledTime; NativeCabaretClient.QuestAction(new JObject { { "action", "quest" }, { "command", new JObject { { "do", "jail_visit" }, { "actor", actor } } } }); }
        /// Why the world would not have it, once.
        internal static string VisitRefused()
        {
            float at = NativeCabaretClient.LastErrorAt; if (at == errorSeen || at < callAt - .1f || Time.unscaledTime - callAt > 3 || Time.unscaledTime - at > 2) return null;
            string why = VisitRefusal(NativeCabaretClient.LastError); if (why != null) errorSeen = at; return why;
        }
        internal static string VisitRefusal(string code) => code switch
        {
            "visit_full" => L.T("У решётки уже тесно: четверо гостей"),
            "visit_busy" => L.T("Сначала закончите то, чем заняты"),
            "visit_no_room" => L.T("У решётки сейчас негде встать"),
            "not_jailed" => L.T("Он уже на свободе"),
            _ => null
        };

        /// The use key on the guard's side: the door out. (Gingerbread is taken with the hand.)
        bool GuestUse(bool pressed, KeyCode key, out string hint)
        {
            hint = ""; var eye = Camera.main.transform; Vector3 from = eye.position - Middle, way = eye.forward; float best = 1; int what = 0;
            if (NativeProps.InHand < 0 && On(from, way, L3("tin") + Vector3.up * .2f, 1.9f, .34f, .36f, ref best)) what = 1;
            if (On(from, way, L3("way_out") + Vector3.up * 1.05f, 1.9f, .60f, 1.1f, ref best)) what = 2;
            if (what == 0) return Calls(from, way, pressed, key, out hint);
            hint = what == 1 ? L.T("Гостинец: возьмите пряник и протяните в окошко") : key + L.T("   Вернуться в усадьбу");
            if (what == 1 || !pressed || Time.time < nextAsk) return true;
            nextAsk = Time.time + .8f; Visit(0);
            return true;
        }

        // ---- into the hand: what came along to the bars or back from there
        static ulong handedSeen;
        static void Handed()
        {
            if (!(State?["handed"] is JArray told)) return;
            int me = CabaretNetwork.Actor;
            foreach (var h in told)
            {
                ulong tick = (ulong)h[2]; if ((int)h[0] != me || tick <= handedSeen) continue;
                if (NativeProps.InHand >= 0 || tick + (ulong)(NativeCabaretClient.TickHz * 2) < NativeCabaretClient.FestiveTick) { handedSeen = tick; continue; }
                if (NativeProps.GrabRetrieved((int)h[1])) handedSeen = tick;
            }
        }

        // ---- gingerbread
        internal static int TreatBites(int lump) => (int?)(State?["treats"] as JObject)?[lump.ToString()] ?? -1;
        internal static int LumpInHand { get { int held = NativeProps.InHand, first = (int?)NativeCabaretClient.World?["snow"]?["first"] ?? -1; return held >= 0 && first >= 0 && held >= first && Snowmen.StateOf(held) == Snowmen.Coal ? held - first : -1; } }
        /// A tap of the use key with something of the mine's in the hand: a bite, or the stake laid on the box. What it is called; null: neither.
        internal static string TapInHand()
        {
            int lump = LumpInHand; if (!instance || !instance.ready || lump < 0 || !Life) return null;
            if (TreatBites(lump) >= 0) return L.T("   Откусить");
            return instance.jail != null && Camera.main && Sentence(CabaretNetwork.Actor, out _, out _) && !IsNut(lump) && KindOf(lump) < Wonder && instance.AtDice() && instance.dice == null && instance.happens != 3 ? L.T("   Поставить уголёк в кости") : null;
        }
        internal static void Tap()
        {
            int lump = LumpInHand; if (lump < 0 || Time.time < instance.nextAsk) return;
            instance.nextAsk = Time.time + .5f; Send(new JObject { { "op", TreatBites(lump) >= 0 ? "bite" : "dice" } });
        }
        bool LifeHappened(string kind, Vector3 at, int actor, int n)
        {
            switch (kind)
            {
                case "visit": case "leave": if (kind == "visit" && (int?)(jail["guests"] as JObject)?[actor.ToString()] == CabaretNetwork.Actor) NoticeCards.Show(NoticeIcon.Arrive, L.T("К вам пришли"), NativeCabaretClient.NameFor(actor) + L.T(" ждёт у решётки"), key: "visit" + actor);
                    leafAt = Time.time; if (!Play("visitdoor", L3("way_out") + Vector3.up, .8f)) { Play("creak", L3("way_out") + Vector3.up, .6f, 1.25f); Soon(.85f, () => Play("slam", L3("way_out") + Vector3.up, .5f, 1.2f)); } return true;
                case "parcel": case "through":
                    bool tea = !(jail["parcel"] is JArray lies && (string)lies[0] == "treat");
                    if (kind == "parcel" && tea) { if (!Play("tea", L3("shelf") + Vector3.back * .22f, .9f)) Play("mug", L3("shelf"), .7f, .8f); return true; }
                    if (!Play("hatch", L3("shelf"), .8f)) Play("mug", L3("shelf"), .6f, .8f);
                    if (kind == "through" && tea) Soon(.38f, () => Play("tea", L3("shelf") + Vector3.forward * .24f, .7f));
                    return true;
                case "treat": if (!Play("hatch", at, .5f, 1.4f)) Play("mug", at, .5f, 1.3f); return true;
                case "bite": if (!Play("bite", at, .9f)) Play("break", at, .4f, 1.9f); Chip(at, Vector3.down * .4f, 3 + n, .010f, .8f); Dust(at, Vector3.down * .2f, 3, .10f, .30f, new Color(.62f, .40f, .20f), .05f, .8f); return true;
            }
            return DiceHappened(kind, at, actor, n);
        }
    }
}
