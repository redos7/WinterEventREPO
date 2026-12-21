using HarmonyLib;
using UnityEngine;

namespace StarlightCabaret
{
    // Offline, the game's dynamic player body stands on the same surfaces
    // as the host simulation. Leave the native kinematic controller alone.
    [HarmonyPatch]
    internal static class StockLibraryGravity
    {
        internal struct Step
        {
            internal Rigidbody Body;
            internal Quaternion Frame;
            internal Vector3 Before;
            internal bool ShortJump, Clock;
        }

        static Rigidbody banked;
        static Quaternion upright, applied;
        static bool Walking(PlayerController pc) =>
            Places.UnderLibraryRoof && !NativeCabaretClient.Viewing &&
            pc && pc == PlayerController.instance && pc.rb && !pc.rb.isKinematic &&
            MoonDoorPlayers.Walking(PlayerAvatar.instance);

        static void SetOrientation(Rigidbody body, Quaternion q)
        {
            body.rotation = q;
            body.transform.rotation = q;
        }

        // Unbank only the pose we applied. Revives and level changes may
        // already have given this controller a fresh rotation.
        static void Release()
        {
            if (banked && Mathf.Abs(Quaternion.Dot(banked.rotation,applied)) > .9999f)
                SetOrientation(banked,upright);
            banked = null;
        }

        [HarmonyPatch(typeof(PlayerController),"FixedUpdate"), HarmonyPrefix]
        static void Begin(PlayerController __instance, bool ___JumpImpulse, out Step __state)
        {
            __state = default;
            if (__instance != PlayerController.instance) return;
            if (!Walking(__instance) || !GameDirector.instance ||
                GameDirector.instance.currentState != GameDirector.gameState.Main)
            {
                if (banked) Release();
                return;
            }
            __state = BeginStep(__instance.rb,___JumpImpulse);
        }

        internal static Step BeginStep(Rigidbody body, bool jump)
        {
            if (banked) Release();
            var frame = LibraryGravity.Frame(body.position);
            bool shortJump = jump && LibraryGravity.InStudy(body.position);
            bool clock = LibraryGravity.InClock(body.position,Vector3.Dot(body.linearVelocity,frame*Vector3.up),0);
            if (frame.x == 0 && !shortJump && !clock) return default;
            var state = new Step { Body = body, Frame = frame, ShortJump = shortJump, Clock = clock,
                                   Before = body.GetAccumulatedForce() };

            // The stock controller works in an upright frame. Keep its own
            // acceleration, sprint, slide, crouch, buffered jump and stamina.
            body.linearVelocity = Quaternion.Inverse(frame) * body.linearVelocity;
            return state;
        }

        [HarmonyPatch(typeof(PlayerController),"FixedUpdate"), HarmonyPostfix]
        internal static void EndStep(Step __state)
        {
            var body = __state.Body;
            if (!body || body.isKinematic) return;
            var frame = __state.Frame;
            // GetAccumulatedForce includes impulse / fixedDeltaTime. Rotate
            // just this update's contribution, leaving prior world forces
            // from contacts and held objects in their original directions.
            Vector3 stock = body.GetAccumulatedForce() - __state.Before;
            Vector3 local = stock;
            if (__state.ShortJump)
            {
                // The study has a much smaller bend than the village loop.
                // Match the host's cap to keep the head inside its radius.
                float limit = (5.5f - body.linearVelocity.y) * body.mass / Time.fixedDeltaTime;
                local.y = Mathf.Min(local.y, limit);
            }
            if (body.useGravity) local += Physics.gravity * body.mass;
            if (__state.Clock)
            {
                float limit = (LibraryGravity.ClockLaunch - body.linearVelocity.y) * body.mass / Time.fixedDeltaTime;
                local.y = Mathf.Clamp(stock.y, 0, Mathf.Max(0, limit)) - LibraryGravity.ClockGravity * body.mass;
            }
            var world = frame * local - stock;
            if (body.useGravity) world -= Physics.gravity * body.mass;
            body.AddForce(world, ForceMode.Force);
            if (frame.x == 0) return;
            body.linearVelocity = frame * body.linearVelocity;
            // The capsule and the stock grounded sphere are both children
            // of this transform. Their common pivot is at the player's feet.
            banked = body;
            upright = body.transform.rotation;
            applied = frame * upright;
            SetOrientation(body,applied);
        }

        // The stock stand-up query adds world Y to the sole even when the
        // capsule is sideways. Keep its mask, trigger policy and block timer.
        [HarmonyPatch(typeof(PlayerCollisionStand),nameof(PlayerCollisionStand.CheckBlocked)), HarmonyPrefix]
        static bool Headroom(PlayerCollisionStand __instance, CapsuleCollider ___Collider,
                             float ___setBlockedTimer, ref bool __result)
        {
            var pc = PlayerController.instance;
            if (!Walking(pc) || !___Collider || ___setBlockedTimer > 0) return true;
            var frame = LibraryGravity.Frame(pc.rb.position);
            if (frame.x == 0) return true;
            var up = frame * Vector3.up;
            var start = pc.rb.position + frame * __instance.Offset;
            float radius = ___Collider.radius;
            Vector3 a = start + up * radius, b = start + up * (___Collider.height - radius);
            __result = Physics.CheckCapsule(a,b,radius,__instance.LayerMask,QueryTriggerInteraction.Ignore) ||
                       Physics.CheckCapsule(a,b,radius,LayerMask.GetMask("HideTriggers"),QueryTriggerInteraction.Collide);
            return false;
        }
    }
}
