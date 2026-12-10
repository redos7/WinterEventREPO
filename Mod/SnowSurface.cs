using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The estate's lying snow as snow (2.25 drifts-b): the paints the plain, the drifts, the embankment, the roofs and
    // the caps wear ("Ice blue", "Fresh snow", "Snow") are given the Snow shader of Mod/SnowShaders (Authoring/SnowShaders):
    // wind ripples, glints that twinkle as one walks, light soaking in, a rim on crests, darker trodden snow and soft
    // contact shade from the map's snow mask (Mod/Grounds/snowmask.png, Authoring/snow_grounds.py). The paints keep
    // their names, colours and glow, so whatever looks them up by name still finds them; off Windows/D3D11 (or with
    // no bundle) nothing changes.
    internal static class SnowSurface
    {
        static bool attempted, struck; static Shader snow, spindrift; static Texture2D ripples, mask;
        internal static bool Ready => snow;
        internal static Shader Spindrift => spindrift;
        internal static int Painted { get; private set; }
        static readonly System.Collections.Generic.List<(Material paint, Shader was, Texture main)> swapped = new System.Collections.Generic.List<(Material, Shader, Texture)>();
        // What else belongs to the look (the caps, the icicles, the spindrift), for Toggle.
        internal static readonly System.Collections.Generic.List<GameObject> Extras = new System.Collections.Generic.List<GameObject>();
        internal static bool On { get; private set; } = true;
        // The look on or off (the probe measures the frame time both ways at the same place): the paints go back to
        // the shader they had, and the caps, icicles and spindrift are hidden.
        internal static void Toggle(bool on)
        {
            if (!snow || on == On) return; On = on;
            foreach (var (paint, was, _) in swapped) if (paint) paint.shader = on ? snow : was;
            foreach (var go in Extras) if (go) go.SetActive(on);
        }

        static void Load()
        {
            attempted = true;
            // The game is built for Direct3D only (all its own shaders are D3D programs; under Proton/Wine it runs D3D11 on
            // DXVK). D3D12 (-force-d3d12) takes the same programs, so the bundle serves it too (2.25 drifts-c).
            var api = SystemInfo.graphicsDeviceType;
            if (Application.platform != RuntimePlatform.WindowsPlayer || GraphicsSettings.currentRenderPipeline ||
                (api != GraphicsDeviceType.Direct3D11 && api != GraphicsDeviceType.Direct3D12)) return;
            AssetBundle bundle = null;
            try
            {
                using var stream = typeof(SnowSurface).Assembly.GetManifestResourceStream("CabaretShaders.snow");
                if (stream == null) return;
                using var copy = new MemoryStream(); stream.CopyTo(copy);
                bundle = AssetBundle.LoadFromMemory(copy.ToArray());
                if (!bundle) return;
                var s = bundle.LoadAsset<Shader>("Assets/Snow.shader"); if (s && s.isSupported) snow = s;
                var d = bundle.LoadAsset<Shader>("Assets/Spindrift.shader"); if (d && d.isSupported) spindrift = d;
                ripples = bundle.LoadAsset<Texture2D>("Assets/SnowRipples.png");
            }
            catch (Exception error) { Debug.LogWarning("[Starlight Cabaret] Snow shaders: " + error.Message); }
            finally { if (bundle) bundle.Unload(false); }
        }

        // `rect`: the mask's x0, z0, x1, z1 in the grounds' frame; `plain`: the plain's height there; `wind`: where it blows to.
        internal static void Apply(Transform grounds, Material[] paints, Vector4 rect, float plain, Vector2 wind, Vector3[] crests)
        {
            if (!attempted) Load();
            if (!snow) return;
            try
            {
                if (!mask)
                {
                    using var stream = typeof(SnowSurface).Assembly.GetManifestResourceStream("GroundsSnowMask.png");
                    if (stream != null)
                    {
                        using var data = new MemoryStream(); stream.CopyTo(data);
                        mask = new Texture2D(2, 2, TextureFormat.RGBA32, true, true) { name = "Snow mask", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                        if (!mask.LoadImage(data.ToArray(), true)) mask = null;
                    }
                }
                Shader.SetGlobalTexture("_SnowMask", mask ? (Texture)mask : Texture2D.whiteTexture);
                Shader.SetGlobalVector("_SnowMaskRect", new Vector4(rect.x, rect.y, 1f / (rect.z - rect.x), 1f / (rect.w - rect.y)));
                Shader.SetGlobalVector("_SnowWind", new Vector4(wind.x, wind.y, 0, 0));
                Shader.SetGlobalVector("_SnowLevel", new Vector4(plain, 1.6f, 0, 0));
                Follow(grounds);
                Extras.Clear();
                Material capPaint = null, boughPaint = null;
                foreach (var paint in paints) { if (paint && paint.name == "Fresh snow") capPaint = paint; if (paint && paint.name == "Frost tips") boughPaint = paint; }
                Material drift = spindrift ? new Material(spindrift) { name = "Spindrift" } : null;
                ShedFx.Bind(capPaint, drift, boughPaint);
                if (!struck) { struck = true; SnowBurst.Struck += ShedFx.Hit; }
                foreach (Transform child in grounds) if (child.name == "Grounds snow caps" || child.name == "Grounds icicles" || child.name == "Grounds eave snow") { Extras.Add(child.gameObject); child.gameObject.AddComponent<SnowShedding>(); }
                var warm = new GameObject("Warm light on snow"); warm.transform.SetParent(grounds, false); warm.AddComponent<WarmLights>(); Extras.Add(warm);
                if (spindrift && crests != null && crests.Length > 0)
                {
                    var go = new GameObject("Spindrift"); go.transform.SetParent(grounds, false);
                    go.AddComponent<Spindrift>().Bind(crests, wind, drift); Extras.Add(go);
                }
                foreach (var paint in paints)
                {
                    if (!paint || paint.shader == snow) continue;
                    bool ground = paint.name == "Ice blue";
                    var colour = paint.HasProperty("_Color") ? paint.GetColor("_Color") : Color.white;
                    float gloss = paint.HasProperty("_Glossiness") ? paint.GetFloat("_Glossiness") : .05f;
                    var glow = paint.HasProperty("_EmissionColor") && paint.IsKeywordEnabled("_EMISSION") ? paint.GetColor("_EmissionColor") : Color.black;
                    swapped.Add((paint, paint.shader, null));
                    paint.shader = snow;
                    paint.SetColor("_Color", colour); paint.SetFloat("_Glossiness", Mathf.Max(gloss, .18f)); paint.SetColor("_EmissionColor", glow);
                    if (ripples) paint.SetTexture("_Ripples", ripples);
                    bool boughs = paint.name == "Frost tips";     // the snow on the spruces' boughs: glints, no ripples to speak of
                    if (boughs) paint.EnableKeyword("_SNOW_SHED"); // and a snowball leaves a bare patch (ShedFx)
                    paint.SetFloat("_UseMask", mask && !boughs ? 1 : 0);
                    // roofs, ledges and caps: ripples only where they lie flat; the ground: everywhere
                    paint.SetFloat("_Steep", ground ? 1f : .25f);
                    paint.SetFloat("_RippleRelief", ground ? 1f : boughs ? .25f : .55f);
                    paint.SetFloat("_Sparkle", ground ? 1.6f : 1.1f); if (!ground) paint.SetFloat("_Rim", .35f);
                    Painted++;
                }
                Debug.Log("[Starlight Cabaret] Snow surface: " + Painted + " paints, mask " + (mask ? mask.width + "x" + mask.height : "none") + ", ripples " + (ripples ? "yes" : "no") + ", spindrift " + (spindrift ? "yes" : "no"));
            }
            catch (Exception error) { Debug.LogWarning("[Starlight Cabaret] Snow surface: " + error.GetType().Name + " " + error.Message); }
        }
        // The mask and the ripples lie in the grounds' own frame (the venue may be put anywhere in the scene).
        internal static void Follow(Transform grounds)
        {
            if (snow && grounds) Shader.SetGlobalMatrix("_SnowFrame", Matrix4x4.TRS(grounds.position, grounds.rotation, Vector3.one).inverse);
        }
    }

    // Caps and icicles a snowball knocks off (2.25 drifts-b): a hit (SnowBurst.Struck: every burst of snow, the
    // client's own and everyone else's) sinks the cap within reach of it into the rail or seat it lies on, and drops
    // the icicles there; both come back slowly a minute later. Visual only, each client on its own.
    internal sealed class SnowShedding : MonoBehaviour
    {
        Mesh mesh; Vector3[] rest, now; bool icicles, eave; float[] gone; readonly List<Vector3> fell = new List<Vector3>(); bool dirty; static Mesh shard; static Material ice;
        readonly List<(Transform t, Vector3 v, float spin)> falling = new List<(Transform, Vector3, float)>();
        internal static int Knocked { get; private set; }
        void Start()
        {
            var filter = GetComponent<MeshFilter>(); if (!filter || !filter.sharedMesh) { enabled = false; return; }
            mesh = filter.sharedMesh; mesh.MarkDynamic(); rest = mesh.vertices; now = (Vector3[])rest.Clone(); icicles = name == "Grounds icicles"; eave = name == "Grounds eave snow";
            gone = new float[icicles ? rest.Length / 6 : rest.Length];
            SnowBurst.Struck += Hit;
            if (icicles) ice = GetComponent<MeshRenderer>().sharedMaterial;
        }
        void OnDestroy() { SnowBurst.Struck -= Hit; foreach (var f in falling) if (f.t) Destroy(f.t.gameObject); }
        void Hit(Vector3 at, float size, Vector3 velocity)
        {
            if (mesh == null) return;
            var p = transform.InverseTransformPoint(at); float reach = Mathf.Clamp(.28f + size * .5f, .3f, .7f), reach2 = reach * reach; int hit = 0;
            fell.Clear();
            if (eave) { reach *= 1.7f; reach2 = reach * reach; }                                   // a lip comes down a metre at a time
            else if (!icicles) { reach = Mathf.Clamp(.5f + size * 1.5f, .55f, .9f); reach2 = reach * reach; } // a seat's or rail's cap: half a metre either side
            if (icicles)
            {
                for (int i = 0; i < gone.Length; i++)
                {
                    if (gone[i] > 0) continue; var top = rest[i * 6]; var d = top - p; d.y *= .5f;
                    if (d.sqrMagnitude > reach2 * 1.6f) continue;
                    gone[i] = Time.time + 60 + 30 * Mathf.PerlinNoise(i * .37f, 1); hit++;
                    Drop(rest[i * 6 + 5], i, velocity); fell.Add(transform.TransformPoint((rest[i * 6] + rest[i * 6 + 5]) * .5f));
                    for (int k = 0; k < 6; k++) now[i * 6 + k] = rest[i * 6]; // collapsed to a point under the eave
                }
            }
            else
            {
                for (int i = 0; i < rest.Length; i++)
                {
                    var d = rest[i] - p; if (d.sqrMagnitude > reach2) continue;
                    float t = 1 - Mathf.Sqrt(d.sqrMagnitude) / reach; if (t <= 0) continue;
                    if (gone[i] <= 0 && (hit & 1) == 0) fell.Add(transform.TransformPoint(rest[i]));
                    now[i] = rest[i] - Vector3.up * ((eave ? .2f : .12f) * Mathf.Clamp01(t * 2.2f)); gone[i] = Time.time + 55 + 20 * Mathf.PerlinNoise(rest[i].x, rest[i].z); hit++;
                }
            }
            if (hit > 0) { dirty = true; Knocked++; ShedFx.Fall(fell, icicles ? .05f : eave ? .1f : .07f, velocity, icicles, name.Replace("Grounds ", "")); }
        }
        void Drop(Vector3 tip, int i, Vector3 velocity)
        {
            if (falling.Count > 24 || !ice) return;
            if (!shard) { shard = new Mesh { name = "Falling icicle" }; shard.vertices = new[] { new Vector3(-.02f, 0, 0), new Vector3(.02f, 0, 0), new Vector3(0, 0, .02f), new Vector3(0, -.25f, 0) }; shard.triangles = new[] { 0, 2, 1, 0, 1, 3, 1, 2, 3, 2, 0, 3 }; shard.RecalculateNormals(); }
            var go = new GameObject("Falling icicle"); go.transform.SetParent(transform, false); go.transform.localPosition = rest[i * 6];
            float length = rest[i * 6].y - tip.y; go.transform.localScale = new Vector3(1, length / .25f, 1);
            go.AddComponent<MeshFilter>().sharedMesh = shard; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = ice; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            falling.Add((go.transform, transform.InverseTransformDirection(velocity) * .08f, UnityEngine.Random.Range(-200f, 200f)));
        }
        void Update()
        {
            for (int k = falling.Count - 1; k >= 0; k--)
            {
                var (t, v, spin) = falling[k]; if (!t) { falling.RemoveAt(k); continue; }
                v += Vector3.down * 9.8f * Time.deltaTime; t.localPosition += v * Time.deltaTime; t.Rotate(spin * Time.deltaTime, 0, spin * .3f * Time.deltaTime);
                falling[k] = (t, v, spin);
                if (t.localPosition.y < -.3f) { Destroy(t.gameObject); falling.RemoveAt(k); }
            }
            if (mesh == null) return;
            // coming back: a little at a time, once its minute is up
            if (Time.frameCount % 15 == 0)
            {
                float time = Time.time;
                for (int i = 0; i < gone.Length; i++)
                {
                    if (gone[i] <= 0 || time < gone[i]) continue;
                    if (icicles) { for (int k = 0; k < 6; k++) now[i * 6 + k] = Vector3.MoveTowards(now[i * 6 + k], rest[i * 6 + k], .02f); if (now[i * 6 + 5] == rest[i * 6 + 5]) gone[i] = 0; }
                    else { now[i] = Vector3.MoveTowards(now[i], rest[i], .006f); if (now[i] == rest[i]) gone[i] = 0; }
                    dirty = true;
                }
            }
            if (dirty) { mesh.vertices = now; dirty = false; }
        }
    }

    // Spindrift (2.25 drifts-b): fine snow the wind lifts off the crests of the drifts and streams downwind, in gusts,
    // only from crests near the camera (the generator lists the crests: terrain.json "crests"). One particle system,
    // at most a few hundred wisps alive, nothing at all when the camera is indoors (MoonLight.Outdoors).
    internal sealed class Spindrift : MonoBehaviour
    {
        Vector3[] crests; Vector3 wind; ParticleSystem system; float next; readonly System.Collections.Generic.List<int> near = new System.Collections.Generic.List<int>();
        internal static int Emitted { get; private set; }
        internal static float Gust = -1;       // >= 0: the gusts held at that (the probe's spindrift strips)
        internal void Bind(Vector3[] at, Vector2 blow, Material paint)
        {
            crests = at; wind = new Vector3(blow.x, 0, blow.y).normalized;
            system = gameObject.AddComponent<ParticleSystem>(); system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main; main.loop = false; main.playOnAwake = false; main.maxParticles = 560; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 1.6f; main.startSpeed = 0; main.startSize = .3f; main.gravityModifier = .02f; main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var emission = system.emission; emission.enabled = false;
            var shape = system.shape; shape.enabled = false;
            var fade = system.colorOverLifetime; fade.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(.55f, .2f), new GradientAlphaKey(.35f, .6f), new GradientAlphaKey(0, 1) });
            fade.color = g;
            var grow = system.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .6f, 1, 1.8f));
            var noise = system.noise; noise.enabled = true; noise.strength = .35f; noise.frequency = .8f; noise.scrollSpeed = .6f; noise.quality = ParticleSystemNoiseQuality.Low;
            var r = GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = paint; r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 2.8f; r.velocityScale = .12f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.sortingFudge = 2;
            system.Play();
        }
        void Update()
        {
            var cam = Camera.main; if (!cam || crests == null || Time.time < next) return;
            next = Time.time + .12f;
            if (MoonLight.Outdoors < .5f) return;
            // gusts: two slow waves, now and then together
            float t = Time.time, gust = Mathf.Clamp01(Mathf.PerlinNoise(t * .21f, 3.7f) * 1.6f - .45f) * (.6f + .4f * Mathf.PerlinNoise(t * 1.3f, 9.1f));
            if (Gust >= 0) gust = Gust;
            if (gust < .05f) return;
            var eye = transform.InverseTransformPoint(cam.transform.position); var ahead = transform.InverseTransformDirection(cam.transform.forward);
            near.Clear();
            for (int i = 0; i < crests.Length; i++)
            {
                var d = crests[i] - eye; float m = d.x * d.x + d.z * d.z;
                if (m < 22f * 22f && (m < 9f || Vector3.Dot(d, ahead) > 0)) near.Add(i);
            }
            if (near.Count == 0) return;
            var world = transform.TransformDirection(wind);
            int count = Mathf.Min(9, Mathf.CeilToInt(near.Count * .06f * gust) + 1);
            for (int k = 0; k < count; k++)
            {
                var at = crests[near[UnityEngine.Random.Range(0, near.Count)]];
                var p = transform.TransformPoint(at + new Vector3(UnityEngine.Random.Range(-.35f, .35f), .03f, UnityEngine.Random.Range(-.35f, .35f)));
                float speed = UnityEngine.Random.Range(1.2f, 3.2f) * (.6f + gust);
                var e = new ParticleSystem.EmitParams { position = p, velocity = world * speed + Vector3.up * UnityEngine.Random.Range(.05f, .35f), startSize = UnityEngine.Random.Range(.22f, .5f), startLifetime = UnityEngine.Random.Range(1.1f, 2.2f), startColor = new Color(1, 1, 1, UnityEngine.Random.Range(.5f, .9f)) };
                system.Emit(e, UnityEngine.Random.Range(2, 5)); Emitted++;
            }
        }
    }
}
