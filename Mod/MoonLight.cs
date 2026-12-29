using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // Moonlight that can be seen. The map came with a directional "fill" so weak that nothing cast a shadow
    // and four blue spots aimed where the moon used to hang. Here the moon is the key light of the night:
    // cold, from where the moon stands (north, 27 degrees up), with shadows — the ribs of the glass vault on
    // the hall's floor, firs and lamp posts drawn long across the snow — and a few pale shafts of it in the
    // air under the vault. The game's shadow reach (twenty metres, hard) is widened while the venue is on
    // and put back afterwards. In the quest wing, which has no sky, the moon is off. How strong and what colour
    // it is lives in NightLevels; so does the game's ambient for the players, which differs under a roof and
    // out of doors (Outdoors, eased so that walking through a door does not switch it).
    [DefaultExecutionOrder(15760)]
    internal sealed class MoonLight : MonoBehaviour
    {
        // The shadows reach across the fields one looks over from the yard (they ended at 55 m, mid-field).
        const float Power = NightLevels.MoonKey, Reach = 70f;
        static MoonLight instance;
        internal static float Shown => instance && instance.key && instance.key.enabled ? instance.key.intensity : 0;
        /// 1 when the camera is under the open sky, 0 under a roof (the hall, the station) or in the quest wing.
        internal static float Outdoors => instance ? instance.outdoors : 0;
        float outdoors;
        internal static int Shafts => instance ? instance.beams.Length : 0;
        Light key; readonly List<Light> spots = new List<Light>();
        bool widened; ShadowQuality hadShadows; float hadDistance; int hadCascades; ShadowResolution hadResolution; float nextCheck;
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        struct Beam { internal Vector3 From, To; internal float Wide, Seed; }
        Beam[] beams = Array.Empty<Beam>(); Mesh mesh; Vector3[] at; Color32[] tint; MeshRenderer beamRenderer;

        /// The stage screen's camera is about to draw (or has drawn) a place with no sky: the wing.
        internal static void Indoors(bool on) { if (instance && instance.key) instance.key.enabled = !on && instance.wanted; }
        bool wanted = true;

        void Awake()
        {
            instance = this;
            try { Build(); }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Moonlight unavailable: " + e.GetType().Name + " " + e.Message); }
        }
        void OnDestroy() { if (instance == this) instance = null; Narrow(); foreach (var o in owned) if (o) Destroy(o); owned.Clear(); }
        void OnDisable() { Narrow(); }

        void Build()
        {
            var fill = transform.Find("Moonlit room fill"); key = fill ? fill.GetComponent<Light>() : null; if (!key) return;
            key.color = NightLevels.MoonColour; key.intensity = Power; key.shadows = LightShadows.Soft; key.shadowStrength = NightLevels.MoonShadow;
            // At .06 every shadow began a hand's breadth away from the boots and paws that cast it.
            key.shadowBias = .02f; key.shadowNormalBias = .4f; key.shadowNearPlane = .3f;
            key.transform.localRotation = Quaternion.LookRotation(-VenueSky.MoonDirection);
            // The old pools of "moonlight" pointed elsewhere: two moons would cast two sets of shadows.
            foreach (var light in GetComponentsInChildren<Light>(true)) if (light.name.StartsWith("Moon shaft ", StringComparison.Ordinal)) { light.intensity = 0; light.shadows = LightShadows.None; spots.Add(light); }
            Beams();
            Debug.Log("[Starlight Cabaret] Moonlight: key " + key.intensity.ToString("F2") + " with shadows to " + Reach + " m, " + spots.Count + " old spots put out, " + beams.Length + " shafts under the vault");
        }

        // Pale shafts in the hall: from the panes of the vault down along the light to the floor. Drawn as soft
        // strips that turn to face whoever looks.
        void Beams()
        {
            var shader = Shader.Find("Sprites/Default"); if (!shader || !shader.isSupported) return;
            var along = -VenueSky.MoonDirection.normalized; var list = new List<Beam>(); var random = new System.Random(27);
            for (int i = 0; i < 6; i++)
            {
                // Where a shaft comes through the glass: high on the vault, south of the stage wall's shadow.
                float x = -5.4f + i * 2.15f + (float)random.NextDouble() * .5f, z = 1.2f + (float)random.NextDouble() * 3.4f, y = 6.2f - Mathf.Abs(x) * .28f;
                var from = new Vector3(x, y, z); float run = (y - .05f) / -along.y; var to = from + along * run;
                if (to.z < -7.2f) to = from + along * ((from.z + 7.2f) / -along.z);
                list.Add(new Beam { From = from, To = to, Wide = .55f + (float)random.NextDouble() * .5f, Seed = (float)random.NextDouble() * 20 });
            }
            beams = list.ToArray();
            var strip = new Texture2D(32, 64, TextureFormat.RGBA32, true) { name = "Moon shaft", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; owned.Add(strip);
            var px = new Color32[32 * 64];
            for (int yy = 0; yy < 64; yy++) for (int xx = 0; xx < 32; xx++)
            {
                float across = Mathf.Abs(xx - 15.5f) / 15.5f, run = yy / 63f;
                // Soft at the sides; strongest under the glass, thinning to the floor.
                float a = Mathf.Pow(Mathf.Clamp01(1 - across), 1.6f) * Mathf.SmoothStep(0, 1, Mathf.Min(run * 9, 1)) * Mathf.Lerp(.55f, 1f, run) * Mathf.SmoothStep(0, 1, Mathf.Min((1 - run) * 14, 1));
                px[yy * 32 + xx] = new Color(1, 1, 1, Mathf.Clamp01(a));
            }
            strip.SetPixels32(px); strip.Apply(true, true);
            var paint = new Material(shader) { name = "Moon shaft", mainTexture = strip, renderQueue = 3050 }; owned.Add(paint);
            int n = beams.Length; at = new Vector3[n * 4]; tint = new Color32[n * 4]; var uv = new Vector2[n * 4]; var tris = new int[n * 6];
            for (int i = 0; i < n; i++)
            {
                uv[i * 4] = new Vector2(0, 1); uv[i * 4 + 1] = new Vector2(1, 1); uv[i * 4 + 2] = new Vector2(1, 0); uv[i * 4 + 3] = new Vector2(0, 0);
                tris[i * 6] = i * 4; tris[i * 6 + 1] = i * 4 + 1; tris[i * 6 + 2] = i * 4 + 2; tris[i * 6 + 3] = i * 4; tris[i * 6 + 4] = i * 4 + 2; tris[i * 6 + 5] = i * 4 + 3;
            }
            mesh = new Mesh { name = "Moon shafts" }; owned.Add(mesh); mesh.MarkDynamic();
            mesh.vertices = at; mesh.uv = uv; mesh.colors32 = tint; mesh.triangles = tris; mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000);
            var go = new GameObject("Moon shafts"); go.transform.SetParent(transform, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            beamRenderer = go.AddComponent<MeshRenderer>(); beamRenderer.sharedMaterial = paint; beamRenderer.shadowCastingMode = ShadowCastingMode.Off; beamRenderer.receiveShadows = false;
            beamRenderer.lightProbeUsage = LightProbeUsage.Off; beamRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        void Widen()
        {
            if (!widened) { hadShadows = QualitySettings.shadows; hadDistance = QualitySettings.shadowDistance; hadCascades = QualitySettings.shadowCascades; hadResolution = QualitySettings.shadowResolution; widened = true; }
            // Whoever has switched shadows off altogether keeps them off: that is a choice about their machine.
            if (hadShadows == ShadowQuality.Disable) return;
            if (QualitySettings.shadows != ShadowQuality.All) QualitySettings.shadows = ShadowQuality.All;
            if (QualitySettings.shadowDistance < Reach) QualitySettings.shadowDistance = Reach;
            if (QualitySettings.shadowCascades < 2) QualitySettings.shadowCascades = 2;
            if (QualitySettings.shadowResolution < ShadowResolution.High) QualitySettings.shadowResolution = ShadowResolution.High;
        }
        /// Out of doors in the next picture: the shadows widen now and not at the next look, a second later.
        internal static void Now() { if (instance) instance.nextCheck = 0; }
        /// A picture of out of doors for somebody who is still under the ground (PrisonYard.cs): under the moon, with the
        /// shadows as wide as they will be there.
        internal static void Ahead(System.Action picture)
        {
            if (!instance || !instance.key) { picture(); return; }
            bool lit = instance.key.enabled, wide = instance.widened;
            try { instance.key.enabled = true; instance.Widen(); picture(); }
            finally { instance.key.enabled = lit; if (!wide) instance.Narrow(); }
        }
        void Narrow()
        {
            if (!widened) return; widened = false;
            QualitySettings.shadows = hadShadows; QualitySettings.shadowDistance = hadDistance; QualitySettings.shadowCascades = hadCascades; QualitySettings.shadowResolution = hadResolution;
        }

        void LateUpdate()
        {
            if (!key) return;
            var cam = Camera.main;
            wanted = Grounds.HasSky(cam);
            if (key.enabled != wanted) key.enabled = wanted;
            // Out of doors is where no roof (Snowfall's plan of them, the glass vault included) is over the camera;
            // until that plan is drawn, or without it, everywhere counts as under a roof (the light on faces of 2.17).
            bool open = wanted && Snowfall.Ready;
            if (open) { var here = transform.InverseTransformPoint(cam.transform.position); open = Snowfall.TopAt(here.x, here.z) < here.y; }
            outdoors = Mathf.MoveTowards(outdoors, open ? 1 : 0, Time.unscaledDeltaTime * 1.5f);
            foreach (var spot in spots) if (spot && spot.intensity != 0) spot.intensity = 0;
            if (Time.unscaledTime >= nextCheck) { nextCheck = Time.unscaledTime + 1; if (wanted) Widen(); else Narrow(); }
            if (mesh == null || !beamRenderer) return;
            beamRenderer.enabled = wanted;
            if (!wanted) return;
            float t = EstateCue.LightSeconds; var eye = transform.InverseTransformPoint(cam.transform.position);
            for (int i = 0; i < beams.Length; i++)
            {
                var beam = beams[i]; Vector3 from = beam.From, to = beam.To, axis = (to - from).normalized;
                var side = Vector3.Cross(axis, eye - (from + to) * .5f).normalized * beam.Wide; int v = i * 4;
                at[v] = from - side; at[v + 1] = from + side; at[v + 2] = to + side * 1.7f; at[v + 3] = to - side * 1.7f;
                // Dust drifting through: each shaft swells and thins on its own.
                float a = .060f * NightLevels.Moonlight * (.72f + .28f * Mathf.Sin(t * .23f + beam.Seed) * Mathf.Sin(t * .11f + beam.Seed * 1.7f));
                Color32 c = new Color(.62f, .76f, 1f, a); tint[v] = tint[v + 1] = tint[v + 2] = tint[v + 3] = c;
            }
            mesh.vertices = at; mesh.colors32 = tint;
        }
    }
}
