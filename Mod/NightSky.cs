using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The sky over the estate, above what the map's dome paints (Authoring/sky_art.py: Milky Way, faint stars,
    // the far range). Here are the things that live: some two thousand stars with the winter constellations
    // where they stand on a northern midnight (each twinkling on its own, more near the horizon), a moon of a
    // believable size with its glow, a second curtain of aurora behind the first and a slow breath in both,
    // and now and then a falling star. The map's own star field and moon are emptied, not hidden: the sky
    // layers' visibility belongs to VenueSky.
    [DefaultExecutionOrder(15750)]
    internal sealed class NightSky : MonoBehaviour
    {
        // Must match Authoring/sky_art.py, or the constellations leave the Milky Way that is painted for them.
        const float Latitude = 62f * Mathf.Deg2Rad, Sidereal = 5.7f;
        const float Shell = 142f;            // the star shell, in the sky layers' own units
        const float Floor = .20f;            // stars lower than this would shine through the painted range
        internal static int StarCount, Constellation; internal static bool MoonShown; internal static int Fallen;
        static NightSky instance;
        /// The aurora flares for a few seconds (a room solved, a find): 0..1.
        internal static void Surge(float power = 1) { if (instance) instance.surge = Mathf.Max(instance.surge, Mathf.Clamp01(power)); }

        // name, right ascension (h), declination (deg), magnitude, colour
        static readonly (string name, float ra, float dec, float mag, int tint)[] Bright =
        {
            ("Betelgeuse",5.919f,7.41f,.5f,0xffb070),("Rigel",5.242f,-8.20f,.13f,0xcfe0ff),("Bellatrix",5.419f,6.35f,1.64f,0xd6e4ff),("Mintaka",5.533f,-.30f,2.2f,0xd6e4ff),
            ("Alnilam",5.604f,-1.20f,1.7f,0xd6e4ff),("Alnitak",5.679f,-1.94f,1.8f,0xd6e4ff),("Saiph",5.796f,-9.67f,2.1f,0xd6e4ff),("Meissa",5.585f,9.93f,3.4f,0xd6e4ff),("Sword",5.588f,-5.39f,3.0f,0xe8d8ff),
            ("Sirius",6.752f,-16.72f,-1.46f,0xe6f0ff),("Procyon",7.655f,5.22f,.4f,0xfff4dc),("Gomeisa",7.453f,8.29f,2.9f,0xd6e4ff),
            ("Pollux",7.755f,28.03f,1.14f,0xffd9a0),("Castor",7.577f,31.89f,1.6f,0xe6f0ff),("Alhena",6.629f,16.40f,1.9f,0xe6f0ff),
            ("Aldebaran",4.599f,16.51f,.85f,0xffb878),("Elnath",5.438f,28.61f,1.65f,0xd6e4ff),
            ("Alcyone",3.791f,24.11f,2.9f,0xcfe0ff),("Atlas",3.819f,24.05f,3.6f,0xcfe0ff),("Electra",3.748f,24.11f,3.7f,0xcfe0ff),("Maia",3.763f,24.37f,3.9f,0xcfe0ff),("Merope",3.772f,23.95f,4.2f,0xcfe0ff),("Taygeta",3.753f,24.47f,4.3f,0xcfe0ff),("Pleione",3.820f,24.14f,5.0f,0xcfe0ff),
            ("Capella",5.278f,46.00f,.08f,0xffeab0),("Menkalinan",5.992f,44.95f,1.9f,0xe6f0ff),("Mirfak",3.405f,49.86f,1.8f,0xfff4dc),("Algol",3.136f,40.96f,2.1f,0xd6e4ff),
            ("Schedar",.675f,56.54f,2.2f,0xffd0a0),("Caph",.153f,59.15f,2.3f,0xfff4dc),("Gamma Cas",.945f,60.72f,2.2f,0xcfe0ff),("Ruchbah",1.430f,60.24f,2.7f,0xe6f0ff),("Segin",1.907f,63.67f,3.4f,0xcfe0ff),
            ("Polaris",2.530f,89.26f,2.0f,0xfff4dc),("Kochab",14.845f,74.16f,2.1f,0xffc890),("Pherkad",15.345f,71.83f,3.0f,0xe6f0ff),
            ("Dubhe",11.062f,61.75f,1.8f,0xffd9a0),("Merak",11.031f,56.38f,2.4f,0xe6f0ff),("Phecda",11.897f,53.69f,2.4f,0xe6f0ff),("Megrez",12.257f,57.03f,3.3f,0xe6f0ff),("Alioth",12.900f,55.96f,1.8f,0xe6f0ff),("Mizar",13.399f,54.93f,2.2f,0xe6f0ff),("Alkaid",13.792f,49.31f,1.9f,0xcfe0ff),
            ("Regulus",10.140f,11.97f,1.4f,0xcfe0ff),("Algieba",10.333f,19.84f,2.0f,0xffd0a0),("Denebola",11.818f,14.57f,2.1f,0xe6f0ff),
            ("Alpheratz",.140f,29.09f,2.1f,0xcfe0ff),("Mirach",1.162f,35.62f,2.1f,0xffb878),("Almach",2.065f,42.33f,2.2f,0xffd0a0),("Hamal",2.120f,23.46f,2.0f,0xffd0a0),
            ("Deneb",20.690f,45.28f,1.25f,0xe6f0ff),("Vega",18.616f,38.78f,.03f,0xdce8ff),("Alderamin",21.310f,62.59f,2.5f,0xe6f0ff),("Eltanin",17.943f,51.49f,2.2f,0xffc890),
        };

        struct Star { internal Vector3 Dir; internal float Size, Power, Seed, Low; internal Color Tint; }
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        Star[] stars = Array.Empty<Star>(); Mesh starMesh; Color32[] starColours; int lively; float nextTwinkle;
        Material[] veils = Array.Empty<Material>(); float[] veilBase = Array.Empty<float>(); float surge;
        Mesh fallMesh; Vector3[] fallAt; Color32[] fallColours; MeshRenderer fallRenderer;
        float fallNext, fallBegan, fallLasts, fallArc, fallWide; Vector3 fallFrom, fallAlong; Color fallTint; bool falling;

        static Color Hex(int rgb) => new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, 1);
        /// A direction in the venue's sky (x east, y up, z north) for a place among the stars.
        internal static Vector3 Among(float raHours, float decDegrees)
        {
            float dec = decDegrees * Mathf.Deg2Rad, hour = (Sidereal - raHours) * Mathf.PI / 12;
            float up = Mathf.Sin(Latitude) * Mathf.Sin(dec) + Mathf.Cos(Latitude) * Mathf.Cos(dec) * Mathf.Cos(hour);
            float bearing = Mathf.Atan2(-Mathf.Cos(dec) * Mathf.Sin(hour), Mathf.Sin(dec) * Mathf.Cos(Latitude) - Mathf.Cos(dec) * Mathf.Sin(Latitude) * Mathf.Cos(hour));
            float flat = Mathf.Sqrt(Mathf.Max(0, 1 - up * up));
            return new Vector3(Mathf.Sin(bearing) * flat, up, Mathf.Cos(bearing) * flat);
        }

        void Awake()
        {
            instance = this;
            try { Build(); }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Night sky unavailable: " + e.GetType().Name + " " + e.Message); stars = Array.Empty<Star>(); }
        }
        void OnDestroy() { if (instance == this) instance = null; foreach (var o in owned) if (o) Destroy(o); owned.Clear(); }

        void Build()
        {
            var shader = Shader.Find("Sprites/Default"); if (!shader || !shader.isSupported) shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            var field = transform.Find("Winter star field"); var dome = transform.Find("Moon and aurora sky"); var disc = transform.Find("Lunar mare"); var curtain = transform.Find("Auroral curtains");
            if (!shader || !field || !dome) return;
            Stars(field, shader);
            if (disc) Moon(dome, disc, shader);
            if (curtain) Aurora(curtain);
            Falling(field, shader);
            fallNext = Time.time + UnityEngine.Random.Range(14f, 30f);
            Debug.Log("[Starlight Cabaret] Night sky: " + StarCount + " stars (" + Constellation + " named), moon " + (MoonShown ? "with glow" : "as in the map") + ", " + veils.Length + " aurora curtains");
        }

        // ---- stars --------------------------------------------------------------------------------
        void Stars(Transform field, Shader shader)
        {
            var list = new List<Star>(); var random = new System.Random(7419);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            foreach (var s in Bright)
            {
                var dir = Among(s.ra, s.dec); if (dir.y < Mathf.Sin(Floor * .55f)) continue;
                list.Add(Lit(dir, s.mag, Hex(s.tint), R(0, 100)));
            }
            Constellation = list.Count;
            var hues = new[] { 0xdce8ff, 0xffffff, 0xfff1d8, 0xffd9b0, 0xcfdcff, 0xffffff };
            for (int i = 0; i < 2050; i++)
            {
                float y = R(Mathf.Sin(Floor), 1), a = R(0, Mathf.PI * 2), flat = Mathf.Sqrt(1 - y * y);
                // Many faint, few bright: the count of stars grows about threefold with each magnitude.
                float mag = 1.9f + 4.1f * Mathf.Pow(R(0, 1), .5f);
                list.Add(Lit(new Vector3(Mathf.Cos(a) * flat, y, Mathf.Sin(a) * flat), mag, Hex(hues[random.Next(hues.Length)]), R(0, 100)));
            }
            // The lively ones first: only they are redrawn as they twinkle.
            stars = list.OrderByDescending(s => s.Power * s.Size).ToArray(); lively = Mathf.Min(stars.Length, 420); StarCount = stars.Length;

            var sprite = new Texture2D(64, 64, TextureFormat.RGBA32, true) { name = "Star", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; owned.Add(sprite);
            var px = new Color32[64 * 64];
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            {
                float dx = (x - 31.5f) / 31.5f, dy = (y - 31.5f) / 31.5f, d = Mathf.Sqrt(dx * dx + dy * dy);
                // A small hot heart, a soft skirt, and a faint cross that only the big ones show.
                float heart = Mathf.Exp(-(d / .27f) * (d / .27f)), skirt = .22f * Mathf.Pow(Mathf.Clamp01(1 - d), 2.6f);
                float cross = .30f * (Mathf.Exp(-Mathf.Abs(dy) / .035f) * Mathf.Pow(Mathf.Clamp01(1 - Mathf.Abs(dx)), 2.2f) + Mathf.Exp(-Mathf.Abs(dx) / .035f) * Mathf.Pow(Mathf.Clamp01(1 - Mathf.Abs(dy)), 2.2f));
                px[y * 64 + x] = new Color(1, 1, 1, Mathf.Clamp01(heart + skirt + cross));
            }
            sprite.SetPixels32(px); sprite.Apply(true, true);
            var paint = new Material(shader) { name = "Night sky stars", mainTexture = sprite, renderQueue = 1001 }; owned.Add(paint);

            int n = stars.Length; var at = new Vector3[n * 4]; var uv = new Vector2[n * 4]; var tris = new int[n * 6]; starColours = new Color32[n * 4];
            for (int i = 0; i < n; i++)
            {
                var s = stars[i]; var centre = s.Dir * Shell; var right = Vector3.Cross(Vector3.up, s.Dir).normalized; if (right.sqrMagnitude < .5f) right = Vector3.right; var up = Vector3.Cross(s.Dir, right);
                // Turned a little, each its own way, so the crosses of neighbours do not line up.
                float turn = s.Seed * .7f; var r2 = (right * Mathf.Cos(turn) + up * Mathf.Sin(turn)) * s.Size; var u2 = (up * Mathf.Cos(turn) - right * Mathf.Sin(turn)) * s.Size;
                at[i * 4] = centre - r2 - u2; at[i * 4 + 1] = centre + r2 - u2; at[i * 4 + 2] = centre + r2 + u2; at[i * 4 + 3] = centre - r2 + u2;
                uv[i * 4] = new Vector2(0, 0); uv[i * 4 + 1] = new Vector2(1, 0); uv[i * 4 + 2] = new Vector2(1, 1); uv[i * 4 + 3] = new Vector2(0, 1);
                tris[i * 6] = i * 4; tris[i * 6 + 1] = i * 4 + 2; tris[i * 6 + 2] = i * 4 + 1; tris[i * 6 + 3] = i * 4; tris[i * 6 + 4] = i * 4 + 3; tris[i * 6 + 5] = i * 4 + 2;
                Color32 c = Shade(s, 1); starColours[i * 4] = starColours[i * 4 + 1] = starColours[i * 4 + 2] = starColours[i * 4 + 3] = c;
            }
            starMesh = new Mesh { name = "Night sky stars", indexFormat = n * 4 > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; owned.Add(starMesh); starMesh.MarkDynamic();
            starMesh.vertices = at; starMesh.uv = uv; starMesh.colors32 = starColours; starMesh.triangles = tris; starMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4000);
            Layer(field, "Night sky stars", starMesh, paint);
            // The map's handful of stars go: an empty mesh, as their renderer's visibility is not ours to keep.
            var old = field.GetComponent<MeshFilter>(); if (old) { var none = new Mesh { name = "No stars" }; owned.Add(none); old.sharedMesh = none; }
        }
        static Star Lit(Vector3 dir, float mag, Color tint, float seed)
        {
            return new Star { Dir = dir.normalized, Size = .27f + 1.45f * Mathf.Pow(10, -.2f * (mag + 1.5f)), Power = Mathf.Clamp(1.8f * Mathf.Pow(10, -.12f * mag), .40f, 1f), Tint = tint, Seed = seed, Low = 1 - Mathf.Clamp01(Mathf.Asin(Mathf.Clamp(dir.y, -1, 1)) / 1.1f) };
        }
        static Color32 Shade(Star s, float level)
        {
            float a = Mathf.Clamp01(s.Power * level); return new Color(s.Tint.r, s.Tint.g, s.Tint.b, a);
        }
        MeshRenderer Layer(Transform parent, string name, Mesh mesh, Material paint)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>(); renderer.sharedMaterial = paint; renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off; renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return renderer;
        }

        // ---- moon ---------------------------------------------------------------------------------
        void Moon(Transform dome, Transform disc, Shader shader)
        {
            var old = disc.GetComponent<MeshRenderer>(); var filter = disc.GetComponent<MeshFilter>(); if (!old || !filter || !old.sharedMaterial) return;
            var surface = old.sharedMaterial.HasProperty("_MainTex") ? old.sharedMaterial.GetTexture("_MainTex") : null;
            if (!surface && old.sharedMaterial.HasProperty("_BaseMap")) surface = old.sharedMaterial.GetTexture("_BaseMap");
            if (!surface) return;
            var dir = VenueSky.MoonDirection.normalized; var right = Vector3.Cross(Vector3.up, dir).normalized; var up = Vector3.Cross(dir, right);
            Mesh Card(string name, float far, float half)
            {
                var m = new Mesh { name = name }; owned.Add(m); var c = dir * far;
                m.vertices = new[] { c - right * half - up * half, c + right * half - up * half, c + right * half + up * half, c - right * half + up * half };
                m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) }; m.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 };
                m.bounds = new Bounds(Vector3.zero, Vector3.one * 4000); return m;
            }
            // The glow in the air round it: tight and bright by the limb, wide and thin beyond.
            var glow = new Texture2D(128, 128, TextureFormat.RGBA32, true) { name = "Moon glow", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; owned.Add(glow);
            var px = new Color32[128 * 128];
            for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++)
            {
                float d = Mathf.Sqrt((x - 63.5f) * (x - 63.5f) + (y - 63.5f) * (y - 63.5f)) / 63.5f;
                px[y * 128 + x] = new Color(1, 1, 1, Mathf.Clamp01(.62f * Mathf.Exp(-d / .11f) + .20f * Mathf.Exp(-d / .34f)) * Mathf.Clamp01((1 - d) * 5));
            }
            glow.SetPixels32(px); glow.Apply(true, true);
            var halo = new Material(shader) { name = "Moon glow", mainTexture = glow, color = new Color(.74f, .83f, 1f, 1f), renderQueue = 1001 }; owned.Add(halo);
            Layer(dome, "Night sky moon glow", Card("Moon glow", 127, 127 * Mathf.Tan(24 * Mathf.Deg2Rad)), halo);
            // Seven and a half degrees across: still a storybook moon, somewhat smaller than the map's.
            var face = new Material(shader) { name = "Moon", mainTexture = surface, color = new Color(1f, .985f, .95f, 1f), renderQueue = 1005 }; owned.Add(face);   // over the aurora and the clouds: the moon outshines both
            Layer(dome, "Night sky moon", Card("Moon", 125, 125 * Mathf.Tan(3.7f * Mathf.Deg2Rad)), face);
            var none = new Mesh { name = "No moon" }; owned.Add(none); filter.sharedMesh = none; MoonShown = true;
        }

        // ---- aurora -------------------------------------------------------------------------------
        void Aurora(Transform curtain)
        {
            var renderer = curtain.GetComponent<MeshRenderer>(); var filter = curtain.GetComponent<MeshFilter>(); if (!renderer || !filter || !renderer.sharedMaterial) return;
            var near = renderer.sharedMaterial;
            // A second curtain farther off, turned round the sky, so the two slide over one another.
            var far = new Material(near) { name = "Sky aurora far" }; owned.Add(far);
            var go = new GameObject("Night sky far aurora"); go.transform.SetParent(curtain, false); go.transform.localRotation = Quaternion.Euler(0, 31, 0); go.transform.localScale = new Vector3(1.05f, 1.16f, 1.05f);
            go.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh; var second = go.AddComponent<MeshRenderer>(); second.sharedMaterial = far; second.shadowCastingMode = ShadowCastingMode.Off; second.receiveShadows = false;
            second.lightProbeUsage = LightProbeUsage.Off; second.reflectionProbeUsage = ReflectionProbeUsage.Off;
            veils = new[] { near, far }; veilBase = new[] { .74f, .36f };
        }
        static void Alpha(Material m, float a)
        {
            if (m.HasProperty("_Color")) { var c = m.GetColor("_Color"); c.a = a; m.SetColor("_Color", c); }
            if (m.HasProperty("_BaseColor")) { var c = m.GetColor("_BaseColor"); c.a = a; m.SetColor("_BaseColor", c); }
        }

        // ---- falling stars ------------------------------------------------------------------------
        void Falling(Transform field, Shader shader)
        {
            var streak = new Texture2D(64, 8, TextureFormat.RGBA32, false) { name = "Falling star", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; owned.Add(streak);
            var px = new Color32[64 * 8];
            for (int y = 0; y < 8; y++) for (int x = 0; x < 64; x++)
            {
                float along = x / 63f, across = Mathf.Abs(y - 3.5f) / 3.5f;
                // Tail at u = 0, head at u = 1.
                px[y * 64 + x] = new Color(1, 1, 1, Mathf.Pow(along, 2.4f) * Mathf.Exp(-across * across * 3.2f));
            }
            streak.SetPixels32(px); streak.Apply(false, true);
            var paint = new Material(shader) { name = "Falling star", mainTexture = streak, renderQueue = 1001 }; owned.Add(paint);
            fallAt = new Vector3[4]; fallColours = new Color32[4];
            fallMesh = new Mesh { name = "Falling star" }; owned.Add(fallMesh); fallMesh.MarkDynamic();
            fallMesh.vertices = fallAt; fallMesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) }; fallMesh.colors32 = fallColours;
            fallMesh.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 }; fallMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4000);
            fallRenderer = Layer(field, "Night sky falling star", fallMesh, paint); fallRenderer.enabled = false;
        }
        /// One now (for the probe and for the telescope scene, if it wants more).
        internal static void Fall(bool bolide = false) { if (instance) instance.Begin(bolide); }
        void Begin(bool bolide)
        {
            if (fallMesh == null) return;
            float a = UnityEngine.Random.Range(0, Mathf.PI * 2), high = UnityEngine.Random.Range(.55f, 1.25f);
            fallFrom = new Vector3(Mathf.Cos(a) * Mathf.Cos(high), Mathf.Sin(high), Mathf.Sin(a) * Mathf.Cos(high));
            // Mostly downward, a little across.
            var side = Vector3.Cross(Vector3.up, fallFrom).normalized; var down = Vector3.Cross(fallFrom, side);
            fallAlong = (-down * UnityEngine.Random.Range(.6f, 1f) + side * UnityEngine.Random.Range(-.8f, .8f)).normalized;
            fallArc = bolide ? UnityEngine.Random.Range(.55f, .8f) : UnityEngine.Random.Range(.22f, .42f); fallLasts = bolide ? UnityEngine.Random.Range(1.5f, 2.1f) : UnityEngine.Random.Range(.55f, .95f);
            fallWide = bolide ? 1.5f : .55f; fallTint = bolide ? new Color(.72f, 1f, .82f, 1f) : new Color(.93f, .96f, 1f, 1f);
            fallBegan = Time.time; falling = true; Fallen++; if (fallRenderer) fallRenderer.enabled = true;
        }

        void Update()
        {
            float t = Time.time;
            if (stars.Length > 0 && t >= nextTwinkle && starMesh)
            {
                nextTwinkle = t + 1 / 18f;
                for (int i = 0; i < lively; i++)
                {
                    var s = stars[i];
                    // Two unrelated beats multiplied: a shimmer that never repeats within the evening; stronger low in the sky.
                    float beat = Mathf.Sin(t * (2.3f + s.Seed % 3.1f) + s.Seed * 7) * Mathf.Sin(t * (.9f + s.Seed % 1.7f) + s.Seed * 3);
                    Color32 c = Shade(s, 1 + (.16f + .42f * s.Low) * beat); int v = i * 4; starColours[v] = starColours[v + 1] = starColours[v + 2] = starColours[v + 3] = c;
                }
                starMesh.colors32 = starColours;
            }
            if (veils.Length > 0)
            {
                surge = Mathf.MoveTowards(surge, 0, Time.deltaTime / 9f);
                float lift = Mathf.Max(surge, .35f * FestiveLights.Beat);
                for (int k = 0; k < veils.Length; k++)
                {
                    if (!veils[k]) continue;
                    // A slow breath, each curtain in its own time.
                    float breath = .5f + .5f * Mathf.Sin(t * (.071f + .023f * k) + k * 2.1f) * Mathf.Sin(t * .037f + 1.3f + k);
                    Alpha(veils[k], Mathf.Clamp01(veilBase[k] * (.62f + .50f * breath) + .45f * lift));
                    if (k == 1)
                    {
                        var offset = new Vector2(.31f + .022f * Mathf.Sin(t * .09f), .012f * Mathf.Sin(t * .17f + 1));
                        if (veils[k].HasProperty("_MainTex")) veils[k].SetTextureOffset("_MainTex", offset); if (veils[k].HasProperty("_BaseMap")) veils[k].SetTextureOffset("_BaseMap", offset);
                        if (veils[k].HasProperty("_EmissionMap")) veils[k].SetTextureOffset("_EmissionMap", offset);
                    }
                }
            }
            if (fallMesh == null) return;
            if (!falling) { if (t >= fallNext) { Begin(UnityEngine.Random.value < .1f); fallNext = t + UnityEngine.Random.Range(40f, 90f); } return; }
            float life = (t - fallBegan) / fallLasts;
            if (life >= 1) { falling = false; if (fallRenderer) fallRenderer.enabled = false; return; }
            // The head runs along a great circle; the tail follows, a quarter of the arc long.
            Vector3 On(float arc) => (fallFrom * Mathf.Cos(arc) + fallAlong * Mathf.Sin(arc)).normalized * (Shell - 2);
            float headArc = fallArc * life, tailArc = Mathf.Max(0, headArc - fallArc * .28f);
            Vector3 head = On(headArc), tail = On(tailArc), across = Vector3.Cross(head.normalized, (head - tail).normalized).normalized * fallWide;
            fallAt[0] = tail - across; fallAt[1] = head - across; fallAt[2] = head + across; fallAt[3] = tail + across;
            float shine = Mathf.Sin(Mathf.Clamp01(life) * Mathf.PI); shine = Mathf.Pow(shine, .6f);
            Color32 tone = new Color(fallTint.r, fallTint.g, fallTint.b, shine); fallColours[0] = fallColours[1] = fallColours[2] = fallColours[3] = tone;
            fallMesh.vertices = fallAt; fallMesh.colors32 = fallColours;
        }
    }
}
