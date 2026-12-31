using System;
using HarmonyLib;
using UnityEngine;
namespace StarlightCabaret
{
    /// (2.34.84) One key for the panel of one's own role: the host's desk, the operator's, the DJ's. The same key closes it, as
    /// Esc does. It opens over the pause page nobody sees (as the DJ's booth and the stall do), and leaving it, by the key, by
    /// Esc or by «Назад», leaves both, straight back into the world. It only opens a page: nothing of the role is switched.
    internal static class RoleDesk
    {
        static readonly AccessTools.FieldRef<MenuManager,MenuPage> Current=AccessTools.FieldRefAccess<MenuManager,MenuPage>("currentMenuPage");
        static readonly AccessTools.FieldRef<MapToolController,bool> MapUp=AccessTools.FieldRefAccess<MapToolController,bool>("Active");
        static float next;
        /// The role whose desk this player may open now, or null (a guest, the jury, a world without the desks). The pause menu's
        /// entry asks the same.
        internal static string Role
        {
            get
            {
                if(!NativeCabaretClient.Active||NativeCabaretClient.QuestDefs==null&&!StageRoles.Supported)return null;
                string role=(string)StageRoles.Mine?["role"]?["kind"];
                return role=="dj"||(role=="host"||role=="operator")&&NativeCabaretClient.QuestDefs!=null?role:null;
            }
        }
        // The old Input and the game's Input System both, as the role's other keys: whichever is live on this machine.
        static KeyCode named;static UnityEngine.InputSystem.Key key;
        static bool Pressed()
        {
            var code=CabaretPlugin.DeskKey;if(code==KeyCode.None)return false;if(Input.GetKeyDown(code))return true;
            if(code!=named){named=code;string name=code.ToString();if(!Enum.TryParse(name.StartsWith("Alpha")?"Digit"+name.Substring(5):name.StartsWith("Keypad")?"Numpad"+name.Substring(6):name,out key))key=UnityEngine.InputSystem.Key.None;}
            var board=UnityEngine.InputSystem.Keyboard.current;return board!=null&&key!=UnityEngine.InputSystem.Key.None&&board[key].wasPressedThisFrame;
        }
        /// The key is still down from the press that opened or closed a desk: its letters (the keyboard repeats them) are nobody's.
        internal static bool Held{get=>held||QuestConsole.Turning;private set=>held=value;}static bool held;
        /// Every frame, before the pages read the keyboard (Pad).
        internal static void Frame()
        {
            if(held&&!Input.GetKey(CabaretPlugin.DeskKey)&&!(UnityEngine.InputSystem.Keyboard.current is UnityEngine.InputSystem.Keyboard b&&key!=UnityEngine.InputSystem.Key.None&&b[key].isPressed))Held=false;
            bool pad=Pad.Down(PadKey.Desk);if(!pad&&!Pressed()||Time.unscaledTime<next||!Application.isFocused||!MenuManager.instance)return;
            // A letter of a message, a song's title or a name is a letter.
            if(WorldKeys.Typing||QuestConsole.Typing||DjDesk.Typing)return;
            if(QuestConsole.DeskOpen||DjDesk.Shown){next=Time.unscaledTime+.25f;Held=!pad;if(QuestConsole.DeskOpen)QuestConsole.Shown.CloseTop();else DjDesk.CloseTop();return;}
            // In the world and nowhere else: no page up, no telescope or planets at the eye, the map not in the hand.
            if(!WorldKeys.Live||Current(MenuManager.instance)||Places.AtScope||SemiFunc.IsSpectating()||!LevelGenerator.Instance||!LevelGenerator.Instance.Generated)return;
            var map=PlayerController.instance?PlayerController.instance.playerAvatarScript?.mapToolController:null;if(map&&MapUp(map)||SemiFunc.InputHold(InputKey.Map))return;
            string role=Role;if(role==null)return;
            next=Time.unscaledTime+.25f;Held=!pad;if(role=="dj")DjDesk.Show(true);else QuestConsole.Open(role,true);
        }
        /// The page under a desk opened from the world.
        internal static void Under(){if(!Current(MenuManager.instance))MenuManager.instance.PageOpen(MenuPageIndex.Escape);}
        internal static bool Top(MenuPage page)=>MenuManager.instance&&Current(MenuManager.instance)==page;
        /// «[K] пульт ведущего», as the role's line and the pad's card say it.
        internal static string Hint(string role)=>"["+CabaretPlugin.DeskKey+"] "+Named(role);
        internal static string Named(string role)=>role=="host"?L.T("пульт ведущего"):role=="operator"?L.T("пульт оператора"):L.T("пульт диджея");
    }
}
