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
            // The volume of a close burst is already at the engine's limit of 1, so the salute gets louder in its samples.
            "fireworks_lift" or "fireworks_peony" or "fireworks_willow" or "fireworks_crackle" or "fireworks_glitter" => 1.7f,
            _ => 1f
        };

        internal const float Ceiling = .97f;
        // Turns down only the few milliseconds around a peak that a trim pushed past full scale. The gain
        // glides in ahead of the attack and back out after it, so no sample is ever cut flat.
        internal static void Limit(float[] samples, int rate)
        {
            int ahead = Math.Max(1, rate / 2000);
            float release = 1 - (float)Math.Exp(-1.0 / (rate * .001)), held = 1, sum = 0;
            var line = new float[ahead];
            Array.Fill(line, 1f);
            sum = ahead;
            var need = new float[samples.Length];
            bool any = false;
            for (int i = 0; i < samples.Length; i++)
            {
                float x = Math.Abs(samples[i]);
                need[i] = x > Ceiling ? Ceiling / x : 1;
                any |= x > Ceiling;
            }
            if (!any) return;
            // Lowest gain wanted within the look-ahead, recovering slowly, then averaged over the same length.
            var gain = new float[samples.Length];
            for (int i = 0; i < samples.Length + ahead - 1; i++)
            {
                held += (1 - held) * release;
                if (i < samples.Length) held = Math.Min(held, need[i]);
                float low = held;
                for (int k = Math.Max(0, i - ahead + 1); k <= i && k < samples.Length; k++) low = Math.Min(low, need[k]);
                sum += low - line[i % ahead];
                line[i % ahead] = low;
                int at = i - ahead + 1;
                if (at >= 0) gain[at] = sum / ahead;
            }
            for (int i = 0; i < samples.Length; i++)
                samples[i] = Math.Clamp(samples[i] * gain[i], -Ceiling, Ceiling);
        }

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
