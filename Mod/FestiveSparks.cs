using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    // Sparklers without limits: the world tells of every one that burns out of a bag ("sparks": one in each hand, the others
    // stuck in the snow or put down), however many there are. The nearest are drawn in full as ever; the others, and all of
    // them past a few dozen, share one pool of sparks and one of glowing ends, thinner with distance and with number. None
    // is ever left out: a far one is a glowing point that throws a few sparks.
    internal sealed partial class FestiveShop
    {
        /// The world has no limits on them. An older world lights them at a flame only, one a guest; it says so by saying nothing.
        internal static bool FreeSparklers => NativeCabaretClient.Implements("free_sparklers");
        internal static int SparksDrawn, SparksFull;
        const int FullSparks = 22, SparkVoices = 10, WandsFar = 90;
        sealed class Spark
        {
            internal ulong Id, Start, Until; internal int Actor, Hand, Seen; internal Vector3 Foot, Up;
            internal Slot Slot; internal GameObject Wand; internal float Carry, Glow, Far, Heat = -1; internal Vector3 Tip; internal bool Shown, HasTip, StickDue;
        }
        readonly Dictionary<ulong, Spark> sparks = new();
        readonly List<Spark> nearest = new();
        readonly List<ulong> spent = new();
        readonly Stack<GameObject> wands = new();
        ParticleSystem farRays, farGlow; float rankAt; int wandsOut; JArray lastTold;

        // What each guest has in the hand out of the bag, and which burn in whose hands: read once for every state the world
        // sends (a hall of sixty with a hundred in their hands asked for it all anew every frame).
        readonly Dictionary<int, int> heldOf = new(); JObject heldFrom;
        readonly Dictionary<int, List<Spark>> handsOf = new();
        int HeldBy(int actor)
        {
            if (GoodsStage.Active) return GoodsStage.Has(actor).Hand?.Kind ?? -1; var state = NativeCabaretClient.Festive;
            if (!ReferenceEquals(state, heldFrom))
            {
                heldFrom = state; heldOf.Clear();
                if (state?["bags"] is JArray bags) foreach (var b in bags) heldOf[(int)b["actor"]] = Held(b);
            }
            return heldOf.TryGetValue(actor, out int kind) ? kind : -1;
        }
        void SortHands()
        {
            foreach (var hand in handsOf.Values) hand.Clear();
            foreach (var s in sparks.Values)
            {
                if (s.Hand == 0) continue;
                if (!handsOf.TryGetValue(s.Actor, out var hand)) handsOf[s.Actor] = hand = new List<Spark>();
                hand.Add(s);
            }
        }
        /// Which hand a burning one is drawn in, and how far it is fanned out from another there.
        bool SparkPose(Spark s, out Vector3 grip, out Quaternion turn)
        {
            bool own = s.Actor == CabaretNetwork.Actor;
            bool busy = HeldBy(s.Actor) >= 0 || own && (NativeProps.InHand >= 0 || PhysGrabber.instance && PhysGrabber.instance.grabbed);
            bool right = s.Hand == 2 && !busy; int before = 0;
            foreach (var o in handsOf[s.Actor]) if (o.Id < s.Id && (o.Hand == 2 && !busy) == right) before++;
            if (!(right ? TryHandPose(s.Actor, out grip, out turn) : LeftHandPose(s.Actor, out grip, out turn))) return false;
            if (before > 0) turn *= Quaternion.Euler(before * 7, 0, (before % 2 == 0 ? 1 : -1) * 14 * ((before + 1) / 2) * (right ? 1 : -1));
            return true;
        }

        void SparkFrame(JArray told, ulong tick, bool entering)
        {
            int frame = Time.frameCount;
            // (The same list stays until the world sends another: read once.)
            bool news = entering || !ReferenceEquals(told, lastTold); lastTold = told;
            if (news && told != null)
                foreach (var t in told)
                {
                    if (t is not JArray a || a.Count < 5) continue;
                    ulong id = (ulong)a[0], start = (ulong)a[2], until = start + (ulong)a[3];
                    if (until <= tick) continue;
                    bool fresh = !sparks.TryGetValue(id, out var s);
                    if (fresh)
                    {
                        sparks[id] = s = new Spark { Id = id, Actor = (int)a[1], Start = start, Until = until };
                        rankAt = 0;
                    }
                    s.Seen = frame; s.Until = until; int hand = (int)a[4]; // (Its time may be cut while it burns: Passives.cs.)
                    if (hand == 0 && a.Count >= 11 && (s.Hand != 0 || fresh))
                    {
                        s.Foot = new Vector3((int)a[5], (int)a[6], (int)a[7]) * .01f; s.Up = new Vector3((int)a[8], (int)a[9], (int)a[10]).normalized;
                        if (s.Up.y < .5f) s.Foot += Vector3.up * .012f;
                    }
                    s.Hand = hand;
                    if (fresh && !(entering && tick > start) && tick - start < NativeCabaretClient.TickHz * .5f && sounded.Add(id)) s.Glow = -1; // it has just caught: heard and seen to
                }
            spent.Clear();
            foreach (var pair in sparks) if (news && pair.Value.Seen != frame || pair.Value.Until <= tick) spent.Add(pair.Key);
            foreach (ulong id in spent) { Drop(sparks[id]); sparks.Remove(id); }
            if (news || spent.Count > 0) SortHands();
            SparksDrawn = sparks.Count; SparksFull = 0;
            if (sparks.Count == 0) { while (wands.Count > 0) Destroy(wands.Pop()); wandsOut = 0; return; }

            var eye = Camera.main ? Camera.main.transform : null; var from = eye ? eye.position : Vector3.zero;
            foreach (var s in sparks.Values)
            {
                float burn = Mathf.Clamp01((tick >= s.Start ? tick - s.Start : 0) / (float)(s.Until - s.Start)), height = Mathf.Lerp(.316f, .117f, burn);
                Vector3 grip; Quaternion turn; s.Shown = true;
                if (s.Hand == 0) { grip = s.Foot; turn = Quaternion.FromToRotation(Vector3.up, s.Up); }
                else if (!SparkPose(s, out grip, out turn)) { s.Shown = false; if (s.Slot != null) Drop(s); if (s.Wand) s.Wand.SetActive(false); continue; }
                s.Tip = grip + turn * Vector3.up * height; s.Far = (s.Tip - from).magnitude;
                if (s.Slot != null) { s.Slot.Root.transform.SetPositionAndRotation(grip, turn); continue; }
                // A stick as long as a hand is not made out from across the hall.
                bool stick = s.Far < 13;
                if (stick && !s.Wand && s.StickDue) { s.Wand = wands.Count > 0 ? wands.Pop() : art.Model(1, transform); wandsOut++; s.Heat = -1; }
                else if (!stick && s.Far > 14 && s.Wand) PutBack(s);
                if (!s.Wand) continue;
                if (!s.Wand.activeSelf) s.Wand.SetActive(true);
                s.Wand.transform.SetPositionAndRotation(grip, turn);
                if (Mathf.Abs(height - s.Heat) > .004f) { art.SparkHeat(s.Wand, height, true); s.Heat = height; }
            }
            if (Time.unscaledTime >= rankAt)
            {
                rankAt = Time.unscaledTime + .3f; nearest.Clear();
                foreach (var s in sparks.Values) if (s.Shown) nearest.Add(s);
                float Rank(Spark s) => s.Far - (s.Slot != null ? 1 : 0) + (eye && Vector3.Dot(s.Tip - from, eye.forward) < -.3f ? 8 : 0);
                nearest.Sort((a, b) => Rank(a).CompareTo(Rank(b)));
                for (int i = FullSparks; i < nearest.Count; i++) if (nearest[i].Slot != null) Drop(nearest[i]);
                for (int i = 0; i < nearest.Count && i < FullSparks; i++)
                {
                    var s = nearest[i]; if (s.Slot != null) continue;
                    if (s.Wand) PutBack(s);
                    Full(s, tick, i);
                }
                // The nearest crackle, whichever they are by now, and the nearest have their sticks if there are not enough for all.
                int sticks = 0;
                for (int i = 0; i < nearest.Count; i++)
                {
                    var s = nearest[i];
                    if (s.Slot != null) { if (i < SparkVoices) Voice(s.Slot, tick); else if (i >= SparkVoices + 2) s.Slot.Voiced = false; }
                    else if ((s.StickDue = s.Far < (s.Wand ? 14 : 13) && sticks < WandsFar)) sticks++;
                    else if (s.Wand) PutBack(s);
                }
            }
            foreach (var s in sparks.Values) if (s.Slot != null) SparksFull++;
            int light = sparks.Count - SparksFull; if (light <= 0) return;
            if (!farRays)
            {
                farRays = FestiveEffects.Layer(transform, "Sparks of a crowd", 1800); farGlow = FestiveEffects.Layer(transform, "Glowing ends of a crowd", 900);
                effects.PrepareCrowd(farRays, farGlow);
            }
            // About as many sparks in all, whether forty share them or three hundred.
            float each = Mathf.Min(34, 2600f / light), dt = Mathf.Min(Time.deltaTime, .1f);
            foreach (var s in sparks.Values)
            {
                if (s.Slot != null || !s.Shown) continue;
                float near = Mathf.Lerp(1, .3f, Mathf.InverseLerp(6, 34, s.Far)), left = Mathf.Clamp01((s.Until - tick) / (NativeCabaretClient.TickHz * .7f));
                s.Carry += dt * each * near * left; s.Glow = Mathf.Max(s.Glow, 0) + dt * 13;
                while (s.Carry >= 1) { s.Carry--; effects.CrowdSpark(farRays, s.Tip, s.Far); }
                if (s.Glow >= 1) { s.Glow %= 1; effects.CrowdGlow(farGlow, s.Tip, left, s.Far); }
            }
        }
        void Full(Spark s, ulong tick, int rank)
        {
            var slot = slots.Find(v => !v.Root.activeSelf);
            if (slot == null) { if (slots.Count >= SlotCeiling) return; slots.Add(slot = MakeSlot(slots.Count)); }
            slot.Id = s.Id; slot.Actor = s.Actor; slot.Kind = 1; slot.Start = s.Start; slot.Until = s.Until; slot.Physical = -1; slot.Spark = s; s.Slot = slot;
            slot.Burn.Reset(s.Id);
            slot.Prop.SetActive(true); slot.Core.gameObject.SetActive(true); slot.Root.SetActive(true);
            slot.Root.transform.position = s.Tip; slot.Sound.transform.position = s.Tip;
            effects.Prepare(slot.Fx, slot.Accent, 1);
            slot.Voiced = rank < SparkVoices; slot.Gain = 1;
            StartSound(slot, s.Glow < 0, tick, slot.Voiced); s.Glow = 0;
        }
        /// One that was too far in the crowd to be heard when it was lit crackles as soon as it is among the nearest.
        void Voice(Slot slot, ulong tick)
        {
            slot.Voiced = true;
            if (!slot.Sound.isPlaying) { slot.Gain = 0; StartSound(slot, false, tick); }
        }
        void Drop(Spark s)
        {
            if (s.Slot != null) { var slot = s.Slot; s.Slot = null; if (slot.Spark == s) Release(slot); }
            if (s.Wand) PutBack(s);
        }
        void PutBack(Spark s) { art.SparkHeat(s.Wand, 0, false); s.Wand.SetActive(false); wands.Push(s.Wand); s.Wand = null; wandsOut--; }
        void ClearSparks()
        {
            foreach (var s in sparks.Values) Drop(s);
            sparks.Clear(); SparksDrawn = SparksFull = 0; lastTold = null;
            if (farRays) farRays.Clear(); if (farGlow) farGlow.Clear();
        }
        /// A bagged sparkler's burning end near a point (anybody's).
        bool SparkNear(Vector3 at, float reach) { foreach (var s in sparks.Values) if (s.Shown && (s.Tip - at).magnitude < reach) return true; return false; }
        bool OwnSparkInHand { get { foreach (var s in sparks.Values) if (s.Actor == CabaretNetwork.Actor && s.Hand != 0) return true; return false; } }
        internal static bool OwnSpark => shop && FreeSparklers && shop.OwnSparkInHand;
        void PlantSpark()
        {
            requestAt = Time.unscaledTime; nextKey = Time.unscaledTime + .25f;
            NativeCabaretClient.FestiveAction("festive_use", 1, "plant");
        }
    }

    internal sealed partial class FestiveEffects
    {
        internal void PrepareCrowd(ParticleSystem rays, ParticleSystem glow)
        {
            Dress(rays, Ink.Ember, SparkGravity, 0);
            var r = rays.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = sparkRay; r.SetActiveVertexStreams(SparkStreams);
            r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 1.9f; r.velocityScale = .075f;
            var fade = rays.colorOverLifetime; fade.color = Cooling;
            Dress(glow, Ink.Glint, 0, 0);
            var g = glow.GetComponent<ParticleSystemRenderer>(); g.SetActiveVertexStreams(SparkStreams); g.sharedMaterial = sparkCore;
        }
        internal void PrepareSmoke(ParticleSystem smoke) { Dress(smoke, Ink.Steam, -.012f, .05f); }
        internal void PopperPuff(ParticleSystem smoke, Vector3 at, Vector3 up, float room)
        {
            for (int i = 0; i < 12; i++)
                Emit(smoke, at + Random.insideUnitSphere * .02f, (up * R(.35f, 1.5f) + Random.insideUnitSphere * .28f) * Mathf.Min(1, room), new Color(.86f, .85f, .88f, R(.26f, .46f)), R(.08f, .19f), R(.8f, 1.7f), R(-60, 60));
        }
        internal void CrowdSpark(ParticleSystem rays, Vector3 tip, float far) =>
            Emit(rays, tip, Random.onUnitSphere * R(.6f, 2.3f) + Vector3.up * .13f, Random.value < .76f ? Color.white : (Color)Ivory, R(.007f, .012f) * (1 + far * .03f), R(.13f, .30f));
        internal void CrowdGlow(ParticleSystem glow, Vector3 tip, float left, float far) =>
            Emit(glow, tip, Vector3.zero, Color.Lerp(Amber, Color.white, left), Mathf.Lerp(.05f, .122f, left) * R(.93f, 1.08f) * (1 + far * .012f), .11f);
    }
}
