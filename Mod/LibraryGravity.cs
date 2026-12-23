using HarmonyLib;
using UnityEngine;

namespace StarlightCabaret
{
    // The floor, the player's soles and the capsule centre share one radial
    // line. No latched room flag or extra network state is needed on a turn.
    [HarmonyPatch]
    internal static class LibraryGravity
    {
        internal static Vector3 Well => CabaretPlugin.Origin + MoonDoor.Local + new Vector3(0,-6.48f,6.92f);
        internal const float ClockGravity = 4.25f, ClockLaunch = 3.65f;
        internal static bool TunnelEnabled => !NativeCabaretClient.Active || NativeCabaretClient.Implements("clock_tunnel");
        internal static bool Wheel(Vector3 q) => q.z >= 16.5f && Mathf.Abs(q.x-4.5f)<=5.6f
            && q.y>=-28 && q.y<=-16 && TunnelEnabled;
        // Behind the gate in the rail of the run below (hour_wheel.rs has the same). A body in the wheel never has its
        // middle this near the rail.
        internal static bool Workshop(Vector3 q) => q.x>=5.91f && q.x<=17 && q.z>=51.5f && q.z<=60 && q.y>=-28 && q.y<=-23;

        internal static bool InClock(Vector3 world, float rise, float half)
        {
            var q = world - Well;
            // Entering a slow strip during a normal jump must not convert
            // the remaining upward speed into a flight through the axle.
            float lift = 5 - Mathf.Abs(q.y+22) - half;
            if (rise>0 && lift+rise*rise/(2*ClockGravity)>1.85f) return false;
            if (Wheel(q) && q.z>=34)
                return (q.z<47 || Mathf.Abs(q.x-4.5f)<1.75f) && (q.y<=-22 ? q.z>=56 && q.z<=70 : q.z>=75 && q.z<=89);
            return Mathf.Abs(q.x - 4.5f) <= 2.55f && q.y >= -27.35f && q.y <= -22.8f
                && q.z >= 6 && q.z <= 16.8f;
        }

        static bool Study(Vector3 q) => q.x>=11.4f && q.x<=16.9f && q.y>=-13 && q.y<=-6 && q.z<=-2;
        internal static bool InStudy(Vector3 world) => Study(world-Well);

        // Mirrors Server/src/library_gravity.rs. Pitch about the world's X
        // axis keeps local -Z tangent to the path, even at the vertical.
        internal static Quaternion Frame(Vector3 world)
        {
            if(Places.BehindGlass(world)||Places.Aloft(world))return Quaternion.identity;
            if(Places.UnderIce(world))return Places.Below(world)?new Quaternion(1,0,0,0):Quaternion.identity;
            var q=world-Well;
            if(Wheel(q) && q.z>=34)
            {
                // Two parallel runs share a single centre plane. At the fork
                // the centre lane continues level back through the clock.
                float below=-22-q.y;
                if(q.z>93) return Bend(93-q.z,below);
                if(q.z<40 && Mathf.Abs(q.x-4.5f)>2) return Bend(40-q.z,below);
                if(below<0) return new Quaternion(1,0,0,0);
            }
            if(Study(q) && q.z< -6.9f)
                return Bend(-6.9f-q.z,Mathf.Max(0,-9.66f-q.y));
            if(q.y>=-46 && q.y<=-36 && (Mathf.Abs(q.x)>7.7f || Mathf.Abs(q.z)>7.9f))
            {
                float below=-41.187f-q.y;
                if(q.z< -14.8f && Mathf.Abs(q.x)<1.45f)
                    return Bend(-14.8f-q.z,below);
                if(below<0)return new Quaternion(1,0,0,0);
            }
            return Quaternion.identity;
        }

        static Quaternion Bend(float south,float below)
        {
            float a=.5f*Mathf.Atan2(south,below);
            return new Quaternion(Mathf.Sin(a),0,0,Mathf.Cos(a));
        }

        // CameraPosition owns the smoothed parent of the aim, crouch, bob
        // and listener rigs. Store the unbanked pose between controller
        // samples so smoothing never feeds a previous rotation back in.
        static CameraPosition banked;
        static Vector3 restPosition;
        static Quaternion restRotation;
        [HarmonyPatch(typeof(CameraPosition),"Update"),HarmonyPrefix]
        static void Unbank(CameraPosition __instance)
        {
            if(!banked || banked!=__instance)return;
            banked.transform.SetPositionAndRotation(restPosition,restRotation);
            banked=null;
        }

        [HarmonyPatch(typeof(CameraPosition),"Update"),HarmonyPostfix]
        internal static void PoseCamera(CameraPosition __instance)
        {
            bool diving=Places.DivePose(out float pitch,out float drop);
            if(!Places.UnderLibraryRoof && !Places.InWater && !diving || !__instance.playerTransform)return;
            var pc=PlayerController.instance;
            if(!pc || !pc.rb || !MoonDoorPlayers.Walking(PlayerAvatar.instance))return;
            var feet=pc.rb.position;
            var turn=Frame(feet);
            if(turn.x==0&&!diving)return;
            var rig=__instance.transform;
            if((rig.position-feet).sqrMagnitude>9)return;
            restPosition=rig.position;
            restRotation=rig.rotation;
            banked=__instance;
            var offset=__instance.playerOffset;
            if(rig.parent)offset=rig.parent.TransformVector(offset);
            rig.SetPositionAndRotation(restPosition+turn*offset-offset,turn*restRotation);
            if(!diving||!Camera.main)return;
            // Head over heels about the guest's own ears: down to the ice, and up out of the water (StillWaterDive.cs).
            var eye=Camera.main.transform;var at=eye.position;
            var over=Quaternion.AngleAxis(pitch,eye.right);
            rig.SetPositionAndRotation(at+over*(rig.position-at)+turn*(Vector3.up*drop),over*rig.rotation);
        }
    }
}
