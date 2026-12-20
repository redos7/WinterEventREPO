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
        static readonly Vector3[] Corners=new Vector3[4];
        // A persistent console is a page in its own right. Keep pageUnderThisPage for Back,
        // but do not inherit Escape's inactive state when a nested search/text prompt returns.
        internal static void OwnPage(MenuPage page)
        {
            AccessTools.Field(typeof(MenuPage),"parentPage").SetValue(page,page);
            MenuManager.instance.PageSetCurrent(MenuPageIndex.PopUp,page);
        }
        internal static Vector2 Local(RectTransform rect)
        {
            return Local(rect,SemiFunc.UIMousePosToUIPos());
        }
        internal static Vector2 Local(RectTransform rect,Vector2 pointer)
        {
            var page=rect.GetComponentInParent<MenuPage>();
            return rect.InverseTransformPoint(page.transform.position+new Vector3(pointer.x,pointer.y,0));
        }
        internal static bool Ours(RectTransform rect)=>rect&&(rect.GetComponentInParent<DjDesk>()||rect.GetComponentInParent<QuestConsole>()||rect.GetComponentInParent<KaraokeCard>());
        [HarmonyPrefix]
        static bool Position(RectTransform rectTransform, ref Vector2 __result)
        {
            if(!Ours(rectTransform))return true;
            var page=rectTransform.GetComponentInParent<MenuPage>();if(!page)return true;
            rectTransform.GetWorldCorners(Corners);
            __result=Corners[0]-page.transform.position;return false;
        }
    }
    [HarmonyPatch(typeof(SemiFunc),nameof(SemiFunc.UIMouseGetLocalPositionWithinRectTransform),new[]{typeof(RectTransform),typeof(Vector2)})]
    internal static class CabaretMenuSliderPointer
    {
        [HarmonyPrefix]
        static bool Position(RectTransform rectTransform,Vector2 mousePos,ref Vector2 __result)
        {
            if(!CabaretMenuPointer.Ours(rectTransform))return true;
            __result=CabaretMenuPointer.Local(rectTransform,mousePos)-rectTransform.rect.min;return false;
        }
    }
}
