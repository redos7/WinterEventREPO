using System;

namespace StarlightCabaret
{
    // Single producer (deck mix or one playback DSP stream). The render
    // thread reads the latest counters and packed levels, never the audio buffers.
    internal sealed class DjBeat
    {
        readonly int window;
        readonly float bass, dc;
        float low, smooth, floor, energy, broadband, sideEnergy, average, previous;
        int count, lockout;
        internal volatile float Rms;
        internal volatile int Hits;
        internal volatile int Spectrum, Windows;
        // 2.30: per 20 ms window, the onset strength (rise of the log bass and broadband power) and the level, for the
        // hall's tempo (HallTempo). Window w is at [w & 255]; Windows is bumped after it is written.
        internal readonly float[] OnsetRing = new float[256], LevelRing = new float[256];
        float logBass, logWide;
        readonly float[] logBand = new float[7];
        // Onset weights per band (63 Hz .. 4 kHz): the snare's body and crack (500 Hz .. 1 kHz) most, the kick a little less (a
        // break's syncopated kicks must not outvote its backbeat), the hi-hats least.
        static readonly float[] BandWeight = { .6f, .7f, .8f, 1f, 1f, .8f, .4f };

        // Octave-spaced constant-Q bandpasses for the seven columns on Prism.
        // Each biquad keeps its own delay state across arbitrary DSP block boundaries.
        struct Band
        {
            float b, a1, a2, z1, z2, sum;

            internal Band(int rate, int hz) : this()
            {
                double w = Math.PI * 2 * hz / rate;
                double alpha = Math.Sin(w) / 2.8;
                b = (float)(alpha / (1 + alpha));
                a1 = (float)(2 * Math.Cos(w) / (1 + alpha));
                a2 = (float)((1 - alpha) / (1 + alpha));
            }

            internal void Sample(float x)
            {
                float y = b * x + z1;
                z1 = a1 * y + z2;
                z2 = -b * x - a2 * y;
                sum += y * y;
            }

            internal float Power(int samples) => sum / samples;
            internal int Level(int samples)
            {
                // Map -50 to -14 dBFS onto 15 steps, with a floor for room noise.
                double db = 10 * Math.Log10(sum / samples + 1e-10);
                double level = (db + 50) * (15 / 36.0);
                sum = 0;
                return Math.Min(15, Math.Max(0, (int)Math.Round(level)));
            }
        }

        readonly Band[] bands = new Band[7];

        internal DjBeat(int rate)
        {
            window = Math.Max(1, rate / 50);
            for (int i = 0; i < bands.Length; i++) bands[i] = new Band(rate, 63 << i);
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
                // Mid² + side² is mean stereo power. Opposite-phase channels
                // must still register on a level meter even if the mono mix cancels.
                if (channels > 1)
                {
                    float side = (samples[i] - samples[i + 1]) * .5f * gain;
                    sideEnergy += side * side;
                }
                for (int k = 0; k < bands.Length; k++) bands[k].Sample(x);
                broadband += x * x;
                low += bass * (x - low);
                smooth += bass * (low - smooth);
                floor += dc * (smooth - floor);
                float band = smooth - floor;
                energy += band * band;
                if (++count < window) continue;

                // Compare 20 ms of bass to both the previous window and the
                // trailing programme. A sustained note only has one attack.
                // 2.30: the onset strength of the window, a weighted rise of the log energy band by band (a "spectral flux"),
                // so a snare or a break's ghost notes count as well as a kick. Read before Level() empties the bands.
                float flux = 0;
                for (int k = 0; k < bands.Length; k++)
                {
                    float lv = (float)Math.Log(1 + 2e4 * bands[k].Power(count));
                    flux += BandWeight[k] * Math.Max(0, lv - logBand[k]);
                    logBand[k] = lv;
                }
                int spectrum = 0;
                for (int k = 0; k < bands.Length; k++) spectrum |= bands[k].Level(count) << (4 * k);
                Rms = (float)Math.Sqrt((broadband + sideEnergy) / count);
                Spectrum = spectrum;
                float power = energy / count;
                float lb = (float)Math.Log(1 + 4000 * power), lw = (float)Math.Log(1 + 400 * broadband / count);
                OnsetRing[Windows & 255] = .3f * Math.Max(0, lb - logBass) + .2f * Math.Max(0, lw - logWide) + .4f * flux;
                LevelRing[Windows & 255] = Rms;
                logBass = lb; logWide = lw;
                ++Windows;
                if (lockout > 0) --lockout;
                if (lockout == 0 && energy > .015f * broadband && power > .000045f && power > average * 2.1f && power > previous * 1.45f)
                {
                    ++Hits;
                    lockout = 10;
                }
                average += .055f * (power - average);
                previous = power;
                energy = broadband = sideEnergy = 0;
                count = 0;
            }
        }
    }
}
