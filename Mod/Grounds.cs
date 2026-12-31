using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The grounds round the buildings. The estate model fenced the plain with thirty-eight eight-sided cones
    // and left the fields between the houses and the railway as bare flat snow. This takes the cones out of the
    // horizon mesh and raises one unbroken range in their place, and furnishes the fields: a frozen pond with a
    // snow bank and a string of lamps south of the station, a fire with log seats in the north glade, a market
    // stall and freight by the platform, a sleigh, benches, snowmen, lamp posts like the courtyard's own, and
    // thirty more spruces in the corners. Where everything stands is Grounds/layout.json; the server's map takes
    // its colliders from the same file (Server/export_map.py), so nobody walks through a snowman.
    //
    // Built in Awake, like everything on the venue root that has to be hidden and shown with it.
    [DefaultExecutionOrder(15595)]
    internal sealed class Grounds : MonoBehaviour
    {
        const string Horizon = "19 | Winter horizon";
        // The middle of the plain (venue-local x, z); the range stands round it.
        static readonly Vector2 Middle = new Vector2(0, -9);
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        readonly Dictionary<string, Material> palette = new Dictionary<string, Material>();
        readonly Dictionary<string, (Mesh mesh, Material paint)> models = new Dictionary<string, (Mesh, Material)>();
        readonly List<(Light light, float level, float seed, Renderer fuel)> fires = new List<(Light, float, float, Renderer)>();
        readonly MaterialPropertyBlock fireTint = new MaterialPropertyBlock();
        MeshRenderer like; MaterialPropertyBlock bounce; float ground; VenueModel estate;
        internal static MaterialPropertyBlock SnowLighting => Instance ? Instance.bounce : null;
        static EstateWind wind;
        static int windFrame = -1;
        internal static EstateWind Wind
        {
            get
            {
                if (windFrame != Time.frameCount)
                {
                    windFrame = Time.frameCount;
                    int clock = CabaretNetwork.Online ? EstateCue.Clock : unchecked((int)(long)(Time.timeAsDouble * 1000));
                    wind = new EstateWind(clock, Instance ? Instance.transform.rotation : Quaternion.identity, Spindrift.Gust);
                }
                return wind;
            }
        }

        // A local visit has a visible venue too. Quest bounds from the server
        // already include the map origin and must be tested against a world point.
        internal static bool HasSky(Camera cam)
        {
            if (!cam || !Instance || Instance.estate?.Visible != true) return false;
            if (!(NativeCabaretClient.QuestDefs?["bounds"] is JArray b) || b.Count != 4) return true;
            var p = cam.transform.position;
            return p.x <= (float)b[0] - 20 || p.x >= (float)b[2] + 20 ||
                   p.z <= (float)b[1] - 20 || p.z >= (float)b[3] + 20;
        }
        // The estate's own paints, for those no part of the model wears (Awake comes later: the venue is built switched off).
        internal void Bind(VenueModel venue) { estate = venue; }
        // Ground the estate model lays higher than the plain (the station's stone apron): what stands there stands on it,
        // not 0.31 m down in it. Server/export_map.py reads the same list for the server's boxes and the stall's counter.
        readonly List<(Vector2 min, Vector2 max, float top)> raised = new List<(Vector2, Vector2, float)>();
        float GroundAt(float x, float z) { foreach (var r in raised) if (x >= r.min.x && x <= r.max.x && z >= r.min.y && z <= r.max.y) return r.top; return ground; }
        internal static int Props { get; private set; }
        internal static int Trees { get; private set; }
        internal static int MovedTrees { get; private set; }
        internal static int Lamps { get; private set; }
        // The lanterns along the express's line, for whoever makes them answer the train (TrainRoute).
        internal static readonly List<(Light light, Vector3 at, float level)> LineLights = new List<(Light, Vector3, float)>();
        internal static int RangeTriangles { get; private set; }
        internal static int TerrainTriangles { get; private set; }
        // Snow meshes registered by the grounds and the landmarks.
        static readonly List<Collider> snowSurfaces = new List<Collider>();

        void Awake()
        {
            Props = Trees = MovedTrees = Lamps = RangeTriangles = TerrainTriangles = 0; LineLights.Clear(); snowSurfaces.Clear(); Instance = this;
            // (2.34.19) Behind the loading screen the grounds are built in steps (HallStaging), right after this Awake.
            HallStaging.Run(Build(), "grounds", e => Debug.LogWarning("[Starlight Cabaret] Grounds unavailable: " + e.GetType().Name + " " + e.Message));
        }
        void OnDestroy() { foreach (var o in owned) if (o) Destroy(o); owned.Clear(); if (Instance == this) Instance = null; }

        System.Collections.IEnumerator Build()
        {
            var part = transform.Find(Horizon); like = part ? part.GetComponent<MeshRenderer>() : null; var filter = part ? part.GetComponent<MeshFilter>() : null;
            if (!like || !filter || !filter.sharedMesh) throw new InvalidOperationException("horizon part not found");
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>(true)) foreach (var m in renderer.sharedMaterials) if (m && !palette.ContainsKey(m.name)) palette[m.name] = m;
            if (estate != null) foreach (var m in estate.Paints) if (m && !palette.ContainsKey(m.name)) palette[m.name] = m;
            bounce = new MaterialPropertyBlock(); like.GetPropertyBlock(bounce);
            JObject layout;
            using (var stream = typeof(Grounds).Assembly.GetManifestResourceStream("GroundsLayout.json")) using (var reader = new StreamReader(stream ?? throw new InvalidDataException("no layout"))) layout = JObject.Parse(reader.ReadToEnd());
            ground = (float)layout["ground"];
            if (layout["raised"] is JArray raisedAreas) foreach (var r in raisedAreas) raised.Add((new Vector2((float)r["min"][0], (float)r["min"][1]), new Vector2((float)r["max"][0], (float)r["max"][1]), (float)r["top"]));
            using (LoadTrace.Mark("grounds range")) Range(filter.sharedMesh);
            yield return null;
            using (LoadTrace.Mark("grounds trestle")) Trestle(estate.ExpressPath);
            yield return null;
            var lamps = layout["lamps"].Select(l => new Vector2((float)l[0], (float)l[1])).ToList();
            Vector2 pond = new Vector2((float)layout["pond"]["at"][0], (float)layout["pond"]["at"][1]); float rx = (float)layout["pond"]["rx"], rz = (float)layout["pond"]["rz"];
            using (LoadTrace.Mark("grounds pond")) Pond(pond, rx, rz, layout["pond"]["shore"].Select(f => (float)f).ToArray(), lamps.Where(l => Mathf.Pow((l.x - pond.x) / (rx + 2.2f), 2) + Mathf.Pow((l.y - pond.y) / (rz + 2.2f), 2) < 1).ToList());
            yield return null;
            using (LoadTrace.Mark("grounds lamp posts")) { var own = lamps.FindAll(l => GreatTree.OnSquare(l) || Bar.OnPlot(l)); LampPosts(lamps.FindAll(l => !GreatTree.OnSquare(l) && !Bar.OnPlot(l))); foreach (var l in own) LampPosts(new List<Vector2> { l }); } // (one that may have to make way for the great tree's square or for the bar is a piece of its own)
            yield return null;
            using (LoadTrace.Mark("grounds line lanterns")) if (layout["line_lamps"] is JArray line) LineLanterns(line);
            yield return null;
            var fronts = (JObject)layout["fronts"];
            foreach (var p in layout["props"])
            {
                try
                {
                    if ((string)p["model"] == "Signpost") { Props++; continue; }   // Signposts puts its own up
                    string file = (string)p["model"]; float scale = (float?)p["scale"] ?? 1;
                    using (LoadTrace.Mark("grounds " + file)) Place(file, new Vector3((float)p["at"][0], GroundAt((float)p["at"][0], (float)p["at"][1]), (float)p["at"][1]), (float)p["face"] + ((float?)fronts?[file] ?? 180), scale, (string)p["place"]); Props++;
                }
                catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Grounds: " + p["model"] + " unavailable: " + e.Message); }
                yield return null;
            }
            List<(float x, float z, (string place, float bearing)[] ways)> aimed = null;
            try { aimed = Signposts.Aim(transform, layout); }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Grounds: signposts not aimed: " + e.GetType().Name + " " + e.Message); }
            using (LoadTrace.Mark("grounds signposts"))
            {
                if (aimed != null) HallStaging.Run(Signposts.Letter(transform, aimed, GroundAt, like), "signposts",
                    e => Debug.LogWarning("[Starlight Cabaret] Grounds: signposts unlettered: " + e.GetType().Name + " " + e.Message));
            }
            yield return null;
            using (LoadTrace.Mark("grounds signpost snow"))
            {
                // One small mesh for all the posts, in the paint of the snow lying about them.
                try
                {
                    if (aimed != null)
                    {
                        var snow = Signposts.Snow(aimed, GroundAt); owned.Add(snow);
                        var go = new GameObject(snow.name); go.transform.SetParent(transform, false); go.AddComponent<MeshFilter>().sharedMesh = snow;
                        var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = new[] { Paint("Fresh snow"), Paint("Ice blue") }; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = true;
                        r.lightProbeUsage = like.lightProbeUsage; r.reflectionProbeUsage = like.reflectionProbeUsage; if (!bounce.isEmpty) r.SetPropertyBlock(bounce);
                    }
                }
                catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Grounds: signposts without snow: " + e.GetType().Name + " " + e.Message); }
            }
            yield return null;
            using (LoadTrace.Mark("grounds spruces")) Spruces((JArray)layout["trees"]);
            yield return null;
            using (LoadTrace.Mark("grounds off the bank")) if (layout["moved_trees"] is JArray moved) OffTheBank(moved);
            yield return null;
            var terrainSteps = Terrain(layout);
            while (true)
            {
                bool more;
                try { more = terrainSteps.MoveNext(); }
                catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Grounds: no drifts or embankment: " + e.GetType().Name + " " + e.Message); break; }
                if (!more) break;
                yield return terrainSteps.Current;
            }
            yield return null;
            using (LoadTrace.Mark("grounds seat trees")) SeatTrees();
            yield return null;
            // (2.25 drifts-b: the snow's own shader on the paints of the lying snow, and the map's snow mask under it)
            using (LoadTrace.Mark("grounds snow surface")) SnowSurface.Apply(transform, new[] { "Ice blue", "Fresh snow", "Snow", "Frost tips", "Frosted creek ice" }.Select(n => palette.TryGetValue(n, out var m) ? m : null).ToArray(), snowMask, ground, EstateWind.Prevailing, crests, owned);
            Debug.Log("[Starlight Cabaret] Grounds: a range of " + RangeTriangles + " triangles, " + Props + " props, " + Lamps + " lamp posts, " + Trees + " more spruces, " + MovedTrees + " trees of the estate off the bank, " + TerrainTriangles + " triangles of drifts, embankment and gallery");
        }

        Material Paint(string name) => palette.TryGetValue(name, out var m) ? m : palette.TryGetValue("Fresh snow", out m) ? m : like.sharedMaterial;
        MeshRenderer Show(string name, ClockTower.Shape shape, bool shadows)
        {
            var order = shape.T.Keys.ToList(); var mesh = shape.Bake(name, order); owned.Add(mesh); if (shape.V.Count > 65000) throw new InvalidDataException(name + " is too large");
            var go = new GameObject(name); go.transform.SetParent(transform, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>(); renderer.sharedMaterials = order.Select(Paint).ToArray();
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off; renderer.receiveShadows = true;
            renderer.lightProbeUsage = like.lightProbeUsage; renderer.reflectionProbeUsage = like.reflectionProbeUsage; if (!bounce.isEmpty) renderer.SetPropertyBlock(bounce);
            return renderer;
        }
        // A thin square bar from one point to another.
        static void Rod(ClockTower.Shape shape, string m, Vector3 a, Vector3 b, float half)
        {
            var along = (b - a).normalized; var u = Vector3.Cross(along, Mathf.Abs(along.y) > .9f ? Vector3.right : Vector3.up).normalized * half; var v = Vector3.Cross(along, u).normalized * half;
            var corner = new[] { u + v, u - v, -u - v, -u + v };
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = corner[i], q = corner[(i + 1) % 4], n = Vector3.Cross(b - a, q - p);
                if (Vector3.Dot(n, p + q) > 0) shape.Quad(m, a + p, b + p, b + q, a + q); else shape.Quad(m, a + q, b + q, b + p, a + p);
            }
        }
        // The same number for the same place, every time: 0..1.
        static float Hash(float a, float b) { float s = Mathf.Sin(a * 127.1f + b * 311.7f) * 43758.547f; return s - Mathf.Floor(s); }
        // Smooth noise round a circle (period one turn), `waves` bumps to the turn.
        static float Turned(float angle, int waves, float seed)
        {
            float u = Mathf.Repeat(angle / (Mathf.PI * 2), 1) * waves; int i = Mathf.FloorToInt(u); float f = u - i; f = f * f * (3 - 2 * f);
            return Mathf.Lerp(Hash(i % waves, seed), Hash((i + 1) % waves, seed), f);
        }

        // ---- snow lying about, the embankment, the gallery under the ice arcade
        // All of it from Authoring/snow_grounds.py, and the server collides with the very same triangles (export_map.py
        // copies them into its map), so that one walks, slides and throws on what one sees. The retaining walls the
        // estate model has under the line go (the embankment's slopes stand in their place); the model itself, whose
        // hash is the map's identity, is not touched.
        // Glasswater is one painted GLB node. Split its collision by material
        // just as export_map.py does, keeping the original render mesh intact.
        void Glasswater()
        {
            var part = transform.Find("Glasswater creek and moraine");
            var mesh = part.GetComponent<MeshFilter>().sharedMesh;
            var materials = part.GetComponent<MeshRenderer>().sharedMaterials;
            var vertices = mesh.vertices;
            var rock = new List<int>();
            var snow = new List<int>();
            for (int sub = 0; sub < mesh.subMeshCount; ++sub)
            {
                string paint = materials[sub].name;
                // The creek retains its thin packable frost and normal traction.
                bool soft = paint == "Fresh snow" || paint == "Frost tips"
                         || paint == "Frosted creek ice" || paint == "Vein of ice";
                (soft ? snow : rock).AddRange(mesh.GetTriangles(sub));
            }
            void Cook(string name, List<int> faces, bool soft)
            {
                var shape = new Mesh { name = name, indexFormat = mesh.indexFormat, vertices = vertices };
                owned.Add(shape);
                shape.SetTriangles(faces, 0);
                var solid = new GameObject(name) { layer = part.gameObject.layer };
                solid.transform.SetParent(part, false);
                var collider = solid.AddComponent<MeshCollider>();
                collider.sharedMesh = shape;
                if (soft) RegisterSnow(collider, transform);
            }
            Cook("Glasswater rock and fittings", rock, false);
            Cook("Glasswater snow", snow, true);
        }

        // (2.34.33) The terrain's two files parsed on a worker from the join's click, each part's arrays made there too;
        // the build then makes a part a step (its collider cooked on a worker meanwhile, Physics.BakeMesh).
        sealed class TerrainPart { internal Vector3[] V, N; internal int[] T; }
        static System.Threading.Tasks.Task<(JObject terrain, JObject crawlway, Dictionary<JToken, TerrainPart> parts)> terrainAhead;
        static JObject ReadJson(string name)
        {
            using var stream = typeof(Grounds).Assembly.GetManifestResourceStream(name);
            using var reader = new StreamReader(stream ?? throw new InvalidDataException("no " + name));
            return JObject.Parse(reader.ReadToEnd());
        }
        static TerrainPart Arrays(JToken part)
        {
            var p = new TerrainPart { V = ((JArray)part["vertices"]).Select(q => new Vector3((float)q[0], (float)q[1], (float)q[2])).ToArray() };
            var t = new List<int>(); foreach (var q in part["triangles"]) { t.Add((int)q[0]); t.Add((int)q[1]); t.Add((int)q[2]); }
            p.T = t.ToArray();
            if (part["normals"] is JArray normals && normals.Count == p.V.Length) p.N = normals.Select(q => new Vector3((float)q[0], (float)q[1], (float)q[2])).ToArray();
            return p;
        }
        internal static void PrepareAhead()
        {
            if (terrainAhead != null) return;
            terrainAhead = HallWork.Run(HallWork.Early, () =>
            {
                var terrain = ReadJson("GroundsTerrain.json"); var crawlway = ReadJson("GroundsCrawlway.json");
                var parts = new Dictionary<JToken, TerrainPart>();
                foreach (var part in terrain["parts"].Concat(crawlway["parts"])) parts[part] = Arrays(part);
                return (terrain, crawlway, parts);
            });
        }
        System.Collections.IEnumerator Terrain(JObject layout)
        {
            Glasswater();
            yield return null;
            var ahead = terrainAhead; terrainAhead = null;
            if (ahead != null) while (!ahead.IsCompleted) yield return ahead;
            bool ready = ahead != null && ahead.Status == System.Threading.Tasks.TaskStatus.RanToCompletion;
            JObject terrain = ready ? ahead.Result.terrain : ReadJson("GroundsTerrain.json");
            var arrays = ready ? ahead.Result.parts : null;
            if (terrain["crests"] is JArray tops) crests = tops.Select(q => new Vector3((float)q[0], (float)q[1], (float)q[2])).ToArray();
            if (terrain["mask"] is JArray rect && rect.Count == 4) snowMask = new Vector4((float)rect[0], (float)rect[1], (float)rect[2], (float)rect[3]);
            foreach (var cut in terrain["cut"])
            {
                string name = (string)cut["part"], material = (string)cut["material"];
                var part = transform.Find(name); var filter = part ? part.GetComponent<MeshFilter>() : null; var renderer = part ? part.GetComponent<MeshRenderer>() : null;
                if (!filter || !filter.sharedMesh || !renderer) throw new InvalidDataException("no part " + name);
                var mesh = filter.sharedMesh; var materials = renderer.sharedMaterials; int gone = 0;
                for (int sub = 0; sub < mesh.subMeshCount && sub < materials.Length; sub++)
                    if (materials[sub] && materials[sub].name == material) { gone += (int)mesh.GetIndexCount(sub) / 3; mesh.SetTriangles(Array.Empty<int>(), sub, false); }
                if (gone == 0) throw new InvalidDataException(name + " has nothing of " + material);
                // Cook only the exposed timbers, after removing the retired mountain skirts.
                if (name == "Trestle towers and windbreaks")
                    part.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
            // (2.25) The crawlway in the west field (Authoring/crawlway.py): a snow bank with a tunnel one gets through only
            // crawling; drawn and collided with as the drifts are (the world has the same triangles), and its lantern.
            yield return null;
            JObject crawlway = ready ? ahead.Result.crawlway : ReadJson("GroundsCrawlway.json");
            foreach (var light in crawlway["lights"])
            {
                var lamp = new GameObject("Crawlway lantern").AddComponent<Light>(); lamp.transform.SetParent(transform, false); lamp.transform.localPosition = new Vector3((float)light["at"][0], (float)light["at"][1], (float)light["at"][2]);
                lamp.type = LightType.Point; lamp.color = new Color(1f, .68f, .38f); lamp.intensity = (float)light["intensity"] * NightLevels.LampsOutdoors; lamp.range = (float)light["range"]; lamp.shadows = LightShadows.None; Lamps++;
            }
            foreach (var part in terrain["parts"].Concat(crawlway["parts"]))
            {
                string name = (string)part["name"];
                var made = arrays != null && arrays.TryGetValue(part, out var a) ? a : Arrays(part);
                var v = made.V; var t = made.T;
                if (v.Length == 0 || t.Length == 0) continue;
                bool eaves = name == "Grounds eave snow" && (bool?)part["collide"] != true;
                if (eaves) ClockTower.FitCanopyTrim(v);
                if (name == "Grounds snow caps") t = Signposts.Uncap(v, t, layout, GroundAt);
                var mesh = new Mesh { name = name, indexFormat = v.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; owned.Add(mesh);
                mesh.vertices = v; mesh.SetTriangles(t, 0);
                // (2.25: the drifts bring their own normals, smooth across the seams of their quadtree and straight up where they meet the plain)
                if (!eaves && made.N != null) mesh.normals = made.N; else mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                var go = new GameObject(name); go.transform.SetParent(transform, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>(); renderer.sharedMaterial = Paint((string)part["material"]);
                renderer.shadowCastingMode = (bool?)part["collide"] == true ? ShadowCastingMode.Off : ShadowCastingMode.On; renderer.receiveShadows = true;
                renderer.lightProbeUsage = like.lightProbeUsage; renderer.reflectionProbeUsage = like.reflectionProbeUsage; if (!bounce.isEmpty) renderer.SetPropertyBlock(bounce);
                TerrainTriangles += t.Length / 3;
                if ((bool?)part["collide"] != true) { yield return null; continue; }
                // the collider's cooking on a worker (the same default options a MeshCollider cooks with), waited for
                // without holding a frame; sharedMesh below then takes the cooked data
                int meshId = mesh.GetInstanceID();
                var cooking = System.Threading.Tasks.Task.Run(() => Physics.BakeMesh(meshId, false));
                while (!cooking.IsCompleted) yield return cooking;
                var solid = new GameObject(name + " collision"); solid.transform.SetParent(transform, false); solid.layer = go.layer;
                var collider = solid.AddComponent<MeshCollider>(); collider.sharedMesh = mesh; owned.Add(solid);
                if ((bool?)part["snow"] == true) RegisterSnow(collider, transform);
                yield return null;
            }
            // The train's snow tunnel, and what the old shed had of snow and ice for a world without it.
            var tunnel = SnowTunnel.Build(transform, estate, terrain["shed"] as JArray, Paint, like, bounce, owned);
            while (true)
            {
                try { if (!tunnel.MoveNext()) break; }
                catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Snow tunnel not drawn: " + e.GetType().Name + " " + e.Message + " " + e.StackTrace); break; }
                yield return tunnel.Current;
            }
        }
        // The top of the ground under a point of the world (2.25, for footprints and whatever else lies on the snow): the
        // highest drift, embankment or gallery deck there (the very triangles the server collides with), else the plain or
        // a raised floor of the grounds (the station's apron). True when a drift, the embankment or the deck is what is on
        // top there; whether flat ground is snow at all is VenueModel.Snowy's to say. NaN before the grounds are built.
        internal static bool SnowTop(Vector3 world, out float top)
        {
            top = float.NaN; var self = Instance; if (!self) return false;
            var down = new Ray(new Vector3(world.x, world.y + 6f, world.z), Vector3.down); bool hit = false; float best = float.NegativeInfinity;
            foreach (var c in snowSurfaces) if (c && c.enabled && c.Raycast(down, out var h, 12f) && h.point.y > best) { best = h.point.y; hit = true; }
            var local = self.transform.InverseTransformPoint(world); float flat = self.transform.TransformPoint(new Vector3(local.x, self.GroundAt(local.x, local.z), local.z)).y;
            top = hit && best > flat ? best : flat;
            return hit && best > flat;
        }
        static Grounds Instance; Vector4 snowMask = new Vector4(-46, -70, 49, 33); Vector3[] crests;
        // The plain has a second version with an opening over the private stairwell, for the view from down there only.
        // From outside it is one unbroken sheet: a patch over the opening, a piece of its own or even only with corners of
        // its own, took other lamps than the snow round it and showed as a faint square (2.34.4 to 2.34.43).
        internal MeshFilter Plain { get; private set; }
        internal Mesh WholePlain { get; private set; }
        internal Mesh OpenPlain { get; private set; }
        internal static void RegisterSnow(Collider collider, Transform root)
        {
            CabaretGround.Mark(collider, root, Materials.Type.Snow);
            snowSurfaces.Add(collider);
        }
        internal static bool IsSnowSurface(Collider support) => snowSurfaces.Contains(support);

        // Whether a player stands on a snow mesh (the flat fields are VenueModel's).
        internal static bool OnDrift(Vector3 feet)
        {
            // A player's rounded foot can touch a steep bank well uphill of its centre.
            // Use the first surface so a drift under the apron cannot count as snow.
            const float radius = .2f;
            return Physics.Raycast(feet + Vector3.up * radius, Vector3.down, out var support, .8f,
                                               Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && snowSurfaces.Contains(support.collider)
                // Project the gap onto the normal, using the same 15 cm ball as Footing.
                && support.normal.y > 0 && Mathf.Abs(support.distance - radius) * support.normal.y <= .15f;
        }

        // ---- the range
        void Range(Mesh horizon)
        {
            // The cones go: they are two materials of the horizon mesh, which also carries the plain.
            var materials = like.sharedMaterials; int cut = 0;
            for (int sub = 0; sub < horizon.subMeshCount && sub < materials.Length; sub++)
                if (materials[sub] && (materials[sub].name == "Mountain" || materials[sub].name == "Frost ridge")) { cut += (int)horizon.GetIndexCount(sub) / 3; horizon.SetTriangles(Array.Empty<int>(), sub, false); }
            // Keep the horizon material and snow shading on the fitted plain. Its openings
            // match the pieces of the inner snowfield on both sides of prediction.
            if (estate?.SnowSurface != null)
            {
                int ice = Array.FindIndex(materials, m => m && m.name == "Ice blue");
                if (ice < 0) throw new InvalidDataException("missing snowfield");
                var field = new ClockTower.Shape(); var open = new ClockTower.Shape(); bool stairs = false;
                void Patch(ClockTower.Shape shape,float x,float z,float u,float v) =>
                    shape.Quad("Ice blue",new Vector3(x,ground,z),new Vector3(x,ground,v),
                               new Vector3(u,ground,v),new Vector3(u,ground,z));
                var opening = MoonDoor.SnowCut;
                foreach (var rect in estate.SnowSurface)
                {
                    float a=(float)rect[0], b=(float)rect[1], c=(float)rect[2], d=(float)rect[3];
                    if (a<opening.xMin && b<opening.yMin && c>opening.xMax && d>opening.yMax)
                    {
                        Patch(open,a,b,c,opening.yMin);
                        Patch(open,a,opening.yMax,c,d);
                        Patch(open,a,opening.yMin,opening.xMin,opening.yMax);
                        Patch(open,opening.xMax,opening.yMin,c,opening.yMax);
                        stairs = true;
                    }
                    else Patch(open,a,b,c,d);
                    Patch(field,a,b,c,d);
                }
                Plain = Show("Grounds snowfield", field, false).GetComponent<MeshFilter>();
                WholePlain = Plain.sharedMesh;
                if (stairs) owned.Add(OpenPlain = open.Bake("Grounds snowfield, open", open.T.Keys.ToList()));
                horizon.SetTriangles(Array.Empty<int>(), ice, false);
            }
            if (cut == 0) throw new InvalidDataException("the horizon has no cones to replace");
            const int Around = 132, Across = 7; var shape = new ClockTower.Shape();
            // Fourteen summits stand out of the ridge; between them it sags into saddles.
            var summits = new (float angle, float rise, float width)[14];
            for (int k = 0; k < summits.Length; k++) summits[k] = ((k + Hash(k, 3.1f) * .7f) * Mathf.PI * 2 / summits.Length, 5.5f + 9.5f * Hash(k, 7.7f), .09f + .10f * Hash(k, 5.3f));
            float Crest(float a)
            {
                float h = 8.2f + 3.4f * Turned(a, 9, 1.7f) + 1.6f * Turned(a, 23, 4.4f);
                foreach (var s in summits) { float d = Mathf.DeltaAngle(a * Mathf.Rad2Deg, s.angle * Mathf.Rad2Deg) * Mathf.Deg2Rad / s.width; h += s.rise * Mathf.Exp(-d * d); }
                // The moon stands in the north, twenty-seven degrees up; the range keeps its head down under it.
                float north = Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 90)); if (north < 40) h *= Mathf.Lerp(.55f, 1f, Mathf.SmoothStep(0, 1, north / 40));
                return h;
            }
            // Where the foot of the range stands: a little outside the rectangle one can walk (so that nobody
            // walks into a slope), its corners rounded, and nowhere quite the same distance twice.
            float Foot(float a)
            {
                float cos = Mathf.Cos(a), sin = Mathf.Sin(a), x = (cos > 0 ? 49f : 46f) + 9f, z = (sin > 0 ? 42f : 61f) + 9f;
                return Mathf.Pow(Mathf.Pow(Mathf.Abs(cos) / x, 8) + Mathf.Pow(Mathf.Abs(sin) / z, 8), -1f / 8) + 3.5f * Turned(a, 11, 8.8f);
            }
            var grid = new Vector3[Around, Across]; var crest = new float[Around];
            float[] reach = { 0, .16f, .40f, .68f, 1f, 1.42f, 2.15f }, lift = { -.02f, .09f, .36f, .72f, 1f, .60f, -.03f };
            for (int i = 0; i < Around; i++)
            {
                float a = i * Mathf.PI * 2 / Around; crest[i] = Crest(a); float foot = Foot(a), deep = 10.5f + 3.5f * Turned(a, 13, 2.9f);
                for (int j = 0; j < Across; j++)
                {
                    // Every point is knocked a little out of line, so that no two faces lie alike.
                    float knock = j == 0 || j == Across - 1 ? 0 : 1, turn = a + knock * (Hash(i, j + 11) - .5f) * .028f;
                    float r = foot + reach[j] * deep + knock * (Hash(i + 31, j) - .5f) * 2.2f, y = ground - .2f + lift[j] * crest[i] * (1 + knock * (Hash(i, j + 57) - .5f) * .22f);
                    float x=Middle.x+r*Mathf.Cos(turn), z=Middle.y+r*Mathf.Sin(turn);
                    // Recess the western foothills behind Ledyanka's rear eaves.
                    // Blend along the ridge so the valley joins the unmodified slopes.
                    float west=Mathf.SmoothStep(0,1,(-x-33)/16);
                    float valley=Mathf.SmoothStep(0,1,(45-Mathf.Abs(z-RouteSights.VillageAt.z))/14);
                    grid[i,j]=new Vector3(x-14*west*valley,y,z);
                }
            }
            void Face(Vector3 a, Vector3 b, Vector3 c, float crestHere)
            {
                var n = Vector3.Cross(b - a, c - a); if (n.y < 0) { var swap = b; b = c; c = swap; n = -n; }
                n.Normalize(); float height = (a.y + b.y + c.y) / 3 - ground, line = crestHere * (.50f + .16f * Hash(a.x + b.x, c.z));
                // Snow lies above the line, and lower down wherever the slope is gentle enough to hold it.
                float cap = Mathf.Max(a.y, Mathf.Max(b.y, c.y)) - ground;
                shape.Tri(cap > crestHere * (.86f + .08f * Hash(b.x, a.z)) && crestHere > 12f ? "Fresh snow" : height > line || (n.y > .80f && height > crestHere * .18f) ? "Frost ridge" : "Mountain", a, b, c);
            }
            for (int i = 0; i < Around; i++)
            {
                int k = (i + 1) % Around; float here = (crest[i] + crest[k]) / 2;
                for (int j = 0; j + 1 < Across; j++)
                {
                    Vector3 a = grid[i, j], b = grid[k, j], c = grid[k, j + 1], d = grid[i, j + 1];
                    if ((i + j) % 2 == 0) { Face(a, b, c, here); Face(a, c, d, here); } else { Face(a, b, d, here); Face(b, c, d, here); }
                }
            }
            RangeTriangles = shape.V.Count / 3; Show("Grounds range", shape, false);
        }

        // ---- the pond
        void Pond(Vector2 at, float rx, float rz, float[] shore, List<Vector2> lamps)
        {
            var shape = new ClockTower.Shape(); const int Around = 64; float y = ground + .03f;
            // The shore is not an oval drawn with compasses, and neither is anything on the ice.
            // (Its outline is written down in the layout, sixty-four radii round the turn: the server's ice ends where this does.)
            float Shore(float a) { float u = Mathf.Repeat(a / (Mathf.PI * 2), 1) * shore.Length; int i = Mathf.FloorToInt(u) % shore.Length; return Mathf.Lerp(shore[i], shore[(i + 1) % shore.Length], u - Mathf.Floor(u)); }
            float Swept(float a) => .46f + .16f * (Turned(a, 5, 31f) - .5f);
            float Frosted(float a) => .80f + .10f * (Turned(a, 9, 17f) - .5f);
            Vector3 At(float a, float f, float up) => new Vector3(at.x + rx * f * Shore(a) * Mathf.Cos(a), up, at.y + rz * f * Shore(a) * Mathf.Sin(a));
            var centre = new Vector3(at.x, y, at.y);
            for (int i = 0; i < Around; i++)
            {
                float a = i * Mathf.PI * 2 / Around, b = (i + 1) * Mathf.PI * 2 / Around;
                // The raised shore is baked into Grounds drifts. End the glaze at
                // the same outline as the ice region in Server/export_map.py.
                shape.Tri("Deep glacial ice", centre, At(b, Swept(b), y), At(a, Swept(a), y));
                shape.Quad("Frost ridge", At(a, Swept(a), y), At(b, Swept(b), y), At(b, Frosted(b), y), At(a, Frosted(a), y));
                shape.Quad(palette.ContainsKey("Ice blue glaze") ? "Ice blue glaze" : "Ice blue", At(a, Frosted(a), y), At(b, Frosted(b), y), At(b, .985f, y), At(a, .985f, y));
            }
            // Drifts lying on the ice.
            for (int k = 0; k < 6; k++)
            {
                float where = Hash(k, 41.3f) * Mathf.PI * 2, out2 = .25f + .5f * Hash(k, 13.7f), size = .5f + .8f * Hash(k, 5.9f); var mid = At(where, out2, y + .015f); const int Sides = 9;
                Vector3 Edge(int q) { float t = q * Mathf.PI * 2 / Sides; float r = size * (.65f + .7f * Hash(k * 7 + q % Sides, 2.4f)); return mid + new Vector3(Mathf.Cos(t) * r * 1.5f, 0, Mathf.Sin(t) * r * .8f); }
                for (int q = 0; q < Sides; q++) shape.Tri("Ice blue", mid, Edge(q + 1), Edge(q));
            }
            // What skates have left: loops and long curves, faint.
            for (int k = 0; k < 8; k++)
            {
                float where = Hash(k, 21.4f) * Mathf.PI * 2, out2 = .34f * Hash(k, 2.2f), radius = 1.1f + 2.2f * Hash(k, 9.9f), from = Hash(k, 6.6f) * Mathf.PI * 2, sweep = Mathf.PI * (.6f + 1.1f * Hash(k, 3.8f));
                var mid = At(where, out2, y + .028f); Vector3 last = default; const int Steps = 18;
                for (int s = 0; s <= Steps; s++)
                {
                    float t = from + sweep * s / Steps; var p = mid + new Vector3(Mathf.Cos(t) * radius, 0, Mathf.Sin(t) * radius * .62f);
                    // Nothing is cut into the snow at the shore.
                    float f = Mathf.Sqrt(Mathf.Pow((p.x - at.x) / rx, 2) + Mathf.Pow((p.z - at.y) / rz, 2)); bool onIce = f < .70f;
                    if (s > 0 && onIce) { var side = Vector3.Cross(Vector3.up, (p - last).normalized) * .03f; shape.Quad("Frost ridge", last + side, last - side, p - side, p + side); }
                    last = p;
                }
            }
            Show("Grounds pond", shape, false).receiveShadows = true;
            // A string of coloured lamps from post to post round the ice.
            if (lamps.Count < 3) return;
            lamps = lamps.OrderBy(l => Mathf.Atan2(l.y - at.y, l.x - at.x)).ToList(); var festoon = new ClockTower.Shape(); int bulb = 0;
            string[] colours = Enumerable.Range(0, 8).Select(i => "Tree lamp " + i).Where(palette.ContainsKey).ToArray(); if (colours.Length == 0) colours = new[] { "Filament honey" };
            for (int i = 0; i < lamps.Count; i++)
            {
                Vector3 a = new Vector3(lamps[i].x, ground + 2.46f, lamps[i].y), b = new Vector3(lamps[(i + 1) % lamps.Count].x, ground + 2.46f, lamps[(i + 1) % lamps.Count].y);
                float span = Vector3.Distance(a, b); if (span > 14f) continue; int steps = Mathf.Max(6, Mathf.RoundToInt(span / .46f)); Vector3 last = a;
                for (int s = 1; s <= steps; s++)
                {
                    float u = s / (float)steps; var p = Vector3.Lerp(a, b, u) + Vector3.down * (Mathf.Min(.32f, span * .085f) * 4 * u * (1 - u));
                    Rod(festoon, "Iron", last, p, .009f);
                    if (s < steps)
                    {
                        // A bulb hangs from the wire: eight faces, a point up and a point down.
                        string colour = colours[bulb++ % colours.Length]; var c = p + Vector3.down * .07f; const float R = .036f, H = .058f;
                        var ring = new[] { c + new Vector3(R, 0, 0), c + new Vector3(0, 0, R), c + new Vector3(-R, 0, 0), c + new Vector3(0, 0, -R) };
                        for (int q = 0; q < 4; q++) { festoon.Tri(colour, c + Vector3.up * H * .7f, ring[(q + 1) % 4], ring[q]); festoon.Tri(colour, c + Vector3.down * H, ring[q], ring[(q + 1) % 4]); }
                    }
                    last = p;
                }
            }
            Show("Grounds festoon", festoon, false).receiveShadows = false;
        }

        // ---- lamp posts, turned to the same profile as the courtyard's
        void LampPosts(List<Vector2> lamps)
        {
            var shape = new ClockTower.Shape();
            void Lathe(ClockTower.Shape target, string m, Vector3 foot, (float y, float r)[] profile, int sides, float phase = 0)
            {
                for (int j = 0; j + 1 < profile.Length; j++) for (int i = 0; i < sides; i++)
                {
                    float a = phase + i * Mathf.PI * 2 / sides, b = phase + (i + 1) * Mathf.PI * 2 / sides;
                    Vector3 P(float t, (float y, float r) ring) => foot + new Vector3(Mathf.Cos(t) * ring.r, ring.y, Mathf.Sin(t) * ring.r);
                    if (profile[j + 1].r < .001f) target.Tri(m, P(a, profile[j]), P(a, profile[j + 1]), P(b, profile[j])); else target.Quad(m, P(a, profile[j]), P(a, profile[j + 1]), P(b, profile[j + 1]), P(b, profile[j]));
                }
            }
            string glass = palette.ContainsKey("Lit pane") ? "Lit pane" : "Filament honey";
            // Keep the iron and snow batched. All panes share one mesh, but each
            // can now go dark with its own pool of light.
            var pane = new ClockTower.Shape();
            Lathe(pane, glass, Vector3.down * .21f, new[] { (0f, .17f), (.40f, .235f) }, 6);
            var mesh = pane.Bake("Lamp glass",new[] { glass }); owned.Add(mesh);
            foreach (var l in lamps)
            {
                var foot = new Vector3(l.x, ground, l.y);
                Lathe(shape, "Iron", foot, new[] { (0f, .28f), (.12f, .27f), (.22f, .15f), (.35f, .095f), (2.13f, .069f), (2.17f, .23f), (2.19f, 0f) }, 8);
                Lathe(shape, "Iron", foot + Vector3.up * 2.53f, new[] { (0f, .20f), (0f, .28f), (.09f, .27f), (.24f, .065f), (.34f, .025f), (.40f, 0f) }, 6);
                Lathe(shape, "Fresh snow", foot + Vector3.up * 2.60f, new[] { (0f, .285f), (.06f, .26f), (.15f, .13f), (.20f, 0f) }, 6, .3f);
                var lamp = new GameObject("Grounds lamp").AddComponent<Light>(); lamp.transform.SetParent(transform, false); lamp.transform.localPosition = foot + Vector3.up * 2.36f;
                lamp.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var window = lamp.gameObject.AddComponent<MeshRenderer>();
                window.sharedMaterial = Paint(glass);
                window.lightProbeUsage = like.lightProbeUsage;
                window.SetPropertyBlock(bounce);
                lamp.type = LightType.Point; lamp.color = new Color(1f, .66f, .36f); lamp.intensity = 2.3f * NightLevels.LampsOutdoors; lamp.range = 7.5f; lamp.shadows = LightShadows.None; Lamps++;
            }
            if (lamps.Count > 0) Show("Grounds lamp posts", shape, true);
        }

        // The walkable road is a single upward-facing surface. Close its underside
        // over the stream and cap each pair of posts (scenic_line.py, spans 7–13).
        void Trestle(Vector3[] path)
        {
            const int first = 7 * 16, end = 13 * 16;
            if (path == null || path.Length <= end + 1) return;
            var deck = new ClockTower.Shape();
            Vector3 Edge(int i, float offset)
            {
                var tangent = path[i + 1] - path[i - 1];
                return path[i] + new Vector3(-tangent.z, 0, tangent.x).normalized * offset - Vector3.up * .14f;
            }
            for (int i = first; i < end; i++)
            {
                deck.Quad("Walnut", Edge(i, -2.75f), Edge(i+1, -2.75f), Edge(i+1, 1.56f), Edge(i, 1.56f));
                if (i % 5 == 0) Rod(deck, "Oak", Edge(i, -2.72f) - Vector3.up * .09f, Edge(i, 1.54f) - Vector3.up * .09f, .115f);
            }
            Show("Trestle soffit and crossbeams", deck, false);
        }

        // Along the dark stretches of the express's line: a short iron post on the bank outside the track with a
        // lantern on it. The post goes on down below its foot, so it stands on the bank however the bank falls away.
        void LineLanterns(JArray places)
        {
            var shape = new ClockTower.Shape(); string glass = palette.ContainsKey("Lit pane") ? "Lit pane" : "Filament honey";
            void Ring(string m, Vector3 foot, (float y, float r)[] profile, int sides, float phase = 0)
            {
                for (int j = 0; j + 1 < profile.Length; j++) for (int i = 0; i < sides; i++)
                {
                    float a = phase + i * Mathf.PI * 2 / sides, b = phase + (i + 1) * Mathf.PI * 2 / sides;
                    Vector3 P(float t, (float y, float r) ring) => foot + new Vector3(Mathf.Cos(t) * ring.r, ring.y, Mathf.Sin(t) * ring.r);
                    if (profile[j + 1].r < .001f) shape.Tri(m, P(a, profile[j]), P(a, profile[j + 1]), P(b, profile[j])); else shape.Quad(m, P(a, profile[j]), P(a, profile[j + 1]), P(b, profile[j + 1]), P(b, profile[j]));
                }
            }
            var along = shape; ClockTower.Shape old = null;
            foreach (var place in places)
            {
                var foot = new Vector3((float)place[0], (float)place[1], (float)place[2]);
                bool inside = SnowTunnel.Covers(estate, foot);          // (the tunnel has lamps of its own: these two stand there only in an older world)
                shape = inside ? old ??= new ClockTower.Shape() : along;
                Ring("Iron", foot, new[] { (Mathf.Min(-1.6f, ground - foot.y - .08f), .075f), (1.78f, .06f), (1.82f, .19f), (1.84f, 0f) }, 7);
                Ring(glass, foot + Vector3.up * 1.82f, new[] { (0f, .13f), (.34f, .19f) }, 6);
                Ring("Iron", foot + Vector3.up * 2.14f, new[] { (0f, .15f), (0f, .23f), (.08f, .22f), (.22f, .05f), (.30f, 0f) }, 6);
                Ring("Fresh snow", foot + Vector3.up * 2.20f, new[] { (0f, .235f), (.05f, .21f), (.13f, .10f), (.17f, 0f) }, 6, .3f);
                var lamp = new GameObject("Line lantern").AddComponent<Light>(); lamp.transform.SetParent(transform, false); lamp.transform.localPosition = foot + Vector3.up * 2.0f;
                lamp.type = LightType.Point; lamp.color = new Color(1f, .68f, .38f); lamp.intensity = 1.5f * NightLevels.LampsOutdoors; lamp.range = 6.5f; lamp.shadows = LightShadows.None;
                if (inside) estate.TunnelOld.Add(lamp.gameObject);
                LineLights.Add((lamp, foot + Vector3.up * 2.0f, lamp.intensity)); Lamps++;
            }
            if (old != null) estate.TunnelOld.Add(Show("Line lanterns by the snow shed", old, true).gameObject);
            if (places.Count > 0) Show("Line lanterns", along, true);
        }

        // ---- generated models
        (Mesh mesh, Material paint) Model(string file)
        {
            if (models.TryGetValue(file, out var model)) return model;
            var source = new StaticGltf("Grounds." + file + ".glb"); var doc = source.Document;
            var mesh = new Mesh(); owned.Add(mesh); source.FillMesh(mesh, 0, false); mesh.name = "Grounds " + file; mesh.RecalculateBounds();
            var primitive = doc["meshes"][0]["primitives"][0];
            var pbr = doc["materials"][(int)primitive["material"]]["pbrMetallicRoughness"];
            var image = doc["images"][(int)doc["textures"][(int)pbr["baseColorTexture"]["index"]]["source"]];
            var map = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "Grounds " + file, filterMode = FilterMode.Trilinear, anisoLevel = 2, wrapMode = TextureWrapMode.Clamp }; owned.Add(map);
            // 2.25: DXT on load for the stall (2.7 MB instead of 21 MB) and for a 2 k map (places: the mail wagon's); others as before.
            // (2.34.32: made ready on a worker from the click, WorkerTexture; the same here without it)
            if (!WorkerTexture.Load(map, source, image, "grounds", true))
            {
                if (!HallPictures.Load(map, source.ImageBytes(image), false)) throw new InvalidDataException("Invalid colour map in " + file);
                if (file == "MarketStall") { map.Compress(true); map.Apply(true, true); }
                else { if (map.width >= 2048) map.Compress(true); map.Apply(false, true); }
            }
            var paint = new Material(WardrobeModels.LitShader()) { name = "Grounds " + file }; owned.Add(paint);
            if (paint.HasProperty("_MainTex")) paint.SetTexture("_MainTex", map); if (paint.HasProperty("_BaseMap")) paint.SetTexture("_BaseMap", map);
            if (file == "MarketStall")
            {
                StallFinishes.Apply(source, primitive, paint, owned);
                // 2.25: the stall takes the same faint night fill as the other grounds props, so its walls read in the dark.
                if (paint.HasProperty("_EmissionColor")) { if (paint.HasProperty("_EmissionMap")) paint.SetTexture("_EmissionMap", map); paint.SetColor("_EmissionColor", new Color(.05f, .055f, .07f) * NightLevels.Glow); paint.EnableKeyword("_EMISSION"); paint.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
                return models[file] = (mesh, paint);
            }
            if (paint.HasProperty("_Glossiness")) paint.SetFloat("_Glossiness", .12f); if (paint.HasProperty("_Smoothness")) paint.SetFloat("_Smoothness", .12f); if (paint.HasProperty("_Metallic")) paint.SetFloat("_Metallic", 0);
            // Fire keeps its glow; the other grounds props retain their night fill.
            Color glow = file == "Campfire" ? new Color(1.25f, .52f, .16f) : new Color(.035f, .04f, .055f) * NightLevels.Glow;
            if (paint.HasProperty("_EmissionColor")) { if (paint.HasProperty("_EmissionMap")) paint.SetTexture("_EmissionMap", map); paint.SetColor("_EmissionColor", glow); paint.EnableKeyword("_EMISSION"); paint.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            return models[file] = (mesh, paint);
        }
        void Place(string file, Vector3 at, float yaw, float scale, string place = null)
        {
            var model = Model(file); var go = new GameObject("Grounds " + file); go.transform.SetParent(transform, false);
            go.transform.localRotation = Quaternion.Euler(0, yaw, 0); go.transform.localScale = Vector3.one * scale;
            // Stood on the snow and pressed a finger into it.
            go.transform.localPosition = at + Vector3.up * (-model.mesh.bounds.min.y * scale - .02f);
            go.AddComponent<MeshFilter>().sharedMesh = model.mesh; var renderer = go.AddComponent<MeshRenderer>(); renderer.sharedMaterial = model.paint;
            renderer.shadowCastingMode = ShadowCastingMode.On; renderer.receiveShadows = true; renderer.lightProbeUsage = like.lightProbeUsage;
            renderer.reflectionProbeUsage = file == "MarketStall" ? ReflectionProbeUsage.BlendProbes : ReflectionProbeUsage.Off;
            if (!bounce.isEmpty) renderer.SetPropertyBlock(bounce);
            // (2.25 int: a place's own fire — the lodge's — is named apart at once, so FireWorld never binds it to the glade's.)
            if (file == "Campfire") Fire(at + Vector3.up * .55f, new Color(1f, .52f, .20f), 3.0f, 10f, renderer, name: place != null ? "Places firelight" : "Grounds firelight");
            // The stall (2.17) brings its own lantern, steam and lettering.
            else if (file == "MarketStall") go.AddComponent<MarketStallLife>();
            else if (file == "LuggageCart")
            {
                var frame = new ClockTower.Shape();
                frame.Box("Iron", new Vector3(-.295f, .37f, 0), new Vector3(.08f, .08f, 1.02f));
                foreach (float side in new[] { -.26f, .26f })
                    frame.Box("Iron", new Vector3(-.295f, .45f, side), new Vector3(.09f, .20f, .065f));
                var axle = Show("Luggage cart axle", frame, true).transform;
                axle.SetParent(go.transform, false);
                axle.localPosition = Vector3.up * model.mesh.bounds.min.y;
            }
        }
        void Fire(Vector3 at, Color colour, float level, float range, Renderer fuel, float waver = .22f, string name = "Grounds firelight")
        {
            var lamp = new GameObject(name).AddComponent<Light>(); lamp.transform.SetParent(transform, false); lamp.transform.localPosition = at;
            lamp.type = LightType.Point; lamp.color = colour; lamp.intensity = level; lamp.range = range; lamp.shadows = LightShadows.None; fires.Add((lamp, level, waver, fuel));
        }
        void Update()
        {
            float t = Time.time;
            SnowSurface.Follow(transform);
            foreach (var f in fires) if (f.light)
            {
                float heat = FireWorld.LevelNear(f.light.transform.position);
                float pulse = 1 + f.seed * (.9f * Mathf.PerlinNoise(t * 3.1f, f.level * 7) - .55f + .25f * Mathf.Sin(t * 11.3f + f.level));
                f.light.intensity = f.level * pulse * heat;
                if (!f.fuel) continue;
                f.fuel.GetPropertyBlock(fireTint);
                fireTint.SetColor("_EmissionColor", new Color(.035f,.04f,.055f)*NightLevels.Glow + new Color(.55f,.18f,.049f)*(pulse*heat));
                f.fuel.SetPropertyBlock(fireTint);
            }
        }

        // ---- trees of the estate model that the line's embankment would bury
        // Its slopes rose over the trunks of spruces, birches and cedars that stood beside the line. The model is not
        // touched (its hash is the map's identity): each such node, the same mesh, materials and turn, is stood where
        // Authoring/bank_trees.py found room for it, off the bank, and the server's trunk stands there too (export_map.py).
        // (Its height stays the model's: the tree's foot is where the model put it, under the plain's snow.)
        void OffTheBank(JArray moved)
        {
            foreach (var m in moved)
            {
                var tree = transform.Find((string)m["node"]);
                if (!tree) { Debug.LogWarning("[Starlight Cabaret] Grounds: no tree " + m["node"] + " to move off the bank"); continue; }
                tree.localPosition = new Vector3((float)m["at"][0], tree.localPosition.y, (float)m["at"][1]); MovedTrees++;
            }
        }

        // ---- more of the estate's own spruces
        // Tree origins differ between the original spruces and imported cedars and birches.
        // Sink exposed roots into the local snow, leaving already buried trees in place.
        internal static bool IsTree(Transform tree) =>
            tree.name == "Grounds spruce" || tree.name.StartsWith("Winter spruce", StringComparison.Ordinal)
            || tree.name.StartsWith("Frostline cedar grove", StringComparison.Ordinal)
            || tree.name.StartsWith("Frostline birch grove", StringComparison.Ordinal);

        void SeatTrees()
        {
            foreach (Transform tree in transform)
            {
                if (!IsTree(tree)) continue;
                var renderer = tree.GetComponent<MeshRenderer>();
                if (!renderer) continue;
                // Match the painted cedar's trunk centre in Server/export_map.py.
                // Its mesh origin is about two metres away, over the canopy.
                var trunk = renderer.sharedMaterial && renderer.sharedMaterial.name == "Tripo painted cedar"
                    ? tree.TransformPoint(new Vector3(-1.25f, 0, -1.68f)) : tree.position;
                SnowTop(trunk, out float surface);
                float gap = renderer.bounds.min.y - surface;
                if (gap > 0) tree.position -= Vector3.up * (gap + .045f);
            }
        }

        void Spruces(JArray trees)
        {
            // One of each of the three sizes the estate was planted with.
            var kinds = new MeshFilter[3];
            foreach (Transform child in transform)
            {
                if (!child.name.StartsWith("Winter spruce", StringComparison.Ordinal)) continue;
                var filter = child.GetComponent<MeshFilter>(); if (!filter || !filter.sharedMesh || filter.sharedMesh.subMeshCount < 3) continue;
                float tall = filter.sharedMesh.bounds.size.y; int kind = tall < 4.1f ? 0 : tall < 5.6f ? 1 : 2; if (!kinds[kind]) kinds[kind] = filter;
            }
            if (kinds.Any(k => !k)) { Debug.LogWarning("[Starlight Cabaret] Grounds: the estate's spruces were not found"); return; }
            foreach (var t in trees)
            {
                var source = kinds[Mathf.Clamp((int)t["kind"], 0, 2)]; var painted = source.GetComponent<MeshRenderer>(); if (!painted) continue;
                var go = new GameObject("Grounds spruce"); go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3((float)t["at"][0], source.transform.localPosition.y, (float)t["at"][1]);
                go.transform.localRotation = Quaternion.Euler(0, (float)t["turn"], 0); go.transform.localScale = source.transform.localScale * (float)t["scale"];
                go.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh; var renderer = go.AddComponent<MeshRenderer>(); renderer.sharedMaterials = painted.sharedMaterials;
                renderer.shadowCastingMode = painted.shadowCastingMode; renderer.receiveShadows = painted.receiveShadows; renderer.lightProbeUsage = painted.lightProbeUsage; renderer.reflectionProbeUsage = painted.reflectionProbeUsage;
                var block = new MaterialPropertyBlock(); painted.GetPropertyBlock(block); if (!block.isEmpty) renderer.SetPropertyBlock(block); Trees++;
            }
        }
    }
}
