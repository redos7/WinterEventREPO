using System.Collections;
using HarmonyLib;
using UnityEngine;

namespace StarlightCabaret
{
    [HarmonyPatch]
    internal static class CabaretSocialMode
    {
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

        [HarmonyPatch(typeof(GoalUI),"Update"),HarmonyPrefix]
        static bool HideGoal(TMPro.TextMeshProUGUI ___Text)
        {
            if(!CabaretLevel.Selected)return true;
            ___Text.text=string.Empty;return false;
        }
        [HarmonyPatch(typeof(HaulUI),"Update"),HarmonyPrefix]
        static bool HideHaul(TMPro.TextMeshProUGUI ___Text)
        {
            if(!CabaretLevel.Selected)return true;
            ___Text.text=string.Empty;return false;
        }
    }
}
