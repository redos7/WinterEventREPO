using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        /// What the dive adds to the camera's rig, after it has been put on the side the body is on (LibraryGravity).
        internal static bool DivePose(out float pitch, out float drop)
        {
            pitch = drop = 0;
            return instance && instance.water != null && instance.water.Pose(out pitch, out drop);
        }

        // Head first, one slow half turn. The view goes on turning the same way through the ice: down to it, and from
        // looking straight up through the water on the other side to level. The world itself changes sides in the dark
        // between the two, by a warp, and the dark lasts for as long as the answer takes; so no delay can show.
        sealed partial class Water
        {
            const float Lean = 1.7f, Rise = 2.6f, Down = 80, Up = -62;
            enum Way { None, Down, Wait, Rise, Sink }
            Way way;
            float at, dark, warm, crouched, asked, from;
            int asks, smooth;
            float hold;
            MeshRenderer veil;

            static float Smooth(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));
            static float OwnPitch => NativeCabaretClient.InputPitch;
            /// Crouching down to the reflection, still: how long, for the reflection to do its part.
            internal float Crouched => crouched;

            void Dive(float far)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
                var pc = PlayerController.instance;
                bool able = ready && !Inside && !NativeCabaretClient.InDoorway && !PartyGame.Playing && !StageRoles.Flying && pc.enabled;
                bool down = able && far < 1.45f && pc.Crouching && new Vector2(NativeCabaretClient.OwnVelocity.x, NativeCabaretClient.OwnVelocity.z).magnitude < .5f && welcome;
                crouched = down ? crouched + dt : 0;
                at += dt;
                switch (way)
                {
                    case Way.None:
                        if (crouched > 1.1f) { way = Way.Down; at = 0; asks = 0; from = OwnPitch; DiveSound(true); }
                        else if (Inside && Deep(ownAt)) { way = Way.Sink; at = 0; from = OwnPitch; DiveSound(false); }
                        break;
                    case Way.Down:
                        // Standing up again before the water closes is a change of mind.
                        if (!down && at < 1) { way = Way.None; break; }
                        if (at > Lean) { way = Way.Wait; at = 0; asked = -9; }
                        break;
                    case Way.Wait:
                        if (Inside) break; // (Turned has it)
                        if (Time.unscaledTime - asked > .7f)
                        {
                            if (asks++ > 3 || !able) { way = Way.None; crouched = -3; break; }
                            asked = Time.unscaledTime;
                            NativeCabaretClient.SendWater("enter");
                        }
                        break;
                    case Way.Sink:
                        if (Inside && !Deep(ownAt) && at > .3f || at > 3) way = Way.None;
                        break;
                    case Way.Rise:
                        // The first frames on another side are long ones: they pass in the dark too.
                        if (smooth < 4) { smooth = Time.unscaledDeltaTime < .07f || at > 1.2f ? smooth + 1 : 0; if (smooth < 4) hold += dt; at = Mathf.Min(at, 0); if (hold > 1.5f) smooth = 4; }
                        if (at > Rise) way = Way.None;
                        break;
                }
                float want = way == Way.Down ? Smooth(.6f, Lean - .1f, at) : way == Way.Wait ? 1 : way == Way.Sink ? Smooth(0, .42f, at) : way == Way.Rise ? 1 - Smooth(.05f, 1.5f, at) : 0;
                dark = way == Way.None ? Mathf.MoveTowards(dark, 0, dt * 1.6f) : want;
                warm = Mathf.MoveTowards(warm, way == Way.Rise && Inside ? 1 : way == Way.Wait ? .55f : 0, dt * 1.2f);
                Veil();
            }
            const float DeepRadius = 1.05f; // WATER_DEEP in still_water.rs
            static bool Deep(Vector3 own) => own.x * own.x + own.z * own.z < DeepRadius * DeepRadius && own.y < .2f;

            /// The world has changed sides: called once, as soon as this client knows.
            void Turned(bool inside)
            {
                bool own = inside ? way == Way.Wait || way == Way.Down : way == Way.Sink;
                // Facing the station on both sides. (Taken away by the evening rather than by the water: just out of the dark.)
                if (own && CameraAim.Instance) { CameraAim.Instance.SetPlayerAim(Quaternion.Euler(0, inside ? 180 : 0, 0), true); from = 0; }
                way = own ? Way.Rise : Way.None; at = 0; dark = 1; smooth = 0; hold = 0;
                if (own) RiseSound(inside);
            }

            internal bool Pose(out float pitch, out float drop)
            {
                pitch = drop = 0;
                switch (way)
                {
                    case Way.Down: { float k = Smooth(0, Lean, at); pitch = (Down - from) * k; drop = -.30f * k; return true; }
                    case Way.Wait: pitch = Down - from; drop = -.30f; return true;
                    case Way.Sink: { float k = Smooth(0, .7f, at); pitch = (34 - from) * k; drop = -.5f * k; return true; }
                    case Way.Rise:
                    {
                        // Quick at first, while the water is still over the eyes, and gently to rest.
                        float k = Mathf.Clamp01(at / Rise); k = 1 - (1 - k) * (1 - k) * (1 + .6f * k);
                        pitch = Up * (1 - k); drop = -.75f * (1 - k); return true;
                    }
                }
                return false;
            }

            void Veil()
            {
                var eye = Camera.main;
                bool any = eye && dark > .002f;
                if (veil) veil.enabled = any;
                if (!any) return;
                if (!veil)
                {
                    var sheet = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Destroy(sheet.GetComponent<Collider>());
                    sheet.name = "Water over the eyes"; sheet.transform.SetParent(room.transform, false); made.Add(sheet);
                    veil = sheet.GetComponent<MeshRenderer>();
                    veil.sharedMaterial = Paint("StillVeil", "Water over the eyes", 3990);
                    veil.shadowCastingMode = ShadowCastingMode.Off; veil.receiveShadows = false;
                }
                PlaceVeil(eye);
                var m = veil.sharedMaterial;
                if (m.HasProperty("_Amount")) { m.SetFloat("_Amount", dark); m.SetFloat("_Warm", warm); }
                else m.color = new Color(.01f, .03f, .05f, dark);
            }
            void PlaceVeil(Camera eye)
            {
                var t = eye.transform;
                float h = 2 * .12f * Mathf.Tan(eye.fieldOfView * Mathf.Deg2Rad * .5f) * 1.1f;
                veil.transform.SetPositionAndRotation(t.position + t.forward * .12f, t.rotation);
                veil.transform.localScale = new Vector3(h * eye.aspect, h, 1);
            }
        }
    }
}
