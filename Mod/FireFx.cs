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
        static Material tongues, embers, smoke, ring, candle, sparks, soot;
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
            tongues = Make("Fire • tongues", 0, false); candle = Make("Fire • candle", 1, false);
            embers = Make("Fire • embers", 2, false); smoke = Make("Fire • smoke", 3, true); ring = Make("Fire • melt ring", 4, true);
            ring.renderQueue = 2460; // over the ground, under everything that stands on it
            soot = Make("Fire • soot", 5, true); soot.renderQueue = 2470;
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
        internal static AudioClip Clip(string key) => Clips.TryGetValue(key, out var c) ? c : null;
        internal static void Configure(AudioSource s, float near, float far)
        {
            s.playOnAwake = false; s.spatialBlend = 1; s.minDistance = near; s.maxDistance = far; s.rolloffMode = AudioRolloffMode.Linear;
            s.dopplerLevel = 0; s.priority = 170;
            if (AudioManager.instance) s.outputAudioMixerGroup = AudioManager.instance.SoundMasterGroup;
        }
        /// A mesh of camera-turned cards: each four corners at its centre, uv the corner, uv2 (seed, width, height, phase).
        internal static Mesh Cards(IList<(Vector3 at, float width, float height, float seed)> cards, float reach)
        {
            var v = new Vector3[cards.Count * 4]; var uv = new Vector2[v.Length]; var card = new Vector4[v.Length]; var c = new Color32[v.Length];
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
            owned.Add(mesh); return mesh;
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
        float shown = 1, poolBase, radius, flameHeight, seed, nextSmoke;
        Color poolTint;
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
            flameHeight = look switch { FireLook.Hearth => .62f, FireLook.Brazier => .55f, FireLook.Campfire => .62f, FireLook.Stove => .26f, _ => .3f };
            int count = look switch { FireLook.Hearth => 9, FireLook.Campfire => 8, FireLook.Brazier => 7, FireLook.Stove => 4, _ => 3 };
            var cards = new List<(Vector3, float, float, float)>();
            var rng = new System.Random(s * 7919 + 13);
            float F() => (float)rng.NextDouble();
            // A tall middle, then tongues round it, lower towards the edge of the bed; two low wide licks at the foot.
            cards.Add((Vector3.zero, r * .62f, flameHeight * 1.08f, seed));
            for (int i = 1; i < count; i++)
            {
                float a = i * 2.39996f + F() * .6f, d = r * (.25f + .42f * F());
                var at = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                float tall = flameHeight * (1f - .55f * d / r) * (.75f + .35f * F());
                cards.Add((at, r * (.32f + .2f * F()), tall, seed + i * 1.91f));
            }
            if (look != FireLook.Torch)
                for (int i = 0; i < 2; i++) cards.Add((new Vector3((i - .5f) * r * .5f, 0, 0), r * .9f, flameHeight * .38f, seed + 20 + i));
            var t = new GameObject("Tongues"); t.transform.SetParent(transform, false);
            t.AddComponent<MeshFilter>().sharedMesh = FireKit.Cards(cards, flameHeight + r);
            tongueRenderer = t.AddComponent<MeshRenderer>(); Plain(tongueRenderer, FireKit.Tongues);
            if (look != FireLook.Torch)
            {
                var e = new GameObject("Embers"); e.transform.SetParent(transform, false); e.transform.localPosition = Vector3.up * .01f;
                e.AddComponent<MeshFilter>().sharedMesh = Disc(r * (look == FireLook.Stove ? .8f : 1.05f), 10, seed, null);
                emberRenderer = e.AddComponent<MeshRenderer>(); Plain(emberRenderer, FireKit.Embers);
            }
            if (ring) MeltRing(r);
            if (look == FireLook.Hearth) SootWall(r);
            sparkPs = Sparks(look == FireLook.Stove ? 12 : look == FireLook.Torch ? 16 : 48);
            if (look != FireLook.Stove) smokePs = SmokeLayer(look == FireLook.Torch ? 10 : 28);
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
        Mesh Disc(float r, int rings, float s, System.Func<Vector3, float> lay)
        {
            int sectors = 24;
            var v = new List<Vector3> { Vector3.zero }; var uv = new List<Vector2> { new Vector2(.5f, .5f) };
            var tri = new List<int>();
            for (int k = 1; k <= rings; k++)
                for (int j = 0; j < sectors; j++)
                {
                    float a = j * Mathf.PI * 2 / sectors, d = r * k / rings;
                    var p = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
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
            var card = new Vector4[v.Count]; for (int i = 0; i < card.Length; i++) card[i] = new Vector4(s, 0, 0, 0);
            mesh.SetUVs(1, card); var c32 = new Color32[v.Count]; for (int i = 0; i < c32.Length; i++) c32[i] = new Color32(255, 255, 255, 255);
            mesh.colors32 = c32; mesh.SetTriangles(tri, 0); mesh.RecalculateBounds(); FireKit.Own(mesh); return mesh;
        }

        void MeltRing(float r)
        {
            // Laid on the ground under it: rays down onto anything solid (the drifts, the terrain), not onto people or props.
            int mask = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Player", "PhysGrabObject", "Ignore Raycast", "UI");
            float below = transform.position.y - .25f;
            // (Nothing under it: lie a quarter metre under the flame's foot, about the ground round a campfire.)
            // The lowest surface under each point: the ground, not the ring of stones, the logs or a bench over it (laid on
            // those the disc rose into grey slanted panes round the campfire); never above the flame's foot.
            float top = transform.position.y + .02f;
            float Ground(Vector3 at)
            {
                float y = float.NaN;
                foreach (var hit in Physics.RaycastAll(at + Vector3.up * 1.2f, Vector3.down, 3f, mask, QueryTriggerInteraction.Ignore))
                    if (hit.point.y <= top && (float.IsNaN(y) || hit.point.y < y)) y = hit.point.y;
                return float.IsNaN(y) ? below : y;
            }
            var g = new GameObject("Melt ring"); g.transform.SetParent(transform, false);
            g.transform.localPosition = Vector3.zero;
            g.AddComponent<MeshFilter>().sharedMesh = Disc(r * 3.4f, 7, seed, Ground);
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
            mesh.RecalculateBounds(); FireKit.Own(mesh);
            g.AddComponent<MeshFilter>().sharedMesh = mesh; var mr = g.AddComponent<MeshRenderer>(); Plain(mr, FireKit.Soot);
        }

        ParticleSystem Sparks(int limit)
        {
            if (!FireKit.Sparks) return null;
            var ps = FestiveEffects.Layer(transform, "Sparks", limit);
            var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.7f, 1.7f); m.startSpeed = new ParticleSystem.MinMaxCurve(.8f, 2.4f);
            m.startSize = new ParticleSystem.MinMaxCurve(.010f, .022f); m.gravityModifier = -.05f; m.cullingMode = ParticleSystemCullingMode.Pause;
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = radius * .55f;
            shape.rotation = new Vector3(-90, 0, 0); shape.position = Vector3.up * flameHeight * .25f;
            var noise = ps.noise; noise.enabled = true; noise.strength = .6f; noise.frequency = 1.1f; noise.scrollSpeed = .6f; noise.quality = ParticleSystemNoiseQuality.Low;
            var r = ps.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = FireKit.Sparks; r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = .045f; r.lengthScale = 1.4f;
            r.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color,
                ParticleSystemVertexStream.UV, ParticleSystemVertexStream.AgePercent });
            var em = ps.emission; em.enabled = true; em.rateOverTime = 0;
            ps.Play(); return ps;
        }

        ParticleSystem SmokeLayer(int limit)
        {
            var ps = FestiveEffects.Layer(transform, "Smoke", limit);
            var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 3.8f);
            // Wood smoke (green 0..0.12: hardly steam), lit from below (red, fading with age), each its own seed (blue).
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1, 0, 0, 1), new Color(1, .12f, 1, 1)); m.startSpeed = new ParticleSystem.MinMaxCurve(.35f, .7f);
            m.startSize = new ParticleSystem.MinMaxCurve(radius * .9f, radius * 1.4f); m.gravityModifier = -.02f; m.cullingMode = ParticleSystemCullingMode.Pause;
            m.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = radius * .4f;
            shape.rotation = new Vector3(-90, 0, 0); shape.position = Vector3.up * flameHeight * .8f;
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

        void Update()
        {
            float dt = Time.deltaTime, t = Time.time;
            // Ease to the server's strength: flaring up is quick, dying down slower.
            shown = Mathf.MoveTowards(shown, Level, dt * (Level > shown ? 1.2f : .5f));
            float flicker = .82f + .18f * Mathf.PerlinNoise(t * 3.3f, seed) + .08f * Mathf.PerlinNoise(t * 9.1f, seed + 4);
            var lean = Wind * .12f + new Vector3(Mathf.PerlinNoise(t * .9f, seed + 9) - .5f, 0, Mathf.PerlinNoise(t * .8f, seed + 11) - .5f) * .08f;
            block.SetFloat(LevelId, shown * (.9f + .1f * flicker)); block.SetVector(LeanId, lean); block.SetColor(GlowId, Firelight * Mathf.Clamp01(shown));
            if (tongueRenderer) { tongueRenderer.enabled = shown > .06f; tongueRenderer.SetPropertyBlock(block); }
            if (emberRenderer) emberRenderer.SetPropertyBlock(block);
            if (ringRenderer) ringRenderer.SetPropertyBlock(block);
            if (sparkPs) { var em = sparkPs.emission; em.rateOverTime = shown < .15f ? 0 : (Look == FireLook.Hearth ? 5 : 8) * shown * shown; var f = sparkPs.forceOverLifetime; f.enabled = true; f.x = Wind.x * .5f; f.z = Wind.z * .5f; }
            if (smokePs)
            {
                // A dying fire smokes more; a fed one less (it burns clean).
                var em = smokePs.emission; em.rateOverTime = shown < .15f ? 3.5f : Mathf.Lerp(2.8f, 1.4f, Mathf.Clamp01(shown - .4f));
                var v = smokePs.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
                v.x = new ParticleSystem.MinMaxCurve(Wind.x * .55f); v.y = new ParticleSystem.MinMaxCurve(0); v.z = new ParticleSystem.MinMaxCurve(Wind.z * .55f);
            }
            if (Pool) { Pool.intensity = poolBase * Mathf.Clamp(shown, .08f, 1.5f) * flicker; var c = poolTint; c.g *= .9f + .12f * flicker; Pool.color = c; }
            if (loop) loop.volume = .32f * Mathf.Clamp(shown, .12f, 1.4f);
        }

        /// A one-off at `at` (world): sparks fly from a fed fire, steam hisses from snow, smoke puffs from a snuffed flame.
        internal void Burst(FireBurst kind, Vector3 at, float size)
        {
            switch (kind)
            {
                case FireBurst.Feed: if (sparkPs) sparkPs.Emit(30); Puff(at, 6, 0, .6f); Sound("fire_feed", at, .5f); break;
                case FireBurst.Hiss: Puff(at, 3 + (int)(size * 12), 1, .9f); Sound(size > .35f ? "fire_sizzle_big" : "fire_hiss", at, .5f); break;
                case FireBurst.Steam: Puff(at, 4 + (int)(size * 16), 1, 1.2f); break;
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
                p.startLifetime = Random.Range(1.2f, 2.2f); smokePs.Emit(p, 1);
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
            readonly Mesh mesh; readonly Color32[] colours; readonly Light[] glows; readonly float[] glowBase; readonly MeshRenderer renderer;
            internal readonly Vector3[] Wicks;
            internal Candles(Transform parent, Vector3[] wicks, Light[] glow)
            {
                Wicks = wicks;
                var go = new GameObject("Fire • candles"); go.transform.SetParent(parent, false); go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity;
                var cards = new List<(Vector3, float, float, float)>();
                for (int i = 0; i < wicks.Length; i++) cards.Add((go.transform.InverseTransformPoint(wicks[i]) - Vector3.up * .004f, .0125f, .052f, i * 2.17f + .93f));
                mesh = FireKit.Cards(cards, .1f);
                var b = mesh.bounds; b.Expand(.2f); mesh.bounds = b;
                go.AddComponent<MeshFilter>().sharedMesh = mesh; renderer = go.AddComponent<MeshRenderer>(); Plain(renderer, FireKit.Candle);
                colours = mesh.colors32; glows = glow; glowBase = new float[glow.Length];
                for (int i = 0; i < glow.Length; i++) glowBase[i] = glow[i] ? glow[i].intensity : 0;
            }
            internal bool Lit(int i) => colours[i * 4].a > 0;
            readonly MaterialPropertyBlock lean = new MaterialPropertyBlock();
            /// The flames lean away from someone moving by (world m/s of the nearest mover, how near 0..1).
            internal void Lean(Vector3 velocity, float near)
            {
                var v = Vector3.ClampMagnitude(-velocity * .004f * near, .02f); v.y = 0;
                lean.SetVector("_Lean", v); renderer.SetPropertyBlock(lean);
            }
            internal void SetLit(int i, bool lit)
            {
                if (i < 0 || i >= Wicks.Length || Lit(i) == lit) return;
                for (int k = 0; k < 4; k++) colours[i * 4 + k].a = (byte)(lit ? 255 : 0);
                mesh.colors32 = colours;
                // (The light is switched, not dimmed: the encore show keeps writing its intensity.)
                if (i < glows.Length && glows[i]) glows[i].enabled = lit;
            }
        }
    }
}
