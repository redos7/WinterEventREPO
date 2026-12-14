using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class HallFireworks
    {
        // The speed of sound is in venue metres per second. Only the listener's local
        // arrival time changes; every player sees the flash on the same room tick.
        const float SoundSpeed = 335f;
        const float Range = 95f;
        readonly Voice[] voices = new Voice[12];
        AudioClip launch, boom, willow, crackle, glitter;
        Vector3 listener;
        float glass, enclosed;

        sealed class Voice
        {
            internal readonly AudioSource Source;
            readonly AudioLowPassFilter tone;
            internal Burst Flight;
            internal float Level;

            internal Voice(Transform root)
            {
                var go = new GameObject("Firework sound");
                go.transform.SetParent(root, false);
                Source = go.AddComponent<AudioSource>();
                Source.playOnAwake = false;
                Source.spatialBlend = 1;
                Source.dopplerLevel = 0;
                // Distance and glass loss are combined in Filter. Keep Unity's directional
                // panning without applying a second rolloff on top.
                Source.maxDistance = Range;
                Source.rolloffMode = AudioRolloffMode.Custom;
                Source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0, 1, 1));
                tone = go.AddComponent<AudioLowPassFilter>();
                tone.lowpassResonanceQ = 1;
            }

            internal void Filter(float distance, float pane, float walls)
            {
                // Keep body in the report through glass. Air removes the brittle top
                // first, then the roof and the lobby walls soften the remaining attack.
                float open = 17500f / (1 + distance * .019f);
                float cutoff = Mathf.Lerp(open, 3550f, pane);
                tone.cutoffFrequency = Mathf.Lerp(cutoff, 1200f, walls);
                float gain = Mathf.Min(1, 23f / Mathf.Max(1, distance));
                gain *= Mathf.SmoothStep(1, 0, (distance - 70) / (Range - 70));
                Source.volume = Level * gain * (1 - .24f * pane) * (1 - .57f * walls);
            }

            internal void Stop()
            {
                if (Source) Source.Stop();
                Flight = null;
            }
        }

        void PrepareSound()
        {
            var sounds = CabaretPlugin.Active?.Foley;
            launch = sounds?.Firework("lift");
            boom = sounds?.Firework("peony");
            willow = sounds?.Firework("willow");
            crackle = sounds?.Firework("crackle");
            glitter = sounds?.Firework("glitter");
            for (int i = 0; i < voices.Length; i++) voices[i] = new Voice(transform);
        }

        void Listen(float now)
        {
            var ears = StagePA.Ears();
            listener = ears ? transform.InverseTransformPoint(ears.position) : eye;
            float blend = 1 - Mathf.Exp(-16 * Time.unscaledDeltaTime);
            float pane = StagePA.Inside(listener);
            float walls = StagePA.InLobby(listener) || StagePA.InWing() ? 1 : 0;
            glass = Mathf.Lerp(glass, pane, blend);
            enclosed = Mathf.Lerp(enclosed, walls, blend);
            foreach (var voice in voices)
            {
                var source = voice.Source;
                if (!source.isPlaying) continue;
                if (voice.Flight != null)
                {
                    float age = now - voice.Flight.At + Ascent;
                    float travel = Vector3.Distance(listener, source.transform.localPosition) / SoundSpeed;
                    source.transform.localPosition = Lift(voice.Flight, Mathf.Clamp01((age - travel) / Ascent));
                }
                voice.Filter(Vector3.Distance(listener, source.transform.localPosition), glass, enclosed);
            }
        }

        void Sound(Burst b, int index, float now, float previous)
        {
            bool Crossed(float at) => previous < at && now >= at && now - at < .25f;
            bool split = b.Form == Shape.Crackle, gold = b.Form == Shape.Willow;
            float start = b.At - Ascent;
            float after = b.At + (split ? .78f : gold ? .38f : .22f);
            if (Crossed(start)) Play(launch, b, now - start, .97f + .035f * (index % 4), .29f);
            if (Crossed(b.At)) Play(gold ? willow : boom, b, now - b.At, 1.29f - .03f * b.Radius, gold ? .79f : split ? .46f : .61f);
            if (Crossed(after)) Play(split ? crackle : glitter, b, now - after, split ? 1.08f : gold ? .92f : 1.22f, split ? .27f : gold ? .19f : .085f);
        }

        void Play(AudioClip clip, Burst burst, float late, float pitch, float level)
        {
            if (!clip) return;
            Vector3 at = clip == launch ? burst.Start : burst.Centre;
            float distance = Vector3.Distance(listener, at);
            if (distance >= Range) return;
            foreach (var voice in voices)
            {
                var source = voice.Source;
                if (source.isPlaying) continue;
                // Route through the game's effects slider and HallAcoustics' existing
                // room reflections. The recordings already contain the outdoor returns.
                if (AudioManager.instance) source.outputAudioMixerGroup = AudioManager.instance.SoundMasterGroup;
                voice.Flight = clip == launch ? burst : null;
                voice.Level = level;
                source.transform.localPosition = at;
                source.clip = clip;
                source.pitch = pitch;
                source.spread = clip == launch ? 0 : clip == glitter || clip == crackle ? 85 : 34;
                voice.Filter(distance, glass, enclosed);
                source.PlayDelayed(Mathf.Max(0, distance / SoundSpeed - late));
                return;
            }
        }
    }
}
