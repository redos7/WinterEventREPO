using System.Collections;
using HarmonyLib;
using UnityEngine;

namespace StarlightCabaret
{
    [HarmonyPatch]
    internal static class CabaretSocialMode
    {
        const int HiddenFlashlightState=0;
        static readonly AccessTools.FieldRef<FlashlightController,int> FlashlightState=
            AccessTools.FieldRefAccess<FlashlightController,int>("currentState");

        static IEnumerator Finished(){yield break;}

        [HarmonyPatch(typeof(ValuableDirector),"SetupHost"),HarmonyPrefix]
        static bool Valuables(ref bool ___setupComplete,ref IEnumerator __result)
        {
            if(!CabaretLevel.Selected)return true;
            ___setupComplete=true;__result=Finished();return false;
        }

        [HarmonyPatch(typeof(ValuableDirector),"Start"),HarmonyPrefix]
        static bool ValuableStartup()=>!CabaretLevel.Selected;
        [HarmonyPatch(typeof(LevelGenerator),"ItemSetup"),HarmonyPrefix]
        static bool ItemSpawns()=>!CabaretLevel.Selected;
        [HarmonyPatch(typeof(RoundDirector),"Update"),HarmonyPrefix]
        static bool MissionOnly()=>!CabaretLevel.Selected;

        [HarmonyPatch(typeof(AmbienceBreakers),nameof(AmbienceBreakers.Setup)),HarmonyPrefix]
        static bool RandomAmbience(AmbienceBreakers __instance)
        {
            if(!CabaretLevel.Selected)return true;
            __instance.StopAllCoroutines();
            return false;
        }

        [HarmonyPatch(typeof(AmbienceBreakers),nameof(AmbienceBreakers.PlaySoundRPC)),HarmonyPrefix]
        static bool RandomAmbiencePlayback()=>!CabaretLevel.Selected;

        [HarmonyPatch(typeof(FlashlightController),"Update"),HarmonyPrefix]
        static bool DisableFlashlight(FlashlightController __instance,ref bool ___active,ref bool ___click)
        {
            if(!CabaretLevel.Selected)return true;
            // This runs for local, remote and mirror controllers regardless of ownership.
            ___active=false;
            ___click=false;
            FlashlightState(__instance)=HiddenFlashlightState;
            HideFlashlight(__instance);
            return false;
        }

        static void HideFlashlight(FlashlightController flashlight)
        {
            flashlight.LightActive=false;
            if(flashlight.spotlight)flashlight.spotlight.enabled=false;
            if(flashlight.halo)flashlight.halo.enabled=false;
            if(flashlight.mesh)flashlight.mesh.enabled=false;
            if(flashlight.meshShadows)flashlight.meshShadows.enabled=false;
        }

        [HarmonyPatch(typeof(PlayerController),"Start"),HarmonyPostfix]
        static void UnlimitedStamina(PlayerController __instance)
        {
            if(!CabaretLevel.Selected)return;
            // The controller is recreated on level load. The stock flag covers sprint, slide and climb costs.
            __instance.DebugEnergy=true;
            __instance.EnergyCurrent=__instance.EnergyStart;
        }

        [HarmonyPatch(typeof(PlayerHealth),nameof(PlayerHealth.Hurt)),HarmonyPrefix]
        static bool AllowDamage()=>!CabaretLevel.Selected;
        [HarmonyPatch(typeof(PlayerHealth),nameof(PlayerHealth.Death)),HarmonyPrefix]
        static bool AllowHealthDeath()=>!CabaretLevel.Selected;
        [HarmonyPatch(typeof(PlayerAvatar),nameof(PlayerAvatar.PlayerDeath)),HarmonyPrefix]
        static bool AllowDeath()=>!CabaretLevel.Selected;
        [HarmonyPatch(typeof(PlayerAvatar),nameof(PlayerAvatar.PlayerDeathRPC)),HarmonyPrefix]
        static bool AllowDeathPlayback()=>!CabaretLevel.Selected;

        [HarmonyPatch(typeof(RoundDirector),"StartRound"),HarmonyPrefix]
        static bool Quota(ref bool ___extractionPointsFetched,ref IEnumerator __result)
        {
            if(!CabaretLevel.Selected)return true;
            ___extractionPointsFetched=true;__result=Finished();return false;
        }

        [HarmonyPatch(typeof(ExtractionPoint),"Start"),HarmonyPrefix]
        static bool Extraction(ExtractionPoint __instance)
        {
            if(!CabaretLevel.Selected)return true;
            __instance.gameObject.SetActive(false);return false;
        }

        [HarmonyPatch(typeof(SemiUI),"Start"),HarmonyPostfix]
        static void HideStatusHud(SemiUI __instance)
        {
            if(CabaretLevel.Selected && (__instance is HealthUI || __instance is EnergyUI ||
                __instance is GoalUI || __instance is HaulUI))
                __instance.gameObject.SetActive(false);
        }
    }
}
