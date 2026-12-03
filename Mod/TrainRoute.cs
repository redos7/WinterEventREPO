using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // What the express does to the night it runs through (2.16). On the engine: a headlamp with a shaft of light one
    // can see in the falling snow, the firebox glowing under the cab, sparks from the chimney when it pulls away,
    // snow thrown up from the leading wheels at speed. Along the line: the lanterns of the dark stretches brighten
    // as it comes and dim behind it; on the high western bank the aurora flares for it and once a lap a star falls;
    // the ice arcade's own lights swell while it is under the arches. Presentation only: where the train is, the
    // server (or the hosting player) says, and everybody's train does the same there.
    [DefaultExecutionOrder(15640)]
    internal sealed class TrainRoute : MonoBehaviour
    {
        ExcursionTrain train; Transform engine; VenueModel hall;
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        Light headlamp, firebox; MeshRenderer shaft; Material shaftPaint; ParticleSystem sparks, spray;
        readonly List<(Light light, float level)> arcade = new List<(Light, float)>();
        Vector3 last; float speed, pulled, starAt = -100; bool high; bool built; (float intensity, float range, float angle, LightType type) was;
        internal static float Speed { get; private set; }
        internal static bool HeadlampLit { get; private set; }
        internal static int Lanterns => Grounds.LineLights.Count;
        internal static float BrightestLantern { get; private set; }

        internal void Bind(ExcursionTrain locomotive, VenueModel venue) { train = locomotive; hall = venue; }

        void Start()
        {
            try { Build(); built = true; }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Train route effects unavailable: " + e.GetType().Name + " " + e.Message); }
        }
        void OnDestroy() { foreach (var o in owned) if (o) Destroy(o); owned.Clear(); }

        void Build()
        {
            engine = transform.Find("Noel Express rigidbody"); if (!engine) throw new InvalidOperationException("no engine");
            last = engine.position;
            // The engine looks down its own -z (the chimney stands at z -1.29, the cab behind it). The estate's model
            // already has a lamp on its smokebox, a faint one; that lamp is made a headlamp, not given a twin.
            var mounted = engine.Find("Express headlamp"); headlamp = mounted ? mounted.GetComponent<Light>() : null; Transform lampHolder;
            if (headlamp) lampHolder = mounted;
            else
            {
                lampHolder = new GameObject("Express headlamp").transform; lampHolder.SetParent(engine, false); lampHolder.localPosition = new Vector3(0, 2.31f, -2.1f);
                lampHolder.localRotation = Quaternion.Euler(8, 180, 0); headlamp = lampHolder.gameObject.AddComponent<Light>();
            }
            was = (headlamp.intensity, headlamp.range, headlamp.spotAngle, headlamp.type);
            headlamp.type = LightType.Spot; headlamp.color = new Color(1f, .93f, .78f); headlamp.range = 30f; headlamp.spotAngle = 46f; headlamp.innerSpotAngle = 18f; headlamp.shadows = LightShadows.None;
            // The shaft: a cone of faint light from the lamp, brightest at the glass and gone at its far end.
            var shader = new[] { "Sprites/Default", "Particles/Standard Unlit", "Universal Render Pipeline/Particles/Unlit" }.Select(Shader.Find).FirstOrDefault(s => s && s.isSupported);
            if (shader)
            {
                // (Faint: it is light in falling snow, not a thing. Seen from the road ahead one looks through it at the engine.)
                const int Sides = 14; const float Reach = 8.5f, Near = .11f, Far = 1.25f;
                var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
                for (int i = 0; i <= Sides; i++)
                {
                    float a = i * Mathf.PI * 2 / Sides; var round = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                    v.Add(round * Near); c.Add(new Color(1f, .93f, .78f, .085f)); v.Add(round * Far + Vector3.forward * Reach); c.Add(new Color(1f, .93f, .78f, 0f));
                }
                for (int i = 0; i < Sides; i++) { int k = i * 2; t.AddRange(new[] { k, k + 1, k + 3, k, k + 3, k + 2 }); }
                var mesh = new Mesh { name = "Express headlamp shaft" }; mesh.SetVertices(v); mesh.SetColors(c); mesh.SetTriangles(t, 0); mesh.RecalculateBounds(); owned.Add(mesh);
                var beam = new GameObject("Express headlamp shaft"); beam.transform.SetParent(lampHolder, false);
                beam.AddComponent<MeshFilter>().sharedMesh = mesh; shaft = beam.AddComponent<MeshRenderer>();
                shaftPaint = new Material(shader) { name = "Express headlamp shaft", renderQueue = 3100 }; owned.Add(shaftPaint);
                if (shaftPaint.HasProperty("_Color")) shaftPaint.SetColor("_Color", Color.white);
                shaft.sharedMaterial = shaftPaint; shaft.shadowCastingMode = ShadowCastingMode.Off; shaft.receiveShadows = false; shaft.lightProbeUsage = LightProbeUsage.Off; shaft.enabled = false;
            }
            // The fire, seen from outside as its light on the snow under the cab.
            var fire = new GameObject("Express firebox glow"); fire.transform.SetParent(engine, false); fire.transform.localPosition = new Vector3(0, .75f, 1.25f);
            firebox = fire.AddComponent<Light>(); firebox.type = LightType.Point; firebox.color = new Color(1f, .42f, .12f); firebox.range = 4.2f; firebox.intensity = 0; firebox.shadows = LightShadows.None;
            if (shader)
            {
                var dot = new Texture2D(16, 16, TextureFormat.RGBA32, false) { name = "Express spark", wrapMode = TextureWrapMode.Clamp }; owned.Add(dot);
                for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++) { float d = Mathf.Clamp01(1 - new Vector2(x - 7.5f, y - 7.5f).magnitude / 7.5f); dot.SetPixel(x, y, new Color(1, 1, 1, d * d)); }
                dot.Apply(false, true);
                sparks = Particles("Express chimney sparks", new Vector3(0, 3.45f, -1.29f), dot, shader, 60);
                var main = sparks.main; main.startLifetime = new ParticleSystem.MinMaxCurve(.7f, 1.5f); main.startSize = new ParticleSystem.MinMaxCurve(.025f, .06f); main.gravityModifier = .35f;
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, .78f, .32f), new Color(1f, .42f, .10f));
                var fade = sparks.colorOverLifetime; fade.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(1f, .35f, .1f), 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.9f, .5f), new GradientAlphaKey(0, 1) }); fade.color = g;
                spray = Particles("Express snow spray", new Vector3(0, .22f, -2.2f), dot, shader, 90);
                main = spray.main; main.startLifetime = new ParticleSystem.MinMaxCurve(.45f, .9f); main.startSize = new ParticleSystem.MinMaxCurve(.10f, .26f); main.gravityModifier = .9f; main.startColor = new Color(.86f, .90f, 1f, .5f);
                fade = spray.colorOverLifetime; fade.enabled = true; g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(.55f, 0), new GradientAlphaKey(0, 1) }); fade.color = g;
            }
            foreach (var light in GetComponentsInChildren<Light>(true)) if (light.name.StartsWith("Ice arcade", StringComparison.Ordinal)) arcade.Add((light, light.intensity));
            Debug.Log("[Starlight Cabaret] Train route: headlamp (was " + was.type + " " + was.intensity.ToString("F2") + " to " + was.range.ToString("F0") + " m)" + (shaft ? " with its shaft" : "") + ", firebox, " + (sparks ? "sparks and snow spray, " : "") + Grounds.LineLights.Count + " lanterns along the line, " + arcade.Count + " lights in the ice arcade");
        }

        ParticleSystem Particles(string name, Vector3 at, Texture2D dot, Shader shader, int most)
        {
            var go = new GameObject(name); go.transform.SetParent(engine, false); go.transform.localPosition = at;
            var system = go.AddComponent<ParticleSystem>(); system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = most; main.startSpeed = 0;
            var emission = system.emission; emission.enabled = false; var shape = system.shape; shape.enabled = false;
            var paint = new Material(shader) { name = name, mainTexture = dot }; owned.Add(paint);
            var renderer = go.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = paint; renderer.renderMode = ParticleSystemRenderMode.Billboard; renderer.shadowCastingMode = ShadowCastingMode.Off;
            system.Play(); return system;
        }

        float sparkDue, sprayDue;
        void LateUpdate()
        {
            if (!built || !engine) return;
            float dt = Mathf.Max(Time.deltaTime, .0001f);
            var moved = engine.position - last; last = engine.position;
            // (A teleport of the whole venue, or the first frame, is not the train running.)
            float now = moved.magnitude < 3f ? moved.magnitude / dt : 0; float before = speed; speed = Mathf.Lerp(speed, now, 1 - Mathf.Exp(-6 * dt)); Speed = speed;
            bool running = speed > .15f; pulled = Mathf.MoveTowards(pulled, speed > before + .002f && running ? 1 : 0, dt * (speed > before ? 2.5f : .6f));
            float lit = Mathf.Clamp01(speed / 1.2f);
            // The headlamp burns low at the platform and full on the road.
            headlamp.intensity = Mathf.Lerp(.9f, 3.4f, lit); HeadlampLit = headlamp.enabled && headlamp.intensity > .5f;
            if (shaft) { shaft.enabled = true; if (shaftPaint.HasProperty("_Color")) shaftPaint.SetColor("_Color", new Color(1, 1, 1, Mathf.Lerp(.45f, 1f, lit))); }
            float flicker = .82f + .18f * Mathf.PerlinNoise(Time.time * 7.3f, 3.1f);
            firebox.intensity = (running ? Mathf.Lerp(1.1f, 2.4f, pulled) : .7f) * flicker;
            var forward = -engine.forward; var up = Vector3.up;
            if (sparks && running)
            {
                // Sparks come thick when it pulls away and thin at a steady run.
                sparkDue += dt * Mathf.Lerp(3f, 38f, pulled);
                while (sparkDue >= 1) { sparkDue--; var p = new ParticleSystem.EmitParams { velocity = up * UnityEngine.Random.Range(1.6f, 3.2f) - forward * (speed * .55f) + UnityEngine.Random.insideUnitSphere * .55f }; sparks.Emit(p, 1); }
            }
            if (spray && speed > 1.6f)
            {
                sprayDue += dt * Mathf.Lerp(0, 46f, Mathf.InverseLerp(1.6f, 4.6f, speed));
                while (sprayDue >= 1)
                {
                    sprayDue--; float side = UnityEngine.Random.value < .5f ? -1 : 1;
                    var p = new ParticleSystem.EmitParams { position = spray.transform.position + engine.right * (side * .62f), velocity = engine.right * (side * UnityEngine.Random.Range(.6f, 1.6f)) + up * UnityEngine.Random.Range(.5f, 1.3f) + forward * (speed * .25f) };
                    spray.Emit(p, 1);
                }
            }
            // The lanterns of the line: each answers the engine as it comes up to it.
            float brightest = 0; var at = transform.InverseTransformPoint(engine.position);
            foreach (var (light, place, level) in Grounds.LineLights)
            {
                if (!light) continue; float away = Vector2.Distance(new Vector2(place.x, place.z), new Vector2(at.x, at.z));
                float lift = running ? Mathf.Exp(-away * away / 90f) : 0;
                light.intensity = Mathf.Lerp(light.intensity, level * (1 + 1.6f * lift), 1 - Mathf.Exp(-5 * dt)); light.range = 6.5f + 3f * lift; brightest = Mathf.Max(brightest, light.intensity);
            }
            BrightestLantern = brightest;
            foreach (var (light, level) in arcade)
            {
                if (!light) continue; float away = Vector3.Distance(transform.InverseTransformPoint(light.transform.position), at);
                float lift = running ? Mathf.Exp(-away * away / 120f) : 0; float breath = 1 + .25f * Mathf.Sin(Time.time * 2.1f + away);
                light.intensity = Mathf.Lerp(light.intensity, level * (1 + 2.2f * lift * breath), 1 - Mathf.Exp(-4 * dt));
            }
            // High on the western bank the sky is the show: the aurora flares while the train is up there, and once
            // a lap a star falls as it comes onto the bank.
            bool up2 = running && at.y > 3.6f && at.x < -20f;
            if (up2) { NightSky.Surge(.85f); if (!high && Time.time - starAt > 40f) { starAt = Time.time; NightSky.Fall(); } }
            high = up2;
        }
    }
}
