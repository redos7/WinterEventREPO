using UnityEngine;

namespace StarlightCabaret
{
    // Sample after the guest rig and the stock animation have placed the socket.
    [DefaultExecutionOrder(500)]
    internal sealed class WardrobeMotion : MonoBehaviour
    {
        internal enum Kind { None, Plume, Pendant, Candle, Key, Disc, Rotor, Lens, Reel, Needle, Clock, Sway, Orbit, Metronome, Photo }

        Kind kind;
        StaffWardrobeGlow signal;
        Vector3 anchor;
        int candleIndex;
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
            if (kind == Kind.Candle)
            {
                candleIndex = index;
                glow = WardrobeCandles.AddGlow(gameObject, index);
                flickerOffset = Mathf.Repeat(transform.parent.GetInstanceID() * .013f, 31f);
            }
            else if (kind == Kind.Plume || kind == Kind.Pendant || kind == Kind.Sway)
                restDirection = GetComponent<MeshFilter>().sharedMesh.bounds.center.normalized;
        }

        void OnEnable() => sampled = false;

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            Vector3 position = transform.position;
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

            worldVelocity = Vector3.Lerp(worldVelocity, Vector3.ClampMagnitude(delta / dt, 6f),
                1f - Mathf.Exp(-14f * dt));
            Vector3 velocity = transform.parent.InverseTransformDirection(worldVelocity);
            if (kind == Kind.Candle)
            {
                float time = Time.unscaledTime + flickerOffset;
                WardrobeCandles.Animate(transform, candleIndex, velocity, time, glow);
            }
            else if (kind == Kind.Plume || kind == Kind.Pendant || kind == Kind.Sway)
                Swing(velocity, dt);
            else
                Mechanism(velocity.magnitude, dt);
        }

        void Mechanism(float speed, float dt)
        {
            float level = signal ? signal.Activity : 0;
            float rate;
            switch (kind)
            {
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

        void Swing(Vector3 velocity, float dt)
        {
            bool plume = kind == Kind.Plume;
            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            phase = Mathf.Repeat(phase + speed * 4.5f * dt, 2f * Mathf.PI);
            Vector3 target = Vector3.Cross(restDirection, -velocity) * (plume ? 8f : 5f);
            target.z += Mathf.Sin(phase) * Mathf.Min(speed, 3f) * (plume ? 1.8f : .9f);
            float limit = plume ? 25f : 16f;
            if (signal)
            {
                // Keep the fan clear of the top hat and the ribbons outside the coat.
                limit = kind == Kind.Sway ? 9f : 14f;
                if (kind == Kind.Sway) target.x = Mathf.Max(target.x, 0);
            }
            target = Vector3.ClampMagnitude(target, limit);

            // A lightly damped spring lets the detail travel past rest when its
            // socket stops. Short integration steps keep the rebound stable at low FPS.
            int steps = Mathf.CeilToInt(dt * 90f);
            float step = dt / steps;
            float stiffness = plume ? 165f : 115f;
            for (int i = 0; i < steps; i++)
            {
                angularVelocity += ((target - tilt) * stiffness - angularVelocity * 9f) * step;
                tilt += angularVelocity * step;
            }
            if (signal) tilt = Vector3.ClampMagnitude(tilt, limit);
            transform.localRotation = Quaternion.AngleAxis(tilt.magnitude, tilt.normalized);
        }
    }
}
