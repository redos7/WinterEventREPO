using System;

namespace StarlightCabaret
{
    // These trims are applied once on PCM decode. Short mechanical clicks have
    // little sustain. Only lift takes where the sample peaks leave the headroom.
    internal static class EffectLevels
    {
        internal static float ClipGain(string label) => label switch
        {
            "foley-safe" or "foley-tick" or "foley-clock" => 1.6f,
            "places-dial" or "foley-coin" or "stall-coin-clink" or "foley-page" => 1.25f,
            "fx_petard_thump" or "fx_petard_fuse_hiss" => 1.5f,
            _ => 1f
        };

        // The burst is already 25–30 m from the seats. Start the distance loss
        // beyond the front tables and fade out smoothly across the last 25 m.
        internal const float Range = 95f;
        internal static float Firework(float level, float distance, float glass, float walls)
        {
            float gain = 2f * level * Math.Min(1, 28f / Math.Max(1, distance));
            float fade = Math.Clamp((distance - 70f) / (Range - 70f), 0, 1);
            gain *= 1 - fade * fade * (3 - 2 * fade);
            return Math.Min(1, gain * (1 - .12f * glass) * (1 - .57f * walls));
        }
    }
}
