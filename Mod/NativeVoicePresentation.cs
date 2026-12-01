using HarmonyLib;
using UnityEngine;

namespace StarlightCabaret
{
    // Presentation only: use the maintained Voice recorder/speaker meters, not a
    // fabricated PUN voice avatar or a second microphone capture.
    [HarmonyPatch]
    internal static class NativeVoicePresentation
    {
        static readonly AccessTools.FieldRef<MenuPlayerHead,PlayerAvatar> HeadPlayer=AccessTools.FieldRefAccess<MenuPlayerHead,PlayerAvatar>("playerAvatar");
        internal static float LocalLevel=>NativeCabaretClient.Viewing&&NativeCabaretVoice.Current?NativeCabaretVoice.Current.LocalLevel:0;
        internal static void Animate(Transform head,float angle,float level)
        {
            float x=level>.005f?-angle*Mathf.Clamp01(level*4):0;
            head.localRotation=Quaternion.Slerp(head.localRotation,Quaternion.Euler(x,0,0),100*Time.deltaTime);
        }
        [HarmonyPatch(typeof(PlayerAvatarTalkAnimation),"Update"),HarmonyPrefix]
        static bool Talk(PlayerAvatarTalkAnimation __instance)
        {
            if(!NativeCabaretClient.Viewing)return true;
            var visuals=__instance.GetComponent<PlayerAvatarVisuals>();
            if(visuals&&visuals.playerAvatarMenu&&visuals.playerAvatarMenu.worldAvatar)return false;
            if(__instance.objectToRotate&&(!__instance.playerAvatar||__instance.playerAvatar==PlayerAvatar.instance))
                Animate(__instance.objectToRotate.transform,__instance.rotationMaxAngle,LocalLevel);
            return false;
        }
        [HarmonyPatch(typeof(MenuPlayerHead),"Update"),HarmonyPostfix]
        static void MenuHead(MenuPlayerHead __instance)
        {
            if(!NativeCabaretClient.Viewing||__instance.manualEnabled||HeadPlayer(__instance)!=PlayerAvatar.instance)return;
            float level=LocalLevel;
            if(__instance.headLeft)__instance.headLeft.localEulerAngles=new Vector3(0,0,-level*200);
            if(__instance.headRight)__instance.headRight.localEulerAngles=new Vector3(0,0,level*200);
        }
    }
}
