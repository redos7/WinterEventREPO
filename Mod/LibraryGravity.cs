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
        static bool Study(Vector3 q) => q.x>=11.4f && q.x<=16.9f && q.y>=-13 && q.y<=-6 && q.z<=-2;
        internal static bool InStudy(Vector3 world) => Study(world-Well);

        // Mirrors Server/src/library_gravity.rs. Pitch about the world's X
        // axis keeps local -Z tangent to the path, even at the vertical.
        internal static Quaternion Frame(Vector3 world)
        {
            var q=world-Well;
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
            if(!Places.UnderLibraryRoof || !__instance.playerTransform)return;
            var pc=PlayerController.instance;
            if(!pc || !pc.rb || !MoonDoorPlayers.Walking(PlayerAvatar.instance))return;
            var feet=pc.rb.position;
            var turn=Frame(feet);
            if(turn.x==0)return;
            var rig=__instance.transform;
            if((rig.position-feet).sqrMagnitude>9)return;
            restPosition=rig.position;
            restRotation=rig.rotation;
            banked=__instance;
            var offset=__instance.playerOffset;
            if(rig.parent)offset=rig.parent.TransformVector(offset);
            rig.SetPositionAndRotation(restPosition+turn*offset-offset,turn*restRotation);
        }
    }
}
