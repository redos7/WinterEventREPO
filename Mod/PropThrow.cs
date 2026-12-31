using System;
using System.Linq;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    // Throwing what one holds (2.18). With a prop in the hand (the game's own grab, NativeProps) the use key is a
    // throw: pressed, it gathers strength for a second; let go, the thing is thrown the way one looks. How fast it
    // goes is the server's to say (Server/src/props.rs: light things far, heavy ones barely); the client only says
    // how long the key was held. While it gathers, the game's own pieces show it: the grab beam crackles as it does
    // when it overcharges (PhysGrabBeam.OverrideBeamEffect), and a copy of the overcharge ring round the crosshair
    // (OverchargeRoundBarUI) fills. A cup is a sip on a tap and a throw when held (CabaretDrinks.Use).
    [DefaultExecutionOrder(15520)]
    internal sealed class PropThrow : MonoBehaviour
    {
        /// How long the key is held for the strongest throw.
        const float Full = 1f;
        internal enum Gesture { None, Tap, Gathering, Thrown }
        static PropThrow instance;
        static readonly AccessTools.FieldRef<PhysGrabber, PhysGrabObject> Grabbed = AccessTools.FieldRefAccess<PhysGrabber, PhysGrabObject>("grabbedPhysGrabObject");
        static readonly AccessTools.FieldRef<SpringFloat, float> Kick = AccessTools.FieldRefAccess<SpringFloat, float>("springVelocity");
        static readonly AccessTools.FieldRef<WorldSpaceUIParent, CanvasGroup> HudFade = AccessTools.FieldRefAccess<WorldSpaceUIParent, CanvasGroup>("canvasGroup");
        // The gold of the cabaret's own lamps: the stock overcharge colour says danger, this is play.
        static readonly Color Gold = new Color(1f, .78f, .34f);
        float pressedAt = -1, charge; int prop = -1, gatherFrame = -10, lastFrame = -10; bool wasDown, full;
        GameObject ring; Image bar, back; Transform scaled; CanvasGroup fade; AnimationCurve fill, vibrance; readonly SpringFloat scale = new SpringFloat { speed = 40, damping = .5f }; float nextTry; int tries;
        AudioClip whoosh;

        /// For the checks: the use key as a check holds it down (null: the keyboard), and what was thrown last and how hard.
        internal static bool? Holding = null;
        internal static float Strength => instance ? instance.charge : 0;
        internal static float LastStrength { get; private set; } = -1;
        internal static int Throws { get; private set; }
        internal static bool RingShown => instance && instance.bar && instance.bar.enabled && instance.scaled.localScale.x > .5f;
        /// Whether the server takes throws (a 2.17 server does not: there the key does what it did).
        internal static bool Available => NativeCabaretClient.Active && NativeCabaretClient.Implements("throw");

        void Awake() { instance = this; Throws = 0; LastStrength = -1; }
        void OnDestroy() { if (instance == this) instance = null; if (ring) Destroy(ring); if (whoosh) Destroy(whoosh); }

        /// Whether the use key is down, on either of the game's input paths.
        internal static bool Down(bool input,KeyCode key)
        {
            var kb=UnityEngine.InputSystem.Keyboard.current;
            return input&&!WorldKeys.Typing&&(Holding??(Pad.KeyHeld(key)||kb!=null&&Enum.TryParse(key.ToString(),out UnityEngine.InputSystem.Key k)&&k!=UnityEngine.InputSystem.Key.None&&kb[k].isPressed));
        }
        /// The key means something else for as long as it is held (one drinks): nothing is gathered, and letting go throws nothing.
        internal static void Leave(){if(!instance)return;instance.Cancel();instance.wasDown=false;}
        /// The use key while something is in the hand, once a frame. A press shorter than `grace` is a tap (a sip,
        /// for a cup); held longer, it gathers a throw, and letting go throws.
        internal static Gesture Hand(bool input, KeyCode key, float grace)
        {
            var self = instance; if (!self) return Gesture.None;
            // (Frames the key was not looked at, a menu open or a teleport home, end whatever was being gathered.)
            if (Time.frameCount - self.lastFrame > 1) self.Cancel();
            self.lastFrame = Time.frameCount;
            // (The key on either of the game's input paths, as QuestConsole reads its keys: the legacy one and the input
            // system's keyboard, which the stand's probe presses through.)
            var kb = UnityEngine.InputSystem.Keyboard.current;
            bool keyDown = Pad.KeyHeld(key) || kb != null && Enum.TryParse(key.ToString(), out UnityEngine.InputSystem.Key k) && k != UnityEngine.InputSystem.Key.None && kb[k].isPressed;
            int hand = NativeProps.InHand; bool down = input && !WorldKeys.Typing && (Holding ?? keyDown);
            bool pressed = down && !self.wasDown; self.wasDown = down;
            if (hand < 0 || !input || !Available || EveningDevice.Open) { self.Cancel(); return Gesture.None; }   // (E turns the device's page then)
            // (A quest room's button or hidden thing in reach has the key: QuestRooms says so in the prompt a frame on.)
            if (pressed && QuestRooms.PromptFrame >= Time.frameCount - 1) { self.Cancel(); return Gesture.None; }
            if (pressed) { self.pressedAt = Time.unscaledTime; self.prop = hand; self.full = false; self.charge = 0; }
            if (self.pressedAt < 0 || self.prop != hand) { self.Cancel(); return Gesture.None; }
            float held = Time.unscaledTime - self.pressedAt;
            if (down)
            {
                if (held < grace) return Gesture.None;
                self.charge = Mathf.Clamp01((held - grace) / Full); self.Gather();
                return Gesture.Gathering;
            }
            float strength = self.charge; self.Cancel();
            if (held < grace) return Gesture.Tap;
            self.Throw(strength);
            return Gesture.Thrown;
        }
        /// Whatever is in the hand that is not a cup: the prompt, and the key.
        internal static bool Use(bool input, KeyCode key, out string hint)
        {
            hint = ""; if (!instance) return false;
            // In the mine a tap may mean something else: a bite of gingerbread, a lump laid on the box for the dice.
            string tap = Prison.TapInHand(); var gesture = Hand(input, key, tap != null ? .25f : 0);
            if (gesture == Gesture.Tap && tap != null) Prison.Tap();
            if (!input || NativeProps.InHand < 0 || !Available) return false;
            hint = gesture == Gesture.Gathering ? Gathering(key) : (tap != null ? key + tap + "   •   " : "") + L.T("Держать ") + key + L.T("   Бросить");
            return true;
        }
        internal static string Gathering(KeyCode key) => L.T("Отпустите ") + key + "   " + (instance && instance.full ? L.T("Бросить изо всех сил") : L.T("Бросить"));
        /// The same ring and strain for what is no prop (GoodsKeys.cs); 0: let go.
        internal static void Strain(float charge) { var self = instance; if (!self) return; self.charge = charge; if (charge > 0) self.Gather(); else self.full = false; }
        void Cancel() { pressedAt = -1; prop = -1; charge = 0; }

        // ---- gathering: the beam strains and the ring fills
        void Gather()
        {
            gatherFrame = Time.frameCount;
            var grabber = PhysGrabber.instance; var beam = grabber ? (grabber.physGrabBeam ? grabber.physGrabBeam.GetComponent<PhysGrabBeam>() : grabber.physGrabBeamComponent) : null;
            if (beam) beam.OverrideBeamEffect(Gold, .12f + .5f * charge);
            if (charge >= 1 && !full)
            {
                full = true; Kick(scale) = 90;
                try { if (GameDirector.instance && GameDirector.instance.CameraShake) GameDirector.instance.CameraShake.Shake(.6f, .15f); } catch (Exception) { }
            }
        }
        void LateUpdate()
        {
            bool gathering = gatherFrame >= Time.frameCount - 1;
            // (Made as soon as there is a level with throws in it: looked for at the first press, the search through the
            // scene stopped the game for a third of a second just as the key went down.)
            if (!ring && tries < 10 && Time.unscaledTime >= nextTry && Available && LevelGenerator.Instance && LevelGenerator.Instance.Generated) Ring();
            if (!ring) return;
            if (gathering)
            {
                if (!bar.enabled) { Kick(scale) = 50; bar.enabled = back.enabled = true; bar.fillAmount = 0; }
                float swell = vibrance != null && vibrance.length > 0 ? vibrance.Evaluate(charge) : charge;
                float s = SemiFunc.SpringFloatGet(scale, 1 + swell * .25f); scaled.localScale = Vector3.one * Mathf.Max(0, s);
                float to = fill != null && fill.length > 0 ? fill.Evaluate(charge) : charge;
                bar.fillAmount = Mathf.MoveTowards(bar.fillAmount, to, Time.deltaTime * 4f);
                bar.color = Color.Lerp(Gold * new Color(1, 1, 1, .8f), new Color(1f, .93f, .74f), full ? Mathf.PingPong(Time.unscaledTime * 4f, 1f) : 0);
            }
            else if (bar.enabled)
            {
                float s = SemiFunc.SpringFloatGet(scale, 0); scaled.localScale = Vector3.one * Mathf.Max(0, s);
                if (s <= .01f) { bar.enabled = back.enabled = false; scaled.localScale = Vector3.zero; }
            }
            try { if (fade && WorldSpaceUIParent.instance && HudFade(WorldSpaceUIParent.instance)) fade.alpha = HudFade(WorldSpaceUIParent.instance).alpha; } catch (Exception) { }
        }
        // The game's overcharge ring round the crosshair, copied once and driven from here (the stock one is the
        // grabber's and shows its overcharge, which the cabaret never has).
        void Ring()
        {
            tries++; nextTry = Time.unscaledTime + 2;
            try
            {
                var stock = FindFirstObjectByType<OverchargeRoundBarUI>(FindObjectsInactive.Include);
                if (!stock || !stock.roundBar || !stock.roundBarObject) { if (tries >= 10) Debug.LogWarning("[Starlight Cabaret] Throw strength ring unavailable: the game has no overcharge ring here"); return; }
                ring = Instantiate(stock.gameObject, stock.transform.parent, false); ring.name = "Throw strength";
                var copy = ring.GetComponent<OverchargeRoundBarUI>();
                bar = copy.roundBar; back = copy.roundBarBG; scaled = copy.roundBarObject.transform; fill = copy.ringFillCurve; vibrance = copy.colorVibranceCurve;
                if (copy.overchargeWarningIcon) copy.overchargeWarningIcon.enabled = false;
                DestroyImmediate(copy);
                // (Should the overcharge figure have come along, it is not this ring's to show.)
                foreach (var figure in ring.GetComponentsInChildren<OverchargeUI>(true)) { var text = figure.GetComponent<TMPro.TextMeshProUGUI>(); DestroyImmediate(figure); if (text) text.text = ""; }
                Debug.Log("[Starlight Cabaret] Throw ring: " + string.Join(", ", ring.GetComponentsInChildren<Transform>(true).Select(t => t.name + "[" + string.Join(" ", t.GetComponents<Component>().Select(c => c ? c.GetType().Name : "?")) + "]")));
                fade = ring.GetComponent<CanvasGroup>();
                bar.color = Gold; bar.fillAmount = 0; bar.enabled = false; if (back) back.enabled = false; else back = bar;
                scaled.localScale = Vector3.zero; ring.SetActive(true);
                Debug.Log("[Starlight Cabaret] Throw: the strength shows on a copy of the game's overcharge ring (" + stock.transform.parent.name + ", active " + ring.activeInHierarchy + ")");
            }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Throw strength ring unavailable: " + e.GetType().Name + " " + e.Message); if (ring) Destroy(ring); ring = null; tries = 10; }
        }

        // ---- the throw
        void Throw(float strength)
        {
            // A throw while sharing just lets go of my end. Do not predict a flight or
            // play a launch cue while another player's beam is still attached.
            if (NativeProps.Shared(NativeProps.InHand))
            {
                if (PhysGrabber.instance && PhysGrabber.instance.grabbed) PhysGrabber.instance.ReleaseObject(-1, .3f);
                return;
            }
            LastStrength = strength; Throws++;
            float yaw=NativeCabaretClient.InputYaw,pitch=NativeCabaretClient.InputPitch;
            NativeCabaretClient.ThrowProp(strength,NativeProps.InHand,yaw,pitch);
            // This player's own picture of the thing (NativeProps runs the prop in hand here) leaves the hand as the server
            // sends it: the way the inputs look, at the pace props.rs gives a thing of its mass for this strength (throw_pace:
            // 14 m/s for the lightest, by (0.3/mass)^0.75, a quarter of it for a tap), the thrower's own pace on top (at most
            // 5 m/s). Told before the grabber lets go, so that NativeProps takes the let-go for the throw and sends no
            // prop_release after it (the server has let go already and would answer not_holding).
            float mass = NativeProps.HeldMass;
            if (mass > 0)
            {
                float arm = 14f * Mathf.Pow(.3f / Mathf.Max(mass, .3f), .75f), pace = arm * (.25f + .75f * Mathf.Clamp01((float)Math.Round(strength, 3)));
                var way = Quaternion.Euler(pitch,yaw,0) * Vector3.forward;
                // (props.rs throw_velocity: the run on top no faster than the arm could send that thing at full strength.)
                NativeProps.Thrown(way * pace + Vector3.ClampMagnitude(NativeCabaretClient.OwnVelocity, Mathf.Min(5f, arm)));
            }
            else NativeProps.Thrown(Vector3.zero); // The hand may still be resuming after a shared carry.
            var grabber = PhysGrabber.instance; Vector3 from = grabber ? grabber.physGrabPointPullerPosition : Vector3.zero;
            if (grabber && grabber.grabbed)
            {
                // A mouse button still held would take it straight back out of the air: the thing is not to be had
                // again for a moment, the hand is free for anything else a little sooner. (NativeProps then tells the
                // server the hold has ended; the throw has ended it already, or, refused, it is let go as ever.)
                var held = Grabbed(grabber); if (held) held.OverrideGrabDisable(1.2f);
                FestiveShop.LetCup(); grabber.OverrideGrab(null, 0); // (a cup out of the bag is held by itself: FestiveGifts.cs)
                grabber.ReleaseObject(-1, .3f);
            }
            try { if (GameDirector.instance && GameDirector.instance.CameraImpact) GameDirector.instance.CameraImpact.Shake(.5f + strength * 1.5f, .08f); } catch (Exception) { }
            Swish(from, strength);
        }
        // The air it goes through: a short rush of noise, brighter and louder the harder the throw.
        void Swish(Vector3 at, float strength)
        {
            try
            {
                if (!whoosh) whoosh = EventFoley.Effect("swish");
                var voice = new GameObject("Throw swish").AddMapSound(); voice.transform.SetParent(transform, true); voice.transform.position = at;
                voice.clip = whoosh; voice.spatialBlend = .6f; voice.minDistance = 1.5f; voice.maxDistance = 14; voice.rolloffMode = AudioRolloffMode.Linear;
                voice.volume = .18f + .4f * strength; voice.pitch = .85f + .45f * strength;
                voice.Play(); Destroy(voice.gameObject, whoosh.length + .2f);
            }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Throw swish: " + e.GetType().Name + " " + e.Message); }
        }
    }
}
