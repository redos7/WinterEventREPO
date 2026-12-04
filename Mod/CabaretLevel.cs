using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace StarlightCabaret
{
    // The game loads its Main scene for every destination. The Level asset, start room
    // and generator determine which map occupies that scene on every peer.
    [HarmonyPatch]
    internal static class CabaretLevel
    {
        const string AssetName="Level - Starlight Cabaret";
        static Level venue;
        static readonly AccessTools.FieldRef<RunManager,Level> Override=AccessTools.FieldRefAccess<RunManager,Level>("debugLevel");
        static readonly AccessTools.FieldRef<RunManager,bool> SkipLoadingUI=AccessTools.FieldRefAccess<RunManager,bool>("skipLoadingUI");
        public static bool Selected=>venue && RunManager.instance && RunManager.instance.levelCurrent==venue;
        public static bool Host=>SemiFunc.IsMasterClientOrSingleplayer();
        internal static void Register(RunManager manager)
        {
            if(!manager || manager!=RunManager.instance || manager.levels==null)return;
            if(venue && manager.levels.Contains(venue))return;
            var template=manager.levels.Where(l=>l && l.StartRooms!=null && l.StartRooms.Count>0)
                .OrderByDescending(l=>l.status==Level.Status.Finalized).FirstOrDefault();
            if(!template)return;
            venue=UnityEngine.Object.Instantiate(template);
            venue.name=AssetName;venue.NarrativeName="Starlight Cabaret";venue.NarrativeNameLocalized=null;
            venue.MusicPreset=null;venue.ConstantMusicPreset=null;
            venue.HasEnemies=false;venue.ModuleAmount=0;venue.ModulesSpecialAmount=0;
            venue.ModulesNormal1=new List<PrefabRef>();venue.status=Level.Status.Finalized;
            venue.AmbientColor=NightLevels.AmbientIndoors;venue.AmbientColorAdaptation=NightLevels.AmbientIndoors;
            venue.FogColor=new Color(.022f,.035f,.065f);venue.FogStartDistance=VenueSky.FogStart;venue.FogEndDistance=VenueSky.FogEnd;
            venue.BloomIntensity=NightLevels.Bloom;venue.BloomThreshold=.94f;venue.VignetteIntensity=.14f;
            venue.ColorFilter=Color.white;venue.ColorTemperature=0;venue.LensDistortionIntensity=0;
            manager.levels.Add(venue);
        }
        public static void Switch(bool enter)
        {
            var manager=RunManager.instance;
            if(!Host || !manager)return;
            Register(manager);
            if(!venue)return;
            var previous=Override(manager);
            try
            {
                if(enter)CabaretPlugin.Active?.BeginVisit();
                Override(manager)=enter?venue:manager.levelLobby;
                manager.ChangeLevel(false,false);
            }
            finally{Override(manager)=previous;}
        }
        [HarmonyPatch(typeof(RunManager),"Awake"),HarmonyPostfix]
        static void AfterAwake(RunManager __instance)=>Register(__instance);

        // levelCurrent is the destination on both peers before the new generator exists.
        static CabaretLoadingArt LoadingDestination(LoadingUI screen, bool disabled)
        {
            bool eventMap = Selected && !disabled && !SkipLoadingUI(RunManager.instance);
            return CabaretLoadingArt.Select(screen, eventMap);
        }

        [HarmonyPatch(typeof(LoadingUI),"Awake"),HarmonyPostfix]
        static void LoadingAwake(LoadingUI __instance, bool ___debugDisableLevelAnimation)
            => LoadingDestination(__instance, ___debugDisableLevelAnimation);

        [HarmonyPatch(typeof(LoadingUI),nameof(LoadingUI.StartLoading)),HarmonyPrefix]
        static void StartLoading(LoadingUI __instance, bool ___debugDisableLevelAnimation)
            => LoadingDestination(__instance, ___debugDisableLevelAnimation);

        [HarmonyPatch(typeof(LoadingUI),"LateUpdate"),HarmonyPrefix]
        static void BeforeLoadingFrame(LoadingUI __instance, bool ___debugDisableLevelAnimation)
            => LoadingDestination(__instance, ___debugDisableLevelAnimation);

        [HarmonyPatch(typeof(LoadingUI),nameof(LoadingUI.LevelAnimationStart)),HarmonyPostfix]
        static void ShowLoadingArt(LoadingUI __instance, bool ___debugDisableLevelAnimation)
        {
            var art = LoadingDestination(__instance, ___debugDisableLevelAnimation);
            // The native start method has just assigned this destination's stock sprites.
            if (art && LevelGenerator.Instance && LevelGenerator.Instance.Level == venue)
                art.ApplyScenery();
        }

        [HarmonyPatch(typeof(LoadingUI),nameof(LoadingUI.PlayTurn)),HarmonyPrefix]
        static bool LoadingTurn(LoadingUI __instance, bool ___debugDisableLevelAnimation)
        {
            var art = LoadingDestination(__instance, ___debugDisableLevelAnimation);
            if (!art) return true;
            art.Whistle();
            return false;
        }

        [HarmonyPatch(typeof(LoadingUI),nameof(LoadingUI.PlayRevUp)),HarmonyPrefix]
        static bool LoadingRev(LoadingUI __instance, bool ___debugDisableLevelAnimation)
            => !LoadingDestination(__instance, ___debugDisableLevelAnimation);

        [HarmonyPatch(typeof(LoadingUI),nameof(LoadingUI.PlayCrash)),HarmonyPrefix]
        static bool LoadingCrash(LoadingUI __instance, bool ___debugDisableLevelAnimation)
            => !LoadingDestination(__instance, ___debugDisableLevelAnimation);

        [HarmonyPatch(typeof(LoadingUI),nameof(LoadingUI.PlayTextName)),HarmonyPrefix]
        static bool LoadingCaptionCue(LoadingUI __instance)
            => !Selected || !string.IsNullOrEmpty(__instance.levelNameText.text);

        [HarmonyPatch(typeof(RunManager),"UpdateLevel"),HarmonyPrefix]
        static void BeforeNetworkLevel(RunManager __instance,string _levelName)
        {
            if(_levelName==AssetName)Register(__instance);
        }
        // Keep the social event opt-in. The original list remains available to level selectors.
        [HarmonyPatch(typeof(RunManager),"SetRunLevel"),HarmonyPrefix]
        static void BeforeRandom(RunManager __instance,out List<Level> __state)
        {
            __state=null;
            if(!venue || !__instance.levels.Contains(venue))return;
            __state=__instance.levels;__instance.levels=__state.Where(l=>l!=venue).ToList();
        }
        [HarmonyPatch(typeof(RunManager),"SetRunLevel"),HarmonyFinalizer]
        static void RestoreList(RunManager __instance,List<Level> __state)
        {
            if(__state!=null)__instance.levels=__state;
        }
        [HarmonyPatch(typeof(StartRoom),"Start"),HarmonyPostfix]
        static void Populate(StartRoom __instance)
        {
            if(Selected)CabaretPlugin.Active?.BuildEvent(__instance);
        }
    }
}
