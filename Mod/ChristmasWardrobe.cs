using System;
using System.Collections.Generic;
using System.Linq;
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
        // Saved and network preset IDs start at 1. The portrait tiles follow this order.
        internal static IReadOnlyList<(string Name, string Role, string Model)> Options { get; } = Array.AsReadOnly(new[] {
            ("Kaspar", "Nutcracker Bandmaster", "Kaspar"), ("Bram", "Gingerbread Baker", "Bram"),
            ("Lucía", "Star Chorister", "Lucia"), ("Sylvie", "Sugar-Plum Ballerina", "Sylvie"),
            ("Otto", "Clockwork Toymaker", "Otto"), ("Finn", "Yule Stag Herald", "Finn"),
            ("Lumi", "Aurora Lamplighter", "Lumi"), ("Alba", "Poinsettia Florist", "Alba"),
            ("Noël", "Father Christmas", "Noel"), ("Yelena", "Snow Maiden", "Yelena"),
            ("Аврора", "DJ · светлый свитер", "AuroraDJ"), ("Винил", "DJ · ретро-бомбер", "VinylDJ"), ("Призма", "DJ · неоновый футуризм", "PrismDJ"),
            ("Репортёр", "Оператор · полевая съёмка", "FieldOperator"), ("Нуар", "Оператор · режиссёр", "NoirOperator"), ("Эфир", "Оператор · трансляция", "BroadcastOperator"),
            ("Гала", "Ведущий · вечерний костюм", "GalaHost"), ("Конферансье", "Ведущий · парадный фрак", "RingmasterHost"), ("Звездочёт", "Ведущий · белое золото", "StarlightHost")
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
        readonly HashSet<PlayerAvatarMenu> previews = new();
        readonly WardrobeModels models = new();
        readonly ManualLogSource log;
        readonly ConfigEntry<int> choice;
        float nextCheck, nextPublish;

        internal ChristmasWardrobe(ConfigFile config, ManualLogSource log)
        {
            this.log = log;
            foreach(var preview in UnityEngine.Object.FindObjectsByType<PlayerAvatarMenu>(FindObjectsInactive.Include,FindObjectsSortMode.None))previews.Add(preview);
            choice = config.Bind("Wardrobe", "Selected costume", 1, new ConfigDescription(
                string.Join(", ", Options.Select((option, index) => $"{index + 1} {option.Name}")) + ". Applies at Starlight Cabaret.",
                new AcceptableValueRange<int>(1, Options.Count)));
        }

        internal int Selected => choice.Value;
        internal static string RequiredRole(int preset) => preset <= 10 ? null : preset <= 13 ? "dj" : preset <= 16 ? "operator" : "host";
        internal static bool Allowed(int preset) => RequiredRole(preset) == null || NativeCabaretClient.Active && RequiredRole(preset) == (string)StageRoles.Mine?["role"]?["kind"];
        int Effective => Allowed(choice.Value) ? choice.Value : 1;

        [HarmonyPatch(typeof(PlayerAvatarMenu), "OnEnable"), HarmonyPostfix]
        static void TrackPreview(PlayerAvatarMenu __instance)
        {
            var wardrobe=CabaretPlugin.Active?.Wardrobe;
            if(wardrobe!=null){wardrobe.previews.Add(__instance);wardrobe.nextCheck=0;}
        }

        internal void Select(int index)
        {
            if (index < 1 || index > Options.Count || index == Selected || !Allowed(index)) return;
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
                NativeCabaretClient.Costume(Effective);
                nextPublish = now + 1f;
            }
            if (online && now >= nextPublish)
            {
                var local = PhotonNetwork.LocalPlayer;
                if (!(local.CustomProperties[Property] is int published) || published != Effective)
                    local.SetCustomProperties(new Properties { { Property, Effective } });
                nextPublish = now + 1f;
            }
            foreach (var entry in outfits)
                if (!entry.Key) expired.Add(entry.Key);
            foreach (var target in expired) RemoveOutfit(target, false);
            expired.Clear();

            bool visible = NativeCabaretClient.Active || (GameplayManager.instance && CosmeticsVisible(GameplayManager.instance));
            foreach (var avatar in SemiFunc.PlayerGetAll().Concat(new[]{PlayerAvatar.instance}).Where(a=>a).Distinct())
            {
                if (!avatar) continue;
                var target = avatar.playerCosmetics;
                if (!target || !target.playerAvatarVisuals || target.playerAvatarVisuals.isMenuAvatar || (AwaitingSetup(target)&&!NativeCabaretClient.Active)) continue;
                int preset = 0;
                if (visible)
                {
                    if (avatar == PlayerAvatar.instance) preset = Effective;
                    else if (online && avatar.photonView && avatar.photonView.Owner?.CustomProperties[Property] is int remote &&
                             remote > 0 && remote <= Options.Count) preset = remote;
                }
                Equip(target, preset);
            }
            // ESC and expression previews are independent rigs, not PlayerAvatars.
            // Never rely on the world costume being copied into a UI instance.
            previews.RemoveWhere(p=>!p);
            foreach(var preview in previews)
            {
                if(preview.worldAvatar||preview.iconMakerAvatar)continue;
                var target=preview.GetComponentInChildren<PlayerCosmetics>(true);
                if(target&&target.playerAvatarVisuals)Equip(target,Effective);
            }
        }

        internal static int GuestPreset(int preset)=>NativeCabaretClient.Active||(GameplayManager.instance&&CosmeticsVisible(GameplayManager.instance))?preset:0;
        internal GameObject[] AttachGuest(int preset, Transform rig)
        {
            if(preset<1||preset>Options.Count||(!NativeCabaretClient.Active&&(!GameplayManager.instance||!CosmeticsVisible(GameplayManager.instance))))return Array.Empty<GameObject>();
            try{return models.Attach(preset,rig);}
            catch(Exception ex){if(reported.Add(preset))log.LogError($"Could not equip remote {Options[preset - 1].Name}: {ex}");return Array.Empty<GameObject>();}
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
                if (reported.Add(preset)) log.LogError($"Could not equip {Options[preset - 1].Name}: {ex}");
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
            models.Dispose();previews.Clear();
        }
    }
}
