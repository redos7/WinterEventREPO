using HarmonyLib;
using UnityEngine;

namespace StarlightCabaret
{
    // The game's menus are rendered into an overlay texture, not directly into screen pixels.
    // Use its own screen-to-overlay mapping and actual transformed corners. The stock helper
    // subtracts an unscaled pivot before applying scale: small custom buttons have displaced hits.
    [HarmonyPatch(typeof(SemiFunc), nameof(SemiFunc.UIGetRectTransformPositionOnScreen))]
    internal static class CabaretMenuPointer
    {
        internal static Vector2 Local(RectTransform rect)
        {
            var page=rect.GetComponentInParent<MenuPage>();
            var pointer=SemiFunc.UIMousePosToUIPos();
            return rect.InverseTransformPoint(page.transform.position+new Vector3(pointer.x,pointer.y,0));
        }
        [HarmonyPrefix]
        static bool Position(RectTransform rectTransform, ref Vector2 __result)
        {
            if(!rectTransform||(!rectTransform.GetComponentInParent<DjDesk>()&&!rectTransform.GetComponentInParent<QuestConsole>()))return true;
            var page=rectTransform.GetComponentInParent<MenuPage>();if(!page)return true;
            var corners=new Vector3[4];rectTransform.GetWorldCorners(corners);
            __result=corners[0]-page.transform.position;return false;
        }
    }
}
