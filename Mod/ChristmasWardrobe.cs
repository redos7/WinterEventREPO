using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;
using Properties = ExitGames.Client.Photon.Hashtable;

namespace StarlightCabaret
{
    [HarmonyPatch]
    internal sealed class ChristmasWardrobe : IDisposable
    {
        const string Property = "StarlightCabaret.Wardrobe.v1";
        internal static IReadOnlyList<(string Name, string Role)> Options { get; } = Array.AsReadOnly(new[] {
            ("Original", ""), ("Kaspar", "Nutcracker Bandmaster"), ("Bram", "Gingerbread Baker"),
            ("Lucía", "Star Chorister"), ("Sylvie", "Sugar-Plum Ballerina")
        });
        static readonly AccessTools.FieldRef<GameplayManager, bool> CosmeticsVisible =
            AccessTools.FieldRefAccess<GameplayManager, bool>("cosmetics");
        static readonly AccessTools.FieldRef<PlayerCosmetics, bool> AwaitingSetup =
            AccessTools.FieldRefAccess<PlayerCosmetics, bool>("firstSetup");
        static readonly Action<PlayerCosmetics> RefreshNative = AccessTools.MethodDelegate<Action<PlayerCosmetics>>(
            AccessTools.Method(typeof(PlayerCosmetics), "ToggleCosmeticsLocal"));

        readonly Dictionary<PlayerCosmetics, (int preset, GameObject[] parts)> outfits = new();
        readonly List<PlayerCosmetics> expired = new();
        readonly HashSet<int> reported = new();
        readonly WardrobeModels models = new();
        readonly ManualLogSource log;
        readonly ConfigEntry<int> choice;
        float nextCheck, nextPublish;

        internal ChristmasWardrobe(ConfigFile config, ManualLogSource log)
        {
            this.log = log;
            choice = config.Bind("Wardrobe", "Selected costume", 0, new ConfigDescription(
                "0 original, 1 Kaspar, 2 Bram, 3 Lucia, 4 Sylvie. Applies at Starlight Cabaret.",
                new AcceptableValueRange<int>(0, Options.Count - 1)));
        }

        internal int Selected => choice.Value;

        internal void Select(int index)
        {
            if (index < 0 || index >= Options.Count || index == Selected) return;
            choice.Value = index;
            nextCheck = nextPublish = 0f;
            Tick();
        }

        // Keep native equipment updates from obscuring the outfit. Retain the real IDs the
        // game would save on this avatar, including another player's incoming outfit change.
        [HarmonyPatch(typeof(PlayerCosmetics), "SetupCosmeticsLogic"), HarmonyPrefix]
        static void KeepNativeEquipment(PlayerCosmetics __instance, ref int[] _cosmeticEquipped,
            ref bool _forced, ref List<int> ___cosmeticEquippedRaw)
        {
            var wardrobe = CabaretPlugin.Active?.Wardrobe;
            if (wardrobe == null || !wardrobe.outfits.ContainsKey(__instance) || CabaretPauseMenu.Active) return;
            if (!_forced) ___cosmeticEquippedRaw = new List<int>(_cosmeticEquipped);
            _cosmeticEquipped = Array.Empty<int>();
            _forced = true;
        }

        internal void Tick()
        {
            if (!CabaretLevel.Selected || !GameDirector.instance || !LevelGenerator.Instance || !LevelGenerator.Instance.Generated) return;
            float now = Time.unscaledTime;
            if (now < nextCheck) return;
            nextCheck = now + .20f;

            bool online = PhotonNetwork.InRoom && !PhotonNetwork.OfflineMode;
            if (NativeCabaretClient.Active && now >= nextPublish)
            {
                NativeCabaretClient.Costume(choice.Value);
                nextPublish = now + 1f;
            }
            if (online && now >= nextPublish)
            {
                var local = PhotonNetwork.LocalPlayer;
                if (!(local.CustomProperties[Property] is int published) || published != choice.Value)
                    local.SetCustomProperties(new Properties { { Property, choice.Value } });
                nextPublish = now + 1f;
            }
            foreach (var entry in outfits)
                if (!entry.Key) expired.Add(entry.Key);
            foreach (var target in expired) RemoveOutfit(target, false);
            expired.Clear();

            bool visible = GameplayManager.instance && CosmeticsVisible(GameplayManager.instance);
            foreach (var avatar in SemiFunc.PlayerGetAll())
            {
                if (!avatar) continue;
                var target = avatar.playerCosmetics;
                if (!target || !target.playerAvatarVisuals || target.playerAvatarVisuals.isMenuAvatar || AwaitingSetup(target)) continue;
                int preset = 0;
                if (visible)
                {
                    if (avatar == PlayerAvatar.instance) preset = choice.Value;
                    else if (online && avatar.photonView && avatar.photonView.Owner?.CustomProperties[Property] is int remote &&
                             remote > 0 && remote < Options.Count) preset = remote;
                }
                Equip(target, preset);
            }
        }

        internal static int GuestPreset(int preset)=>GameplayManager.instance&&CosmeticsVisible(GameplayManager.instance)?preset:0;
        internal GameObject[] AttachGuest(int preset, Transform rig)
        {
            if(preset<1||preset>=Options.Count||!GameplayManager.instance||!CosmeticsVisible(GameplayManager.instance))return Array.Empty<GameObject>();
            try{return models.Attach(preset,rig);}
            catch(Exception ex){if(reported.Add(preset))log.LogError($"Could not equip remote {Options[preset].Name}: {ex}");return Array.Empty<GameObject>();}
        }

        void Equip(PlayerCosmetics target, int preset)
        {
            bool dressed = outfits.TryGetValue(target, out var old);
            if ((dressed ? old.preset : 0) == preset) return;
            if (preset == 0)
            {
                RemoveOutfit(target, true);
                return;
            }
            try
            {
                var parts = models.Attach(preset, target);
                if (parts == null || parts.Length == 0) return;
                if (dressed) RemoveOutfit(target, false);
                outfits.Add(target, (preset, parts));
                if (!dressed && !CabaretPauseMenu.Active) RefreshNative(target);
            }
            catch (Exception ex)
            {
                if (reported.Add(preset)) log.LogError($"Could not equip {Options[preset].Name}: {ex}");
            }
        }

        void RemoveOutfit(PlayerCosmetics target, bool restore)
        {
            var entry = outfits[target];
            outfits.Remove(target);
            foreach (var part in entry.parts)
            {
                if (!part) continue;
                part.SetActive(false);
                UnityEngine.Object.Destroy(part);
            }
            if (restore && target && GameplayManager.instance && MetaManager.instance &&
                !CabaretPauseMenu.Active) RefreshNative(target);
        }

        public void Dispose()
        {
            foreach (var target in new List<PlayerCosmetics>(outfits.Keys)) RemoveOutfit(target, true);
            models.Dispose();
        }
    }
}
