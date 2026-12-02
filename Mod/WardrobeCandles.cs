using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal static class WardrobeCandles
    {
        // Radius along the wick-to-tip axis. Leave room at the sides for the transparent fringe.
        static readonly float[] Heights = { 0f, .06f, .16f, .31f, .44f, .60f, .75f, .89f, 1f };
        static readonly float[] Radii   = { .04f, .32f, .72f, 1f, .97f, .79f, .50f, .21f, .018f };

        internal static void Shape(Mesh mesh, int index)
        {
            var size = mesh.bounds.size;
            var centers = new Vector3[Heights.Length];
            var radii = new Vector2[Heights.Length];
            var bend = Quaternion.AngleAxis(index * 137.5f, Vector3.up) * Vector3.right * (size.y * .075f);
            for (int row = 0; row < Heights.Length; row++)
            {
                float h = Heights[row];
                centers[row] = Vector3.up * (h * size.y) + bend * (h * h);
                radii[row] = new Vector2(size.x, size.z) * (.67f * Radii[row]);
            }
            FlameSurface.SetRibbons(mesh, centers, radii, Heights, index * .61f);
        }

        internal static Light AddGlow(GameObject flame, int index)
        {
            var renderer = flame.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (index != 0) return null;
            var visuals = flame.GetComponentInParent<PlayerAvatarVisuals>(true);
            if (visuals && visuals.isMenuAvatar) return null;

            var glow = flame.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, .62f, .29f);
            glow.range = 1.05f;
            glow.intensity = .72f;
            glow.shadows = LightShadows.None;
            return glow;
        }

        internal static void Animate(Transform flame, int index, Vector3 localVelocity, float time, Light glow)
        {
            float seed = .71f + index * 2.37f;
            float breath = 2f * Mathf.PerlinNoise(time * 2.8f, seed) - 1f;
            float flutter = 2f * Mathf.PerlinNoise(time * 8.9f, seed + 7f) - 1f;
            float drift = 2f * Mathf.PerlinNoise(time * 1.75f, seed + 3.2f) - 1f;
            // Buoyancy remains vertical as the avatar nods. Filtered socket velocity
            // bends the flame into the passing air, with a little curl at the tip.
            Vector3 up = flame.parent.InverseTransformDirection(Vector3.up);
            Vector3 draft = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(localVelocity, up) * -.19f, .68f);
            Vector3 eddy = Vector3.ProjectOnPlane(new Vector3(breath * .13f + flutter * .06f, 0f, drift * .14f), up);
            flame.localRotation = Quaternion.FromToRotation(Vector3.up, up + draft + eddy) *
                                  Quaternion.AngleAxis(drift * 34f + flutter * 11f, Vector3.up);
            float heat = .75f * breath + .25f * flutter;
            float height = 1f + heat * .14f - Mathf.Clamp(Vector3.Dot(localVelocity, up) * .045f, -.14f, .14f);
            float width = 1f - (height - 1f) * .58f;
            flame.localScale = new Vector3(width, height, width);
            if (glow) glow.intensity = .72f * (1f + heat * .13f);
        }
    }
}
