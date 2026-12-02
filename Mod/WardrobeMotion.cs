using UnityEngine;

namespace StarlightCabaret
{
    // Sample after the guest rig and the stock animation have placed the socket.
    [DefaultExecutionOrder(500)]
    internal sealed class WardrobeMotion : MonoBehaviour
    {
        internal enum Kind { None, Plume, Pendant, Candle, Key }

        Kind kind;
        int candleIndex;
        Light glow;
        Vector3 restDirection, axle;
        Vector3 previousPosition, worldVelocity, tilt, angularVelocity;
        float phase, keyAngle, flickerOffset;
        bool sampled;

        internal void Configure(Kind motion, Vector3 axis, int index)
        {
            kind = motion;
            if (kind == Kind.Candle)
            {
                candleIndex = index;
                glow = WardrobeCandles.AddGlow(gameObject, index);
                flickerOffset = Mathf.Repeat(transform.parent.GetInstanceID() * .013f, 31f);
            }
            else if (kind == Kind.Key) axle = axis.normalized;
            else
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
                WardrobeCandles.Animate(transform, candleIndex, velocity, time);
                WardrobeCandles.Flicker(glow, time);
            }
            else if (kind == Kind.Key)
            {
                keyAngle = Mathf.Repeat(keyAngle + (35f + 18f * velocity.magnitude) * dt, 360f);
                transform.localRotation = Quaternion.AngleAxis(keyAngle, axle);
            }
            else
                Swing(velocity, dt);
        }

        void Swing(Vector3 velocity, float dt)
        {
            bool plume = kind == Kind.Plume;
            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            phase = Mathf.Repeat(phase + speed * 4.5f * dt, 2f * Mathf.PI);
            Vector3 target = Vector3.Cross(restDirection, -velocity) * (plume ? 8f : 5f);
            target.z += Mathf.Sin(phase) * Mathf.Min(speed, 3f) * (plume ? 1.8f : .9f);
            target = Vector3.ClampMagnitude(target, plume ? 25f : 16f);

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
            transform.localRotation = Quaternion.AngleAxis(tilt.magnitude, tilt.normalized);
        }
    }
}
