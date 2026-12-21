using System;
using UnityEngine;

namespace StarlightCabaret
{
    // The hall out of doors (the live PA and the stage screen each have one):
    // 2.32's three voices and filters, all made from the direct voice's signal.
    //   direct: through the door or the glass, AudioLowPassFilter at the way's
    //           corner (StagePA.Estate), panned toward the door or the glass;
    //   air:    the estate's answer, AudioLowPassFilter at 0.55 of the corner
    //           and AudioReverbFilter (1.6 s, the top dying faster, 60 ms
    //           before it starts), half spread round the listener;
    //   echo:   one slap-back 120 ms late, AudioLowPassFilter at 0.7 of the
    //           corner, from 25 m beyond the listener, away from the building.
    //
    // Unity applies a voice's volume AND its 3D panning before its filters: a
    // filter is handed the clip already scaled and spread over the two ears.
    // So the direct voice's block (what EstateFeed keeps) carries the direct's
    // volume and panning, and a filter that wrote that block into the air or
    // echo voice threw their own panning away: 2.34.12 fed the reverberation
    // the same signal on both ears, which it sums, 3 dB too loud with the hall
    // behind or ahead and a decibel quiet with it to the side (measured against
    // 2.32 per voice). Now:
    //   - the feed is kept as the clip itself: Unity pans a voice with gains of
    //     one sign and constant power, so the clip's sample is the direct's
    //     block's sign times its length over the ears, over the direct's volume
    //     (no voice of its own: a meter voice tried in 2.34.15's work put the
    //     scene over Unity's 32 real voices at the hall's back door and the
    //     direct went virtual for half a second, measured);
    //   - the air and echo voices play the loop of ones at their own volume:
    //     their first filter (EstateTap) is handed exactly the gain and panning
    //     Unity gives that voice, and multiplies the feed into it. That is
    //     2.32's clip through 2.32's voice, read from one cursor.
    internal sealed class EstateSpeaker : MonoBehaviour
    {
        readonly EstateFeed feed = new EstateFeed();
        volatile bool live;
        AudioLowPassFilter directTone, airTone, echoTone;
        AudioSource direct, air, echo;
        internal volatile float DirectVolume;
        AudioClip ones;
        float tone = 8000, airLevel, echoLevel;

        void OnDestroy() { if (ones) Destroy(ones); }

        /// The direct voice's volume for this frame; also sets the air and echo voices.
        internal float Set(Vector3 ears, AudioSource source, float level)
        {
            if (!air) Make(source);
            StagePA.Estate(ears, out var from, out float straight, out float wide, out float slap,
                           out float cutoff, out float spread);
            source.transform.position = air.transform.position = CabaretPlugin.Origin + from;
            source.spread = spread;
            var away = ears - from; away.y = 0;
            echo.transform.position = CabaretPlugin.Origin + ears + (away.sqrMagnitude > .01f ? away.normalized : Vector3.back) * 25 + Vector3.up * 2;
            tone = Mathf.Exp(Mathf.Lerp(Mathf.Log(tone), Mathf.Log(cutoff), 1 - Mathf.Exp(-Time.unscaledDeltaTime / .25f)));
            directTone.cutoffFrequency = tone;
            airTone.cutoffFrequency = Mathf.Max(220, tone * .55f);
            echoTone.cutoffFrequency = Mathf.Max(220, tone * .7f);
            float scale = Mathf.Max(0, level) / StagePA.Lift;
            Level(air, ref airLevel, scale * wide);
            Level(echo, ref echoLevel, scale * slap);
            live = level > 0 || source.volume > 0 || airLevel > 0 || echoLevel > 0;
            return scale * straight;
        }

        // The direct voice's volume as StagePA has just set it.
        void LateUpdate() { if (direct) DirectVolume = direct.volume; }

        // As StagePA.Level: 120 ms to a new level, quiet voices at the lowest priority.
        static void Level(AudioSource a, ref float level, float want)
        {
            level = Mathf.Lerp(level, want, 1 - Mathf.Exp(-Time.unscaledDeltaTime / .12f));
            if (want <= 0 && level < .001f) level = 0;
            a.volume = level;
            a.priority = level > 0 ? 16 : 255;
            if (!a.isPlaying) a.Play();
        }

        void Make(AudioSource source)
        {
            direct = source;
            directTone = gameObject.AddComponent<AudioLowPassFilter>();
            directTone.cutoffFrequency = tone;
            int rate = Mathf.Max(8000, AudioSettings.outputSampleRate);
            AudioSettings.GetDSPBufferSize(out int block, out _);
            block = Mathf.Max(256, block);
            // A mono loop of ones, as the PA's clip is mono: what a voice's first
            // filter is handed is then that voice's gain on each ear.
            ones = AudioClip.Create(source.name + " unity", rate, 1, rate, false);
            var one = new float[rate];
            for (int i = 0; i < rate; i++) one[i] = 1;
            ones.SetData(one, 0);
            // Two blocks behind the writer whichever voice the mixer runs first;
            // the reverberation's own delay gives those back.
            int lag = 2 * block;
            air = Voice(source, "air", lag);
            air.spatialBlend = .5f; air.spread = 180;
            airTone = air.gameObject.AddComponent<AudioLowPassFilter>();
            airTone.cutoffFrequency = tone * .55f;
            var room = air.gameObject.AddComponent<AudioReverbFilter>();
            room.reverbPreset = AudioReverbPreset.User; room.dryLevel = -10000; room.room = 0; room.roomHF = -1200; room.roomLF = 0;
            room.decayTime = 1.6f; room.decayHFRatio = .45f; room.reflectionsLevel = -200; room.reverbLevel = -400;
            float early = lag / (float)rate;
            room.reflectionsDelay = Mathf.Max(0, .06f - early);
            room.reverbDelay = Mathf.Max(0, .05f - Mathf.Max(0, early - .06f));
            room.hfReference = 2500; room.lfReference = 250; room.diffusion = 80; room.density = 80;
            echo = Voice(source, "echo", Mathf.Max(lag, rate * 120 / 1000));
            echo.spread = 60;
            echoTone = echo.gameObject.AddComponent<AudioLowPassFilter>();
            echoTone.cutoffFrequency = tone * .7f;
            Debug.Log("[Starlight Cabaret] " + source.name + ": air and echo voices from its signal, block " + block + ", air " + lag + " samples behind (reflections at " + room.reflectionsDelay.ToString("F3") + " s), echo " + Mathf.Max(lag, rate * 120 / 1000));
        }

        AudioSource Voice(AudioSource source, string part, int lag)
        {
            var go = new GameObject(source.name.Replace("direct", part));
            go.transform.SetParent(transform, false);
            var a = go.AddMapSound(MapBus.Voice);
            a.spatialBlend = 1; a.dopplerLevel = 0; a.priority = 255; a.volume = 0; a.loop = true;
            a.rolloffMode = AudioRolloffMode.Custom;
            a.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0, 1, 1));
            a.maxDistance = 500;
            a.clip = ones;
            var tap = go.AddComponent<EstateTap>();
            tap.Owner = this; tap.Lag = lag;
            a.Play();
            return a;
        }

        internal EstateFeed Feed => live ? feed : null;

        void OnAudioFilterRead(float[] data, int channels)
        {
            // No Unity calls or allocations on the audio thread; the block
            // goes on unchanged to this voice's low-pass.
            feed.Write(data, channels, DirectVolume);
        }
    }

    // The air or echo voice's first filter: handed its loop of ones as Unity
    // has scaled and panned it, it multiplies the feed (Lag samples on) in.
    internal sealed class EstateTap : MonoBehaviour
    {
        internal EstateSpeaker Owner;
        internal int Lag;
        readonly FeedReader reader = new FeedReader();
        float[] signal = new float[4096];

        /// What the filter is handed (the probe reads it).
        internal static int Channels;

        void OnAudioFilterRead(float[] data, int channels)
        {
            Channels = channels;
            var owner = Owner;
            int frames = data.Length / Math.Max(1, channels);
            if (signal.Length < frames) signal = new float[frames];
            reader.Read(owner != null ? owner.Feed : null, Lag, signal, frames);
            for (int i = 0; i < frames; i++)
            {
                float x = signal[i];
                int k = i * channels;
                for (int c = 0; c < channels; ++c) data[k + c] *= x;
            }
        }
    }
}
