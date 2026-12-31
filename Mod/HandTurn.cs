using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StarlightCabaret
{
    /// The game's own turning of a held thing (the rotate key held, the right mouse button if nobody has changed it, and the mouse or the stick) for what the hand holds without the grabber: a cocktail, the
    /// bottle (2.37.1, owner: «нельзя поворачивать напитки»). The same numbers as PhysGrabber's for a light thing: what the mouse pushes, how it runs on, twenty times a second round the view's own axes; the view stands
    /// still meanwhile. Let go, it stays as it was turned to whoever holds it. It leans only as far as what is in it stays inside. Only one's own; the others do not see it yet (the world would have to know).
    internal sealed class HandTurn
    {
        delegate Vector2 LookOf(InputManager input, out InputDevice device, bool travel); static readonly LookOf Look; static readonly AccessTools.FieldRef<InputManager, Dictionary<InputPercentSetting, int>> Settings; static readonly AccessTools.FieldRef<GameplayManager, float> Aim; static readonly AccessTools.FieldRef<PlayerController, float> Deaf;
        /// (The game is not ours: if it calls one of these otherwise one day, things are held as they were before, and nothing else happens.)
        static readonly bool able;
        static HandTurn()
        {
            try
            {
                Look = AccessTools.MethodDelegate<LookOf>(AccessTools.Method(typeof(InputManager), "LookInputGet")); Settings = AccessTools.FieldRefAccess<InputManager, Dictionary<InputPercentSetting, int>>("inputPercentSettings");
                Aim = AccessTools.FieldRefAccess<GameplayManager, float>("aimSensitivity"); Deaf = AccessTools.FieldRefAccess<PlayerController, float>("InputDisableTimer"); able = Look != null && Settings != null && Aim != null && Deaf != null;
            }
            catch (System.Exception e) { Debug.LogWarning("[Starlight Cabaret] A glass cannot be turned by hand: " + e.Message); }
        }
        const float Push = 225 * .145f, Fastest = 70, Rate = 20;
        Quaternion pose = Quaternion.identity; Vector2 speed; float still = 9;
        /// It has been turned by hand and stands so.
        internal bool Turned { get; private set; }
        /// For the checks: one's own thing is being turned just now, and how it stands to one's heading.
        internal static bool Turning { get; private set; } internal static Quaternion Pose { get; private set; } = Quaternion.identity;
        /// The key is this thing's: nobody types or has a menu, the device or a lens before him, and the grabber turns nothing itself.
        static bool Held => able && InputManager.instance && WorldKeys.Live && !EveningDevice.Open && !Pad.Layer && !Places.AtScope && !StageRoles.Flying && !(PhysGrabber.instance && PhysGrabber.instance.grabbed) && PlayerController.instance && Deaf(PlayerController.instance) <= 0 && SemiFunc.InputHold(InputKey.Rotate);
        /// Upright and as it came again (it has been at the lips).
        internal void Forget() { Turned = false; speed = Vector2.zero; still = 9; }
        /// How it stands now. `level`: untouched; `most`: so many degrees it may lean; `may`: the hand is free for it (it is not being drunk or poured from).
        internal Quaternion Of(in GoodsHand h, Quaternion level, float most, bool may)
        {
            if (!h.Own) return level; if (!Turned) pose = Quaternion.Inverse(h.Body) * level; var cam = Camera.main; bool held = may && cam && Held; float dt = Mathf.Min(h.Dt, .1f);
            if (held) { if (still > .1f) speed = Vector2.zero; still = 0; Turned = true; SemiFunc.CameraOverrideStopAim(); } else still += dt; bool turning = may && still <= .1f;
            if (turning && dt > 0)
            {
                float drag = held ? 1 : 10, keep = Mathf.Pow(1 - drag / 144, dt * 144); speed = Vector2.ClampMagnitude(speed * keep + (held ? Wanted() : Vector2.zero) * (Push * (1 - keep) / drag), Fastest);
                var by = Quaternion.AngleAxis(-speed.x, cam.transform.up) * Quaternion.AngleAxis(speed.y, cam.transform.right); pose = Quaternion.Inverse(h.Body) * (Quaternion.SlerpUnclamped(Quaternion.identity, by, dt * Rate) * (h.Body * pose));
            }
            else speed = Vector2.zero;
            if (Turned) { var up = pose * Vector3.up; float lean = Vector3.Angle(Vector3.up, up); if (lean > most) pose = Quaternion.FromToRotation(up, Vector3.RotateTowards(Vector3.up, up, most * Mathf.Deg2Rad, 0)) * pose; pose = Quaternion.Normalize(pose); }
            Turning = turning; Pose = pose; return h.Body * pose;
        }
        /// What the mouse or the stick asks for, as the grabber reads it.
        static Vector2 Wanted()
        {
            var v = Look(InputManager.instance, out var device, true);
            if (device is Gamepad) { float k = Mathf.InverseLerp(.2f, 1, v.magnitude), own = Settings(InputManager.instance).TryGetValue(InputPercentSetting.RotationSensitivityGamepad, out int set) ? set : 50; return Vector2.ClampMagnitude(v * (Mathf.Lerp(.5f, 2.5f, k * k) * Mathf.Pow(4, (own - 50) / 50)), 5); }
            v *= Mathf.Lerp(.2f, 2.5f, Aim(GameplayManager.instance) / 100); if (device is Pointer) { if (Time.unscaledDeltaTime <= 0) return Vector2.zero; v /= Time.unscaledDeltaTime * 144; } return new Vector2(Mathf.Clamp(v.x, -5, 5), Mathf.Clamp(v.y, -5, 5));
        }
    }
}
