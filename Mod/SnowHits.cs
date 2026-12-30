using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    // A snowball that hits somebody (2.25, RED: "when a snowball hits a player there is no effect that he was hit").
    // Before, the one hit got a few flakes floating in front of the eyes and a shake of 1.2 (silent when the burst had
    // already been drawn), and those who saw it a dusting of 19 particles: nobody could tell. Now, in the stock game's own
    // terms where it has them:
    // - the one hit: snow splatted on the screen from where it came (a face hit a big blob that holds for a blink and then
    //   slides off and melts away in about two seconds; a body hit a smaller splatter at that edge), the camera knocked a
    //   little away from it (on the stock CameraCrouchRotation, so the player's own "camera animation" setting scales it,
    //   as it does every stock camera move), the stock impact shakes, a thud of the body (the stock land sound) under the
    //   snow's own impact;
    // - the one hit, seen by everybody else: the stock hurt flash (its _ColorOverlay, in snow white instead of red, on the
    //   stock impact curve), the body jolted away from the blow and the eyes screwed up for a moment (the guest's own eye
    //   rig), a bigger burst whose crumbs fly on the way the ball went, and a patch of snow stuck where it hit that falls
    //   off after a few seconds (several when pelted);
    // - the thrower: all that at once, from its own simulation of the throw (Snowmen.EarlyBreak), by the server's own test
    //   (the ball within the body's capsule reach), and a hit sound of its own; if the server then says the ball caught
    //   nobody, the patch comes off again.
    // The server tells whom a ball caught with its puff (snow.rs: `hit`, and since 2.25 `by`, who threw it).
    [DefaultExecutionOrder(20000)]
    internal sealed class SnowHits : MonoBehaviour
    {
        static SnowHits instance;
        Material snow; SnowBurst burst; ParticleSystem flakes; Mesh[] domes; Texture2D[] splats; AudioClip pok; AudioSource pokVoice;
        Canvas canvas; RectTransform screen;
        /// For the checks: hits shown on oneself, on others, predicted by the thrower and taken back.
        internal static int Victims { get; private set; }
        internal static int Struck { get; private set; }
        /// Knock-downs by snow shown: this client's own (`Downs`), others' (`Felleds`).
        internal static int Downs { get; private set; }
        internal static int Felleds { get; private set; }
        internal static int Predicted { get; private set; }
        internal static int Retracted { get; private set; }
        internal static int Confirmed { get; private set; }
        internal static int Patches => instance ? instance.patches.Count : 0;
        internal static int Splats => instance ? instance.flying.Count : 0;
        static bool trace;

        internal static void Prepare(Transform parent, Material snowMaterial, SnowBurst burst, ParticleSystem flakes, List<UnityEngine.Object> owned)
        {
            var go = new GameObject("Snow hits"); go.transform.SetParent(parent, false);
            var self = go.AddComponent<SnowHits>(); self.snow = snowMaterial; self.burst = burst; self.flakes = flakes;
            trace = Environment.GetCommandLineArgs().Contains("--red-native-view-probe");
            self.domes = Enumerable.Range(0, 3).Select(i => Dome(i)).ToArray(); owned.AddRange(self.domes);
            self.splats = Enumerable.Range(0, 3).Select(i => Splat(i)).ToArray(); owned.AddRange(self.splats);
            self.pok = EventFoley.Effect("pok"); owned.Add(self.pok);
            self.pokVoice = go.AddMapSound(); self.pokVoice.playOnAwake = false; self.pokVoice.spatialBlend = 0; self.pokVoice.clip = self.pok;
            Debug.Log("[Starlight Cabaret] Snow hits: splats, patches and the thrower's hit sound ready");
        }

        static double Wall => (DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds;
        static void Trace(string what) { if (trace) Debug.Log("SNOWHIT " + what + " " + Wall.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)); }

        // ---- what the server said
        readonly List<(int actor, Vector3 at, float time, Patch patch)> guessed = new List<(int, Vector3, float, Patch)>();
        readonly Dictionary<int, float> victimSeen = new Dictionary<int, float>();

        /// A puff the server told of (`n` its number, `hit` whom it caught, `by` who threw it, 0 unknown).
        internal static void Told(int n, Vector3 at, float size, Vector3 v, JArray hit, int by, JArray down = null, JObject anchors = null)
        {
            var self = instance; if (!self) return;
            int me = CabaretNetwork.Actor; float now = Time.unscaledTime;
            var caught = hit == null ? new List<int>() : hit.Select(h => (int)h).ToList();
            // Those it knocked down (2.25: by chance, the server's word only): a heavier hit.
            var felled = down == null ? new HashSet<int>() : new HashSet<int>(down.Select(h => (int)h));
            Vector3? Anchor(int actor)
            {
                if (!(anchors?[actor.ToString()] is JArray a) || a.Count != 3) return null;
                return new Vector3((float)a[0], (float)a[1], (float)a[2]);
            }
            // Guesses of ours near this place that it does not bear out: taken back.
            for (int i = self.guessed.Count - 1; i >= 0; i--)
            {
                var g = self.guessed[i];
                if (now - g.time > 2.5f) { self.guessed.RemoveAt(i); continue; }
                if (Vector3.Distance(g.at, at) > 1.6f) continue;
                self.guessed.RemoveAt(i);
                if (caught.Remove(g.actor))
                {
                    Confirmed++; Trace("confirm " + g.actor);
                    var gg = NativeCabaretClient.FindGuest(g.actor);
                    // Replace the guessed mark without replaying sound, particles or flinch.
                    if (gg && Anchor(g.actor) is Vector3 local && self.bodies.TryGetValue(g.actor, out var body))
                    {
                        if (g.patch != null)
                        {
                            self.patches.Remove(g.patch);
                            if (g.patch.go) Destroy(g.patch.go);
                        }
                        self.Stick(g.actor, body, gg, at, size, v, local);
                    }
                    if (gg && felled.Contains(g.actor)) self.Felled(g.actor, gg, at, size, v);
                    continue;
                }
                Retracted++; Trace("retract " + g.actor); if (g.patch != null) g.patch.until = Mathf.Min(g.patch.until, now);
            }
            foreach (int actor in caught)
            {
                if (actor == me)
                {
                    if (self.victimSeen.TryGetValue(n, out _)) continue;
                    self.victimSeen[n] = now; foreach (var k in self.victimSeen.Where(p => now - p.Value > 10).Select(p => p.Key).ToList()) self.victimSeen.Remove(k);
                    var thrower = by != 0 && by != me ? NativeCabaretClient.FindGuest(by) : null; self.Victim(at, size, thrower ? thrower.position : (Vector3?)null, v, felled.Contains(me)); continue;
                }
                var guest = NativeCabaretClient.FindGuest(actor); if (!guest) continue;
                self.Hit(actor, guest, at, size, v, false, Anchor(actor));
                if (felled.Contains(actor)) self.Felled(actor, guest, at, size, v);
                if (by == me && by != 0) self.Pok(.8f);
            }
        }

        /// The thrower's own simulation of its ball, one step from `from` to `to` coming at `v`: whether it touched somebody
        /// as the server tests it (snow.rs: the path within the capsule's reach of the body's axis, flying at them faster than
        /// 2.5 m/s); `direct` when it met the body rather than grazed its edge. Their being struck shows at once.
        internal static bool Touch(Vector3 from, Vector3 to, Vector3 v, float r, out bool direct)
        {
            direct = false; var self = instance; if (!self || v.magnitude < 2.5f || !(NativeCabaretClient.World?["players"] is JArray players)) return false;
            int me = CabaretNetwork.Actor; int best = 0; float near = float.MaxValue; Transform bestGuest = null; Vector3 on = to;
            foreach (var p in players.OfType<JObject>())
            {
                int actor = (int?)p["actor"] ?? 0; if (actor == me || actor == 0 || p["seat"]?.Type == JTokenType.Integer || p["wing"]?.Type == JTokenType.Integer || (bool?)p["tumbling"] == true) continue;
                var guest = NativeCabaretClient.FindGuest(actor); if (!guest) continue;
                var toGuest = guest.position - from; toGuest.y = 0; if (Vector3.Dot(v, toGuest.normalized) < 2.5f) continue;
                float tall = (bool?)p["crouched"] == true ? 1f : 1.7f; var feet = guest.position;
                for (int k = 0; k <= 4; k++)
                {
                    var at = Vector3.Lerp(from, to, k / 4f); float y = Mathf.Clamp(at.y, feet.y + .2f, feet.y + tall - .2f);
                    float d = Vector3.Distance(at, new Vector3(feet.x, y, feet.z));
                    if (d < .2f + r + .06f && d < near) { near = d; best = actor; bestGuest = guest; on = at; }
                }
            }
            if (best == 0) return false;
            direct = near < .2f + r * .6f;
            Predicted++; Trace("touch " + best + (direct ? " direct" : " graze"));
            var patch = self.Hit(best, bestGuest, on, r, v, true);
            self.guessed.Add((best, on, Time.unscaledTime, patch));
            self.Pok(1);
            return true;
        }

        /// The thrower's own simulation broke one of its balls at `at`: whether it caught somebody, by the server's test.
        internal static bool Guess(Vector3 at, float size, Vector3 v)
        {
            var self = instance; if (!self || !(NativeCabaretClient.World?["players"] is JArray players)) return false;
            // (Already shown as it touched them, a step before it broke there.)
            if (self.guessed.Any(g => Time.unscaledTime - g.time < .5f && Vector3.Distance(g.at, at) < 1.2f)) return false;
            int me = CabaretNetwork.Actor; int best = 0; float near = float.MaxValue; Transform bestGuest = null;
            foreach (var p in players.OfType<JObject>())
            {
                int actor = (int?)p["actor"] ?? 0; if (actor == me || actor == 0 || p["seat"]?.Type == JTokenType.Integer || p["wing"]?.Type == JTokenType.Integer || (bool?)p["tumbling"] == true) continue;
                var guest = NativeCabaretClient.FindGuest(actor); if (!guest) continue;
                // The capsule the server tests (0.2 m round, 1.7 m tall, 1 m crouched) where the guest is drawn: feet at its spot.
                float tall = (bool?)p["crouched"] == true ? 1f : 1.7f; var feet = guest.position;
                float y = Mathf.Clamp(at.y, feet.y + .2f, feet.y + tall - .2f);
                float d = Vector3.Distance(at, new Vector3(feet.x, y, feet.z));
                // (Where it broke is a step past where it touched: the reach the server gives and a little more.)
                if (d < .2f + size + .06f + .12f && d < near) { near = d; best = actor; bestGuest = guest; }
            }
            if (best == 0) return false;
            Predicted++; Trace("guess " + best);
            var patch = self.Hit(best, bestGuest, at, size, v, true);
            self.guessed.Add((best, at, Time.unscaledTime, patch));
            self.Pok(1);
            return true;
        }

        // ---- the one hit, in their own eyes
        sealed class Flying { internal RawImage image; internal float born, life, hold; internal Vector2 at, drift; internal float scale, alpha, spin; }
        readonly List<Flying> flying = new List<Flying>();
        float kickAt = -10; Vector3 kick;

        void Victim(Vector3 at, float size, Vector3? thrower, Vector3 v, bool down = false)
        {
            var cam = Camera.main; if (!cam) return;
            Victims++; if (down) { Downs++; try { NativeCabaretClient.SnowFelled(); } catch (Exception) { } }
            var eye = cam.transform;
            // Where it came from: the thrower, if known (what the server tells as `v` is how the snow flew on after the blow).
            var came = thrower is Vector3 t ? t + Vector3.up * 1.4f - eye.position : v.sqrMagnitude > .01f ? -v : at - eye.position;
            came = came.normalized;
            if (came.sqrMagnitude < .01f) came = eye.forward;
            var from = eye.InverseTransformDirection(came);
            float toEye = Vector3.Distance(at, eye.position);
            bool face = eye.position.y - at.y < .4f && from.z > .2f;
            bool behind = from.z < -.35f && !face;
            Trace("victim " + (down ? "DOWN " : "") + (face ? "face" : behind ? "behind" : "body") + " dy " + (eye.position.y - at.y).ToString("F2") + " from " + from.ToString("F2"));
            EnsureCanvas();
            float h = Screen.height;
            if (face)
            {
                // One big blob a little to the side it came from, two smaller ones about it.
                var centre = new Vector2(from.x, from.y) * .18f * h;
                Splat(centre, h * Mathf.Lerp(.95f, 1.15f, Mathf.InverseLerp(.1f, .4f, size)), .97f, 2.4f, .25f);
                Splat(centre + new Vector2(UnityEngine.Random.Range(-.35f, .35f), UnityEngine.Random.Range(-.3f, .1f)) * h, h * .32f, .9f, 1.6f, .12f);
                Splat(centre + new Vector2(UnityEngine.Random.Range(-.45f, .45f), UnityEngine.Random.Range(-.35f, .25f)) * h, h * .22f, .85f, 1.3f, .1f);
            }
            else if (!behind)
            {
                // The edge it came from: low for the legs and body, at the side for the side.
                var side = new Vector2(from.x, Mathf.Min(from.y, -.2f)); if (side.sqrMagnitude < .01f) side = Vector2.down; side.Normalize();
                float low = Mathf.Clamp01((eye.position.y - at.y - .2f) / 1f);
                var edge = new Vector2(side.x * Screen.width * .3f, Mathf.Lerp(side.y * h * .2f, -h * .32f, low));
                Splat(edge, h * .55f, .93f, 1.8f, .15f);
                Splat(edge + new Vector2(UnityEngine.Random.Range(-.15f, .15f) * h, UnityEngine.Random.Range(.08f, .2f) * h), h * .26f, .9f, 1.5f, .1f);
                Splat(edge * .6f + new Vector2(UnityEngine.Random.Range(-.1f, .1f) * h, UnityEngine.Random.Range(-.05f, .1f) * h), h * .14f, .85f, 1.2f, .08f);
            }
            if (down)
            {
                // Knocked down (2.25): snow all over the screen for a moment, whichever way it came.
                Splat(new Vector2(from.x * .1f, .05f) * h, h * 1.5f, .98f, 2.2f, .45f);
                for (int i = 0; i < 4; i++) Splat(new Vector2(UnityEngine.Random.Range(-.6f, .6f) * Screen.width * .5f, UnityEngine.Random.Range(-.4f, .35f) * h), h * UnityEngine.Random.Range(.35f, .55f), .95f, 1.9f, .3f);
            }
            // Knocked away from it: head back for the face, turned away and rolled for the side (2.25: a bigger, slower kick,
            // legible; heavier still when it knocks one down).
            kick = new Vector3(face ? -10f : behind ? 6f : -4f, -Mathf.Sign(from.x) * (face ? 3f : 6f) * Mathf.Abs(from.x) * 1.5f, -Mathf.Sign(from.x) * (face ? 4.5f : 7f)) * Mathf.Lerp(.9f, 1.5f, Mathf.InverseLerp(.1f, .4f, size)) * (down ? 1.6f : 1f);
            kickAt = Time.unscaledTime;
            try
            {
                if (GameDirector.instance) { GameDirector.instance.CameraImpact.Shake(down ? 9f : face ? 5f : 3.5f, down ? .2f : .12f); GameDirector.instance.CameraShake.Shake(down ? 6f : face ? 3.5f : 2.5f, down ? .5f : .3f); }
            }
            catch (Exception) { }
            // The thud of a body hit (the stock land), the snow's own impact at the ear.
            try
            {
                var me = PlayerAvatar.instance; if (me && me.landSound != null) { me.landSound.Play(eye.position, down ? 2f : 1.2f); if (down) me.landSound.Play(eye.position + Vector3.down * .5f, 2f); }
            }
            catch (Exception) { }
            if (burst != null) burst.Sound(eye.position + came * .3f, down ? 3 : face ? 3 : 2, out _);
        }

        /// Another knocked down by the snow (2.25, the server's word): a bigger burst off them, a deeper thud, the white flash
        /// held longer. Their fall itself is the stock tumble the world tells.
        void Felled(int actor, Transform guest, Vector3 at, float size, Vector3 v)
        {
            Felleds++; Trace("felled at " + guest.position.ToString("F1"));
            var big = Mathf.Max(size * 2.2f, .3f);
            if (burst != null) { burst.Splash(at, v, big); burst.Sound(at, 3, out _); }
            Flakes(at, v, big); Flakes(at + Vector3.up * .3f, v * .5f, big);
            try { var me = PlayerAvatar.instance; if (me && me.landSound != null) me.landSound.Play(at, 1.6f); } catch (Exception) { }
            if (bodies.TryGetValue(actor, out var body)) body.flashAt = Time.unscaledTime + .25f;
        }

        void EnsureCanvas()
        {
            if (canvas) return;
            var go = new GameObject("Snow on the screen"); go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 40;
            screen = canvas.GetComponent<RectTransform>();
        }

        void Splat(Vector2 at, float size, float alpha, float life, float hold)
        {
            if (flying.Count > 9) { Destroy(flying[0].image.gameObject); flying.RemoveAt(0); }
            var go = new GameObject("Snow splat", typeof(RectTransform)); go.transform.SetParent(screen, false);
            var image = go.AddComponent<RawImage>(); image.texture = splats[UnityEngine.Random.Range(0, splats.Length)]; image.raycastTarget = false;
            var rect = image.rectTransform; rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f); rect.sizeDelta = new Vector2(size, size);
            flying.Add(new Flying { image = image, born = Time.unscaledTime, life = life * UnityEngine.Random.Range(.9f, 1.15f), hold = hold, at = at, drift = new Vector2(UnityEngine.Random.Range(-.03f, .03f), -UnityEngine.Random.Range(.18f, .3f)) * Screen.height, scale = 1, alpha = alpha, spin = UnityEngine.Random.Range(0, 360f) });
        }

        // ---- the one hit, in the eyes of the others
        sealed class Patch { internal GameObject go; internal float until, fallAt; internal Vector3 fall; internal int actor; }
        readonly List<Patch> patches = new List<Patch>();
        sealed class Body { internal Renderer[] renderers; internal float flashAt = -10, joltAt = -10; internal Vector3 joltAxis; internal float jolt; internal Transform rig; internal Quaternion written, applied = Quaternion.identity; }
        readonly Dictionary<int, Body> bodies = new Dictionary<int, Body>();
        static readonly AccessTools.FieldRef<NativeGuestView, Transform> Rig = AccessTools.FieldRefAccess<NativeGuestView, Transform>("rig");
        static readonly AccessTools.FieldRef<NativeGuestView, NativeGuestExpression> Face = AccessTools.FieldRefAccess<NativeGuestView, NativeGuestExpression>("expression");
        static readonly int Overlay = Shader.PropertyToID("_ColorOverlay"), OverlayAmount = Shader.PropertyToID("_ColorOverlayAmount");
        MaterialPropertyBlock flashBlock;

        Patch Hit(int actor, Transform guest, Vector3 at, float size, Vector3 v, bool predicted, Vector3? anchor = null)
        {
            Struck++; Trace("struck " + actor + (predicted ? " predicted" : ""));
            var view = guest.GetComponent<NativeGuestView>();
            if (!bodies.TryGetValue(actor, out var body)) { body = new Body(); bodies[actor] = body; }
            // (Read again at every hit: a guest's picture is made again when its outfit or the level changes.)
            var rig = view ? Rig(view) : null;
            if (rig != body.rig) { body.rig = rig; body.written = rig ? rig.localRotation : Quaternion.identity; body.applied = Quaternion.identity; }
            if (body.renderers != null) foreach (var r in body.renderers) if (r) { r.GetPropertyBlock(flashBlock); flashBlock.SetFloat(OverlayAmount, 0); r.SetPropertyBlock(flashBlock); }
            body.renderers = (rig ? rig : guest).GetComponentsInChildren<Renderer>(false).Where(r => !(r is ParticleSystemRenderer) && r.name != "Snow patch").ToArray();
            if (trace) Trace("body " + actor + " renderers " + body.renderers.Length + " overlay " + body.renderers.Count(r => r.sharedMaterial && r.sharedMaterial.HasProperty(OverlayAmount)) + " rig " + (rig ? rig.name : "-") + " at " + guest.position.ToString("F1"));
            float now = Time.unscaledTime; body.flashAt = now; body.joltAt = now;
            var way = v; way.y = 0; if (way.sqrMagnitude < .01f) way = guest.position - at; way.y = 0; way = way.sqrMagnitude > .0001f ? way.normalized : Vector3.forward;
            // Tipped away from the blow about the feet: the top goes the way the ball went.
            body.joltAxis = Vector3.Cross(Vector3.up, way); body.jolt = Mathf.Lerp(12f, 18f, Mathf.InverseLerp(.1f, .4f, size));
            try { if (view) Face(view)?.Flinch(now + .7f); } catch (Exception) { }
            if (burst != null) burst.Splash(at, v, size);
            Flakes(at, v, size);
            // The body's own thud where it was hit (the stock land sound), under the snow's.
            try { var me = PlayerAvatar.instance; if (me && me.landSound != null) me.landSound.Play(at, .9f); } catch (Exception) { }
            return Stick(actor, body, guest, at, size, v, anchor);
        }

        /// Bright flakes off the one hit (the unlit puff of Snowmen, which shows at night): a ring out of the body and a spray
        /// carried on the way the ball went.
        void Flakes(Vector3 at, Vector3 v, float size)
        {
            if (!flakes) return;
            var on = v.sqrMagnitude > 1 ? Vector3.ClampMagnitude(v, 14) : Vector3.zero;
            for (int i = 0; i < 44; i++)
            {
                var way = UnityEngine.Random.onUnitSphere; way.y = Mathf.Abs(way.y) * .8f + .15f;
                flakes.Emit(new ParticleSystem.EmitParams { position = at + way * UnityEngine.Random.Range(.05f, .25f), velocity = way * UnityEngine.Random.Range(1f, 3.2f) + on * UnityEngine.Random.Range(.05f, .3f), startSize = UnityEngine.Random.Range(.06f, .2f + size * .4f), startLifetime = UnityEngine.Random.Range(.5f, 1.1f) }, 1);
            }
        }

        Patch Stick(int actor, Body body, Transform guest, Vector3 at, float size, Vector3 velocity, Vector3? anchor)
        {
            // Rebase the contact on the rendered guest, independent of snapshot latency.
            if (anchor.HasValue) at = guest.TransformPoint(anchor.Value);
            // The puff reports the ball centre. It can already be well inside
            // the guest, where Bounds.ClosestPoint would just return that centre.
            // Work in each moving part's own frame so a turned arm still fits.
            Renderer best = null; float near = float.MaxValue; Vector3 on = at;
            Renderer jaw = null, eye = null;
            foreach (var r in body.renderers)
            {
                if (!r || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy ||
                    r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) continue;
                // Pupils scale with expressions and lids disappear after the flinch.
                // Let the solid head carry the snow through both animations.
                if ((r.name == "mesh_eye_l" || r.name == "mesh_eye_r") &&
                    (!eye || (at - r.bounds.center).sqrMagnitude < (at - eye.bounds.center).sqrMagnitude)) eye = r;
                if (r.name.StartsWith("mesh_eye") || r.name.StartsWith("mesh_pupil")) continue;
                if (r.name == "mesh_head_bot_sphere") jaw = r;
                var p = r.transform.TransformPoint(r.localBounds.ClosestPoint(r.transform.InverseTransformPoint(at)));
                float d = (p - at).sqrMagnitude;
                if (d < near) { near = d; best = r; on = p; }
            }
            if (!best || near > 1f) return null;
            // The top half swings up when talking. A hit in the mouth gap
            // should stay on the round lower rim when it opens or closes.
            bool lip = false;
            if (jaw)
            {
                var b = jaw.localBounds;
                var p = jaw.transform.InverseTransformPoint(at) - b.center;
                // A costume can span both sides of the face. Its bounds
                // include the empty space between headphones or hair.
                bool mouth = Mathf.Abs(p.x) <= b.extents.x && p.z <= b.extents.z + size + .12f;
                // The standing rigs share the same mouth band above the feet.
                // Decide from the collision pose before a speaking upper head
                // can win the nearest-renderer test on just one peer.
                bool standing = anchor.HasValue && anchor.Value.y >= 1.30f;
                if (standing)
                {
                    var contact = anchor.Value;
                    lip = contact.y <= 1.42f && Mathf.Abs(contact.x) <= b.extents.x &&
                        contact.z > 0 && contact.z <= b.extents.z + size + .12f;
                }
                else
                    lip = (mouth || best == jaw || best.name == "mesh_head_top") &&
                        p.z > 0 && p.y >= b.extents.y - .045f &&
                        (best == jaw || p.y <= b.extents.y + .04f);
                if (lip)
                {
                    on = at;
                    best = jaw;
                }
            }
            var mine = patches.Where(p => p.actor == actor).ToList();
            if (mine.Count >= 4) mine[0].until = Mathf.Min(mine[0].until, Time.unscaledTime);
            if (patches.Count >= 24) patches[0].until = Mathf.Min(patches[0].until, Time.unscaledTime);
            // Server puffs can carry the velocity *after* the collision. A
            // rebound must not put the patch on the far side of the avatar.
            var side = Vector3.ProjectOnPlane(at - guest.position, Vector3.up);
            var incoming = velocity.sqrMagnitude > .01f ? -velocity.normalized : side.normalized;
            if (side.sqrMagnitude > .01f && Vector3.Dot(incoming, side) < 0) incoming = side.normalized;
            if (incoming == Vector3.zero) incoming = guest.forward;
            var normal = at - best.bounds.center;
            normal.y *= .5f;
            if (normal.sqrMagnitude < .0025f) normal = incoming;
            normal.Normalize();
            // Project an embedded hit back out to the incoming face. Preserve
            // the height and lateral offset instead of centring every hit.
            var part = best.transform;
            var bounds = best.localBounds;
            if (!lip && bounds.Contains(part.InverseTransformPoint(at)))
            {
                var outward = part.InverseTransformVector(incoming).normalized;
                var ray = new Ray(part.InverseTransformPoint(at) + outward * (bounds.size.magnitude + .01f), -outward);
                if (bounds.IntersectRay(ray, out float distance))
                {
                    on = part.TransformPoint(ray.GetPoint(distance));
                    normal = incoming;
                }
            }
            // The stock meshes aren't CPU-readable. Their boxes locate the
            // moving part, but the corners sit in empty space. Fit the mark
            // to its round section in local space, including the head cap.
            float width = Mathf.Lerp(.21f, .3f, Mathf.InverseLerp(.1f, .4f, size));
            float height = width * .88f, depth = width * .21f;
            Vector3? rim = null;
            var up = part.up;
            bool arm = part.name.StartsWith("mesh_arm_"), leg = part.name.StartsWith("mesh_leg_");
            bool head = part.name == "mesh_head_top";
            if (arm || leg || best == jaw || head || part.name.StartsWith("mesh_body_"))
            {
                var axis = arm ? Vector3.right * Mathf.Sign(bounds.center.x) : Vector3.up;
                var point = part.InverseTransformPoint(on) - bounds.center;
                float half = arm ? bounds.extents.x : bounds.extents.y;
                float radius = arm ? bounds.extents.z : bounds.extents.x;
                float along = Mathf.Clamp(Vector3.Dot(point, axis), -half, half);
                if (arm || leg)
                {
                    // The arm's local X points from shoulder to hand. The
                    // leg's local Y runs the other way, from foot to hip.
                    along = Mathf.Clamp(along, -half + .045f, half - .045f);
                    float taper = Mathf.InverseLerp(-half + radius, half, arm ? along : -along);
                    radius = Mathf.Lerp(radius, .012f, taper);
                    width = Mathf.Min(width, radius * 1.7f);
                    height = Mathf.Min(height, width * 1.55f);
                    depth = Mathf.Min(depth, radius * .65f);
                }
                else if (best == jaw)
                {
                    // Stay below the opening so the upper half can swing clear.
                    height = .095f;
                    width = Mathf.Min(width, .19f);
                    depth = .033f;
                    along = Mathf.Min(along, half - height * .5f);
                }
                var radial = Vector3.ProjectOnPlane(point, axis);
                // Use the same bearing regardless of stride or speech pose.
                bool anchoredRim = lip && anchor.HasValue && anchor.Value.z > 0;
                if (anchoredRim)
                {
                    radial = Vector3.ProjectOnPlane(anchor.Value, Vector3.up);
                    along = half - height * .5f;
                }
                if (head)
                {
                    float cap = half - radius;
                    radial.y = Mathf.Max(0, along - cap);
                    along = Mathf.Clamp(along, -half + .075f, cap);
                }
                if (radial.sqrMagnitude < .000001f) radial = Vector3.forward;
                normal = part.TransformDirection(radial.normalized);
                var surface = bounds.center + axis * along + radial.normalized * radius;
                if (anchoredRim) rim = surface;
                on = part.TransformPoint(surface);
                up = part.TransformDirection(axis);
                // The eye bulges past the head. Seat a direct hit on its
                // surface but keep the patch parented to the stable head.
                if (head && eye)
                {
                    var offset = at - eye.bounds.center;
                    float eyeRadius = eye.localBounds.extents.x * Mathf.Abs(eye.transform.lossyScale.x);
                    if (offset.magnitude - eyeRadius < Vector3.Distance(at, on) && Vector3.Dot(offset, part.forward) > 0)
                    {
                        normal = offset.normalized;
                        on = eye.bounds.center + normal * eyeRadius;
                        width = height = Mathf.Min(width, eyeRadius * 1.65f);
                        depth = width * .24f;
                    }
                }
            }
            if (Mathf.Abs(Vector3.Dot(normal, up)) > .99f) up = part.forward;
            var go = new GameObject("Snow patch"); go.transform.SetParent(best.transform, true);
            if (rim.HasValue) go.transform.localPosition = rim.Value;
            else go.transform.position = on;
            go.transform.rotation = Quaternion.LookRotation(normal, up);
            var lossy = part.lossyScale; float s = Mathf.Max(.0001f, (Mathf.Abs(lossy.x) + Mathf.Abs(lossy.y) + Mathf.Abs(lossy.z)) / 3);
            go.transform.localScale = new Vector3(width, height, depth) / s;
            go.AddComponent<MeshFilter>().sharedMesh = domes[UnityEngine.Random.Range(0, domes.Length)];
            var draw = go.AddComponent<MeshRenderer>(); draw.sharedMaterial = snow;
            draw.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var patch = new Patch { go = go, until = Time.unscaledTime + UnityEngine.Random.Range(4.5f, 6.5f), actor = actor };
            patches.Add(patch); return patch;
        }

        // ---- the thrower's hit sound
        void Pok(float loud)
        {
            if (!pokVoice) return;
            pokVoice.pitch = UnityEngine.Random.Range(.95f, 1.08f); pokVoice.volume = .55f * loud;
            pokVoice.PlayOneShot(pok);
        }

        void Awake() { instance = this; Victims = Struck = Downs = Felleds = Predicted = Retracted = Confirmed = 0; flashBlock = new MaterialPropertyBlock(); }
        void OnDestroy() { if (instance == this) instance = null; foreach (var p in patches) if (p.go) Destroy(p.go); if (canvas) Destroy(canvas.gameObject); }

        void LateUpdate()
        {
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            // The splats: hold for a blink, then slide down, spread a little and melt away.
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                var f = flying[i]; float age = now - f.born;
                if (!f.image || age > f.life) { if (f.image) Destroy(f.image.gameObject); flying.RemoveAt(i); continue; }
                float on = Mathf.Clamp01(age / .05f), after = Mathf.Max(0, age - f.hold) / Mathf.Max(.01f, f.life - f.hold);
                // Thick for the hold, then quickly thin enough to see through (no longer blinding past a blink), then gone.
                float a = f.alpha * on * (age < f.hold ? 1 : Mathf.Lerp(.62f, 0, Mathf.Pow(after, 1.3f)));
                f.image.color = new Color(.93f, .95f, 1f, a);
                var rect = f.image.rectTransform;
                rect.anchoredPosition = f.at + f.drift * (after * after * 1.6f + after * .4f);
                float grow = 1 + .08f * Mathf.Min(age / .12f, 1) + .1f * after;
                rect.localScale = new Vector3(grow, grow * (1 + .25f * after), 1); rect.localEulerAngles = new Vector3(0, 0, f.spin);
            }
            // The kick of the camera: quick out, eased back in about a third of a second (the stock camera's own settings scale it).
            float k = now - kickAt;
            if (k < .6f && CameraCrouchRotation.instance)
            {
                float curve = k < .05f ? k / .05f : Mathf.Exp(-(k - .05f) * 6.5f) * Mathf.Cos((k - .05f) * 7f);
                float scale = CameraAnimation();
                var t = CameraCrouchRotation.instance.transform; t.localRotation = t.localRotation * Quaternion.Euler(kick * curve * scale);
            }
            // Those hit: the flash, the jolt.
            foreach (var pair in bodies)
            {
                var b = pair.Value;
                float fa = now - b.flashAt;
                if (b.renderers != null && fa < .6f)
                {
                    float amount = fa >= .6f ? 0 : fa < .12f ? .95f : Curve((fa - .12f) / .48f) * .95f;
                    foreach (var r in b.renderers)
                    {
                        if (!r) continue; r.GetPropertyBlock(flashBlock);
                        flashBlock.SetColor(Overlay, new Color(.9f, .95f, 1f)); flashBlock.SetFloat(OverlayAmount, amount); r.SetPropertyBlock(flashBlock);
                    }
                    if (fa >= .6f) { foreach (var r in b.renderers) if (r) { r.GetPropertyBlock(flashBlock); flashBlock.SetFloat(OverlayAmount, 0); r.SetPropertyBlock(flashBlock); } b.flashAt = -10; }
                }
                if (b.rig)
                {
                    // (Whatever else turned the rig since we last did is kept; only our own turn is taken off.)
                    var current = b.rig.localRotation;
                    var plain = current == b.written ? Quaternion.Inverse(b.applied) * current : current;
                    float ja = now - b.joltAt;
                    var turn = ja < .7f ? Quaternion.AngleAxis(b.jolt * (ja < .06f ? ja / .06f : Mathf.Exp(-(ja - .06f) * 5f) * Mathf.Cos((ja - .06f) * 9f)), b.rig.parent ? b.rig.parent.InverseTransformDirection(b.joltAxis) : b.joltAxis) : Quaternion.identity;
                    b.applied = turn; b.written = turn * plain; b.rig.localRotation = b.written;
                }
            }
            // The patches: stuck a few seconds, then they come off and fall, shrinking, and are gone.
            for (int i = patches.Count - 1; i >= 0; i--)
            {
                var p = patches[i];
                if (!p.go) { patches.RemoveAt(i); continue; }
                if (now < p.until) continue;
                if (p.fallAt == 0) { p.fallAt = now; p.go.transform.SetParent(transform, true); p.fall = new Vector3(UnityEngine.Random.Range(-.3f, .3f), .4f, UnityEngine.Random.Range(-.3f, .3f)); }
                float fall = now - p.fallAt; p.fall += Vector3.down * 9.81f * dt;
                p.go.transform.position += p.fall * dt; p.go.transform.localScale *= Mathf.Pow(.25f, dt);
                if (fall > .7f) { Destroy(p.go); patches.RemoveAt(i); }
            }
        }

        static readonly System.Reflection.FieldInfo Animation = AccessTools.Field(typeof(GameplayManager), "cameraAnimation");
        /// The player's own setting for how much the camera moves (the stock camera's moves are all scaled by it).
        static float CameraAnimation() { try { return GameplayManager.instance && Animation != null ? Convert.ToSingle(Animation.GetValue(GameplayManager.instance)) : 1; } catch (Exception) { return 1; } }
        static float Curve(float t)
        {
            try { var c = AssetManager.instance ? AssetManager.instance.animationCurveImpact : null; if (c != null) return Mathf.Clamp01(c.Evaluate(t)); } catch (Exception) { }
            return 1 - t;
        }

        // ---- made here
        /// A splat of snow seen from inside: lumpy, thick in the middle, thin and broken at the edge, flecks about it.
        internal static object SplatPixels(int seed)
        {
            const int n = 128; var random = new System.Random(4711 + seed * 101);
            float R() => (float)random.NextDouble();
            var blobs = new List<Vector3>(); blobs.Add(new Vector3(.5f, .52f, .24f));
            for (int i = 0; i < 9; i++) { float a = R() * Mathf.PI * 2, d = .08f + R() * .2f; blobs.Add(new Vector3(.5f + Mathf.Cos(a) * d, .5f + Mathf.Sin(a) * d, .06f + R() * .12f)); }
            for (int i = 0; i < 14; i++) { float a = R() * Mathf.PI * 2, d = .3f + R() * .17f; blobs.Add(new Vector3(.5f + Mathf.Cos(a) * d, .5f + Mathf.Sin(a) * d, .012f + R() * .025f)); }
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + .5f) / n, v = (y + .5f) / n, field = 0;
                    foreach (var b in blobs) { float dx = u - b.x, dy = v - b.y; field = Mathf.Max(field, 1 - Mathf.Sqrt(dx * dx + dy * dy) / b.z); }
                    float grain = Mathf.PerlinNoise(u * 18 + seed * 7, v * 18) * .5f + Mathf.PerlinNoise(u * 45, v * 45 + seed * 3) * .5f;
                    float edge = field + (grain - .5f) * .35f;
                    float alpha = Mathf.SmoothStep(0, 1, Mathf.Clamp01(edge * 4f));
                    // Denser in the middle, bluish where thin, a few grey flecks of grit.
                    float shade = Mathf.Lerp(.78f, 1f, Mathf.Clamp01(field * 2.2f)) * (grain > .78f ? .86f : 1);
                    pixels[y * n + x] = new Color(shade * .95f, shade * .97f, Mathf.Min(1, shade * 1.02f), alpha * Mathf.Lerp(.8f, 1f, Mathf.Clamp01(field * 3)));
                }
            return pixels;
        }
        static Texture2D Splat(int seed)
        {
            const int n = 128; var pixels = HallPixels.Take<Color32[]>("splat" + seed, () => SplatPixels(seed));
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Snow splat " + seed, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            t.SetPixels32(pixels); t.Apply(false, true); return t;
        }

        // A single closed patch. The scalloped rim sinks into the curved
        // surface, so there are no disconnected crumbs hanging in the air.
        static Mesh Dome(int seed)
        {
            var random = new System.Random(77 + seed * 13); float R() => (float)random.NextDouble();
            const int sides = 40;
            var v = new List<Vector3> { Vector3.forward };
            var t = new List<int>();
            float phase = R() * 2 * Mathf.PI;
            for (int i = 0; i < sides; i++)
            {
                float a = i * 2 * Mathf.PI / sides;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                float lobe = .035f * Mathf.Sin(3 * a + phase) + .026f * Mathf.Sin(7 * a - phase) + .04f * (R() - .5f);
                v.Add(dir * (.22f + lobe * .4f) + Vector3.forward * (.82f + R() * .11f));
                v.Add(dir * (.38f + lobe * .65f) + Vector3.forward * (.41f + R() * .18f));
                v.Add(dir * (.46f + lobe) - Vector3.forward * .12f);
                v.Add(dir * (.41f + lobe) - Vector3.forward * .77f);
            }
            int back = v.Count;
            v.Add(Vector3.back * .9f);
            for (int i = 0; i < sides; i++)
            {
                int a = 1 + i * 4, b = 1 + (i + 1) % sides * 4;
                t.AddRange(new[] { 0, a, b, back, b + 3, a + 3 });
                for (int j = 0; j < 3; j++, a++, b++)
                    t.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
            }
            var m = new Mesh { name = "Snow patch " + seed }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        /// The thrower's hit: a short soft "pok" (a packed ball on a body), not the snow's crunch on the ground.

    }
    /// The host's snow fight (2.25), for the host desk: how likely a snow hit knocks somebody down. 0 off (never),
    /// 1 mild (x0.5), 2 normal (as an evening begins), 3 wild (x2). Level is -1 when the world has no such setting
    /// (a 2.24 world): hide the row then. Set asks the world through the host's quest command (the Luxon adapter
    /// forwards `quest`); the world takes it from the host only and keeps it over a restart; the new level comes back
    /// in the state (snow.fight) like everything else.
    internal static class SnowFight
    {
        internal static readonly string[] Words = { L.T("выкл"), L.T("мягко"), L.T("обычно"), L.T("жёстко") };
        internal static int Level => NativeCabaretClient.Active && (NativeCabaretClient.World?["snow"] as JObject)?["fight"] is JValue v && v.Type == JTokenType.Integer ? (int)v : -1;
        internal static void Set(int level)
        {
            if (level < 0 || level > 3 || Level < 0) return;
            NativeCabaretClient.QuestAction(new JObject { { "action", "quest" }, { "command", new JObject { { "do", "snow_fight" }, { "level", level } } } });
        }
    }
}
