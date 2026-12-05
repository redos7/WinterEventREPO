using System.IO;
using HarmonyLib;
using UnityEngine;

namespace StarlightCabaret
{
    // Local menu feedback only: no network voice, DJ, screen or ambient music changes.
    [HarmonyPatch(typeof(MenuManager), nameof(MenuManager.MenuEffectClick))]
    internal sealed class CabaretUiAudio : MonoBehaviour
    {
        AudioSource source;
        AudioClip clip;
        float next;

        [HarmonyPrefix]
        static void Click(MenuManager __instance, MenuManager.MenuClickEffectType effectType, ref float volume)
        {
            if (!CabaretPauseMenu.Active || !AudioManager.instance || !AudioManager.instance.SoundMasterGroup ||
                (effectType != MenuManager.MenuClickEffectType.Action && effectType != MenuManager.MenuClickEffectType.Confirm)) return;
            var audio = __instance.GetComponent<CabaretUiAudio>() ?? __instance.gameObject.AddComponent<CabaretUiAudio>();
            if (!audio.EnsureSource()) return;
            float gain = volume < 0 ? 1 : Mathf.Clamp01(volume);
            volume = 0; // Preserve stock selection animation and rumble, without a second audible click.
            if (Time.unscaledTime < audio.next || gain == 0) return;
            audio.next = Time.unscaledTime + .08f;
            audio.source.outputAudioMixerGroup = AudioManager.instance.SoundMasterGroup;
            audio.source.volume = .3f * gain;
            audio.source.Play(); // One voice: rapid presses restart, never stack.
        }

        bool EnsureSource()
        {
            if (source) return true;
            using var stream = typeof(CabaretUiAudio).Assembly.GetManifestResourceStream("CabaretAudio.ui-confirm.wav");
            if (stream == null) return false;
            using var reader = new BinaryReader(stream);
            clip = EventFoley.ReadPcm(reader, "Cabaret UI confirmation");
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false; source.spatialBlend = 0; source.loop = false;
            source.clip = clip; source.ignoreListenerPause = true;
            return true;
        }

        void OnDestroy()
        {
            if (source) Destroy(source);
            if (clip) Destroy(clip);
        }
    }
}
