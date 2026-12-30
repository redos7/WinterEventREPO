using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    // The mine cart: rolls along its one line as the server says it was last pushed or let go (Server/src/prison_cart.rs), takes
    // what is dug beside it and tips over the hopper.
    internal sealed partial class Prison
    {
        PrisonRules.Rail rail;
        Transform wagon, tub, cradle, chain, chain2, chain3, pulley; readonly Transform[] wheels = new Transform[4];
        Rigidbody wagonBody; GameObject heel;
        readonly List<Transform> heap = new List<Transform>(); readonly List<float> heaped = new List<float>(); readonly List<int> lumpOf = new List<int>();
        AudioSource rolling;
        PrisonRules.Ride ride; bool rides, known; float drift;
        int spilled;
        const float TipOff = .60f, TipOver = 125, WheelRadius = .13f, Lift = .85f;
        /// The front top edge of the tub when the cart stands at the end: it goes up with the hoist and the tub turns about it.
        static readonly Vector3 Lip = new Vector3(2.70f, .80f, -2.48f);

        /// The box one walks into is there before any picture is, like the walls.
        void BuildRail()
        {
            rail = new PrisonRules.Rail();
            foreach (var leg in (JArray)plan["rail"])
            {
                if (leg["line"] is JArray l) rail.Line((float)l[0], (float)l[1], (float)l[2], (float)l[3]);
                else { var a = (JArray)leg["arc"]; rail.Arc((float)a[0], (float)a[1], (float)a[2], (float)a[3], (float)a[4]); }
            }
            var go = new GameObject("Mine cart box"); go.transform.SetParent(place, false);
            wagonBody = go.AddComponent<Rigidbody>(); wagonBody.isKinematic = true; wagonBody.useGravity = false;
            var box = go.AddComponent<BoxCollider>(); box.size = new Vector3(1.16f, .86f, .74f);
            CabaretGround.Mark(box, transform, global::Materials.Type.Metal);
            go.SetActive(false);
            // While the hoist has the cart its place stays shut, as on the server.
            heel = new GameObject("Mine cart heel"); heel.transform.SetParent(place, false);
            rail.At(rail.Length - .58f - .35f, out var at, out _); heel.transform.localPosition = new Vector3(at.x, .43f, at.z);
            heel.AddComponent<BoxCollider>().size = new Vector3(.74f, .86f, .70f); heel.SetActive(false);
        }
        void BuildCart()
        {
            if (!parts.ContainsKey("Cart2.tub")) return;
            wagon = new GameObject("Wagon").transform; wagon.SetParent(room, false);
            foreach (string name in new[] { "Cart2.frame", "Cart2.tub" }) { parts[name].SetParent(wagon, false); parts[name].localPosition = Vector3.zero; Casts(parts[name]); }
            // The first tippler, where the hoist has taken its place.
            if (parts.ContainsKey("Tip.tower")) parts["Tip.stand"].gameObject.SetActive(false); if (parts.ContainsKey("Tip.cradle")) parts["Tip.arms"].gameObject.SetActive(false);
            tub = parts["Cart2.tub"]; cradle = parts.TryGetValue("Tip.cradle", out var made) ? made : parts["Tip.arms"]; pulley = parts.TryGetValue("Tip.wheel", out var wheel) ? wheel : null;
            var iron = QuestReplaceKit.Lit(new Color(.16f, .16f, .18f), .6f, .35f, new Color(.03f, .03f, .035f), owned);
            chain = QuestReplaceKit.Block(room, PrimitiveType.Cube, Vector3.zero, Vector3.one, Quaternion.identity, iron, "Chain").transform; chain3 = QuestReplaceKit.Block(room, PrimitiveType.Cube, Vector3.zero, Vector3.one, Quaternion.identity, iron, "Second chain").transform; chain2 = QuestReplaceKit.Block(room, PrimitiveType.Cube, Vector3.zero, Vector3.one, Quaternion.identity, iron, "Pulling chain").transform;
            if (!parts.ContainsKey("Tip.tower"))
            {
                var wood = QuestReplaceKit.Lit(new Color(.26f, .17f, .10f), 0, .1f, new Color(.10f, .06f, .035f), owned);
                foreach (float x in new[] { -.66f, .66f }) QuestReplaceKit.Block(parts["Tip.stand"], PrimitiveType.Cube, new Vector3(2.7f + x, 1.48f, -2.56f), new Vector3(.12f, 2.95f, .12f), Quaternion.identity, wood, "Upright");
                QuestReplaceKit.Block(parts["Tip.stand"], PrimitiveType.Cube, new Vector3(2.7f, 2.95f, -2.56f), new Vector3(1.5f, .14f, .14f), Quaternion.identity, wood, "Beam");
            }
            for (int i = 0; i < 4; i++)
            {
                wheels[i] = i == 0 ? parts["Cart2.wheel"] : Instantiate(parts["Cart2.wheel"].gameObject).transform;
                wheels[i].SetParent(wagon, false); wheels[i].localPosition = new Vector3(i % 2 == 0 ? -.30f : .30f, .20f, i < 2 ? -.26f : .26f);
            }
        }
        static void Casts(Transform t) { var r = t.GetComponent<MeshRenderer>(); if (r) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; }
        /// Where the cart is at a tick, as the server told it; false with a server that has none.
        bool Riding(double now, out float s, out float v)
        {
            s = v = 0;
            if (!(jail?["cart"] is JArray c) || c.Count < 7) return false;
            var told = new PrisonRules.Ride { Kind = (int)c[0], From = (ulong)c[1], S = (float)c[2], V = (float)c[3], To = (float)c[4], Until = (ulong)c[5] };
            float hz = NativeCabaretClient.TickHz;
            if (!told.Same(ride))
            {
                // News of it comes late, over a bad line much later: from where it seemed to be it glides to where it is.
                drift = known ? Mathf.Clamp(ride.At(now, hz).s + drift - told.At(now, hz).s, -3, 3) : 0; if (Mathf.Abs(drift) > 2.5f) drift = 0;
                ride = told; known = true;
            }
            (s, v) = ride.At(now, hz); s = Mathf.Clamp(s + drift, 0, rail.Length);
            return true;
        }
        void FixedUpdate()
        {
            if (rail == null || !wagonBody) return;
            // Nobody of us in the mine: nothing of it moves.
            if (Time.unscaledTime - seenAt > 1) { known = false;  if (wagonBody.gameObject.activeSelf) wagonBody.gameObject.SetActive(false); if (heel.activeSelf) heel.SetActive(false); return; }
            bool shut = jail != null && ride.Kind >= 2 && jail["cart"] != null; if (heel.activeSelf != shut) heel.SetActive(shut);
            // Where it will be at the end of this step.
            bool there = Riding(Now + Time.fixedDeltaTime * NativeCabaretClient.TickHz, out float s, out _);
            var go = wagonBody.gameObject;
            rail.At(s, out var at, out var way);
            var to = Middle + new Vector3(at.x, .43f, at.z); var turn = Quaternion.Euler(0, Mathf.Atan2(-way.z, way.x) * Mathf.Rad2Deg, 0);
            if (go.activeSelf != there) { go.SetActive(there); if (there) { go.transform.SetPositionAndRotation(to, turn); return; } }
            if (!there) return;
            if ((wagonBody.position - to).sqrMagnitude > 1) { wagonBody.position = to; wagonBody.rotation = turn; }
            else { wagonBody.MovePosition(to); wagonBody.MoveRotation(turn); }
        }
        /// Whether a piece off that place falls into the cart now, and where the cart stands.
        bool Catches(int face, out Vector3 at)
        {
            at = default;
            if (!wagon || !rides || ride.Kind >= 2 || heap.Count >= CartHolds) return false;
            var p = wagon.localPosition; at = p + Vector3.up * .72f;
            return Mathf.Abs(p.z - 5.3f) < .01f && Mathf.Abs(p.x - FaceAt(face).x) <= .95f;
        }
        void Carting(double now, float t, float dt)
        {
            drift *= Mathf.Exp(-dt / .13f); rides = Riding(now, out float s, out float v); (rideS, rideV) = (s, v);
            foreach (string name in new[] { "Rails", parts.ContainsKey("Tip.tower") ? "Tip.none" : "Tip.stand", parts.ContainsKey("Tip.cradle") ? "Tip.none" : "Tip.arms", "Tip.tower", "Tip.cradle", "Tip.wheel", "Shelf" }) if (parts.TryGetValue(name, out var fixture) && fixture.gameObject.activeSelf != rides) fixture.gameObject.SetActive(rides);
            if (!wagon) return;
            if (wagon.gameObject.activeSelf != rides) wagon.gameObject.SetActive(rides);
            if (!rides) return;
            rail.At(s, out var at, out var way);
            float joint = Mathf.Abs(v) > .1f ? .004f * Mathf.Sin(s * 5.2f) * Mathf.Min(1, Mathf.Abs(v)) : 0;
            wagon.localPosition = new Vector3(at.x, joint, at.z); wagon.localRotation = Quaternion.Euler(joint * 60, Mathf.Atan2(-way.z, way.x) * Mathf.Rad2Deg, joint * 40);
            foreach (var w in wheels) w.localRotation = Quaternion.Euler(0, 0, -s / WheelRadius * Mathf.Rad2Deg);
            // The hoist: up to the eyes, over, a shake to the last crumb, and down again.
            float age = ride.Kind == 2 ? (float)((now - ride.From) / NativeCabaretClient.TickHz) : 99;
            // With somebody under the coal it hangs before the guard's eyes until he has looked; then it goes on as ever.
            float lifted = 1; if (ride.Kind == 4) { lifted = Mathf.SmoothStep(0, 1, (float)((now - ride.From) / NativeCabaretClient.TickHz) / .5f); age = ride.Until == 0 || now < ride.Until ? .34f : .34f + (float)((now - ride.Until) / NativeCabaretClient.TickHz); }
            float up = ride.Kind == 4 ? lifted * (1 - Mathf.SmoothStep(0, 1, (age - 2.05f) / .6f)) : age > 90 ? 0 : Mathf.SmoothStep(0, 1, (age - .04f) / .46f) * (1 - Mathf.SmoothStep(0, 1, (age - 2.05f) / .6f));
            float over = age > 90 ? 0 : Mathf.SmoothStep(0, 1, (age - .34f) / .46f) * (1 - Mathf.SmoothStep(0, 1, (age - 1.75f) / .5f));
            over += age > .8f && age < 1.7f ? .022f * Mathf.Sin(age * 52) * Mathf.Clamp01((1.7f - age) * 2) : 0;
            var swing = Quaternion.Euler(-TipOver * over, 0, 0); var lip = Lip + Vector3.up * (Lift * up);
            if (parts.ContainsKey("Tip.cradle")) { cradle.localPosition = lip; cradle.localRotation = swing; }
            else { cradle.localPosition = lip + swing * (new Vector3(2.70f, 1.12f, -2.42f) - Lip); cradle.localRotation = swing; }
            if (age < 90)
            {
                var rest = wagon.localPosition; var p = lip + swing * (rest - Lip);
                tub.localPosition = Quaternion.Inverse(wagon.localRotation) * (p - rest); tub.localRotation = Quaternion.Inverse(wagon.localRotation) * swing * wagon.localRotation;
            }
            else if (tub.localPosition != Vector3.zero) { tub.localPosition = Vector3.zero; tub.localRotation = Quaternion.identity; }
            if (pulley) pulley.localRotation = Quaternion.Euler(up * 400, 0, 0);
            // Two chains, straight down to the eyes on the axis it turns about.
            Stretch(chain, new Vector3(2.7f - .54f, 3.19f, -2.488f), new Vector3(2.7f - .54f, lip.y, -2.488f)); Stretch(chain3, new Vector3(2.7f + .54f, 3.19f, -2.488f), new Vector3(2.7f + .54f, lip.y, -2.488f));
            bool pulls = ride.Kind == 3; if (chain2.gameObject.activeSelf != pulls) chain2.gameObject.SetActive(pulls);
            if (pulls) Stretch(chain2, new Vector3(2.7f, .34f, -2.5f), wagon.localPosition + new Vector3(0, .26f, -.55f));
            Heap(jail["cart"][6] as JArray, age, t);
            Rolling(s, v, dt);
        }
        static void Stretch(Transform link, Vector3 a, Vector3 b)
        {
            var way = b - a; link.localPosition = (a + b) / 2; link.localScale = new Vector3(.028f, .028f, Mathf.Max(.01f, way.magnitude)); if (way.sqrMagnitude > 1e-5f) link.localRotation = Quaternion.LookRotation(way, Vector3.right);
        }
        static readonly Vector3[] Lies = { new Vector3(-.27f, .42f, .06f), new Vector3(.20f, .42f, -.07f), new Vector3(-.02f, .44f, .10f), new Vector3(-.22f, .62f, -.06f), new Vector3(.24f, .63f, .05f), new Vector3(.01f, .72f, -.02f), new Vector3(-.16f, .82f, .05f), new Vector3(.17f, .84f, -.04f) };
        void Heap(JArray load, float age, float t)
        {
            int have = load?.Count ?? 0;
            while (heap.Count < have)
            {
                int n = heap.Count; string kind = "Lump" + n % 3 + ".d" + (int)load[n]; if (!props.ContainsKey(kind)) kind = "Lump" + n % 3;
                var one = Thing(kind, tub); one.GetComponent<MeshRenderer>().sharedMaterial = LumpPaint((int)load[n]); one.localScale = Vector3.one * (.175f + .02f * (n * 7 % 3 - 1)); one.localRotation = Quaternion.Euler(n * 71, n * 133, n * 47);
                heap.Add(one); heaped.Add(t); lumpOf.Add(Mathf.Clamp((int)load[n], 0, Depths - 1));
            }
            // Over the lip the lumps leave the tub one after another.
            if (age < 90 && age > TipOff) for (int i = heap.Count - 1; i >= 0; i--) if (age > TipOff + .10f * (heap.Count - 1 - i)) Spill(i);
            if (age > 90 && heap.Count > have) for (int i = heap.Count - 1; i >= have; i--) { Destroy(heap[i].gameObject); heap.RemoveAt(i); heaped.RemoveAt(i); lumpOf.RemoveAt(i); }
            for (int i = 0; i < heap.Count; i++)
            {
                float k = Mathf.Clamp01((t - heaped[i]) / .16f), hop = t - heaped[i] - .16f;
                heap[i].localPosition = Lies[i % 8] + Vector3.up * (.45f * (1 - k * k) + (hop > 0 && hop < .2f ? .05f * Mathf.Sin(hop / .2f * Mathf.PI) : 0));
            }
            for (int i = pouring.Count - 1; i >= 0; i--)
            {
                var (one, from, way, since) = pouring[i]; float q = t - since;
                if (!one || q > .62f) { if (one) Destroy(one.gameObject); pouring.RemoveAt(i); continue; }
                one.localPosition = from + way * q + Vector3.down * (4.9f * q * q); one.Rotate(410 * Time.deltaTime, 260 * Time.deltaTime, 0, Space.Self);
            }
            // The stream itself, from the lip into the hopper, at the height of the eyes.
            if (age > TipOff - .05f && age < 1.85f && spilled + heap.Count > 0)
            {
                float full = Mathf.Clamp01(.35f + spilled / 7f), thick = Mathf.Clamp01((age - TipOff + .05f) / .12f) * Mathf.Clamp01((1.85f - age) / .55f) * full; var lip = Lip + Vector3.up * Lift;
                chipDepth = pouredDepth; stream += Time.deltaTime * 170 * thick;
                for (; stream > 1; stream--) Crumb(lip + new Vector3(UnityEngine.Random.Range(-.46f, .46f), UnityEngine.Random.Range(-.02f, .14f), UnityEngine.Random.Range(-.10f, .02f)), UnityEngine.Random.Range(.02f, .085f), new Vector3(UnityEngine.Random.Range(-.15f, .15f), UnityEngine.Random.Range(-.5f, .1f), UnityEngine.Random.Range(-1.15f, -.55f)));
                chipDepth = 0;
                if (UnityEngine.Random.value < Time.deltaTime * 46 * thick) Dust(V(plan["hopper"]["at"]) + new Vector3(0, 1.0f, .3f), Vector3.up * 1.0f + Vector3.forward * .25f, 1, .5f, .5f, Powder, .45f, 2.6f);
                if (UnityEngine.Random.value < Time.deltaTime * 9 * thick) { KickNear(lip, 1.5f, 7); Shaken(lip, .5f); Sway(lip, .05f); }
            }
        }
        float stream; int pouredDepth;
        /// The lumps' own paint: coal keeps dark in the lamplight, ice and gold shine by themselves.
        static Color LumpGlow(int depth) => depth switch { 0 => new Color(.30f, .30f, .33f), 1 => new Color(.55f, .55f, .60f), 2 => new Color(.72f, .77f, .84f), _ => new Color(.92f, .78f, .58f) };
        readonly Material[] lumpPaints = new Material[Depths];
        Material LumpPaint(int depth)
        {
            if (lumpPaints[depth]) return lumpPaints[depth];
            var paint = props.TryGetValue("Lump0.d" + depth, out var lump) ? lump.paint : props["Lump0"].paint;
            var m = new Material(paint) { name = "Lumps " + depth }; owned.Add(m);
            m.SetColor("_EmissionColor", LumpGlow(depth));
            return lumpPaints[depth] = m;
        }
        readonly List<(Transform, Vector3, Vector3, float)> pouring = new List<(Transform, Vector3, Vector3, float)>();
        void Spill(int i)
        {
            var one = heap[i]; pouredDepth = lumpOf[i]; lumpOf.RemoveAt(i); heap.RemoveAt(i); heaped.RemoveAt(i); one.SetParent(room, true); spilled++;
            one.localPosition = Lip + new Vector3(UnityEngine.Random.Range(-.3f, .3f), Lift + .12f, .02f); pouring.Add((one, one.localPosition, new Vector3(UnityEngine.Random.Range(-.2f, .2f), .25f, UnityEngine.Random.Range(-1.3f, -.8f)), Time.time));
        }
        /// The wheels are heard as they turn: slower and lower as it comes to a stand.
        void Rolling(float s, float v, float dt)
        {
            if (!rolling) return;
            float pace = Mathf.Abs(v);
            rolling.transform.localPosition = wagon.localPosition + Vector3.up * .2f;
            rolling.volume = Mathf.MoveTowards(rolling.volume, Mathf.Clamp01(pace / 1.6f) * .8f, dt * 4); rolling.pitch = Mathf.Clamp(pace / 1.7f, .55f, 1.6f);
            if (rolling.volume > .01f && !rolling.isPlaying) rolling.Play(); else if (rolling.volume <= .01f && rolling.isPlaying) rolling.Pause();
            if (pace > .3f && UnityEngine.Random.value < dt * pace * 3) Dust(wagon.localPosition + new Vector3(UnityEngine.Random.Range(-.4f, .4f), .06f, UnityEngine.Random.Range(-.3f, .3f)), Vector3.up * .15f, 1, .2f, .16f, Powder, .1f, 1.4f);
        }
    }
}
