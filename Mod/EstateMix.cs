using System;

namespace StarlightCabaret
{
    // The hall heard out of doors reads one signal: what the direct voice is
    // given to play, before its low-pass, written here on that voice's audio
    // thread. The air and echo voices (EstateTap) play it back a fixed number
    // of samples later through 2.32's own Unity filters, so a seek on the
    // direct voice can never move one part relative to another, and nothing
    // besides the direct voice reads the PA's clip (StagePA.Keep has no echo
    // or air cursor to put back in step).
    //
    // History: 2.34.1 folded the three voices into five mono taps (the tail
    // stopped at 447 ms); 2.34.11 brought back a low-pass, a slap-back and a
    // Freeverb of its own, measured close to but not the same as 2.32 (tail
    // 3 dB loud, L/R correlation 0.96 against 0.81). 2.34.12 plays 2.32's
    // AudioLowPassFilter/AudioReverbFilter chain again on this one signal;
    // 2.34.15 keeps the signal itself here (not the direct voice's panned
    // block) and lets each voice's own gain and panning shape it (EstateSpeaker).
    internal sealed class EstateFeed
    {
        internal const int Size = 1 << 15, Mask = Size - 1;
        internal readonly float[] Samples = new float[Size];
        long written;
        float over;
        internal long Written => System.Threading.Interlocked.Read(ref written);

        /// The direct voice's block, any channel count, and that voice's volume:
        /// the PA's mono clip itself is kept. Unity's panning gains are of one
        /// sign with a constant sum of squares, so the clip's sample is the
        /// block's sign times its length over the ears, over the volume
        /// (non-finite samples are dropped).
        internal void Write(float[] data, int channels, float volume)
        {
            if (channels < 1) return;
            // the volume is set once a frame: glide to it over ~2 ms, no steps
            float target = volume > 1e-4f ? Math.Min(1e4f, 1 / volume) : 0, glide = .01f;
            long w = written;
            for (int i = 0; i + channels <= data.Length; i += channels)
            {
                float sum = 0, power = 0;
                for (int c = 0; c < channels; ++c) { float d = data[i + c]; sum += d; power += d * d; }
                over += (target - over) * glide;
                float sample = (sum < 0 ? -1 : 1) * (float)Math.Sqrt(power) * over;
                if (float.IsNaN(sample) || float.IsInfinity(sample)) sample = 0;
                Samples[w & Mask] = sample; w++;
            }
            System.Threading.Interlocked.Exchange(ref written, w);
        }
    }

    // A reader of the feed a fixed lag behind its writer. Its cursor runs on
    // by the block it is asked for; it is moved only when the writer has gone
    // more than a block away from the lag (a new feed, a voice that was
    // virtual), never on the one-block wobble of which voice the mixer runs
    // first.
    internal sealed class FeedReader
    {
        long read = -1;
        EstateFeed from;

        /// Mono: the first frames of data.
        internal void Read(EstateFeed feed, int lag, float[] data, int frames)
        {
            if (feed == null) { from = null; Array.Clear(data, 0, frames); return; }
            long written = feed.Written, want = written - lag;
            if (feed != from || read < want - frames || read > want + frames) { from = feed; read = want; }
            for (int i = 0; i < frames; i++)
            {
                long at = read++;
                data[i] = at >= 0 && at < written && written - at < EstateFeed.Size ? feed.Samples[at & EstateFeed.Mask] : 0;
            }
        }
    }
}
