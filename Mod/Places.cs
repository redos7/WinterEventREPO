using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // Places off the paths (2.25). Small places of their own out in the grounds, found rather than shown: nothing is
    // pressed and nothing is timed, one goes in, looks about, reads, pushes things over, and goes back.
    //
    // The first is the lineman's lodge in the north-west grove, beyond the trestle: a log hut whose north roof has come
    // down and let the snow in, with a fire burning on its earth floor (the grounds' own campfire, Grounds/layout.json, so
    // the fires' interactions work there), a door that swings on its hinges, a lantern hung from a beam, a loft one gets up
    // to off the bench, planks, a keg, a crate and a trunk to knock about (Server/data/props.json; the door and the lantern
    // turn on pins, Server/src/hinge.rs), and letters on the table and up in the loft. Firelight shows between the window
    // boards and in the doorway, and smoke goes up through the hole in the roof, over the trees, for those at the north
    // fire to see.
    //
    // Everything is in Places/places.json (Authoring/places.py), in the venue's own measure; the server collides with the
    // same boxes (Venue/extras.json, which VenueModel stands up) and triangles (built here).
    [DefaultExecutionOrder(15597)]
    internal sealed class Places : MonoBehaviour
    {
        static Places instance;
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        readonly Dictionary<string, Material> palette = new Dictionary<string, Material>();
        readonly List<Site> sites = new List<Site>();
        VenueModel estate; Texture2D soft; Material glowPaint, paperPaint, photoPaint, wirePaint; TMPro.TMP_FontAsset font;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        // Reading: what is shown at the bottom of the screen while one looks at a letter up close.
        GameObject readingPanel; TMPro.TextMeshProUGUI readingText; Note reading;

        // For the checks.
        internal static int Built, Triangles, Materials, Colliders, Notes;
        internal static string Error = "";
        internal static string Reading => instance && instance.reading != null ? instance.reading.Text : "";
        internal static bool DoorDressed => instance && instance.sites.Any(s => s.Door);
        internal static bool LanternHung => instance && instance.sites.Any(s => s.Wire && s.Wire.enabled);
        internal static float DoorAngle => instance ? instance.sites.Select(s => s.DoorAngle).FirstOrDefault() : 0;
        internal static float LanternAngle => instance ? instance.sites.Select(s => s.LanternAngle).FirstOrDefault() : 0;
        internal static int Creaks, Squeaks;
        internal static Vector3 Centre(string id) => instance ? instance.sites.Where(s => s.Id == id).Select(s => s.Centre).FirstOrDefault() : Vector3.zero;

        sealed class Note { internal Vector3 At; internal Vector3 Along; internal string Text; internal Transform Shown; }
        sealed class Glow { internal Transform T; internal Renderer R; internal float Level; internal Color Colour; internal float Seed; internal bool Lamp, Door; }
        sealed class Site
        {
            internal bool Fire; // a fire burns there: the hung lantern is only a warm point beside it
            internal string Id, Title; internal Vector3 Centre; internal float Radius; internal GameObject Root;
            internal readonly List<Glow> Glows = new List<Glow>(); internal readonly List<Note> Notes = new List<Note>();
            internal readonly List<GameObject> Detail = new List<GameObject>(); internal ParticleSystem Smoke;
            internal Vector3 DoorAnchor, DoorAt, LanternAnchor, LanternAt; internal Transform Door, Lantern; internal LineRenderer Wire; internal Collider DoorBody; internal PlayerController Kept;
            internal Quaternion DoorHome, LanternHome; internal float DoorAngle, LanternAngle, LastDoorSpeed, LanternSpin, CreakAt = -9, SqueakAt = -9;
            internal AudioSource Voice; internal Light Lamp; internal bool Near;
        }

        internal void Bind(VenueModel venue) { estate = venue; }
        // Where the grounds' drifts are let down to the plain: under each place and before its door, eased back up round it.
        // The very sum Server/export_map.py does for the server's copy of the drifts, from the same file.
        static List<(Vector2 c, float cos, float sin, Vector2 half, float band, float ground)> flats;
        internal static void Flatten(Vector3[] v)
        {
            if (flats == null)
            {
                flats = new List<(Vector2, float, float, Vector2, float, float)>();
                try
                {
                    using var stream = typeof(Places).Assembly.GetManifestResourceStream("Places.json"); using var reader = new StreamReader(stream ?? throw new InvalidDataException("no places"));
                    var doc = JObject.Parse(reader.ReadToEnd());
                    if (doc["flat"] is JArray all) foreach (JObject f in all)
                        {
                            double a = (double)f["facing"] * Math.PI / 180;
                            flats.Add((new Vector2((float)f["centre"][0], (float)f["centre"][1]), (float)Math.Cos(a), (float)Math.Sin(a), new Vector2((float)f["half"][0], (float)f["half"][1]), (float)f["band"], (float)f["ground"]));
                        }
                }
                catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Places: no flat ground: " + e.Message); }
            }
            if (flats.Count == 0) return;
            for (int i = 0; i < v.Length; i++)
                foreach (var f in flats)
                {
                    var p = v[i]; if (p.y <= f.ground) continue;
                    float lx = (p.x - f.c.x) * f.cos + (p.z - f.c.y) * f.sin, lz = -(p.x - f.c.x) * f.sin + (p.z - f.c.y) * f.cos;
                    float d = Mathf.Max(Mathf.Abs(lx) - f.half.x, Mathf.Abs(lz) - f.half.y, 0);
                    if (d >= f.band) continue;
                    float k = d / f.band; k = k * k * (3 - 2 * k); v[i].y = f.ground + (p.y - f.ground) * k;
                }
        }
        void Awake() { instance = this; }
        void Start()
        {
            try { Build(); Built++; }
            catch (Exception e) { Error = e.GetType().Name + ": " + e.Message; Debug.LogWarning("[Starlight Cabaret] Places: " + Error); }
        }
        void OnDestroy() { if (instance == this) instance = null; foreach (var o in owned) if (o) Destroy(o); owned.Clear(); if (readingPanel) Destroy(readingPanel); }

        Material Paint(string name) => palette.TryGetValue(name, out var m) ? m : palette.TryGetValue("Oak", out m) ? m : null;
        static Vector3 V(JToken t) => new Vector3((float)t[0], (float)t[1], (float)t[2]);

        void Build()
        {
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>(true)) foreach (var m in renderer.sharedMaterials) if (m && !palette.ContainsKey(m.name)) palette[m.name] = m;
            if (estate != null) foreach (var m in estate.Paints) if (m && !palette.ContainsKey(m.name)) palette[m.name] = m;
            JObject doc;
            using (var stream = typeof(Places).Assembly.GetManifestResourceStream("Places.json")) using (var reader = new StreamReader(stream ?? throw new InvalidDataException("no places"))) doc = JObject.Parse(reader.ReadToEnd());
            foreach (var name in new[] { "places-wind-boards", "places-door-creak-1", "places-door-creak-2", "places-lantern-squeak", "places-wagon-groan", "fire", "wood-03", "wood-06" })
            {
                using var s = typeof(Places).Assembly.GetManifestResourceStream("CabaretAudio." + name + ".wav"); if (s == null) continue;
                using var r = new BinaryReader(s); var clip = EventFoley.ReadPcm(r, name); if (clip) { owned.Add(clip); clips[name] = clip; }
            }
            font = Resources.FindObjectsOfTypeAll<TMPro.TextMeshProUGUI>().Select(t => t.font).FirstOrDefault(f => f);
            var meshes = ((JArray)doc["meshes"]).ToDictionary(m => (string)m["name"], m => (JObject)m);
            foreach (JObject place in doc["places"]) sites.Add(Make(place, meshes));
            Colliders = ((JArray)doc["colliders"]).Count;
            Debug.Log("[Starlight Cabaret] Places: " + sites.Count + " (" + string.Join(", ", sites.Select(s => s.Id)) + "), " + Triangles + " triangles in " + Materials + " materials, " + Colliders + " boxes, " + Notes + " letters, sounds " + clips.Count);
        }

        Site Make(JObject place, Dictionary<string, JObject> meshes)
        {
            var site = new Site { Id = (string)place["id"], Title = (string)place["title"], Centre = V(place["centre"]), Radius = (float)place["radius"] };
            site.Root = new GameObject("Place " + site.Id); site.Root.transform.SetParent(transform, false);
            // ---- the building: one mesh, one part per material of the estate
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var subs = new List<List<int>>(); var paints = new List<Material>();
            foreach (JObject part in place["parts"])
            {
                var paint = Paint((string)part["material"]); if (!paint) continue;
                int b = v.Count; foreach (var q in part["vertices"]) v.Add(V(q)); foreach (var q in part["normals"]) n.Add(V(q)); foreach (var q in part["uv"]) uv.Add(new Vector2((float)q[0], (float)q[1]));
                var t = new List<int>(); foreach (var q in part["triangles"]) { t.Add(b + (int)q[0]); t.Add(b + (int)q[1]); t.Add(b + (int)q[2]); }
                subs.Add(t); paints.Add(paint); Triangles += t.Count / 3;
            }
            var mesh = new Mesh { name = "Place " + site.Id, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; owned.Add(mesh);
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.subMeshCount = subs.Count;
            for (int i = 0; i < subs.Count; i++) mesh.SetTriangles(subs[i], i, false);
            mesh.RecalculateBounds(); Materials += subs.Count;
            var go = new GameObject("Place " + site.Id + " building"); go.transform.SetParent(site.Root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh; var drawn = go.AddComponent<MeshRenderer>(); drawn.sharedMaterials = paints.ToArray();
            drawn.shadowCastingMode = ShadowCastingMode.On; drawn.receiveShadows = true;
            // ---- what the server collides with as triangles (roof, gables, blown-in snow)
            foreach (var name in place["meshes"].Select(x => (string)x))
            {
                if (!meshes.TryGetValue(name, out var m)) continue;
                var solid = new Mesh { name = name }; owned.Add(solid);
                solid.SetVertices(m["vertices"].Select(V).ToList());
                var t = new List<int>(); foreach (var q in m["triangles"]) { t.Add((int)q[0]); t.Add((int)q[1]); t.Add((int)q[2]); }
                solid.SetTriangles(t, 0); solid.RecalculateBounds();
                var c = new GameObject(name + " collision"); c.transform.SetParent(site.Root.transform, false); c.layer = gameObject.layer;
                var collider = c.AddComponent<MeshCollider>(); collider.sharedMesh = solid;
                if ((bool?)m["snow"] == true) CabaretGround.Mark(collider, transform, global::Materials.Type.Snow);
            }
            // The floor boards, the loft and the bench sound of wood underfoot (VenueModel stood their boxes).
            foreach (var label in new[] { "floor", "loft", "bench" })
            {
                var box = transform.Find("Places " + site.Id + " " + label + " collision"); var col = box ? box.GetComponent<Collider>() : null;
                if (col) CabaretGround.Mark(col, transform, global::Materials.Type.Wood);
            }
            // ---- firelight out of the windows and the doorway: soft cards, brighter at night, wavering with the fire
            foreach (JObject g in place["glows"])
            {
                var card = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(card.GetComponent<Collider>()); card.name = "Place glow"; card.transform.SetParent(site.Root.transform, false);
                var normal = V(g["normal"]); card.transform.localPosition = V(g["at"]); card.transform.localRotation = Quaternion.LookRotation(-normal, Vector3.up);
                card.transform.localScale = new Vector3((float)g["size"][0] * 1.7f, (float)g["size"][1] * 1.7f, 1);
                var r = card.GetComponent<MeshRenderer>(); r.sharedMaterial = GlowPaint(); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                var colour = new Color((float)g["colour"][0], (float)g["colour"][1], (float)g["colour"][2]);
                site.Glows.Add(new Glow { T = card.transform, R = r, Level = (float)g["level"], Colour = colour, Seed = site.Glows.Count * 1.7f, Lamp = (bool?)g["lamp"] == true, Door = (bool?)g["door"] == true });
            }
            // ---- the fire on the floor is a grounds campfire (layout.json): give its light a name of its own, and the shared look
            if (place["fire"] is JArray) { site.Fire = true; StartCoroutine(BindFire(site, V(place["fire"]))); }
            // ---- smoke through the roof
            foreach (JObject s in place["smoke"]) site.Smoke = Smoke(site.Root.transform, V(s["at"]), (float)s["rate"], (float)s["height"]);
            // ---- the letters
            foreach (JObject note in place["notes"]) site.Detail.Add(Page(site, note));
            // ---- the door and the lantern are props of the server's (NativeProps draws them); this dresses them
            if (place["door"] is JObject door) { site.DoorAnchor = V(door["anchor"]); site.DoorAt = V(door["position"]); }
            if (place["lantern"] is JObject lantern) { site.LanternAnchor = V(lantern["anchor"]); site.LanternAt = V(lantern["position"]); }
            // ---- sounds: the wind in the boards, the fire on the floor; creaks are played as things move
            foreach (JObject s in place["sounds"])
            {
                if (!clips.TryGetValue((string)s["clip"], out var clip)) continue;
                var a = Emitter(site.Root.transform, V(s["at"]), (float)s["near"], (float)s["far"]); a.clip = clip; a.loop = true; a.volume = (float)s["level"]; a.time = UnityEngine.Random.value * clip.length; a.Play();
            }
            if (place["fire"] is JArray && clips.TryGetValue("fire", out var crackle))
            {
                var a = Emitter(site.Root.transform, V(place["fire"]) + Vector3.up * .4f, 1.5f, 13); a.clip = crackle; a.loop = true; a.volume = .38f; a.time = crackle.length * .71f; a.Play();
            }
            site.Voice = Emitter(site.Root.transform, site.DoorAt, 1.5f, 16); site.Voice.loop = false;
            return site;
        }

        AudioSource Emitter(Transform parent, Vector3 at, float near, float far)
        {
            var go = new GameObject("Place sound"); go.transform.SetParent(parent, false); go.transform.localPosition = at;
            var a = go.AddComponent<AudioSource>(); a.playOnAwake = false; a.spatialBlend = 1; a.minDistance = near; a.maxDistance = far; a.rolloffMode = AudioRolloffMode.Linear; a.dopplerLevel = 0;
            return a;
        }

        Texture2D Soft()
        {
            if (soft) return soft;
            soft = new Texture2D(64, 64, TextureFormat.RGBA32, false) { name = "Place glow", wrapMode = TextureWrapMode.Clamp }; owned.Add(soft);
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
                {
                    float dx = (x - 31.5f) / 31.5f, dy = (y - 31.5f) / 31.5f; float d = Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx * .8f + dy * dy));
                    soft.SetPixel(x, y, new Color(1, 1, 1, d * d));
                }
            soft.Apply(false, true); return soft;
        }
        // The grounds draw every layout campfire with a light named "Grounds firelight"; 2.25's FireWorld (branch red/225-fire)
        // binds the one such light it finds to the north glade's fire. This one is renamed so it cannot be taken for that.
        // HOOK(fire): the shared fire look, FireFx.Create(parent, foot, FireLook.Hearth, .3f, seed, false, null), asked for by
        // reflection so this branch builds without the fire branch; after both are merged it may be called directly. The
        // server's heat (roasting, sparklers) for this fire needs an entry in cabaret.json "fire_sources" (fire's export).
        System.Collections.IEnumerator BindFire(Site site, Vector3 local)
        {
            var foot = site.Root.transform.TransformPoint(local + Vector3.up * .12f);
            for (float until = Time.time + 15; Time.time < until; )
            {
                var light = FindObjectsOfType<Light>().FirstOrDefault(l => l.name == "Grounds firelight" && (l.transform.position - foot).sqrMagnitude < 2.5f);
                if (light) { light.name = "Places firelight"; Debug.Log("[Starlight Cabaret] Places: the " + site.Id + " fire's light is its own"); break; }
                yield return null;
            }
            var fx = Type.GetType("StarlightCabaret.FireFx"); var look = Type.GetType("StarlightCabaret.FireLook");
            if (fx == null || look == null) yield break;
            Shared(fx, look, site, foot);
        }
        void Shared(Type fx, Type look, Site site, Vector3 foot)
        {
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            try
            {
                if (!(bool)fx.GetProperty("Supported", any).GetValue(null)) return;
                var made = fx.GetMethod("Create", any).Invoke(null, new object[] { site.Root.transform, foot, Enum.Parse(look, "Hearth"), .3f, 225, false, null }) as Component;
                if (made) site.Detail.Add(made.gameObject);
                Debug.Log("[Starlight Cabaret] Places: the " + site.Id + " fire drawn with FireFx: " + (bool)made);
            }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Places: FireFx for the " + site.Id + " fire failed: " + e.Message); }
        }
        Material GlowPaint()
        {
            if (glowPaint) return glowPaint;
            var shader = new[] { "Legacy Shaders/Particles/Additive", "Particles/Additive", "Sprites/Default" }.Select(Shader.Find).FirstOrDefault(s => s && s.isSupported);
            glowPaint = new Material(shader) { name = "Place glow", mainTexture = Soft() }; owned.Add(glowPaint);
            if (glowPaint.HasProperty("_TintColor")) glowPaint.SetColor("_TintColor", new Color(.5f, .5f, .5f, .5f));
            glowPaint.renderQueue = 3100;
            return glowPaint;
        }

        ParticleSystem Smoke(Transform parent, Vector3 at, float rate, float height)
        {
            var shader = new[] { "Legacy Shaders/Particles/Alpha Blended", "Sprites/Default", "Particles/Standard Unlit" }.Select(Shader.Find).FirstOrDefault(s => s && s.isSupported);
            if (!shader) return null;
            var go = new GameObject("Place smoke"); go.transform.SetParent(parent, false); go.transform.localPosition = at; go.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            var puffs = go.AddComponent<ParticleSystem>(); puffs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = puffs.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 48; main.loop = true; main.playOnAwake = true;
            float life = height / .9f; main.startLifetime = new ParticleSystem.MinMaxCurve(life * .7f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.7f, 1.1f); main.startSize = new ParticleSystem.MinMaxCurve(.5f, .9f);
            main.startColor = new Color(.42f, .44f, .5f, .35f); main.gravityModifier = -.01f; main.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
            var emission = puffs.emission; emission.rateOverTime = rate;
            var shape = puffs.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 8f; shape.radius = .35f;
            var grow = puffs.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 4.5f));
            var fade = puffs.colorOverLifetime; fade.enabled = true; var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, .8f, .6f), 0), new GradientColorKey(Color.white, .25f), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .12f), new GradientAlphaKey(.55f, .55f), new GradientAlphaKey(0, 1) }); fade.color = g;
            // The wind takes it toward the south-east, as it lays the drifts.
            var wind = puffs.velocityOverLifetime; wind.enabled = true; wind.space = ParticleSystemSimulationSpace.World;
            wind.x = new ParticleSystem.MinMaxCurve(.25f, .45f); wind.y = new ParticleSystem.MinMaxCurve(0, 0); wind.z = new ParticleSystem.MinMaxCurve(-.25f, -.1f);
            var drift = puffs.noise; drift.enabled = true; drift.strength = .25f; drift.frequency = .35f; drift.scrollSpeed = .2f;
            var paint = new Material(shader) { name = "Place smoke", mainTexture = Soft() }; owned.Add(paint);
            if (paint.HasProperty("_TintColor")) paint.SetColor("_TintColor", new Color(.5f, .5f, .5f, .5f));
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = paint; r.renderMode = ParticleSystemRenderMode.Billboard; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            puffs.Play(); return puffs;
        }

        GameObject Page(Site site, JObject note)
        {
            var at = V(note["at"]); var along = V(note["along"]).normalized; float w = (float)note["size"][0], h = (float)note["size"][1]; bool photo = (string)note["kind"] == "photo";
            var sheet = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(sheet.GetComponent<Collider>()); sheet.name = photo ? "Place photograph" : "Place letter";
            sheet.transform.SetParent(site.Root.transform, false); sheet.transform.localPosition = at + Vector3.up * .004f;
            // Lying flat, its top toward `along` turned a quarter: a quad faces -z, so it is laid face up.
            sheet.transform.localRotation = Quaternion.LookRotation(Vector3.down, along); sheet.transform.localScale = new Vector3(w, h, 1);
            var r = sheet.GetComponent<MeshRenderer>(); r.sharedMaterial = photo ? PhotoPaint() : PaperPaint(); r.shadowCastingMode = ShadowCastingMode.Off;
            string text = (string)note["text"];
            if (!photo && !string.IsNullOrEmpty(text) && font)
            {
                var t = new GameObject("Writing").AddComponent<TMPro.TextMeshPro>(); t.transform.SetParent(sheet.transform, false); t.transform.localPosition = new Vector3(0, 0, -.002f);
                t.transform.localScale = new Vector3(1 / w, 1 / h, 1) * .01f;
                t.font = font; t.rectTransform.sizeDelta = new Vector2(w * 100 * .86f, h * 100 * .88f); t.enableAutoSizing = true; t.fontSizeMin = .5f; t.fontSizeMax = 2.4f;
                t.alignment = TMPro.TextAlignmentOptions.TopLeft; t.color = new Color(.16f, .12f, .1f, .92f); t.text = text; t.enableWordWrapping = true;
            }
            site.Notes.Add(new Note { At = at, Along = along, Text = photo ? "Фотография: обходчик у сторожки, рядом — девочка с фонарём. На обороте: «Ёлка, 19.. Кузьма и Варя»." : text, Shown = sheet.transform });
            Notes++;
            return sheet;
        }
        Material PaperPaint()
        {
            if (paperPaint) return paperPaint;
            var like = Paint("Ivory"); paperPaint = like ? new Material(like) { name = "Place paper" } : new Material(Shader.Find("Standard")) { name = "Place paper" }; owned.Add(paperPaint);
            paperPaint.color = new Color(.86f, .8f, .66f); if (paperPaint.HasProperty("_MainTex")) paperPaint.SetTexture("_MainTex", null);
            return paperPaint;
        }
        Material PhotoPaint()
        {
            if (photoPaint) return photoPaint;
            var like = Paint("Ivory"); photoPaint = like ? new Material(like) { name = "Place photograph" } : new Material(Shader.Find("Standard")) { name = "Place photograph" }; owned.Add(photoPaint);
            var picture = new Texture2D(48, 36, TextureFormat.RGBA32, false) { name = "Place photograph", wrapMode = TextureWrapMode.Clamp }; owned.Add(picture);
            for (int y = 0; y < 36; y++) for (int x = 0; x < 48; x++)
                {
                    bool edge = x < 3 || y < 3 || x > 44 || y > 32;
                    float tone = edge ? .86f : .32f + .25f * Mathf.PerlinNoise(x * .15f, y * .15f) + (Mathf.Abs(x - 16) < 3 && y > 6 && y < 26 ? -.18f : 0) + (Mathf.Abs(x - 30) < 2 && y > 6 && y < 18 ? -.16f : 0);
                    picture.SetPixel(x, y, new Color(tone * 1.05f, tone * .9f, tone * .7f));
                }
            picture.Apply(false, true); photoPaint.color = Color.white; if (photoPaint.HasProperty("_MainTex")) photoPaint.SetTexture("_MainTex", picture);
            return photoPaint;
        }

        // ---- the door's boards and the lantern's wire, put on the server's props as they appear
        void Dress(Site site)
        {
            if (site.Door && site.Lantern) return;
            var props = GetComponent<NativeProps>(); if (!props) return;
            foreach (Transform child in props.transform)
            {
                if (!child.name.StartsWith("Native prop ", StringComparison.Ordinal)) continue;
                if (!site.Door && child.name.EndsWith("• lodge_door", StringComparison.Ordinal) && (child.position - transform.TransformPoint(site.DoorAt)).sqrMagnitude < 4) DressDoor(site, child);
                else if (!site.Lantern && child.name.EndsWith("• lantern", StringComparison.Ordinal) && (child.position - transform.TransformPoint(site.LanternAt)).sqrMagnitude < 2.5f) HangLantern(site, child);
            }
        }
        void DressDoor(Site site, Transform door)
        {
            var body = door.Find("Body"); var plain = body ? body.GetComponent<Renderer>() : null; if (!body) return;
            var size = body.localScale; // the box: width along x, height y, thickness z
            var shape = new ClockTower.Shape();
            int boards = 5; float w = size.x / boards;
            for (int i = 0; i < boards; i++) shape.Box(i % 2 == 0 ? "Chestnut" : "Walnut", new Vector3(-size.x / 2 + w * (i + .5f), (i % 3 - 1) * .012f, 0), new Vector3(w - .008f, size.y - (i % 3) * .025f, size.z));
            foreach (float y in new[] { -.62f, .62f }) shape.Box("Oak", new Vector3(0, y, -size.z / 2 - .012f), new Vector3(size.x - .06f, .11f, .025f));
            // the brace, from low at the free edge up to the pin's side
            var brace = Quaternion.Euler(0, 0, Mathf.Atan2(1.24f, size.x - .1f) * Mathf.Rad2Deg);
            Turned(shape, "Oak", new Vector3(0, 0, -size.z / 2 - .012f), new Vector3(Mathf.Sqrt(1.24f * 1.24f + (size.x - .1f) * (size.x - .1f)) - .06f, .1f, .022f), brace);
            foreach (float y in new[] { -.62f, .62f }) foreach (float side in new[] { -1f, 1f }) shape.Box("Iron", new Vector3(-size.x / 2 + .2f, y, side * (size.z / 2 + .008f)), new Vector3(.42f, .05f, .012f));
            shape.Box("Iron", new Vector3(size.x / 2 - .12f, .02f, -size.z / 2 - .03f), new Vector3(.03f, .14f, .03f));
            shape.Box("Iron", new Vector3(size.x / 2 - .12f, .02f, size.z / 2 + .03f), new Vector3(.03f, .14f, .03f));
            var order = shape.T.Keys.ToList(); var mesh = shape.Bake("Lodge door", order); owned.Add(mesh);
            var dressed = new GameObject("Door boards"); dressed.transform.SetParent(door, false);
            dressed.AddComponent<MeshFilter>().sharedMesh = mesh; var r = dressed.AddComponent<MeshRenderer>(); r.sharedMaterials = order.Select(Paint).ToArray(); r.shadowCastingMode = ShadowCastingMode.On;
            if (plain) plain.enabled = false;
            site.Door = door; site.DoorHome = door.rotation; site.DoorBody = door.GetComponentInChildren<Collider>();
            // Light round its edges while it is shut: the gap between the boards and the jambs.
        }
        /// A box turned by q about its middle (Shape.Box stands boxes upright only).
        static void Turned(ClockTower.Shape shape, string m, Vector3 c, Vector3 size, Quaternion q)
        {
            Vector3 P(float x, float y, float z) => c + q * Vector3.Scale(new Vector3(x, y, z), size * .5f);
            shape.Quad(m, P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1)); shape.Quad(m, P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1));
            shape.Quad(m, P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1)); shape.Quad(m, P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1));
            shape.Quad(m, P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1)); shape.Quad(m, P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1));
        }
        void HangLantern(Site site, Transform lantern)
        {
            site.Lantern = lantern; site.LanternHome = lantern.rotation;
            var wire = new GameObject("Lantern wire").AddComponent<LineRenderer>(); wire.transform.SetParent(site.Root.transform, false);
            wire.useWorldSpace = true; wire.positionCount = 2; wire.startWidth = wire.endWidth = .012f; wire.numCapVertices = 0; wire.shadowCastingMode = ShadowCastingMode.Off;
            if (!wirePaint) { wirePaint = new Material(Shader.Find("Sprites/Default")) { name = "Lantern wire", color = new Color(.08f, .08f, .09f) }; owned.Add(wirePaint); }
            wire.sharedMaterial = wirePaint; site.Wire = wire;
            site.Lamp = lantern.GetComponentInChildren<Light>();
            // In the lodge the fire already lights the room: the lantern is a warm point in it, not a second fire. By the wagon it
            // is the only light there is: it lights the buffer stop, the parcels and the wagon's broken door.
            if (site.Lamp) { site.Lamp.intensity = site.Fire ? 1.1f : 1.9f; site.Lamp.range = site.Fire ? 4.5f : 7.5f; }
        }

        void Update()
        {
            var eye = Camera.main ? Camera.main.transform : null; float t = Time.time;
            Note looked = null;
            foreach (var site in sites)
            {
                Dress(site);
                float far = eye ? Vector3.Distance(eye.position, transform.TransformPoint(site.Centre)) : 0;
                bool near = far < 45; if (near != site.Near) { site.Near = near; foreach (var d in site.Detail) if (d) d.SetActive(near); }
                // The fire wavers; so does the light it lets out.
                float flicker = .72f + .2f * Mathf.PerlinNoise(t * 2.7f, 3.1f) + .08f * Mathf.Sin(t * 13.1f);
                foreach (var g in site.Glows)
                {
                    // The doorway's light grows as the door opens; a lamp burns steady, the fire's light wavers.
                    float open = g.Door && site.Door ? Mathf.Lerp(.25f, 1.4f, Mathf.Clamp01(Mathf.Abs(site.DoorAngle) / 60f)) : 1;
                    var c = g.Colour * (g.Level * (g.Lamp ? .95f + .05f * Mathf.Sin(t * 1.3f + g.Seed) : flicker) * open);
                    if (g.R.sharedMaterial.HasProperty("_TintColor")) { var block = new MaterialPropertyBlock(); block.SetColor("_TintColor", new Color(c.r * .5f, c.g * .5f, c.b * .5f, .5f)); g.R.SetPropertyBlock(block); }
                    else { var block = new MaterialPropertyBlock(); block.SetColor("_Color", new Color(c.r, c.g, c.b, .6f)); g.R.SetPropertyBlock(block); }
                }
                // The door: how far open it is, and its creak while it swings.
                if (site.Door)
                {
                    // The local player's own body does not meet the door: the walk's prediction goes through a pushable thing's
                    // sides as the server lets one shove it, and the game's rigidbody, overlapping it, was thrown up through the roof.
                    var pc = PlayerController.instance;
                    if (pc && site.DoorBody && site.Kept != pc) { foreach (var c in pc.GetComponentsInChildren<Collider>(true)) Physics.IgnoreCollision(c, site.DoorBody, true); if (pc.rb) foreach (var c in pc.rb.GetComponentsInChildren<Collider>(true)) Physics.IgnoreCollision(c, site.DoorBody, true); site.Kept = pc; }
                    float angle = Vector3.SignedAngle(site.DoorHome * Vector3.right, site.Door.rotation * Vector3.right, Vector3.up);
                    float speed = Mathf.Abs(angle - site.DoorAngle) / Mathf.Max(Time.deltaTime, .001f);
                    if (speed > 28 && site.LastDoorSpeed <= 28 && t - site.CreakAt > 1.1f && near && site.Voice)
                    {
                        var clip = clips.TryGetValue(UnityEngine.Random.value < .5f ? "places-door-creak-1" : "places-door-creak-2", out var c1) ? c1 : null;
                        if (clip) { site.Voice.transform.position = site.Door.position; site.Voice.pitch = UnityEngine.Random.Range(.9f, 1.08f); site.Voice.PlayOneShot(clip, Mathf.Clamp01(.35f + speed / 240f)); site.CreakAt = t; Creaks++; }
                    }
                    // Shut against the jamb, fast: a knock.
                    if (Mathf.Abs(angle) < 2 && Mathf.Abs(site.DoorAngle) >= 2 && site.LastDoorSpeed > 40 && site.Voice && clips.TryGetValue("wood-06", out var knock)) site.Voice.PlayOneShot(knock, .8f);
                    site.LastDoorSpeed = speed; site.DoorAngle = angle;
                }
                if (site.Lantern)
                {
                    var top = site.Lantern.position + site.Lantern.rotation * (Vector3.up * .18f);
                    site.Wire.SetPosition(0, transform.TransformPoint(site.LanternAnchor)); site.Wire.SetPosition(1, top); site.Wire.enabled = site.Lantern.gameObject.activeInHierarchy;
                    float angle = Vector3.SignedAngle(Vector3.down, (top - transform.TransformPoint(site.LanternAnchor)).normalized, site.Lantern.right);
                    float spin = (angle - site.LanternAngle) / Mathf.Max(Time.deltaTime, .001f);
                    // At the end of a swing (the turn reverses) with some swing to it: the hook squeaks.
                    if (Mathf.Sign(spin) != Mathf.Sign(site.LanternSpin) && Mathf.Abs(angle) > 9 && t - site.SqueakAt > .5f && near && clips.TryGetValue("places-lantern-squeak", out var squeak))
                    { AudioSource.PlayClipAtPoint(squeak, top, Mathf.Clamp01(Mathf.Abs(angle) / 50f) * .6f); site.SqueakAt = t; Squeaks++; }
                    if (Mathf.Abs(spin) > .5f) site.LanternSpin = spin; site.LanternAngle = angle;
                }
                // A letter looked at up close is read.
                if (eye && near) foreach (var note in site.Notes)
                    {
                        if (string.IsNullOrEmpty(note.Text) || !note.Shown) continue;
                        var to = note.Shown.position - eye.position; if (to.sqrMagnitude > 2.2f * 2.2f) continue;
                        if (Vector3.Angle(eye.forward, to) < 11) { looked = note; break; }
                    }
            }
            Read(looked);
        }

        void Read(Note note)
        {
            if (note == reading) return;
            reading = note;
            if (note == null) { if (readingPanel) readingPanel.SetActive(false); return; }
            if (!readingPanel)
            {
                readingPanel = new GameObject("Place reading"); DontDestroyOnLoad(readingPanel);
                var canvas = readingPanel.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 40;
                var scaler = readingPanel.AddComponent<UnityEngine.UI.CanvasScaler>(); scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080);
                var paper = new GameObject("Paper").AddComponent<UnityEngine.UI.Image>(); paper.transform.SetParent(readingPanel.transform, false); paper.color = new Color(.93f, .88f, .76f, .94f);
                var rt = paper.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(.5f, 0); rt.pivot = new Vector2(.5f, 0); rt.anchoredPosition = new Vector2(0, 120); rt.sizeDelta = new Vector2(760, 300);
                readingText = new GameObject("Text").AddComponent<TMPro.TextMeshProUGUI>(); readingText.transform.SetParent(paper.transform, false);
                if (font) readingText.font = font; readingText.color = new Color(.18f, .13f, .1f); readingText.enableAutoSizing = true; readingText.fontSizeMin = 18; readingText.fontSizeMax = 30;
                var tr = readingText.rectTransform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = new Vector2(34, 24); tr.offsetMax = new Vector2(-34, -24); readingText.alignment = TMPro.TextAlignmentOptions.TopLeft;
            }
            readingText.text = note.Text; readingPanel.SetActive(true);
        }
    }
}
