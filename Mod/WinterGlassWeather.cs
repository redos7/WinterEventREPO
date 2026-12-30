using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // Snow, steam and sound. Whoever winds or knocks on the globe outside makes the weather inside; when the key has been
        // turned it snows in both worlds, the keeper's room included.
        sealed partial class Town
        {
            ParticleSystem snow, steam, glints;
            readonly ParticleSystem.Particle[] sparks = new ParticleSystem.Particle[36];
            readonly ParticleSystem.Particle[] fall = new ParticleSystem.Particle[1000], puffs = new ParticleSystem.Particle[48];
            readonly Vector4[] where = new Vector4[1000];
            AudioSource wind, knock, works, hearthSound, strike, box;
            Task<float[]> carol;
            Light star;
            float gale, drift, snowRewound;
            int heardKnock, heardWinding, heardFinale;

            ParticleSystem Cloud(string name, int most, int queue)
            {
                var go = new GameObject(name); go.transform.SetParent(room.transform, false); go.transform.position = Vector3.zero; made.Add(go);
                var s = go.AddComponent<ParticleSystem>(); s.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                // Its own axes are the world's: particles are placed in the world.
                var main = s.main; main.simulationSpace = ParticleSystemSimulationSpace.Local; main.maxParticles = most; main.playOnAwake = false;
                var emission = s.emission; emission.enabled = false;
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = new Material(Shader.Find("Sprites/Default")) { name = name, mainTexture = Speck(), renderQueue = queue }; made.Add(r.sharedMaterial);
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.maxParticleSize = .4f;
                Rouse(s);
                return s;
            }
            void BuildWeather()
            {
                snow = Cloud("Small town snow in the air", fall.Length, 3040);
                steam = Cloud("Small town steam", puffs.Length, 3030);
                glints = Cloud("Watchmaker's lights", sparks.Length, 3041);
                var dice = new System.Random(77);
                for (int i = 0; i < where.Length; i++) where[i] = new Vector4((float)dice.NextDouble(), (float)dice.NextDouble(), (float)dice.NextDouble(), (float)dice.NextDouble());
                AudioSource Voice(string name, Vector3 at, float reach, float volume, bool around = false)
                {
                    var s = new GameObject(name).AddMapSound(); s.transform.SetParent(root, false); s.transform.localPosition = at;
                    s.playOnAwake = false; s.spatialBlend = around ? .15f : 1; s.dopplerLevel = 0; s.minDistance = 1.5f; s.maxDistance = reach; s.rolloffMode = AudioRolloffMode.Linear; s.volume = volume;
                    return s;
                }
                var foley = CabaretPlugin.Active?.Foley;
                wind = Voice("Small town wind", default, 60, 0, true); wind.clip = foley?.WinterCue("winter-wind"); wind.loop = true;
                knock = Voice("A knock on the glass", new Vector3(0, .5f, 1), 60, .8f); knock.clip = foley?.WinterCue("winter-room-pipe4"); knock.pitch = .42f;
                works = Voice("The great clock", keyAt / GlassScale, 16, .42f); works.clip = EventFoley.Effect("tick", made); works.loop = true; works.pitch = .8f;
                strike = Voice("The clock strikes", keyAt / GlassScale, 90, .9f); strike.clip = foley?.WinterCue("winter-room-golden") ?? foley?.WinterCue("winter-globe"); strike.pitch = .75f;
                // Every globe like this one is a music box. It plays by itself, faintly, somewhere under the clockwork.
                box = Voice("The music box", keyAt / GlassScale + new Vector3(0, -.12f, .10f), 46, 0); box.loop = true; box.minDistance = 4; carol = Task.Run(MusicBox);
                star = new GameObject("Star over the small town").AddComponent<Light>();
                star.transform.SetParent(root, false); star.transform.localPosition = new Vector3(-.585f, .52f, .29f);
                star.type = LightType.Point; star.range = 30; star.color = new Color(1, .84f, .5f); star.intensity = 0; star.shadows = LightShadows.None;
                heardKnock = Prop("StarlightCabaret.rail.tap"); heardWinding = Prop("StarlightCabaret.rail.globe"); heardFinale = Stamp(2);
            }
            // A stopped system takes its first particles only once initialised, and is culled by bounds of its own.
            static void Rouse(ParticleSystem s)
            {
                s.Simulate(0, false, true, false);
                s.GetComponent<ParticleSystemRenderer>().localBounds = new Bounds(new Vector3(-115, -30, -70), new Vector3(340, 170, 260));
            }
            static int Prop(string key) => NativeCabaretClient.Client?.CurrentRoom?.CustomProperties[key] as int? ?? 0;
            static float AgeOf(int stamp) => stamp == 0 ? 999 : PostRules.Age(EstateCue.Clock, stamp);

            // The same travelling light at both ends of the spring. The outside gear
            // answers only once the key in the tower has actually been turned.
            void WatchLights(bool near, float finale)
            {
                float turned = Since(0);
                bool waiting = turned < 20 && Stamp(2) == 0;
                bool answered = finale < 3 && Stamp(3) == 2;
                bool show = Inside || near && !NativeCabaretClient.InDoorway && (waiting || answered);
                if (glints.gameObject.activeSelf != show)
                {
                    glints.gameObject.SetActive(show);
                    if (show) Rouse(glints);
                }
                if (!show) return;
                int n = 0;
                void Bead(Vector3 p, float size, Color colour, float alpha)
                {
                    colour.a = alpha;
                    sparks[n].position = p;
                    sparks[n].startSize = size;
                    sparks[n].startColor = colour;
                    sparks[n].startLifetime = sparks[n].remainingLifetime = 1;
                    n++;
                }
                if (Inside)
                {
                    // Little running lights along the brass jambs, on the cottage side only.
                    var arch = CabaretPlugin.Origin + GlassAt + exitAt;
                    float pulse = Time.time * 1.8f;
                    for (int side = -1; side <= 1; side += 2)
                        for (int j = 0; j < 8; j++)
                        {
                            float glow = .55f + .35f * Mathf.Cos(pulse - j * .72f);
                            Bead(arch + new Vector3(side * .747f, -.91f + j * .26f, .44f), .09f + .06f * glow, Candle, glow);
                        }
                }
                if (waiting || answered)
                {
                    // The bow faces -Z in town. At the station the gear is on the +Z face of the pedestal.
                    var centre = Inside ? key.position - Vector3.forward * .96f
                                        : CabaretPlugin.Origin + GlobeAt + new Vector3(0, -1.04f, 1.24f);
                    float r = Inside ? .91f : .39f;
                    float fade = answered ? 1 - Mathf.SmoothStep(0, 1, finale / 3) : Mathf.Clamp01(turned * 3);
                    for (int tail = 0; tail < (answered ? 2 : 1); tail++)
                        for (int j = 0; j < 10; j++)
                        {
                            float a = turned * 2.4f + tail * Mathf.PI - j * .15f;
                            float glow = (10 - j) * .1f;
                            Bead(centre + r * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0), r * (.065f + .15f * glow),
                                tail == 0 ? Candle : new Color(.62f, .90f, 1), fade * glow);
                        }
                }
                glints.SetParticles(sparks, n);
            }

            void Weather(bool near)
            {
                int tap = Prop("StarlightCabaret.rail.tap"), wound = Prop("StarlightCabaret.rail.globe");
                float finale = Since(2), storm = 0;
                WatchLights(near, finale);
                if (Inside) WatchHands();
                if (AgeOf(wound) < 12) storm = .5f * Mathf.Clamp01((12 - AgeOf(wound)) / 3);
                if (AgeOf(tap) < 7) storm = Mathf.Max(storm, 1 - AgeOf(tap) / 7);
                if (finale < 60) storm = Mathf.Max(storm, Mathf.Clamp01(finale / 2) * Mathf.Clamp01((60 - finale) / 12));
                gale = Mathf.MoveTowards(gale, storm, Time.unscaledDeltaTime * (storm > gale ? .9f : .3f));
                star.intensity = Mathf.MoveTowards(star.intensity, finale < 60 ? 2.1f : 0, Time.unscaledDeltaTime * 1.4f);
                if (Inside)
                {
                    if (tap != heardKnock && AgeOf(tap) < 2) knock.Play();
                    if (wind.clip && !wind.isPlaying) wind.Play();
                    wind.volume = .1f + .5f * gale;
                    if (works.clip && !works.isPlaying) works.Play();
                    if (!box.clip && carol is { IsCompletedSuccessfully: true }) { var c = AudioClip.Create("Music box", carol.Result.Length, 1, BoxRate, false); c.SetData(carol.Result, 0); made.Add(c); box.clip = c; carol = null; }
                    if (box.clip && !box.isPlaying) box.Play();
                    // Under a storm it is lost; when the two worlds have the same snow it is what one hears.
                    box.volume = Mathf.MoveTowards(box.volume, finale < 60 ? .85f : .34f * (1 - .6f * gale), Time.unscaledDeltaTime * .4f);
                }
                else { wind.Stop(); works.Stop(); box.Stop(); box.volume = 0; }
                heardKnock = tap; heardWinding = wound;
                if (Stamp(2) != heardFinale) { heardFinale = Stamp(2); if (heardFinale != 0 && finale < 5 && Inside) strike.Play(); }

                // Round the eye inside; in the keeper's room only while both worlds have the same snow.
                bool here = Inside || near && finale < 60;
                var eye = Camera.main;
                var show = snow.gameObject;
                if (show.activeSelf != (here && eye)) { show.SetActive(here && eye); if (here && eye) Rouse(snow); }
                if (!here || !eye) return;
                Vector3 middle = Inside ? eye.transform.position : CabaretPlugin.Origin + new Vector3(0, 1.6f, -38.4f);
                Vector3 span = Inside ? new Vector3(15, 8, 15) : new Vector3(7.6f, 3.2f, 5.6f);
                // Integrate wind over time. A change in the storm must not reapply the new speed to the whole evening.
                // A watch only turns time back for its wearer. Integrate the lift so that the
                // flakes resume falling from where the return left them, even through a storm.
                float reverse = Inside && returned != 0 ? 2.3f * Mathf.Sin(Mathf.PI * backAge / 1.25f) : 0;
                snowRewound += Time.deltaTime * reverse;
                float t = Time.time - snowRewound;
                drift += Time.deltaTime * (Inside ? gale : .35f) * (1 - reverse);
                float strength = Inside ? .8f + .2f * gale : Mathf.Clamp01(finale / 3) * Mathf.Clamp01((60 - finale) / 8);
                int count = Inside ? Mathf.RoundToInt(Mathf.Lerp(190, fall.Length, gale)) : 220;
                for (int i = 0; i < count; i++)
                {
                    var w = where[i];
                    // Kept to the world, not to the eye: a flake stays where it is when one walks.
                    float Wrap(float a, float m, float s) => m + Mathf.Repeat(a - m + s * .5f, s) - s * .5f;
                    float push = 5.2f * drift;
                    var p = new Vector3(
                        Wrap(w.x * span.x + push * (.6f + w.w) + .5f * Mathf.Sin(t * .7f + w.y * 9), middle.x, span.x),
                        Wrap(w.y * span.y - t * (.55f + .6f * w.z) - 1.2f * drift, middle.y, span.y),
                        Wrap(w.z * span.z + push * .45f * Mathf.Sin(w.w * 6.28f) + .5f * Mathf.Cos(t * .6f + w.x * 9), middle.z, span.z));
                    float seen = strength;
                    if (Inside)
                    {
                        // Not indoors, and not through the glass.
                        var q = root.InverseTransformPoint(p); var u = q - new Vector3(0, GlassFloor, 0);
                        bool house = u.y < .82f && Mathf.Abs(u.x + .113f) < .27f && Mathf.Abs(u.z - .015f) < .23f && u.y < .565f + .259f * (1 - Mathf.Abs(u.x + .113f) / .265f);
                        bool tower = u.y < 1.03f && Mathf.Abs(u.x - .164f) < .118f && Mathf.Abs(u.z + .012f) < .13f;
                        if (house || tower || q.sqrMagnitude > 1.06f * 1.06f) seen = 0;
                    }
                    fall[i].position = p;
                    fall[i].startSize = (.07f + .13f * w.w * w.w) * (Inside ? 1 + .7f * gale : .5f);
                    fall[i].startColor = new Color(.92f, .96f, 1, seen * (.7f + .3f * w.z));
                    fall[i].startLifetime = fall[i].remainingLifetime = 1;
                }
                snow.SetParticles(fall, count);
            }

            // An old carol on a steel comb: midi numbers and eighths, six to a bar.
            const int BoxRate = 22050;
            static float[] MusicBox()
            {
                const float Eighth = .37f, Tau = Mathf.PI * 2;
                (int note, int eighths)[] tune = { (79, 3), (81, 1), (79, 2), (76, 6), (79, 3), (81, 1), (79, 2), (76, 6), (86, 4), (86, 2), (83, 6), (84, 4), (84, 2), (79, 6),
                    (81, 4), (81, 2), (84, 3), (83, 1), (81, 2), (79, 3), (81, 1), (79, 2), (76, 6), (81, 4), (81, 2), (84, 3), (83, 1), (81, 2), (79, 3), (81, 1), (79, 2), (76, 6),
                    (86, 4), (86, 2), (89, 3), (86, 1), (83, 2), (84, 6), (88, 6), (84, 3), (79, 1), (76, 2), (79, 3), (77, 1), (74, 2), (72, 6), (0, 6) };
                // A chord a bar, picked under it.
                int[] roots = { 60, 60, 60, 60, 55, 55, 60, 60, 53, 53, 60, 60, 53, 53, 60, 60, 55, 55, 60, 60, 60, 55, 60, 60 };
                int n = (int)(24 * 6 * Eighth * BoxRate); var d = new float[n];
                void Pluck(float from, int midi, float much)
                {
                    float hz = 440 * Mathf.Pow(2, (midi - 69) / 12f), last = 2.6f; int a = (int)(from * BoxRate), k = (int)(last * BoxRate);
                    // The comb is steel: its second voice is a little sharp and gone first.
                    for (int i = 0; i < k; i++)
                    {
                        float t = i / (float)BoxRate;
                        d[(a + i) % n] += much * Mathf.Clamp01(t * 700) * Mathf.Clamp01((last - t) * 8) * (Mathf.Exp(-t * 2.3f) * Mathf.Sin(Tau * hz * t) + .34f * Mathf.Exp(-t * 5.5f) * Mathf.Sin(Tau * hz * 2.76f * t) + .12f * Mathf.Exp(-t * 14) * Mathf.Sin(Tau * hz * 5.4f * t));
                    }
                }
                float at = 0;
                foreach (var (note, eighths) in tune) { if (note > 0) Pluck(at + .006f * Mathf.Sin(at * 7), note, .30f); at += eighths * Eighth; }
                for (int b = 0; b < 24; b++)
                {
                    int r = roots[b]; int third = r + 4, fifth = r + 7;
                    foreach (var (q, m, much) in new[] { (0, r, .17f), (2, fifth, .09f), (3, third + 12, .08f), (4, fifth, .08f) }) if (b < 23 || q == 0) Pluck((b * 6 + q) * Eighth + .004f * Mathf.Cos(b * 3 + q), m, much);
                }
                return d;
            }

            void Steam(float t, bool standing)
            {
                for (int i = 0; i < puffs.Length; i++)
                {
                    if (i >= 34)
                    {
                        // The fire in the hearth.
                        float g = Mathf.Repeat(t * (1.1f + .07f * (i % 5)) + i * .37f, 1);
                        var at = new Vector3(-.345f, GlassFloor + .172f, .005f);
                        puffs[i].position = root.TransformPoint(at + new Vector3(0, .034f * g, .02f * Mathf.Sin(i * 2.1f) * (1 - .6f * g) + .002f * Mathf.Sin(t * 5 + i)));
                        puffs[i].startSize = .62f * (1 - .7f * g) * (.8f + .2f * Mathf.Sin(i * 3f));
                        puffs[i].startColor = Color.Lerp(new Color(1, .86f, .45f, 1), new Color(1, .34f, .08f, 0), g * g);
                        puffs[i].startLifetime = puffs[i].remainingLifetime = 1;
                        continue;
                    }
                    bool engine = i < 22;
                    float f = Mathf.Repeat(t * (engine ? .42f : .13f) + i * (engine ? 1 / 22f : 1 / 12f), 1);
                    Vector3 p; float size, alpha;
                    if (engine)
                    {
                        p = cars[0].TransformPoint(new Vector3(.067f - (standing ? .01f : .09f) * f, .2f + .16f * f, .02f * Mathf.Sin(i * 2.4f) * f));
                        size = .5f + 1.9f * f; alpha = (standing ? .5f : .85f) * Mathf.Sin(f * Mathf.PI);
                    }
                    else
                    {
                        p = root.TransformPoint(new Vector3(-.259f - .10f * f - .06f * gale * f, GlassFloor + .93f + .34f * f, -.076f + .04f * Mathf.Sin(i * 1.9f + t * .3f) * f));
                        size = .6f + 2.4f * f; alpha = .6f * Mathf.Sin(f * Mathf.PI);
                    }
                    puffs[i].position = p; puffs[i].startSize = size;
                    puffs[i].startColor = new Color(.78f, .85f, .95f, alpha);
                    puffs[i].startLifetime = puffs[i].remainingLifetime = 1;
                }
                steam.SetParticles(puffs, puffs.Length);
            }

            // ---- voices through the glass: low and muffled from the room, thin and high from the globe
            /// Where a guest's voice is heard from, when the glass is between us; false: as always.
            internal bool Through(Vector3 head, out Vector3 at, out bool giant)
            {
                at = head; giant = Inside;
                bool there = BehindGlass(head);
                if (!ready || there == Inside) return false;
                Vector3 globe = CabaretPlugin.Origin + GlobeAt, middle = CabaretPlugin.Origin + GlassAt;
                if (!Inside) { at = globe + (head - middle) / GlassScale; return true; }
                var off = head - globe;
                if (off.sqrMagnitude > 7 * 7) return false; // too far off to be heard in here, as he is
                // From beyond the glass, but not from eighteen times as far as he is.
                at = middle + off.normalized * Mathf.Min(off.magnitude * GlassScale, 17 + off.magnitude);
                return true;
            }
        }
        internal static bool VoiceThrough(Vector3 head, out Vector3 at, out bool giant)
        {
            at = head; giant = false;
            if (instance && instance.water != null && instance.water.Through(head)) { giant = true; return true; }
            return instance && instance.town != null && instance.town.Through(head, out at, out giant);
        }
    }
}
