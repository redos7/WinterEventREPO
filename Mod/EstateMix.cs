using System;

namespace StarlightCabaret
{
    internal sealed class EstateMix
    {
        internal readonly int Rate;
        readonly int early, middle, echo, far, wall, last;
        readonly float[] history;
        int cursor;
        readonly float glide;
        volatile float poleTarget, tailTarget, echoTarget;
        volatile bool clear;
        float pole, tail, slap, low, body;

        internal EstateMix(int rate)
        {
            Rate = rate;
            // Irregular tap spacing keeps the returns from ringing at one pitch.
            int Samples(int milliseconds) => Math.Max(1, rate * milliseconds / 1000);
            early = Samples(57); middle = Samples(93); echo = Samples(120);
            far = Samples(171); wall = Samples(263); last = Samples(447);
            history = new float[last + 1];
            glide = 1 - (float)Math.Exp(-1.0 / (.07 * rate));
        }

        internal float Set(float direct, float air, float reflected, float cutoff)
        {
            // Keep the combined peak bounded even at the open door. The gain goes
            // on the source, the proportions and tone glide sample by sample.
            float total = Math.Max(.0001f, direct + .60f * air + .70f * reflected);
            tailTarget = .60f * air / total;
            echoTarget = .70f * reflected / total;
            // Two non-resonant poles. 1.55 keeps the combined corner near cutoff.
            poleTarget = 1 - (float)Math.Exp(-2 * Math.PI * 1.55 * cutoff / Rate);
            return total;
        }

        float Past(int delay)
        {
            int index = cursor - delay;
            return history[index < 0 ? index + history.Length : index];
        }

        internal void Reset() => clear = true;

        internal void Process(float[] data, int channels)
        {
            if (channels < 1) return;
            if (clear)
            {
                clear = false;
                Array.Clear(history, 0, history.Length);
                low = body = pole = tail = slap = 0;
            }
            float nextPole = poleTarget, nextTail = tailTarget, nextSlap = echoTarget;
            for (int i = 0; i < data.Length; i += channels)
            {
                pole += (nextPole - pole) * glide;
                tail += (nextTail - tail) * glide;
                slap += (nextSlap - slap) * glide;
                // One spatial source. Downmix a stereo feed before the delay line.
                float sample = 0;
                for (int c = 0; c < channels; ++c) sample += data[i + c];
                low += pole * (sample / channels - low);
                body += pole * (low - body);
                float diffuse = .40f * Past(early) + .28f * Past(middle) + .17f * Past(far)
                              + .10f * Past(wall) + .05f * Past(last);
                float value = body * (1 - tail - slap) + tail * diffuse + slap * Past(echo);
                history[cursor] = body;
                if (++cursor == history.Length) cursor = 0;
                for (int c = 0; c < channels; ++c) data[i + c] = value;
            }
        }
    }
}
