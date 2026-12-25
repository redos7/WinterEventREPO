using UnityEngine;
namespace StarlightCabaret
{
    /// (2.34.30) The one answer to «may a key act in the world now». The game's chat takes letters while the cursor stays
    /// locked, so «the cursor is locked» alone let every letter of a message act as a key as well: a digit was a vote, «f»
    /// took the DJ off the desk, «e» at the microphone put the stage light out. Every key of the mod asks here.
    internal static class WorldKeys
    {
        static int seen=-10,since=-10;
        static bool TextNow=>DeskField.Typing!=null||!SemiFunc.NoTextInputsActive();
        /// Somebody types: the chat, a prompt of the game, a field of ours; and one frame after, so that the key that
        /// closes the text does nothing else. The very frame a text opens does not count: the key that opened it (T
        /// opens the chat and replays the bells) still does its own thing once.
        internal static bool Typing
        {
            get
            {
                int f=Time.frameCount;
                if(TextNow){if(f-seen>1)since=f;seen=f;return f>since;}
                return f-seen<=1;
            }
        }
        /// Asked every frame (CabaretPlugin), so that the frame a text opened is known whoever asks later.
        internal static void Watch(){_=Typing;}
        internal static bool Locked=>Cursor.lockState==CursorLockMode.Locked&&!Cursor.visible;
        /// In the world, not in a menu, and nobody types.
        internal static bool Live=>Locked&&!Typing;
        /// While the device is held up (Tab, EveningDevice) its keys are its own and do nothing else.
        static bool Device(KeyCode key)=>key!=KeyCode.Escape&&EveningDevice.Open;
        internal static bool Down(KeyCode key)=>!Typing&&!Device(key)&&(Input.GetKeyDown(key)||Pad.World(key));
        internal static bool Held(KeyCode key)=>!Typing&&!Device(key)&&(Input.GetKey(key)||key==CabaretPlugin.UseKey&&Pad.UseHeld);
    }

    /// (2.34.30) A question answered by pressing the same thing again. The second press counts only after Gap: the stock
    /// button lets a press through 0.25 s after the last, so a double click used to go straight past «Точно?». The
    /// question goes away by itself after Window.
    internal sealed class TwoPress
    {
        internal const float Gap=.4f,Window=4f;
        string key;float at;
        internal string Asked=>key!=null&&Left>0?key:null;
        internal bool Asking(string k)=>Asked==k&&k!=null;
        internal float Left=>key==null?0:Mathf.Max(0,at+Window-Time.unscaledTime);
        /// Asked and not answered in time (for whoever repaints the button).
        internal bool Lapsed=>key!=null&&Left<=0;
        /// True: do it.
        internal bool Press(string k)
        {
            if(Asking(k)){if(Time.unscaledTime-at<Gap)return false;key=null;return true;}
            key=k;at=Time.unscaledTime;return false;
        }
        /// Asked by something else than the button that answers (a slider let go).
        internal void Ask(string k){key=k;at=Time.unscaledTime;}
        internal void Clear()=>key=null;
    }

    /// (2.34.30) What a toggle asks for: a state, not «the other way». A second press of the same toggle within Same
    /// seconds (a double click) asks for the same state again; later it is a press of its own.
    internal static class Wanted
    {
        internal const float Same=.6f;
        static string last;static float at=-10;static bool want;
        internal static bool Not(string key,bool now)=>Not(key,now,out _);
        internal static bool Not(string key,bool now,out bool fresh)
        {
            fresh=last!=key||Time.unscaledTime-at>=Same;
            if(fresh){last=key;at=Time.unscaledTime;want=!now;}
            return want;
        }
    }
}
