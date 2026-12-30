using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    // What else one grows into in the mine (Server/src/prison_growth.rs): the lamp on the cap, the pick of the mountain's heart; and
    // what all have together: the cart that grows with every load, the canary.
    internal sealed partial class Prison
    {
        internal static bool Growing => NativeCabaretClient.Implements("growth");
        int CartStep => (int?)jail?["carts"]?[1] ?? 0; int CartHolds => Growing && CartStep >= 3 ? 8 : 6;
        const float BendFrom = 10.3f, BendTo = 14.6f;
        readonly Transform[] cartGrown = new Transform[4]; Light cartLamp; Transform cartBell; float bellKick, bellAt = -99; bool onBend; int cartShown = -1;
        Material brassPaint, lampPaint;

        void BuildGrowth()
        {
            if (!Growing) return; brassPaint = Plain(new Color(.80f, .60f, .24f), .5f); lampPaint = Plain(new Color(1, .84f, .52f), 2.2f); var iron = Plain(new Color(.30f, .30f, .33f)); var wood = Plain(new Color(.42f, .28f, .17f));
            Transform Group(string name, Transform on) { var g = new GameObject(name).transform; g.SetParent(on, false); g.gameObject.SetActive(false); return g; }
            void Box(Transform on, Vector3 at, Vector3 size, Material paint, PrimitiveType type = PrimitiveType.Cube) => QuestReplaceKit.Block(on, type, at, size, Quaternion.identity, paint, "Grown");
            // What was made for it (Authoring/prison/growth.py) stands about the same pivots as the plain blocks.
            bool Real(string name, Transform on) { if (!parts.TryGetValue(name, out var made)) return false; made.SetParent(on, false); made.localPosition = Vector3.zero; made.localRotation = Quaternion.identity; return true; }
            if (wagon)
            {
                // 4: a bell under the front rim, outside (somebody may look out above it: G's slit at y .80 to 1.15).
                cartGrown[0] = Group("Cart bell", wagon); cartBell = new GameObject("Bell").transform; cartBell.SetParent(cartGrown[0], false); cartBell.localPosition = new Vector3(.62f, .70f, .24f);
                if (Real("Grown.bell", cartBell)) Real("Grown.bell.arm", cartGrown[0]); else { Box(cartGrown[0], new Vector3(.58f, .71f, .24f), new Vector3(.10f, .02f, .02f), iron); Box(cartBell, new Vector3(0, -.05f, 0), new Vector3(.09f, .08f, .09f), brassPaint, PrimitiveType.Sphere); }
                // 8: greased: a small can on a hook at the back.
                cartGrown[1] = Group("Grease can", wagon); if (!Real("Grown.can", cartGrown[1])) Box(cartGrown[1], new Vector3(-.60f, .45f, .20f), new Vector3(.10f, .07f, .10f), iron, PrimitiveType.Cylinder);
                // 14: a board higher on three sides, right on the old edge; the front stays open (one looks out there).
                cartGrown[2] = Group("Higher rim", tub); if (!Real("Grown.rim", cartGrown[2])) { foreach (float z in new[] { -.362f, .362f }) Box(cartGrown[2], new Vector3(0, .862f, z), new Vector3(1.13f, .13f, .032f), wood); Box(cartGrown[2], new Vector3(-.565f, .862f, 0), new Vector3(.032f, .13f, .70f), wood); }
                // 22: a lantern in front, below the rim.
                cartGrown[3] = Group("Cart lantern", wagon); if (Real("Grown.lantern", cartGrown[3])) Burns(parts["Grown.lantern"]); else { Box(cartGrown[3], new Vector3(.62f, .62f, -.22f), new Vector3(.09f, .13f, .09f), lampPaint); Box(cartGrown[3], new Vector3(.62f, .70f, -.22f), new Vector3(.11f, .03f, .11f), iron); }
                cartLamp = Shine("Light of the cart", cartGrown[3], new Vector3(.80f, .60f, -.22f), new Color(1, .78f, .46f), 0, 3.2f);
            }
            canary = new Canary(this); BuildDay();
        }
        void Growth(float t, float dt)
        {
            if (!Growing || brassPaint == null) return; int step = CartStep;
            if (step != cartShown) { for (int i = 0; i < 4; i++) if (cartGrown[i]) cartGrown[i].gameObject.SetActive(step > i); cartShown = step; }
            if (cartLamp) cartLamp.intensity = step >= 4 ? 1.1f + .1f * Mathf.PerlinNoise(t * 3.1f, 2) : 0;
            if (cartBell && step >= 1 && rides && known)
            {
                float s = rideS, v = rideV; bool bend = s > BendFrom && s < BendTo && Mathf.Abs(v) > .35f;
                if (bend && (!onBend || t - bellAt > .62f)) { bellAt = t; bellKick = 1; Play("cartbell", wagon.localPosition + Vector3.up * .7f, .8f, 1, true, ToTheBeat()); }
                onBend = bend; bellKick = Mathf.MoveTowards(bellKick, 0, dt * .9f); cartBell.localRotation = Quaternion.Euler(38 * bellKick * Mathf.Sin(t * 17), 0, 0);
            }
            Lamps(t, dt); PickBeats(t); canary?.Step(t, dt); Cracking(t, dt); DayBoard(t);
            // The heart in the pick beats with the work, two beats to a bar's half, twice as fast while one's own row runs.
            if (pickPaints[4]) pickPaints[4].SetColor(Emits, props.ContainsKey("Pick4") ? new Color(1.2f, 1, .94f) * (.85f + .80f * Heartbeat(t * (row > 0 ? 2 : 1))) : PickGlow[4] * (.45f + 1.25f * Heartbeat(t * (row > 0 ? 2 : 1))));
        }
        float rideS, rideV;
        /// What burns by itself does not go dark with the lantern, as the walls and all other baked paints do (PrisonEvents.Dim).
        Material burning;
        void Burns(Transform thing)
        {
            var r = thing.GetComponent<MeshRenderer>(); if (!r) return;
            if (!burning) { burning = new Material(r.sharedMaterial) { name = "What burns by itself" }; burning.SetColor(Emits, new Color(1.25f, 1.12f, .92f)); owned.Add(burning); }
            r.sharedMaterial = burning;
        }
        // One's own heart's pick throws a little of its light on the hand and the coal, and beats there too.
        Light pickHeart;
        void PickBeats(float t)
        {
            int me = CabaretNetwork.Actor; var pick = TierOf(me) == 4 && HasPick(me) ? Swings(me).Pick : null; bool on = pick && pick.gameObject.activeInHierarchy;
            if (!pickHeart) { if (!on) return; pickHeart = Shine("Heart in the pick", room, Vector3.zero, new Color(1, .34f, .14f), 0, 1.7f); }
            pickHeart.intensity = on ? .35f + 1.5f * Heartbeat(t * (row > 0 ? 2 : 1)) : 0; if (on) pickHeart.transform.position = pick.TransformPoint(0, .42f, 0);
        }

        // ---- the lamp on the cap: a box and a glow for everybody, real light only for oneself and the two nearest
        sealed class Lamp { internal Transform One; internal SpriteLike Halo; internal int Seen; }
        readonly Dictionary<int, Lamp> capLamps = new Dictionary<int, Lamp>(); readonly Light[] lampLights = new Light[3]; readonly List<(float far, Transform at)> lampNear = new List<(float, Transform)>();
        void Lamps(float t, float dt)
        {
            var eye = Camera.main; if (!eye) return; int me = CabaretNetwork.Actor; bool mine = false; lampNear.Clear();
            for (int i = 0; i < 3; i++) if (!lampLights[i]) { lampLights[i] = Shine("Miner's lamp " + i, room, Vector3.zero, new Color(1, .88f, .66f), 0, i == 0 ? 13 : 6); lampLights[i].type = LightType.Spot; lampLights[i].spotAngle = i == 0 ? 58 : 74; }
            if (jail["lamps"] is JArray who) foreach (var one in who)
            {
                int actor = (int)one; if (actor == me) { mine = true; continue; }
                var guest = NativeCabaretClient.FindGuest(actor); if (!guest || !guest.gameObject.activeInHierarchy) continue;
                if (!capLamps.TryGetValue(actor, out var l) || !l.One)
                {
                    Transform top = null; foreach (var part in guest.GetComponentsInChildren<Transform>(true)) if (part.name == "Cosmetic Parent - Head Top") { top = part; break; } if (!top) continue;
                    capLamps[actor] = l = new Lamp { One = new GameObject("Miner's lamp").transform }; l.One.SetParent(top, false); l.One.localPosition = new Vector3(0, .46f, .555f); /* the front of the round cap */
                    if (props.ContainsKey("Lamp")) Burns(Thing("Lamp", l.One)); else QuestReplaceKit.Block(l.One, PrimitiveType.Cylinder, Vector3.zero, new Vector3(.12f, .035f, .12f), Quaternion.Euler(90, 0, 0), lampPaint, "Lamp"); l.Halo = Star("Halo", room, soft); l.Halo.Drawn.gameObject.SetActive(true);
                }
                l.Seen = Time.frameCount; var at = l.One.position + l.One.forward * .10f; var to = eye.transform.position - at; float facing = Mathf.Clamp01(Vector3.Dot(l.One.forward, to.normalized) * 1.4f);
                l.Halo.Drawn.transform.SetPositionAndRotation(at + to.normalized * .10f, eye.transform.rotation); l.Halo.Drawn.transform.localScale = Vector3.one * (.20f + .34f * facing); l.Halo.Paint.color = new Color(1, .86f, .58f, .35f + .55f * facing); lampNear.Add((to.sqrMagnitude, l.One));
            }
            List<int> gone = null; foreach (var pair in capLamps) if (pair.Value.Seen != Time.frameCount) (gone ??= new List<int>()).Add(pair.Key);
            if (gone != null) foreach (int a in gone) { if (capLamps[a].One) Destroy(capLamps[a].One.gameObject); if (capLamps[a].Halo != null) Destroy(capLamps[a].Halo.Drawn.gameObject); capLamps.Remove(a); }
            // In the dark they are worth gold; with the lantern lit they only help a little.
            float power = .50f + 2.9f * dark; var own = lampLights[0]; own.intensity = Mathf.MoveTowards(own.intensity, mine ? power : 0, dt * 4); own.transform.SetPositionAndRotation(eye.transform.position + eye.transform.up * .30f - eye.transform.forward * 1.6f, eye.transform.rotation); /* from a little behind (it throws no shadows): so what is near does not go white */
            lampNear.Sort((a, b) => a.far.CompareTo(b.far)); for (int i = 1; i < 3; i++) { bool on = lampNear.Count >= i; lampLights[i].intensity = Mathf.MoveTowards(lampLights[i].intensity, on ? power * .7f : 0, dt * 4); if (on) lampLights[i].transform.SetPositionAndRotation(lampNear[i - 1].at.position, lampNear[i - 1].at.rotation); }
        }

        // ---- the canary: sings while people dig; falls silent and looks where a find sits; hides its head in the dark
        Canary canary;
        sealed class Canary
        {
            readonly Prison p; readonly Transform cage, bird, head; float next, hop; Vector3 looks = Vector3.back;
            static readonly Vector3 Hangs = new Vector3(.02f, 2.05f, 4.05f); // PROVISIONAL: to be agreed with G, H, K
            internal Canary(Prison prison)
            {
                p = prison; var wire = p.Plain(new Color(.55f, .46f, .26f)); var yellow = p.Plain(new Color(1, .80f, .20f), .7f); var beak = p.Plain(new Color(1, .48f, .14f)); var black = p.Plain(new Color(.05f, .04f, .04f));
                cage = new GameObject("Canary").transform; cage.SetParent(p.room, false); cage.localPosition = Hangs;
                bool real = p.parts.ContainsKey("Canary.cage"); void Box(Transform on, PrimitiveType type, Vector3 at, Vector3 size, Material paint) { if (!real) QuestReplaceKit.Block(on, type, at, size, Quaternion.identity, paint, "Canary"); }
                Box(cage, PrimitiveType.Cylinder, new Vector3(0, -.16f, 0), new Vector3(.26f, .012f, .26f), wire); Box(cage, PrimitiveType.Cylinder, new Vector3(0, .17f, 0), new Vector3(.20f, .012f, .20f), wire); Box(cage, PrimitiveType.Cube, new Vector3(0, -.07f, 0), new Vector3(.22f, .010f, .010f), wire);
                for (int i = 0; i < 10; i++) { float a = i * Mathf.PI / 5; Box(cage, PrimitiveType.Cube, new Vector3(.115f * Mathf.Sin(a), 0, .115f * Mathf.Cos(a)), new Vector3(.006f, .33f, .006f), wire); }
                bird = new GameObject("Bird").transform; bird.SetParent(cage, false); bird.localPosition = new Vector3(0, -.02f, 0); Box(bird, PrimitiveType.Sphere, Vector3.zero, new Vector3(.085f, .085f, .12f), yellow); Box(bird, PrimitiveType.Cube, new Vector3(0, .01f, -.08f), new Vector3(.03f, .012f, .08f), yellow);
                head = new GameObject("Head").transform; head.SetParent(bird, false); head.localPosition = new Vector3(0, .055f, .04f); Box(head, PrimitiveType.Sphere, Vector3.zero, Vector3.one * .062f, yellow); Box(head, PrimitiveType.Cube, new Vector3(0, 0, .036f), new Vector3(.012f, .010f, .022f), beak);
                foreach (float x in new[] { -.022f, .022f }) Box(head, PrimitiveType.Sphere, new Vector3(x, .010f, .018f), Vector3.one * .011f, black);
                if (real) foreach (var (name, on) in new[] { ("Canary.cage", cage), ("Canary.bird", bird), ("Canary.head", head) }) { var made = p.parts[name]; made.SetParent(on, false); made.localPosition = Vector3.zero; made.localRotation = Quaternion.identity; }
            }
            internal void Step(float t, float dt)
            {
                int told = (int?)p.jail["canary"] ?? -2; if (cage.gameObject.activeSelf != told > -2) cage.gameObject.SetActive(told > -2); if (told <= -2) return;
                bool sees = told >= 0, hides = p.dark > .4f; var to = sees ? p.FaceAt(told) - Hangs : new Vector3(Mathf.Sin(t * .37f) * 2, 0, -1); to.y = 0; looks = Vector3.Slerp(looks, to.normalized, 1 - Mathf.Exp(-dt * (sees ? 7 : 2)));
                bird.localRotation = Quaternion.LookRotation(looks); head.localRotation = Quaternion.Slerp(head.localRotation, hides ? Quaternion.Euler(70, 110, 0) : Quaternion.Euler(sees ? 12 : 6 * Mathf.Sin(t * 2.3f), 0, sees ? 0 : 14 * Mathf.Sin(t * .9f)), 1 - Mathf.Exp(-dt * 6));
                hop = Mathf.MoveTowards(hop, 0, dt * 5); bird.localPosition = new Vector3(0, -.02f + .03f * Mathf.Sin(hop * Mathf.PI), 0);
                // Its song grows out of the work: a phrase of its own, in the tune's key, at the end of a bar or two.
                if (sees || hides || p.lively < From[1] || t < next) return;
                next = t + p.ToTheBeat() + Beat * (Random.value < .3f ? 8 : Random.value < .5f ? 4 : 2); hop = 1; p.Play("canary", Hangs, .75f, Random.Range(.98f, 1.02f), true, p.ToTheBeat());
            }
        }
        bool GrowthHappened(string kind, Vector3 at, int actor, int n)
        {
            switch (kind)
            {
                case "cartgrown": Soon(1.6f, () => { var on = wagon ? wagon.localPosition + Vector3.up * .7f : at; foreach (var (after, step) in new[] { (0f, "step1"), (.15f, "step3"), (.30f, "step5"), (.45f, "step8") }) Soon(after, () => Play(step, on, .6f, 1, true)); Spark(on, Vector3.up, 44, 2.6f, Gold, .016f); Glow(on, Gold, 1.6f); }); return true;
                case "lamp": Soon(1.2f, () => { Play("step5", at, .5f, 1, true); Play("clean", at, .4f, 1.3f, true); }); return true;
                case "fuse": Lit(n, actor); return true;
                case "bang": Banged(n, at); return true;
                // One for the pocket: it crackles, and one's own is seen for a moment.
                case "cracker": Soon(1.5f, () => { Play("ready", at, .5f); Play("step3", at, .5f, 1, true); Play("step6", at, .5f, 1, true); }); if (actor == CabaretNetwork.Actor) newCracker = Time.time + 1.5f; return true;
                default: return false;
            }
        }
        float newCracker = -99;
    }
}
