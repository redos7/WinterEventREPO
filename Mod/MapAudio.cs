using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    internal enum MapBus { Effects, Music, Voice }

    // AudioManager.Update applies the game's master, sound, music and voice settings
    // to these groups. Never borrow an arbitrary emitter from the player's hierarchy.
    internal static class MapAudio
    {
        static readonly List<(AudioSource source, MapBus bus, bool audible)> pending = new();

        internal static AudioSource AddMapSound(this GameObject owner, MapBus bus = MapBus.Effects)
        {
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            if (!Route(source, bus))
            {
                // The venue can start before AudioManager.Awake. Allow loops to keep
                // time but never send unrouted audio straight to the listener.
                source.mute = true;
                pending.Add((source, bus, true));
            }
            return source;
        }

        static bool Route(AudioSource source, MapBus bus)
        {
            var manager = AudioManager.instance;
            if (!manager) return false;
            var group = bus == MapBus.Voice ? manager.MicrophoneSoundGroup :
                        bus == MapBus.Music ? manager.MusicMasterGroup : manager.SoundMasterGroup;
            if (!group) return false;
            source.outputAudioMixerGroup = group;
            return true;
        }

        // Voice chat and some ambience loops have a separate visibility gate.
        // Keep their requested state even if the audio manager starts later.
        internal static void SetAudible(this AudioSource source, bool audible)
        {
            if (!source.outputAudioMixerGroup)
            {
                for (int i = 0; i < pending.Count; ++i)
                    if (pending[i].source == source)
                    {
                        pending[i] = (source, pending[i].bus, audible);
                        break;
                    }
                audible = false;
            }
            if (source.mute == audible) source.mute = !audible;
        }

        internal static void RoutePending()
        {
            for (int i = pending.Count - 1; i >= 0; --i)
            {
                var (source, bus, audible) = pending[i];
                if (source)
                {
                    if (!Route(source, bus)) continue;
                    source.mute = !audible;
                }
                pending.RemoveAt(i);
            }
        }

        // Unity's built-in point playback creates an unassigned source.
        internal static void PlayAt(AudioClip clip, Vector3 world, float volume)
        {
            if (!clip) return;
            var go = new GameObject("Cabaret " + clip.name);
            go.transform.position = world;
            var source = go.AddMapSound();
            source.clip = clip;
            source.spatialBlend = 1;
            source.volume = Mathf.Clamp01(volume);
            source.Play();
            Object.Destroy(go, clip.length * Mathf.Max(Time.timeScale, .01f) + .1f);
        }
    }
}
