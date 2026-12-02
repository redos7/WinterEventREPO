using UnityEngine;

namespace StarlightCabaret
{
    internal static class WardrobeCandles
    {
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        internal static Light AddGlow(GameObject flame, int index)
        {
            // The two nested surfaces already sample amber and ivory in the emission atlas.
            var renderer = flame.GetComponent<MeshRenderer>();
            if (renderer.sharedMaterial.HasProperty(EmissionColor))
            {
                var emission = new MaterialPropertyBlock();
                emission.SetColor(EmissionColor, Color.white * 2.2f);
                renderer.SetPropertyBlock(emission);
            }

            if (index != 0) return null;
            var visuals = flame.GetComponentInParent<PlayerAvatarVisuals>(true);
            if (visuals && visuals.isMenuAvatar) return null;

            // The five wicks are close enough to share one shadowless pool of warm light.
            var glow = flame.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, .61f, .26f);
            glow.range = 1.05f;
            glow.intensity = .72f;
            glow.shadows = LightShadows.None;
            return glow;
        }

        internal static void Animate(Transform flame, int index, Vector3 localVelocity, float time)
        {
            // Pitch and roll about the wick. Both colors of the flame move together.
            float phase = index * 2.37f;
            float flutter = Mathf.Sin(time * 8.1f + phase + .7f * Mathf.Sin(time * 3.2f + phase));
            float eddy = Mathf.Sin(time * 5.3f - phase + .5f * Mathf.Sin(time * 2.1f));
            var draft = Vector3.ClampMagnitude(new Vector3(-localVelocity.x, 0, -localVelocity.z) * .15f, .59f);
            var tip = Vector3.up + draft + new Vector3(flutter * .08f, 0, eddy * .06f);
            flame.localRotation = Quaternion.FromToRotation(Vector3.up, tip);

            float height = 1f + flutter * .075f - Mathf.Clamp(localVelocity.y * .045f, -.14f, .14f);
            float width = 1f - (height - 1f) * .45f;
            flame.localScale = new Vector3(width, height, width);
        }

        internal static void Flicker(Light glow, float time)
        {
            if (glow) glow.intensity = .72f * VenuePracticalLights.Candle(time, 0);
        }
    }
}
