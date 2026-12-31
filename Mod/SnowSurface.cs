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
    // their names, colours and glow. Without the bundle the ground keeps its paints and only powder uses a fallback.
    internal static class SnowSurface
    {
        static bool attempted, struck; static Shader snow, spindrift; static Texture2D ripples, mask;
        static Material drift; // also used by ShedFx's persistent powder system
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
            if (on == On) return; On = on;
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
        internal static void Apply(Transform grounds, Material[] paints, Vector4 rect, float plain, Vector2 wind, Vector3[] crests, List<UnityEngine.Object> owned)
        {
            if (!attempted) Load();
            Extras.Clear();
            if (!drift && spindrift) drift = new Material(spindrift) { name = "Spindrift" };
            if (crests != null && crests.Length > 0)
            {
                // Ground shading needs the bundle. Blowing powder can also use a soft sprite.
                var paint = drift;
                if (!paint && Shader.Find("Sprites/Default") is Shader sprite && sprite.isSupported)
                    paint = QuestKit.Particles(new Color(.80f, .88f, 1f, .32f), owned);
                if (paint)
                {
                    var go = new GameObject("Spindrift"); go.transform.SetParent(grounds, false);
                    go.AddComponent<Spindrift>().Bind(crests, paint); Extras.Add(go);
                }
            }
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
                        if (!HallPictures.Load(mask, data.ToArray(), true)) mask = null;
                    }
                }
                Shader.SetGlobalTexture("_SnowMask", mask ? (Texture)mask : Texture2D.whiteTexture);
                Shader.SetGlobalVector("_SnowMaskRect", new Vector4(rect.x, rect.y, 1f / (rect.z - rect.x), 1f / (rect.w - rect.y)));
                Shader.SetGlobalVector("_SnowWind", new Vector4(wind.x, wind.y, 0, 0));
                Shader.SetGlobalVector("_SnowLevel", new Vector4(plain, 1.6f, 0, 0));
                Follow(grounds);
                Material capPaint = null, boughPaint = null;
                foreach (var paint in paints) { if (paint && paint.name == "Fresh snow") capPaint = paint; if (paint && paint.name == "Frost tips") boughPaint = paint; }
                ShedFx.Bind(capPaint, drift, boughPaint);
                if (!struck) { struck = true; SnowBurst.Struck += ShedFx.Hit; }
                foreach (Transform child in grounds) if (child.name == "Grounds snow caps" || child.name == "Grounds icicles" || child.name == "Grounds eave snow" || child.name == "Grounds tunnel icicles" || child.name == "Grounds tunnel eave snow") { Extras.Add(child.gameObject); child.gameObject.AddComponent<SnowShedding>(); }
                var warm = new GameObject("Warm light on snow"); warm.transform.SetParent(grounds, false); warm.AddComponent<WarmLights>(); Extras.Add(warm);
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
            mesh = filter.sharedMesh; mesh.MarkDynamic(); rest = mesh.vertices; now = (Vector3[])rest.Clone(); icicles = name.EndsWith("icicles", StringComparison.Ordinal); eave = name.EndsWith("eave snow", StringComparison.Ordinal);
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
    // at most a few hundred wisps alive. Sample the roof plan at the eye and along each wisp's path.
    internal sealed class Spindrift : MonoBehaviour
    {
        Vector3[] crests; ParticleSystem system;
        float next, carry;
        readonly List<Vector3> near = new List<Vector3>();
        readonly System.Random random = new System.Random(1226);
        float Range(float lo, float hi) => lo + (hi - lo) * (float)random.NextDouble();
        internal static int Emitted { get; private set; }
        internal static float Gust = -1;       // >= 0: the gusts held at that (the probe's spindrift strips)
        internal void Bind(Vector3[] at, Material paint)
        {
            crests = at;
            system = gameObject.AddComponent<ParticleSystem>(); system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main; main.loop = true; main.playOnAwake = true; main.maxParticles = 560; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 1.6f; main.startSpeed = 0; main.startSize = .3f; main.gravityModifier = .032f; main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = system.emission; emission.enabled = false;
            var shape = system.shape; shape.enabled = false;
            var fade = system.colorOverLifetime; fade.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(.55f, .2f), new GradientAlphaKey(.35f, .6f), new GradientAlphaKey(0, 1) });
            fade.color = g;
            var grow = system.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .6f, 1, 1.8f));
            var noise = system.noise; noise.enabled = true; noise.strength = .16f; noise.frequency = .8f; noise.scrollSpeed = .6f; noise.quality = ParticleSystemNoiseQuality.Low;
            var r = GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = paint; r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 3.2f; r.velocityScale = .16f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.sortingFudge = 2;
            if (gameObject.activeInHierarchy) system.Play();
        }
        void Clear()
        {
            if (next == 0) return;
            carry = next = 0;
            near.Clear();
            if (system) system.Clear(false);
        }
        void OnDisable() => Clear();

        void Update()
        {
            var cam = Camera.main;
            if (!system || !Snowfall.Ready || !Grounds.HasSky(cam)) { Clear(); return; }
            var eye = transform.InverseTransformPoint(cam.transform.position);
            if (Snowfall.TopAt(eye.x, eye.z) >= eye.y) { Clear(); return; }
            var wind = Grounds.Wind;
            if (wind.Gust < .05f) { carry = 0; return; }
            if (Time.time >= next)
            {
                next = Time.time + .12f;
                var ahead = transform.InverseTransformDirection(cam.transform.forward);
                near.Clear();
                foreach (var crest in crests)
                {
                    var d = crest - eye;
                    if (d.sqrMagnitude < 22f * 22f && (d.sqrMagnitude < 9f || Vector3.Dot(d, ahead) > 0))
                        near.Add(crest);
                }
            }
            if (near.Count == 0) return;
            // Fractional groups per second. No minimum burst in a lull or catch-up after a hitch.
            carry += Mathf.Min(Time.deltaTime, .12f) * Mathf.Min(60, near.Count * .9f) * wind.Gust;
            while (carry >= 1)
            {
                carry--;
                // Favour the foreground without spending more particles on crowded banks.
                var a = near[random.Next(near.Count)];
                var b = near[random.Next(near.Count)];
                Lift((a - eye).sqrMagnitude < (b - eye).sqrMagnitude ? a : b, wind);
            }
        }

        void Lift(Vector3 crest, EstateWind wind)
        {
            var along = wind.Direction;
            var across = Vector3.Cross(Vector3.up, along);
            float speed = Range(1.8f, 3f) * (.55f + wind.Gust);
            // A leading curl lifts clear of the ridge, trailing smaller grains in its wake.
            for (int i = 0; i < 3; i++)
            {
                var start = crest + across * Range(-.32f, .32f) + along * Range(-.16f, .16f);
                start.y += Range(.05f, .14f);
                float run = speed * (1 - .12f * i);
                float life = Range(1.15f, 2.05f);
                // Stop short of a wall or canopy, allowing for the relief of the snow itself.
                for (float d = 0; d < run * life; d += .35f)
                {
                    var p = start + along * d;
                    if (Snowfall.TopAt(p.x, p.z) <= start.y + .38f) continue;
                    life = (d - .35f) / run;
                    break;
                }
                if (life < .45f) continue;
                var e = new ParticleSystem.EmitParams {
                    position = transform.TransformPoint(start),
                    velocity = transform.TransformDirection(along * run + Vector3.up * Range(.23f, .49f)),
                    startSize = Range(.37f, .60f) * (1 - .22f * i), startLifetime = life,
                    startColor = new Color(.9f, .94f, 1, Range(.7f, 1f) * (.5f + .5f * wind.Gust))
                };
                system.Emit(e, 1);
                Emitted++;
            }
        }
    }
}
