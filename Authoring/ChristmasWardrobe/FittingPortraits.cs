// Offline authoring only. Capture after Show(preset) and a warm-up frame on
// CabaretFittingPreview. Keep the native pose, lights and accessory shaders.
using UnityEngine;

internal static class FittingPortraits
{
    internal const int Tile = 128;

    internal static void Capture(Camera camera, Transform rig, Texture2D frame, Texture2D atlas, int preset)
    {
        // Use the visible top of the hat, not the inflated rotating bounds of
        // a feather or an antler. Input is the full, solid-background portrait.
        var pixels = frame.GetPixels32();
        var background = pixels[0];
        int top = frame.height - 1;
        for (; top >= 0; --top)
        {
            int hits = 0;
            for (int x = 0; x < frame.width; ++x)
            {
                var p = pixels[top * frame.width + x];
                if (Mathf.Abs(p.r-background.r)+Mathf.Abs(p.g-background.g)+Mathf.Abs(p.b-background.b) > 20)
                    hits++;
            }
            if (hits >= 2) break;
        }
        if (top <= 0) throw new System.InvalidOperationException("Empty portrait " + preset);

        var original = camera.targetTexture;
        var active = RenderTexture.active;
        var position = camera.transform.localPosition;
        float half = camera.orthographicSize, aspect = camera.aspect;
        float crown = ((top + 1f) / frame.height * 2f - 1f) * half + .06f;
        float chest = Vector3.Dot(rig.position + Vector3.up * .86f - camera.transform.position, camera.transform.up);
        float width = Mathf.Max(1.03f, crown - chest);
        var hi = RenderTexture.GetTemporary(Tile*2, Tile*2, 24, RenderTextureFormat.ARGB32,
                                             RenderTextureReadWrite.Default, original.antiAliasing);
        var lo = RenderTexture.GetTemporary(Tile, Tile, 0, RenderTextureFormat.ARGB32);
        try
        {
            camera.transform.position += camera.transform.up * (crown - width*.5f);
            camera.orthographicSize = width*.5f;
            camera.aspect = 1;
            camera.targetTexture = hi;
            camera.Render();
            hi.filterMode = FilterMode.Bilinear;
            Graphics.Blit(hi, lo);
            RenderTexture.active = lo;
            atlas.ReadPixels(new Rect(0, 0, Tile, Tile), (preset-1)*Tile, 0, false);
        }
        finally
        {
            RenderTexture.active = active;
            camera.targetTexture = original;
            camera.aspect = aspect;
            camera.orthographicSize = half;
            camera.transform.localPosition = position;
            RenderTexture.ReleaseTemporary(hi);
            RenderTexture.ReleaseTemporary(lo);
        }
    }
}
