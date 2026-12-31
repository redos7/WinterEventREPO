using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The light of everything that bursts at this moment. Every firework says where it shines and how; once a frame the eight
    // strongest are given to the smoke in the sky and to one pass over the picture that lays them on snow, walls, roofs, faces
    // and panes (SaluteLight.shader). Its cost is the same for one burst or for sixty. Nothing runs while the sky is dark.
    internal static class SaluteSky
    {
        internal const int Most = 8;
        struct Lamp { internal Vector3 At; internal Color Tint; internal float Reach, Soft, Worth; }
        static readonly List<Lamp> lamps = new List<Lamp>(); static readonly Vector4[] places = new Vector4[Most], tints = new Vector4[Most], houses = new Vector4[4], halves = new Vector4[4]; static int houseCount;
        static readonly int LightId = Shader.PropertyToID("_SalLight"), TintId = Shader.PropertyToID("_SalTint"), CountId = Shader.PropertyToID("_SalCount"), SightId = Shader.PropertyToID("_SalSight"), WindId = Shader.PropertyToID("_SalWind"), EyeId = Shader.PropertyToID("_SalEye"), RayId = Shader.PropertyToID("_SalRay"),
            RoofId = Shader.PropertyToID("_SalRoof"), FieldId = Shader.PropertyToID("_SalField"), HouseId = Shader.PropertyToID("_SalHouse"), HalfId = Shader.PropertyToID("_SalHouseHalf"), HousesId = Shader.PropertyToID("_SalHouses"), SheetId = Shader.PropertyToID("_SalSheet");
        static Camera cam; static CommandBuffer pass; static Material look; static RenderTexture roof;
        internal static int Shining { get; private set; }
        /// How many of them are laid on the yard (the great tree's finale asks for fewer on a slow machine).
        internal static int Ceiling = Most;
        /// What it takes to be seen on moonlit snow.
        const float Gain = 1.7f;
        /// Somebody has said this frame that they shine.
        internal static bool Pending => lamps.Count > 0;
        /// The eye closes a little when much burns at once, and opens again slowly.
        static float sight = 1; internal static float Sight => sight;
        /// The wind the fireworks know: the estate's own, without its gusts (every spark's place is reckoned from the start).
        internal static Vector3 Wind = new Vector3(.8f, 0, -.6f) * .85f;

        /// `power`: its light at the source; it is a quarter of that two `reach` away. `soft`: how large a source, 0 a point, 1 a whole sky.
        internal static void Shine(Vector3 at, Color tint, float power, float reach, float soft = 0)
        {
            if (power < .004f) return; power *= Gain; var c = new Color(tint.r * power, tint.g * power, tint.b * power, 1); lamps.Add(new Lamp { At = at, Tint = c, Reach = reach, Soft = soft });
        }
        /// A room: inside of it only so much of the light comes in.
        internal static void House(Vector3 middle, Vector3 half, float through) { if (houseCount >= 4) return; houses[houseCount] = new Vector4(middle.x, middle.y, middle.z, through); halves[houseCount++] = half; }
        /// The heights of everything that stands, seen from above, once: what shadows are made of.
        internal static void Survey(Vector3 middle, float half, int mask)
        {
            var shader = SaluteArt.Shade("SaluteHeight"); if (!shader) return; if (!roof) roof = new RenderTexture(1024, 1024, 24, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear) { name = "Roofs from above", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var go = new GameObject("Survey"); var c = go.AddComponent<Camera>(); c.enabled = false; c.orthographic = true; c.orthographicSize = half; c.aspect = 1; c.nearClipPlane = .1f; c.farClipPlane = 70; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(-50, 0, 0, 0); c.cullingMask = mask; c.renderingPath = RenderingPath.Forward; c.useOcclusionCulling = false; c.allowHDR = false; c.allowMSAA = false; c.depthTextureMode = DepthTextureMode.None;
            c.transform.SetPositionAndRotation(middle + Vector3.up * 40, Quaternion.LookRotation(Vector3.down, Vector3.forward)); c.targetTexture = roof; bool fog = RenderSettings.fog; RenderSettings.fog = false; var active = RenderTexture.active;
            try { c.RenderWithShader(shader, "RenderType"); Shader.SetGlobalTexture(RoofId, roof); Shader.SetGlobalVector(FieldId, new Vector4(middle.x - half, middle.z - half, .5f / half, 1)); }
            finally { c.targetTexture = null; RenderTexture.active = active; RenderSettings.fog = fog; if (Application.isPlaying) Object.Destroy(go); else Object.DestroyImmediate(go); }
        }
        internal static bool Surveyed => roof;
        /// Seconds of this frame.
        internal static float Step = .033f;

        /// Once a frame, after everybody has said where they shine.
        internal static void Settle(Camera eye)
        {
            Shining = lamps.Count; if (lamps.Count > 0)
            {
                var from = eye ? eye.transform.position + eye.transform.forward * 8 : Vector3.zero; for (int i = 0; i < lamps.Count; i++) { var l = lamps[i]; l.Worth = l.Tint.maxColorComponent / (1 + (l.At - from).sqrMagnitude / (l.Reach * l.Reach)); lamps[i] = l; } if (lamps.Count > 1) lamps.Sort((a, b) => b.Worth.CompareTo(a.Worth));
                int n = Mathf.Min(Mathf.Clamp(Ceiling, 1, Most), lamps.Count); for (int i = 0; i < n; i++) { var l = lamps[i]; places[i] = new Vector4(l.At.x, l.At.y, l.At.z, 1 / (l.Reach * l.Reach)); tints[i] = new Vector4(l.Tint.r, l.Tint.g, l.Tint.b, l.Soft); }
                Shader.SetGlobalVectorArray(LightId, places); Shader.SetGlobalVectorArray(TintId, tints); Shader.SetGlobalFloat(CountId, n); Shader.SetGlobalVectorArray(HouseId, houses); Shader.SetGlobalVectorArray(HalfId, halves); Shader.SetGlobalFloat(HousesId, houseCount);
            }
            else Shader.SetGlobalFloat(CountId, 0);
            float all = 0; foreach (var l in lamps) all += l.Worth; float to = 1 / (1 + .24f * Mathf.Max(0, all - 1.4f)); sight = Mathf.Lerp(sight, to, 1 - Mathf.Exp(-(to < sight ? 9 : 1.6f) * Mathf.Max(.001f, Step))); Shader.SetGlobalFloat(SightId, sight);
            Shader.SetGlobalVector(WindId, Wind); bool want = lamps.Count > 0 && eye; lamps.Clear(); if (!ReferenceEquals(cam, null) && (!want || eye != cam)) Unhook(); if (!want || cam) return;
            if (!look) { var s = SaluteArt.Shade("SaluteLight"); if (!s) return; look = new Material(s) { name = "Light of the fireworks", hideFlags = HideFlags.HideAndDontSave }; }
            cam = eye; cam.depthTextureMode |= DepthTextureMode.Depth; pass = new CommandBuffer { name = "Light of the fireworks" }; pass.GetTemporaryRT(SheetId, -1, -1, 0, FilterMode.Point, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear); pass.SetRenderTarget(SheetId); pass.ClearRenderTarget(false, true, Color.clear); pass.DrawProcedural(Matrix4x4.identity, look, 0, MeshTopology.Triangles, 3);
            pass.SetRenderTarget(BuiltinRenderTextureType.CameraTarget); pass.DrawProcedural(Matrix4x4.identity, look, 1, MeshTopology.Triangles, 3); pass.DrawProcedural(Matrix4x4.identity, look, 2, MeshTopology.Triangles, 3); pass.ReleaseTemporaryRT(SheetId); cam.AddCommandBuffer(CameraEvent.BeforeForwardAlpha, pass); Camera.onPreCull += Before;
        }
        static void Before(Camera c)
        {
            if (c != cam) return; var t = c.transform; var p = c.projectionMatrix; Shader.SetGlobalMatrix(EyeId, Matrix4x4.TRS(t.position, t.rotation, Vector3.one)); Shader.SetGlobalVector(RayId, new Vector4(1 / p.m00, 1 / Mathf.Abs(p.m11), 0, 0));
        }
        static void Unhook() { Camera.onPreCull -= Before; if (cam && pass != null) cam.RemoveCommandBuffer(CameraEvent.BeforeForwardAlpha, pass); pass?.Release(); pass = null; cam = null; }
        internal static void Forget() { Unhook(); sight = 1; Shader.SetGlobalFloat(SightId, 1); lamps.Clear(); houseCount = 0; if (look) Object.DestroyImmediate(look); look = null; if (roof) { roof.Release(); Object.DestroyImmediate(roof); } roof = null; Shader.SetGlobalVector(FieldId, Vector4.zero); }
    }
}
