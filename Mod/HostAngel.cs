using UnityEngine;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    /// The angel (HostSuits.cs). Wings with a shoulder, an elbow and a wrist, whose feathers open one after another; a halo
    /// that floats after the head; and now and then a feather. Shapes: Authoring/HostSuitShader/Assets/Wings.cginc.
    internal sealed class HostAngel : HostSuitPart
    {
        static readonly int WingId = Shader.PropertyToID("_Wing"), FanId = Shader.PropertyToID("_WingFan"), Wing2Id = Shader.PropertyToID("_Wing2"), Wing3Id = Shader.PropertyToID("_Wing3"), SId = Shader.PropertyToID("_WingS"), EId = Shader.PropertyToID("_WingE"), WId = Shader.PropertyToID("_WingW"),
            HaloId = Shader.PropertyToID("_Halo"), TiltId = Shader.PropertyToID("_HaloTilt"), GainId = Shader.PropertyToID("_GlowGain");
        /// The joints as host_angel.py has them, in the body's frame.
        static readonly Vector4 S = new(.1105f, 1.150f - .876f, -.330f), E = new(.3705f, 1.345f - .876f, -.400f), W = new(.5525f, 1.595f - .876f, -.440f);
        /// The hall's bloom does the rest.
        internal const float Gain = 1.35f;
        const int Past = 32; const float Late = .085f;

        float near, asked, fold, folding, open, opening, stroke, flight, still, heat, speak, shake = 9, nextShake, bright, lean, leaning; bool aloft, begun, down;
        readonly float[] fans = new float[Past]; float fanTime; int fanAt;
        Transform head; Vector3 halo, haloSpeed, tilt, tiltSpeed; Quaternion headWas; HostTrail trail;

        internal override void Hidden() { begun = false; if (trail) trail.Clear(); }
        internal override void Gone() { if (trail) Object.Destroy(trail.gameObject); }
        static void Spring(ref float at, ref float speed, float to, float stiff, float damp, float h) { speed += ((to - at) * stiff - speed * damp) * h; at += speed * h; }

        internal override void Tick(HostSuitDrive d, float dt, MaterialPropertyBlock block)
        {
            if (!begun) { begun = true; for (int i = 0; i < Past; i++) fans[i] = 0; halo = haloSpeed = tilt = tiltSpeed = default; nextShake = d.Clock % 7 + 8; fold = near; if (!head) foreach (var bone in d.Body.GetComponentsInChildren<Transform>(true)) if (bone.name == "Cosmetic Parent - Head Top") { head = bone; headWas = bone.rotation; break; } }
            if (Time.unscaledTime > asked) { asked = Time.unscaledTime + .2f; near = d.Shown ? 0 : HostRoom.Taken(d, 1.02f, .60f); }
            bool speaking = d.Guest && d.Guest.Speaking; speak = Mathf.MoveTowards(speak, speaking ? 1 : 0, dt * (speaking ? 7 : 2.2f));

            // Up from the ground: one beat and they stand open; so they stay while it falls, and close when the feet are down.
            if (d.Up > 2.2f && !aloft && !d.Gathered) { aloft = true; stroke = 1; flight = still = 0; }
            bool landed = false;
            if (aloft) { flight += dt; still = Mathf.Abs(d.Up) < .8f ? still + dt : 0; if (still > .13f && flight > .25f || d.Gathered || flight > 6) { aloft = false; landed = !d.Gathered; } }
            stroke = Mathf.MoveTowards(stroke, 0, dt / .50f);
            float to = aloft ? 1 : 0, run = Mathf.Clamp01((d.Along - .8f) / 4.2f), fall = aloft ? Mathf.Clamp01(-d.Up / 5) : 0;
            // Nothing to do for a while: they shake themselves, and one feather comes loose.
            nextShake -= dt * (d.Along < .3f && !aloft && fold < .3f ? 1 : 0); if (nextShake < 0) { nextShake = 17 + 16 * Mathf.PerlinNoise(d.Clock * 3.1f, .5f); shake = 0; }
            bool drops = shake < .30f && shake + dt >= .30f; shake += dt;
            float shiver = shake < .75f ? Mathf.Sin(shake / .75f * Mathf.PI) : 0;

            float spin = d.Fresh ? 0 : Mathf.Clamp(d.Spin, -7, 7);
            for (float left = Mathf.Min(dt, .1f); left > 0; left -= .01f)
            {
                float h = Mathf.Min(left, .01f);
                Spring(ref open, ref opening, to, to > open ? 210 : 30, to > open ? 21 : 8.5f, h);
                Spring(ref fold, ref folding, Mathf.Max(near, d.Gathered ? 1 : 0), 42, 12, h);
                Spring(ref lean, ref leaning, -spin * .075f, 46, 7, h);
                fanTime += h; if (fanTime >= Late / 8) { fanTime = 0; fanAt = (fanAt + 1) % Past; fans[fanAt] = open; }
            }
            if (d.Fresh) fold = Mathf.Max(near, d.Tuck);
            open = Mathf.Clamp(open, -.12f, 1.14f); float laid = Mathf.Clamp01(fold); laid = laid * laid * (3 - 2 * laid); float free = 1 - laid;

            float t = d.Clock, breath = Mathf.Sin(t * 1.05f), slow = Mathf.Sin(t * .43f + 1), beat = Mathf.Sin(Mathf.Clamp01(1 - stroke) * Mathf.PI * 2) * stroke, glide = Mathf.Sin(t * 5.2f) * fall;
            float Fan(int ago) => fans[(fanAt - ago + Past) % Past];
            // Shoulder, elbow, wrist: the further out, the later and the wider.
            block.SetVector(WingId, new Vector4((.035f * breath + .20f * open - .42f * beat - .07f * run + .05f * glide) * free, (.030f * breath + .34f * Fan(3) - .14f * beat - .12f * run) * free,
                (.045f * slow + .50f * Fan(7) - .20f * beat - .14f * run + .07f * glide) * free, (-.045f * breath - .42f * run + .14f * open + .30f * beat - .04f * speak * Mathf.Sin(t * 7)) * free));
            Vector4 fan = default; for (int i = 0; i < 3; i++) fan[i] = (.030f * Mathf.Sin(t * 1.05f - .7f * (i + 1)) + .62f * Fan(2 + i * 8) - .06f * run + .035f * shiver * Mathf.Sin(shake * 40 - i * 1.5f)) * free;
            block.SetVector(FanId, fan);
            var here = d.transform.InverseTransformDirection(d.Velocity);
            float bend = Mathf.Clamp(-here.z * .020f + .012f * run * Mathf.Sin(t * 10) + here.y * .012f, -.15f, .10f) * free;
            heat = Mathf.MoveTowards(heat, Mathf.Max(open * .9f, speak * .35f), dt * 1.8f);
            bool hides = PartyGame.Playing; bright = Mathf.MoveTowards(bright, hides ? .12f : 1, dt * 2);
            block.SetVector(Wing2Id, new Vector4(laid, d.Tuck, bend, bright * (1 + .35f * speak)));
            block.SetVector(Wing3Id, new Vector4((.22f + .35f * run + .5f * speak) * free, shiver * free, lean * free, 0));
            block.SetVector(SId, S); block.SetVector(EId, E); block.SetVector(WId, W);
            block.SetVector(GainId, Vector4.one * (Gain * bright * (1 + .45f * heat + .10f * Mathf.Sin(t * .8f))));
            Halo(d, dt, block);
            Leave(d, dt, landed, drops && !hides);
        }

        // It hangs on nothing: when the head goes, it comes after, and tilts while it does.
        void Halo(HostSuitDrive d, float dt, MaterialPropertyBlock block)
        {
            if (head)
            {
                var turned = head.rotation * Quaternion.Inverse(headWas); headWas = head.rotation; turned.ToAngleAxis(out float deg, out var axis); if (deg > 180) deg -= 360;
                var back = Quaternion.Inverse(head.rotation); var whirl = d.Fresh || dt <= 0 || float.IsNaN(axis.x) || float.IsInfinity(axis.x) ? Vector3.zero : back * axis * Mathf.Clamp(deg * Mathf.Deg2Rad / dt, -9, 9);
                var v = back * d.Velocity; var wants = Vector3.ClampMagnitude(new Vector3(-v.x * .016f, Mathf.Clamp(-v.y * .022f, -.05f, .10f), -v.z * .018f), .11f); var leans = Vector3.ClampMagnitude(new Vector3(-v.z * .035f, 0, v.x * .035f) - whirl * .055f, .40f);
                for (float left = Mathf.Min(dt, .1f); left > 0; left -= .01f) { float h = Mathf.Min(left, .01f); haloSpeed += ((wants - halo) * 60 - haloSpeed * 7) * h; halo += haloSpeed * h; tiltSpeed += ((leans - tilt) * 48 - tiltSpeed * 5.5f) * h; tilt += tiltSpeed * h; }
                halo = Vector3.ClampMagnitude(halo, .14f); tilt = Vector3.ClampMagnitude(tilt, .55f);
            }
            block.SetVector(HaloId, new Vector4(halo.x, halo.y, halo.z, 1)); block.SetVector(TiltId, new Vector4(tilt.x, tilt.y, tilt.z, .45f + .55f * speak));
        }

        void Leave(HostSuitDrive d, float dt, bool landed, bool drops)
        {
            bool shown = !d.Shown && d.Away < 22 && !PartyGame.Playing && !d.Fresh && d.Visible;
            if (shown && !trail && (landed || drops || aloft)) trail = HostTrail.Make(d, false);
            if (!trail) return;
            if (shown)
            {
                float size = Mathf.Max(d.Body.lossyScale.y, .05f);
                if (landed) trail.Gust(d.Body.position + d.Body.up * (.5f * size), d.Body.up, size);
                if (drops || aloft && !down && fold < .5f) trail.Down(d.transform.TransformPoint(new Vector3(Random.value < .5f ? -.62f : .62f, .12f, -.46f)), size);
                down = aloft;
            }
            trail.Tick(d, shown, dt);
        }
    }

    /// Is there room beside somebody for what stands out from them? Asked a few times a second.
    internal static class HostRoom
    {
        static readonly RaycastHit[] hits = new RaycastHit[8];
        /// 0 plenty .. 1 none. side, back: metres it needs from the middle of the body.
        internal static float Taken(HostSuitDrive d, float side, float behind)
        {
            const float Shoulders = .36f; var body = d.Body; float size = Mathf.Max(body.lossyScale.y, .05f); var feet = body.position; var up = body.up; var ahead = Vector3.ProjectOnPlane(d.transform.forward, up).normalized; var right = Vector3.Cross(up, ahead);
            if (ahead == Vector3.zero) return 0; float most = 0;
            void Other(Vector3 at)
            {
                var to = (at - feet) / size; if (Mathf.Abs(Vector3.Dot(to, up)) > 1.4f) return; float x = Vector3.Dot(to, right), z = Vector3.Dot(to, ahead), away = Mathf.Sqrt(x * x + z * z);
                if (away < .05f || z > .45f && Mathf.Abs(x) < z) return; most = Mathf.Max(most, Mathf.InverseLerp(side + Shoulders + .30f, side + Shoulders + .04f, away));
            }
            var all = NativeCabaretClient.Guests; if (all != null) foreach (var g in all.Values) if (g && g != d.Guest) { Other(g.transform.position); if (most >= 1) return 1; }
            if (d.Guest && PlayerAvatar.instance && PlayerAvatar.instance.playerAvatarVisuals) Other(PlayerAvatar.instance.playerAvatarVisuals.transform.position); if (most >= 1) return 1;
            for (int level = 0; level < 2; level++)
                for (int i = 0; i < 5; i++)
                {
                    var way = i switch { 0 => right, 1 => -right, 2 => -ahead, 3 => (right - ahead).normalized, _ => (-right - ahead).normalized }; float reach = (i == 2 ? behind : i > 2 ? side * .94f : side) * size;
                    int n = Physics.RaycastNonAlloc(feet + up * ((level == 0 ? 1.22f : .62f) * size), way, hits, reach + .22f * size, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    for (int k = 0; k < n; k++) if (!hits[k].rigidbody && !hits[k].transform.IsChildOf(body)) most = Mathf.Max(most, Mathf.InverseLerp(reach + .22f * size, reach, hits[k].distance)); if (most >= 1) return 1;
                }
            return most;
        }
    }
}
