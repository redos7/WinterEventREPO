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
            // On a gamepad the pointer is where the focus is (PadMenu), or nowhere.
            if(Pad.On)return PadMenu.Pointer(out var world)?(Vector2)rect.InverseTransformPoint(world):new Vector2(-1e5f,-1e5f);
            return Local(rect,SemiFunc.UIMousePosToUIPos());
        }
        internal static Vector2 Local(RectTransform rect,Vector2 pointer)
        {
            var page=rect.GetComponentInParent<MenuPage>();
            return rect.InverseTransformPoint(page.transform.position+new Vector3(pointer.x,pointer.y,0));
        }
        internal static bool Ours(RectTransform rect)=>rect&&(rect.GetComponentInParent<DjDesk>()||rect.GetComponentInParent<QuestConsole>()||rect.GetComponentInParent<KaraokeCard>()||
            rect.GetComponentInParent<MyPointsCard>()||rect.GetComponentInParent<RoomPasswordPrompt>()||rect.GetComponentInParent<CabaretJoinOverlay>());
        [HarmonyPrefix]
        static bool Position(RectTransform rectTransform, ref Vector2 __result)
        {
            if(!Ours(rectTransform))return true;
            var page=rectTransform.GetComponentInParent<MenuPage>();if(!page)return true;
            rectTransform.GetWorldCorners(Corners);
            __result=Corners[0]-page.transform.position;return false;
        }
    }
    /// (2.34.30) The painted plate of a button (DeskPlate): what takes the press.
    internal sealed class PlateTarget:MonoBehaviour{internal RectTransform Area;}
    // The stock button is pressed on its word and 10 units beside it: the ends of a wide plate, its state chip and its key took
    // nothing. A plated button is pressed anywhere on its plate, and nowhere else.
    [HarmonyPatch(typeof(MenuButton),"RegisterHover")]
    internal static class CabaretPlatePointer
    {
        static readonly AccessTools.FieldRef<MenuManager,bool> KeysNavigate=AccessTools.FieldRefAccess<MenuManager,bool>("isKeyboardNavigating");
        [HarmonyPrefix]
        static bool Plate(MenuButton __instance,MenuPage ___parentPage,RectTransform ___rectTransformSelection,MenuScrollBox ___menuScrollBox,UnityEngine.UI.ScrollRect ___scrollRect)
        {
            var target=__instance.GetComponent<PlateTarget>();if(!target||!target.Area||!CabaretMenuPointer.Ours(target.Area))return true;
            var element=___rectTransformSelection?___rectTransformSelection.GetComponent<MenuSelectableElement>():null;
            if(SemiFunc.InputMode()==InputModes.MouseAndKeyboard&&!KeysNavigate(MenuManager.instance)&&(!element||element.IsInteractable()))
                SemiFunc.UIMouseHover(___parentPage,target.Area,__instance.MenuID,0,0,___menuScrollBox,___scrollRect);
            return false;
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
