using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed class StageEntranceLight : IDisposable
    {
        readonly GameObject projection;
        readonly Texture2D mask;
        readonly Material gold;
        float timeOpen, brightness;

        internal StageEntranceLight(Transform root, Vector3 microphone)
        {
            var shader = Shader.Find("Sprites/Default");
            if (!shader || !shader.isSupported) return;
            mask = StarMask();
            gold = new Material(shader) { name = "Gold star gobo", mainTexture = mask };
            projection = GameObject.CreatePrimitive(PrimitiveType.Quad);
            projection.name = "Curtain light on stage";
            projection.SetActive(false);
            var collider = projection.GetComponent<Collider>();
            collider.enabled = false;
            UnityEngine.Object.Destroy(collider);
            var floor = projection.transform;
            floor.SetParent(root, false);
            // The performer's mark is just upstage of the microphone stand.
            floor.localPosition = new Vector3(microphone.x, .478f, microphone.z + .30f);
            floor.localRotation = Quaternion.Euler(90, 0, 0);
            var renderer = projection.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = gold;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        static Texture2D StarMask()
        {
            const int size = 128;
            var pixels = new Color32[size * size];
            for (int j = 0; j < size; j++)
            for (int i = 0; i < size; i++)
            {
                float x = Mathf.Abs((i + .5f) * 2 / size - 1);
                float y = Mathf.Abs((j + .5f) * 2 / size - 1);
                // Two pairs of long tapered rays, four shorter rays and a beveled diamond.
                float longRay = Mathf.Max(x, y) / .95f + Mathf.Min(x, y) / .15f;
                float shortRay = (x + y) * 1.11f + Mathf.Abs(x - y) * 7.7f;
                float inside = Mathf.Min(longRay, shortRay);
                float edge = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.83f, 1.04f, inside));
                float bevel = 1 - Mathf.Clamp01(Mathf.Abs(x + y - .49f) / .035f);
                float halo = Mathf.Exp(-5.5f * (x*x + y*y)) * Mathf.Clamp01((1 - Mathf.Max(x,y)) * 5);
                float alpha = edge * .65f + bevel * .38f + halo * .17f;
                var color = Color.Lerp(new Color(1f,.58f,.22f), new Color(1f,.88f,.60f),
                    Mathf.Clamp01(edge * .6f + bevel + halo * .28f));
                color.a = Mathf.Clamp01(alpha);
                pixels[j * size + i] = color;
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) {
                name = "Eight-point cabaret gobo", wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear, anisoLevel = 4
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        internal void Tick(bool opening, float aperture, float delta)
        {
            if (!projection) return;
            timeOpen = opening && aperture >= 1 ? Mathf.Min(timeOpen + delta, 2.4f) : 0;
            float fade = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.55f, 2.4f, timeOpen));
            float target = opening ? Mathf.Clamp01(aperture * 6) * fade : 0;
            brightness = Mathf.MoveTowards(brightness, target, delta * 3);
            if (brightness <= 0 || aperture <= 0)
            {
                if (projection.activeSelf) projection.SetActive(false);
                return;
            }
            float spread = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.16f, 1, aperture));
            projection.transform.localScale = new Vector3(Mathf.Lerp(.24f, 2.8f, spread), Mathf.Lerp(3.2f, 2.8f, spread), 1);
            gold.color = new Color(1, 1, 1, brightness);
            if (!projection.activeSelf) projection.SetActive(true);
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(projection);
            UnityEngine.Object.Destroy(gold);
            UnityEngine.Object.Destroy(mask);
        }
    }
}
