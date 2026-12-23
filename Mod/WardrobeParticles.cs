using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    internal sealed class WardrobeParticles : IDisposable
    {
        enum Shape { Flour, Sugar, Petal, Ice }

        readonly Dictionary<Shape, Material> materials = new();

        internal void Attach(string model, string socket, GameObject root)
        {
            bool foot = socket == "Cosmetic Parent - Leg Left" || socket == "Cosmetic Parent - Leg Right";
            // Positions are in the baked socket mesh, at the apron pocket, toe, basket, hem and skate blade.
            switch (model)
            {
                case "Bram" when socket == "Cosmetic Parent - Body Bottom":
                    Add(root, Shape.Flour, new Vector3(-.047f, .173f, .339f), new Vector3(0, .4f, 1),
                        new Color32(243, 222, 192, 160), spacing: .23f, size: .071f, lifetime: .56f, gravity: .035f);
                    break;
                case "Sylvie" when foot:
                    Add(root, Shape.Sugar, new Vector3(0, -.505f, .115f), Vector3.up,
                        new Color32(255, 205, 207, 235), spacing: .28f, size: .051f, lifetime: .46f, gravity: -.025f);
                    break;
                case "Alba" when socket == "Cosmetic Parent - Body Top":
                    Add(root, Shape.Petal, new Vector3(0, .275f, -.46f), new Vector3(0, .4f, -1),
                        new Color32(220, 56, 70, 250), spacing: .68f, size: .054f, lifetime: .89f, gravity: .12f);
                    break;
                case "Runa" when foot:
                    Add(root, Shape.Sugar, new Vector3(0, -.5f, -.05f), new Vector3(0, .7f, -1),
                        new Color32(120, 255, 200, 220), spacing: .21f, size: .058f, lifetime: .62f, gravity: -.04f);
                    break;
                case "Clementine" when socket == "Cosmetic Parent - Body Bottom":
                    Add(root, Shape.Petal, new Vector3(0, .02f, -.5f), new Vector3(0, .4f, -1),
                        new Color32(255, 246, 226, 250), spacing: .62f, size: .05f, lifetime: .9f, gravity: .11f);
                    break;
                case "Bijou" when socket == "Cosmetic Parent - Body Bottom":
                    Add(root, Shape.Sugar, new Vector3(0, -.24f, -.42f), new Vector3(0, .3f, -1),
                        new Color32(255, 221, 140, 235), spacing: .3f, size: .055f, lifetime: .5f, gravity: .03f);
                    break;
                case "Mochi" when foot:
                case "Yelena" when foot:
                    Add(root, Shape.Ice, new Vector3(0, -.533f, -.053f), new Vector3(0, .85f, -1),
                        new Color32(205, 234, 253, 230), spacing: .15f, size: .039f, lifetime: .34f, gravity: .16f);
                    break;
            }
        }

        void Add(GameObject root, Shape kind, Vector3 point, Vector3 direction, Color tint,
                 float spacing, float size, float lifetime, float gravity)
        {
            if (!materials.TryGetValue(kind, out var material))
            {
                material = MakeMaterial(kind);
                materials.Add(kind, material);
            }
            if (!material) return;

            var go = new GameObject("Christmas wardrobe particles • " + kind) { layer = root.layer };
            // Preview rigs can be inactive at equip time. Configure before the first OnEnable.
            go.SetActive(false);
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = point;
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.forward, direction.normalized);
            var system = go.AddComponent<ParticleSystem>();
            var main = system.main;
            main.playOnAwake = false;
            main.useUnscaledTime = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 16;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * .72f, lifetime);
            main.startSpeed = kind == Shape.Ice ? new ParticleSystem.MinMaxCurve(.37f, .62f)
                                                 : new ParticleSystem.MinMaxCurve(.09f, .22f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * .62f, size);
            main.startRotation = new ParticleSystem.MinMaxCurve(-.55f, .55f);
            main.startColor = tint;
            main.gravityModifier = gravity;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = kind == Shape.Petal ? .065f : .023f;
            shape.angle = 29f;
            var rotation = system.rotationOverLifetime;
            rotation.enabled = kind == Shape.Petal || kind == Shape.Ice;
            rotation.z = new ParticleSystem.MinMaxCurve(-3.3f, 3.3f);
            var sizeOverLife = system.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, .60f), new Keyframe(.22f, 1f), new Keyframe(1f, 0f)));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            go.AddComponent<WardrobeParticleTrail>().Initialize(system, renderer, root.GetComponent<MeshRenderer>(), spacing);
            go.SetActive(true);
        }

        static Material MakeMaterial(Shape kind)
        {
            // The venue already uses this transparent, vertex-tinted shader for smoke and cables.
            var shader = Shader.Find("Sprites/Default");
            if (!shader || !shader.isSupported) shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            if (!shader || !shader.isSupported) return null;
            const int width = 32;
            var texture = new Texture2D(width, width, TextureFormat.RGBA32, false)
                { name = kind.ToString(), wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[width * width];
            for (int y = 0; y < width; y++)
                for (int x = 0; x < width; x++)
                {
                    float u = (x + .5f) / (width / 2f) - 1f, v = (y + .5f) / (width / 2f) - 1f;
                    float edge;
                    switch (kind)
                    {
                        case Shape.Flour:
                            edge = (1f - Mathf.Sqrt(u*u + v*v)) * (.70f + .30f * Mathf.PerlinNoise(x * .24f, y * .24f));
                            edge *= Mathf.Clamp01(edge * 2.5f);
                            break;
                        case Shape.Sugar: // Four long points with a solid sugar-crystal centre.
                            edge = 3f * (1f - Mathf.Abs(u) - Mathf.Abs(v) - 6f * Mathf.Abs(u*v));
                            break;
                        case Shape.Petal: // Narrow pointed bract, curved to one side.
                            edge = 8f * (.48f * (1f-v*v) - Mathf.Abs(u - .22f * (1f-v*v)));
                            break;
                        default: // Thin, faceted ice chip.
                            edge = 6f * (1f - Mathf.Abs(u) * 2.3f - Mathf.Abs(v + .3f*u));
                            break;
                    }
                    pixels[y * width + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(edge));
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return new Material(shader) { name = "Wardrobe • " + kind, mainTexture = texture };
        }

        public void Dispose()
        {
            foreach (var material in materials.Values)
            {
                if (!material) continue;
                Object.Destroy(material.mainTexture);
                Object.Destroy(material);
            }
            materials.Clear();
        }
    }

    [DefaultExecutionOrder(500)]
    internal sealed class WardrobeParticleTrail : MonoBehaviour
    {
        ParticleSystem particles;
        ParticleSystemRenderer trail;
        MeshRenderer costume;
        Vector3 previous;
        float spacing, travelled;

        internal void Initialize(ParticleSystem system, ParticleSystemRenderer renderer, MeshRenderer source, float interval)
        {
            particles = system;
            trail = renderer;
            costume = source;
            spacing = interval;
        }

        void OnEnable()
        {
            previous = transform.position;
            travelled = 0f;
            // The native guest rig briefly clones an already equipped local avatar.
            if (!particles) { enabled = false; return; }
            particles.Clear(false);
            particles.Play(false);
        }

        void LateUpdate()
        {
            Vector3 current = transform.position;
            Vector3 step = current - previous;
            previous = current;
            bool visible = costume.enabled && !costume.forceRenderingOff && costume.shadowCastingMode != ShadowCastingMode.ShadowsOnly;
            if (trail.enabled != visible) trail.enabled = visible;
            if (gameObject.layer != costume.gameObject.layer) gameObject.layer = costume.gameObject.layer;
            float dt = Time.unscaledDeltaTime;
            float distance = step.magnitude;
            if (!visible || distance > Mathf.Max(.6f, 12f * dt) || dt > .20f)
            {
                travelled = 0f;
                if (particles.particleCount != 0) particles.Clear(false);
                return;
            }
            if (dt <= 0f || distance <= .15f * dt) return;
            travelled += distance;
            int count = Mathf.FloorToInt(travelled / spacing);
            if (count == 0) return;
            travelled -= count * spacing;
            particles.Emit(Mathf.Min(count, 3));
        }
    }
}
