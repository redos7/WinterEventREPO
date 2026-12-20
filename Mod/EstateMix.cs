using System;

namespace StarlightCabaret
{
    // The hall heard out of doors, on the direct voice's audio thread: the way
    // through the door or the glass (a steep low-pass), the slap-back off the
    // estate (120 ms, duller) and, for the wide voice beside it (EstateAir), the
    // dull feed its reverberation is made from. Every part reads one signal's
    // history, so a seek can never move one part relative to another.
    //
    // 2.34.1 had folded all three into five mono taps ending at 447 ms: out of
    // doors the tail stopped there, 15 dB under 2.32's and the top came through
    // two gentle poles. Measured against 2.32 in the game (2.34.6).
    internal sealed class EstateMix
    {
        internal readonly int Rate;
        readonly int echo;
        readonly float[] history;
        int cursor;
        readonly float glide;
        volatile float cutoffTarget = 8000, directTarget = 1, slapTarget;
        volatile bool clear;
        float cutoff = 8000, direct = 1, slap;
        int recompute;
        Lowpass tone, dull;

        // What EstateAir reads: the dull signal, written here, read there.
        internal const int FeedSize = 1 << 15, FeedMask = FeedSize - 1;
        internal readonly float[] Feed = new float[FeedSize];
        long written;
        internal long Written => System.Threading.Interlocked.Read(ref written);

        internal EstateMix(int rate)
        {
            Rate = rate;
            echo = Math.Max(1, rate * 120 / 1000);
            history = new float[echo + 1];
            glide = 1 - (float)Math.Exp(-1.0 / (.07 * rate));
        }

        /// The proportions on the direct voice (its own source volume carries
        /// direct+slap); returns that sum.
        internal float Set(float direct, float reflected, float cutoff)
        {
            float total = Math.Max(.0001f, direct + reflected);
            directTarget = direct / total;
            slapTarget = reflected / total;
            cutoffTarget = cutoff;
            return total;
        }

        internal void Reset() => clear = true;

        // Two biquads, 24 dB an octave (Butterworth), the old AudioLowPassFilter's
        // steepness rather than a one-pole's 6.
        struct Biquad
        {
            float b0, b1, b2, a1, a2, z1, z2;
            internal void Low(float fs, float f, float q)
            {
                double w = 2 * Math.PI * Math.Min(f, fs * .45f) / fs, c = Math.Cos(w), al = Math.Sin(w) / (2 * q), a0 = 1 + al;
                b0 = (float)((1 - c) / 2 / a0); b1 = (float)((1 - c) / a0); b2 = b0;
                a1 = (float)(-2 * c / a0); a2 = (float)((1 - al) / a0);
            }
            internal float Run(float x) { float y = b0 * x + z1; z1 = b1 * x - a1 * y + z2; z2 = b2 * x - a2 * y; return y; }
            internal void Clear() { z1 = z2 = 0; }
        }
        struct Lowpass
        {
            Biquad a, b;
            internal void At(float fs, float f) { a.Low(fs, f, .5412f); b.Low(fs, f, 1.3066f); }
            internal float Run(float x) => b.Run(a.Run(x));
            internal void Clear() { a.Clear(); b.Clear(); }
        }

        internal void Process(float[] data, int channels)
        {
            if (channels < 1) return;
            if (clear)
            {
                clear = false;
                Array.Clear(history, 0, history.Length);
                tone.Clear(); dull.Clear();
                recompute = 0;
            }
            float nextCut = cutoffTarget, nextDirect = directTarget, nextSlap = slapTarget;
            long w = written;
            for (int i = 0; i < data.Length; i += channels)
            {
                direct += (nextDirect - direct) * glide;
                slap += (nextSlap - slap) * glide;
                if (--recompute <= 0)
                {
                    // the corner glides in the log domain, its filters retuned every 32 samples
                    recompute = 32;
                    cutoff = (float)Math.Exp(Math.Log(Math.Max(100, cutoff)) + (Math.Log(Math.Max(100, nextCut)) - Math.Log(Math.Max(100, cutoff))) * (1 - Math.Exp(-32.0 / (.25 * Rate))));
                    tone.At(Rate, cutoff);
                    dull.At(Rate, Math.Max(220, cutoff * .6f));
                }
                float sample = 0;
                for (int c = 0; c < channels; ++c) sample += data[i + c];
                sample /= channels;
                if (float.IsNaN(sample) || float.IsInfinity(sample)) sample = 0;
                float body = tone.Run(sample), soft = dull.Run(sample);
                int back = cursor - echo; if (back < 0) back += history.Length;
                float value = body * direct + slap * history[back];
                history[cursor] = soft;
                if (++cursor == history.Length) cursor = 0;
                Feed[w & FeedMask] = soft; w++;
                for (int c = 0; c < channels; ++c) data[i + c] = value;
            }
            System.Threading.Interlocked.Exchange(ref written, w);
        }
    }

    // The estate's reverberation, wide (2.32's air voice: decay 1.6 s, the top
    // dying faster, 60 ms before it starts). A Freeverb-style network, its two
    // ears tuned apart so the tail does not sit in one point.
    internal sealed class EstateReverb
    {
        static readonly int[] Combs = { 1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617 };
        static readonly int[] Passes = { 556, 441, 341, 225 };
        const int Spread = 23;
        readonly float[][] comb = new float[16][];
        readonly int[] combAt = new int[16];
        readonly float[] feedback = new float[16], store = new float[16];
        readonly float[][] pass = new float[8][];
        readonly int[] passAt = new int[8];
        const float Damp = .38f, Input = .015f;

        internal EstateReverb(int rate, float decay)
        {
            double scale = rate / 44100.0;
            late = new float[Math.Max(1, rate * 7 / 1000)];
            for (int s = 0; s < 2; s++)
            {
                // the right ear's network is 11% longer and starts 7 ms later: on a
                // signal with little above a few hundred hertz a Freeverb's 23-sample
                // spread left both ears the same (L/R correlation 0.98, measured)
                double ear = s == 0 ? 1 : 1.11;
                for (int k = 0; k < 8; k++)
                {
                    int n = Math.Max(1, (int)((Combs[k] * ear + s * Spread) * scale));
                    comb[s * 8 + k] = new float[n];
                    feedback[s * 8 + k] = (float)Math.Pow(10, -3.0 * n / (decay * rate));
                }
                for (int k = 0; k < 4; k++) pass[s * 4 + k] = new float[Math.Max(1, (int)((Passes[k] * ear + s * Spread) * scale))];
            }
        }

        readonly float[] late;
        int lateAt;

        internal void Clear()
        {
            Array.Clear(late, 0, late.Length);
            foreach (var b in comb) Array.Clear(b, 0, b.Length);
            foreach (var b in pass) Array.Clear(b, 0, b.Length);
            Array.Clear(store, 0, store.Length);
        }

        internal void Run(float x, out float left, out float right)
        {
            x *= Input;
            left = Ear(0, x); float r = Ear(1, x); right = late[lateAt]; late[lateAt] = r; if (++lateAt == late.Length) lateAt = 0;
        }

        float Ear(int s, float x)
        {
            float o = 0;
            for (int k = s * 8; k < s * 8 + 8; k++)
            {
                var b = comb[k]; int at = combAt[k];
                float y = b[at];
                store[k] = y * (1 - Damp) + store[k] * Damp;
                b[at] = x + store[k] * feedback[k];
                if (++at == b.Length) at = 0; combAt[k] = at;
                o += y;
            }
            for (int k = s * 4; k < s * 4 + 4; k++)
            {
                var b = pass[k]; int at = passAt[k];
                float held = b[at];
                b[at] = o + held * .5f;
                o = held - o;
                if (++at == b.Length) at = 0; passAt[k] = at;
            }
            return o;
        }
    }
}
