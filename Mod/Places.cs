using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // Places off the paths. The post, rooftop and hidden passages use the
    // same estate frame as the original lodges and the native walking map.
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
    internal sealed partial class Places : MonoBehaviour
    {
        static Places instance;
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        readonly Dictionary<string, Material> palette = new Dictionary<string, Material>();
        readonly List<Site> sites = new List<Site>();
        // The baked buildings release their render geometry after upload.
        // Their small static collision meshes still describe the roofs.
        internal readonly List<MeshCollider> WeatherCover = new List<MeshCollider>();
        // The old ice is a painted floor 2 cm above the shared snowfield collider.
        // Keep the mouth's exact outline, including the snowy crawl exit at the back.
        Transform grottoFrame;
        Bounds grottoBounds;
        readonly List<(Vector3 a, Vector3 b, Vector3 c)> grottoFloor = new List<(Vector3, Vector3, Vector3)>();
        internal static bool OnGrottoFloor(Vector3 world)
        {
            var site = instance;
            if (!site || !site.grottoFrame) return false;
            var p = site.grottoFrame.InverseTransformPoint(world);
            if (!site.grottoBounds.Contains(p)) return false;
            static float Side(Vector3 a, Vector3 b, Vector3 q) =>
                (b.x - a.x) * (q.z - a.z) - (b.z - a.z) * (q.x - a.x);
            foreach (var t in site.grottoFloor)
            {
                float a = Side(t.a, t.b, p), b = Side(t.b, t.c, p), c = Side(t.c, t.a, p);
                if ((a >= 0 && b >= 0 && c >= 0) || (a <= 0 && b <= 0 && c <= 0)) return true;
            }
            return false;
        }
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
        internal static int Creaks, Squeaks, Rings, IciclesBroken, IciclesWhole, PotsDressed;
        internal static float BellAngle => instance ? instance.sites.Where(s => s.Bell).Select(s => s.BellAngle).FirstOrDefault() : 0;
        internal static bool BellHung => instance && instance.sites.Any(s => s.Bell);
        internal static bool InEcho => instance && instance.sites.Any(s => s.Echo && s.Echo.enabled && Camera.main && Vector3.Distance(Camera.main.transform.position, s.Echo.transform.position) < s.Echo.maxDistance);
        internal static Vector3 Centre(string id) => instance ? instance.sites.Where(s => s.Id == id).Select(s => s.Centre).FirstOrDefault() : Vector3.zero;

        sealed class Note { internal Vector3 At; internal Vector3 Along; internal string Text; internal Transform Shown; }
        sealed class Glow { internal Transform T; internal Renderer R; internal float Level; internal Color Colour; internal float Seed; internal bool Lamp, Door; }
        sealed class Site
        {
            internal OwlPost Post;
            internal ServiceRoute Route;
            internal bool Fire; // a fire burns there: the hung lantern is only a warm point beside it
            internal string Id, Title; internal Vector3 Centre; internal float Radius; internal GameObject Root;
            internal readonly List<Glow> Glows = new List<Glow>(); internal readonly List<Note> Notes = new List<Note>();
            internal readonly List<GameObject> Detail = new List<GameObject>(); internal ParticleSystem Smoke;
            internal Vector3? DoorAnchor, LanternAnchor; internal Vector3 DoorAt, LanternAt; internal Transform Door, Lantern; internal LineRenderer Wire; internal Collider DoorBody; internal PlayerController Kept;
            internal Quaternion DoorHome; internal float DoorAngle, LanternAngle, LastDoorSpeed, LanternSpin, CreakAt = -9, SqueakAt = -9;
            internal AudioSource Voice; internal Light Lamp; internal bool Near;
            // 2.25 pass 2: the hung lamp's own strength (the greenhouse), the grotto's icicles and echo, the belfry's bell, pots
            internal float LampIntensity = -1, LampRange = -1;
            internal readonly List<Icicle> Icicles = new List<Icicle>(); internal Mesh IcicleMesh; internal ParticleSystem Shards; internal bool IciclesDirty = true;
            internal AudioReverbZone Echo;
            internal Vector3 BellAnchor, BellAt, BellAxis; internal Transform Bell; internal AudioSource BellVoice; internal float BellAngle, BellSpin, Clapper, ClapperSpin, RungAt = -9;
            internal readonly List<Transform> Pots = new List<Transform>(); internal float LookedFor = -9;
            internal readonly Dictionary<Transform, Vector3> PropWas = new Dictionary<Transform, Vector3>();
        }
        sealed class Icicle { internal Vector3 Top; internal float Length, Radius, Grow = 1, BrokenAt = -999; }

        internal void Bind(VenueModel venue) { estate = venue; }
        void Awake() { instance = this; }
        void Start()
        {
            // (2.34.19) Behind the loading screen the build is spread over frames (HallStaging); otherwise it runs here.
            HallStaging.Run(BuildSteps(), "places", e => { Error = e.GetType().Name + ": " + e.Message; Debug.LogWarning("[Starlight Cabaret] Places: " + Error); });
            SnowBurst.Struck += Struck;
        }
        System.Collections.IEnumerator BuildSteps() { yield return Build(); Built++; }
        void OnDestroy() { UnbindDoor(); town?.Dispose(); town = null; water?.Dispose(); water = null; road?.Dispose(); road = null; film?.Dispose(); film = null; kin?.Clear(); kin = null; UnbindFlight(); SnowBurst.Struck -= Struck; if (instance == this) instance = null; foreach (var o in owned) if (o) Destroy(o); owned.Clear(); if (readingPanel) Destroy(readingPanel); }

        Material Paint(string name) => palette.TryGetValue(name, out var m) ? m : palette.TryGetValue("Oak", out m) ? m : null;
        static Vector3 V(JToken t) => new Vector3((float)t[0], (float)t[1], (float)t[2]);

        static System.Threading.Tasks.Task<(JObject, Dictionary<JToken, PartArrays>)> ahead;
        Dictionary<JToken, PartArrays> shapes;
        sealed class PartArrays { internal Vector3[] V, N; internal Vector2[] U; internal int[] T; }
        internal static void PrepareAhead() { ahead = ahead ?? HallWork.Run(HallWork.Drawn, ReadAhead); }
        static (JObject, Dictionary<JToken, PartArrays>) ReadAhead()
        {
            JObject doc; var made = new Dictionary<JToken, PartArrays>();
            using (var stream = typeof(Places).Assembly.GetManifestResourceStream("Places.json")) using (var reader = new StreamReader(stream ?? throw new InvalidDataException("no places"))) doc = JObject.Parse(reader.ReadToEnd());
            foreach (var place in doc["places"]) if (place["parts"] is JArray parts) foreach (var part in parts) made[part] = Arrays(part);
            foreach (var mesh in doc["meshes"]) made[mesh] = Arrays(mesh);
            return (doc, made);
        }
        static PartArrays Arrays(JToken part) => new PartArrays
        {
            V = part["vertices"].Select(V).ToArray(), N = part["normals"]?.Select(V).ToArray(),
            U = part["uv"]?.Select(q => new Vector2((float)q[0], (float)q[1])).ToArray(),
            T = part["triangles"].SelectMany(q => new[] { (int)q[0], (int)q[1], (int)q[2] }).ToArray(),
        };
        PartArrays ShapeOf(JToken part) => shapes != null && shapes.TryGetValue(part, out var made) ? made : Arrays(part);

        System.Collections.IEnumerator Build()
        {
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>(true)) foreach (var m in renderer.sharedMaterials) if (m && !palette.ContainsKey(m.name)) palette[m.name] = m;
            if (estate != null) foreach (var m in estate.Paints) if (m && !palette.ContainsKey(m.name)) palette[m.name] = m;
            yield return null;
            MakePaints();
            yield return null;
            // (2.34.40) read, and its meshes made into arrays, on a worker from the join's click (PrepareAhead)
            var reading = ahead ?? HallWork.Run(HallWork.Drawn, ReadAhead); ahead = null;
            while (!reading.IsCompleted) yield return reading;
            var (doc, arrays) = reading.Result; shapes = arrays;
            foreach (var name in new[] { "places-pin", "places-teabell", "places-bronze", "places-listen", "places-carousel", "places-catch", "places-leap", "places-starfall", "places-toss", "places-north", "places-dawn", "places-wings", "places-starpost", "stall-paper-rustle", "places-wind-boards", "places-door-creak-1", "places-door-creak-2", "places-lantern-squeak", "places-wagon-groan", "fire", "wood-03", "wood-06", "places-bell", "places-owl", "places-valve", "places-midnight", "places-bird", "places-foxes", "places-punch", "places-twelve", "places-railbeat", "places-points", "places-departure", "places-arrival", "places-dial", "places-whistle", "places-stars", "ice-01", "ice-02", "ice-03", "ice-04", "ice-05", "ice-06" })
            {
                using var s = typeof(Places).Assembly.GetManifestResourceStream("CabaretAudio." + name + ".wav"); if (s == null) continue;
                using var r = new BinaryReader(s); var clip = EventFoley.ReadPcm(r, name); if (clip) { owned.Add(clip); clips[name] = clip; }
                yield return null;
            }
            font = Resources.FindObjectsOfTypeAll<TMPro.TextMeshProUGUI>().Select(t => t.font).FirstOrDefault(f => f);
            var meshes = ((JArray)doc["meshes"]).ToDictionary(m => (string)m["name"], m => (JObject)m);
            PlaceArtAhead("songbird"); PlaceArtAhead("winterplaces"); PlaceArtAhead("moondoor");
            yield return null;
            yield return LoadPlaceArt("songbird");
            yield return LoadPlaceArt("winterplaces");
            yield return BuildDoor();
            yield return null;
            foreach (JObject place in doc["places"]) { HallStaging.Part = (string)place["id"]; yield return Make(place, meshes, sites.Add); yield return null; }
            HallStaging.Part = null;
            // Once the post is there, whose owl it is.
            if (mail != null) { yield return null; gladeOwl = new GladeOwl(this); yield return null; }
            if (mail!=null && special!=null)
            {
                var site=doc["places"].First(place=>place["owl"]!=null);
                BuildVillagePost(special.Cavern,site["owl"]["delivery"]);
            }
            Colliders = ((JArray)doc["colliders"]).Count;
            Debug.Log("[Starlight Cabaret] Places: " + sites.Count + " (" + string.Join(", ", sites.Select(s => s.Id)) + "), " + Triangles + " triangles in " + Materials + " materials, " + Colliders + " boxes, " + Notes + " letters, sounds " + clips.Count);
        }

        Transform DrawParts(Transform parent, string label, JToken parts)
        {
            if (parts.Type == JTokenType.String) return ArtPart(parent, label, (string)parts);
            // ---- the building: one mesh, one part per material of the estate
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var subs = new List<List<int>>(); var paints = new List<Material>();
            foreach (JObject part in parts)
            {
                var paint = Paint((string)part["material"]); if (!paint) continue;
                int b = v.Count; var made = ShapeOf(part); v.AddRange(made.V); n.AddRange(made.N); uv.AddRange(made.U);
                var t = new List<int>(made.T.Length); foreach (int q in made.T) t.Add(b + q);
                if ((string)part["material"] == "Grotto floor" && t.Count > 0)
                {
                    grottoFrame = parent;
                    grottoBounds = new Bounds(v[t[0]], Vector3.zero);
                    foreach (int i in t) grottoBounds.Encapsulate(v[i]);
                    grottoBounds.Encapsulate(grottoBounds.max + Vector3.up * .001f);
                    grottoBounds.Encapsulate(grottoBounds.min - Vector3.up * .025f);
                    for (int i = 0; i < t.Count; i += 3) grottoFloor.Add((v[t[i]], v[t[i + 1]], v[t[i + 2]]));
                }
                subs.Add(t); paints.Add(paint); Triangles += t.Count / 3;
            }
            var mesh = new Mesh { name = label, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; owned.Add(mesh);
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.subMeshCount = subs.Count;
            for (int i = 0; i < subs.Count; i++) mesh.SetTriangles(subs[i], i, false);
            mesh.RecalculateBounds(); Materials += subs.Count;
            var go = new GameObject(label); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh; var drawn = go.AddComponent<MeshRenderer>(); drawn.sharedMaterials = paints.ToArray();
            drawn.shadowCastingMode = ShadowCastingMode.On; drawn.receiveShadows = true;
            return go.transform;
        }

        System.Collections.IEnumerator Make(JObject place, Dictionary<string, JObject> meshes, Action<Site> made)
        {
            var site = new Site { Id = (string)place["id"], Title = L.T((string)place["title"]), Centre = V(place["centre"]), Radius = (float)place["radius"] };
            site.Root = new GameObject("Place " + site.Id); site.Root.transform.SetParent(transform, false);
            DrawParts(site.Root.transform, "Place " + site.Id + " building", place["parts"]);
            yield return null;
            // ---- what the server collides with as triangles (roof, gables, blown-in snow)
            foreach (var name in place["meshes"].Select(x => (string)x))
            {
                if (!meshes.TryGetValue(name, out var m)) continue;
                yield return null;
                var solid = new Mesh { name = name }; owned.Add(solid);
                var shape = ShapeOf(m); solid.SetVertices(shape.V);
                solid.SetTriangles(shape.T, 0); solid.RecalculateBounds();
                var c = new GameObject(name + " collision"); c.transform.SetParent(site.Root.transform, false); c.layer = gameObject.layer;
                var collider = c.AddComponent<MeshCollider>(); collider.sharedMesh = solid;
                if (place["parts"].Type == JTokenType.String) WeatherCover.Add(collider);
                if ((bool?)m["snow"] == true) Grounds.RegisterSnow(collider, transform);
                else if (site.Id == "owlpost" || site.Id == "boiler" || site.Id == "rooftops") CabaretGround.Mark(collider, transform, global::Materials.Type.Wood);
            }
            // The floor boards, the loft and the bench sound of wood underfoot (VenueModel stood their boxes).
            foreach (var label in new[] { "floor", "loft", "bench", "watch", "south turn", "east turn" })
            {
                var box = transform.Find("Places " + site.Id + " " + label + " collision"); var col = box ? box.GetComponent<Collider>() : null;
                if (col) CabaretGround.Mark(col, transform, global::Materials.Type.Wood);
            }
            yield return null;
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
            yield return null;
            // ---- smoke through the roof
            foreach (JObject s in place["smoke"]) site.Smoke = Smoke(site.Root.transform, V(s["at"]), (float)s["rate"], (float)s["height"]);
            yield return null;
            // ---- the letters
            foreach (JObject note in place["notes"]) site.Detail.Add(Page(site, note));
            // ---- the door and the lantern are props of the server's (NativeProps draws them); this dresses them
            if (place["door"] is JObject door) { site.DoorAnchor = V(door["anchor"]); site.DoorAt = V(door["position"]); }
            if (place["lantern"] is JObject lantern) { site.LanternAnchor = V(lantern["anchor"]); site.LanternAt = V(lantern["position"]); }
            if (place["lamp"] is JObject lamp) { site.LampIntensity = (float)lamp["intensity"]; site.LampRange = (float)lamp["range"]; }
            if (place["bell"] is JObject bell) { site.BellAnchor = V(bell["anchor"]); site.BellAt = V(bell["position"]); site.BellAxis = V(bell["axis"]).normalized; }
            yield return null;
            // ---- icicles that break when something meets them, and grow back (the grotto's): one mesh, rebuilt when they change
            if (place["icicles"] is JArray icicles && icicles.Count > 0)
            {
                foreach (JObject i in icicles) site.Icicles.Add(new Icicle { Top = V(i["top"]), Length = (float)i["length"], Radius = (float)i["radius"] });
                site.IcicleMesh = new Mesh { name = "Place icicles " + site.Id }; owned.Add(site.IcicleMesh); site.IcicleMesh.MarkDynamic();
                var hung = new GameObject("Place icicles"); hung.transform.SetParent(site.Root.transform, false);
                hung.AddComponent<MeshFilter>().sharedMesh = site.IcicleMesh; var ir = hung.AddComponent<MeshRenderer>(); ir.sharedMaterial = Paint("Icicle"); ir.shadowCastingMode = ShadowCastingMode.Off;
                site.Detail.Add(hung); site.Shards = Shards(site.Root.transform); if (site.Shards) site.Detail.Add(site.Shards.gameObject);
                IciclesWhole += site.Icicles.Count;
            }
            yield return null;
            // ---- an echo: what is said or rung in there comes back (the stock reverb zone; it touches only what is heard inside)
            if (place["reverb"] is JObject echo)
            {
                var zone = new GameObject("Place echo"); zone.transform.SetParent(site.Root.transform, false); zone.transform.localPosition = V(echo["at"]);
                site.Echo = zone.AddComponent<AudioReverbZone>(); site.Echo.minDistance = (float)echo["near"]; site.Echo.maxDistance = (float)echo["far"];
                site.Echo.reverbPreset = Enum.TryParse<AudioReverbPreset>((string)echo["preset"], out var preset) ? preset : AudioReverbPreset.Cave;
            }
            yield return null;
            // ---- generated models that stand in a place (the orangery's lemon tree in its tub)
            if (place["models"] is JArray standing) foreach (JObject m in standing)
                {
                    try
                    {
                        var model = Model((string)m["model"]); float k = (float)m["scale"];
                        var stood = new GameObject("Place " + (string)m["model"]); stood.transform.SetParent(site.Root.transform, false);
                        stood.transform.localRotation = Quaternion.Euler(0, (float)m["face"], 0); stood.transform.localScale = Vector3.one * k;
                        stood.transform.localPosition = V(m["at"]) + Vector3.up * (-model.mesh.bounds.min.y * k - .02f);
                        stood.AddComponent<MeshFilter>().sharedMesh = model.mesh; var sr = stood.AddComponent<MeshRenderer>(); sr.sharedMaterial = model.paint; sr.shadowCastingMode = ShadowCastingMode.On;
                        site.Detail.Add(stood);
                    }
                    catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Places: model " + (string)m["model"] + ": " + e.Message); }
                }
            yield return null;
            // ---- sounds: the wind in the boards, the fire on the floor; creaks are played as things move
            foreach (JObject s in place["sounds"])
            {
                if (!clips.TryGetValue((string)s["clip"], out var clip)) continue;
                var a = Emitter(site.Root.transform, V(s["at"]), (float)s["near"], (float)s["far"]); a.clip = clip; a.loop = true; a.volume = (float)s["level"]; a.time = UnityEngine.Random.value * clip.length; a.Play();
            }
            if (place["fire"] is JArray && clips.TryGetValue("fire", out var crackle))
            {
                var a = Emitter(site.Root.transform, V(place["fire"]) + Vector3.up * .4f, 1.5f, 13); a.clip = crackle; a.loop = true; a.volume = .46f; a.time = crackle.length * .71f; a.Play();
            }
            yield return null;
            if (place["owl"] is JObject owl) site.Post = BuildOwlPost(site, owl);
            else if (place["route"] is JObject route) site.Route = BuildRoute(site, route);
            else site.Voice = Emitter(site.Root.transform, site.DoorAt, 1.5f, 16);
            made(site);
        }

        AudioSource Emitter(Transform parent, Vector3 at, float near, float far)
        {
            var go = new GameObject("Place sound"); go.transform.SetParent(parent, false); go.transform.localPosition = at;
            var a = go.AddMapSound(); a.playOnAwake = false; a.spatialBlend = 1; a.minDistance = near; a.maxDistance = far; a.rolloffMode = AudioRolloffMode.Linear; a.dopplerLevel = 0;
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
        // The shared fire look (FireFx Hearth), adopted by FireWorld so the world's heat for it (cabaret.json fire_sources
        // "hearth" at the lodge, 2.25 int: roasting, sparklers, damped by snow) drives it.
        System.Collections.IEnumerator BindFire(Site site, Vector3 local)
        {
            var foot = site.Root.transform.TransformPoint(local + Vector3.up * .12f);
            for (float until = Time.time + 15; Time.time < until; )
            {
                var light = FindObjectsOfType<Light>().FirstOrDefault(l => (l.name == "Grounds firelight" || l.name == "Places firelight") && (l.transform.position - foot).sqrMagnitude < 2.5f);
                if (light) { light.name = "Places firelight"; Debug.Log("[Starlight Cabaret] Places: the " + site.Id + " fire's light is its own"); break; }
                yield return null;
            }
            Shared(site, foot);
        }
        // (2.25 int: both branches merged — the shared fire look called directly, no reflection.)
        void Shared(Site site, Vector3 foot)
        {
            try
            {
                if (!FireFx.Supported) return;
                var made = FireFx.Create(site.Root.transform, foot, FireLook.Hearth, .3f, 225, false, null);
                if (made) { site.Detail.Add(made.gameObject); FireWorld.Adopt(made, foot); } // its heat: cabaret.json fire_sources "hearth"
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
            var wind = puffs.velocityOverLifetime; wind.enabled = true; wind.space = ParticleSystemSimulationSpace.World;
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
            // Lying flat, its top toward `along` turned a quarter: a quad faces -z, so it is laid face up. One nailed to a post
            // ("normal": the way it faces) stands upright, its top up.
            if (note["normal"] is JArray facing) { var nf = V(facing).normalized; sheet.transform.localPosition = at + nf * .004f; sheet.transform.localRotation = Quaternion.LookRotation(-nf, Vector3.up); }
            else sheet.transform.localRotation = Quaternion.LookRotation(Vector3.down, along);
            sheet.transform.localScale = new Vector3(w, h, 1);
            var r = sheet.GetComponent<MeshRenderer>(); r.sharedMaterial = photo ? PhotoPaint() : PaperPaint(); r.shadowCastingMode = ShadowCastingMode.Off;
            string text = L.T((string)note["text"]);
            if (!photo && !string.IsNullOrEmpty(text) && font)
            {
                var t = new GameObject("Writing").AddComponent<TMPro.TextMeshPro>(); t.transform.SetParent(sheet.transform, false); t.transform.localPosition = new Vector3(0, 0, -.002f);
                t.transform.localScale = new Vector3(1 / w, 1 / h, 1) * .01f;
                t.font = font; t.rectTransform.sizeDelta = new Vector2(w * 100 * .86f, h * 100 * .88f); t.enableAutoSizing = true; t.fontSizeMin = .5f; t.fontSizeMax = (site.Id == "owlpost" || site.Id == "boiler" || site.Id == "rooftops") ? 16f : 2.4f;
                t.alignment = TMPro.TextAlignmentOptions.TopLeft; t.color = new Color(.16f, .12f, .1f, .92f); t.text = text; t.enableWordWrapping = true;
            }
            site.Notes.Add(new Note { At = at, Along = along, Text = photo ? L.T("Фотография: обходчик у сторожки, рядом — девочка с фонарём. На обороте: «Ёлка, 19.. Кузьма и Варя».") : text, Shown = sheet.transform });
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
            // (Looked for twice a second, not every frame: five places, a hundred props.)
            if (Time.time - site.LookedFor < .5f) return; site.LookedFor = Time.time;
            site.Pots.RemoveAll(p => !p);
            bool wantsBell = site.BellAt != Vector3.zero && !site.Bell, wantsPots = site.Id == "greenhouse" && site.Pots.Count < 3;
            bool wantsDoor = site.DoorAnchor.HasValue && !site.Door;
            bool wantsLantern = site.LanternAnchor.HasValue && !site.Lantern;
            if (!wantsDoor && !wantsLantern && !wantsBell && !wantsPots) return;
            var props = GetComponent<NativeProps>(); if (!props) return;
            // A missing mount used to be the zero vector. During a join that
            // matched every unplaced lamp, leaving a wire to the map centre.
            if (wantsDoor && props.MountedAt("lodge_door", transform.TransformPoint(site.DoorAnchor.Value)) is Transform door)
                DressDoor(site, door);
            if (wantsLantern && props.MountedAt("lantern", transform.TransformPoint(site.LanternAnchor.Value)) is Transform lantern)
                HangLantern(site, lantern);
            if (wantsBell && props.MountedAt("bell", transform.TransformPoint(site.BellAnchor)) is Transform bell)
                DressBell(site, bell);
            if (!wantsPots) return;
            foreach (Transform child in props.transform)
            {
                if (!child.gameObject.activeInHierarchy || !child.name.StartsWith("Native prop ", StringComparison.Ordinal)) continue;
                if ((child.name.EndsWith("• pot_plant", StringComparison.Ordinal) || child.name.EndsWith("• flower_pot", StringComparison.Ordinal)) && !site.Pots.Contains(child) && DressPot(child))
                    site.Pots.Add(child);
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
            site.Lantern = lantern;
            site.LanternSpin = site.LanternAngle = 0;
            // Retire the line with the prop on a room change or reconnect.
            var wire = new GameObject("Lantern wire").AddComponent<LineRenderer>();
            wire.enabled = false;
            wire.transform.SetParent(lantern, false);
            wire.useWorldSpace = true; wire.positionCount = 2; wire.startWidth = wire.endWidth = .012f; wire.numCapVertices = 0; wire.shadowCastingMode = ShadowCastingMode.Off;
            if (!wirePaint) { wirePaint = new Material(Shader.Find("Sprites/Default")) { name = "Lantern wire", color = new Color(.08f, .08f, .09f) }; owned.Add(wirePaint); }
            wire.sharedMaterial = wirePaint; site.Wire = wire;
            site.Lamp = lantern.GetComponentInChildren<Light>();
            // In the lodge the fire already lights the room: the lantern is a warm point in it, not a second fire. By the wagon it
            // is the only light there is: it lights the buffer stop, the parcels and the wagon's broken door.
            if (site.Lamp) { site.Lamp.intensity = site.LampIntensity > 0 ? site.LampIntensity : site.Fire ? 1.1f : 1.9f; site.Lamp.range = site.LampRange > 0 ? site.LampRange : site.Fire ? 4.5f : 7.5f; }
        }

        bool LanternWire(Site site, out Vector3 top, out float angle)
        {
            top = default; angle = 0;
            if (!site.Wire) return false;
            if (site.Lantern && site.Lantern.gameObject.activeInHierarchy && site.LanternAnchor is Vector3 hook)
            {
                var anchor = transform.TransformPoint(hook);
                top = site.Lantern.TransformPoint(Vector3.up * .18f);
                // A pendulum rotates about its hook. Never bridge a stale pose
                // back to the house during a correction or room reset.
                float reach = Vector3.Distance(hook, site.LanternAt);
                if ((top - anchor).sqrMagnitude <= reach * reach)
                {
                    site.Wire.SetPosition(0, anchor);
                    site.Wire.SetPosition(1, top);
                    site.Wire.enabled = true;
                    angle = Vector3.SignedAngle(Vector3.down, top - anchor, site.Lantern.right);
                    return true;
                }
            }
            site.Wire.enabled = false;
            return false;
        }

        // ---- 2.25 pass 2: the paints the estate has none of (ice that holds light, glass, leaves, pots), generated models
        void MakePaints()
        {
            var lit = WardrobeModels.LitShader();
            Material Make(string name, Color colour, float smooth, Color glow, float alpha = 1)
            {
                if (palette.TryGetValue(name, out var had)) return had;
                var m = new Material(lit) { name = "Places " + name }; owned.Add(m); palette[name] = m;
                colour.a = alpha; m.color = colour; if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", colour);
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth); if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth); if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0);
                if (glow.maxColorComponent > 0 && m.HasProperty("_EmissionColor")) { m.SetColor("_EmissionColor", glow); m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
                if (alpha < 1) Clear(m);
                return m;
            }
            // Ice that seems lit from within: blue, glossy, glowing a little of itself (no light of its own: emission only).
            Make("Grotto ice", new Color(.30f, .55f, .82f), .82f, new Color(.035f, .12f, .30f));
            Make("Grotto ice deep", new Color(.36f, .66f, .92f), .86f, new Color(.06f, .22f, .52f));
            Make("Grotto floor", new Color(.50f, .70f, .86f), .92f, new Color(.02f, .07f, .16f));
            Make("Grotto clear ice", new Color(.70f, .88f, 1f), .95f, new Color(.05f, .16f, .32f), .55f);
            Make("Icicle", new Color(.85f, .94f, 1f), .95f, new Color(.30f, .52f, .80f), .85f);
            // Glass: clear panes catch the lamp and the moon on their gloss; the lower ones are frosted over.
            Make("Places glass", new Color(.55f, .66f, .70f), .96f, new Color(.03f, .024f, .016f), .22f);
            Make("Places frost", new Color(.80f, .86f, .90f), .45f, new Color(.035f, .04f, .05f), .62f);
            Make("Leaf", new Color(.10f, .26f, .09f), .38f, new Color(.004f, .012f, .004f));
            Make("Pot", new Color(.52f, .25f, .13f), .16f, Color.clear);
            Make("Post blue", new Color(.057f,.27f,.50f), .4f, new Color(.021f,.08f,.171f));
            Make("Post green", new Color(.062f,.24f,.208f), .21f, new Color(.005f,.028f,.026f));
            Make("Spruce shadow", new Color(.033f,.128f,.128f), .14f, new Color(.003f,.008f,.008f));
            Make("Bark", new Color(.33f,.184f,.108f), .19f, new Color(.014f,.008f,.004f));
            Make("Tunnel slate", new Color(.187f,.231f,.311f), .22f, new Color(.011f,.016f,.028f));
            Make("Slate tile", new Color(.331f,.369f,.403f), .39f, new Color(.026f,.031f,.044f));
            Make("Stove brick", new Color(.47f,.198f,.142f), .12f, new Color(.033f,.013f,.011f));
            Make("Warm copper", new Color(.724f,.31f,.155f), .56f, new Color(.064f,.025f,.009f));
            Make("Post brass", new Color(.89f,.55f,.144f), .61f, new Color(.146f,.061f,.009f));
            Make("Post iron", new Color(.113f,.16f,.18f), .41f, new Color(.012f,.016f,.017f));
            Make("Sealing wax", new Color(.64f,.057f,.07f), .33f, new Color(.071f,.004f,.007f));
            Make("Post lamp", new Color(1,.77f,.33f), .31f, new Color(2.4f,1.12f,.26f));
            Make("Coals", new Color(1,.33f,.038f), .32f, new Color(2.2f,.41f,.048f));
            Make("Hemp", new Color(.69f,.49f,.285f), .16f, new Color(.046f,.029f,.014f));
            Make("Vellum", new Color(.994f,.848f,.606f), .17f, new Color(.129f,.088f,.041f));
            Make("Down", new Color(.76f,.81f,.884f), .14f, new Color(.117f,.143f,.174f));
            Make("Snow face", new Color(1,.973f,.874f), .18f, new Color(.25f,.204f,.18f));
            Make("Quill", new Color(.284f,.322f,.371f), .19f, new Color(.022f,.024f,.035f));
            Make("Owl pupil", new Color(.021f,.014f,.012f), .64f, Color.clear);
            Make("Village snow", new Color(.61f,.76f,.96f), .12f, new Color(.32f,.469f,.711f));
            Make("Frost flagstone", new Color(.353f,.53f,.74f), .35f, new Color(.167f,.291f,.452f));
            Make("Spring enamel", new Color(.101f,.72f,.43f), .6f, new Color(.020f,.42f,.191f));
            Make("Porcelain cream", new Color(.96f,.827f,.69f), .26f, new Color(.65f,.52f,.424f));
            Make("Fox fur", new Color(.979f,.374f,.132f), .25f, new Color(.733f,.154f,.034f));
            Make("Moon snow", new Color(.75f,.86f,1f), .24f, new Color(.478f,.645f,.92f));
            Make("Moonlit ice", new Color(.33f,.55f,.85f), .69f, new Color(.171f,.389f,.84f));
            Make("Crystal glass", new Color(.26f,.75f,.94f), .73f, new Color(.203f,.689f,1.1f));
            Make("Wine velvet", new Color(.86f,.138f,.25f), .11f, new Color(.357f,.023f,.066f));
            Make("Star glass", new Color(1f,.8f,.52f), .45f, new Color(1.8f,.766f,.239f));
            Make("Night lake",new Color(.08f,.26f,.44f),.85f,new Color(.025f,.143f,.249f));
            Make("Cave sky",new Color(.019f,.033f,.088f),.21f,new Color(.006f,.015f,.057f));
            Make("Aurora blue",new Color(.08f,.68f,.847f),.45f,new Color(.039f,.32f,.62f));
            Make("Aurora violet",new Color(.387f,.18f,.7f),.44f,new Color(.18f,.046f,.39f));
            Make("Signal green", new Color(.09f,.85f,.42f), .47f, new Color(.04f,1.54f,.47f));
            Make("Polar blue", new Color(.06f,.641f,.97f), .63f, new Color(.012f,.52f,1.18f));
            Make("Planet vermilion", new Color(.91f,.19f,.081f), .36f, new Color(.98f,.077f,.014f));
            Make("Moon enamel", new Color(.95f,.94f,1), .61f, new Color(.74f,.814f,.991f));
            Make("Moon shadow", new Color(.32f,.238f,.48f), .33f, new Color(.126f,.148f,.34f));
            Make("Night enamel", new Color(.037f,.112f,.237f), .46f, new Color(.006f,.027f,.074f));
            Make("Orbit brass", new Color(.794f,.59f,.201f), .61f, new Color(.43f,.224f,.078f));
            Make("Soil", new Color(.10f, .07f, .05f), .05f, Color.clear);
        }
        static void Clear(Material m)
        {
            // The lit shader's own transparent mode (Standard: "Transparent"; URP Lit: surface 1), premultiplied so gloss stays.
            if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 3); if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1);
            m.SetOverrideTag("RenderType", "Transparent");
            if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)BlendMode.One); if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON"); m.DisableKeyword("_ALPHABLEND_ON"); m.EnableKeyword("_ALPHAPREMULTIPLY_ON"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
        }
        readonly Dictionary<string, (Mesh mesh, Material paint)> models = new Dictionary<string, (Mesh, Material)>();
        (Mesh mesh, Material paint) Model(string file)
        {
            if (models.TryGetValue(file, out var had)) return had;
            var source = new StaticGltf("Grounds." + file + ".glb"); var doc = source.Document;
            var mesh = new Mesh { name = "Places " + file }; owned.Add(mesh); source.FillMesh(mesh, 0, false); mesh.RecalculateBounds();
            var primitive = doc["meshes"][0]["primitives"][0]; var pbr = doc["materials"][(int)primitive["material"]]["pbrMetallicRoughness"];
            var image = doc["images"][(int)doc["textures"][(int)pbr["baseColorTexture"]["index"]]["source"]];
            var map = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "Places " + file, filterMode = FilterMode.Trilinear, anisoLevel = 2, wrapMode = TextureWrapMode.Clamp }; owned.Add(map);
            if (!WorkerTexture.Load(map, source, image, "places", true))
            {
                if (!HallPictures.Load(map, source.ImageBytes(image), false)) throw new InvalidDataException("Invalid colour map in " + file);
                map.Compress(true); map.Apply(false, true);
            }
            var paint = new Material(WardrobeModels.LitShader()) { name = "Places " + file }; owned.Add(paint);
            if (paint.HasProperty("_MainTex")) paint.SetTexture("_MainTex", map); if (paint.HasProperty("_BaseMap")) paint.SetTexture("_BaseMap", map);
            if (paint.HasProperty("_Glossiness")) paint.SetFloat("_Glossiness", file == "Bell" ? .55f : .2f); if (paint.HasProperty("_Smoothness")) paint.SetFloat("_Smoothness", file == "Bell" ? .55f : .2f);
            if (paint.HasProperty("_Metallic")) paint.SetFloat("_Metallic", file == "Bell" ? .6f : 0);
            if (paint.HasProperty("_EmissionColor")) { if (paint.HasProperty("_EmissionMap")) paint.SetTexture("_EmissionMap", map); paint.SetColor("_EmissionColor", new Color(.035f, .04f, .055f) * NightLevels.Glow); paint.EnableKeyword("_EMISSION"); paint.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            return models[file] = (mesh, paint);
        }
        GameObject Fit(string file, Transform parent, Vector3 box, string name)
        {
            var model = Model(file); var b = model.mesh.bounds;
            float k = Mathf.Min(box.x / Mathf.Max(b.size.x, .01f), box.y / Mathf.Max(b.size.y, .01f), box.z / Mathf.Max(b.size.z, .01f));
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localScale = Vector3.one * k;
            go.transform.localPosition = -new Vector3(b.center.x, b.center.y, b.center.z) * k;
            go.AddComponent<MeshFilter>().sharedMesh = model.mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = model.paint; r.shadowCastingMode = ShadowCastingMode.On;
            return go;
        }
        // ---- the bell: the generated bronze bell on the server's prop; a clapper inside that the client swings, and the strike
        void DressBell(Site site, Transform bell)
        {
            var body = bell.Find("Body"); if (!body) return;
            try { Fit("Bell", bell, body.localScale, "Bell casting"); var plain = body.GetComponent<Renderer>(); if (plain) plain.enabled = false; }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Places: bell model: " + e.Message); }
            site.Bell = bell;
            // The bell is heard over the whole estate, fainter with distance (the stock 3D falloff, 4 m to 140 m).
            site.BellVoice = bell.gameObject.AddMapSound(); site.BellVoice.playOnAwake = false; site.BellVoice.spatialBlend = 1; site.BellVoice.dopplerLevel = 0;
            site.BellVoice.rolloffMode = AudioRolloffMode.Logarithmic; site.BellVoice.minDistance = 4; site.BellVoice.maxDistance = 140; site.BellVoice.priority = 40;
            Debug.Log("[Starlight Cabaret] Places: the bell hangs on its pin");
        }
        void Ring(Site site, float strength, Vector3 at)
        {
            if (!site.BellVoice || !clips.TryGetValue("places-bell", out var clip) || Time.time - site.RungAt < .18f) return;
            site.RungAt = Time.time; Rings++;
            site.BellVoice.pitch = 1 + UnityEngine.Random.Range(-.012f, .012f);
            site.BellVoice.PlayOneShot(clip, Mathf.Clamp(strength, .12f, 1f));
        }
        void SwingBell(Site site, float dt)
        {
            // The bell's turn about its pin, from the server's prop as drawn.
            var pin = transform.TransformPoint(site.BellAnchor); var axis = transform.TransformDirection(site.BellAxis);
            var hang = (site.Bell.position - pin).normalized; float angle = Vector3.SignedAngle(Vector3.down, Vector3.ProjectOnPlane(hang, axis), axis);
            float spin = (angle - site.BellAngle) / Mathf.Max(dt, .001f); site.BellAngle = angle; site.BellSpin = Mathf.Lerp(site.BellSpin, spin, .5f);
            // The clapper: its own short pendulum inside, carried by the bell; where it meets the lip (9 degrees off the bell's
            // own line) the bell is struck, as hard as they met.
            const float Reach = 9f;
            site.ClapperSpin += (-Mathf.Sin(site.Clapper * Mathf.Deg2Rad) * 9.81f / .42f * Mathf.Rad2Deg - site.ClapperSpin * .6f) * dt;
            site.Clapper += site.ClapperSpin * dt;
            float off = site.Clapper - site.BellAngle;
            if (Mathf.Abs(off) > Reach)
            {
                float meet = site.ClapperSpin - site.BellSpin;
                if (Mathf.Sign(meet) == Mathf.Sign(off) && Mathf.Abs(meet) > 25) Ring(site, Mathf.Abs(meet) / 260f, site.Bell.position);
                site.Clapper = site.BellAngle + Mathf.Sign(off) * Reach; if (Mathf.Sign(meet) == Mathf.Sign(off)) site.ClapperSpin = site.BellSpin - meet * .35f;
            }
        }
        // ---- pots: the potted lemon (the generated model) and plain clay pots with earth in them
        bool DressPot(Transform pot)
        {
            var body = pot.Find("Body"); if (!body) return false;
            try
            {
                if (pot.name.EndsWith("pot_plant", StringComparison.Ordinal)) Fit("LemonTree", pot, body.localScale * 1.05f, "Potted lemon");
                else
                {
                    var s = body.localScale; var shape = new ClockTower.Shape(); int n = 10;
                    for (int i = 0; i < n; i++)
                    {
                        float a = i * Mathf.PI * 2 / n, b = (i + 1) * Mathf.PI * 2 / n; float r0 = s.x * .38f, r1 = s.x * .5f, h = s.y / 2;
                        Vector3 P(float t, float r, float y) => new Vector3(Mathf.Cos(t) * r, y, Mathf.Sin(t) * r);
                        shape.Quad("Pot", P(a, r0, -h), P(a, r1, h), P(b, r1, h), P(b, r0, -h));
                        shape.Tri("Soil", new Vector3(0, h * .8f, 0), P(b, r1 * .93f, h * .8f), P(a, r1 * .93f, h * .8f));
                        shape.Tri("Pot", new Vector3(0, -h, 0), P(a, r0, -h), P(b, r0, -h));
                    }
                    var order = shape.T.Keys.ToList(); var mesh = shape.Bake("Clay pot", order); owned.Add(mesh);
                    var go = new GameObject("Clay pot"); go.transform.SetParent(pot, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = order.Select(Paint).ToArray();
                }
                var plain = body.GetComponent<Renderer>(); if (plain) plain.enabled = false; PotsDressed++;
                return true;
            }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Places: pot: " + e.Message); return false; }
        }
        // ---- icicles: break when a snowball bursts on them or a thrown thing goes through; grow back over a minute
        ParticleSystem Shards(Transform parent)
        {
            var shader = new[] { "Legacy Shaders/Particles/Additive", "Particles/Additive", "Sprites/Default" }.Select(Shader.Find).FirstOrDefault(s => s && s.isSupported); if (!shader) return null;
            var go = new GameObject("Place ice shards"); go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 60; main.loop = false; main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.6f, 1.1f); main.startSpeed = new ParticleSystem.MinMaxCurve(.4f, 1.8f); main.startSize = new ParticleSystem.MinMaxCurve(.025f, .07f);
            main.startColor = new Color(.7f, .9f, 1f, .9f); main.gravityModifier = 1f;
            var emission = ps.emission; emission.enabled = false; var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = .05f;
            var collision = ps.collision; collision.enabled = true; collision.type = ParticleSystemCollisionType.Planes; collision.dampen = .6f; collision.bounce = .25f;
            var floor = new GameObject("Shard floor"); floor.transform.SetParent(parent, false); floor.transform.localPosition = new Vector3(0, -.29f, 0); collision.SetPlane(0, floor.transform);
            var paint = new Material(shader) { name = "Place ice shards", mainTexture = Soft() }; owned.Add(paint);
            if (paint.HasProperty("_TintColor")) paint.SetColor("_TintColor", new Color(.35f, .45f, .5f, .5f));
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = paint; r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .05f; r.lengthScale = 2.5f; r.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }
        void Struck(Vector3 at, float size, Vector3 velocity)
        {
            var local = transform.InverseTransformPoint(at);
            foreach (var site in sites)
            {
                if ((local - site.Centre).sqrMagnitude > (site.Radius + 2) * (site.Radius + 2)) continue;
                foreach (var i in site.Icicles) if (Meets(i, local, size + .12f)) Break(site, i, velocity);
                // A snowball on the bell: a knock that rings it, however little it swings.
                if (site.Bell && (at - site.Bell.position).sqrMagnitude < .6f * .6f) Ring(site, .2f + Mathf.Clamp01(velocity.magnitude / 18f) * .6f, at);
            }
        }
        static bool Meets(Icicle i, Vector3 p, float reach)
        {
            float length = i.Length * i.Grow; if (length < .05f) return false;
            if (p.y > i.Top.y + reach || p.y < i.Top.y - length - reach) return false;
            float r = i.Radius * Mathf.Clamp01((p.y - (i.Top.y - length)) / length);
            return new Vector2(p.x - i.Top.x, p.z - i.Top.z).magnitude < r + reach;
        }
        void Break(Site site, Icicle i, Vector3 velocity)
        {
            if (i.Grow < .2f) return;
            float length = i.Length * i.Grow; i.Grow = 0; i.BrokenAt = Time.time; site.IciclesDirty = true; IciclesBroken++;
            var mid = transform.TransformPoint(i.Top + Vector3.down * length * .6f);
            if (site.Shards) { var e = new ParticleSystem.EmitParams { position = mid, applyShapeToPosition = true }; for (int k = 0; k < 10; k++) { e.velocity = velocity * .12f + UnityEngine.Random.insideUnitSphere * 1.4f; site.Shards.Emit(e, 1); } }
            var name = "ice-0" + UnityEngine.Random.Range(1, 7); if (clips.TryGetValue(name, out var clip)) MapAudio.PlayAt(clip, mid, .55f + length * .5f);
        }
        void Icicles(Site site, float t)
        {
            // Thrown things going through them: any prop near the place that moves fast where an icicle hangs.
            var props = GetComponent<NativeProps>();
            if (props) foreach (Transform child in props.transform)
                {
                    if (!child.gameObject.activeInHierarchy) continue;
                    var p = transform.InverseTransformPoint(child.position);
                    if ((p - site.Centre).sqrMagnitude > site.Radius * site.Radius) { site.PropWas.Remove(child); continue; }
                    bool had = site.PropWas.TryGetValue(child, out var was); site.PropWas[child] = p;
                    if (!had || (p - was).magnitude / Mathf.Max(Time.deltaTime, .001f) < 1.2f) continue;
                    foreach (var i in site.Icicles) if (Meets(i, p, .16f)) Break(site, i, (p - was) / Mathf.Max(Time.deltaTime, .001f));
                }
            // Growing back: after half a minute, to full length over a minute.
            foreach (var i in site.Icicles) if (i.Grow < 1 && t - i.BrokenAt > 30) { float g = Mathf.Clamp01((t - i.BrokenAt - 30) / 60f); if (g - i.Grow > .02f || g >= 1) { i.Grow = g; site.IciclesDirty = true; } }
            if (!site.IciclesDirty) return; site.IciclesDirty = false;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var tris = new List<int>(); const int sides = 6;
            foreach (var i in site.Icicles)
            {
                float length = i.Length * i.Grow; if (length < .03f) continue;
                var tip = i.Top + Vector3.down * length;
                for (int k = 0; k < sides; k++)
                {
                    float a = k * Mathf.PI * 2 / sides, b = (k + 1) * Mathf.PI * 2 / sides;
                    var pa = i.Top + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * i.Radius; var pb = i.Top + new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b)) * i.Radius;
                    var face = Vector3.Cross(pb - pa, tip - pa).normalized; if (Vector3.Dot(face, (pa + pb) * .5f - i.Top) < 0) { var s = pa; pa = pb; pb = s; face = -face; }
                    int at = v.Count; v.Add(pa); v.Add(pb); v.Add(tip); n.Add(face); n.Add(face); n.Add((face + Vector3.down * .4f).normalized);
                    tris.Add(at); tris.Add(at + 1); tris.Add(at + 2);
                }
            }
            site.IcicleMesh.Clear(); site.IcicleMesh.SetVertices(v); site.IcicleMesh.SetNormals(n); site.IcicleMesh.SetTriangles(tris, 0); site.IcicleMesh.RecalculateBounds();
            IciclesWhole = sites.Sum(s => s.Icicles.Count(q => q.Grow >= 1));
        }

        void Update()
        {
            var eye = Camera.main ? Camera.main.transform : null; float t = Time.time;
            libraryAcoustics?.Tick(inLibrary, StagePA.Ears());
            if (workshop != null) { if (inLibrary) { workshop.Tick(); hourAwake = true; } else if (hourAwake) { workshop.Leave(); hourAwake = false; } }
            UpdateClockwork();
            if (town == null && transform) town = new Town(this);
            town.Tick();
            if (water == null && transform) water = new Water(this);
            water.Tick();
            if (road == null && transform) road = new Road(this);
            road.Tick();
            (film ??= new Film(this)).Tick();
            (kin ??= new KinStand(this)).Tick();
            if (estate != null && estate.Visible) gladeOwl?.Fly(WinterNight.Clock, eye);
            Note looked = null;
            foreach (var site in sites)
            {
                if (site.Route != null) VisitRoute(site.Route, eye, t);
                else if (site.Post == null) Dress(site);
                else VisitPost(site.Post, eye, t);
                float far = eye ? Vector3.Distance(eye.position, transform.TransformPoint(site.Centre)) : 0;
                bool near = far < 45; if (near != site.Near) { site.Near = near; foreach (var d in site.Detail) if (d) d.SetActive(near); }
                if (near && site.IcicleMesh) Icicles(site, t);
                if (site.Smoke)
                {
                    var breeze = Snowfall.WindAt(site.Smoke.transform.position) * .75f;
                    var drift = site.Smoke.velocityOverLifetime;
                    drift.x = breeze.x; drift.y = 0; drift.z = breeze.z;
                }
                // The bell rings for everybody on the estate, near or far.
                if (site.Bell) SwingBell(site, Mathf.Max(Time.deltaTime, .001f));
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
                if (LanternWire(site, out var top, out var swing))
                {
                    float spin = (swing - site.LanternAngle) / Mathf.Max(Time.deltaTime, .001f);
                    // At the end of a swing (the turn reverses) with some swing to it: the hook squeaks.
                    if (Mathf.Sign(spin) != Mathf.Sign(site.LanternSpin) && Mathf.Abs(swing) > 9 && t - site.SqueakAt > .5f && near && clips.TryGetValue("places-lantern-squeak", out var squeak))
                    { MapAudio.PlayAt(squeak, top, Mathf.Clamp01(Mathf.Abs(swing) / 50f) * .6f); site.SqueakAt = t; Squeaks++; }
                    if (Mathf.Abs(spin) > .5f) site.LanternSpin = spin; site.LanternAngle = swing;
                }
                // A letter looked at up close is read.
                if (eye && near) foreach (var note in site.Notes)
                    {
                        if (string.IsNullOrEmpty(note.Text) || !note.Shown) continue;
                        var to = note.Shown.position - eye.position; if (to.sqrMagnitude > 2.2f * 2.2f) continue;
                        if (Vector3.Angle(eye.forward, to) < 11) { looked = note; break; }
                    }
            }
            Read(mail!=null && mail.Reading ? mail.Reply : looked ?? (inLibrary ? workshop?.Looked(eye) : kin?.Looked(eye)));
        }

        bool hourAwake;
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
