using UnityEngine;

namespace StarlightCabaret
{
    // Sample after the guest rig and the stock animation have placed the socket.
    [DefaultExecutionOrder(500)]
    internal sealed class WardrobeMotion : MonoBehaviour
    {
        internal enum Kind { None, Plume, Pendant, Candle, Key, Disc, Rotor, Lens, Reel, Needle, Clock, Sway, Orbit, Metronome, Photo, Flipper, Steam, BunnyEar, SwanWing, ApronTie, MothWing, Carousel, Windup,
            CatTail, PickMe, SilkFan, BagCharm, Hoop, Pigtail, Ribbon, Bloom, Braid, Brow, Heartbeat }

        Kind kind;
        StaffWardrobeGlow signal;
        Vector3 anchor;
        int detailIndex;
        Light glow;
        Vector3 restDirection, axle;
        Vector3 previousPosition, worldVelocity, tilt, angularVelocity;
        float phase, angle, flickerOffset;
        bool sampled;

        internal void Configure(Kind motion, Vector3 axis, int index, StaffWardrobeGlow staff)
        {
            kind = motion;
            signal = staff;
            anchor = transform.localPosition;
            axle = axis.normalized;
            detailIndex = index;
            if (kind == Kind.Candle)
            {
                glow = WardrobeCandles.AddGlow(gameObject, index);
                flickerOffset = Mathf.Repeat(transform.parent.GetInstanceID() * .013f, 31f);
            }
            else if (kind == Kind.Plume || kind == Kind.Pendant || kind == Kind.Sway || HasHingeInertia)
                restDirection = GetComponent<MeshFilter>().sharedMesh.bounds.center.normalized;
        }

        bool HasHingeInertia => kind is Kind.CatTail or Kind.Pigtail or Kind.Hoop or Kind.BagCharm
            or Kind.BunnyEar or Kind.ApronTie or Kind.PickMe or Kind.SilkFan;

        void OnEnable() => sampled = false;

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            // Measure the attachment, excluding the detail's own travel (e.g. a rising horse).
            var socket = transform.parent;
            Vector3 position = socket.TransformPoint(anchor);
            Vector3 delta = position - previousPosition;
            previousPosition = position;
            // Re-equipping, re-enabling, teleporting or a long pause starts a new sample.
            if (!sampled || dt <= 0f || dt > .20f || delta.magnitude > Mathf.Max(.6f, 12f * dt))
            {
                worldVelocity = tilt = angularVelocity = Vector3.zero;
                transform.localPosition = anchor;
                transform.localRotation = Quaternion.identity;
                transform.localScale = Vector3.one;
                sampled = true;
                return;
            }

            Vector3 lastVelocity = worldVelocity;
            worldVelocity = Vector3.Lerp(worldVelocity, Vector3.ClampMagnitude(delta / dt, 6f),
                1f - Mathf.Exp(-14f * dt));
            Vector3 velocity = socket.InverseTransformDirection(worldVelocity);
            // Differentiate in world space so a turning rig doesn't rotate the previous sample.
            Vector3 acceleration = socket.InverseTransformDirection(
                Vector3.ClampMagnitude((worldVelocity - lastVelocity) / dt, 32f));
            if (kind == Kind.Candle)
            {
                float time = Time.unscaledTime + flickerOffset;
                WardrobeCandles.Animate(transform, detailIndex, velocity, time, glow);
            }
            else if (kind == Kind.Plume || kind == Kind.Pendant || kind == Kind.Sway)
                Swing(velocity, acceleration, dt);
            else if (kind is Kind.Ribbon or Kind.Bloom or Kind.Braid)
                FollowThrough(velocity, acceleration, dt);
            else
            {
                Mechanism(velocity.magnitude, dt);
                if (HasHingeInertia)
                {
                    // Add lag to the authored swish or twitch, along the original hinge only.
                    float torque = Vector3.Dot(Vector3.Cross(restDirection, -acceleration), axle);
                    Spring(axle * (.55f * torque), 152f, 6f, dt);
                    transform.localRotation *= Quaternion.AngleAxis(Vector3.Dot(tilt, axle), axle);
                }
            }
        }

        void Mechanism(float speed, float dt)
        {
            float level = signal ? signal.Activity : 0;
            float rate;
            switch (kind)
            {
                case Kind.Brow:
                    // The hinge is at the inner tip. Lift outwards, never over the pupil.
                    phase = Mathf.Repeat(phase + dt, 4.6f);
                    float raise = Mathf.SmoothStep(0f, 1f, (phase - 1.4f) / .21f)
                        * Mathf.SmoothStep(1f, 0f, (phase - 2.05f) / .48f);
                    transform.localRotation = Quaternion.AngleAxis(6f * raise, axle);
                    return;
                case Kind.Heartbeat:
                    // Two short pulses, with the clasp returning to its exact resting size.
                    phase = Mathf.Repeat(phase + dt * (1f + .12f * Mathf.Min(speed, 3f)), 1.38f);
                    float pulse = Mathf.Clamp01(1f - Mathf.Abs(phase - .19f) / .15f);
                    float echo = Mathf.Clamp01(1f - Mathf.Abs(phase - .47f) / .11f);
                    float beat = Mathf.SmoothStep(0f, .13f, pulse) + Mathf.SmoothStep(0f, .075f, echo);
                    transform.localScale = Vector3.one * (1f + beat);
                    return;
                case Kind.CatTail:
                    phase = Mathf.Repeat(phase + dt * (2.25f + Mathf.Min(speed, 3)), Mathf.PI * 2);
                    float swish = 17 * Mathf.Sin(phase) + 4 * Mathf.Sin(phase * 3 + .5f);
                    transform.localRotation = Quaternion.AngleAxis(swish, axle);
                    return;
                case Kind.PickMe:
                    // A fresh bounce every couple of seconds, settling back to centre.
                    float age = Mathf.Repeat(Time.unscaledTime, 2.45f);
                    float spring = 14f * Mathf.Sin(14 * age) * Mathf.Exp(-2.9f * age);
                    transform.localRotation = Quaternion.AngleAxis(spring + 2 * Mathf.Sin(3 * age), axle);
                    return;
                case Kind.SilkFan:
                    float fan = Time.unscaledTime * 2.3f;
                    transform.localRotation = Quaternion.AngleAxis(5 * Mathf.Sin(fan) + 1.6f * Mathf.Cos(2.1f * fan), axle);
                    return;
                case Kind.BagCharm:
                    phase = Mathf.Repeat(phase + dt * (3.8f + Mathf.Min(speed, 3)), Mathf.PI * 2);
                    transform.localRotation = Quaternion.AngleAxis((9 + Mathf.Min(5, speed * 2)) * Mathf.Sin(phase), axle);
                    return;
                case Kind.Hoop:
                    float hoop = 4.4f * Time.unscaledTime + .55f * detailIndex;
                    transform.localRotation = Quaternion.AngleAxis((4 + Mathf.Min(5, speed * 2)) * Mathf.Sin(hoop), axle);
                    return;
                case Kind.Pigtail:
                    phase = Mathf.Repeat(phase + dt * (3.55f + Mathf.Min(speed, 4)), Mathf.PI * 2);
                    float bounce = .5f + .5f * Mathf.Sin(phase + detailIndex * .63f);
                    float flick = bounce * bounce * (8 + Mathf.Min(10, speed * 3)) - 2;
                    transform.localRotation = Quaternion.AngleAxis(detailIndex == 0 ? -flick : flick, axle);
                    return;
                case Kind.BunnyEar:
                    // Two short twitches followed by a long rest. The folded
                    // ear rebounds later and travels farther than the tall one.
                    float ear = Mathf.Repeat(Time.unscaledTime - .12f * detailIndex, 3.35f);
                    float twitch = Mathf.Sin(ear * 19) * Mathf.Exp(-ear * 3.6f);
                    float bob = Mathf.Sin(Time.unscaledTime * 3.1f + detailIndex) * (2 + Mathf.Min(speed, 3));
                    transform.localRotation = Quaternion.AngleAxis(bob + (detailIndex == 0 ? 12 : -19) * twitch, axle);
                    return;
                case Kind.SwanWing:
                    phase = Mathf.Repeat(phase + dt * (1.68f + .32f * speed), 2 * Mathf.PI);
                    float lift = Mathf.Pow(.5f - .5f * Mathf.Cos(phase), 1.8f);
                    transform.localRotation = Quaternion.AngleAxis((detailIndex == 0 ? 1 : -1) * (13*lift - 3), axle);
                    return;
                case Kind.ApronTie:
                    float swing = Mathf.Sin(Time.unscaledTime * 2.9f + detailIndex * .83f);
                    float breeze = Mathf.Sin(Time.unscaledTime * 5.8f + detailIndex) * 2.1f;
                    transform.localRotation = Quaternion.AngleAxis((7 + Mathf.Min(5, speed*2)) * swing + breeze, axle);
                    return;
                case Kind.MothWing:
                    phase = Mathf.Repeat(phase + dt * (3.9f + .85f * speed), Mathf.PI * 2);
                    float flutter = 13f * Mathf.Sin(phase) + 3.5f * Mathf.Sin(phase * 2);
                    transform.localRotation = Quaternion.AngleAxis(detailIndex == 0 ? flutter : -flutter, axle);
                    return;
                case Kind.Carousel:
                    // The four horses orbit the same spindle. Opposite pairs
                    // rise and fall together, with the poles sliding in the roof.
                    float ride = Time.unscaledTime * .86f;
                    transform.localRotation = Quaternion.AngleAxis(ride * Mathf.Rad2Deg, axle);
                    transform.localPosition = anchor + axle * (.014f * Mathf.Sin(ride * 4 + detailIndex * Mathf.PI));
                    return;
                case Kind.Windup:
                    float tick = Time.unscaledTime * 1.8f;
                    float turn = Mathf.Floor(tick) + Mathf.SmoothStep(0, 1, Mathf.Repeat(tick, 1) * 2.2f);
                    transform.localRotation = Quaternion.AngleAxis(-22.5f * turn, axle);
                    return;
                case Kind.Flipper:
                    phase = Mathf.Repeat(phase + dt * (3.4f + .85f * speed), Mathf.PI * 2);
                    transform.localRotation = Quaternion.AngleAxis(15f * Mathf.Sin(phase), axle);
                    return;
                case Kind.Steam:
                    // Two wisps rise out of phase. Their narrow bases stay in the cream.
                    float curl = 2.6f * Time.unscaledTime + axle.x * 1.25f;
                    transform.localPosition = anchor + new Vector3(.01f * Mathf.Sin(curl), .009f * (1f + Mathf.Cos(curl)), 0);
                    transform.localScale = new Vector3(1, .98f + .18f * Mathf.Cos(curl), 1);
                    return;
                case Kind.Photo:
                    transform.localPosition = anchor + axle * (.103f * (signal ? signal.PhotoFeed : 0));
                    return;
                case Kind.Lens:
                    phase = Mathf.Repeat(phase + dt * (1.9f + 2.1f * level + .35f * speed), Mathf.PI * 2);
                    float focus = .5f - .5f * Mathf.Cos(phase);
                    transform.localPosition = anchor + axle * (.014f * focus * focus);
                    return;
                case Kind.Needle:
                    float reading = Mathf.Clamp01(.13f + .13f * speed + .56f * level
                        + (.07f + .13f * level) * Mathf.Sin(Time.unscaledTime * 8f));
                    transform.localRotation = Quaternion.AngleAxis(Mathf.Lerp(-23f, 23f, reading), axle);
                    return;
                case Kind.Disc: rate = 115 + 10 * speed; break;
                case Kind.Rotor: rate = -52 - 12 * speed; break;
                case Kind.Reel: rate = 44 + 105 * level + 10 * speed; break;
                case Kind.Orbit: rate = 24 + 20 * level + 7 * speed; break;
                case Kind.Metronome:
                    transform.localRotation = Quaternion.AngleAxis(21f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f), axle);
                    return;
                case Kind.Clock:
                    transform.localRotation = Quaternion.AngleAxis(-6f * (Time.unscaledTime % 60), axle);
                    return;
                default: rate = 35 + 18 * speed; break; // Otto's winding key
            }
            angle = Mathf.Repeat(angle + rate * dt, 360f);
            transform.localRotation = Quaternion.AngleAxis(angle, axle);
        }

        void FollowThrough(Vector3 velocity, Vector3 acceleration, float dt)
        {
            float speed = Mathf.Min(new Vector2(velocity.x, velocity.z).magnitude, 3f);
            phase = Mathf.Repeat(phase + speed * 5f * dt, 2f * Mathf.PI);
            float ripple = Mathf.Sin(phase + detailIndex * 1.35f) * speed;
            Vector3 drag = velocity * 3f + acceleration * .65f;
            float side = detailIndex == 0 ? 1f : -1f;
            if (kind == Kind.Bloom)
            {
                // Cut stems bend from below the basket rim, each with a different length.
                Spring(new Vector3(-drag.z + ripple * 2, 0, drag.x + ripple * 3),
                    135f + detailIndex * 29f, 15f, dt);
            }
            else if (kind == Kind.Ribbon)
            {
                // Keep the free ends behind the curved apron and the diadem.
                Spring(new Vector3(4 * speed + drag.z + ripple * 2, 0, -drag.x + ripple * 4),
                    180f, 24f, dt);
                tilt.x = Mathf.Max(0, tilt.x);
            }
            else
            {
                // Heavy braids can trail behind, but must not swing into the head.
                Spring(new Vector3(drag.z, 0, -drag.x + side * (speed * 2 + ripple)),
                    97f, 13f, dt);
                tilt.x = Mathf.Max(-3, tilt.x);
                tilt.z = side * Mathf.Max(-1, side * tilt.z);
            }
            transform.localRotation = Quaternion.Euler(tilt);
        }

        void Swing(Vector3 velocity, Vector3 acceleration, float dt)
        {
            bool plume = kind == Kind.Plume;
            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            phase = Mathf.Repeat(phase + speed * 4.5f * dt, 2f * Mathf.PI);
            // A weighted pendant settles during steady travel and kicks forward on braking.
            float drag = plume ? 8f : kind == Kind.Pendant ? 1.7f : 5f;
            Vector3 target = Vector3.Cross(restDirection, -velocity * drag - acceleration * .55f);
            target.z += Mathf.Sin(phase) * Mathf.Min(speed, 3f) * (plume ? 1.8f : .9f);
            // A pinned lantern can only swing along the coat, never through it.
            if (kind == Kind.Pendant && axle != Vector3.zero)
                target = Vector3.Project(target, axle);
            float limit = plume ? 25f : 16f;
            if (signal)
            {
                // Keep the fan clear of the top hat and the ribbons outside the coat.
                limit = kind == Kind.Sway ? 9f : 14f;
                if (kind == Kind.Sway) target.x = Mathf.Max(target.x, 0);
            }
            Spring(target, plume ? 165f : 115f, limit, dt);
            transform.localRotation = Quaternion.AngleAxis(tilt.magnitude, tilt.normalized);
        }

        void Spring(Vector3 target, float stiffness, float limit, float dt)
        {
            target = Vector3.ClampMagnitude(target, limit);
            // A lightly damped spring lets the detail travel past rest when its
            // socket stops. Short integration steps keep the rebound stable at low FPS.
            int steps = Mathf.CeilToInt(dt * 90f);
            float step = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                angularVelocity += ((target - tilt) * stiffness - angularVelocity * 9f) * step;
                tilt += angularVelocity * step;
            }
            tilt = Vector3.ClampMagnitude(tilt, limit);
        }
    }
}
