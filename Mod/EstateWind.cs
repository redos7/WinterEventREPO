using UnityEngine;

namespace StarlightCabaret
{
    // The snowbanks and their ripple map are baked in venue space (snow_grounds.py).
    // Moving snow can veer either side of that bearing. Smoke and sparks use m/s in world space.
    internal readonly struct EstateWind
    {
        internal static readonly Vector2 Prevailing = new Vector2(.8f, -.6f);
        internal readonly Vector3 Direction, Local, World;
        internal readonly float Gust;

        internal EstateWind(int clock, Quaternion rotation, float forcedGust)
        {
            // Whole cycles over a power-of-two number of milliseconds keep the breeze
            // continuous across both clock wraps, even in a very long-running room.
            float phase = (clock & 262143) * (2 * Mathf.PI / 262144);
            float turn = 14 * Mathf.Sin(8 * phase) + 5 * Mathf.Sin(22 * phase);
            Direction = Quaternion.AngleAxis(turn, Vector3.up) * new Vector3(Prevailing.x, 0, Prevailing.y);

            // Stagger the attacks. Even the latest gust has time to trail off before
            // the next window. The softer current underneath keeps the flakes moving.
            var pulse = new WinterNight(clock, 11, 8192);
            float age = pulse.Age / (2.8f + 1.25f * pulse.Sample(1));
            float swell = Mathf.SmoothStep(0, 1, age / .32f) * Mathf.SmoothStep(1, 0, (age - .32f) / .68f);
            float breeze = .08f + .05f * Mathf.Sin(31 * phase) + .03f * Mathf.Sin(57 * phase);
            Gust = forcedGust >= 0 ? Mathf.Clamp01(forcedGust) :
                Mathf.Lerp(breeze, .56f + .44f * pulse.Sample(2), swell);
            Local = Direction * (.22f + 1.16f * Gust);
            World = rotation * Local;
        }
    }
}
