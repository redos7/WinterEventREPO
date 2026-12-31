using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // 2.25, the stall's second pass: what is in it and what it does when something physical happens to it.
    // The goods, the samovar, the cash box, the wreaths, the lantern hung inside, the mugs on their hooks and the
    // gingerbread on its cord are generated models (Meshy, Authoring/stall225/build_props.py -> MarketStallProps.glb: one
    // atlas, one material). The shelves' stock of each festive kind goes when that kind is sold out, as the counter's display does.
    // Six things are the server's props (Server/data/props.json, kinds stall_*: the hand bell, the cocoa tin, two mugs, two
    // logs): picked up, shaken, thrown like any prop, back in their places half a minute after they were left (tidy.rs);
    // they are drawn here with the stall's models. The bell rings from its own motion, so everybody hears what everybody sees.
    // Apart from the cat, what moves, rings and falls answers a physical cause everybody sees the same, a snowball or a
    // lump bursting on it (SnowBurst.Struck), a prop thrown into it, a player running into the counter, or a sale (the world).
    // Hanging things are damped pendulums kicked by those causes and by a slow wind; the steam leans with the same wind.
    internal sealed class StallDressing : MonoBehaviour
    {
        internal static StallDressing Instance { get; private set; }
        /// For the checks: what the stall answered and how (cause:reaction counts).
        internal static readonly Dictionary<string, int> Seen = new Dictionary<string, int>();
        internal static string Report => string.Join(", ", Seen.OrderBy(k => k.Key).Select(k => k.Key + " " + k.Value));
        static void Count(string what) { Seen.TryGetValue(what, out int n); Seen[what] = n + 1; }

        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        StaticGltf source; Material paint; MeshRenderer body; FestiveShop shop;
        GameObject detail; readonly GameObject[] kinds = new GameObject[4]; bool[] kindShown = { true, true, true, true };
        readonly Dictionary<string, Mesh> models = new Dictionary<string, Mesh>();
        readonly Dictionary<int, Transform> claimed = new Dictionary<int, Transform>();
        int bellProp = -1; Transform bellRoot, bellModel; Quaternion bellLast; Vector3 bellLastAt, bellLastVelocity; float bellRungAt = -10, bellWobble;
        Swing lantern, mugs, cord, chime; readonly List<Swing> swings = new List<Swing>();
        StallCat cat; float nextPeople;
        internal static void ReceiveCat(JToken festive, ulong tick)
        {
            if (Instance && (festive as JObject)?["cat"] is JObject snapshot)
                Instance.cat?.Receive(snapshot,tick);
        }
        AudioSource catSounds;
        AudioSource foley, purr; AudioClip bellClip, coinClip, paperClip, lidClip, icicleClip, slideClip, chimeClip, purrClip;
        readonly float[] sounded = new float[6]; int soundedAt;
        ParticleSystem confetti, shards, clumps, glints, frost;
        readonly Vector3[][] tips = new Vector3[4][];
        readonly TMPro.TextMeshPro[] tags = new TMPro.TextMeshPro[4];
        readonly int[] tagPrices = new int[4];
        readonly Transform[] icicles = new Transform[4]; readonly float[] icicleGone = { -1, -1, -1, -1 }; Vector3[] icicleScale = new Vector3[4];
        Vector3 samovarLid; ParticleSystem steamFx; float nextGlint, nextClaim, nextCull, seed, lastSaleAt = -1000; bool culled, firstSale = true;
        Vector3[] propLast = new Vector3[0], propVelocity = new Vector3[0]; bool[] propNear = new bool[0];
        readonly Dictionary<int, (Vector3 at, Vector3 velocity, bool near, float peak, bool spent)> walkers = new Dictionary<int, (Vector3, Vector3, bool, float, bool)>();
        readonly Transform[,] wobbling = new Transform[2, 4]; readonly Quaternion[,] wobbleRest = new Quaternion[2, 4]; float wobble, wobbleAt;

        sealed class Swing
        {
            internal Transform T; internal bool OnRail; internal Quaternion Rest; internal Vector2 Angle, Speed; internal float Pace, Damping, Reach, Mass = 1, HitAt = -10;
            internal void Kick(Vector3 worldPush, float amount)
            {
                var local = T.parent.InverseTransformDirection(worldPush); local.y = 0;
                if (local.sqrMagnitude < 1e-6f) local = new Vector3(UnityEngine.Random.value - .5f, 0, UnityEngine.Random.value - .5f);
                local.Normalize(); Speed += new Vector2(local.z, -local.x) * amount / Mass;
            }
            internal void Step(float dt, Vector2 windPush)
            {
                for (int i = 0; i < 2; i++)
                {
                    var acc = -Pace * Pace * Angle - 2 * Damping * Pace * Speed + windPush;
                    Speed += acc * dt * .5f; Angle += Speed * dt * .5f;
                }
                Angle = Vector2.ClampMagnitude(Angle, Reach);
                T.localRotation = Rest * Quaternion.Euler(Angle.x, 0, OnRail ? 0 : Angle.y);
            }
        }

        internal System.Collections.IEnumerator Setup(Texture2D star)
        {
            Instance = this; seed = UnityEngine.Random.value * 10; body = GetComponent<MeshRenderer>(); shop = GetComponentInParent<FestiveShop>();
            source = new StaticGltf("Grounds.MarketStallProps.glb"); var doc = source.Document;
            var primitive = doc["meshes"][0]["primitives"][0];
            var pbr = doc["materials"][(int)primitive["material"]]["pbrMetallicRoughness"];
            var image = doc["images"][(int)doc["textures"][(int)pbr["baseColorTexture"]["index"]]["source"]];
            // The atlas is compressed (DXT1, 2.7 MB with its mip chain instead of 21 MB): it is goods seen across a counter.
            var map = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "Stall props", filterMode = FilterMode.Trilinear, anisoLevel = 2, wrapMode = TextureWrapMode.Clamp }; owned.Add(map);
            if (!WorkerTexture.Load(map, source, image, "stallprops", true))
            {
                if (!HallPictures.Load(map, source.ImageBytes(image), false)) throw new InvalidDataException("Invalid stall props atlas");
                map.Compress(true); map.Apply(true, true);
            }
            paint = new Material(WardrobeModels.LitShader()) { name = "Stall props" }; owned.Add(paint);
            if (paint.HasProperty("_MainTex")) paint.SetTexture("_MainTex", map); if (paint.HasProperty("_BaseMap")) paint.SetTexture("_BaseMap", map);
            StallFinishes.Apply(source, primitive, paint, owned);
            // 2.25 pass 3: the generated goods' colours are dark (used texels median sRGB .26), and at night their half-glossy finish
            // mirrors a black sky: a little more paint and less gloss, so tins, jars and buns read as colours at the counter.
            var lift = new Color(1.32f, 1.28f, 1.24f, 1f); if (paint.HasProperty("_Color")) paint.SetColor("_Color", lift); if (paint.HasProperty("_BaseColor")) paint.SetColor("_BaseColor", lift);
            if (paint.HasProperty("_GlossMapScale")) paint.SetFloat("_GlossMapScale", .65f);
            // Lit by the stall's own lamps, which the game draws only near them: the goods keep a warm glow of their own
            // (the estate's night fill, warmer and stronger here), so the shelves read from across the yard.
            if (paint.HasProperty("_EmissionColor")) { if (paint.HasProperty("_EmissionMap")) paint.SetTexture("_EmissionMap", map); paint.SetColor("_EmissionColor", new Color(.30f, .21f, .13f) * NightLevels.Glow * 4.4f); paint.EnableKeyword("_EMISSION"); paint.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            yield return null;
            detail = new GameObject("Stall goods"); detail.transform.SetParent(transform, false);
            Part("StallProps", detail.transform, true);
            for (int k = 0; k < 4; k++) { var r = Part("shelf_kind_" + k, detail.transform, false); if (r) kinds[k] = r.gameObject; }
            lantern = Hang("prop_lantern", 2.6f, .12f, 14f, 1.2f); mugs = Hang("hang_mugs", 3.4f, .10f, 10f, 2.5f); cord = Hang("hang_cord", 2.0f, .09f, 9f, 1.5f);
            yield return null;
            // (2.34.41) The cat's rig is one method of sixteen thousand instructions: compiled on a worker now, not (0.1 s)
            // in the first frame that sees the cat. Its type is set up here first.
            global::System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(StallCatRig).TypeHandle);
            HallWork.Post(HallWork.Early, () => { foreach (var m in typeof(StallCatRig).GetMethods(global::System.Reflection.BindingFlags.Instance | global::System.Reflection.BindingFlags.NonPublic | global::System.Reflection.BindingFlags.DeclaredOnly)) if (m.Name == "Animate") m.MethodHandle.GetFunctionPointer(); });
            try { cat = new StallCat(detail.transform, owned); }
            catch (Exception e)
            {
                Debug.LogWarning("[Starlight Cabaret] Cat rig unavailable: " + e.Message);
                var resting = Part("prop_cat", detail.transform, true);
                if (resting) resting.transform.localRotation = Quaternion.Euler(0, 160, 0);
            }
            yield return null;
            foreach (var name in new[] { "phys_bell", "phys_mug", "phys_cocoa", "phys_log" }) { var m = KitNodes.Mesh(source, name); if (m) { owned.Add(m); models[name] = m; } }
            samovarLid = KitNodes.At(source, "samovar_lid") ?? new Vector3(-.98f, 1.25f, -.80f);
            steamFx = transform.Find("Samovar steam")?.GetComponent<ParticleSystem>();
            if (steamFx) { var force = steamFx.forceOverLifetime; force.enabled = true; force.space = ParticleSystemSimulationSpace.World; }
            yield return null;
            Chime(); yield return null;
            Icicles(); Sounds(); yield return null;
            Effects(star); yield return null;
            Spill(); Windows(); yield return null;
            Tags(); yield return null;
            RefreshTags();
            yield return null;
            SnowBurst.Struck += OnBurst;
            Debug.Log("[Starlight Cabaret] Stall goods: " + models.Count + " prop models, kinds " + kinds.Count(k => k) + ", swings " + swings.Count + ", icicles " + icicles.Count(i => i) + ", sounds " + (bellClip && purrClip));
        }
        void OnDestroy() { SnowBurst.Struck -= OnBurst; if (Instance == this) Instance = null; foreach (var o in owned) if (o) Destroy(o); owned.Clear(); }

        MeshRenderer Part(string node, Transform parent, bool shadows)
        {
            var mesh = KitNodes.Mesh(source, node); if (!mesh) return null; owned.Add(mesh);
            var go = new GameObject("Stall " + node); go.transform.SetParent(parent, false); go.transform.localPosition = KitNodes.At(source, node) ?? Vector3.zero;
            go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = paint;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off; r.receiveShadows = true; r.enabled = !body || body.enabled;
            return r;
        }
        Swing Hang(string node, float pace, float damping, float reach, float mass)
        {
            var r = Part(node, detail.transform, false); if (!r) return null;
            var s = new Swing { T = r.transform, OnRail = node == "hang_cord" || node == "hang_mugs", Rest = r.transform.localRotation, Pace = pace, Damping = damping, Reach = reach, Mass = mass }; swings.Add(s); return s;
        }
        // A small brass wind chime under the canopy's right corner: five tubes on a wooden disc (made here, ~200 triangles).
        void Chime()
        {
            var verts = new List<Vector3>(); var tris = new List<int>();
            void Tube(Vector3 top, float length, float r)
            {
                int b = verts.Count;
                for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3; var o = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r); verts.Add(top + o); verts.Add(top + o + Vector3.down * length); }
                for (int i = 0; i < 6; i++) { int j = (i + 1) % 6; tris.AddRange(new[] { b + 2 * i, b + 2 * j, b + 2 * i + 1, b + 2 * j, b + 2 * j + 1, b + 2 * i + 1 }); }
            }
            Tube(Vector3.zero, .012f, .05f);
            for (int i = 0; i < 5; i++) { float a = i * Mathf.PI * 2 / 5; Tube(new Vector3(Mathf.Cos(a) * .035f, -.06f, Mathf.Sin(a) * .035f), .14f + .03f * i, .0055f); Tube(new Vector3(Mathf.Cos(a) * .035f, 0, Mathf.Sin(a) * .035f), .06f, .0008f); }
            var mesh = new Mesh { name = "Stall wind chime" }; mesh.SetVertices(verts); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); owned.Add(mesh);
            var brass = new Material(WardrobeModels.LitShader()) { name = "Stall chime brass", color = new Color(.78f, .58f, .28f) }; owned.Add(brass);
            if (brass.HasProperty("_BaseColor")) brass.SetColor("_BaseColor", brass.color); if (brass.HasProperty("_Metallic")) brass.SetFloat("_Metallic", .85f);
            if (brass.HasProperty("_Glossiness")) brass.SetFloat("_Glossiness", .55f); if (brass.HasProperty("_Smoothness")) brass.SetFloat("_Smoothness", .55f);
            var go = new GameObject("Stall wind chime"); go.transform.SetParent(detail.transform, false); go.transform.localPosition = new Vector3(1.30f, 1.84f, -1.47f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = brass; r.shadowCastingMode = ShadowCastingMode.Off; r.enabled = !body || body.enabled;
            chime = new Swing { T = go.transform, Rest = Quaternion.identity, Pace = 4.2f, Damping = .08f, Reach = 18f, Mass = .6f }; swings.Add(chime);
        }
        void Icicles()
        {
            var stall = new StaticGltf("Grounds.MarketStall.glb");
            var ice = new Material(WardrobeModels.LitShader()) { name = "Stall icicles", color = new Color(.80f, .90f, 1f) }; owned.Add(ice);
            if (ice.HasProperty("_BaseColor")) ice.SetColor("_BaseColor", ice.color);
            if (ice.HasProperty("_Glossiness")) ice.SetFloat("_Glossiness", .85f); if (ice.HasProperty("_Smoothness")) ice.SetFloat("_Smoothness", .85f);
            if (ice.HasProperty("_EmissionColor")) { ice.SetColor("_EmissionColor", new Color(.20f, .26f, .34f) * NightLevels.Glow * 2f); ice.EnableKeyword("_EMISSION"); }
            for (int g = 0; g < 4; g++)
            {
                var mesh = KitNodes.Mesh(stall, "stall_icicles_" + g); if (!mesh) continue; owned.Add(mesh);
                var go = new GameObject("Stall icicles " + g); go.transform.SetParent(transform, false); go.transform.localPosition = KitNodes.At(stall, "stall_icicles_" + g) ?? Vector3.zero;
                go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = ice; r.shadowCastingMode = ShadowCastingMode.Off; r.enabled = !body || body.enabled;
                if (KitNodes.Extra(stall, "stall_icicles_" + g, "tips") is JArray points)
                    tips[g] = points.Select(p => new Vector3((float)p[0], (float)p[1], (float)p[2])).ToArray();
                icicles[g] = go.transform; icicleScale[g] = go.transform.localScale;
            }
        }
        AudioClip Clip(string name)
        {
            using var s = typeof(StallDressing).Assembly.GetManifestResourceStream("CabaretAudio." + name + ".wav"); if (s == null) return null;
            using var r = new BinaryReader(s); var clip = EventFoley.ReadPcm(r, name); if (clip) owned.Add(clip); return clip;
        }
        void Sounds()
        {
            bellClip = Clip("stall-bell-ring"); coinClip = Clip("stall-coin-clink"); paperClip = Clip("stall-paper-rustle"); lidClip = Clip("stall-lid-clink");
            icicleClip = Clip("stall-icicle-break"); slideClip = Clip("stall-snow-slide"); chimeClip = Clip("stall-chime"); purrClip = Clip("stall-cat-purr");
            foley = new GameObject("Stall foley").AddMapSound(); foley.transform.SetParent(transform, false); foley.playOnAwake = false;
            FestiveItemArt.ConfigureSound(foley); foley.minDistance = 1.5f; foley.maxDistance = 24;   // pass 3: was 16 (silent at 16 m); soft there now
            if (cat == null) return;
            catSounds = cat.Root.gameObject.AddMapSound();
            catSounds.playOnAwake = false;
            FestiveItemArt.ConfigureSound(catSounds);
            catSounds.maxDistance = 6;
            var sounds = (StallCatCues.Sound[])Enum.GetValues(typeof(StallCatCues.Sound));
            var clips = sounds.Select(sound => Clip(StallCatCues.Resource(sound))).ToArray();
            cat.Cues.Play = (sound, gain) =>
            {
                var clip = clips[(int)sound];
                if (clip && catSounds && catSounds.isActiveAndEnabled) catSounds.PlayOneShot(clip, gain);
            };
            purr = cat.Root.gameObject.AddMapSound();
            purr.playOnAwake = false; purr.clip = purrClip; purr.loop = true;
            FestiveItemArt.ConfigureSound(purr); purr.maxDistance = 4; purr.volume = 0;
        }
        internal AudioClip BellClip => bellClip;
        internal bool HasBell => bellRoot;
        internal Vector3 BellAt => bellRoot ? bellRoot.position : transform.position;
        /// One voice for the stall's foley, at most six sounds in two seconds whatever happens (sixty players and snowballs).
        bool Sound(AudioClip clip, Vector3 at, float volume)
        {
            if (!clip || !foley || (body && !body.enabled)) return false;
            float now = Time.unscaledTime; if (now - sounded[soundedAt % sounded.Length] < 2f) return false;
            sounded[soundedAt++ % sounded.Length] = now;
            foley.transform.position = at; foley.PlayOneShot(clip, Mathf.Clamp01(volume)); return true;
        }

        ParticleSystem System(string name, int max, Color colour, bool world = true, ParticleSystemRenderMode mode = ParticleSystemRenderMode.Billboard, Mesh mesh = null)
        {
            var shader = new[] { "Sprites/Default", "Particles/Standard Unlit", "Legacy Shaders/Particles/Alpha Blended" }.Select(Shader.Find).FirstOrDefault(s => s && s.isSupported);
            if (!shader) return null;
            var go = new GameObject(name); go.transform.SetParent(transform, false); var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local; main.maxParticles = max; main.loop = false; main.playOnAwake = false; main.startColor = colour;
            var emission = ps.emission; emission.enabled = false; var shape = ps.shape; shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>(); var m = new Material(shader) { name = name }; owned.Add(m); r.sharedMaterial = m; r.renderMode = mode; if (mesh) r.mesh = mesh;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.enabled = !body || body.enabled;
            ps.Play(); return ps;
        }
        void Effects(Texture2D star)
        {
            // turning stars off the counter on a sale, ice shards, snow clumps, glints, frost
            confetti = System("Stall confetti", 48, new Color(1f, .78f, .42f), true, ParticleSystemRenderMode.Billboard);
            if (confetti)
            {
                var main = confetti.main; main.startLifetime = new ParticleSystem.MinMaxCurve(.55f, .8f); main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.4f); main.startSize = new ParticleSystem.MinMaxCurve(.034f, .068f); main.gravityModifier = .35f;
                main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2); var spin = confetti.rotationOverLifetime; spin.enabled = true; spin.z = new ParticleSystem.MinMaxCurve(-8, 8);
                var shrink = confetti.sizeOverLifetime; shrink.enabled = true;
                shrink.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(.35f, 1, 1, 0));
                var drag = confetti.limitVelocityOverLifetime; drag.enabled = true; drag.drag = 2.2f; drag.limit = 50;
                var fade = confetti.colorOverLifetime; fade.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, .7f), new GradientAlphaKey(0, 1) }); fade.color = g;
            }
            shards = System("Stall icicle shards", 40, new Color(.85f, .93f, 1f, .9f));
            if (shards) { var main = shards.main; main.startLifetime = new ParticleSystem.MinMaxCurve(.6f, 1.0f); main.startSpeed = new ParticleSystem.MinMaxCurve(.2f, .9f); main.startSize = new ParticleSystem.MinMaxCurve(.02f, .05f); main.gravityModifier = 1.2f; var stretch = shards.GetComponent<ParticleSystemRenderer>(); stretch.renderMode = ParticleSystemRenderMode.Stretch; stretch.velocityScale = .06f; stretch.lengthScale = 2.5f; }
            clumps = System("Stall roof snow", 50, new Color(.93f, .95f, 1f, .95f));
            if (clumps) { var main = clumps.main; main.startLifetime = new ParticleSystem.MinMaxCurve(.9f, 1.4f); main.startSpeed = 0; main.startSize = new ParticleSystem.MinMaxCurve(.11f, .22f); main.gravityModifier = .9f; var fade = clumps.colorOverLifetime; fade.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, .8f), new GradientAlphaKey(0, 1) }); fade.color = g; }
            glints = System("Stall icicle glints", 8, new Color(.84f, .95f, 1f, 1f));
            if (glints) { var main = glints.main; main.startLifetime = .46f; main.startSpeed = 0; main.startSize = new ParticleSystem.MinMaxCurve(.065f, .105f); var grow = glints.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 0), new Keyframe(.3f, 1), new Keyframe(1, 0))); }
            frost = System("Stall first frost", 36, new Color(.82f, .92f, 1f, 1f));
            if (frost) { var main = frost.main; main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f); main.startSpeed = new ParticleSystem.MinMaxCurve(.05f, .3f); main.startSize = new ParticleSystem.MinMaxCurve(.025f, .05f); main.gravityModifier = -.03f; var fade = frost.colorOverLifetime; fade.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(.7f, .85f, 1f), 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .2f), new GradientAlphaKey(0, 1) }); fade.color = g; }
            foreach (var effect in new[] { glints, frost, confetti })
                if (effect) effect.GetComponent<ParticleSystemRenderer>().sharedMaterial.mainTexture = star;
            if (cat != null)
                cat.Effects = new StallCatEffects(System("Paw powder", 40, new Color(.82f,.92f,1f,.78f)),
                    System("Tabby affection", 4, new Color(1f,.78f,.72f)), glints, owned);
            // DrinkLiquid controls steam at the moving liquid surface and bubbles in cold glasses.
        }
        // Warm light from the stall lying on the snow: before the counter and under each window, added over the snow (no light).
        // 2.25 pass 4 (stall-e): until now this asked for "Legacy Shaders/Particles/Additive", which the game does not ship; the
        // fallback drew opaque, and the quad lay under the snow before the counter (it was never seen). Now the glow is
        // premultiplied into the colours and drawn One + One by whichever particle shader is there, and every pool is a grid
        // laid on what is under it (a ray down at each vertex), so it follows the snow and the station's paving.
        void Spill()
        {
            var shader = new[] { "Particles/Standard Unlit", "Legacy Shaders/Particles/Additive", "Particles/Additive" }.Select(Shader.Find).FirstOrDefault(s => s && s.isSupported);
            if (!shader) return;
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false) { name = "Stall light on the snow", wrapMode = TextureWrapMode.Clamp }; owned.Add(tex);
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            {
                // across: a soft shoulder; out from the wall: a quick rise, then a long fade to nothing (~3.5-4 m)
                float u = (x - 31.5f) / 31.5f, v = y / 63f; float a = Mathf.SmoothStep(0, 1, 1 - u * u) * Mathf.Pow(1 - v, 1.6f) * Mathf.SmoothStep(0, 1, Mathf.Clamp01(v * 7));
                tex.SetPixel(x, y, new Color(a, .72f * a, .42f * a, a));
            }
            tex.Apply(false, true);
            var m = new Material(shader) { name = "Stall light on the snow", mainTexture = tex, renderQueue = 2990 }; owned.Add(m);
            if (m.HasProperty("_Color")) m.SetColor("_Color", PoolTint); if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", PoolTint * .5f);
            if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)BlendMode.One); if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)BlendMode.One);
            if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 0); if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 4);
            m.SetOverrideTag("RenderType", "Transparent"); m.DisableKeyword("_ALPHATEST_ON"); m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            var pv = new List<Vector3>(); var uv = new List<Vector2>(); var col = new List<Color>(); var tri = new List<int>();
            const int NU = 6, NV = 9; int hits = 0, rays = 0;
            void Pool(Vector3 nearL, Vector3 nearR, Vector3 farL, Vector3 farR, float k)
            {
                int i0 = pv.Count;
                for (int j = 0; j <= NV; j++) for (int i = 0; i <= NU; i++)
                {
                    float s = i / (float)NU, t = j / (float)NV;
                    var p = Vector3.Lerp(Vector3.Lerp(nearL, nearR, s), Vector3.Lerp(farL, farR, s), t);
                    pv.Add(p); uv.Add(new Vector2(s, t)); col.Add(new Color(k, k, k, 1));
                }
                for (int j = 0; j < NV; j++) for (int i = 0; i < NU; i++)
                {
                    int a = i0 + j * (NU + 1) + i, b = a + 1, c = a + NU + 1, d = c + 1;
                    tri.AddRange(new[] { a, c, b, b, c, d });   // the particle shaders draw both faces
                }
            }
            Pool(new Vector3(-2.2f, 0, -1.55f), new Vector3(2.2f, 0, -1.55f), new Vector3(-3.4f, 0, -5.4f), new Vector3(3.4f, 0, -5.4f), 1f);
            foreach (float sx in new[] { -1f, 1f })
                Pool(new Vector3(sx * 1.50f, 0, .44f - .42f), new Vector3(sx * 1.50f, 0, .44f + .42f), new Vector3(sx * 4.3f, 0, .44f - 1.05f), new Vector3(sx * 4.3f, 0, .44f + 1.05f), .8f);
            Pool(new Vector3(-.42f, 0, 1.47f), new Vector3(.42f, 0, 1.47f), new Vector3(-1.05f, 0, 4.3f), new Vector3(1.05f, 0, 4.3f), .75f);
            var mesh = new Mesh { name = "Stall light on the snow" }; spillMesh = mesh; spillAt = pv;
            hits = LaySpill(); rays = pv.Count; spillTries = hits * 2 < rays ? 6 : 0;   // hidden venue: no colliders yet, lay it again when shown
            mesh.SetVertices(pv); mesh.SetUVs(0, uv); mesh.SetColors(col); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); owned.Add(mesh);
            var go = new GameObject("Stall light on the snow"); go.transform.SetParent(transform, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.enabled = !body || body.enabled;
            Debug.Log("[Starlight Cabaret] Stall light on the snow: " + shader.name + ", ground found under " + hits + "/" + rays + " points");
        }
        Mesh spillMesh; List<Vector3> spillAt; int spillTries; float nextLay;
        int LaySpill()
        {
            int hits = 0;
            for (int i = 0; i < spillAt.Count; i++) { var p = spillAt[i]; p.y = Ground(p, ref hits); spillAt[i] = p; }
            if (spillMesh) { spillMesh.SetVertices(spillAt); spillMesh.RecalculateBounds(); }
            return hits;
        }
        internal static readonly Color PoolTint = new Color(.8f, .8f, .8f, 1f);
        // The snow's height under a point of the stall's ground plane (local), a little above it; 3 cm when nothing is found.
        // Only what lies under 0.9 m counts (not the counter, crates or a passer-by's head).
        float Ground(Vector3 local, ref int hits)
        {
            var from = transform.TransformPoint(new Vector3(local.x, .9f, local.z));
            float best = float.NegativeInfinity;
            foreach (var h in Physics.RaycastAll(from, -transform.up, 2.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.attachedRigidbody && !h.collider.attachedRigidbody.isKinematic) continue;
                float y = transform.InverseTransformPoint(h.point).y; if (y < .45f && y > best) best = y;   // the ground, not a crate's top
            }
            if (float.IsNegativeInfinity(best)) return .03f;
            hits++; return best + .03f;
        }
        // The side walls' windows (build_stall.py windows(): glass .46 x .42 m centred 1.60 m up, .44 m back, on the boards'
        // outer faces at x = +-1.415): frosted glass lit from inside, one unlit mesh of two quads behind the muntins (1 draw call).
        void Windows()
        {
            var shader = new[] { "Unlit/Texture", "Sprites/Default", "Particles/Standard Unlit" }.Select(Shader.Find).FirstOrDefault(s => s && s.isSupported);
            if (!shader) return;
            var tex = new Texture2D(32, 32, TextureFormat.RGB24, false) { name = "Stall window glow", wrapMode = TextureWrapMode.Clamp }; owned.Add(tex);
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
            {
                float u = (x - 15.5f) / 15.5f, v = y / 31f; float k = Mathf.Clamp01(1.05f - .45f * u * u - .55f * v) * (.92f + .08f * Mathf.PerlinNoise(x * .4f, y * .4f));
                tex.SetPixel(x, y, new Color(1f, .62f, .26f) * (.35f + .65f * k));
            }
            tex.Apply(false, true);
            var m = new Material(shader) { name = "Stall window glow", mainTexture = tex, color = Color.white }; owned.Add(m);
            var v3 = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            const float halfW = .235f, halfH = .215f, y0 = 1.60f, z0 = .44f;
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * 1.428f; int b = v3.Count;
                v3.Add(new Vector3(x, y0 - halfH, z0 - halfW)); v3.Add(new Vector3(x, y0 - halfH, z0 + halfW)); v3.Add(new Vector3(x, y0 + halfH, z0 - halfW)); v3.Add(new Vector3(x, y0 + halfH, z0 + halfW));
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1));
                // facing outward on each side
                if (side > 0) tri.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 }); else tri.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });
            }
            // 2.25 pass 3: the back wall's window (build_stall.py back_wall(): glass .46 x .40 centred 1.66 m up, pane at z 1.384, muntins from 1.387)
            { const float bw = .235f, bh = .20f, by = 1.66f, bz = 1.392f; int b = v3.Count;
              v3.Add(new Vector3(-bw, by - bh, bz)); v3.Add(new Vector3(bw, by - bh, bz)); v3.Add(new Vector3(-bw, by + bh, bz)); v3.Add(new Vector3(bw, by + bh, bz));
              uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1)); tri.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 }); }
            var mesh = new Mesh { name = "Stall window glow" }; mesh.SetVertices(v3); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); owned.Add(mesh);
            var go = new GameObject("Stall window glow"); go.transform.SetParent(transform, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            Count("windows lit");
        }
        // Shelf cards move with their stock. The cocoa slate stays on the counter.
        static string PriceLabel(int price) => L.Ru ? price + L.T(" мон.") : MapCoins.Count(price);
        void Tags()
        {
            var font = FestiveLettering.Face(Treatment.Chalk);
            var card = new Material(WardrobeModels.LitShader()) { name = "Stall price tag", color = new Color(.93f, .88f, .76f) }; owned.Add(card);
            if (card.HasProperty("_BaseColor")) card.SetColor("_BaseColor", card.color); if (card.HasProperty("_Glossiness")) card.SetFloat("_Glossiness", .1f);
            if (card.HasProperty("_EmissionColor")) { card.SetColor("_EmissionColor", new Color(.30f, .26f, .20f)); card.EnableKeyword("_EMISSION"); }
            var slate = new Material(WardrobeModels.LitShader()) { name = "Stall price slate", color = new Color(.11f, .12f, .12f) }; owned.Add(slate);
            if (slate.HasProperty("_BaseColor")) slate.SetColor("_BaseColor", slate.color); if (slate.HasProperty("_Glossiness")) slate.SetFloat("_Glossiness", .15f);
            for (int k = 0; k <= 4; k++)
            {
                string node = k < 4 ? "tag_" + k : "slate_face";
                var at = KitNodes.At(source, node); var normal = KitNodes.Normal(source, node); if (!at.HasValue || !normal.HasValue) continue;
                var size = KitNodes.Size(source, node, new Vector2(.1f, .045f));
                var back = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(back.GetComponent<Collider>()); back.name = k < 4 ? "Stall price tag " + k : "Stall price slate";
                back.transform.SetParent(k < 4 && kinds[k] ? kinds[k].transform : detail.transform, true);
                back.transform.position = transform.TransformPoint(at.Value); back.transform.rotation = transform.rotation * Quaternion.LookRotation(-normal.Value, Vector3.up);
                back.transform.localScale = new Vector3(size.x + .012f, size.y + .012f, k < 4 ? .002f : .012f);
                var br = back.GetComponent<MeshRenderer>(); br.sharedMaterial = k < 4 ? card : slate; br.shadowCastingMode = ShadowCastingMode.Off; br.enabled = !body || body.enabled;
                var go = new GameObject(k < 4 ? "Stall price tag lettering " + k : "Stall price slate lettering"); go.transform.SetParent(back.transform.parent, true);
                go.transform.position = back.transform.position - transform.TransformDirection(normal.Value) * (k < 4 ? -.003f : -.008f); go.transform.rotation = back.transform.rotation;
                var text = go.AddComponent<TMPro.TextMeshPro>(); if (font) text.font = font;
                text.rectTransform.sizeDelta = size; text.alignment = TMPro.TextAlignmentOptions.Center; text.enableAutoSizing = true; text.fontSizeMin = .05f; text.fontSizeMax = 2f;
                text.textWrappingMode = TMPro.TextWrappingModes.NoWrap; text.margin = Vector4.zero;
                text.color = k < 4 ? new Color(.22f, .14f, .08f) : new Color(.95f, .94f, .88f);
                if (k < 4) tags[k] = text;
                else text.text = L.T("КАКАО\n") + PriceLabel(FestiveShop.DrinkPrice);
                text.GetComponent<MeshRenderer>().enabled = !body || body.enabled;
            }
        }

        // ---- physical causes
        void OnBurst(Vector3 at, float size, Vector3 velocity)
        {
            if (!this || (transform.position - at).sqrMagnitude > 64) return;
            Struck(at, Mathf.Clamp(size * 4 + velocity.magnitude * .08f, .25f, 1.6f), velocity, "snow");
        }
        /// Something hit the stall at a point (world), this hard (about 0.3 a snowball, 1 a heavy lump or a thrown crate).
        internal void Struck(Vector3 at, float strength, Vector3 push, string cause)
        {
            if (body && !body.enabled) return;
            var local = transform.InverseTransformPoint(at);
            if (local.x < -3.2f || local.x > 3.2f || local.z < -3.2f || local.z > 2.4f || local.y > 4.2f)
            {
                if (cause=="snow" && cat!=null && Vector3.Distance(cat.Root.position,at)<1.65f)
                    cat.Notice(at,sudden:true,snow:true);
                return;
            }
            Count(cause);
            foreach (var s in swings)
            {
                float d = Vector3.Distance(s.T.position, at), k = strength * 30f / (1 + 4 * d * d);
                if (k > .5f) { s.Kick(push.sqrMagnitude > .01f ? push : s.T.position - at, k); if (s == lantern && k > .8f) Count("lantern swung"); }
            }
            if (chime != null && Vector3.Distance(chime.T.position, at) < 1.4f) { if (Sound(chimeClip, chime.T.position, .45f * strength)) Count("chime"); }
            if (bellRoot && Vector3.Distance(bellRoot.position, at) < .45f) RingBell(.7f * strength, "struck");
            bool lid=Vector3.Distance(transform.TransformPoint(samovarLid),at)<.45f;
            if (lid)
            {
                if (Sound(lidClip, transform.TransformPoint(samovarLid), .7f)) Count("samovar lid");
                if (steamFx) steamFx.Emit(10);
            }
            for (int g = 0; g < 4; g++)
            {
                if (!icicles[g] || icicleGone[g] >= 0) continue;
                var tip = icicles[g].position; var flat = new Vector2(tip.x - at.x, tip.z - at.z);
                if (flat.magnitude < 1.0f && at.y > tip.y - .7f && at.y < tip.y + .9f) BreakIcicles(g);
            }
            // On the roof: snow comes down off the eave on that side (the gable's slopes fall to the sides, x).
            if (local.y > 2.25f && Mathf.Abs(local.x) < 1.85f && local.z > -1.05f && local.z < 1.7f && clumps)   // a knock on the front gable shakes the eaves too
            {
                float side = local.x < 0 ? -1 : 1; Count("roof snow");
                for (int i = 0; i < 26; i++)
                {
                    float along = Mathf.Clamp(local.z + UnityEngine.Random.Range(-.35f, .35f), -.65f, 1.55f), x = side * UnityEngine.Random.Range(1.55f, 1.8f);
                    var p = transform.TransformPoint(new Vector3(x, 2.45f + UnityEngine.Random.Range(0, .08f), along));
                    var v = transform.TransformDirection(new Vector3(side * UnityEngine.Random.Range(.4f, 1.1f), UnityEngine.Random.Range(-.2f, .3f), 0));
                    clumps.Emit(new ParticleSystem.EmitParams { position = p, velocity = v, startLifetime = UnityEngine.Random.Range(.8f, 1.3f) }, 1);
                }
                Sound(slideClip, transform.TransformPoint(new Vector3(side * 1.7f, 2.4f, local.z)), .75f);
            }
            // The counter: what stands on the display rocks.
            if (local.y < 1.4f && local.z < -.35f && local.z > -1.9f && Mathf.Abs(local.x) < 1.8f) { wobble = Mathf.Max(wobble, Mathf.Clamp01(strength)); wobbleAt = Time.time; Count("display wobble"); }
            if (cat != null && Vector3.Distance(cat.Root.position, at) < 2.2f) { cat.Notice(at, sudden: true, snow: cause == "snow", steam: lid && cause!="snow"); Count("cat"); }
        }
        void BreakIcicles(int g)
        {
            icicleGone[g] = Time.time; icicles[g].gameObject.SetActive(false); Count("icicles");
            var at = icicles[g].position;
            if (shards) for (int i = 0; i < 16; i++)
                {
                    var p = at + transform.TransformDirection(new Vector3(0, -UnityEngine.Random.Range(.02f, .25f), UnityEngine.Random.Range(-.55f, .55f)));
                    shards.Emit(new ParticleSystem.EmitParams { position = p, velocity = new Vector3(UnityEngine.Random.Range(-.3f, .3f), UnityEngine.Random.Range(-.5f, .2f), UnityEngine.Random.Range(-.3f, .3f)) }, 1);
                }
            Sound(icicleClip, at, .8f);
        }
        void RingBell(float strength, string cause)
        {
            if (Time.time - bellRungAt < .22f || strength < .08f) return;
            var at = bellRoot ? bellRoot.position : transform.position;
            if (cause != "cat" && cat != null && (at - transform.position).sqrMagnitude < 16) cat.Notice(at);
            if (Sound(bellClip, at, Mathf.Lerp(.25f, .9f, strength))) { bellRungAt = Time.time; bellWobble = 1; Count("bell " + cause); }
        }
        static readonly Color[] SaleColours = { new Color(1, .76f, .28f), new Color(1, .96f, .76f), new Color(1, .44f, .32f) };

        /// A sale (MarketStallLife saw one): the bell where it stands, the coins, a paper bag for a festive thing, confetti, and
        /// the season's first frost on the stall for the first one this client sees.
        internal void Sale(bool festive)
        {
            var counter = transform.TransformPoint(new Vector3(0, .82f, -1.2f));
            if (bellRoot) { bellRungAt = -10; RingBell(1, "sale"); }
            cat?.Notice(counter, sale: true);
            Sound(coinClip, transform.TransformPoint(new Vector3(-.40f, .82f, -.72f)), .7f);
            if (festive) Sound(paperClip, counter, .8f);
            if (confetti)
            {
                for (int i = 0; i < 24; i++)
                {
                    var dir = transform.TransformDirection(new Vector3(UnityEngine.Random.Range(-.6f, .6f), UnityEngine.Random.Range(.8f, 1.4f), UnityEngine.Random.Range(-.7f, -.2f)));
                    confetti.Emit(new ParticleSystem.EmitParams { position = counter + transform.TransformDirection(new Vector3(UnityEngine.Random.Range(-.5f, .5f), 0, 0)), velocity = dir * UnityEngine.Random.Range(1f, 2f), startColor = SaleColours[i % SaleColours.Length] }, 1);
                }
            }
            if (firstSale && frost && Time.time - lastSaleAt > 600)
            {
                Count("first frost");
                for (int i = 0; i < 36; i++)
                {
                    float a = UnityEngine.Random.value * Mathf.PI * 2; var p = transform.TransformPoint(new Vector3(Mathf.Cos(a) * 2.1f, UnityEngine.Random.Range(.2f, 2.8f), .2f + Mathf.Sin(a) * 1.8f));
                    frost.Emit(new ParticleSystem.EmitParams { position = p, velocity = Vector3.up * .1f }, 1);
                }
            }
            firstSale = false; lastSaleAt = Time.time;
            Count(festive ? "sale festive" : "sale drink");
        }

        // ---- every frame
        void Update()
        {
            if (spillTries > 0 && body && body.enabled && Time.unscaledTime >= nextLay) { nextLay = Time.unscaledTime + 2; spillTries--; int hits = LaySpill(); if (hits * 2 >= spillAt.Count) spillTries = 0; }
            float t = Time.time, dt = Mathf.Min(Time.deltaTime, .05f);
            if (Time.unscaledTime >= nextClaim) Claim();
            if (Time.unscaledTime >= nextCull) Cull();
            // The canopy softens the same gust that lifts snow off the banks.
            var weather = Grounds.Wind;
            float gust = weather.Gust;
            var wind = weather.World * .55f;
            var windLocal = transform.InverseTransformDirection(wind);
            // The pivots hang down, so a positive rotation around Z swings the tip toward +X.
            var push = new Vector2(-windLocal.z, windLocal.x);
            if (!culled) foreach (var s in swings)
            {
                var flutter = new Vector2(Mathf.PerlinNoise(t * .9f, s.Pace) - .5f, Mathf.PerlinNoise(t * .9f, s.Pace + 4) - .5f);
                s.Step(dt, push * (s == chime ? 9f : 3f) + flutter * (s == chime ? 14f : 4f) * gust);
            }
            if (steamFx) { var force = steamFx.forceOverLifetime; force.x = wind.x * .35f; force.z = wind.z * .35f; }
            Bell(dt); Props(dt); People(); Cat(t, dt); Wobble(t); Ice(t);
            if (chime != null && gust > .93f && Time.time - lastChimeGust > 40f) { lastChimeGust = Time.time; if (Sound(chimeClip, chime.T.position, .22f)) { Count("chime wind"); cat?.Notice(chime.T.position); } }
        }
        float lastChimeGust = -100;
        void Claim()
        {
            nextClaim = Time.unscaledTime + 1f;
            for (int i = 0; i < NativeProps.Count; i++)
            {
                string kind = NativeProps.KindOf(i); if (!kind.StartsWith("stall_", StringComparison.Ordinal)) continue;
                if (claimed.TryGetValue(i, out var had) && had) continue;
                Count("claimed " + kind);
                if (!models.TryGetValue("phys_" + kind.Substring(6), out var mesh)) continue;
                var root = NativeProps.Claim(i, out _); if (!root) continue;
                var go = new GameObject("Model " + kind); go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = paint; r.shadowCastingMode = ShadowCastingMode.On;
                claimed[i] = root;
                if (kind == "stall_bell") { bellProp = i; bellRoot = root; bellModel = go.transform; bellLast = root.rotation; bellLastAt = root.position; }
            }
            // The model's own bell (for a world without these props) is only drawn when there is no bell of the server's.
            var still = transform.Find("Stall hand bell"); if (still && still.GetComponent<MeshRenderer>() is MeshRenderer sr) sr.forceRenderingOff = bellRoot;
        }
        // Far away the goods are not drawn (the stall's own body and glow stay): beyond 45 m they are a few pixels.
        void Cull()
        {
            nextCull = Time.unscaledTime + .5f; var cam = Camera.main; if (!cam || !detail) return;
            bool far = (cam.transform.position - transform.position).sqrMagnitude > 45 * 45;
            if (far != culled) { culled = far; Show(detail, !far); }
        }
        void Show(GameObject go, bool on)
        {
            if (go.activeSelf == on) return; go.SetActive(on);
            if (on) foreach (var r in go.GetComponentsInChildren<Renderer>()) r.enabled = !body || body.enabled;
        }
        internal void RefreshTags()
        {
            int count = FestiveShop.DisplayKinds;
            for (int k = 0; k < kinds.Length; k++)
            {
                if (!kinds[k]) continue;
                bool on = k < count && (!shop || shop.StockLeft(k) != 0);
                if (on != kindShown[k]) { kindShown[k] = on; Show(kinds[k], on); Count(on ? "restocked" : "sold out"); }
                if (!on || !tags[k]) continue;
                int price = FestiveShop.Price(k);
                if (tagPrices[k] == price && !string.IsNullOrEmpty(tags[k].text)) continue;
                tags[k].text = PriceLabel(price);
                tagPrices[k] = price;
            }
        }
        void Bell(float dt)
        {
            if (!bellRoot) return;
            // Rung by its own motion: shaken in a hand (turning fast), knocked or dropped (a sudden change of speed).
            var at = bellRoot.position; var velocity = (at - bellLastAt) / Mathf.Max(dt, 1e-4f);
            float turn = Quaternion.Angle(bellLast, bellRoot.rotation) / Mathf.Max(dt, 1e-4f), jolt = (velocity - bellLastVelocity).magnitude / Mathf.Max(dt, 1e-4f);
            if (dt > 0 && (turn > 260 || jolt > 18)) RingBell(Mathf.Clamp01(Mathf.Max((turn - 200) / 700, (jolt - 12) / 40)), turn > 260 ? "shaken" : "knocked");
            bellLast = bellRoot.rotation; bellLastAt = at; bellLastVelocity = velocity;
            bellWobble = Mathf.Max(0, bellWobble - dt * 1.4f);
            if (bellModel) bellModel.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 26) * 14 * bellWobble * bellWobble, 0, Mathf.Sin(Time.time * 21) * 8 * bellWobble * bellWobble);
        }
        // A thing thrown into the stall (a gift, a crate, a lump, a log): it stopped short against it.
        void Props(float dt)
        {
            cat?.BeginProps();
            int n = NativeProps.Count; if (propLast.Length != n) { propLast = new Vector3[n]; propVelocity = new Vector3[n]; propNear = new bool[n]; }
            for (int i = 0; i < n; i++)
            {
                var root = NativeProps.RootOf(i); if (!root || !root.gameObject.activeInHierarchy) { propNear[i] = false; continue; }
                var at = root.position; var local = transform.InverseTransformPoint(at);
                bool near = Mathf.Abs(local.x)<4.35f && local.z > -6.2f && local.z < 4.1f && local.y < 3.6f;
                if (!near) { propNear[i] = false; continue; }
                var v = propNear[i] ? (at - propLast[i]) / Mathf.Max(dt, 1e-4f) : Vector3.zero;
                // pass 3: a sharp change of velocity, not only a stop: a tin that bounces off the boards keeps half its speed
                bool byStall = Mathf.Abs(local.x)<2.6f && local.z> -2.4f && local.z<1.9f;
                if (byStall && propNear[i] && propVelocity[i].magnitude > 3.5f && (v - propVelocity[i]).magnitude > propVelocity[i].magnitude * .6f && NativeProps.InHand != i)
                    Struck(at, Mathf.Clamp(propVelocity[i].magnitude / 8f, .3f, 1.4f), propVelocity[i], "prop");
                if (byStall && propNear[i] && v.magnitude > 2.5f && NativeProps.InHand != i) Through(propLast[i], at, v);
                var kind = NativeProps.KindOf(i);
                cat?.Observe(i, kind, at, v, !NativeProps.Held(i) && (kind != "snow_lump" || Snowmen.StateOf(i) == 1));
                propLast[i] = at; propVelocity[i] = v; propNear[i] = true;
            }
        }
        // pass 3: a thing flying through the icicles snaps them and through the danglers swings them (they have no colliders:
        // the stand showed tins and logs passing clean through without the stall noticing).
        void Through(Vector3 a, Vector3 b, Vector3 v)
        {
            float Gap(Vector3 p) { var ab = b - a; float t = ab.sqrMagnitude < 1e-6f ? 0 : Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude); return Vector3.Distance(p, a + ab * t); }
            for (int g = 0; g < 4; g++) if (icicles[g] && icicleGone[g] < 0 && Gap(icicles[g].position + Vector3.down * .15f) < .5f) { Count("icicles through"); BreakIcicles(g); }
            foreach (var sw in swings)
            {
                if (Time.time - sw.HitAt < .5f || Gap(sw.T.position + Vector3.down * .12f) > .35f) continue;
                sw.HitAt = Time.time; sw.Kick(v, Mathf.Clamp(v.magnitude * .35f, 1.5f, 4f)); Count(sw == lantern ? "lantern swung" : sw == chime ? "chime" : "dangler hit");
                if (sw == chime && Sound(chimeClip, sw.T.position, .5f)) cat?.Notice(sw.T.position);
            }
        }
        // A runner can rock the counter. The cat also watches how quickly guests approach.
        void People()
        {
            if (Time.unscaledTime < nextPeople) return; float dt = Time.unscaledTime - (nextPeople - .1f); nextPeople = Time.unscaledTime + .1f;
            cat?.BeginGuests();
            void Look(int id, Vector3 at, Vector3 facing)
            {
                var local = transform.InverseTransformPoint(at);
                if (Mathf.Abs(local.x) > 5 || local.z < -7 || local.z > 5) { walkers.Remove(id); return; }
                var v = walkers.TryGetValue(id, out var was) ? (local - was.at) / Mathf.Max(dt, .02f) : Vector3.zero;
                cat?.See(id, at, transform.TransformDirection(v), facing);
                // pass 3: a player pressed against the counter stands at z ~ -1.74 (the stand, 2.25 pass 3; the drawn body eases, so
                // its speed falls over a few samples, not in one): walking at the counter (peak speed toward it over the last
                // half second) and now stopped at it rocks the goods once, harder the faster; a stroll that stops short does nothing.
                bool front = Mathf.Abs(local.x) < 1.7f && local.z > -2.8f && local.z < -1.45f;
                float peak = Mathf.Max(v.z, was.peak * Mathf.Exp(-dt / .5f)); bool spent = was.spent && local.z > -2.1f;
                if (front && !spent && peak > .7f && v.z < .25f && local.z > -1.95f)
                {
                    Count("stopped at " + peak.ToString("F1") + " z " + local.z.ToString("F2")); spent = true;
                    Struck(transform.TransformPoint(new Vector3(local.x, .7f, -1.54f)), Mathf.Clamp((peak - .4f) / 3f, .2f, 1f), transform.forward, "bump");
                }
                walkers[id] = (local, v, front, peak, spent);
            }
            if (PlayerAvatar.instance) Look(NativeCabaretClient.Active ? CabaretNetwork.Actor : 0, PlayerAvatar.instance.transform.position, PlayerAvatar.instance.transform.forward);
            if (NativeCabaretClient.World?["players"] is JArray guests)
                foreach (var g in guests) { int actor = (int?)g["actor"] ?? 0; if (actor == CabaretNetwork.Actor) continue; var rig = NativeCabaretClient.FindGuest(actor); if (rig) Look(actor, rig.position, rig.forward); }
        }

        internal bool PetCat(PlayerController pc, bool pressed, KeyCode key, KeyCode playKey, bool playPressed, out string hint)
        {
            hint = "";
            return !culled && body && body.enabled && cat != null && cat.Use(pc, pressed, key, out hint, playKey, playPressed);
        }

        internal void FestiveEffect(StallCatReaction.Kind kind, Vector3 at, ulong id)
        {
            if (!culled && (!body || body.enabled)) cat?.FestiveEffect(kind,at,id,Time.time);
        }

        void Cat(float t, float dt)
        {
            if (cat == null) return;
            bool visible = !culled && (!body || body.enabled);
            var home = transform.TransformPoint(new Vector3(-1.3f, .825f, -.62f));
            bool here = !bellRoot || (bellRoot.position - home).sqrMagnitude < .09f*.09f;
            if (cat.Step(t, dt, visible, here))
            {
                if (bellRoot) RingBell(.48f, "cat");
                else if (Sound(bellClip, home, .48f)) Count("bell cat");
            }
            Fox.StallCatAt = visible ? cat.HeadAt : (Vector3?)null;
            if (!visible && catSounds && catSounds.isPlaying) catSounds.Stop();
            if (!purr || !purrClip) return;
            purr.volume = visible ? Mathf.MoveTowards(purr.volume, cat.Purr, dt * 1.5f) : 0;
            if (purr.volume > .01f && !purr.isPlaying) { purr.Play(); Count("purr"); }
            else if (purr.volume <= .01f && purr.isPlaying) purr.Stop();
        }
        void Wobble(float t)
        {
            if (wobble <= 0 || !shop) return;
            float e = t - wobbleAt, k = Mathf.Exp(-e * 3.5f) * wobble; if (k < .01f) { k = 0; wobble = 0; }
            for (int row = 0; row < 2; row++) for (int kind = 0; kind < 4; kind++)
                {
                    var g = shop.DisplayGoods(row, kind); if (!g) continue; var tr = g.transform;
                    if (wobbling[row, kind] != tr) { wobbling[row, kind] = tr; wobbleRest[row, kind] = tr.localRotation; }
                    tr.localRotation = wobbleRest[row, kind] * Quaternion.Euler(Mathf.Sin(e * (17 + 3 * kind) + row) * 11 * k, 0, Mathf.Sin(e * (14 + 2 * kind) + kind) * 9 * k);
                }
        }
        void Ice(float t)
        {
            for (int g = 0; g < 4; g++)
            {
                if (!icicles[g] || icicleGone[g] < 0) continue;
                // they grow back in a minute and a half, from nothing
                float since = t - icicleGone[g];
                if (since > 90) { if (!icicles[g].gameObject.activeSelf) { icicles[g].localScale = new Vector3(icicleScale[g].x, .01f, icicleScale[g].z); Show(icicles[g].gameObject, true); } float grow = Mathf.Clamp01((since - 90) / 20); icicles[g].localScale = new Vector3(icicleScale[g].x, icicleScale[g].y * grow, icicleScale[g].z); if (grow >= 1) icicleGone[g] = -1; }
            }
            // glints: now and then a tip catches the light (only near enough to see it)
            if (glints && !culled && t >= nextGlint)
            {
                nextGlint = t + UnityEngine.Random.Range(.4f, 1.1f); int g = UnityEngine.Random.Range(0, 4);
                if (tips[g] != null && tips[g].Length > 0 && icicles[g] && icicles[g].gameObject.activeSelf && Camera.main && (Camera.main.transform.position - icicles[g].position).sqrMagnitude < 18 * 18)
                    glints.Emit(new ParticleSystem.EmitParams { position = icicles[g].TransformPoint(tips[g][UnityEngine.Random.Range(0, tips[g].Length)]) }, 1);
            }
        }
    }
}
