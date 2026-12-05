using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    internal static class StallFinishes
    {
        // shop220/stall_finishes.py packs the glTF G/B and Unity R/A channels together.
        // Sample this as linear data; the colour atlas stays in sRGB.
        internal static void Apply(StaticGltf source, JToken primitive, Material paint, List<UnityEngine.Object> owned)
        {
            var doc = source.Document;
            var pbr = doc["materials"][(int)primitive["material"]]["pbrMetallicRoughness"];
            paint.DisableKeyword("_EMISSION");
            if (paint.HasProperty("_EmissionColor")) paint.SetColor("_EmissionColor", Color.black);
            paint.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;

            var info = pbr["metallicRoughnessTexture"];
            // Older shop models have only scalar glTF finishes. The diffuse shader
            // fallback also works without allocating a texture it cannot sample.
            if (info == null || !paint.HasProperty("_MetallicGlossMap"))
            {
                if (paint.HasProperty("_Metallic")) paint.SetFloat("_Metallic", info == null ? ((float?)pbr["metallicFactor"] ?? 1f) : 0f);
                float smooth = info == null ? 1f - ((float?)pbr["roughnessFactor"] ?? 1f) : .25f;
                if (paint.HasProperty("_Glossiness")) paint.SetFloat("_Glossiness", smooth);
                if (paint.HasProperty("_Smoothness")) paint.SetFloat("_Smoothness", smooth);
                return;
            }

            var texture = doc["textures"][(int)info["index"]];
            var image = doc["images"][(int)texture["source"]];
            var map = new Texture2D(2, 2, TextureFormat.RGBA32, true, true)
            {
                name = paint.name + " finishes", filterMode = FilterMode.Trilinear,
                anisoLevel = 2, wrapMode = TextureWrapMode.Clamp
            };
            owned.Add(map);
            if (!ImageConversion.LoadImage(map, source.ImageBytes(image), true))
                throw new InvalidDataException("Invalid shop finish map in " + paint.name);
            paint.SetTexture("_MetallicGlossMap", map);
            paint.EnableKeyword("_METALLICGLOSSMAP");     // Built-in Standard
            paint.EnableKeyword("_METALLICSPECGLOSSMAP"); // URP Lit
            if (paint.HasProperty("_GlossMapScale")) paint.SetFloat("_GlossMapScale", 1f);
            if (paint.HasProperty("_Smoothness")) paint.SetFloat("_Smoothness", 1f);
            if (paint.HasProperty("_Metallic")) paint.SetFloat("_Metallic", 1f);
        }
    }
}
