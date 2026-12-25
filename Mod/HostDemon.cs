using System;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    /// The demon (HostSuits.cs). Leather wings on four fingers that snap open in a jump and close like an umbrella, a heavy tail
    /// on eight points with a mass at its end, a crown of fire that leans against the movement, lava whose light wanders.
    /// Shapes: Authoring/HostSuitShader/Assets/Demon.cginc; the cape hangs on the common chains (HostChains.cs).
    internal sealed class HostDemon : HostSuitPart
    {
        const int Points = 8, Past = 32; const float Late = .060f;
        static int Id(string n) => Shader.PropertyToID(n);
        static readonly int FanId = Id("_DFan"), BendId = Id("_DBend"), ArmId = Id("_DArm"), SkinId = Id("_DSkin"), SId = Id("_DS"), EId = Id("_DE"), WId = Id("_DW"), KneeId = Id("_DKnee"), TailId = Id("_DTail"), TailUpId = Id("_DTailUp"), RestId = Id("_DRest"), RestUpId = Id("_DRestUp"),
            LavaId = Id("_DLava"), FireId = Id("_DFire"), Fire2Id = Id("_DFire2"), GainId = Id("_GlowGain"), ThroughId = Id("_ThroughTint"), SheenId = Id("_SheenTint");
        /// Closed: how far each finger goes about the wrist and about its second joint, standing and seated.
        static readonly Vector4 Shut = new(-1.15f, -.93f, -.71f, -.48f), ShutBend = new(-.10f, -.06f, 0, .04f), SeatBend = new(-2.96f, -2.95f, -2.99f, -3.06f), Wide = new(.30f, .17f, .05f, -.06f), WideBend = new(.16f, .12f, .08f, .04f);

        // What the model says of itself.
        readonly Vector4[] rest = new Vector4[Points], restUp = new Vector4[Points], knee = new Vector4[6]; Vector4 S, E, W; Vector3 crown; readonly bool good;

        float near, asked, fold, folding, open, opening, stroke, flight, still, speak, lean, leaning, nextTwitch, twitch = 9, hot, flare, bright = 1, sweep, sweeping, sat, lain; bool aloft, begun;
        readonly float[] fans = new float[Past]; float fanTime; int fanAt;
        Transform head; readonly Transform[] legs = new Transform[2]; Vector3 fire, fireSpeed; Quaternion headWas; HostEmbers trail;

        internal HostDemon(int kind)
        {
            var model = HostSuits.Model(kind);
            try
            {
                var o = JObject.Parse(model.Words); Vector4 V(JToken t) => new((float)t[0], (float)t[1], (float)t[2], 0); Vector4 B(JToken t) { var v = V(t); v.y -= .876f; return v; }
                for (int i = 0; i < Points; i++) { rest[i] = B(o["tail"][i]); restUp[i] = V(o["tailUp"][i]); }
                S = B(o["wing"][0]); E = B(o["wing"][1]); W = B(o["wing"][2]); for (int i = 0; i < 6; i++) knee[i] = B(o["knees"][i]);
                var h = model.Rest["Cosmetic Parent - Head Top"]; crown = Quaternion.Inverse(h.Turn) * ((Vector3)V(o["crown"]) - h.At); good = true;
            }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] demon: " + e.Message); }
            Wear(model.Lit, "StarlightCabaret/HostDemon"); Wear(model.Clear, "StarlightCabaret/HostDemonFire");
            // The same for everybody who wears him: told once.
            if (!good || !model.Lit) return; var m = model.Lit;
            m.SetVector(SId, S); m.SetVector(EId, E); m.SetVector(WId, W); m.SetVectorArray(KneeId, knee); m.SetVectorArray(RestId, rest); m.SetVectorArray(RestUpId, restUp); m.SetVector(SheenId, new Vector4(.85f, .40f, .42f, 1));
        }
        static void Wear(Material m, string shader) { if (!m || m.shader && m.shader.name == shader) return; var s = FestiveShaders.Find(shader, null); if (s) m.shader = s; }

        internal override void Hidden() { begun = false; if (trail) trail.Clear(); }
        internal override void Gone() { if (trail) Object.Destroy(trail.gameObject); }
        static void Spring(ref float at, ref float speed, float to, float stiff, float damp, float h) { speed += ((to - at) * stiff - speed * damp) * h; at += speed * h; }
        static float Ease(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }

        internal override void Tick(HostSuitDrive d, float dt, MaterialPropertyBlock block)
        {
            if (!good) return;
            bool first = !begun;
            if (first)
            {
                begun = true; Array.Clear(fans, 0, Past); open = opening = folding = lean = leaning = sweep = sweeping = flare = 0; fire = fireSpeed = default; aloft = false; nextTwitch = 3 + d.Clock % 5;
                if (!head) foreach (var bone in d.Body.GetComponentsInChildren<Transform>(true)) { if (bone.name == "Cosmetic Parent - Head Top") head = bone; else if (bone.name == "Cosmetic Parent - Leg Left") legs[0] = bone; else if (bone.name == "Cosmetic Parent - Leg Right") legs[1] = bone; }
                if (head) headWas = head.rotation;
            }
            if (Time.unscaledTime > asked) { asked = Time.unscaledTime + .2f; near = d.Shown ? 0 : HostRoom.Taken(d, 1.06f, .62f); }
            bool speaking = d.Guest && d.Guest.Speaking, hides = PartyGame.Playing; speak = Mathf.MoveTowards(speak, speaking ? 1 : 0, dt * (speaking ? 8 : 2f));
            bright = Mathf.MoveTowards(bright, hides ? .10f : 1, dt * 2);

            // Up from the ground: they snap open and stand; when the feet are down they close, the fingers first.
            if (d.Up > 2.2f && !aloft && !d.Gathered) { aloft = true; stroke = 1; flight = still = 0; }
            bool landed = false;
            if (aloft) { flight += dt; still = Mathf.Abs(d.Up) < .8f ? still + dt : 0; if (still > .13f && flight > .25f || d.Gathered || flight > 6) { aloft = false; landed = !d.Gathered; } }
            stroke = Mathf.MoveTowards(stroke, 0, dt / .42f); if (landed) flare = 1; flare = Mathf.MoveTowards(flare, 0, dt / 1.3f);
            float to = aloft ? 1 : 0, run = Mathf.Clamp01((d.Along - 1.0f) / 4f), fall = aloft ? Mathf.Clamp01(-d.Up / 5) : 0;
            // Sitting and lying come and go by themselves: getting up is no crack of the whip.
            bool upright = Vector3.Dot(d.transform.up, d.Body.up) > .7f; float a = d.Gathered && upright ? 1 : 0, l = d.Gathered && !upright ? 1 : 0; sat = d.Fresh || first ? a : Mathf.MoveTowards(sat, a, dt * 2.2f); lain = d.Fresh || first ? l : Mathf.MoveTowards(lain, l, dt * 3.2f); float seated = sat * sat * (3 - 2 * sat);
            // Standing for a while: a finger or two twitch, as a bat's do.
            nextTwitch -= dt * (d.Along < .4f && !aloft && fold < .3f ? 1 : 0); if (nextTwitch < 0) { nextTwitch = 5 + 9 * Mathf.PerlinNoise(d.Clock * 2.7f, .3f); twitch = 0; } twitch += dt;
            float jerk = twitch < .42f ? Mathf.Sin(twitch / .42f * Mathf.PI) : 0;

            float spin = d.Fresh ? 0 : Mathf.Clamp(d.Spin, -7, 7), most = Mathf.Max(near, d.Gathered ? 1 : 0);
            for (float left = Mathf.Min(dt, .1f); left > 0; left -= .01f)
            {
                float h = Mathf.Min(left, .01f);
                // Hard open with a jolt at the end; slower shut.
                Spring(ref open, ref opening, to, to > open ? 430 : 46, to > open ? 21 : 10.5f, h); Spring(ref fold, ref folding, most, most > fold ? 34 : 26, most > fold ? 11 : 9.5f, h);
                Spring(ref lean, ref leaning, -spin * .070f, 60, 8, h); Spring(ref sweep, ref sweeping, run * (1 - to), 40, 9, h);
                fanTime += h; if (fanTime >= Late / 8) { fanTime = 0; fanAt = (fanAt + 1) % Past; fans[fanAt] = open; }
            }
            if (d.Fresh || first) { fold = most; folding = 0; }
            open = Mathf.Clamp(open, -.15f, 1.18f); float f = Mathf.Clamp01(fold), free = 1 - f, t = d.Clock; float Fan(int ago) => fans[(fanAt - ago + Past) % Past];

            float breath = Mathf.Sin(t * 1.15f), slow = Mathf.Sin(t * .47f + 1), beat = Mathf.Sin(Mathf.Clamp01(1 - stroke) * Mathf.PI * 2) * stroke, buffet = Mathf.Sin(t * 13) * fall;
            float fingers = Ease(0, .62f, f), elbow = Ease(.14f, .86f, f), shoulder = Ease(.28f, 1, f);
            Vector4 fan = Shut * fingers, bend = (ShutBend + (SeatBend - ShutBend) * seated) * fingers;
            for (int i = 0; i < 4; i++)
            {
                float late = Fan(2 + (3 - i) * 5);
                fan[i] += (Wide[i] * late + .020f * Mathf.Sin(t * 1.15f - .5f * i) - sweep * (.34f - .07f * i) + .10f * jerk * Mathf.Sin(twitch * 30 - i * 1.7f) * (i < 2 ? 1 : .4f)) * (1 - fingers);
                bend[i] += (WideBend[i] * late - .10f * sweep + .015f * slow + .018f * buffet * (i & 1)) * (1 - fingers);
            }
            block.SetVector(FanId, fan); block.SetVector(BendId, bend);
            // Upper arm, forearm, forward or back, behind a turn.
            float arm = Mathf.Lerp((.030f * breath + .26f * open - .46f * beat + .05f * buffet) * free, -1.00f, shoulder), fore = Mathf.Lerp((.025f * breath + .16f * Fan(3) - .16f * beat - .10f * sweep) * free, 1.55f, elbow);
            float about = (-.030f * breath - .40f * sweep + .16f * open + .34f * beat - .03f * speak * Mathf.Sin(t * 7)) * free + shoulder * Mathf.Lerp(.02f, .50f, seated);
            block.SetVector(ArmId, new Vector4(arm, fore, about, Mathf.Clamp(lean, -.45f, .45f) * free));
            var here = d.transform.InverseTransformDirection(d.Velocity);
            block.SetVector(SkinId, new Vector4(Mathf.Clamp(-here.z * .016f + here.y * .010f, -.12f, .10f) * free, (.006f + .018f * run + .022f * fall) * free, .050f * fingers, .030f * jerk * free));
           

            Tail(d, dt, first, f, seated); block.SetVectorArray(TailId, told); block.SetVectorArray(TailUpId, broad);
            hot = Mathf.MoveTowards(hot, Mathf.Max(run * .5f, Mathf.Clamp01(open)), dt * 1.8f);
            block.SetVector(GainId, Vector4.one * (1.22f * (1 + .22f * hot + .10f * speak))); block.SetVector(LavaId, new Vector4(flare * flare * .9f * (hides ? 0 : 1), bright, .55f, 0)); block.SetVector(ThroughId, new Vector4(.55f * bright, .10f * bright, .03f * bright, 0));
            Crown(d, dt, block); Leave(d, dt, landed, hides);
        }

        // ---- the crown: it leans away from where the head goes, and flares while he speaks
        void Crown(HostSuitDrive d, float dt, MaterialPropertyBlock block)
        {
            if (head)
            {
                var turned = head.rotation * Quaternion.Inverse(headWas); headWas = head.rotation; turned.ToAngleAxis(out float deg, out var axis); if (deg > 180) deg -= 360;
                var back = Quaternion.Inverse(head.rotation); var whirl = d.Fresh || dt <= 0 || float.IsNaN(axis.x) || float.IsInfinity(axis.x) ? Vector3.zero : back * axis * Mathf.Clamp(deg * Mathf.Deg2Rad / dt, -9, 9);
                var v = back * d.Velocity; var wants = Vector3.ClampMagnitude(new Vector3(-v.x * .052f - whirl.z * .02f, Mathf.Clamp(-v.y * .03f, -.10f, .07f), -v.z * .052f + whirl.x * .02f), .24f);
                for (float left = Mathf.Min(dt, .1f); left > 0; left -= .01f) { float h = Mathf.Min(left, .01f); fireSpeed += ((wants - fire) * 70 - fireSpeed * 9) * h; fire += fireSpeed * h; }
                fire = Vector3.ClampMagnitude(fire, .28f);
            }
            float t = d.Clock, talk = speak * (.75f + .25f * Mathf.Sin(t * 11) * Mathf.Sin(t * 6.1f)), gust = Mathf.Clamp01(d.Along / 5);
            block.SetVector(FireId, new Vector4(fire.x, fire.y, fire.z, (1 + .34f * talk + .16f * flare - .14f * gust) * Mathf.Lerp(.45f, 1, bright))); block.SetVector(Fire2Id, new Vector4(bright * (1 + .18f * talk + .15f * flare), gust, 0, 0));
        }

        // ---- the tail. It lives beside the feet and not in the world, as the chains do: only the pace, its changes and the turning reach it.
        readonly Vector3[] now = new Vector3[Points], was = new Vector3[Points], speed = new Vector3[Points], aim = new Vector3[Points]; readonly Vector4[] told = new Vector4[Points], broad = new Vector4[Points];
        Vector3 first_, pace, middle; Quaternion turned; float stride; readonly Vector3[] hip = new Vector3[2], shin = new Vector3[2];
        static readonly Vector3[] seat = { new(0, -.135f, -.295f), new(-.170f, -.205f, -.330f), new(-.345f, -.245f, -.190f), new(-.375f, -.250f, .040f), new(-.350f, -.330f, .280f), new(-.250f, -.560f, .430f), new(-.040f, -.700f, .480f), new(.170f, -.640f, .455f) };
        static readonly Vector3[] flat = { new(0, -.131f, -.300f), new(-.01f, -.330f, -.370f), new(-.03f, -.520f, -.390f), new(-.08f, -.700f, -.390f), new(-.15f, -.870f, -.380f), new(-.24f, -1.03f, -.370f), new(-.36f, -1.17f, -.360f), new(-.50f, -1.28f, -.350f) };

        void Tail(HostSuitDrive d, float dt, bool begin, float laid, float seated)
        {
            var frame = d.transform; var body = d.Body; float size = Mathf.Max(frame.lossyScale.y, .05f), t = d.Clock, down = lain * lain * (3 - 2 * lain), held = Mathf.Max(seated, down); var up = body.up; Quaternion turn = frame.rotation, back = Quaternion.Inverse(turn); var home = (frame.position - body.position) / size;
            // Where it would lie: as modelled, swaying; closer in beside others; round the feet when seated; along the legs when he is down.
            stride += dt * Mathf.Min(d.Along, 5) * 1.6f; float walk = Mathf.Clamp01(d.Along / 2.5f), swing = .115f - .050f * Mathf.Clamp01((d.Along - 2.2f) / 2.5f);
            for (int i = 0; i < Points; i++)
            {
                float u = i / (Points - 1f); Vector3 a = rest[i];
                float sway = (Mathf.Sin(t * .80f - u * 2.1f) * .055f + Mathf.Sin(t * 1.9f - u * 3.6f) * .018f) * (1 - .6f * walk) + Mathf.Sin(stride - u * 2.4f) * swing * walk, lift = Mathf.Sin(t * 1.25f + .6f) * .035f + .10f * walk;
                a += new Vector3(sway * u * 1.6f, lift * u * u, -.10f * walk * u); a = Vector3.Lerp(a, new Vector3(a.x * .42f, a.y, Mathf.Lerp(a.z, -.36f, .75f)), laid * (1 - held));
                a = Vector3.Lerp(a, seat[i] + new Vector3(Mathf.Sin(t * .9f - u * 2) * .02f * u, Mathf.Max(0, Mathf.Sin(t * 1.4f)) * .035f * u * u * u, 0), seated); aim[i] = Vector3.Lerp(a, flat[i], down);
            }
            // Too far to be seen moving: he only holds it.
            if (d.Away > 24 && !d.Own) begin = true;
            for (int i = 0; i < 2; i++) if (legs[i]) { hip[i] = (legs[i].position - body.position) / size; shin[i] = legs[i].up * -.49f; }
            if (begin || d.Fresh)
            {
                var by = begin ? Quaternion.identity : turn * Quaternion.Inverse(turned);
                for (int i = 0; i < Points; i++) { now[i] = begin ? home + turn * aim[i] : home + by * (now[i] - middle); was[i] = now[i]; speed[i] = begin ? Vector3.zero : by * speed[i]; }
                if (begin) first_ = pace = Vector3.zero; middle = home; turned = turn;
            }
            // At most three steps a picture, as long as they have to be; the braking is worked out so that no length upsets it.
            float all = Mathf.Min(dt, .1f); int n = Mathf.Clamp(Mathf.CeilToInt(all * 60 - .01f), 1, 3); float Step = Mathf.Max(all / n, 1e-4f); var last = turned; var from = middle; var v = d.Velocity / size;
            for (int k = 1; k <= n; k++)
            {
                float g = k / (float)n; var q = Quaternion.Slerp(last, turn, g); var at = Vector3.Lerp(from, home, g); var by = q * Quaternion.Inverse(turned);
                // The root goes with the body; the end stays behind in a turn and comes after with a crack.
                for (int i = 0; i < Points; i++) { float u = i / (Points - 1f), with = Mathf.Lerp(1, .30f, u) * (1 - held) + held; var o = now[i] - middle; now[i] = at + Vector3.Lerp(o, by * o, with); speed[i] = Vector3.Lerp(speed[i], by * speed[i], with); }
                turned = q; middle = at; var past = pace; first_ += (v - first_) * (1 - Mathf.Exp(-16 * Step)); pace += (first_ - pace) * (1 - Mathf.Exp(-13 * Step)); var push = Vector3.ClampMagnitude((pace - past) / Step, 24);
                for (int i = 0; i < Points; i++)
                {
                    float u = i / (Points - 1f); was[i] = now[i]; var there = at + q * aim[i]; if (i == 0) { now[0] = there; continue; }
                    // A thick root that hardly gives, a heavy end that swings long.
                    float stiff = Mathf.Lerp(300, 40, Mathf.Sqrt(u)) * (1 + 2.5f * held), damp = 2 * Mathf.Sqrt(stiff) * Mathf.Lerp(.66f, .46f, u) * (1 + held);
                    var air = -pace * (2.6f * u) - push * (.62f * u); speed[i] = (speed[i] + ((there - now[i]) * stiff + air * (1 - .7f * held)) * Step) / (1 + damp * Step); now[i] += speed[i] * Step;
                }
                for (int pass = 0; pass < 2; pass++)
                    for (int i = 1; i < Points; i++)
                    {
                        Clear(ref now[i], i / (Points - 1f), up, q, at);
                        var way = now[i] - now[i - 1]; float l = way.magnitude, was_ = (aim[i] - aim[i - 1]).magnitude; if (l > 1e-4f) now[i] = now[i - 1] + way * (Mathf.Clamp(l, was_ * .90f, was_ * 1.03f) / l);
                    }
                for (int i = 1; i < Points; i++) speed[i] = Vector3.ClampMagnitude((now[i] - was[i]) / Step, 9);
            }
            var b = new Vector3(0, .4f, -1).normalized; 
            for (int i = 0; i < Points; i++) told[i] = back * (now[i] - home);
            told[0] = aim[0];
            for (int i = 0; i < Points; i++) { Vector3 way = (Vector3)(told[Mathf.Min(i + 1, Points - 1)] - told[Mathf.Max(i - 1, 0)]); way.Normalize(); b = (b - way * Vector3.Dot(b, way)).normalized; broad[i] = b; }
        }
        /// Over the floor, out of the trunk and of the legs.
        void Clear(ref Vector3 p, float u, Vector3 up, Quaternion turn, Vector3 at)
        {
            float thick = Mathf.Lerp(.085f, .040f, u), tall = Vector3.Dot(p, up), floor = thick + .012f; if (tall < floor) p += up * (floor - tall);
            var q = Quaternion.Inverse(turn) * (p - at); float r = Mathf.Sqrt(q.x * q.x + q.z * q.z), least = .285f + thick * .6f;
            if (q.y > -.34f && q.y < .36f && r < least && r > 1e-3f) { q = new Vector3(q.x * least / r, q.y, q.z * least / r); p = at + turn * q; }
            for (int i = 0; i < 2; i++)
            {
                if (!legs[i]) continue; var a = hip[i]; var c = shin[i]; float s = Mathf.Clamp01(Vector3.Dot(p - a, c) / c.sqrMagnitude); var off = p - a - c * s; float l = off.magnitude, need = .115f + thick;
                if (l < need && l > 1e-3f) p += off * ((need - l) / l);
            }
        }

        // ---- embers, sparks from the heels, hot prints
        float walked, due; bool other;
        void Leave(HostSuitDrive d, float dt, bool landed, bool hides)
        {
            bool shown = !d.Shown && d.Away < 22 && !hides && !d.Fresh && d.Visible;
            if (shown && !trail) trail = HostEmbers.Make(d);
            if (!trail) return;
            if (shown)
            {
                var up = d.Body.up; float size = Mathf.Max(d.Body.lossyScale.y, .05f); var at = d.Body.position; bool feet = !d.Gathered && Mathf.Abs(d.Up) < 1.4f; float run = Mathf.Clamp01((d.Along - 2.0f) / 2.2f);
                Vector3 Any(float r) => UnityEngine.Random.insideUnitSphere * (r * size);
                // At rest one now and then out of the crown or off the hem of a wing; more when he runs or speaks. Never many.
                due += dt * (1.5f + 5f * run + 2.2f * speak) * (d.Away > 12 ? .5f : 1);
                for (int k = 0; due > 1 && k < 3; due--, k++)
                {
                    bool top = head && (fold > .5f || UnityEngine.Random.value < Mathf.Lerp(.50f, .25f, run)); float side = UnityEngine.Random.value < .5f ? -1 : 1;
                    var from = top ? head.position + head.rotation * crown * size + up * (.10f * size) + Any(.08f) : d.transform.TransformPoint(new Vector3(side * UnityEngine.Random.Range(.48f, .92f), UnityEngine.Random.Range(-.32f, -.05f), -.42f));
                    trail.Ember(from, up * ((.28f + .35f * UnityEngine.Random.value) * size) + d.Velocity * .30f + Any(.22f), (.040f + .030f * UnityEngine.Random.value) * size, 1.0f + .8f * UnityEngine.Random.value, .45f);
                }
                var ahead = Vector3.ProjectOnPlane(d.Velocity, up).normalized; var right = Vector3.Cross(up, ahead);
                walked = feet ? walked + d.Along * dt : 0;
                if (walked > .58f * size && ahead != Vector3.zero)
                {
                    walked = 0; other = !other; var foot = at + right * ((other ? .13f : -.13f) * size); trail.Print(d, foot, ahead, up, size);
                    if (run > .2f) for (int k = 0; k < 4; k++) trail.Ember(foot - ahead * (.12f * size) + up * (.04f * size), -ahead * ((.4f + .9f * UnityEngine.Random.value) * size) + d.Velocity * .35f + up * ((.7f + 1.0f * UnityEngine.Random.value) * size) + Any(.5f), (.026f + .020f * UnityEngine.Random.value) * size, .35f + .30f * UnityEngine.Random.value, -4.5f);
                }
                if (landed)
                {
                    ahead = Vector3.ProjectOnPlane(d.transform.forward, up).normalized; right = Vector3.Cross(up, ahead); for (int s = -1; s < 2; s += 2) trail.Print(d, at + right * (s * .13f * size), ahead, up, size);
                    for (int k = 0; k < 9; k++) { float a = k * .7f + UnityEngine.Random.value * .5f; var way = right * Mathf.Cos(a) + ahead * Mathf.Sin(a); trail.Ember(at + way * (.20f * size) + up * (.05f * size), way * ((.9f + .5f * UnityEngine.Random.value) * size) + up * ((.7f + .9f * UnityEngine.Random.value) * size), (.028f + .022f * UnityEngine.Random.value) * size, .45f + .35f * UnityEngine.Random.value, -4f); }
                }
            }
            trail.Tick(d, shown, dt);
        }
    }

    // >>> embers
    /// What the demon leaves in the air and on the ground: embers that go out, soles that glow in the snow for a moment, and the
    /// steam over them. One mesh; the surface is the suits' common glow (HostSuitGlow.shader: 0 a soft light, 2 smoke).
    internal sealed class HostEmbers : MonoBehaviour
    {
        const int Slots = 56;
        enum Is : byte { Nothing, Ember, Glow, Steam }
        struct Bit { internal Is Kind; internal Vector3 At, Speed, Side, Up; internal float Born, Life, Size, Lift, Seed, Hot; }
        readonly Bit[] bits = new Bit[Slots]; int next, alive;
        readonly Vector3[] points = new Vector3[Slots * 4]; readonly Color32[] colours = new Color32[Slots * 4]; readonly Vector4[] uv = new Vector4[Slots * 4]; static readonly RaycastHit[] hits = new RaycastHit[12];
        Mesh mesh; MeshRenderer drawn;

        internal static HostEmbers Make(HostSuitDrive d)
        {
            var go = new GameObject("Host suit trail") { layer = d.gameObject.layer }; var t = go.AddComponent<HostEmbers>();
            t.mesh = new Mesh { name = "Host suit embers" }; t.mesh.MarkDynamic(); t.mesh.vertices = t.points; var index = new int[Slots * 6];
            for (int i = 0; i < Slots; i++) { int v = i * 4, k = i * 6; index[k] = v; index[k + 1] = v + 1; index[k + 2] = v + 2; index[k + 3] = v; index[k + 4] = v + 2; index[k + 5] = v + 3; }
            t.mesh.triangles = index; go.AddComponent<MeshFilter>().sharedMesh = t.mesh; t.drawn = go.AddComponent<MeshRenderer>(); t.drawn.sharedMaterial = HostSuits.Model(d.Kind).Glow;
            t.drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; t.drawn.receiveShadows = false; t.drawn.enabled = false; return t;
        }
        void OnDestroy() { if (mesh) Destroy(mesh); }
        internal void Clear() { for (int i = 0; i < Slots; i++) bits[i].Kind = Is.Nothing; alive = 0; if (drawn) drawn.enabled = false; }
        void Add(Bit b, float later = 0) { b.Born = Time.unscaledTime + later; b.Seed = UnityEngine.Random.value; bits[next] = b; next = (next + 1) % Slots; alive = Slots; }
        internal void Ember(Vector3 at, Vector3 speed, float size, float life, float lift) => Add(new Bit { Kind = Is.Ember, At = at, Speed = speed, Life = life, Size = size, Lift = lift });

        /// Snow, wherever it lies: a drift, or the open ground (SnowPrints.cs asks the same).
        static bool Snow(in RaycastHit h) { if (Grounds.IsSnowSurface(h.collider)) return true; var g = h.collider.GetComponent<CabaretGround>(); return g && g.At(h.point) == Materials.Type.Snow; }
        /// A sole in the snow: white-hot in the middle, red round it, out after two seconds with a wisp of steam.
        internal void Print(HostSuitDrive d, Vector3 foot, Vector3 ahead, Vector3 up, float size)
        {
            int n = Physics.RaycastNonAlloc(foot + up * (.45f * size), -up, hits, .85f * size, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), best = -1;
            for (int i = 0; i < n; i++) if (!hits[i].rigidbody && !hits[i].transform.IsChildOf(d.Body) && !hits[i].collider.GetComponentInParent<NativeGuestView>() && (best < 0 || hits[i].distance < hits[best].distance)) best = i;
            if (best < 0 || Vector3.Dot(hits[best].normal, up) < .6f || !Snow(hits[best]) || SnowPrints.OnPaving(hits[best].point - CabaretPlugin.Origin)) return;
            var plane = hits[best].normal; var at = hits[best].point + plane * .028f; ahead = Vector3.ProjectOnPlane(ahead, plane).normalized; var right = Vector3.Cross(plane, ahead);
            void Lay(float forward, float w, float l, float hot, float life) => Add(new Bit { Kind = Is.Glow, At = at + ahead * (forward * size), Side = right * (w * size), Up = ahead * (l * size), Life = life, Hot = hot });
            Lay(.02f, .20f, .27f, 0, 2.0f); Lay(.045f, .100f, .135f, 1, 1.7f); Lay(-.085f, .080f, .085f, 1, 1.5f);
            for (int i = 0; i < 2; i++) Add(new Bit { Kind = Is.Steam, At = at + plane * (.05f * size) + ahead * ((.05f - .10f * i) * size), Speed = plane * ((.30f + .12f * i) * size) + UnityEngine.Random.insideUnitSphere * (.08f * size), Life = 1.5f + .4f * i, Size = .15f * size }, .15f + .35f * i);
        }

        internal void Tick(HostSuitDrive d, bool shown, float dt)
        {
            if (!shown || alive <= 0) { if (drawn.enabled) { drawn.enabled = false; if (!shown) Clear(); } return; }
            if (gameObject.layer != d.gameObject.layer) gameObject.layer = d.gameObject.layer;
            float now = Time.unscaledTime; var up = d.Body.up; var eye = Camera.main; Vector3 right = eye ? eye.transform.right : Vector3.right, top = eye ? eye.transform.up : Vector3.up, look = eye ? eye.transform.forward : Vector3.forward;
            alive = 0; int lit = 0; var middle = d.Body.position; var low = middle; var high = middle;
            for (int i = 0; i < Slots; i++)
            {
                ref var b = ref bits[i]; int v = i * 4; float k = b.Life > 0 ? (now - b.Born) / b.Life : 1; if (b.Kind == Is.Nothing || k >= 1) b.Kind = Is.Nothing; else alive++;
                if (b.Kind == Is.Nothing || k < 0) { for (int q = 0; q < 4; q++) { points[v + q] = middle; colours[v + q] = default; } continue; }
                lit++; Vector3 x, y; Color c; float kind = 0;
                if (b.Kind == Is.Ember)
                {
                    b.Speed += (up * b.Lift - b.Speed * (b.Lift > 0 ? 1.2f : .5f)) * dt; if (b.Lift > 0) b.Speed += new Vector3(Mathf.Sin(now * 5 + b.Seed * 40), 0, Mathf.Cos(now * 4.3f + b.Seed * 30)) * (1.3f * dt); b.At += b.Speed * dt;
                    var way = Vector3.ProjectOnPlane(b.Speed, look); float fast = Mathf.Min(way.magnitude, 3); way = fast > .05f ? way / fast : top; float s = b.Size * (1 - .55f * k); x = Vector3.Cross(look, way) * s; y = way * (s * (1 + .60f * fast));
                    c = Color.Lerp(new Color(1, .74f, .30f), new Color(1, .28f, .05f), k * 1.3f); c.a = (1 - k * k) * (.80f + .20f * Mathf.Sin(now * 17 + b.Seed * 50));
                }
                else if (b.Kind == Is.Glow) { x = b.Side; y = b.Up; float cool = 1 - k; c = b.Hot > .5f ? Color.Lerp(new Color(1, .30f, .05f), new Color(1, .80f, .36f), cool * cool) : new Color(1, .26f, .06f); c.a = Mathf.Min(1, k * 14) * cool * Mathf.Sqrt(cool) * (b.Hot > .5f ? 1 : .62f); }
                else { b.Speed *= 1 - Mathf.Min(1, .8f * dt); b.At += b.Speed * dt; float w = b.Size * (.45f + 1.5f * k); x = right * w; y = top * w; c = new Color(.90f, .92f, .97f, .46f * Mathf.Min(1, k * 5) * (1 - k)); kind = 2; }
                points[v] = b.At - x - y; points[v + 1] = b.At - x + y; points[v + 2] = b.At + x + y; points[v + 3] = b.At + x - y;
                uv[v] = new Vector4(0, 0, kind, b.Seed); uv[v + 1] = new Vector4(0, 1, kind, b.Seed); uv[v + 2] = new Vector4(1, 1, kind, b.Seed); uv[v + 3] = new Vector4(1, 0, kind, b.Seed);
                colours[v] = colours[v + 1] = colours[v + 2] = colours[v + 3] = c; low = Vector3.Min(low, b.At); high = Vector3.Max(high, b.At);
            }
            if (drawn.enabled != lit > 0) drawn.enabled = lit > 0;
            if (lit == 0) return;
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); mesh.vertices = points; mesh.SetUVs(0, uv); mesh.colors32 = colours; var box = new Bounds(); box.SetMinMax(low - Vector3.one * .4f, high + Vector3.one * .4f); mesh.bounds = box;
        }
    }
    // <<< embers
}
