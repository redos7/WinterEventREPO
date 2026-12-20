using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace StarlightCabaret
{
    // The beat at the end of a room (2.25): the server keeps the team in the room for 3.5 s after a solve (2 s
    // after the time runs out) and says so in `rooms[i].finale`; every client that can see the room plays this.
    // A solve: the room floods with warm light, the game's own success sound, and the room's own flourish at the
    // thing that was done (a glitter burst at the chest's plinth, steam over the valves, a camera flash in the
    // wardrobe...). Out of time: the light sinks to a dull red. QuestRooms rings the bells, flares the beam and
    // writes the result line on the board; this is only the light, the sparks and the sound.
    // Cost while it plays: one point light (no shadows), at most one more for a flash, at most 60 particles per
    // burst (a few bursts), all destroyed with the beat.
    internal sealed class QuestPayoff : MonoBehaviour
    {
        // How a room type celebrates: the burst's colour, its style, and whether the room flashes like a camera.
        enum Burst { Glitter, Steam, Confetti, Sparks }
        static (Color colour, Burst burst, bool flash) Style(string type)
        {
            switch (type)
            {
                case "wardrobe": return (new Color(1f, .93f, .8f), Burst.Glitter, true);      // a group photograph
                case "relay": return (new Color(1f, .55f, .45f), Burst.Sparks, true);         // the darkroom's flash
                case "boiler": return (new Color(.92f, .95f, 1f), Burst.Steam, false);        // the whistle's steam
                case "pipes": return (new Color(.5f, .8f, 1f), Burst.Sparks, false);          // water lit up
                case "mirrors": return (new Color(1f, 1f, .85f), Burst.Sparks, false);        // the receiver blazes
                case "simon": return (new Color(1f, .85f, .45f), Burst.Glitter, false);       // all bells together
                case "deliver": case "reach": case "scale": return (new Color(1f, .8f, .35f), Burst.Glitter, false);
                case "cellar": return (new Color(1f, .75f, .4f), Burst.Glitter, false);        // the lights come on
                case "safe": return (new Color(1f, .8f, .35f), Burst.Glitter, false);         // gold behind the door
                case "snowman": return (new Color(.9f, .95f, 1f), Burst.Confetti, true);      // a photograph with the snowman
                case "loom": return (new Color(.38f, 1f, .81f), Burst.Glitter, false);
                case "curling": return (new Color(1f, .85f, .5f), Burst.Sparks, false);       // the house lights up
                default: return (new Color(1f, .82f, .5f), Burst.Confetti, false);
            }
        }

        Light flood, flash;
        float born, length, peak;
        bool solved, flashes;
        Color tint;

        /// Play the beat of a room at `centre` (size of the room), its flourish at each of `focus`, for `seconds`.
        internal static void Play(string type, bool solved, Vector3 centre, Vector3 size, Vector3[] focus, float seconds, bool sound=true)
        {
            var go = new GameObject("Quest payoff " + type);
            go.transform.position = centre + Vector3.up * Mathf.Clamp(size.y * .6f, 1.6f, 3.6f);
            var fx = go.AddComponent<QuestPayoff>();
            var (colour, burst, flash) = Style(type);
            fx.solved = solved; fx.length = Mathf.Clamp(seconds, 1f, 5f); fx.born = Time.time; fx.flashes = solved && flash;
            fx.tint = solved ? colour : new Color(.75f, .2f, .12f);
            fx.peak = solved ? 4.5f : 1.6f;
            fx.flood = go.AddComponent<Light>();
            fx.flood.type = LightType.Point; fx.flood.shadows = LightShadows.None; fx.flood.color = fx.tint; fx.flood.intensity = 0;
            fx.flood.range = Mathf.Clamp(Mathf.Max(size.x, size.z) * .9f, 6f, 16f);
            if (fx.flashes)
            {
                var f = new GameObject("Quest payoff flash"); f.transform.SetParent(go.transform, false);
                fx.flash = f.AddComponent<Light>(); fx.flash.type = LightType.Point; fx.flash.shadows = LightShadows.None;
                fx.flash.color = Color.white; fx.flash.range = fx.flood.range; fx.flash.intensity = 0;
            }
            if (solved)
            {
                foreach (var at in (focus ?? Array.Empty<Vector3>()).Take(6)) Emit(go.transform, at, colour, burst, focus.Length > 1 ? 18 : 60);
                if (sound) Success(centre);
            }
            Debug.Log("[Native Cabaret] QUEST PAYOFF " + type + " " + (solved ? "solved" : "failed") + " " + seconds.ToString("0.0") + " s, " + (focus?.Length ?? 0) + " flourish(es)");
            Destroy(go, fx.length + 1.5f);
        }

        void Update()
        {
            float t = Time.time - born;
            // Up in a quarter of a second, held, down over the last third (a fail sinks slowly from the start).
            float up = Mathf.Clamp01(t / .25f), down = solved ? Mathf.Clamp01((length - t) / (length * .35f)) : Mathf.Clamp01(1f - t / length);
            flood.intensity = peak * up * down;
            if (flash)
            {
                // Two camera flashes: at 0.1 s and 0.55 s, each a tenth of a second.
                float a = Mathf.Max(Pulse(t - .1f), Pulse(t - .55f));
                flash.intensity = 9f * a;
            }
        }
        static float Pulse(float t) => t < 0 || t > .12f ? 0 : 1f - t / .12f;

        static Material sparkMaterial;
        static Texture2D Dot()
        {
            var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false) { name = "Quest payoff dot", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(16, 16)) / 16f;
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d)));
                }
            tex.Apply(false, true);
            return tex;
        }
        /// One burst: a single short-lived particle system, no collisions, no lights.
        static void Emit(Transform parent, Vector3 at, Color colour, Burst burst, int count)
        {
            if (!sparkMaterial)
            {
                var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Particles/Standard Unlit");
                if (!shader) return;
                sparkMaterial = new Material(shader) { name = "Quest payoff sparks", mainTexture = Dot() };
            }
            var go = new GameObject("Quest payoff burst"); go.transform.SetParent(parent, true); go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.playOnAwake = false; main.loop = false; main.duration = .5f; main.maxParticles = Mathf.Min(60, count);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission; emission.rateOverTime = 0; emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Min(60, count)) });
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = .25f;
            switch (burst)
            {
                case Burst.Steam:
                    main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2f); main.startSpeed = new ParticleSystem.MinMaxCurve(.8f, 1.8f);
                    main.startSize = new ParticleSystem.MinMaxCurve(.35f, .7f); main.gravityModifier = -.12f;
                    main.startColor = new Color(colour.r, colour.g, colour.b, .45f);
                    shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 18f; go.transform.rotation = Quaternion.LookRotation(Vector3.up);
                    break;
                case Burst.Confetti:
                    main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f); main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
                    main.startSize = new ParticleSystem.MinMaxCurve(.05f, .1f); main.gravityModifier = .55f;
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, .35f, .35f), new Color(.45f, .85f, 1f));
                    shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 35f; go.transform.rotation = Quaternion.LookRotation(Vector3.up);
                    break;
                case Burst.Sparks:
                    main.startLifetime = new ParticleSystem.MinMaxCurve(.5f, 1f); main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 4f);
                    main.startSize = new ParticleSystem.MinMaxCurve(.04f, .09f); main.gravityModifier = .3f; main.startColor = colour;
                    break;
                default:
                    main.startLifetime = new ParticleSystem.MinMaxCurve(1f, 1.8f); main.startSpeed = new ParticleSystem.MinMaxCurve(.8f, 2.2f);
                    main.startSize = new ParticleSystem.MinMaxCurve(.04f, .08f); main.gravityModifier = -.05f; main.startColor = colour;
                    break;
            }
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, .2f));
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = sparkMaterial; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            ps.Play();
        }

        static Sound success; static bool looked;
        /// The game's own success sound: the extraction point's, else the shop machine's reward, else the menu's confirm.
        static void Success(Vector3 at)
        {
            if (!looked)
            {
                looked = true;
                bool Usable(Sound s) => s != null && s.Sounds != null && s.Sounds.Any(c => c);
                try
                {
                    var point = Resources.FindObjectsOfTypeAll<ExtractionPoint>().FirstOrDefault(p => p);
                    var s = point ? AccessTools.Field(typeof(ExtractionPoint), "soundSuccess")?.GetValue(point) as Sound : null;
                    if (Usable(s)) success = s;
                    if (success == null)
                    {
                        var machine = Resources.FindObjectsOfTypeAll<CosmeticShopMachineAnimator>().FirstOrDefault(m => m);
                        s = machine ? AccessTools.Field(typeof(CosmeticShopMachineAnimator), "soundScreenCurrencyReward")?.GetValue(machine) as Sound : null;
                        if (Usable(s)) success = s;
                    }
                }
                catch (Exception) { }
                Debug.Log("[Native Cabaret] QUEST PAYOFF sound: " + (success != null ? success.Sounds.First(c => c).name : "menu confirm"));
            }
            if (success != null) success.Play(at);
            else MenuManager.instance?.soundConfirm?.Play(at);
        }
    }
}
