using System;
using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The mine's light, dust, sparks and sounds.
    internal sealed partial class Prison
    {
        static readonly Color CrackGlow = new Color(.34f, .42f, .54f);
        static readonly Color Warm = new Color(1, .62f, .30f), Coal = new Color(.10f, .10f, .115f), Haze = new Color(.33f, .30f, .28f), Powder = new Color(.56f, .50f, .44f), Gold = new Color(1, .78f, .26f);
        readonly Dictionary<string, (Material paint, Color glow)> glows = new Dictionary<string, (Material, Color)>();
        readonly List<(float due, Action what)> later = new List<(float, Action)>();
        ParticleSystem sparks, dust, snow, motes;
        /// Crumbs of each wall are of what it is made of.
        readonly ParticleSystem[] crumbs = new ParticleSystem[Depths]; int chipDepth;
        ParticleSystem chips => crumbs[chipDepth] ? crumbs[chipDepth] : crumbs[0];
        Light lantern, stove, candle, lamp, nutLight, flash, struck;
        Transform swinging, beam;
        Vector2 swing, swings;
        float flashed = -9;
        Texture2D soft;

        void Soon(float seconds, Action what) => later.Add((Time.time + seconds, what));

        // ---- lights
        /// A lamp that is out is off altogether: it costs nothing then.
        readonly List<Light> lamps = new List<Light>();
        void Lamps() { foreach (var l in lamps) if (l) { bool on = l.intensity > .004f; if (l.enabled != on) l.enabled = on; } }
        Light Shine(string name, Transform parent, Vector3 at, Color colour, float power, float range, LightShadows shadows = LightShadows.None)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.localPosition = at;
            l.type = LightType.Point; l.color = colour; l.intensity = power; l.range = range; l.shadows = shadows; l.shadowStrength = .75f; l.shadowBias = .04f; lamps.Add(l);
            return l;
        }
        void BuildLights()
        {
            swinging = parts["Lantern"];
            lantern = Shine("Lantern light", swinging, new Vector3(0, -1.72f, 0), Warm, 1.35f, 10.5f, LightShadows.Soft);
            var oven = V2(plan["guard"]["stove"]);
            stove = Shine("Stove light", room, new Vector3(oven.x - .1f, .55f, oven.z), new Color(1, .40f, .13f), .9f, 4.5f);
            candle = Shine("Candle light", room, V(plan["mouse"]) + new Vector3(.25f, .55f, .55f), new Color(1, .66f, .34f), .75f, 3.4f);
            nutLight = Shine("Nut glow", room, Vector3.zero, Gold, 0, 2.6f);
            flash = Shine("Flash", room, Vector3.zero, Gold, 0, 9);
            struck = Shine("Blow light", room, Vector3.zero, Gold, 0, 2.2f);
            var moon = Shine("Moonlight", room, V(plan["shaft"]) + Vector3.up * 1.5f, new Color(.56f, .72f, 1), .5f, 9);
            moon.type = LightType.Spot; moon.spotAngle = 40; moon.transform.localRotation = Quaternion.Euler(88, 0, 0);
        }
        void HangLamp()
        {
            var body = lampBody = Thing("Lamp", guard.Hand);
            lamp = Shine("Guard's lamp", body, new Vector3(0, -.25f, 0), Warm, 1.1f, 5);
        }
        /// A thing of the mine to carry, throw or hold: its model under a node of its own.
        Transform Thing(string name, Transform parent)
        {
            var t = new GameObject("Mine " + name.ToLowerInvariant()).transform;
            t.SetParent(parent, false);
            Show(t.gameObject, props[name].mesh, props[name].paint, true);
            return t;
        }

        // ---- dust and sparks
        ParticleSystem Cloud(string name, int most, Material paint, float gravity, Action<ParticleSystem, ParticleSystemRenderer> more)
        {
            var go = new GameObject(name);
            go.transform.SetParent(room, false);
            var s = go.AddComponent<ParticleSystem>();
            s.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = s.main; main.loop = true; main.playOnAwake = true; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = most; main.startSpeed = 0; main.gravityModifier = gravity;
            var emission = s.emission; emission.enabled = false;
            var shape = s.shape; shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = paint; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off;
            more(s, r);
            return s;
        }
        static Gradient Fade(params (float at, float alpha)[] keys)
        {
            var g = new Gradient();
            var alphas = new GradientAlphaKey[keys.Length];
            for (int i = 0; i < keys.Length; i++) alphas[i] = new GradientAlphaKey(keys[i].alpha, keys[i].at);
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, alphas);
            return g;
        }
        void BuildFx()
        {
            soft = new Texture2D(32, 32, TextureFormat.RGBA32, true) { name = "Mine speck", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
            {
                float a = (x - 15.5f) / 16, b = (y - 15.5f) / 16;
                soft.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1.25f * Mathf.Exp(-3.6f * (a * a + b * b)) - .1f)));
            }
            soft.Apply(true, true); owned.Add(soft);
            var paint = new Material(Shader.Find("Sprites/Default")) { name = "Mine specks", mainTexture = soft }; owned.Add(paint);

            sparks = Cloud("Sparks", 500, paint, 1.1f, (s, r) =>
            {
                r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .035f; r.lengthScale = 1.4f;
                var fade = s.colorOverLifetime; fade.enabled = true; fade.color = Fade((0, 1), (.6f, .9f), (1, 0));
                var hit = s.collision; hit.enabled = true; hit.type = ParticleSystemCollisionType.World; hit.bounce = .45f; hit.dampen = .35f; hit.quality = ParticleSystemCollisionQuality.Medium; hit.collidesWith = 1;
            });
            dust = Cloud("Coal dust", 700, paint, .012f, (s, r) =>
            {
                var fade = s.colorOverLifetime; fade.enabled = true; fade.color = Fade((0, 0), (.08f, 1), (.45f, .55f), (1, 0));
                var grow = s.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, .45f, 1, 1.9f));
                var slow = s.limitVelocityOverLifetime; slow.enabled = true; slow.drag = 2.4f; slow.limit = 20;
                var turn = s.rotationOverLifetime; turn.enabled = true; turn.z = new ParticleSystem.MinMaxCurve(-.4f, .4f);
            });
            for (int d = 0; d < Depths; d++)
            {
                bool own = props.TryGetValue("Chip.d" + d, out var bit); if (!own) { if (d > 0) continue; bit = props["Lump0"]; }
                crumbs[d] = Cloud("Chips " + d, d == 0 ? 520 : 420, own ? LumpPaint(d) : bit.paint, 1.3f, (s, r) =>
            {
                r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = bit.mesh; r.alignment = ParticleSystemRenderSpace.World; r.receiveShadows = true;
                var main = s.main; main.startRotation3D = true;
                var hit = s.collision; hit.enabled = true; hit.type = ParticleSystemCollisionType.World; hit.bounce = new ParticleSystem.MinMaxCurve(.2f, .5f); hit.dampen = .32f; hit.quality = ParticleSystemCollisionQuality.High; hit.collidesWith = 1; hit.radiusScale = .8f;
                var turn = s.rotationBySpeed; turn.enabled = true; turn.separateAxes = true; turn.range = new Vector2(0, 5);
                turn.x = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0, 1, 11)); turn.y = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0, 1, 6)); turn.z = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0, 1, 9));
                var small = s.sizeOverLifetime; small.enabled = true; small.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 1), new Keyframe(.85f, 1), new Keyframe(1, 0)));
            });
            }
            snow = Cloud("Snow down the shaft", 260, paint, 0, (s, r) =>
            {
                s.transform.localPosition = V(plan["shaft"]) + Vector3.up * .5f;
                var main = s.main; main.prewarm = true; main.startLifetime = new ParticleSystem.MinMaxCurve(8, 10); main.startSize = new ParticleSystem.MinMaxCurve(.012f, .034f); main.startColor = new Color(.80f, .89f, 1, .85f);
                var emission = s.emission; emission.enabled = true; emission.rateOverTime = 24;
                var shape = s.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = .8f; shape.rotation = new Vector3(90, 0, 0);
                var way = s.velocityOverLifetime; way.enabled = true; way.space = ParticleSystemSimulationSpace.World;
                way.x = new ParticleSystem.MinMaxCurve(-.07f, .07f); way.y = new ParticleSystem.MinMaxCurve(-.72f, -.5f); way.z = new ParticleSystem.MinMaxCurve(-.07f, .07f);
                var gust = s.noise; gust.enabled = true; gust.strength = .16f; gust.frequency = .5f; gust.scrollSpeed = .15f;
                var fade = s.colorOverLifetime; fade.enabled = true; fade.color = Fade((0, 0), (.1f, 1), (.86f, 1), (1, 0));
                var hit = s.collision; hit.enabled = true; hit.type = ParticleSystemCollisionType.World; hit.bounce = 0; hit.dampen = 1; hit.lifetimeLoss = .4f; hit.quality = ParticleSystemCollisionQuality.Medium; hit.collidesWith = 1;
            });
            motes = Cloud("Motes in the lamplight", 520, paint, 0, (s, r) =>
            {
                s.transform.localPosition = new Vector3(1, 2.1f, 1.2f);
                var main = s.main; main.prewarm = true; main.startLifetime = new ParticleSystem.MinMaxCurve(7, 13); main.startSize = new ParticleSystem.MinMaxCurve(.006f, .015f); main.startColor = new Color(1, .80f, .55f, .38f);
                var emission = s.emission; emission.enabled = true; emission.rateOverTime = 13;
                var shape = s.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(9, 3.4f, 8);
                var gust = s.noise; gust.enabled = true; gust.strength = .07f; gust.frequency = .35f;
                var fade = s.colorOverLifetime; fade.enabled = true; fade.color = Fade((0, 0), (.3f, 1), (.7f, 1), (1, 0));
            });

            // The shaft of moonlight: one soft sheet that always faces the eye.
            var sheet = new Texture2D(32, 32, TextureFormat.RGBA32, true) { name = "Moonbeam", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
            {
                float a = (x - 15.5f) / 15.5f, up = y / 31f;
                sheet.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1 - a * a) * Mathf.Clamp01(1 - a * a) * Mathf.SmoothStep(0, 1, up * 1.5f) * (.35f + .65f * up)));
            }
            sheet.Apply(true, true); owned.Add(sheet);
            var ray = new Material(Shader.Find("Sprites/Default")) { name = "Moonbeam", mainTexture = sheet, color = new Color(.55f, .70f, 1, .42f) }; owned.Add(ray);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(quad.GetComponent<Collider>());
            quad.name = "Moonbeam"; beam = quad.transform; beam.SetParent(room, false);
            beam.localPosition = V(plan["shaft"]) + Vector3.down * 2.3f; beam.localScale = new Vector3(2.1f, 5.2f, 1);
            var drawn = quad.GetComponent<MeshRenderer>(); drawn.sharedMaterial = ray; drawn.shadowCastingMode = ShadowCastingMode.Off; drawn.receiveShadows = false;
        }

        static Vector3 Scatter(float by) => UnityEngine.Random.insideUnitSphere * by;
        void Spark(Vector3 at, Vector3 away, int count, float pace, Color? colour = null, float size = .016f)
        {
            for (int i = 0; i < count; i++)
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = Middle + at + Scatter(.02f), velocity = (away + Scatter(.95f)).normalized * pace * UnityEngine.Random.Range(.35f, 1.15f), startSize = size * UnityEngine.Random.Range(.6f, 1.4f),
                    startLifetime = UnityEngine.Random.Range(.18f, .75f), startColor = Color.Lerp(colour ?? new Color(1, .70f, .30f), Color.white, UnityEngine.Random.Range(0, .5f))
                }, 1);
        }
        void Dust(Vector3 at, Vector3 away, int count, float size, float alpha, Color? colour = null, float spread = .12f, float life = 2.6f)
        {
            for (int i = 0; i < count; i++)
            {
                var c = Color.Lerp(colour ?? Haze, Coal, UnityEngine.Random.Range(0, .55f)); c.a = alpha * UnityEngine.Random.Range(.6f, 1);
                dust.Emit(new ParticleSystem.EmitParams
                {
                    position = Middle + at + Scatter(spread), velocity = away * UnityEngine.Random.Range(.3f, 1.1f) + Scatter(.5f), startSize = size * UnityEngine.Random.Range(.6f, 1.3f),
                    startLifetime = life * UnityEngine.Random.Range(.6f, 1.3f), startColor = c, rotation = UnityEngine.Random.Range(0, 360)
                }, 1);
            }
        }
        void Chip(Vector3 at, Vector3 away, int count, float size, float pace)
        {
            for (int i = 0; i < count; i++)
                chips.Emit(new ParticleSystem.EmitParams
                {
                    position = Middle + at + Scatter(.05f), velocity = (away + Scatter(.8f) + Vector3.up * .5f) * pace * UnityEngine.Random.Range(.4f, 1.1f), startSize = size * UnityEngine.Random.Range(.5f, 1.5f),
                    startLifetime = UnityEngine.Random.Range(3f, 6f), startColor = Color.white, rotation3D = Scatter(180)
                }, 1);
        }
        /// Out of the ceiling, over a place.
        void Shaken(Vector3 at, float strength)
        {
            for (int i = 0; i < 1 + (int)(strength * 5); i++)
            {
                var from = new Vector3(Mathf.Clamp(at.x + UnityEngine.Random.Range(-2.2f, 2.2f), -7.5f, 7.5f), 4.7f, Mathf.Clamp(at.z + UnityEngine.Random.Range(-3f, .4f), -3.8f, 6));
                Dust(from, Vector3.down * 1.4f, 2, .3f, .20f * strength + .06f, null, .2f, 3.2f);
                Chip(from, Vector3.down, UnityEngine.Random.Range(0, 3), .012f, .5f);
            }
        }
        void Sway(Vector3 from, float strength)
        {
            var off = V(plan["lantern"]) - from; off.y = 0;
            swings += new Vector2(off.x, off.z).normalized * strength;
        }
        void Flash(Vector3 at, Color colour, float power) { flash.transform.localPosition = at; flash.color = colour; flash.intensity = power; flashed = Time.time; }
        /// A soft light on the coal where a good blow went in: it swells and dies, never a flash.
        void Glow(Vector3 at, Color colour, float power) { struck.transform.localPosition = at; struck.color = colour; struckTo = Mathf.Max(struckTo * .5f, power); }
        float struckTo;
        static void Kick(float amount, float seconds = .1f)
        {
            try { if (GameDirector.instance && GameDirector.instance.CameraImpact) GameDirector.instance.CameraImpact.Shake(amount, seconds); } catch (Exception) { }
        }
        void KickNear(Vector3 at, float amount, float far)
        {
            try { if (GameDirector.instance && GameDirector.instance.CameraImpact) GameDirector.instance.CameraImpact.ShakeDistance(amount, 1, far, Middle + at, .1f); } catch (Exception) { }
        }

        void Effects(double now, float dt)
        {
            for (int i = later.Count - 1; i >= 0; i--) if (later[i].due <= Time.time) { var what = later[i].what; later.RemoveAt(i); what(); }

            float t = Time.time;
            // The lantern is a weight on 1.9 m of chain; the air of the shaft keeps it from hanging quite still.
            swings += (-5.2f * swing - .42f * swings + .05f * new Vector2(Mathf.Sin(t * .83f), Mathf.Cos(t * .61f))) * dt;
            swing += swings * dt;
            swing = Vector2.ClampMagnitude(swing, .55f);
            swinging.localRotation = Quaternion.Euler(-swing.y * Mathf.Rad2Deg, 0, swing.x * Mathf.Rad2Deg);
            // Its glass glows and so is a part of its own: round the same pivot.
            var glass = parts["Glow.lantern"];
            glass.localRotation = swinging.localRotation;
            glass.localPosition = swinging.localPosition - swinging.localRotation * swinging.localPosition;
            float gutter = .93f + .10f * Mathf.PerlinNoise(t * 5.3f, .3f), fire = .72f + .5f * Mathf.PerlinNoise(t * 6.1f, 7.7f), wick = .8f + .35f * Mathf.PerlinNoise(t * 7.7f, 3.1f);
            lantern.intensity = 1.35f * gutter * (1 - dark) * (1 - .55f * dip); stove.intensity = .9f * fire; candle.intensity = .75f * wick; if (lamp) lamp.intensity = 1.1f * (.94f + .1f * Mathf.PerlinNoise(t * 4.7f, 5.5f));
            Tint("lantern", gutter * (1 - .97f * dark)); Tint("ember", fire); Tint("flame", wick);
            for (int i = 0; i < Bulbs.Length; i++) Tint(Bulbs[i], .62f + .38f * Mathf.Sin(t * 1.9f + i * Mathf.PI / 2));
            struckTo = Mathf.MoveTowards(struckTo, 0, dt * 2.6f); struck.intensity = Mathf.Lerp(struck.intensity, struckTo, 1 - Mathf.Exp(-dt * 22));
            flash.intensity = Mathf.MoveTowards(flash.intensity, 0, dt * 14 * Mathf.Max(.4f, flash.intensity));

            int nut = (int?)jail["nut"] ?? -1;
            Vector3 at = default;
            bool shown = nut >= 0 && NativeProps.Where(((int?)NativeCabaretClient.World?["snow"]?["first"] ?? -999) + nut, out at) && Contains(at);
            if (shown) { nutLight.transform.position = at + Vector3.up * .15f; if (UnityEngine.Random.value < dt * 5) Spark(at - Middle, Vector3.up, 1, .5f, Gold, .012f); }
            nutLight.intensity = Mathf.MoveTowards(nutLight.intensity, shown ? .9f + .25f * Mathf.Sin(t * 3) : 0, dt * 3);

            var eye = Camera.main;
            if (eye) { var to = beam.position - eye.transform.position; to.y = 0; if (to.sqrMagnitude > .01f) beam.rotation = Quaternion.LookRotation(to); }
            Airs(); Lamps();
        }
        static readonly string[] Bulbs = { "red", "green", "gold", "blue" };
        void Tint(string name, float by) { if (glows.TryGetValue(name, out var g)) g.paint.SetColor("_EmissionColor", g.glow * by); }

        // ---- what is heard
        static readonly string[] Recorded = { "coal", "heavy", "stone", "break", "hopper", "chute", "keys", "step", "jaw", "squeak", "pipe", "mug", "drip" };
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly AudioSource[] voices = new AudioSource[18];
        AudioSource air, oven;
        float dripAt;
        IEnumerable LoadSounds()
        {
            foreach (string name in Recorded) { clips[name] = Recording("prison-" + name); yield return null; }
            foreach (var (kind, file, most) in Families)
            {
                var of = new List<AudioClip>();
                for (int n = 1; n <= most; n++) { string one = most == 1 ? file : file + "-" + n; if (Have(one)) { of.Add(Recording(one)); yield return null; } }
                if (of.Count > 0) takes[kind] = of.ToArray();
            }
            for (int n = 1; n <= 8; n++) if (Have("prison-step-" + n)) { clips["step" + n] = Recording("prison-step-" + n); yield return null; }
            if (Have("prison-hum")) { hum = Voice("Charged pick", place, 6, 0); hum.loop = true; hum.clip = Recording("prison-hum"); yield return null; }
            if (Have("prison-tremble")) { tremble = Voice("The wall before the heart", place, 14, 0); tremble.loop = true; tremble.clip = Recording("prison-tremble"); tremble.transform.localPosition = new Vector3(0, 2, 6); yield return null; }
            if (Have("prison-roll")) { rolling = Voice("Cart wheels", place, 18, 0); rolling.loop = true; rolling.clip = Recording("prison-roll"); yield return null; }
            if (Have("prison-glint-find")) { shimmer = Voice("Something behind the coal", place, 7, 0); shimmer.loop = true; shimmer.clip = Recording("prison-glint-find"); yield return null; }
            if (Have("prison-chalk-line")) { scratch = Voice("Chalk on the slate", place, 9, 0); scratch.loop = true; scratch.clip = Recording("prison-chalk-line"); yield return null; }
            if (Have("prison-rag")) { rubbing = Voice("Rag on the slate", place, 8, 0); rubbing.loop = true; rubbing.clip = Recording("prison-rag"); yield return null; }
            if (Have("prison-box-tune")) { boxTune = Voice("Music box", place, 12, .9f); boxTune.clip = Recording("prison-box-tune"); boxTune.transform.localPosition = V(Duo["big"][0]); yield return null; }
            for (int i = 0; i < voices.Length; i++) voices[i] = Voice("Mine voice", place, 22, 0);
            air = Voice("Air of the mine", place, 60, .5f); air.spatialBlend = 0; air.loop = true; air.clip = Recording("prison-air"); yield return null;
            oven = Voice("Stove", place, 9, .5f); oven.loop = true; oven.clip = FireKit.Clip("fire_stove_loop");
            oven.transform.localPosition = stove.transform.localPosition;
        }
        AudioClip Recording(string name)
        {
            try { return EventFoley.Effect(name, owned); } catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] " + e.Message); return null; }
        }
        static AudioSource Voice(string name, Transform parent, float far, float loud)
        {
            var s = new GameObject(name).AddMapSound();
            s.transform.SetParent(parent, false);
            s.spatialBlend = 1; s.dopplerLevel = 0; s.minDistance = 1.8f; s.maxDistance = far; s.rolloffMode = AudioRolloffMode.Linear; s.volume = loud;
            return s;
        }
        // Sounds with several takes, never the same one twice running; what the art has not brought yet is played by something near it.
        readonly Dictionary<string, AudioClip[]> takes = new Dictionary<string, AudioClip[]>();
        readonly Dictionary<string, int> took = new Dictionary<string, int>();
        static readonly (string kind, string file, int most)[] Families = { ("chalktap", "prison-chalk-tap", 3), ("wedgeset", "prison-wedge-set", 3), ("dzing", "prison-dzing", 3), ("grind", "prison-grind", 1), ("blockfall", "prison-blockfall", 1), ("bigfound", "prison-bigfind", 1), ("boxwind", "prison-box-wind", 1), ("boxend", "prison-box-end", 1), ("blockcrack1", "prison-blockcrack-1", 1), ("blockcrack2", "prison-blockcrack-2", 1), ("blockcrack3", "prison-blockcrack-3", 1), ("starswitch", "prison-star-switch", 1), ("horn", "prison-horn", 3), ("horse", "prison-horse", 1), ("shipbell", "prison-shipbell", 1), ("wedgehit1", "prison-wedge-1", 1), ("wedgehit2", "prison-wedge-2", 1), ("wedgehit3", "prison-wedge-3", 1), ("wedgehit4", "prison-wedge-4", 1), ("wedgehit5", "prison-wedge-5", 1), ("wedgehit6", "prison-wedge-6", 1), ("wedgehit7", "prison-wedge-7", 1), ("wedgehit8", "prison-wedge-8", 1), ("chalkend", "prison-chalk-end", 1), ("dice", "prison-dice", 6), ("dicesoft", "prison-dice-soft", 3), ("dicecup", "prison-dice-cup", 1), ("hatch", "prison-hatch", 2), ("tea", "prison-hatch-tea", 3), ("bite", "prison-bite", 3), ("robe", "prison-robe", 2), ("visitdoor", "prison-visit-door", 1), ("heavy", "prison-blow0", 8), ("coal", "prison-tap0", 8), ("fall", "prison-fall0", 4), ("crumbs", "prison-crumbs", 4), ("clean", "prison-clean", 6), ("load", "prison-load", 6), ("tip", "prison-tip", 1), ("stop", "prison-stop", 1), ("collapse", "prison-collapse", 4), ("charged", "prison-charged", 1), ("heart", "prison-heart", 1), ("pick1", "prison-pick-1", 1), ("pick2", "prison-pick-2", 1), ("pick3", "prison-pick-3", 1), ("canary", "prison-canary", 6), ("charmring", "prison-charm-ring", 1), ("charmtick", "prison-charm-tick", 1), ("cartbell", "prison-cart-bell", 3) };
        static bool Have(string name) => typeof(EventFoley).Assembly.GetManifestResourceInfo("CabaretAudio.foley-" + name + ".wav") != null;
        AudioClip Take(string what)
        {
            if (!takes.TryGetValue(what, out var of)) return null;
            int last = took.TryGetValue(what, out int was) ? was : -1, n = UnityEngine.Random.Range(0, of.Length);
            if (n == last) n = (n + 1) % of.Length;
            took[what] = n; return of[n];
        }
        static readonly float[] Scale = { 1, 9 / 8f, 5 / 4f, 3 / 2f, 5 / 3f, 2, 9 / 4f, 5 / 2f };
        bool Play(string what, Vector3 at, float loud, float pitch = 1, bool exact = false, float wait = 0)
        {
            var take = Take(what);
            if (!take && Likened(ref what, ref pitch, ref loud)) take = Take(what);
            if (!take && what.StartsWith("step", StringComparison.Ordinal)) { if (!clips.TryGetValue(what, out take)) { pitch *= Scale[what[4] - '1'] * 1.0f; take = QuestReplaceKit.Ding; } }
            if (!take) switch (what)
            {
                case "fall": case "collapse": case "charged": case "heart": case "pick1": case "pick2": case "pick3": return false;
                case "crumbs": what = "coal"; pitch *= 1.7f; loud *= .5f; break;
                case "clean": what = "stone"; pitch *= 1.55f; loud *= .6f; break;
                case "glimmer": return Play("step6", at, loud * .5f, 2, true) && Play("step8", at, loud * .35f, 2, true);
                case "ready": what = "stone"; pitch *= 2.4f; break;
                case "chalktap": what = "chalk"; pitch *= 1.6f; loud *= .5f; break;
                case "chalkend": case "wedgeset": case "dzing": case "grind": case "blockfall": case "bigfound": case "boxwind": case "boxend": case "blockcrack1": case "blockcrack2": case "blockcrack3": case "starswitch": case "horn": case "horse": case "shipbell": return false;
                case string hit when hit.StartsWith("wedgehit", StringComparison.Ordinal): return false;
            }
            AudioClip clip = take ? take : what switch
            {
                "bars" => QuestReplaceKit.Clang, "creak" => QuestReplaceKit.Creak, "slam" => QuestReplaceKit.Slam, "bell" => QuestReplaceKit.Ding, "thud" => QuestReplaceKit.Thud,
                "rumble" => QuestReplaceKit.Rumble, "chalk" => QuestReplaceKit.Paper, "clack" or "clap" => clips["jaw"], "stomp" => clips["step"], _ => clips.TryGetValue(what, out var own) ? own : null
            };
            if (!clip) return false;
            if (what == "clap") pitch *= 1.7f; else if (what == "clack") pitch *= 1.12f; else if (what == "stomp") pitch *= .78f;
            AudioSource free = null; float oldest = float.MinValue;
            foreach (var v in voices)
            {
                if (!v.isPlaying) { free = v; break; }
                if (v.time > oldest) { oldest = v.time; free = v; }
            }
            free.transform.localPosition = at; free.clip = clip; free.volume = Mathf.Clamp01(loud); free.pitch = exact ? pitch : pitch * UnityEngine.Random.Range(.95f, 1.05f); if (wait > 0) free.PlayDelayed(wait); else free.Play();
            return true;
        }
        void Airs()
        {
            if (!air.isPlaying) air.Play();
            if (!oven.isPlaying) oven.Play();
            if (Time.time < dripAt) return;
            dripAt = Time.time + UnityEngine.Random.Range(2.5f, 9);
            var at = new Vector3(UnityEngine.Random.Range(-7f, 5f), .1f, UnityEngine.Random.Range(-3f, 6f));
            if (UnityEngine.Random.value < .5f) at = new Vector3(5.3f, .1f, 2.2f);
            Play("drip", at, .35f);
        }
        void Hush()
        {
            if (air && air.isPlaying) { air.Stop(); oven.Stop(); }
            later.Clear(); if (playing >= 0) { lively = 0; Silence(); } if (rolling) rolling.Stop(); if (shimmer) shimmer.Stop(); if (hum) hum.Stop(); if (tremble) tremble.Stop(); if (scratch) scratch.Stop(); if (boxTune) boxTune.Stop(); if (rubbing) rubbing.Stop();
            foreach (var p in loose) if (p != null) p.Coming = false;
        }
        void GuardHeard(string what, Vector3 at, float loud)
        {
            Play(what, at + Vector3.up * .2f, loud);
            if (what == "stomp") { Dust(at + Vector3.up * .05f, Vector3.up * .3f, 4, .22f, .22f); KickNear(at, 1, 7); }
        }
    }
}
