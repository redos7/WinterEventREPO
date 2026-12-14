using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The room sends the ending tick and the chosen duration. Evaluate the entire picture at the room's time, including
    // the history of each trail, so a late arrival sees the same sky without replaying past sounds.
    internal sealed partial class HallFireworks : MonoBehaviour
    {
        internal const int MinSeconds = 8, MaxSeconds = 60, DefaultSeconds = 16;
        const float Ascent = 1.28f;
        static int? Seconds => (int?)NativeCabaretClient.World?["stage_roles"]?["fireworks_seconds"];
        internal static bool Adjustable => Seconds.HasValue;
        static ulong? End => (ulong?)NativeCabaretClient.World?["stage_roles"]?["fireworks_until"];
        internal static bool Supported => End.HasValue;
        internal static float Remaining => (float)System.Math.Max(0, ((double)(End ?? 0) - NativeCabaretClient.FestiveTick) / NativeCabaretClient.TickHz);

        // Same display over Ledyanka, turned towards the western bank. Its
        // room timestamp is independent of the host's show over the stage.
        bool village;
        internal static void OverVillage(Transform root)
        {
            var go = new GameObject("Fireworks over Ledyanka");
            go.transform.SetParent(root, false);
            go.transform.localRotation = Quaternion.Euler(0, -90, 0);
            go.transform.localPosition = Vector3.up * 2;
            go.AddComponent<HallFireworks>().village = true;
        }

        // Keep the figures fixed in the world, pitched towards their audience.
        Vector3 FigureUp => village ? new Vector3(0, .95f, -.31f) : new Vector3(0, .76f, -.65f);

        ParticleSystem sky;
        ParticleSystem.Particle[] points;
        Material glow;
        Texture2D mask;
        Light spill;
        int count;
        ulong show;
        float elapsed;
        void LateUpdate()
        {
            if (village)
            {
                int stamp = RouteSights.VillageShow;
                const int duration = 12;
                float age = stamp == 0 ? duration : PostRules.Age(CabaretNetwork.Timestamp, stamp);
                Frame(unchecked((uint)stamp), duration, age);
            }
            else
            {
                ulong end = NativeCabaretClient.Viewing ? End ?? 0 : 0;
                int duration = Mathf.Clamp(Seconds ?? DefaultSeconds, MinSeconds, MaxSeconds);
                Frame(end, duration, end == 0 ? duration : Mathf.Max(0, duration - Remaining));
            }
        }

        void Frame(ulong id, int duration, float age)
        {
            if (id == 0 || age >= duration)
            {
                if (show != 0) ClearShow();
                return;
            }
            if (!sky) Prepare();
            if (id != show)
            {
                ClearShow();
                show = id;
                Score = Arrange(duration);
                // Joining halfway through should not replay a recent lift or report.
                elapsed = age;
                Draw(age, age);
                return;
            }
            // Smooth the 50 Hz clock without running backwards on a late motion packet.
            float next = elapsed + Time.unscaledDeltaTime;
            if (Mathf.Abs(age - next) > .12f) next = age;
            else next = Mathf.Lerp(next, age, .15f);
            next = Mathf.Max(elapsed, next);
            Draw(next, elapsed);
            elapsed = next;
        }

        void Prepare()
        {
            var go = new GameObject("Firework stars");
            go.transform.SetParent(transform, false);
            sky = go.AddComponent<ParticleSystem>();
            sky.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            points = new ParticleSystem.Particle[16000];
            var main = sky.main;
            main.playOnAwake = false;
            main.maxParticles = points.Length;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var emission = sky.emission; emission.enabled = false;
            var shader = FestiveShaders.Find("StarlightCabaret/Spark", Shader.Find("Sprites/Default"));
            glow = new Material(shader) { name = "Sky sparks" };
            if (!glow.HasProperty("_Form"))
            {
                mask = new Texture2D(32, 32, TextureFormat.RGBA32, false);
                for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
                {
                    float r2 = new Vector2(x - 15.5f, y - 15.5f).sqrMagnitude;
                    mask.SetPixel(x, y, new Color(1, 1, 1, Mathf.Exp(-r2 / 42)));
                }
                mask.Apply(false, true);
                glow.mainTexture = mask;
            }
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = glow;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.maxParticleSize = 1;
            PrepareTrails();
            spill = new GameObject("Firework light").AddComponent<Light>();
            spill.transform.SetParent(transform, false);
            spill.type = LightType.Point;
            spill.range = 39;
            spill.enabled = false;
            PrepareSound();
        }

        void Draw(float now, float previous)
        {
            count = 0;
            BeginTrails();
            Listen(now);
            spill.enabled = false;
            for (int i = 0; i < Score.Length; i++)
            {
                var b = Score[i];
                float t = now - b.At;
                if (now < b.Launch || t > 3.4f) continue;
                Sound(b, i, now, previous);
                if (t < 1.4f) Comet(b, t);
                if (t < 0) continue;
                Smoke(b, t);
                if (t < .42f)
                {
                    float heat = Mathf.Exp(-9 * t) * Mathf.Min(1, b.Radius / 8);
                    Dot(b.Centre, b.Radius * 1.72f + t * 14, b.Tint, .46f * heat);
                    Dot(b.Centre, 6 + t * 4, Pearl, heat);
                    spill.transform.localPosition = b.Centre;
                    spill.enabled = true;
                    spill.color = Color.Lerp(b.Tint, Color.white, .24f);
                    spill.intensity = 9f * heat;
                }
                Bloom(b, t);
            }
            filaments.Upload();
            vapour?.Upload();
            sky.SetParticles(points, count);
        }

        void Dot(Vector3 at, float width, Color tint, float alpha)
        {
            if (count >= points.Length || alpha < .008f) return;
            tint.a = Mathf.Min(1, alpha);
            points[count++] = new ParticleSystem.Particle {
                position = at, startSize = width, startColor = tint, startLifetime = 1, remainingLifetime = 1
            };
        }

        static Vector3 Lift(Burst b, float u)
        {
            var p = Vector3.Lerp(b.Start, b.Centre, u);
            p.y += 7 * u * (1 - u);
            p.x += .11f * Mathf.Sin(u * 16 + b.At) * Mathf.Sin(u * Mathf.PI);
            return p;
        }

        void Comet(Burst b, float t)
        {
            float age = Mathf.Max(0, t + Ascent);
            if (t < 0)
            {
                var tip = Lift(b, age / Ascent);
                Dot(tip, .53f, Color.white, 1);
                Dot(tip, 2.4f, Gold, .28f);
                Haze(Mask.Flash, tip, 3.2f, b.At, Pearl, .92f);
                for (int j = 0; j <= 14; j++)
                {
                    float f = j / 14f;
                    var p = Lift(b, (age - f * Mathf.Min(age, .48f)) / Ascent);
                    var side = Vector3.Cross(p - eye, b.Centre - b.Start).normalized;
                    filaments.Pair(p, side * (.14f - .08f * f), Color.Lerp(Pearl, Copper, f), 1 - f, j > 0);
                }
            }
            // Sparks and puffs leave the comet at fixed times and continue after it opens.
            for (int j = 0; j < 192; j++)
            {
                float u = j / 192f, lag = age - u * Ascent;
                if (lag < 0) break;
                var p = Lift(b, u);
                if (j % 9 == 0)
                {
                    var wind = new Vector3(.6f * lag, .22f * lag, 0);
                    float lit = .13f + .21f * Mathf.Exp(-4 * lag);
                    Haze(Mask.Plume, p + wind, 1.2f + lag * 2, -.68f + .19f * Mathf.Sin(j),
                        Color.Lerp(Pearl, b.Tint, .42f), lit * Mathf.Clamp01(1.4f - lag));
                }
                float seed = Noise(j + 781);
                float hot = 1 - lag / (.32f + .46f * seed);
                if (hot <= 0) continue;
                p += new Vector3(Mathf.Sin(j * 2.4f), 1.3f - 3 * lag, Mathf.Cos(j * 4.1f)) * lag;
                Dot(p, .09f + .15f * seed, j % 4 == 0 ? Pearl : Gold, hot);
            }
        }

        // Independent repeatable variation for direction, drag, ignition and burnout.
        static float Noise(int key)
        {
            uint n = unchecked((uint)key * 0x9e3779b9u);
            n = unchecked((n ^ (n >> 16)) * 0x7feb352du);
            return ((n ^ (n >> 15)) & 65535) / 65535f;
        }

        // Uniform spiral on a sphere. A ring lies in the audience's viewing plane,
        // tipped back to account for the angle through the glass roof.
        static Vector3 Sphere(int i, int n)
        {
            float y = 1 - (2 * i + 1f) / n, r = Mathf.Sqrt(1 - y * y), a = i * 2.399963f;
            return new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a));
        }
        static Vector3 Path(Vector3 ray, float t, float speed)
        {
            var p = ray * (1 - speed);
            p.y -= 1.6f * t * t;
            p.x += .25f * t * t;
            return p;
        }

        // A six-armed ice crystal unfolding inside the two rings.
        void Crystal(Burst b, float t)
        {
            float fade = Mathf.Clamp01((1.6f - t) * 2.4f);
            var centre = b.Centre + Path(Vector3.zero, t, 0);
            float radius = b.Radius * .47f * (1 - Mathf.Exp(-2.25f * t));
            for (int arm = 0; arm < 6; arm++)
            {
                float angle = arm * Mathf.PI / 3 + t * .18f;
                Vector3 spoke = Radial(angle);
                Vector3 across = Radial(angle + Mathf.PI / 2);
                for (int j = 1; j <= 18; j++)
                {
                    var p = centre + spoke * (radius * j / 18);
                    float drift = Mathf.Max(0, t - .8f);
                    p += Sphere(arm * 18 + j - 1, 108) * (drift * drift * 2.2f);
                    filaments.Pair(p, across * .057f, Ice, .36f * fade * fade, j > 1);
                    Dot(p, .27f, Ice, fade * (.83f + .17f * Mathf.Sin(j * 83 + t * 21)));
                    if (j == 18)
                    {
                        Dot(p, .56f, Color.white, fade);
                        Haze(Mask.Flash, p, 3.5f, angle, Ice, fade);
                    }
                    if (j != 7 && j != 11) continue;
                    for (int side = -1; side <= 1; side += 2)
                        for (int k = 1; k <= 5; k++)
                            Dot(p + (spoke + across * side) * (radius * k * .038f), .27f, Color.white, fade * .82f);
                }
            }
        }

        void Bloom(Burst b, float t)
        {
            switch (b.Form)
            {
                case Shape.Palm: Palm(b, t); return;
                case Shape.Spiral: Spiral(b, t); return;
                case Shape.Star: Star(b, t); return;
            }
            bool willow = b.Form == Shape.Willow, rings = b.Form == Shape.Rings, split = b.Form == Shape.Crackle;
            int n = willow ? 188 : rings ? 154 : split ? 52 : 232;
            if (rings && t < 1.6f) Crystal(b, t);
            for (int i = 0; i < n; i++)
            {
                int key = i + (int)(b.At * 1000);
                float seed = Noise(key), weight = Noise(key + 331), delay = Noise(key + 691);
                float age = t - .041f * delay;
                // The smaller first willow clears the sky as the star opens.
                float life = willow ? (2.17f + 1.13f * seed) * (b.Radius / 12.5f)
                    : split ? .66f + .39f * seed : 1.24f + .91f * seed;
                if (age <= 0 || age > life + (split ? .92f : 0)) continue;
                Vector3 ray;
                Color tint;
                if (rings)
                {
                    bool outer = i < 92;
                    float a = 2 * Mathf.PI * (outer ? i / 92f : (i - 92) / 62f) + seed * .023f;
                    ray = Radial(Mathf.PI / 2 - a);
                    ray *= (outer ? 1 : .65f) + .047f * (weight - .5f);
                    tint = outer ? b.Tint : Gold;
                }
                else
                {
                    ray = Sphere(i, n);
                    ray.z *= .74f;
                    if (willow) ray.y = .34f + .66f * ray.y;
                    bool core = !willow && !split && i % 4 == 0;
                    ray *= (core ? .53f : 1) * (.83f + .29f * weight);
                    tint = core ? Gold : b.Tint;
                }
                ray *= b.Radius * (willow ? 1.22f : 1.14f);
                float drag = (rings ? 2.22f : willow ? 1.28f : 1.94f) + (delay - .5f) * (rings ? .23f : .88f);
                if (age > life)
                {
                    Scatter(b.Centre + Path(ray, life, Mathf.Exp(-drag * life)), age - life, tint, key);
                    continue;
                }
                float fade = split ? 1 : Mathf.Clamp01((life - age) * 2.8f);
                float shimmer = .8f + .2f * Mathf.Sin((19 + 17 * weight) * age + i * 17);
                var head = b.Centre + Path(ray, age, Mathf.Exp(-drag * age));
                // Hot ignition, saturated stars, then a brief silver change before burnout.
                Color fire = Color.Lerp(tint, Pearl, Mathf.Clamp01(1 - age * 4.5f) + (i % 5 == 0 ? 1 - fade : 0));
                float size = .26f + .2f * weight;
                if (willow && i % 5 == 0)
                {
                    float silver = Mathf.SmoothStep(0, 1, (age - 1.31f) * 2);
                    fire = Color.Lerp(fire, Pearl, silver);
                    Dot(head, 1.8f, Pearl, .16f * fade * shimmer * silver);
                }
                Dot(head, size, fire, fade * shimmer);
                Dot(head, size * .43f, Color.white, .92f * fade);
                Dot(head, 1.65f, tint, .095f * fade);
                if (i % 11 == 0) Haze(Mask.Flash, head, 2.1f, key, Pearl, .69f * fade * shimmer);
                float tail = Mathf.Min(age, (willow ? 1.52f : rings ? .34f : .76f) * (.5f + .5f * seed));
                Trail(b.Centre, ray, drag, age, tail, .064f + .055f * weight,
                    fire, fade * (.32f + .39f * weight), willow ? 12 : rings ? 4 : 7);
                if (!rings || i % 3 == 0) Embers(b.Centre, ray, drag, age, fade, key, willow);
            }
        }

        void Embers(Vector3 origin, Vector3 ray, float drag, float t, float fade, int key, bool willow)
        {
            // Sample fixed emission instants so detached embers fall independently of the tips.
            float interval = willow ? .038f : .089f;
            float offset = Noise(key);
            int last = Mathf.FloorToInt(t / interval + offset);
            for (int j = last; j >= 1 && j > last - (willow ? 29 : 7); j--)
            {
                int id = key * 53 + j;
                float born = (j - offset) * interval, lag = t - born;
                float seed = Noise(id), hot = 1 - lag / ((willow ? 1.13f : .62f) * (.36f + .64f * seed));
                if (hot <= 0) continue;
                var p = origin + Path(ray, born, Mathf.Exp(-drag * born));
                p.x += lag * (Noise(id + 116) * 1.8f - .56f);
                p.y -= lag * (1.26f * lag + .93f * born);
                float glint = Mathf.Max(0, Mathf.Sin(35 * lag + id));
                float size = willow ? .16f + .17f * seed : .11f + .19f * seed;
                Dot(p, size, glint > .84f ? Pearl : Gold, fade * hot * (.42f + .66f * glint));
                if (willow && glint > .86f && seed > .7f)
                    Dot(p, 1.12f, Pearl, fade * hot * (glint - .86f));
            }
        }

        void Scatter(Vector3 tip, float age, Color tint, int key)
        {
            float flash = Mathf.Exp(-15 * age);
            var tumble = Quaternion.AngleAxis(key * 137.51f % 360, Sphere(key % 89, 89));
            Haze(Mask.Puff, tip, 1 + 5 * age, key, tint, .42f * Mathf.Exp(-3.4f * age));
            Dot(tip, 3.2f, tint, .45f * flash);
            Haze(Mask.Flash, tip, 4, key, Pearl, flash);
            for (int k = 0; k < 14; k++)
            {
                float seed = Noise(key * 17 + k);
                float fade = Mathf.Clamp01((.35f + .56f * seed - age) * 3.6f);
                if (fade <= 0) continue;
                Vector3 ray = tumble * Sphere(k, 14) * (.65f + 1.88f * seed);
                Color fire = k % 3 == 0 ? tint : k % 3 == 1 ? Gold : Pearl;
                fade *= .69f + .31f * Mathf.Sin(37 * age + k * 3.4f);
                Dot(tip + Path(ray, age, Mathf.Exp(-3.2f * age)), .13f + .21f * seed, fire, fade);
                if (seed > .56f) Trail(tip, ray, 3.2f, age, Mathf.Min(age, .3f), .058f, fire, .61f * fade, 3);
            }
        }

        void ClearShow()
        {
            show = 0;
            if (sky) sky.Clear();
            filaments?.Hide();
            vapour?.Hide();
            if (spill) { spill.enabled = false; spill.intensity = 0; }
            foreach (var voice in voices) voice?.Stop();
        }
        void OnDisable() => ClearShow();
        void OnDestroy()
        {
            filaments?.Dispose();
            vapour?.Dispose();
            foreach (var item in art) if (item) Destroy(item);
            if (glow) Destroy(glow);
            if (mask) Destroy(mask);
        }
    }
}
