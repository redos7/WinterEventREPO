using System;
using UnityEngine;

namespace StarlightCabaret
{
    // The screen and live PA share a single outdoor voice each. Its reflections
    // read the dry signal's history, so a seek can never move one echo relative
    // to another. Unity still pans that voice toward the door or the glass.
    internal sealed class EstateSpeaker : MonoBehaviour
    {
        volatile EstateMix mix;
        volatile bool silent;

        internal float Set(Vector3 ears, AudioSource source, float level)
        {
            if (level <= 0 && source.volume == 0)
            {
                // A virtual source may stop receiving audio callbacks. Discard
                // its old tail before stepping outside or playing a new track.
                if (!silent && mix != null) mix.Reset();
                silent = true;
                return 0;
            }
            StagePA.Estate(ears, out var from, out float direct, out float air, out float slap,
                           out float cutoff, out float spread);
            source.transform.position = CabaretPlugin.Origin + from;
            source.spread = spread;
            int rate = AudioSettings.outputSampleRate;
            if (rate <= 0) return 0;
            if (mix == null || mix.Rate != rate) mix = new EstateMix(rate);
            float gain = mix.Set(direct, air, slap, cutoff);
            silent = false;
            return Mathf.Clamp01(level * gain / StagePA.Lift);
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            // No Unity calls or allocations on the audio thread.
            var current = mix;
            if (current != null && !silent) current.Process(data, channels);
            else Array.Clear(data, 0, data.Length);
        }
    }
}
