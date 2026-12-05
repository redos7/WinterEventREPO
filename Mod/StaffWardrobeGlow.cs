using UnityEngine;
namespace StarlightCabaret
{
    // Only emissive palette texels (headphone diffusers and garland bulbs) change.
    // Property blocks avoid per-avatar material allocations and never recolour the cloth.
    internal sealed class StaffWardrobeGlow : MonoBehaviour
    {
        Renderer surface;
        MaterialPropertyBlock properties;
        void Awake() { surface = GetComponent<Renderer>(); properties = new MaterialPropertyBlock(); }
        void LateUpdate()
        {
            if (!surface) return;
            surface.GetPropertyBlock(properties);
            properties.SetColor("_EmissionColor", Color.HSVToRGB(Mathf.Repeat(Time.unscaledTime / 14f, 1), .55f, 1.2f));
            surface.SetPropertyBlock(properties);
        }
    }
}
