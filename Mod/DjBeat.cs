using System;

namespace StarlightCabaret
{
    // Single producer (deck mix or one playback DSP stream). Only the hit counter
    // crosses to the render thread. A missed frame never queues a sequence of flashes.
    internal sealed class DjBeat
    {
        readonly int window;
        readonly float bass, dc;
        float low, smooth, floor, energy, broadband, average, previous;
        int count, lockout;
        internal volatile int Hits;

        internal DjBeat(int rate)
        {
            window = Math.Max(1, rate / 50);
            bass = 1 - (float)Math.Exp(-2 * Math.PI * 145 / rate);
            dc = 1 - (float)Math.Exp(-2 * Math.PI * 32 / rate);
        }

        internal void Read(float[] samples, int channels, float gain)
        {
            if (channels < 1) return;
            for (int i = 0; i + channels <= samples.Length; i += channels)
            {
                float x = channels == 1 ? samples[i] : (samples[i] + samples[i + 1]) * .5f;
                x *= gain;
                broadband += x * x;
                low += bass * (x - low);
                smooth += bass * (low - smooth);
                floor += dc * (smooth - floor);
                float band = smooth - floor;
                energy += band * band;
                if (++count < window) continue;

                // Compare 20 ms of bass to both the previous window and the
                // trailing programme. A sustained note only has one attack.
                float power = energy / count;
                if (lockout > 0) --lockout;
                if (lockout == 0 && energy > .015f * broadband && power > .000045f && power > average * 2.1f && power > previous * 1.45f)
                {
                    ++Hits;
                    lockout = 10;
                }
                average += .055f * (power - average);
                previous = power;
                energy = broadband = 0;
                count = 0;
            }
        }
    }
}
