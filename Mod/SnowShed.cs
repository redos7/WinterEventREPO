using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // What a snowball knocks off (2.25 drifts-c): the snow of a cap, a lip on an eave or a spruce's boughs falls as
    // clods and powder with the game's own snow sound, the icicles as ice with a ring of the game's glass. Every
    // client sees it, from the same burst of snow the server tells all of them about (SnowBurst.Struck). A bough
    // keeps a bare patch (the Snow shader's shed spots) until it grows back about a minute later.
    internal static class ShedFx
    {
        static ParticleSystem clods, powder; static MaterialPreset snowSound, iceSound, stoneSound; static bool soundsLooked;
        static readonly Vector4[] spots = new Vector4[6]; static int spotAt;
        static readonly List<Bounds> boughs = new List<Bounds>(); static bool boughsLooked; static Material boughPaint;
        internal static int Clods { get; private set; }
        internal static int Boughs { get; private set; }
        internal static int Sounds { get; private set; }
        internal static string Last { get; private set; } = "";

        internal static void Bind(Material snow, Material spindrift, Material bough)
        {
            boughPaint = bough;
            for (int i = 0; i < spots.Length; i++) spots[i] = new Vector4(0, -9999, 0, -9999);
            Shader.SetGlobalVectorArray("_SnowShed", spots);
            if (clods || !snow) return;
            var go = new GameObject("Snow shed"); UnityEngine.Object.DontDestroyOnLoad(go);
            // clods: plain lit snow (the Snow shader reads the map's mask by world position, which a flying lump has no use for)
            var lump = new Material(Shader.Find("Standard")) { name = "Shed clod" }; lump.SetColor("_Color", new Color(.86f, .9f, 1f)); lump.SetFloat("_Glossiness", .25f);
            lump.EnableKeyword("_EMISSION"); lump.SetColor("_EmissionColor", new Color(.05f, .06f, .08f));
            clods = Make(go, "Shed clods", lump, true); powder = spindrift ? Make(go, "Shed powder", spindrift, false) : null;
        }
        static ParticleSystem Make(GameObject parent, string name, Material paint, bool lumps)
        {
            var go = new GameObject(name); go.transform.SetParent(parent.transform, false);
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = false; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = lumps ? 160 : 220; main.startSpeed = 0; main.gravityModifier = lumps ? 1f : .06f; main.startRotation3D = lumps;
            var emission = ps.emission; emission.enabled = false; var shape = ps.shape; shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = paint; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            if (lumps)
            {
                var col = ps.collision; col.enabled = true; col.type = ParticleSystemCollisionType.World; col.quality = ParticleSystemCollisionQuality.Medium;
                col.dampen = .85f; col.bounce = .08f; col.lifetimeLoss = 0; col.radiusScale = .6f; col.collidesWith = Physics.DefaultRaycastLayers & ~(1 << 2);
                col.maxCollisionShapes = 32;
                var shrink = ps.sizeOverLifetime; shrink.enabled = true; shrink.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 1), new Keyframe(.75f, 1), new Keyframe(1, 0)));
                r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = Lump(); r.alignment = ParticleSystemRenderSpace.World;
            }
            else
            {
                var fade = ps.colorOverLifetime; fade.enabled = true; var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(.9f, 0), new GradientAlphaKey(.5f, .4f), new GradientAlphaKey(0, 1) }); fade.color = g;
                var grow = ps.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .5f, 1, 2f));
                var drag = ps.limitVelocityOverLifetime; drag.enabled = true; drag.drag = 1.6f; drag.limit = 99;
                var noise = ps.noise; noise.enabled = true; noise.strength = .25f; noise.frequency = .9f; noise.quality = ParticleSystemNoiseQuality.Low;
                r.renderMode = ParticleSystemRenderMode.Billboard; r.sortingFudge = 2;
            }
            ps.Play(); return ps;
        }
        // a rough lump of snow: an octahedron squashed and nudged off true
        static Mesh Lump()
        {
            var m = new Mesh { name = "Shed lump" };
            m.vertices = new[] { new Vector3(.5f, .05f, 0), new Vector3(-.45f, -.05f, .05f), new Vector3(0, .38f, 0), new Vector3(.05f, -.42f, 0), new Vector3(0, 0, .5f), new Vector3(0, .05f, -.46f) };
            m.triangles = new[] { 0, 2, 4, 4, 2, 1, 1, 2, 5, 5, 2, 0, 4, 3, 0, 1, 3, 4, 5, 3, 1, 0, 3, 5 };
            m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        /// Snow falling off from `from` (the points it lay on, world): clods and a fall of powder, and its sound once.
        internal static void Fall(List<Vector3> from, float size, Vector3 push, bool ice, string what)
        {
            if (from.Count == 0) return;
            var centre = Vector3.zero; foreach (var p in from) centre += p; centre /= from.Count;
            int lumps = Mathf.Clamp(from.Count / 3, 4, ice ? 6 : 16);
            if (clods && !ice)
                for (int i = 0; i < lumps; i++)
                {
                    var p = from[UnityEngine.Random.Range(0, from.Count)];
                    clods.Emit(new ParticleSystem.EmitParams { position = p + UnityEngine.Random.insideUnitSphere * .03f, velocity = push * .12f + UnityEngine.Random.insideUnitSphere * .45f + Vector3.up * .25f,
                        startSize = size * UnityEngine.Random.Range(.6f, 1.25f), startLifetime = UnityEngine.Random.Range(3.5f, 5f), rotation3D = UnityEngine.Random.insideUnitSphere * 180,
                        angularVelocity3D = UnityEngine.Random.insideUnitSphere * 220, startColor = Color.white }, 1);
                    Clods++;
                }
            if (powder)
            {
                int puffs = Mathf.Clamp(from.Count / 2, 8, 26);
                for (int i = 0; i < puffs; i++)
                {
                    var p = from[UnityEngine.Random.Range(0, from.Count)];
                    powder.Emit(new ParticleSystem.EmitParams { position = p + UnityEngine.Random.insideUnitSphere * .05f, velocity = push * .08f + UnityEngine.Random.insideUnitSphere * .5f + Vector3.down * UnityEngine.Random.Range(.2f, 1.1f),
                        startSize = (ice ? .12f : .22f) * UnityEngine.Random.Range(.7f, 1.4f), startLifetime = UnityEngine.Random.Range(1f, 2f), startColor = new Color(1, 1, 1, ice ? .6f : .85f) }, 1);
                }
            }
            Last = what + " " + from.Count + " at " + centre.ToString("F1");
            Debug.Log("[Starlight Cabaret] Snow shed: " + Last + (ice ? " (ice)" : "") + " t " + Time.time.ToString("F1"));
            Sound(centre, ice);
        }
        static void Sound(Vector3 at, bool ice)
        {
            try
            {
                if (!soundsLooked && Materials.Instance && Materials.Instance.MaterialList != null)
                {
                    soundsLooked = true;
                    foreach (var preset in Materials.Instance.MaterialList)
                    {
                        if (!preset) continue; var kind = preset.Type.ToString();
                        if (!snowSound && preset.Type == Materials.Type.Snow) snowSound = preset;
                        if (!iceSound && (kind.Contains("Glass") || kind.Contains("Ice"))) iceSound = preset;
                        if (!stoneSound && kind == "Stone") stoneSound = preset;
                    }
                    if (!iceSound) iceSound = stoneSound;       // the game has no ice: a light knock of stone, as ice on ice
                    Debug.Log("[Starlight Cabaret] Snow shed sounds: snow " + (snowSound ? snowSound.name : "none") + ", ice " + (iceSound ? iceSound.name : "none (the snow's)"));
                }
                var preset_ = ice && iceSound ? iceSound : snowSound; if (!preset_) return;
                var s = ice ? preset_.ImpactLight : preset_.ImpactMedium;
                if (s != null && s.Sounds != null && s.Sounds.Length > 0 && s.Play(at, ice ? .8f : 1f)) Sounds++;
                if (!ice && preset_.SlideOneShot != null && preset_.SlideOneShot.Sounds != null && preset_.SlideOneShot.Sounds.Length > 0) preset_.SlideOneShot.Play(at, .7f);
            }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Snow shed sound: " + e.GetType().Name + " " + e.Message); }
        }

        // ---- the boughs (the "Frost tips" paint on the spruces)
        internal static void Hit(Vector3 at, float size, Vector3 velocity)
        {
            if (!boughPaint) return;
            if (!boughsLooked)
            {
                boughsLooked = true;
                foreach (var r in UnityEngine.Object.FindObjectsOfType<MeshRenderer>())
                    // one tree's boughs (a mesh of many trees, the grounds' own, is too wide to say which was hit)
                    if (r && Array.IndexOf(r.sharedMaterials, boughPaint) >= 0 && r.bounds.size.x < 7 && r.bounds.size.z < 7) boughs.Add(r.bounds);
                Debug.Log("[Starlight Cabaret] Snow shed: " + boughs.Count + " things wear bough snow");
            }
            Bounds tree = default; bool found = false;
            foreach (var b in boughs)
            {
                // within the tree's cone: wide at its foot, narrow at its top
                if (at.y < b.min.y + .3f || at.y > b.max.y + .3f) continue;
                float spread = Mathf.Max(b.extents.x, b.extents.z) * Mathf.Clamp01((b.max.y - at.y) / b.size.y * 1.1f + .15f) + .45f;
                if (new Vector2(at.x - b.center.x, at.z - b.center.z).magnitude < spread) { tree = b; found = true; break; }
            }
            if (!found) return;
            float now = Time.time;
            for (int i = 0; i < spots.Length; i++) if (now - spots[i].w < 1.5f && (new Vector3(spots[i].x, spots[i].y, spots[i].z) - at).sqrMagnitude < .5f) return; // one ball, one patch
            float reach = Mathf.Clamp(.85f + size * 1.2f, .9f, 1.4f);
            spots[spotAt++ % spots.Length] = new Vector4(at.x, at.y, at.z, now);
            Shader.SetGlobalVectorArray("_SnowShed", spots); Boughs++;
            // the snow lying on the boughs above and round the hit comes down
            var from = new List<Vector3>();
            var axis = new Vector3(tree.center.x, at.y, tree.center.z);
            for (int i = 0; i < 26; i++)
            {
                var off = UnityEngine.Random.insideUnitSphere * reach; off.y = Mathf.Abs(off.y) * .8f;
                var p = at + off; if (p.y > tree.max.y - .2f) p.y = tree.max.y - .2f;
                var round = new Vector3(p.x - axis.x, 0, p.z - axis.z); float r = round.magnitude, edge = Mathf.Max(.4f, (tree.extents.x + tree.extents.z) * .5f * Mathf.Clamp01((tree.max.y - p.y) / tree.size.y + .15f));
                if (r > edge) p = axis + round / r * edge + Vector3.up * (p.y - axis.y);
                from.Add(p);
            }
            Fall(from, .09f, velocity, false, "boughs");
        }
        internal static void Tick() => Shader.SetGlobalFloat("_SnowClock", Time.time);
    }

    // Warm light on the snow (2.25 drifts-c): a soft orange pool round a fire, a lamp or a lit window, that flickers
    // as the fire's own light does; the Snow shader adds it on top of the ordinary lighting (which a game's few pixel
    // lights leave patchy) and the spindrift is lit by it too. Up to eight lights nearest the camera; fires (their
    // light's object or a parent is named for a fire) count fully, other warm lights by half.
    internal sealed class WarmLights : MonoBehaviour
    {
        const int Max = 4;   // the four nearest (each costs every snow pixel a little)
        readonly Vector4[] at = new Vector4[8], colour = new Vector4[8];
        readonly List<(Light light, float pool)> known = new List<(Light, float)>(); float look; Light moon;
        readonly List<(Light light, float pool, float far)> near = new List<(Light, float, float)>();
        internal static float Gain = 1f;
        internal static int Lit { get; private set; }
        internal static string Summary { get; private set; } = "";
        void Start() { Shader.SetGlobalVectorArray("_SnowLights", at); Shader.SetGlobalVectorArray("_SnowLightColor", colour); }
        void Update()
        {
            ShedFx.Tick();
            var cam = Camera.main; if (!cam) return;
            if (Time.unscaledTime >= look)
            {
                look = Time.unscaledTime + 4;
                known.Clear(); int fires = 0; moon = null;
                foreach (var l in FindObjectsOfType<Light>())
                {
                    if (l && l.type == LightType.Directional && l.isActiveAndEnabled && (!moon || l.intensity > moon.intensity)) moon = l;
                    if (!l || l.type != LightType.Point || l.range < 1.5f) continue;
                    var c = l.color; bool warm = c.r > c.b * 1.35f && c.r > .45f;
                    bool fire = Named(l.transform, "fire") || Named(l.transform, "flame") || Named(l.transform, "hearth") || Named(l.transform, "brazier");
                    if (fire) fires++;
                    known.Add((l, fire ? 1f : warm ? .6f : 0f));
                }
                Summary = known.Count + " lights, " + fires + " fires";
            }
            var eye = cam.transform.position; near.Clear();
            foreach (var (l, pool) in known)
            {
                if (!l || !l.isActiveAndEnabled || l.intensity <= .01f) continue;
                float far = (l.transform.position - eye).sqrMagnitude; if (far > 45f * 45f) continue;
                near.Add((l, pool, far));
            }
            // (2.36) And one cool one, in its own colour (Passives.cs). The four are drawn in any case.
            if (Passives.Pool is { } cool && (cool.transform.position - eye).sqrMagnitude < 45f * 45f) { near.RemoveAll(n => n.light == cool); near.Add((cool, .85f, -1)); }
            near.Sort((a, b) => a.far.CompareTo(b.far));
            Lit = Mathf.Min(Max, near.Count);
            for (int i = 0; i < 8; i++)
            {
                if (i >= Lit) { at[i] = new Vector4(0, -9999, 0, .01f); colour[i] = Vector4.zero; continue; }
                var (l, pool, first) = near[i]; var p = l.transform.position;
                float level = Mathf.Min(l.intensity, 4f) / 2.5f;
                at[i] = new Vector4(p.x, p.y, p.z, Mathf.Clamp(l.range * .55f, 2f, 7f));
                // the light's own colour, a little paler: a lamp's amber, a fire's orange, not a red stain
                var c = Color.Lerp(l.color, new Color(1f, .8f, .6f), first < 0 ? 0 : .35f) * level; colour[i] = new Vector4(c.r, c.g, c.b, pool * Gain);
            }
            Shader.SetGlobalVectorArray("_SnowLights", at); Shader.SetGlobalVectorArray("_SnowLightColor", colour);
            if (moon) { var m = moon.color.linear * Mathf.Min(moon.intensity, 2f); Shader.SetGlobalVector("_SnowMoon", new Vector4(m.r, m.g, m.b, 0)); Shader.SetGlobalVector("_SnowMoonDir", -moon.transform.forward); }
            else Shader.SetGlobalVector("_SnowMoon", Vector4.zero);
        }
        static bool Named(Transform t, string word)
        {
            for (int i = 0; t && i < 4; i++, t = t.parent) if (t.name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }
    }
}
