using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace StarlightCabaret
{
    // Always resize from the original shape. The rigidbody and its network
    // position stay in metres and the bottom of the collider never moves.
    internal sealed class MoonDoorBody
    {
        internal readonly Collider Collider;
        readonly Vector3 center, size;
        readonly float radius;

        internal MoonDoorBody(Collider collider)
        {
            Collider = collider;
            if (collider is CapsuleCollider capsule)
            {
                radius = capsule.radius;
                size.y = capsule.height;
                center = capsule.center;
            }
            else if (collider is BoxCollider box)
            {
                size = box.size;
                center = box.center;
            }
        }

        internal void Fit(float scale, bool crouched = false, bool low = false)
        {
            if (!Collider) return;
            float height = !crouched ? size.y : Mathf.Max(radius * 2, low ? size.y * .25f : size.y - .7f);
            if (Collider is CapsuleCollider capsule)
            {
                capsule.radius = radius * scale;
                capsule.height = height * scale;
                capsule.center = center - Vector3.up * ((size.y - height * scale) * .5f);
            }
            else if (Collider is BoxCollider box)
            {
                var scaled = size * scale;
                if (crouched) scaled.y = Mathf.Max(.3f, height) * scale;
                box.size = scaled;
                box.center = center - Vector3.up * ((size.y - scaled.y) * .5f);
            }
        }

        internal void Restore() => Fit(1);
    }

    internal static class MoonDoorPlayers
    {
        static readonly AccessTools.FieldRef<PlayerAvatar, bool> Fallen =
            AccessTools.FieldRefAccess<PlayerAvatar, bool>("isTumbling");

        internal static bool Walking(PlayerAvatar avatar) =>
            (!avatar || !Fallen(avatar)) && (avatar != PlayerAvatar.instance || !StageRoles.Flying);
    }
}
