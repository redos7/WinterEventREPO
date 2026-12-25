using UnityEngine;

namespace StarlightCabaret
{
    /// The king (HostSuits.cs). Mantle, skirt of the tunic, chain and clasps hang on spring chains (HostChains.cs, weights in
    /// host_king.py); here is what is only his: ermine that is pressed by the way he goes and comes back softly, stones that
    /// flash one after another as the light passes, and a gleam that runs over the crown and then over the lion.
    /// Surface: Authoring/HostSuitShader/Assets/HostKing.shader, King.cginc.
    internal sealed class HostKing : HostSuitPart
    {
        static readonly int FurId = Shader.PropertyToID("_KingFur"), LightId = Shader.PropertyToID("_KingLight"), MantleId = Shader.PropertyToID("_KingMantle"), ArmId = Shader.PropertyToID("_KingArm"), UpId = Shader.PropertyToID("_KingUp");
        readonly Vector4[] arms = new Vector4[4]; Transform armRight, armLeft; bool looked; float sits, crouch;
        Vector3 press, pressing, was; float strength = 1, wind, heading, flare, flaring; bool begun;

        internal HostKing()
        {
            var model = HostSuits.Model(HostSuits.King); var own = FestiveShaders.Find("StarlightCabaret/HostKing", null);
            if (own && model.Lit.shader != own && model.Lit.HasProperty("_GlowGain")) model.Lit.shader = own;
        }
        internal override void Hidden() => begun = false;

        internal override void Tick(HostSuitDrive d, float dt, MaterialPropertyBlock block)
        {
            var here = d.transform.InverseTransformDirection(d.Velocity); if (!begun || d.Fresh) { begun = true; was = here; press = pressing = default; flare = flaring = 0; }
            // The hair lies back in the wind of the pace, and nods at every start and stop.
            var push = dt > 0 ? Vector3.ClampMagnitude((here - was) / dt, 30) : default; was = here; var to = Vector3.ClampMagnitude(new Vector3(-here.x, -here.y * .8f, -here.z) * .085f - push * .012f, .55f);
            for (float left = Mathf.Min(dt, .1f); left > 0; left -= .01f) { float h = Mathf.Min(left, .01f); pressing += ((to - press) * 95 - pressing * 9) * h; press += pressing * h; }
            press = Vector3.ClampMagnitude(press, .7f); wind = Mathf.Lerp(wind, .02f + .030f * Mathf.Min(d.Along, 5) + .02f * Mathf.Min(Mathf.Abs(d.Spin), 5), 1 - Mathf.Exp(-5 * dt));
            block.SetVector(FurId, new Vector4(press.x, press.y, press.z, wind));

            // So much velvet is slow to rise and slow to come down: it stands off in a turn and in a fall, a moment after them.
            float wide = d.Gathered ? 0 : Mathf.Min(Mathf.Abs(d.Fresh ? 0 : d.Spin) * .030f, .20f) + Mathf.Clamp(-d.Up - .8f, 0, 6) * .035f;
            for (float left = Mathf.Min(dt, .1f); left > 0; left -= .01f) { float h = Mathf.Min(left, .01f); flaring += ((wide - flare) * (wide > flare ? 34 : 20) - flaring * 6.2f) * h; flare += flaring * h; }
            flare = Mathf.Clamp(flare, -.015f, .26f);
            var feet = d.Body; float size = Mathf.Max(d.transform.lossyScale.y, .05f), over = Vector3.Dot(d.transform.position - feet.position, feet.up) / size;
            // In a chair, or down on his heels: then the mantle settles on the ground round him (King.cginc).
            bool upright = Vector3.Dot(d.transform.up, feet.up) > .6f; sits = Mathf.MoveTowards(d.Fresh && d.Gathered && upright ? 1 : sits, d.Gathered && upright ? 1 : 0, dt * 3);
            float low = d.Gathered || !upright ? 0 : Mathf.InverseLerp(.80f, .62f, over); crouch = d.Fresh ? low : Mathf.MoveTowards(crouch, low, dt * 5);
            float chair = sits * sits * (3 - 2 * sits), down = Mathf.Max(chair, crouch * crouch * (3 - 2 * crouch) * .9f);
            block.SetVector(MantleId, new Vector4(flare, Mathf.Clamp(over, .38f, .90f), down, chair)); block.SetVector(UpId, d.transform.InverseTransformDirection(feet.up));
            if (!looked) { looked = true; foreach (var t9 in feet.GetComponentsInChildren<Transform>(true)) { if (t9.name == "Cosmetic Parent - Arm Right") armRight = t9; if (t9.name == "Cosmetic Parent - Arm Left") armLeft = t9; } }
            Arm(d.transform, armRight, 0, 1); Arm(d.transform, armLeft, 2, -1); block.SetVectorArray(ArmId, arms);

            // Nothing on him may give him away in a game of hiding.
            strength = Mathf.MoveTowards(strength, PartyGame.Playing ? 0 : 1, dt * 2);
            // The lamp stands in the hall: as he turns, another stone of the crown comes into it. When he stands, it wanders slowly by itself.
            float t = d.Clock; heading = d.transform.eulerAngles.y / 360; float crown = Mathf.Repeat(-heading + t * .055f, 1) * .5f, others = .5f + .5f * Mathf.Repeat(t * .17f, 1);
            block.SetVector(LightId, new Vector4(Mathf.Repeat(t * .125f, 1) * 1.9f - .1f, crown, strength, others));
        }
        /// Shoulder and finger tips in the body's frame: an arm lies along its socket's own x.
        void Arm(Transform frame, Transform t, int i, float side)
        {
            if (!t) { arms[i] = arms[i + 1] = default; return; }
            Vector3 a = frame.InverseTransformPoint(t.position), b = frame.InverseTransformPoint(t.TransformPoint(new Vector3(side * .50f, 0, 0))); arms[i] = new Vector4(a.x, a.y, a.z, .098f); arms[i + 1] = new Vector4(b.x, b.y, b.z, .062f);
        }
    }
}
