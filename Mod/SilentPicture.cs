using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The picture as an old film: all of it, or what lies within some balls of the world, with colour running out over it from
    // a point. One pass over the finished picture. It reads how far everything is from the depth texture the game's own
    // moonlight has the camera draw anyway, so nothing is drawn twice for it. Nothing at all runs while nobody asks.
    internal static class SilentPicture
    {
        internal const int Most = 8;
        /// How much of the whole picture is film, 0..1; its grain and how much brighter or darker this moment is.
        internal static float Whole, Grain = .1f, Flicker;
        /// Where the colour comes from and how far it has run.
        internal static Vector4 Colour;
        /// Where across the picture there is a scratch, how strong, how wide; how white everything is.
        internal static Vector4 Scratch;
        internal static readonly Vector4[] Spots = new Vector4[Most];
        internal static int SpotCount;
        internal static bool Running => cam;
        internal static bool Supported => Look();

        static readonly int EyeId = Shader.PropertyToID("_FilmEye"), RayId = Shader.PropertyToID("_FilmRay"), ColourId = Shader.PropertyToID("_FilmColour"), LookId = Shader.PropertyToID("_FilmLook"),
            ScratchId = Shader.PropertyToID("_FilmScratch"), DepthId = Shader.PropertyToID("_FilmDepth"), SpotsId = Shader.PropertyToID("_FilmSpots"), CountId = Shader.PropertyToID("_FilmSpotCount"), CopyId = Shader.PropertyToID("_FilmCopy");
        static Camera cam;
        static CommandBuffer pass;
        static Material look;
        static bool tried;

        static bool Look()
        {
            if (look) return true;
            if (tried) return false;
            tried = true;
            var shader = FestiveShaders.Find("StarlightCabaret/SilentPicture", null);
            if (!shader) return false;
            look = new Material(shader) { name = "Silent picture", hideFlags = HideFlags.HideAndDontSave };
            return true;
        }

        /// Once a frame, after everybody has said what they want of it.
        internal static void Tick()
        {
            bool want = (Whole > .002f || SpotCount > 0 || Scratch.w > .002f) && Look();
            var eye = want ? Camera.main : null;
            if (eye != cam || cam is not null && !cam) Unhook();
            if (!eye || cam) return;
            cam = eye;
            cam.depthTextureMode |= DepthTextureMode.Depth;
            pass = new CommandBuffer { name = "Silent picture" };
            pass.GetTemporaryRT(CopyId, -1, -1, 0, FilterMode.Bilinear);
            pass.Blit(BuiltinRenderTextureType.CameraTarget, CopyId);
            pass.Blit(CopyId, BuiltinRenderTextureType.CameraTarget, look);
            pass.ReleaseTemporaryRT(CopyId);
            cam.AddCommandBuffer(CameraEvent.AfterImageEffects, pass);
            Camera.onPreCull += Before;
        }
        static void Before(Camera c)
        {
            if (c != cam || !look) return;
            var t = c.transform; var p = c.projectionMatrix;
            look.SetMatrix(EyeId, Matrix4x4.TRS(t.position, t.rotation, Vector3.one));
            look.SetVector(RayId, new Vector4(1 / p.m00, 1 / p.m11, Upside ? 1 : 0, 0));
            // (This comes after whoever shortens the view for its own place: Places.Film.Before.)
            float near = 1 / c.nearClipPlane, far = 1 / c.farClipPlane;
            look.SetVector(DepthId, SystemInfo.usesReversedZBuffer ? new Vector4(near - far, far, 0, 0) : new Vector4(far - near, near, 0, 0));
            look.SetVector(ColourId, Colour);
            look.SetVector(LookId, new Vector4(Whole, Grain, Flicker, Time.unscaledTime % 600));
            look.SetVector(ScratchId, Scratch);
            look.SetVectorArray(SpotsId, Spots);
            look.SetFloat(CountId, SpotCount);
        }
        internal static bool Upside;
        internal static void Unhook()
        {
            Camera.onPreCull -= Before;
            if (cam && pass != null) cam.RemoveCommandBuffer(CameraEvent.AfterImageEffects, pass);
            pass?.Release(); pass = null; cam = null;
        }
    }
}
