using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // One look for every open flame of the estate (2.25). A fire is drawn as
    //   tongues  — camera-turned cards of the StarlightCabaret/Flame shader in ONE mesh (noise-torn, white-hot core,
    //              orange body, ragged red edges; they rise with the fire's strength and lean with the wind),
    //   embers   — a disc laid on the coals that glows in its cracks and breathes,
    //   sparks   — rising embers (the sparkler's Spark shader) that drift with the wind and burst when it is fed,
    //   smoke    — soft billows that catch the fire's light at their foot and thin as they rise,
    //   a ring   — snow melted round an outdoor fire (wet slush, bare earth near it), laid on the ground under it,
    //   light    — no new real-time light: an existing pool light of the fire (if given) is driven by its strength,
    //   sound    — a loop (crackle/roar/hum) with distance roll-off and one-shots for hiss, feed, snuff...
    // Candles are a row of teardrop cards in one mesh (FireFx.Candles), each lit or out by vertex alpha.
    // Without the shader (not the Windows/D3D11 player) Supported is false and callers keep what they drew before.
    // API: content225/fire/API.md.
    internal enum FireLook { Campfire, Hearth, Brazier, Stove, Torch }
    internal enum FireBurst { Feed, Hiss, Steam, Light, Snuff, Catch, Fizzle, Out, Eat }

    internal static class FireKit
    {
        static bool tried;
        static Shader shader;
        static Material tongues, embers, smoke, ring, candle, sparks, soot, glow;
        static readonly List<Object> owned = new List<Object>();
        internal static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();
        internal static bool Supported { get { Load(); return shader; } }
        static Material Make(string name, float mode, bool blend)
        {
            var m = new Material(shader) { name = name, renderQueue = blend ? 3005 : 3006 };
            m.SetFloat("_Mode", mode);
            m.SetFloat("_SrcBlend", blend ? (float)BlendMode.SrcAlpha : (float)BlendMode.One);
            m.SetFloat("_DstBlend", blend ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.One);
            owned.Add(m); return m;
        }
        static void Load()
        {
            if (tried) return; tried = true;
            shader = FestiveShaders.Find("StarlightCabaret/Flame", null);
            if (!shader) return;
            tongues = Make("Fire • tongues", 0, false);
            // At exactly .5 Flame.shader selects the candle fragment (>= .5)
            // but skips its client-time vertex sway (> .5). Candles.Sway
            // supplies the bend and gutter on room time instead.
            candle = Make("Fire • candle", .5f, false);
            embers = Make("Fire • embers", 2, false); smoke = Make("Fire • smoke", 3, true); ring = Make("Fire • melt ring", 4, true);
            ring.renderQueue = 2460; // over the ground, under everything that stands on it
            soot = Make("Fire • soot", 5, true); soot.renderQueue = 2470;
            glow = Make("Fire • closed glow", 6, false);
            var spark = FestiveShaders.Find("StarlightCabaret/Spark", null);
            if (spark) { sparks = new Material(spark) { name = "Fire • sparks" }; sparks.SetFloat("_Form", 0); owned.Add(sparks); }
            foreach (var name in typeof(FireKit).Assembly.GetManifestResourceNames())
            {
                if (!name.StartsWith("CabaretAudio.fire_")) continue;
                using var stream = typeof(FireKit).Assembly.GetManifestResourceStream(name);
                using var reader = new System.IO.BinaryReader(stream);
                var key = name.Substring("CabaretAudio.".Length).Replace(".wav", "");
                try { var clip = EventFoley.ReadPcm(reader, key); owned.Add(clip); Clips[key] = clip; }
                catch (System.Exception e) { Debug.LogWarning("[Starlight Cabaret] Fire sound " + key + ": " + e.Message); }
            }
        }
        internal static Material Tongues => tongues; internal static Material Embers => embers; internal static Material Smoke => smoke;
        internal static Material Ring => ring; internal static Material Candle => candle; internal static Material Sparks => sparks; internal static Material Soot => soot;
        internal static Material Glow => glow;
        static Material charcoal;
        internal static Material Charcoal
        {
            get {
                if (charcoal) return charcoal;
                charcoal = new Material(WardrobeModels.LitShader()) { name = "Banked coal" };
                charcoal.color = new Color(.118f,.088f,.088f);
                if (charcoal.HasProperty("_Glossiness")) charcoal.SetFloat("_Glossiness",.28f);
                owned.Add(charcoal);
                return charcoal;
            }
        }
        internal static AudioClip Clip(string key) => Clips.TryGetValue(key, out var c) ? c : null;
        internal static void Configure(AudioSource s, float near, float far)
        {
            s.playOnAwake = false; s.spatialBlend = 1; s.minDistance = near; s.maxDistance = far; s.rolloffMode = AudioRolloffMode.Linear;
            s.dopplerLevel = 0; s.priority = 170;
            if (AudioManager.instance) s.outputAudioMixerGroup = AudioManager.instance.SoundMasterGroup;
        }
        /// A mesh of camera-turned cards: each four corners at its centre, uv the corner, uv2 (seed, width, height, phase).
        internal static Mesh Cards(IList<(Vector3 at, float width, float height, float seed)> cards, float reach, out Vector4[] card)
        {
            var v = new Vector3[cards.Count * 4]; var uv = new Vector2[v.Length]; card = new Vector4[v.Length]; var c = new Color32[v.Length];
            var tri = new int[cards.Count * 6];
            for (int i = 0; i < cards.Count; i++)
            {
                for (int k = 0; k < 4; k++)
                {
                    v[i * 4 + k] = cards[i].at; uv[i * 4 + k] = new Vector2(k & 1, k >> 1);
                    card[i * 4 + k] = new Vector4(cards[i].seed, cards[i].width, cards[i].height, cards[i].seed * 3.7f);
                    c[i * 4 + k] = new Color32(255, 255, 255, 255);
                }
                tri[i * 6] = i * 4; tri[i * 6 + 1] = i * 4 + 2; tri[i * 6 + 2] = i * 4 + 1;
                tri[i * 6 + 3] = i * 4 + 1; tri[i * 6 + 4] = i * 4 + 2; tri[i * 6 + 5] = i * 4 + 3;
            }
            var mesh = new Mesh { name = "Fire cards", vertices = v, uv = uv, colors32 = c, triangles = tri };
            mesh.SetUVs(1, card);
            // The cards are expanded on the GPU: give the culling a box that holds them at full height and lean.
            var b = mesh.bounds; b.Expand(new Vector3(reach * 2.5f, reach * 4f, reach * 2.5f)); mesh.bounds = b;
            return mesh;
        }
        internal static void Own(Object o) => owned.Add(o);
    }

    internal sealed class FireFx : MonoBehaviour
    {
        /// The strength the server says (0 out .. 1 as laid .. 1.6 fed); what is drawn eases to it.
        internal float Level = 1;
        /// World wind (m/s): outdoor tongues, sparks and smoke follow it.
        internal Vector3 Wind;
        /// An existing light of this fire to drive (none is created).
        internal Light Pool;
        internal FireLook Look;
        float shown = 1, poolBase, radius, flameHeight, seed, wet, nextTint;
        Color poolTint;
        readonly List<(Renderer renderer, int slot, MaterialPropertyBlock block, Color emission)> fuel =
            new List<(Renderer, int, MaterialPropertyBlock, Color)>();
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        internal void BindFuel(Renderer shell)
        {
            if (!shell) return;
            var paints = shell.sharedMaterials;
            for (int i = 0; i < paints.Length; i++) {
                var paint = paints[i];
                if (!paint || (paint.name != "Charred firewood" && paint.name != "Ember skin") || !paint.HasProperty(EmissionId)) continue;
                var lighting = new MaterialPropertyBlock();
                shell.GetPropertyBlock(lighting);
                fuel.Add((shell, i, lighting, paint.GetColor(EmissionId)));
            }
        }

        internal float Heat => shown;
        FireRibbons ribbons;
        MeshRenderer tongueRenderer, emberRenderer, ringRenderer;
        ParticleSystem sparkPs, smokePs;
        AudioSource loop;
        readonly AudioSource[] voices = new AudioSource[3];
        int voice;
        MaterialPropertyBlock block;
        static readonly int LevelId = Shader.PropertyToID("_Level"), LeanId = Shader.PropertyToID("_Lean"), GlowId = Shader.PropertyToID("_Glow");
        internal static readonly Color Firelight = new Color(1f, .5f, .2f);

        internal static bool Supported => FireKit.Supported;

        /// A wood fire (campfire, hearth, brazier), a stove's open door or a torch, its flame's foot at `foot` (world).
        /// `ring`: melt the snow round it (outdoors). `pool`: its existing light, driven by its strength.
        internal static FireFx Create(Transform parent, Vector3 foot, FireLook look, float radius, int seed, bool ring = false, Light pool = null)
        {
            if (!Supported) return null;
            var go = new GameObject("Fire • " + look); go.transform.SetParent(parent, true); go.transform.position = foot;
            var fx = go.AddComponent<FireFx>(); fx.Build(look, radius, seed, ring, pool); return fx;
        }

        void Build(FireLook look, float r, int s, bool ring, Light pool)
        {
            Look = look; radius = r; seed = s * 1.37f; block = new MaterialPropertyBlock();
            flameHeight = look switch
            {
                FireLook.Hearth => Mathf.Min(.92f, 2.55f*r),
                FireLook.Brazier => .79f, FireLook.Campfire => .94f,
                FireLook.Stove => r*2.16f, _ => r*4.45f
            };
            var t = new GameObject("Tongues"); t.transform.SetParent(transform, false);
            ribbons = new FireRibbons(t, look, r, flameHeight, s);
            tongueRenderer = t.AddComponent<MeshRenderer>(); Plain(tongueRenderer, FireKit.Tongues);
            if (look != FireLook.Torch)
            {
                var e = new GameObject("Embers"); e.transform.SetParent(transform, false); e.transform.localPosition = Vector3.up * .01f;
                if (look == FireLook.Hearth) {
                    e.transform.localScale = new Vector3(1.36f, 1, .82f);
                    e.transform.localPosition = Vector3.up * .032f;
                }
                var coals = Disc(r * (look == FireLook.Stove ? .8f : 1.05f), 10, seed, null, out var card);
                FireMesh.Attach(e, coals, card);
                emberRenderer = e.AddComponent<MeshRenderer>(); Plain(emberRenderer, FireKit.Embers);
            }
            if (ring) { MeltRing(r); SnowPrints.Melt(transform.position, r * 3.4f * .85f); } // (2.25 int, steps-c API: no prints in the melt)
            if (look == FireLook.Hearth) SootWall(r);
            sparkPs = Sparks(look == FireLook.Stove ? 12 : look == FireLook.Torch ? 16 : 48);
            // (Room for a damped fire's thick smoke and steam: 2.25 pass 2.)
            if (look != FireLook.Stove) smokePs = SmokeLayer(look == FireLook.Torch ? 10 : 60);
            Pool = pool; if (pool) { poolBase = pool.intensity; poolTint = pool.color; }
            var key = look switch { FireLook.Hearth => "fire_hearth_loop", FireLook.Stove => "fire_stove_loop", FireLook.Brazier => "fire_hearth_loop", FireLook.Torch => null, _ => "fire_camp_loop" };
            var clip = key == null ? null : FireKit.Clip(key);
            if (clip)
            {
                loop = gameObject.AddComponent<AudioSource>(); FireKit.Configure(loop, 1.5f, look == FireLook.Hearth ? 13 : 16);
                loop.clip = clip; loop.loop = true; loop.volume = .32f; loop.time = (s * .37f % 1f) * clip.length; loop.Play();
            }
        }

        static void Plain(Renderer r, Material m)
        {
            r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// A flat disc (local), its rim optionally laid on whatever is under it (`lay`: world ray-down height or NaN).
        Mesh Disc(float r, int rings, float s, System.Func<Vector3, float> lay, out Vector4[] card)
        {
            int sectors = 24;
            var v = new List<Vector3> { Vector3.zero }; var uv = new List<Vector2> { new Vector2(.5f, .5f) };
            var tri = new List<int>();
            for (int k = 1; k <= rings; k++)
                for (int j = 0; j < sectors; j++)
                {
                    float a = j * Mathf.PI * 2 / sectors, d = r * k / rings;
                    var p = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                    if (lay == null) p.y = .106f*r*(1-d/r)*(.6f+.4f*Mathf.Cos(j*13+k*3));
                    if (lay != null) { float y = lay(transform.TransformPoint(p)); p.y = float.IsNaN(y) ? 0 : transform.InverseTransformPoint(new Vector3(0, y, 0)).y + .015f; }
                    v.Add(p); uv.Add(new Vector2(.5f + .5f * p.x / r, .5f + .5f * p.z / r));
                }
            if (lay != null) { float y = lay(transform.position); v[0] = new Vector3(0, float.IsNaN(y) ? 0 : transform.InverseTransformPoint(new Vector3(0, y, 0)).y + .015f, 0); }
            for (int j = 0; j < sectors; j++) { tri.Add(0); tri.Add(1 + (j + 1) % sectors); tri.Add(1 + j); }
            for (int k = 1; k < rings; k++)
                for (int j = 0; j < sectors; j++)
                {
                    int a = 1 + (k - 1) * sectors + j, b = 1 + (k - 1) * sectors + (j + 1) % sectors, c = a + sectors, d = b + sectors;
                    tri.Add(a); tri.Add(b); tri.Add(c); tri.Add(b); tri.Add(d); tri.Add(c);
                }
            var mesh = new Mesh { name = "Fire disc" }; mesh.SetVertices(v); mesh.SetUVs(0, uv);
            card = new Vector4[v.Count]; for (int i = 0; i < card.Length; i++) card[i] = new Vector4(s, 0, 0, 0);
            mesh.SetUVs(1, card); var c32 = new Color32[v.Count]; for (int i = 0; i < c32.Length; i++) c32[i] = new Color32(255, 255, 255, 255);
            mesh.colors32 = c32; mesh.SetTriangles(tri, 0); mesh.RecalculateBounds(); return mesh;
        }

        void MeltRing(float r)
        {
            // Laid on the ground under it: rays down onto anything solid (the drifts, the terrain), not onto people or props.
            int mask = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Player", "PhysGrabObject", "Ignore Raycast", "UI");
            float below = transform.position.y - .25f;
            // (Nothing under it: lie a quarter metre under the flame's foot, about the ground round a campfire.)
            // The lowest surface under each point: the ground, not the ring of stones, the logs or a bench over it (laid on
            // those, or dropped to a guess where nothing was below the foot, the disc stood up into grey panes round the campfire).
            float Ground(Vector3 at)
            {
                float y = float.NaN;
                foreach (var hit in Physics.RaycastAll(at + Vector3.up * 1.2f, Vector3.down, 3f, mask, QueryTriggerInteraction.Ignore))
                    if (float.IsNaN(y) || hit.point.y < y) y = hit.point.y;
                return float.IsNaN(y) ? below : y;
            }
            var g = new GameObject("Melt ring"); g.transform.SetParent(transform, false);
            g.transform.localPosition = Vector3.zero;
            FireMesh.Attach(g, Disc(r * 3.4f, 7, seed, Ground, out _));
            ringRenderer = g.AddComponent<MeshRenderer>(); Plain(ringRenderer, FireKit.Ring);
        }

        // The back of the fireplace (the nearest wall a ray from the flames meets) blackened above the fire.
        void SootWall(float r)
        {
            var from = transform.position + Vector3.up * .3f; RaycastHit best = default; float near = 1.1f;
            for (int i = 0; i < 12; i++)
                if (Physics.Raycast(from, Quaternion.Euler(0, i * 30, 0) * Vector3.forward, out var hit, near, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.normal.y) < .3f)
                { near = hit.distance; best = hit; }
            if (!best.collider) return;
            var g = new GameObject("Soot"); g.transform.SetParent(transform, true);
            g.transform.position = new Vector3(best.point.x, transform.position.y, best.point.z) + best.normal * .012f;
            g.transform.rotation = Quaternion.LookRotation(-best.normal, Vector3.up);
            float w = r * 2.6f, h = 1.3f;
            var mesh = new Mesh { name = "Soot", vertices = new[] { new Vector3(-w / 2, -.05f, 0), new Vector3(w / 2, -.05f, 0), new Vector3(-w / 2, h, 0), new Vector3(w / 2, h, 0) },
                uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) }, colors32 = new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) },
                triangles = new[] { 0, 2, 1, 1, 2, 3 } };
            mesh.SetUVs(1, new List<Vector4> { new Vector4(seed, 0, 0, 0), new Vector4(seed, 0, 0, 0), new Vector4(seed, 0, 0, 0), new Vector4(seed, 0, 0, 0) });
            mesh.RecalculateBounds();
            FireMesh.Attach(g, mesh); var mr = g.AddComponent<MeshRenderer>(); Plain(mr, FireKit.Soot);
        }

        ParticleSystem Sparks(int limit)
        {
            if (!FireKit.Sparks) return null;
            var ps = FestiveEffects.Layer(transform, "Sparks", limit);
            var m = ps.main; m.loop = true;
            bool small = Look == FireLook.Torch || Look == FireLook.Stove;
            bool indoor = small || Look == FireLook.Hearth;
            m.startLifetime = indoor ? new ParticleSystem.MinMaxCurve(.36f,.91f) : new ParticleSystem.MinMaxCurve(.62f,1.74f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(flameHeight*.63f, flameHeight*(indoor ? 1.21f : 1.85f));
            m.startSize = small ? new ParticleSystem.MinMaxCurve(.004f,.009f) : new ParticleSystem.MinMaxCurve(.009f,.023f); m.gravityModifier = 0; m.cullingMode = ParticleSystemCullingMode.Pause;
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = indoor ? 9 : 15; shape.radius = radius * .62f;
            shape.rotation = new Vector3(-90, 0, 0); shape.position = Vector3.up * flameHeight * .29f;
            var noise = ps.noise; noise.enabled = true; noise.strength = flameHeight*.245f; noise.frequency = 1.1f; noise.scrollSpeed = .6f; noise.quality = ParticleSystemNoiseQuality.Low;
            var r = ps.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = FireKit.Sparks; r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = .023f; r.lengthScale = 1.4f;
            r.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color,
                ParticleSystemVertexStream.UV, ParticleSystemVertexStream.AgePercent });
            var em = ps.emission; em.enabled = true; em.rateOverTime = 0;
            ps.Play(); return ps;
        }

        ParticleSystem SmokeLayer(int limit)
        {
            var ps = FestiveEffects.Layer(transform, "Smoke", limit);
            var m = ps.main; m.loop = true;
            m.startLifetime = Look == FireLook.Hearth ? new ParticleSystem.MinMaxCurve(.57f,1.02f)
                : Look == FireLook.Torch ? new ParticleSystem.MinMaxCurve(.32f,.81f) : new ParticleSystem.MinMaxCurve(1.7f,3.2f);
            // Wood smoke (green 0..0.12: hardly steam), lit from below (red, fading with age), each its own seed (blue).
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1, 0, 0, 1), new Color(1, .12f, 1, 1)); m.startSpeed = new ParticleSystem.MinMaxCurve(.35f, .7f);
            m.startSize = new ParticleSystem.MinMaxCurve(radius * .9f, radius * 1.4f); m.gravityModifier = -.02f; m.cullingMode = ParticleSystemCullingMode.Pause;
            m.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 7; shape.radius = radius * .41f;
            shape.rotation = new Vector3(-90, 0, 0); shape.position = Vector3.up * flameHeight * .52f;
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .5f), new Keyframe(1, 2.6f)));
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-.4f, .4f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1, 1, 1), 0), new GradientColorKey(new Color(0, 1, 1), .45f) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(.55f, .18f), new GradientAlphaKey(.25f, .6f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var r = ps.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = FireKit.Smoke; r.maxParticleSize = 1.5f;
            var em = ps.emission; em.enabled = true; em.rateOverTime = 0;
            ps.Play(); return ps;
        }

        void OnEnable()
        {
            if (sparkPs) sparkPs.Play();
            if (smokePs) smokePs.Play();
            if (loop) loop.Play();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            double t = FireTime.Seconds;
            // Ease to the server's strength: flaring up is quick, dying down slower.
            shown = Mathf.MoveTowards(shown, Mathf.Clamp(Level,0,1.6f), dt * (Level > shown ? 2.6f : 1.12f));
            var wind = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(Wind,Vector3.up), Look==FireLook.Torch ? 1.5f : 2.4f);
            float flicker = .82f + .18f * FireTime.Noise(t, 3.3, seed) + .08f * FireTime.Noise(t, 9.1, seed + 4);
            var lean = flameHeight * (wind * .19f + new Vector3(FireTime.Noise(t, .9, seed + 9) - .5f, 0, FireTime.Noise(t, .8, seed + 11) - .5f) * .14f);
            block.SetFloat(LevelId, shown * (.9f + .1f * flicker)); block.SetVector(LeanId, lean); block.SetColor(GlowId, Firelight * Mathf.Clamp01(shown));
            if (tongueRenderer) {
                // Leave visibility to the venue and prop cullers.
                tongueRenderer.forceRenderingOff = shown <= .06f;
                tongueRenderer.SetPropertyBlock(block);
            }
            if (tongueRenderer && tongueRenderer.enabled && tongueRenderer.isVisible) ribbons.Sample(t,shown);
            if (emberRenderer) {
                emberRenderer.forceRenderingOff = shown <= .02f;
                emberRenderer.SetPropertyBlock(block);
            }
            if (ringRenderer) ringRenderer.SetPropertyBlock(block);
            foreach (var part in fuel) {
                part.block.SetColor(EmissionId, part.emission * (shown * flicker));
                part.renderer.SetPropertyBlock(part.block, part.slot);
            }
            if (sparkPs) { var em = sparkPs.emission; em.rateOverTime = shown < .15f ? 0 : (Look == FireLook.Torch ? 1 : Look == FireLook.Stove ? 3 : Look == FireLook.Hearth ? 13 : 10) * shown * shown; var f = sparkPs.forceOverLifetime; f.enabled = true; f.x = wind.x * .5f; f.z = wind.z * .5f; }
            if (smokePs)
            {
                // A dying fire smokes more; a fed one less (it burns clean). Damped by snow it smokes thick and grey, and
                // while the snow on the coals is boiling off (some seconds after each hiss) white steam rolls up with it.
                float damp = Mathf.Clamp01((1f - shown) / .75f);
                wet = Mathf.Max(0, wet - dt);
                float steaming = Mathf.Clamp01(wet / 6f);
                var em = smokePs.emission;
                em.rateOverTime = Look == FireLook.Torch ? (shown < .06f ? 0 : 1.6f)
                    : (shown < .06f && wet <= 0 ? 0f : Mathf.Lerp(2.8f, 1.4f, Mathf.Clamp01(shown - .4f)) + damp * 9f + steaming * 6f);
                if (Time.time > nextTint)
                {
                    nextTint = Time.time + .25f;
                    var main = smokePs.main;
                    float lit = Mathf.Clamp01(shown);
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(lit, steaming * .5f, 0, 1), new Color(lit, .12f + steaming * .85f, 1, 1));
                    float width = radius*(1 + .5f*damp)*(Look == FireLook.Hearth ? .58f : 1);
                    main.startSize = new ParticleSystem.MinMaxCurve(width*.88f, width*1.36f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(.35f + .25f * damp, .7f + .4f * damp);
                }
                var v = smokePs.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
                v.x = new ParticleSystem.MinMaxCurve(wind.x * .55f); v.y = new ParticleSystem.MinMaxCurve(0); v.z = new ParticleSystem.MinMaxCurve(wind.z * .55f);
            }
            if (Pool) { Pool.intensity = poolBase * Mathf.Clamp(shown, 0, 1.5f) * flicker; var c = poolTint; c.g *= .9f + .12f * flicker; Pool.color = c; }
            if (loop) loop.volume = .32f * Mathf.Clamp(shown, 0, 1.4f);
        }

        /// A one-off at `at` (world): sparks fly from a fed fire, steam hisses from snow, smoke puffs from a snuffed flame.
        internal void Burst(FireBurst kind, Vector3 at, float size)
        {
            switch (kind)
            {
                case FireBurst.Feed: if (sparkPs) sparkPs.Emit(30); Puff(at, 6, 0, .6f); Sound("fire_feed", at, .5f); break;
                case FireBurst.Hiss: wet = Mathf.Max(wet, 7f + size * 14f); Puff(at, 3 + (int)(size * 12), 1, .9f); Sound(size > .35f ? "fire_sizzle_big" : "fire_hiss", at, .5f); break;
                case FireBurst.Steam: wet = Mathf.Max(wet, 6f + size * 12f); Puff(at, 4 + (int)(size * 16), 1, 1.2f); break;
                case FireBurst.Out: Puff(transform.position + Vector3.up * .2f, 12, .4f, 1); Sound("fire_sizzle_big", at, .55f); break;
                default: FireEvents.Fallback(kind, at, size); break;
            }
        }
        void Puff(Vector3 at, int count, float steam, float speed)
        {
            if (!smokePs) return;
            var p = new ParticleSystem.EmitParams { position = at, applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                p.velocity = new Vector3(Random.Range(-.3f, .3f), Random.Range(.5f, 1.1f) * speed, Random.Range(-.3f, .3f));
                p.startColor = new Color(.2f, steam, Random.value, 1); p.startSize = Random.Range(.18f, .35f) * (1 + steam);
                p.startLifetime = Look == FireLook.Hearth ? Random.Range(.45f,.97f) : Random.Range(1.2f, 2.2f); smokePs.Emit(p, 1);
            }
        }
        internal void Sound(string key, Vector3 at, float volume)
        {
            var clip = FireKit.Clip(key); if (!clip) return;
            var s = voices[voice];
            if (!s) { s = voices[voice] = new GameObject("Fire voice").AddComponent<AudioSource>(); s.transform.SetParent(transform, false); FireKit.Configure(s, 1, 14); }
            voice = (voice + 1) % voices.Length;
            s.transform.position = at; s.clip = clip; s.volume = volume; s.pitch = Random.Range(.94f, 1.06f); s.Play();
        }

        // ---- Candles ----
        /// A row of candles drawn as one mesh (one draw call); `SetLit` puts one out or lights it.
        internal sealed class Candles
        {
            const float Height = .0806f;
            readonly Mesh mesh; readonly Color32[] colours; readonly Light[] glows; readonly Vector3[] points, rest;
            internal readonly Vector3[] Wicks;
            internal Candles(Transform parent, Vector3[] wicks, Light[] glow)
            {
                Wicks = wicks;
                var go = new GameObject("Fire • candles"); go.transform.SetParent(parent, true); go.transform.position = wicks[0]; go.transform.rotation = Quaternion.identity;
                var cards = new List<(Vector3, float, float, float)>();
                // (2.25 pass 2: each card 3.4 times the flame's width and 1.55 its height: the flame in its lower middle, a soft halo
                // of its light round it and a glowing wick tip; the flame's foot where it was, 4 mm under the wick's top.)
                for (int i = 0; i < wicks.Length; i++) {
                    var at = wicks[i];
                    // The same wick keeps its phase across room culling, asset
                    // loading order and independently created one-candle rows.
                    int key = unchecked(Mathf.RoundToInt(at.x*100)*73856093 ^ Mathf.RoundToInt(at.y*100)*19349663 ^ Mathf.RoundToInt(at.z*100)*83492791);
                    float phase = .93f + (key & 65535) * (26f / 65536);
                    cards.Add((go.transform.InverseTransformPoint(at) - Vector3.up * .0082f, .0425f, Height, phase));
                }
                mesh = FireKit.Cards(cards, .1f, out var data); rest = mesh.vertices; points = mesh.vertices;
                var b = mesh.bounds; b.Expand(.2f); mesh.bounds = b;
                colours = mesh.colors32; glows = glow;
                FireMesh.Attach(go, mesh, data, this); Plain(go.AddComponent<MeshRenderer>(), FireKit.Candle);
            }
            internal bool Lit(int i) => colours[i * 4].a > 0;
            int bent = -1, lastSample = -1;
            Vector3 draft;
            internal void Lean(Vector3 position, Vector3 velocity)
            {
                float near = 0;
                int index = -1;
                for (int i = 0; i < Wicks.Length; i++) {
                    float weight = 1.23f - (Wicks[i] - position).magnitude;
                    if (weight > near && Lit(i)) { near = weight; index = i; }
                }
                bent = index;
                draft = Vector3.ClampMagnitude(-velocity * .008f * near,.024f);
                draft.y = 0;
            }
            internal bool Sway(double time, Vector4[] cards)
            {
                int sample = (int)(time * 30);
                if (sample == lastSample) return false;
                lastSample = sample;
                for (int i = 0; i < Wicks.Length; i++) {
                    int k = i*4;
                    float seed = cards[k].x;
                    double t = sample / 30.0 + seed * 7.1;
                    float dip = Mathf.InverseLerp(.69f, .89f, FireTime.Noise(t, 1.3, seed + 9));
                    float h = Height * (1 - .35f * Mathf.SmoothStep(0, 1, dip));
                    for (int j = 0; j < 4; j++) cards[k+j].z = h;
                    var bend = new Vector3(FireTime.Noise(t, .7, seed) - .5f, 0, FireTime.Noise(t, .6, seed + 5) - .5f) * (.5f*h);
                    if (bent == i) bend += draft;
                    points[k+2] = rest[k+2] + bend;
                    points[k+3] = rest[k+3] + bend;
                }
                mesh.SetVertices(points, 0, points.Length, MeshUpdateFlags.DontRecalculateBounds);
                return true;
            }
            internal void SetLit(int i, bool lit)
            {
                if (i < 0 || i >= Wicks.Length) return;
                // Re-apply snuff after a visibility sweep, but don't turn hidden
                // table lights on while the venue itself is hidden.
                if (i < glows.Length && glows[i] && (!lit || !Lit(i))) glows[i].enabled = lit;
                if (Lit(i) == lit) return;
                for (int k = 0; k < 4; k++) colours[i * 4 + k].a = (byte)(lit ? 255 : 0);
                mesh.colors32 = colours;
            }
        }
    }

    // ---- A closed fire (2.25 pass 2): the quest wing's kitchen stove and the hot coal bins ----
    /// What shows of a fire one cannot see: the stove's firebox and ash doors glow at their seams, a little heat glows
    /// through the iron round the firebox, firelight breathes on the floor in front and the kettle on top steams; a coal
    /// bin by the boiler or the stove has a few live coals glowing in it. All of it is one mesh per object (one draw
    /// call; the bin's embers one more), no light, no per-frame mesh work. Quest logic does not read it.
    internal sealed class ClosedGlow : MonoBehaviour
    {
        MaterialPropertyBlock block; float seed; ParticleSystem steam; AudioSource hum; Renderer[] drawn;
        static readonly int LevelId = Shader.PropertyToID("_Level");

        /// Vertices in world space of a renderer's own mesh (its bounds may be widened by others).
        static List<Vector3> Points(Renderer r)
        {
            var list = new List<Vector3>(); var mf = r.GetComponent<MeshFilter>();
            if (!mf || !mf.sharedMesh || !mf.sharedMesh.isReadable) return list;
            foreach (var v in mf.sharedMesh.vertices) list.Add(r.transform.TransformPoint(v));
            return list;
        }
        static GameObject Holder(Transform parent, string name)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); return go;
        }

        // Quads of the glow (world): shape 0 floor pool / heat, .5 slit, 1 seam outline; strength; seed.
        sealed class Quads
        {
            internal readonly List<Vector3> V = new List<Vector3>(); internal readonly List<Vector2> Uv = new List<Vector2>();
            internal readonly List<Color> C = new List<Color>(); internal readonly List<int> T = new List<int>();
            internal void Add(Vector3 centre, Vector3 across, Vector3 up, float shape, float strength, float seed)
            {
                int b = V.Count;
                V.Add(centre - across - up); V.Add(centre + across - up); V.Add(centre - across + up); V.Add(centre + across + up);
                Uv.Add(new Vector2(0, 0)); Uv.Add(new Vector2(1, 0)); Uv.Add(new Vector2(0, 1)); Uv.Add(new Vector2(1, 1));
                for (int k = 0; k < 4; k++) C.Add(new Color(strength, shape, seed % 1f, 1));
                T.Add(b); T.Add(b + 2); T.Add(b + 1); T.Add(b + 1); T.Add(b + 2); T.Add(b + 3);
            }
            internal Mesh Mesh()
            {
                var m = new Mesh { name = "Closed fire glow" }; m.SetVertices(V); m.SetUVs(0, Uv); m.SetColors(C);
                m.SetUVs(1, new List<Vector4>(new Vector4[V.Count])); m.SetTriangles(T, 0); m.RecalculateBounds(); return m;
            }
        }

        /// The side of a box standing on the floor that faces the room: of the four level directions, the one a ray from
        /// its middle runs furthest along before it meets anything (its back is to a wall).
        static Vector3 FacingRoom(Bounds b, Transform self)
        {
            Vector3 best = Vector3.forward; float far = -1;
            foreach (var d in new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left })
            {
                var from = b.center + d * (Mathf.Abs(Vector3.Dot(b.extents, d)) + .05f) - Vector3.up * (b.extents.y * .35f);
                float free = 6f;
                foreach (var hit in Physics.RaycastAll(from, d, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    if (!hit.transform.IsChildOf(self) && hit.distance < free) free = hit.distance;
                if (free > far) { far = free; best = d; }
            }
            return best;
        }

        internal static ClosedGlow Stove(Transform parent, Renderer stove)
        {
            if (!FireKit.Supported || !FireKit.Glow) return null;
            var pts = Points(stove); if (pts.Count == 0) return null;
            var b = stove.bounds; float floor = b.min.y;
            var front = FacingRoom(b, stove.transform);
            // The kitchen and snow yard share a casting, at 1.70 m and 1.40 m.
            float scale = b.size.y/1.7f;
            var right = Vector3.Cross(Vector3.up, -front);
            // The doors' plane: nine in ten of the door band's points lie behind it.
            var depth = new List<float>();
            foreach (var p in pts) { var q = p - b.center; float h = (p.y - floor)/scale, x = Vector3.Dot(q, right)/scale; if (h > .38f && h < .86f && x > -.42f && x < .12f) depth.Add(Vector3.Dot(q, front)); }
            if (depth.Count < 8) return null;
            depth.Sort(); float face = depth[(int)(depth.Count * .9f)] + .006f;
            right *= scale;
            var up = Vector3.up * scale;
            Vector3 On(float x, float h) => new Vector3(b.center.x, floor, b.center.z) + up * h + right * x + front * face;
            var go = Holder(parent, "Fire • stove glow"); var g = go.AddComponent<ClosedGlow>(); g.seed = (b.center.x * 7.3f + b.center.z) % 10f;
            var quads = new Quads();
            // Firebox at upper left, with an ash door below.
            quads.Add(On(-.304f, .724f), right * .117f, up * .113f, 1f, 1.29f, .13f);
            quads.Add(On(-.304f, .459f), right * .117f, up * .101f, 1f, .739f, .41f);
            quads.Add(On(-.304f, .366f), right * .119f, up * .034f, .5f, 1.16f, .77f);
            quads.Add(On(-.304f, .624f), right * .105f, up * .031f, .5f, .78f, .23f);
            quads.Add(On(-.307f, .668f) + front * .002f, right * .36f, up * .37f, 0f, .51f, .29f);
            // Firelight breathing on the floor in front (laid 6 mm over it).
            var pool = new Vector3(b.center.x, floor + .006f, b.center.z) + front * (face + .5f) + right * -.22f;
            quads.Add(pool, right * .75f, front * .55f, 0f, .95f, .63f);
            g.Build(go, quads.Mesh());
            // The kettle on the top: a thin wisp of steam.
            g.steam = g.Wisp(new Vector3(b.center.x, b.max.y + .004f, b.center.z) + front * .031f);
            var clip = FireKit.Clip("fire_stove_loop");
            if (clip)
            {
                var ear = new GameObject("Stove hum"); ear.transform.SetParent(go.transform, false); ear.transform.position = On(-.3f, .6f);
                g.hum = ear.AddComponent<AudioSource>(); FireKit.Configure(g.hum, 1f, 7f);
                g.hum.clip = clip; g.hum.loop = true; g.hum.volume = .16f; g.hum.time = Mathf.Repeat(g.seed,1f) * clip.length; g.hum.Play();
            }
            return g;
        }

        internal static ClosedGlow CoalBin(Transform parent, Renderer bin)
        {
            if (!FireKit.Supported || !FireKit.Embers) return null;
            var b = bin.bounds;
            // The raised hood sets bounds.max. The flat fill surface is at
            // 0.57 of the 0.951 m asset, just below the rim and poker.
            float r = Mathf.Min(b.size.x, b.size.z) * .33f;
            var at = new Vector3(b.center.x, b.min.y + b.size.y * .608f, b.center.z);
            var go = Holder(parent, "Fire • coal glow"); var g = go.AddComponent<ClosedGlow>(); g.seed = (b.center.x * 3.1f + b.center.z * 1.7f) % 10f;
            var v = new List<Vector3> { at }; var uv = new List<Vector2> { new Vector2(.5f, .5f) }; var tri = new List<int>();
            const int sectors = 16, rings = 4;
            var rng = new System.Random((int)(g.seed * 1000));
            for (int k = 1; k <= rings; k++)
                for (int j = 0; j < sectors; j++)
                {
                    float a = j * Mathf.PI * 2 / sectors, d = r * k / rings;
                    // A heap, not a plate: the middle stands a little higher.
                    var p = at + new Vector3(Mathf.Cos(a) * d, .035f * (1 - (float)k / rings) + (float)rng.NextDouble() * .01f, Mathf.Sin(a) * d);
                    v.Add(p); uv.Add(new Vector2(.5f + .5f * Mathf.Cos(a) * k / rings, .5f + .5f * Mathf.Sin(a) * k / rings));
                }
            for (int j = 0; j < sectors; j++) { tri.Add(0); tri.Add(1 + (j + 1) % sectors); tri.Add(1 + j); }
            for (int k = 1; k < rings; k++)
                for (int j = 0; j < sectors; j++)
                {
                    int a0 = 1 + (k - 1) * sectors + j, b0 = 1 + (k - 1) * sectors + (j + 1) % sectors, c0 = a0 + sectors, d0 = b0 + sectors;
                    tri.Add(a0); tri.Add(b0); tri.Add(c0); tri.Add(b0); tri.Add(d0); tri.Add(c0);
                }
            var mesh = new Mesh { name = "Coal glow" }; mesh.SetVertices(v); mesh.SetUVs(0, uv);
            var card = new Vector4[v.Count]; for (int i = 0; i < card.Length; i++) card[i] = new Vector4(g.seed, 0, 0, 0);
            mesh.SetUVs(1, card); var c = new Color[v.Count]; for (int i = 0; i < c.Length; i++) c[i] = new Color(1, 1, 1, .8f);
            mesh.SetColors(c); mesh.SetTriangles(tri, 0); mesh.RecalculateBounds();
            var e = new GameObject("Live coals"); e.transform.SetParent(go.transform, false);
            FireMesh.Attach(e, mesh); var mr = e.AddComponent<MeshRenderer>(); Bare(mr, FireKit.Embers);
            var fuel = new GameObject("Anthracite"); fuel.transform.SetParent(go.transform, false);
            FireMesh.Attach(fuel, CoalPile(at,r,rng));
            Bare(fuel.AddComponent<MeshRenderer>(),FireKit.Charcoal);
            // Light leaks through the gaps between the charred crowns.
            var glow = new Quads();
            for (int j = 0; j < 6; j++) {
                float a = j * Mathf.PI / 3;
                var pos = at + new Vector3(.46f*r*Mathf.Cos(a),.023f,.46f*r*Mathf.Sin(a));
                glow.Add(pos,Vector3.right*(.71f*r),Vector3.forward*(.63f*r),0f,.93f,.07f+.142f*j);
            }
            FireMesh.Attach(go,glow.Mesh());
            var spill = go.AddComponent<MeshRenderer>(); Bare(spill, FireKit.Glow);
            g.block = new MaterialPropertyBlock(); g.drawn = new Renderer[] { mr, spill };
            return g;
        }

        // Irregular planar cuts, packed in three rings below the bucket rim.
        static Mesh CoalPile(Vector3 centre,float r,System.Random random)
        {
            var vertices = new List<Vector3>();
            var faces = new List<int>();
            float F() => (float)random.NextDouble();
            void Face(Vector3 a,Vector3 b,Vector3 c)
            {
                int i = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                faces.Add(i); faces.Add(i+1); faces.Add(i+2);
            }
            Vector3 Around(float angle) => new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            for (int row=0; row<=3; row++) {
                int count = Mathf.Max(1,row*6);
                for (int j=0; j<count; j++) {
                    var baseAt = centre + Around((j+.18f*F())*Mathf.PI*2/count + row)*(.263f*r*row);
                    var peak = baseAt + Vector3.up*(r*(.157f+.087f*F()-.026f*row)) + Around(6*F())*.024f*r;
                    float phase = F()*6.28f;
                    var sides = new Vector3[6];
                    for (int k=0;k<6;k++) sides[k] = baseAt + Around(phase+k*Mathf.PI/3)*r*(.104f+.042f*F())
                        + Vector3.up*(.043f-.008f*row+.012f*F());
                    for (int k=0;k<6;k++) {
                        var a=sides[k]; var b=sides[(k+1)%6];
                        Face(peak,b,a);
                        Face(a,b,baseAt-Vector3.up*.043f);
                    }
                }
            }
            var mesh = new Mesh { name="Banked coal" };
            mesh.SetVertices(vertices); mesh.SetTriangles(faces,0); mesh.RecalculateNormals();
            return mesh;
        }

        static void Bare(Renderer r, Material m)
        {
            r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }
        void Build(GameObject go, Mesh mesh)
        {
            FireMesh.Attach(go, mesh); var mr = go.AddComponent<MeshRenderer>(); Bare(mr, FireKit.Glow);
            block = new MaterialPropertyBlock(); drawn = new Renderer[] { mr };
        }
        ParticleSystem Wisp(Vector3 at)
        {
            if (!FireKit.Smoke) return null;
            var ps = FestiveEffects.Layer(transform, "Kettle steam", 8); ps.transform.position = at;
            var m = ps.main; m.loop = true; m.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.2f); m.startSpeed = new ParticleSystem.MinMaxCurve(.12f, .22f);
            m.startSize = new ParticleSystem.MinMaxCurve(.07f, .12f); m.gravityModifier = -.01f; m.cullingMode = ParticleSystemCullingMode.Pause;
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0, 1, 0, .5f), new Color(0, 1, 1, .7f));
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 8; shape.radius = .02f; shape.rotation = new Vector3(-90, 0, 0);
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .6f), new Keyframe(1, 2.4f)));
            var col = ps.colorOverLifetime; col.enabled = true; var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(.45f, .2f), new GradientAlphaKey(0, 1) });
            col.color = grad;
            var r = ps.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = FireKit.Smoke; r.maxParticleSize = .5f;
            var em = ps.emission; em.enabled = true; em.rateOverTime = 2.2f; ps.Play(); return ps;
        }
        void OnEnable()
        {
            if (steam) steam.Play();
            if (hum) hum.Play();
        }
        void Update()
        {
            if (block == null || drawn == null) return;
            // A banked fire: steady, now and then drawing up a little.
            float t = EstateCue.LightSeconds; float level = .65f + .28f * Mathf.PerlinNoise(t * .47f, seed) + .17f * Mathf.PerlinNoise(t * 3.7f, seed + 3);
            level += .11f * Mathf.Pow(Mathf.Max(0,Mathf.Sin(1.67f*t + seed)),6);
            block.SetFloat(LevelId, level);
            foreach (var r in drawn) if (r) r.SetPropertyBlock(block);
        }
    }
}
