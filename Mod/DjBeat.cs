using System;

namespace StarlightCabaret
{
    // Single producer (deck mix or one playback DSP stream). The render
    // thread reads the latest counters and packed levels, never the audio buffers.
    internal sealed class DjBeat
    {
        readonly int window;
        readonly float bass, dc;
        float low, smooth, floor, sideLow, sideSmooth, sideFloor, energy, broadband;
        float meanFlux, deviation, peakPower, meanPower, previousFlux;
        int count, lockout;
        internal volatile float Rms;
        internal volatile int Hits;
        internal volatile int Spectrum, Windows;
        // 2.30: per 20 ms window, the onset strength (rise of the log bass and broadband power) and the level, for the
        // hall's tempo (HallTempo). Window w is at [w & 255]; Windows is bumped after it is written.
        internal readonly float[] OnsetRing = new float[256], LevelRing = new float[256];
        // (2.35) The same window by register, for the light show (HallBeat): how much the bass (kick), the middle (snare, clap)
        // and the top (hats) rose, the bass's own level, the top's, and the seven bands' log levels (a change of chord).
        internal readonly float[] LowRing = new float[256], MidRing = new float[256], HighRing = new float[256], BassRing = new float[256], TopRing = new float[256];
        internal readonly float[][] BandRing = NewBands();
        static float[][] NewBands() { var r = new float[256][]; for (int i = 0; i < r.Length; i++) r[i] = new float[7]; return r; }
        float logBass, logWide;
        readonly float[] logBand = new float[7];
        // Onset weights per band (63 Hz .. 4 kHz): the snare's body and crack (500 Hz .. 1 kHz) most, the kick a little less (a
        // break's syncopated kicks must not outvote its backbeat), the hi-hats least.
        static readonly float[] BandWeight = { .6f, .7f, .8f, 1f, 1f, .8f, .4f };

        // Octave-spaced constant-Q bandpasses for the seven columns on Prism.
        // Each biquad keeps its own delay state across arbitrary DSP block boundaries.
        struct Band
        {
            float b, a1, a2, z1, z2, side1, side2, sum;

            internal Band(int rate, int hz) : this()
            {
                double w = Math.PI * 2 * hz / rate;
                double alpha = Math.Sin(w) / 2.8;
                b = (float)(alpha / (1 + alpha));
                a1 = (float)(2 * Math.Cos(w) / (1 + alpha));
                a2 = (float)((1 - alpha) / (1 + alpha));
            }

            internal void Sample(float x, float side)
            {
                float y = b * x + z1;
                z1 = a1 * y + z2;
                z2 = -b * x - a2 * y;
                float s = b * side + side1;
                side1 = a1 * s + side2;
                side2 = -b * s - a2 * side1;
                sum += y * y + s * s;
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
                // Mid and side have independent filter histories. Adding their powers preserves
                // panned and phase-inverted notes without double-counting centred instruments.
                float left = samples[i] * gain, right = channels == 1 ? left : samples[i + 1] * gain;
                if (!float.IsFinite(left) || !float.IsFinite(right)) left = right = 0;
                float x = (left + right) * .5f, side = (left - right) * .5f;
                for (int k = 0; k < bands.Length; k++) bands[k].Sample(x, side);
                broadband += x*x + side*side;
                low += bass * (x - low);
                smooth += bass * (low - smooth);
                floor += dc * (smooth - floor);
                sideLow += bass * (side - sideLow);
                sideSmooth += bass * (sideLow - sideSmooth);
                sideFloor += dc * (sideSmooth - sideFloor);
                float midBass = smooth - floor, sideBass = sideSmooth - sideFloor;
                energy += midBass*midBass + sideBass*sideBass;
                if (++count < window) continue;

                // Move the log floor with the recent programme, without changing the actual
                // volume, spectrum meter or playback. Keep a floor for near-silent inputs.
                float wide = broadband / count;
                peakPower = Math.Max(wide, peakPower * .98f);
                float scale = Math.Min(256, Math.Max(1, .0004f / (peakPower + 1e-9f)));
                float flux = 0, mid = 0, high = 0; int slot = Windows & 255; var tint = BandRing[slot];
                TopRing[slot] = (float)Math.Sqrt(bands[5].Power(count) + bands[6].Power(count));
                for (int k = 0; k < bands.Length; k++)
                {
                    float lv = (float)Math.Log(1 + 2e4 * scale * bands[k].Power(count)), rise = Math.Max(0, lv - logBand[k]);
                    flux += BandWeight[k] * rise; tint[k] = lv;
                    if (k == 3 || k == 4 || k == 5) mid += rise; else if (k == 6) high = rise;
                    logBand[k] = lv;
                }
                int spectrum = 0;
                for (int k = 0; k < bands.Length; k++) spectrum |= bands[k].Level(count) << (4 * k);
                Rms = (float)Math.Sqrt(wide);
                Spectrum = spectrum;
                float power = energy / count;
                float lb = (float)Math.Log(1 + 4000 * scale * power), lw = (float)Math.Log(1 + 400 * scale * wide);
                float onset = .3f * Math.Max(0, lb - logBass) + .2f * Math.Max(0, lw - logWide) + .4f * flux;
                OnsetRing[Windows & 255] = onset;
                LevelRing[Windows & 255] = Rms;
                LowRing[slot] = Math.Max(0, lb - logBass); MidRing[slot] = mid / 3; HighRing[slot] = high; BassRing[slot] = (float)Math.Sqrt(power);
                logBass = lb; logWide = lw;
                ++Windows;
                if (lockout > 0) --lockout;
                // The desk and wearable lamps use individual attacks, even before a
                // tempo locks. A rise must stand out from recent flux across the whole mix.
                float threshold = Math.Max(.075f, meanFlux + 2.4f * deviation);
                if (lockout == 0 && wide > 1e-7f && wide > peakPower * .065f && wide > meanPower * 1.22f &&
                    onset > threshold && onset > previousFlux * 1.15f)
                {
                    ++Hits;
                    lockout = 9;
                }
                deviation += .055f * (Math.Abs(onset - meanFlux) - deviation);
                meanFlux += .055f * (onset - meanFlux);
                meanPower += .09f * (wide - meanPower);
                previousFlux = onset;
                energy = broadband = 0;
                count = 0;
            }
        }
    }
}
