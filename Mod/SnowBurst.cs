using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // A lump of snow bursting (2.18), its own look rather than the stock shatter of a fragile thing: a cloud of fine
    // powder that billows out, drifts and settles, lit by the moon and the lamps as the snow on the ground is, with a few
    // glints in it; clods of packed snow, the lump's own snow, flung out under gravity, that bounce, slide, come to rest
    // and crumble; a dusting left lying where it burst that fades in a few seconds; and a dusting on whoever it caught.
    // All of it by the lump's size: a snowball is a quick puff and a few crumbs, a big lump a heavy burst with big clods.
    // A lump the server has broken into pieces (2.18.1), real lumps that fly out of the burst, flings crumbs instead of
    // clods: the pieces are its clods, and clods besides them would read as pieces one cannot take up.
    // Each part is one particle system shared by every burst (one draw each; its particles are its pool, capped), and
    // each burst's chance comes from the server's number for it, so that everybody sees the same burst.
    internal sealed class SnowBurst
    {
        ParticleSystem powder, glints, clods, crumbs, lying;
        Mesh[] clodShapes; MaterialPreset snowSounds; bool soundsLooked; int ground = -1; bool litPowder;
        readonly float[] recent = new float[8]; int recentAt; uint chance = 1;
        static readonly RaycastHit[] hits = new RaycastHit[12];
        ParticleSystem.EmitParams emit;
        /// For the checks and the log: what the powder is drawn with, and the snow in the air or lying.
        internal string Look { get; private set; } = "";
        internal int Alive => (powder ? powder.particleCount : 0) + (glints ? glints.particleCount : 0) + (clods ? clods.particleCount : 0) + (crumbs ? crumbs.particleCount : 0) + (lying ? lying.particleCount : 0);
        internal int Clods => (clods ? clods.particleCount : 0) + (crumbs ? crumbs.particleCount : 0);
        internal int Lying => (lying ? lying.particleCount : 0) + Splats;
        /// The splats of thrown balls lying where they struck (SnowSplats).
        internal int Splats => splats ? splats.Live : 0;
        SnowSplats splats; MaterialPropertyBlock bounced; Material packed;
        /// For the checks: what the last burst found under it (the height of the ground below it, or nothing).
        internal string LastGround { get; private set; } = "";

        internal void Prepare(Transform parent, Material snow, MaterialPropertyBlock bounce, List<UnityEngine.Object> owned)
        {
            var root = new GameObject("Snow bursts").transform; root.SetParent(parent, false); bounced = bounce; packed = snow;
            Shader plain = null; foreach (var name in new[] { "Sprites/Default", "Particles/Standard Unlit", "Legacy Shaders/Particles/Alpha Blended" }) { var s = Shader.Find(name); if (s && s.isSupported) { plain = s; break; } }
            if (!plain) throw new InvalidOperationException("no particle shader");
            // The powder and the dusting left lying are lit, as the snow is: the game's lit particle shader, with the
            // estate snow's own faint glow so that it does not go black away from the lamps. Without it, plain and dimmed.
            var lit = Shader.Find("Particles/Standard Surface"); litPowder = lit && lit.isSupported;
            // (Drawn after the pond's ice, itself see-through at 3000: under it the snow lying there was lost and the powder dimmed.)
            Color glow = snow.HasProperty("_EmissionColor") && snow.IsKeywordEnabled("_EMISSION") ? snow.GetColor("_EmissionColor") : new Color(.04f, .045f, .055f);
            Material Paint(string name, Texture2D texture, bool shaded, int queue)
            {
                Material m;
                if (shaded && litPowder)
                {
                    m = new Material(lit) { name = name, mainTexture = texture };
                    m.SetFloat("_Mode", 2); m.SetOverrideTag("RenderType", "Transparent"); m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha); m.SetInt("_ZWrite", 0);
                    m.DisableKeyword("_ALPHATEST_ON"); m.EnableKeyword("_ALPHABLEND_ON"); m.DisableKeyword("_ALPHAPREMULTIPLY_ON"); m.renderQueue = queue;
                    if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", .3f); if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0);
                    // (Both sides: the dusting left lying is a flat quad, seen from above whichever way it was made.)
                    if (m.HasProperty("_Cull")) m.SetInt("_Cull", (int)CullMode.Off);
                    if (m.HasProperty("_EmissionColor")) { m.SetColor("_EmissionColor", glow * 1.4f); m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
                }
                else m = new Material(plain) { name = name, mainTexture = texture, renderQueue = queue };
                owned.Add(m); return m;
            }
            var soft = Texture("Snow powder", 32, owned, (x, y) =>
            {
                float d = Mathf.Clamp01(1 - new Vector2(x - .5f, y - .5f).magnitude * 2), grain = .7f + .3f * Mathf.PerlinNoise(x * 5.3f + 11, y * 5.3f + 3) + .15f * Mathf.PerlinNoise(x * 13, y * 13);
                return d * d * (3 - 2 * d) * Mathf.Clamp01(grain);
            });
            // Snow left lying: a ragged patch of blobs, thinner at its edge, grainy.
            var blobs = new Vector4[9]; uint s0 = 21803; for (int i = 0; i < blobs.Length; i++) { float a = Hash(ref s0) * 6.283f, r = i == 0 ? 0 : .08f + Hash(ref s0) * .2f; blobs[i] = new Vector4(.5f + Mathf.Cos(a) * r, .5f + Mathf.Sin(a) * r, .11f + Hash(ref s0) * .13f, 0); }
            var patch = Texture("Snow lying", 64, owned, (x, y) =>
            {
                float cover = 0; foreach (var b in blobs) cover = Mathf.Max(cover, Mathf.Clamp01(1 - new Vector2(x - b.x, y - b.y).magnitude / b.z));
                float grain = .55f + .45f * Mathf.PerlinNoise(x * 23 + 7, y * 23 + 1);
                return Mathf.Clamp01(cover * 1.6f) * grain * .9f;
            });
            var glint = Texture("Snow glint", 16, owned, (x, y) =>
            {
                float dx = Mathf.Abs(x - .5f) * 2, dy = Mathf.Abs(y - .5f) * 2, core = Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dy * dy) * 2.2f);
                float star = Mathf.Clamp01(1 - dx * 9) * Mathf.Clamp01(1 - dy) + Mathf.Clamp01(1 - dy * 9) * Mathf.Clamp01(1 - dx);
                return Mathf.Clamp01(core + star * .55f);
            });
            clodShapes = new[] { Clod(4, owned), Clod(9, owned), Clod(17, owned) };

            // The powder: puffs that billow out, slow in the air, drift, grow thin and sink.
            powder = System("Snow powder", root, 700, Paint("Snow powder", soft, true, 3002), ParticleSystemRenderMode.Billboard);
            { var main = powder.main; main.gravityModifier = .07f; }
            Fade(powder, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .04f), new GradientAlphaKey(.6f, .4f), new GradientAlphaKey(0, 1) });
            Grow(powder, new AnimationCurve(new Keyframe(0, .45f), new Keyframe(.22f, 1), new Keyframe(1, 1.75f)));
            Drag(powder, 2.4f); Drift(powder, .32f);
            { var turn = powder.rotationOverLifetime; turn.enabled = true; turn.z = new ParticleSystem.MinMaxCurve(-.7f, .7f); }
            { var drawn = powder.GetComponent<ParticleSystemRenderer>(); drawn.normalDirection = .45f; drawn.sortingFudge = -2; }
            // Glints of the crystals in it, catching the light now and then.
            glints = System("Snow glints", root, 300, Paint("Snow glint", glint, false, 3003), ParticleSystemRenderMode.Billboard);
            { var main = glints.main; main.gravityModifier = .12f; }
            Fade(glints, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .1f), new GradientAlphaKey(.1f, .24f), new GradientAlphaKey(1, .38f), new GradientAlphaKey(.15f, .55f), new GradientAlphaKey(.9f, .7f), new GradientAlphaKey(.05f, .86f), new GradientAlphaKey(0, 1) });
            Drag(glints, 2.8f); Drift(glints, .25f);
            { var drawn = glints.GetComponent<ParticleSystemRenderer>(); drawn.sortingFudge = -4; }
            // The clods: the lump's own snow, tumbling while they fly and still once they lie, crumbling at the end.
            ParticleSystem Lumps(string name, Transform under, int max)
            {
                var ps = System(name, under, max, snow, ParticleSystemRenderMode.Mesh);
                var drawn = ps.GetComponent<ParticleSystemRenderer>(); drawn.SetMeshes(clodShapes); drawn.meshDistribution = ParticleSystemMeshDistribution.UniformRandom; drawn.alignment = ParticleSystemRenderSpace.World;
                drawn.receiveShadows = true; drawn.enableGPUInstancing = true; if (bounce != null && !bounce.isEmpty) drawn.SetPropertyBlock(bounce);
                var main = ps.main; main.gravityModifier = 1; main.startRotation3D = true;
                var hit = ps.collision; hit.enabled = true; hit.type = ParticleSystemCollisionType.World; hit.mode = ParticleSystemCollisionMode.Collision3D; hit.quality = ParticleSystemCollisionQuality.High;
                hit.collidesWith = Ground(); hit.enableDynamicColliders = false; hit.dampen = new ParticleSystem.MinMaxCurve(.35f, .6f); hit.bounce = new ParticleSystem.MinMaxCurve(.1f, .3f); hit.radiusScale = 1.6f; hit.lifetimeLoss = 0; hit.maxCollisionShapes = 64;
                var spin = ps.rotationBySpeed; spin.enabled = true; spin.separateAxes = true; spin.range = new Vector2(0, 2.5f);
                var down = new AnimationCurve(new Keyframe(0, 0), new Keyframe(1, -1)); var up = new AnimationCurve(new Keyframe(0, 0), new Keyframe(1, 1));
                spin.x = new ParticleSystem.MinMaxCurve(11, down, up); spin.y = new ParticleSystem.MinMaxCurve(7, down, up); spin.z = new ParticleSystem.MinMaxCurve(11, down, up);
                return ps;
            }
            clods = Lumps("Snow clods", root, 220);
            Grow(clods, new AnimationCurve(new Keyframe(0, 1), new Keyframe(.72f, .95f), new Keyframe(1, .2f)));
            // As a clod crumbles, a few crumbs off it.
            crumbs = Lumps("Snow crumbs", clods.transform, 320);
            {
                var main = crumbs.main; main.startLifetime = new ParticleSystem.MinMaxCurve(.35f, .8f); main.startSpeed = new ParticleSystem.MinMaxCurve(.3f, 1.1f); main.startSize = new ParticleSystem.MinMaxCurve(.012f, .03f);
                main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0, 6.28f);
                var shape = crumbs.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Hemisphere; shape.radius = .03f; shape.rotation = new Vector3(-90, 0, 0);
                var emission = crumbs.emission; emission.enabled = true; emission.rateOverTime = 0; emission.SetBursts(new[] { new ParticleSystem.Burst(0, 2, 4) });
                Grow(crumbs, new AnimationCurve(new Keyframe(0, 1), new Keyframe(.6f, .9f), new Keyframe(1, 0)));
                var sub = clods.subEmitters; sub.enabled = true; sub.AddSubEmitter(crumbs, ParticleSystemSubEmitterType.Death, ParticleSystemSubEmitterProperties.InheritNothing);
            }
            // The dusting left lying, flat on the ground, fading: a square facing up, turned about (a flat billboard
            // was lit from underneath).
            lying = System("Snow lying", root, 64, Paint("Snow lying", patch, true, 3001), ParticleSystemRenderMode.Mesh);
            { var drawn = lying.GetComponent<ParticleSystemRenderer>(); drawn.mesh = Flat(owned); drawn.alignment = ParticleSystemRenderSpace.World; var main = lying.main; main.startRotation3D = true; }
            Fade(lying, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(.95f, .03f), new GradientAlphaKey(.8f, .6f), new GradientAlphaKey(0, 1) });
            Grow(lying, new AnimationCurve(new Keyframe(0, .6f), new Keyframe(.05f, 1), new Keyframe(1, 1.06f)));
                        emit = new ParticleSystem.EmitParams();
            Look = "powder " + (litPowder ? "lit (" + lit.name + ")" : "plain (" + plain.name + ")") + ", clods of " + snow.name + " (" + snow.shader.name + ")";
        }

        static Mesh Flat(List<UnityEngine.Object> owned)
        {
            var mesh = new Mesh { name = "Snow lying" }; owned.Add(mesh);
            mesh.SetVertices(new List<Vector3> { new Vector3(-.5f, 0, -.5f), new Vector3(-.5f, 0, .5f), new Vector3(.5f, 0, .5f), new Vector3(.5f, 0, -.5f) });
            mesh.SetNormals(new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            mesh.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0); mesh.RecalculateBounds(); return mesh;
        }

        static Texture2D Texture(string name, int size, List<UnityEngine.Object> owned, Func<float, float, float> alpha)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp }; owned.Add(t);
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) t.SetPixel(x, y, new Color(1, 1, 1, alpha((x + .5f) / size, (y + .5f) / size)));
            t.Apply(false, true); return t;
        }
        static float Hash(ref uint s) { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s & 0xFFFFFF) / 16777216f; }

        // A clod of packed snow: a ball once divided, pushed about so that no two are alike, flatter, with one side
        // where it broke off the lump cut flat; softly shaded like the lumps (faceted, it read as broken rock).
        static Mesh Clod(int seed, List<UnityEngine.Object> owned)
        {
            float t = (1 + Mathf.Sqrt(5)) / 2;
            var v = new List<Vector3> { new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0), new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t), new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1) };
            for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
            var f = new List<int> { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            var mid = new Dictionary<long, int>(); var next = new List<int>(f.Count * 4);
            int Mid(int a, int b) { long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a; if (mid.TryGetValue(key, out int at)) return at; v.Add(((v[a] + v[b]) * .5f).normalized); return mid[key] = v.Count - 1; }
            for (int i = 0; i < f.Count; i += 3) { int a = f[i], b = f[i + 1], c = f[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a); next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca }); }
            f = next;
            uint s = (uint)seed * 7919u + 1; var round = v.ToArray();
            var cut = new Vector3(Hash(ref s) - .5f, Hash(ref s) - .5f, Hash(ref s) - .5f).normalized;
            for (int i = 0; i < v.Count; i++)
            {
                var p = v[i] * (.86f + Hash(ref s) * .26f); float past = Vector3.Dot(p, cut) - .45f; if (past > 0) p -= cut * past;
                p.y *= .78f; p.x *= 1.08f; v[i] = p;
            }
            var points = new List<Vector3>(f.Count); var normals = new List<Vector3>(f.Count); var triangles = new List<int>(f.Count);
            for (int i = 0; i < f.Count; i += 3)
            {
                int a = f[i], b = f[i + 1], c = f[i + 2]; var flat = Vector3.Cross(v[b] - v[a], v[c] - v[a]).normalized;
                if (Vector3.Dot(flat, v[a] + v[b] + v[c]) < 0) { int swap = b; b = c; c = swap; flat = -flat; }
                foreach (int k in new[] { a, b, c }) { triangles.Add(points.Count); points.Add(v[k]); normals.Add(Vector3.Slerp(flat, round[k], .6f).normalized); }
            }
            var mesh = new Mesh { name = "Snow clod " + seed }; mesh.SetVertices(points); mesh.SetNormals(normals); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds(); owned.Add(mesh);
            return mesh;
        }

        static ParticleSystem System(string name, Transform parent, int max, Material paint, ParticleSystemRenderMode mode)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = max; main.startSpeed = 0; main.scalingMode = ParticleSystemScalingMode.Shape;
            // (Simulated out of sight too: a burst behind one is where it should be when one turns round.)
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = ps.emission; emission.enabled = false; var shape = ps.shape; shape.enabled = false;
            var drawn = go.GetComponent<ParticleSystemRenderer>(); drawn.sharedMaterial = paint; drawn.renderMode = mode; drawn.shadowCastingMode = ShadowCastingMode.Off; drawn.receiveShadows = false;
            drawn.reflectionProbeUsage = ReflectionProbeUsage.Off;
            ps.Play(); return ps;
        }
        static void Fade(ParticleSystem ps, GradientAlphaKey[] alpha)
        {
            var fade = ps.colorOverLifetime; fade.enabled = true; var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, alpha); fade.color = g;
        }
        static void Grow(ParticleSystem ps, AnimationCurve curve) { var grow = ps.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1, curve); }
        static void Drag(ParticleSystem ps, float drag) { var slow = ps.limitVelocityOverLifetime; slow.enabled = true; slow.limit = 60; slow.drag = drag; slow.multiplyDragByParticleSize = false; slow.multiplyDragByParticleVelocity = false; }
        static void Drift(ParticleSystem ps, float strength)
        {
            var air = ps.noise; air.enabled = true; air.strength = strength; air.frequency = .6f; air.scrollSpeed = .3f; air.quality = ParticleSystemNoiseQuality.Low; air.octaveCount = 1; air.damping = true;
        }

        // What snow lands on and lies on: what the game's things collide with, not things, players or triggers.
        int Ground()
        {
            if (ground != -1) return ground;
            int things = LayerMask.NameToLayer("PhysGrabObject"), mask = 0;
            for (int l = 0; l < 32; l++) if (things < 0 || !Physics.GetIgnoreLayerCollision(things, l)) mask |= 1 << l;
            foreach (var name in new[] { "PhysGrabObject", "Player", "PlayerOnlyCollision", "PlayerVisuals", "Enemy", "Ignore Raycast", "Triggers", "UI" }) { int l = LayerMask.NameToLayer(name); if (l >= 0) mask &= ~(1 << l); }
            return ground = mask;
        }
        // The ground under a point (nothing that moves), or null.
        // What a snowball hit (2.30): the nearest face round where it burst, along the way it came, down, or to the side.
        static readonly Vector3[] Ways = { Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back, Vector3.up };
        bool Hit(Vector3 at, float reach, Vector3 v, out Vector3 point, out Vector3 normal)
        {
            point = at; normal = Vector3.up; float best = float.MaxValue;
            for (int k = -1; k < Ways.Length; k++)
            {
                var way = k < 0 ? (v.sqrMagnitude > .01f ? v.normalized : Vector3.down) : Ways[k];
                var from = k < 0 ? at - way * reach : at; float far = k < 0 ? reach * 2 : reach;
                if (!Physics.Raycast(from, way, out var hit, far, Ground(), QueryTriggerInteraction.Ignore)) continue;
                float d = k < 0 ? Mathf.Abs(hit.distance - reach) : hit.distance;
                if (d < best) { best = d; point = hit.point; normal = hit.normal; }
            }
            return best < float.MaxValue;
        }
        bool Under(Vector3 at, float down, out Vector3 point, out Vector3 normal)
        {
            point = at; normal = Vector3.up; float best = float.MaxValue;
            int n = Physics.RaycastNonAlloc(at + Vector3.up * .25f, Vector3.down, hits, down + .25f, Ground(), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (!hits[i].collider.attachedRigidbody && hits[i].distance < best) { best = hits[i].distance; point = hits[i].point; normal = hits[i].normal; }
            return best < float.MaxValue;
        }

        // Its chance, the same on every client: from the server's number for the burst.
        void Seed(int n, float size) { chance = (uint)n * 2654435761u ^ (uint)Mathf.RoundToInt(size * 1000) * 40503u ^ 0x9E3779B9u; if (chance == 0) chance = 1; R(); R(); }
        float R() => Hash(ref chance);
        float R(float a, float b) => a + (b - a) * R();
        uint Seed32() { R(); return chance; }
        Vector3 Round() { float z = R(-1, 1), a = R(0, 6.2832f), r = Mathf.Sqrt(1 - z * z); return new Vector3(r * Mathf.Cos(a), z, r * Mathf.Sin(a)); }

        /// A lump of `size` (its radius) broken at `at` (`level` 1 to 3: light, medium, heavy), going `velocity`; level 0 is a
        /// puff, snow knocked about without a lump broken (a snowman falling to lumps): powder and crumbs only. `icy`: on the
        /// pond, whose ice is drawn 3 cm over the ground the clods come to rest on (Grounds.Pond): none so small it sinks from sight.
        /// `pieces`: how many real lumps it broke into (crumbs then, no clods).
        /// Every burst, where and how big and going how fast (2.25: the market stall answers what lands on it, StallDressing).
        internal static event Action<Vector3, float, Vector3> Struck;
        /// A blow that is not a snow burst (2.25 int: a firecracker's bang, FestivePetards): the same listeners feel it —
        /// the stall's roof snow and hanging things, the signs on chains, the snow caps and icicles.
        internal static void Strike(Vector3 at, float size, Vector3 velocity)
        {
            try { Struck?.Invoke(at, size, velocity); } catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Snow burst listener: " + e.Message); }
        }
        internal bool Burst(int n, Vector3 at, float size, int level, Vector3 velocity, bool icy = false, int pieces = 0)
        {
            try { Struck?.Invoke(at, size, velocity); } catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Snow burst listener: " + e.Message); }
            if (!powder) return false;
            Seed(n, size);
            // Many at once (a snowman's lumps, a fight): the cap is the systems' own, but each the lighter beyond four.
            float now = Time.unscaledTime; int busy = 0; for (int i = 0; i < recent.Length; i++) if (now - recent[i] < 1.2f) busy++;
            recent[recentAt++ % recent.Length] = now; float share = busy >= 6 ? .35f : busy >= 4 ? .65f : 1;
            float big = Mathf.InverseLerp(.10f, .55f, size), weight = level == 0 ? .45f : level == 3 ? 1.15f : level == 2 ? 1 : .85f;
            var flat = new Vector3(velocity.x, 0, velocity.z); if (flat.magnitude > 4) flat = flat.normalized * 4; var drift = flat * .3f;
            bool grounded = Under(at, size + 1.2f, out var floor, out var up);
            LastGround = grounded ? (at.y - floor.y).ToString("F2") + " m below, facing " + up.y.ToString("F2") + " up" : "nothing under it";
            float tint = litPowder ? 1 : .62f;

            // The powder: a puff where it burst, more and wider the bigger; for a heavy one a skirt of it along the ground.
            int puffs = Mathf.RoundToInt(Mathf.Lerp(11, 52, big) * weight * share);
            emit = new ParticleSystem.EmitParams();
            for (int i = 0; i < puffs; i++)
            {
                var way = Round(); way.y = way.y * .6f + .3f;
                emit.position = at + way * size * R(.1f, .75f) - Vector3.up * size * .25f;
                emit.velocity = way.normalized * (1.1f + 2.4f * big) * R(.3f, 1.1f) + drift * .4f + Vector3.up * R(.1f, .45f);
                emit.startSize = size * R(.9f, 1.8f) + .06f; emit.startLifetime = R(.7f, 1.2f) + big * R(.5f, 1.5f);
                emit.rotation = R(0, 360); emit.startColor = new Color(.93f * tint, .96f * tint, tint, R(.6f, .95f)); emit.randomSeed = Seed32();
                powder.Emit(emit, 1);
            }
            if (grounded && level >= 2 && big > .3f)
            {
                int skirt = Mathf.RoundToInt(14 * big * share);
                for (int i = 0; i < skirt; i++)
                {
                    float a = (i + R()) / Mathf.Max(1, skirt) * 6.2832f; var way = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    emit.position = floor + way * size * .7f + Vector3.up * .08f; emit.velocity = way * R(1.6f, 3.2f) * (.6f + big) + Vector3.up * R(.1f, .35f) + drift * .3f;
                    emit.startSize = R(.22f, .4f) * (.6f + big); emit.startLifetime = R(.9f, 1.8f); emit.rotation = R(0, 360);
                    emit.startColor = new Color(.93f * tint, .96f * tint, tint, R(.4f, .7f)); emit.randomSeed = Seed32();
                    powder.Emit(emit, 1);
                }
            }
            // Glints in it.
            int glinting = Mathf.RoundToInt(Mathf.Lerp(4, 26, big) * weight * share);
            emit = new ParticleSystem.EmitParams();
            for (int i = 0; i < glinting; i++)
            {
                var way = Round(); way.y = Mathf.Abs(way.y) * .7f + .1f;
                emit.position = at + way * size * R(.2f, 1.3f); emit.velocity = way * R(.3f, 1.4f) * (.7f + big) + drift * .3f;
                emit.startSize = R(.012f, .03f); emit.startLifetime = R(.8f, 2.2f); emit.startColor = new Color(.86f, .92f, 1f, R(.7f, 1f)); emit.randomSeed = Seed32();
                glints.Emit(emit, 1);
            }
            // A powder-only impact has no physical fragments. Keep the powder
            // and glints above, without meshes that look like new grabbable snow.
            // (The splat on what it struck is laid by the server's word of it: Splat, below.)
            if (level > 0 && pieces == 0 && NativeCabaretClient.Implements("snow_impact")) return true;
            // (2.30, RED: «сделай чтобы снежки полностью разбивались») A snowball shatters: its own snow in chunks of a few
            // centimetres thrown off what it hit, out of it and on along it the way the ball came (a ball that skims a wall
            // sprays along the wall), that fall, tumble and melt away within a second or two; and a splat of it left on what
            // it hit, flat on it whatever way that faces (a wall, the floor, the ice), fading in two or three seconds. On
            // somebody (no collider of theirs here) the chunks fly on the ball's way (SnowHits adds its own splash).
            if (size < .17f && pieces == 0)
            {
                bool struck = Hit(at, size + .35f, velocity, out var on, out var face);
                var v = velocity.sqrMagnitude > .01f ? velocity : -face; float pace = Mathf.Clamp(v.magnitude, 2, 14);
                var along = struck ? v - face * Vector3.Dot(v, face) : Vector3.zero; if (along.magnitude > 1) along.Normalize(); else along = Vector3.zero;
                // (v2, after the frames: 2-4 cm crumbs read as dots at 3 m) The ball breaks in two or three big pieces (half to a
                // third of it) and a dozen fist-sized chunks, the snow's own lit material; a spray of powder off the face along
                // the way it glances off (the ball's way mirrored in the face), and a puff where it struck.
                int chunks = Mathf.RoundToInt((level == 0 ? 12 : 16 + 2 * level) * share);
                var off = struck ? Vector3.Reflect(v.normalized, face) : -v.normalized; off = (off + face * .6f).normalized;
                emit = new ParticleSystem.EmitParams();
                for (int i = 0; i < chunks; i++)
                {
                    bool large = i < 3;
                    var way = struck ? off * R(.5f, 1.1f) + along * R(0, .8f) + Round() * (large ? .35f : .6f) : v.normalized * R(.3f, .9f) + Round() * .7f + Vector3.up * .3f;
                    way.Normalize(); float piece = large ? R(.8f, 1.1f) : R(.35f, .6f);
                    emit.position = (struck ? on + face * (size * .6f) : at) + Round() * size * .3f;
                    emit.velocity = way * (pace * R(.12f, .3f) + .6f) * (large ? .7f : 1.1f) + Vector3.up * R(.3f, 1.2f);
                    emit.startSize = size * 2 * piece; emit.rotation3D = new Vector3(R(0, 360), R(0, 360), R(0, 360));
                    emit.startLifetime = large ? R(1.4f, 2.0f) : R(.9f, 1.6f); emit.randomSeed = Seed32(); emit.meshIndex = (int)(R() * clodShapes.Length) % clodShapes.Length;
                    clods.Emit(emit, 1);
                }
                emit = new ParticleSystem.EmitParams();
                int sprays = Mathf.RoundToInt(16 * share);
                for (int i = 0; i < sprays; i++)
                {
                    var way = (off * R(.6f, 1.2f) + Round() * .5f).normalized;
                    emit.position = (struck ? on + face * .05f : at) + Round() * size * .4f;
                    emit.velocity = way * R(1.2f, 3.4f) * (.5f + pace / 14f) + Vector3.up * R(.1f, .5f);
                    emit.startSize = R(.18f, .4f); emit.startLifetime = R(.6f, 1.3f); emit.rotation = R(0, 360);
                    emit.startColor = new Color(.95f * tint, .97f * tint, tint, R(.75f, 1)); emit.randomSeed = Seed32();
                    powder.Emit(emit, 1);
                }
                if (struck)
                {
                    emit = new ParticleSystem.EmitParams();
                    emit.position = on + face * .015f; emit.velocity = Vector3.zero;
                    emit.rotation3D = (Quaternion.FromToRotation(Vector3.up, face) * Quaternion.Euler(0, R(0, 360), 0)).eulerAngles;
                    emit.startSize = size * R(4.2f, 5.2f) + .1f; emit.startLifetime = R(3.5f, 4.5f);
                    emit.startColor = new Color(.95f * tint, .97f * tint, tint, 1); emit.randomSeed = Seed32();
                    lying.Emit(emit, 1);
                }
                LastGround = struck ? "struck a face " + face.ToString("F2") + " " + (at - on).magnitude.ToString("F2") + " m off, " + chunks + " chunks" : "struck nothing (a person or the air), " + chunks + " chunks";
                return true;
            }
            // The clods, flung out and up from where it burst, a little on the way it went; crumbs only, fewer, round the
            // real pieces of one the server broke into lumps.
            bool crumbs = pieces > 0 && level > 0;
            int flung = level == 0 ? Mathf.RoundToInt(Mathf.Lerp(2, 5, big)) : Mathf.RoundToInt(Mathf.Lerp(4, 24, big) * weight * share * (crumbs ? .6f : 1));
            emit = new ParticleSystem.EmitParams();
            for (int i = 0; i < flung; i++)
            {
                var way = Round(); way.y = Mathf.Abs(way.y) * .75f + .2f; way.Normalize();
                // The first few of a big one are big pieces, the rest small; crumbs no bigger than a few centimetres.
                float piece = crumbs ? R(.05f, .1f) * Mathf.Min(1, .3f / size) : i < 3 && big > .35f && level > 0 ? R(.26f, .4f) : R(.08f, .2f + .1f * big);
                emit.position = at + way * size * R(.15f, .65f);
                emit.velocity = way * (1.3f + 2.6f * big) * R(.45f, 1.1f) * (level == 0 ? .5f : 1) * (1.15f - piece) + drift;
                emit.startSize = Mathf.Max(icy ? .04f : .012f, size * piece); emit.rotation3D = new Vector3(R(0, 360), R(0, 360), R(0, 360));
                emit.startLifetime = level == 0 ? R(.6f, 1.1f) : R(.8f, 1.4f) + big * R(1.2f, 3.6f); emit.randomSeed = Seed32(); emit.meshIndex = (int)(R() * clodShapes.Length) % clodShapes.Length;
                clods.Emit(emit, 1);
            }
            // A dusting left lying where it burst, for a few seconds.
            if (grounded && level > 0 && up.y > .6f)
            {
                int patches = big > .45f ? 2 : 1;
                emit = new ParticleSystem.EmitParams();
                for (int i = 0; i < patches; i++)
                {
                    var off = new Vector3(R(-1, 1), 0, R(-1, 1)) * size * .35f * i;
                    // (Over what stands on the ground: the pond's ice is drawn 3 cm over the field it lies in, Grounds.Pond.)
                    emit.position = floor + off + up * .05f; emit.velocity = Vector3.zero; emit.rotation3D = new Vector3(0, R(0, 360), 0);
                    emit.startSize = size * R(2.6f, 3.4f) * (i == 0 ? 1 : .7f) + .12f; emit.startLifetime = Mathf.Lerp(4.5f, 8f, big) * R(.9f, 1.1f);
                    emit.startColor = new Color(.95f * tint, .97f * tint, tint, 1); emit.randomSeed = Seed32();
                    lying.Emit(emit, 1);
                }
            }
            return true;
        }

        /// The splat left where a thrown ball struck: 2.30's, gone since 2.34.1 with the chunks beside it, though only those
        /// looked like snow to take up. Made at the first one, so that the hall is built no slower for it.
        internal void Splat(Vector3 at, float size, Vector3 velocity, Func<Vector3, bool> icy)
        {
            if (!lying) return;
            if (!splats) splats = SnowSplats.Make(powder.transform.parent, packed, lying.GetComponent<ParticleSystemRenderer>().sharedMaterial, bounced, Ground(), icy);
            splats.Lay(at, size, velocity);
        }

        /// A ball that hit somebody (2.25, SnowHits): on top of its burst crumbs that fly on the way the ball went (they carry a share of its pace), glints in it.
        internal void Splash(Vector3 at, Vector3 velocity, float size)
        {
            if (!powder) return;
            Seed(Mathf.RoundToInt(at.x * 97 + at.z * 31), size); float tint = litPowder ? 1 : .62f;
            var on = velocity.sqrMagnitude > 1 ? velocity : Vector3.zero; if (on.magnitude > 14) on = on.normalized * 14;
            // (No more lit powder than the burst's own: under the night's light it reads as smoke. The white is SnowHits' flakes.)
            emit = new ParticleSystem.EmitParams();
            for (int i = 0; i < 16; i++)
            {
                var way = Round(); way.y = Mathf.Abs(way.y) * .6f + .2f;
                emit.position = at + way * size * R(.1f, .6f); emit.velocity = on * R(.2f, .45f) + way * R(.8f, 2.4f) + Vector3.up * R(.3f, 1.2f);
                emit.startSize = R(.02f, .05f); emit.rotation3D = new Vector3(R(0, 360), R(0, 360), R(0, 360)); emit.startLifetime = R(.5f, 1.1f);
                emit.randomSeed = Seed32(); emit.meshIndex = (int)(R() * clodShapes.Length) % clodShapes.Length;
                crumbs.Emit(emit, 1);
            }
            emit = new ParticleSystem.EmitParams();
            for (int i = 0; i < 10; i++)
            {
                var way = Round(); emit.position = at + way * size * R(.2f, 1f); emit.velocity = way * R(.4f, 1.4f) + on * .1f;
                emit.startSize = R(.015f, .035f); emit.startLifetime = R(.6f, 1.6f); emit.startColor = new Color(.88f, .94f, 1f, 1); emit.randomSeed = Seed32();
                glints.Emit(emit, 1);
            }
        }

        /// Snow left on somebody it broke over: a dusting off the shoulders and head, crumbs falling off.
        internal void Dust(Transform who, int n, int actor)
        {
            if (!powder || !who) return;
            Seed(n * 31 + actor, .5f); float tint = litPowder ? 1 : .62f;
            var at = who.position;
            emit = new ParticleSystem.EmitParams();
            for (int i = 0; i < 12; i++)
            {
                var side = new Vector3(R(-1, 1), 0, R(-1, 1)) * .22f;
                emit.position = at + side + Vector3.up * R(1.05f, 1.65f); emit.velocity = side * R(.5f, 1.5f) + Vector3.down * R(.1f, .5f);
                emit.startSize = R(.12f, .26f); emit.startLifetime = R(.7f, 1.4f); emit.rotation = R(0, 360);
                emit.startColor = new Color(.93f * tint, .96f * tint, tint, R(.45f, .75f)); emit.randomSeed = Seed32();
                powder.Emit(emit, 1);
            }
            emit = new ParticleSystem.EmitParams();
            for (int i = 0; i < 7; i++)
            {
                var side = new Vector3(R(-1, 1), 0, R(-1, 1)) * .2f;
                emit.position = at + side + Vector3.up * R(1.2f, 1.6f); emit.velocity = side * R(.5f, 2f) + Vector3.up * R(0, .6f);
                emit.startSize = R(.015f, .035f); emit.rotation3D = new Vector3(R(0, 360), R(0, 360), R(0, 360)); emit.startLifetime = R(.5f, .9f);
                emit.randomSeed = Seed32(); emit.meshIndex = (int)(R() * clodShapes.Length) % clodShapes.Length;
                crumbs.Emit(emit, 1);
            }
        }

        /// The game's own snow under foot and under a thing dropped in it (its Materials preset for snow): the impact of
        /// the level and the crunch of a step in it. False when the game has no snow sounds.
        internal bool Sound(Vector3 at, int level, out string played)
        {
            played = "";
            try
            {
                if (!soundsLooked && Materials.Instance && Materials.Instance.MaterialList != null)
                {
                    soundsLooked = true; foreach (var preset in Materials.Instance.MaterialList) if (preset && preset.Type == Materials.Type.Snow) { snowSounds = preset; break; }
                    Debug.Log("[Starlight Cabaret] Snow: bursts sound as the game's " + (snowSounds ? "snow (" + snowSounds.name + ")" : "nothing (no snow among its materials): the thud only"));
                }
                if (!snowSounds) return false;
                var hit = level >= 3 ? snowSounds.ImpactHeavy : level == 2 ? snowSounds.ImpactMedium : snowSounds.ImpactLight;
                var crunch = level >= 3 ? snowSounds.FootstepHeavy : level == 2 ? snowSounds.FootstepMedium : snowSounds.FootstepLight;
                bool any = false;
                foreach (var sound in new[] { hit, crunch })
                {
                    if (sound == null || sound.Sounds == null || sound.Sounds.Length == 0) continue;
                    var voice = sound.Play(at, level >= 3 ? 1.2f : 1); if (!voice) continue;
                    any = true; played += (played.Length > 0 ? ", " : "") + (voice.clip ? voice.clip.name : "?");
                }
                return any;
            }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Snow: burst sound failed: " + e.GetType().Name + " " + e.Message); return false; }
        }
    }

}
