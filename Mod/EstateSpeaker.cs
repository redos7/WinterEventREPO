using System;
using UnityEngine;

namespace StarlightCabaret
{
    // The screen and live PA share a single outdoor voice each. Its reflections
    // read the dry signal's history, so a seek can never move one echo relative
    // to another. Unity still pans that voice toward the door or the glass.
    // Beside it a wide voice without a clip (EstateAir) carries the estate's
    // reverberation, made from the same history: nothing for StagePA.Keep to
    // put back in step, and the tail heard across the garden is stereo again.
    internal sealed class EstateSpeaker : MonoBehaviour
    {
        volatile EstateMix mix;
        volatile bool silent;
        AudioSource airSource;
        EstateAir air;
        AudioClip blank;

        void OnDestroy() { if (blank) Destroy(blank); }
        float airLevel;

        /// How loud the reverberation is for its share (calibrated in the game
        /// against 2.32's AudioReverbFilter voice, 2.34.6).
        internal static float AirGain = 2.4f;

        internal float Set(Vector3 ears, AudioSource source, float level)
        {
            if (!air) MakeAir(source);
            if (level <= 0 && source.volume == 0)
            {
                // A virtual source may stop receiving audio callbacks. Discard
                // its old tail before stepping outside or playing a new track.
                if (!silent && mix != null) mix.Reset();
                silent = true;
                Air(0, ears);
                return 0;
            }
            StagePA.Estate(ears, out var from, out float direct, out float wide, out float slap,
                           out float cutoff, out float spread);
            source.transform.position = CabaretPlugin.Origin + from;
            source.spread = spread;
            int rate = AudioSettings.outputSampleRate;
            if (rate <= 0) return 0;
            if (mix == null || mix.Rate != rate) mix = new EstateMix(rate);
            float gain = mix.Set(direct, slap, cutoff);
            silent = false;
            if (airSource) airSource.transform.position = CabaretPlugin.Origin + from;
            Air(Mathf.Clamp01(level * wide * AirGain / StagePA.Lift), ears);
            return Mathf.Clamp01(level * gain / StagePA.Lift);
        }

        void MakeAir(AudioSource source)
        {
            var go = new GameObject(source.name.Replace("direct", "air"));
            go.transform.SetParent(transform, false);
            airSource = go.AddMapSound(MapBus.Voice);
            airSource.spatialBlend = .5f;
            airSource.spread = 180;
            airSource.dopplerLevel = 0;
            airSource.priority = 255;
            airSource.volume = 0;
            airSource.loop = true;
            airSource.rolloffMode = AudioRolloffMode.Custom;
            airSource.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0, 1, 1));
            airSource.maxDistance = 500;
            // A silent stereo loop: without a clip Unity hands the filter one
            // channel and the two ears would be summed back to a point.
            int rate = Mathf.Max(8000, AudioSettings.outputSampleRate);
            blank = AudioClip.Create(go.name, rate, 2, rate, false);
            blank.SetData(new float[rate * 2], 0);
            airSource.clip = blank;
            air = go.AddComponent<EstateAir>();
            air.Owner = this;
            airSource.Play();
        }

        void Air(float want, Vector3 ears)
        {
            if (!airSource) return;
            airLevel = Mathf.Lerp(airLevel, want, 1 - Mathf.Exp(-Time.unscaledDeltaTime / .12f));
            if (want <= 0 && airLevel < .001f) airLevel = 0;
            airSource.volume = airLevel;
            airSource.priority = airLevel > 0 ? 17 : 255;
            if (!airSource.isPlaying) airSource.Play();
        }

        internal EstateMix Mix => silent ? null : mix;

        void OnAudioFilterRead(float[] data, int channels)
        {
            // No Unity calls or allocations on the audio thread.
            var current = mix;
            if (current != null && !silent) current.Process(data, channels);
            else Array.Clear(data, 0, data.Length);
        }
    }

    // The wide voice: plays no clip, makes the reverberation from what the
    // direct voice's mix wrote (a block late at most; it starts 60 ms on).
    internal sealed class EstateAir : MonoBehaviour
    {
        internal EstateSpeaker Owner;
        EstateReverb reverb;
        EstateMix from;
        int rate;
        long read;

        void Awake() { rate = AudioSettings.outputSampleRate; }

        /// What the filter is handed (the probe reads it: 2 keeps the tail wide).
        internal static int Channels;

        void OnAudioFilterRead(float[] data, int channels)
        {
            Channels = channels;
            var owner = Owner;
            var mix = owner != null ? owner.Mix : null;
            if (mix != null && (reverb == null || mix.Rate != rate))
            {
                rate = mix.Rate;
                reverb = new EstateReverb(rate, 1.6f);
            }
            if (reverb == null) { Array.Clear(data, 0, data.Length); return; }
            int frames = data.Length / Math.Max(1, channels);
            long written = mix != null ? mix.Written : 0;
            if (mix != from)
            {
                // a new mix (a reset, a new rate): the old tail goes with it
                from = mix;
                if (mix != null) reverb.Clear();
                read = written;
            }
            long due = written - rate * 60 / 1000 - frames;
            if (mix != null && (read > written || read < due - 4 * frames)) read = due;
            for (int i = 0; i < frames; i++)
            {
                float x = 0;
                if (mix != null && read < written - rate * 60 / 1000) x = mix.Feed[read++ & EstateMix.FeedMask];
                reverb.Run(x, out float l, out float r);
                if (channels == 1) data[i] = (l + r) * .5f;
                else
                {
                    int k = i * channels;
                    data[k] = l; data[k + 1] = r;
                    for (int c = 2; c < channels; c++) data[k + c] = 0;
                }
            }
        }
    }
}
