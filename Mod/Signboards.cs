using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The estate's signs (2.16). The model carried seven of them as lettering built out of little squares and
    // sticks, in English. They are taken out of its meshes here and hung again as enamel boards: a dark plate in
    // a brass rim under a cap of snow, lettered in the game's own type, in Russian. With them hangs the name of
    // the server one is on, as a station carries the name of its town: over the hall's door, and on the end of
    // each platform's canopy.
    //
    // Built in Awake, like everything on the venue root that has to be hidden and shown with it.
    [DefaultExecutionOrder(15598)]
    internal sealed class Signboards : MonoBehaviour
    {
        // Where the old lettering and its boards are (venue-local centre and size; a little over the boards themselves).
        static readonly Bounds[] Old =
        {
            new Bounds(new Vector3(26.94f, 2.62f, -19.42f), new Vector3(2.75f, .60f, .34f)),   // NOEL EXPRESS
            new Bounds(new Vector3(26.94f, 2.62f, -45.02f), new Vector3(2.35f, .60f, .34f)),   // FROST HALT
            new Bounds(new Vector3(0f, 2.95f, -27.31f), new Vector3(6.05f, 1.06f, .40f)),      // WINTERGLASS
            new Bounds(new Vector3(-9f, 2.756f, -27.27f), new Vector3(2.87f, .85f, .40f)),     // TICKETS
            new Bounds(new Vector3(9f, 2.756f, -27.27f), new Vector3(3.21f, .85f, .40f)),      // ICEHOUSE
            new Bounds(new Vector3(-10.45f, 3.184f, -35.12f), new Vector3(2.73f, .83f, .40f)), // TICKETS (inside)
            new Bounds(new Vector3(0f, 2.62f, -27.72f), new Vector3(4.65f, .90f, .40f)),       // PLATFORM 03
        };
        // What an old sign was made of; nothing else that happens to pass through those boxes is touched.
        static readonly string[] OldPaint = { "Petrol", "Pearl", "Ivory" };

        // centre, the way it faces (degrees: 0 north/+z, 90 east/+x, 180 south, 270 west), width, height, whether it
        // hangs out of doors (snow lies on it), what it says (null: the server's name), hung from above by rods of
        // this length
        static readonly (Vector3 at, int faces, float width, float height, bool outdoors, string says, float rods)[] Boards =
        {
            // The Noel Express platform: its name along both long edges of the canopy, the server's on both ends.
            (new Vector3(28.10f, 2.60f, -17.10f), 90, 3.70f, .46f, true, "НОЭЛЬ-ЭКСПРЕСС", .16f),
            (new Vector3(25.66f, 2.60f, -17.10f), 270, 3.70f, .46f, true, "НОЭЛЬ-ЭКСПРЕСС", .16f),
            (new Vector3(26.94f, 2.56f, -19.66f), 180, 2.20f, .52f, true, null, .17f),
            (new Vector3(26.94f, 2.56f, -14.54f), 0, 2.20f, .52f, true, null, .17f),
            // Frost Halt.
            (new Vector3(28.10f, 2.60f, -42.70f), 90, 4.30f, .46f, true, "МОРОЗНЫЙ ПОЛУСТАНОК", .16f),
            (new Vector3(25.66f, 2.60f, -42.70f), 270, 4.30f, .46f, true, "МОРОЗНЫЙ ПОЛУСТАНОК", .16f),
            (new Vector3(26.94f, 2.56f, -45.26f), 180, 2.20f, .52f, true, null, .17f),
            (new Vector3(26.94f, 2.56f, -40.14f), 0, 2.20f, .52f, true, null, .17f),
            // The Winterglass station, where the old boards hung.
            (new Vector3(0f, 2.95f, -27.25f), 0, 5.75f, .82f, true, "ЗИМНЕЕ СТЕКЛО", 0f),
            (new Vector3(-9f, 2.756f, -27.21f), 0, 2.57f, .61f, true, "КАССА", 0f),
            (new Vector3(9f, 2.756f, -27.21f), 0, 2.91f, .61f, true, "ЛЕДНИК", 0f),
            (new Vector3(-10.45f, 3.184f, -35.06f), 0, 2.43f, .59f, false, "КАССА", 0f),
            (new Vector3(0f, 2.62f, -27.78f), 180, 4.35f, .66f, false, "ПЛАТФОРМА 3", 0f),
            // The hall's door. Toward the room the board stands on the edge of the lobby's roof, which comes through
            // the glass there a hand's breadth (hung on the wall behind it, that edge ran across the lettering);
            // toward the lobby, whose ceiling comes down to the door's head, a plate along the lintel.
            (new Vector3(0f, 3.62f, -6.92f), 0, 2.50f, .92f, false, null, 0f),
            (new Vector3(0f, 3.135f, -7.64f), 180, 2.50f, .27f, false, null, 0f),
        };
        const string Unnamed = "ЗВЁЗДНОЕ КАБАРЕ";

        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        readonly List<(TextMeshPro text, bool large, Treatment t)> names = new List<(TextMeshPro, bool, Treatment)>();
        string shown; float checkAt;
        internal static int Hung { get; private set; }
        internal static int Removed { get; private set; }
        internal static string Name { get; private set; }

        void Awake()
        {
            Hung = Removed = 0; Name = null;
            try { Build(); }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Signboards unavailable: " + e.GetType().Name + " " + e.Message); }
        }
        void OnDestroy() { foreach (var o in owned) if (o) Destroy(o); owned.Clear(); }

        // How each board is lettered (2.25): the platforms' names on enamel, the halt's on a carved board, the server's name on
        // enamel plates or painted planks, the station's on gilt glass, the icehouse's in frosted ice, the hall's door in a marquee.
        static readonly (Treatment t, FestiveLettering.Shape? shape, Ornament? deco, string board, Color? tint)[] Looks =
        {
            (Treatment.Enamel, FestiveLettering.Shape.Rounded, Ornament.Snowflake, "Wine", null),
            (Treatment.Enamel, FestiveLettering.Shape.Rounded, Ornament.Snowflake, "Wine", null),
            (Treatment.Enamel, FestiveLettering.Shape.Rounded, Ornament.Sprig, "Petrol", null),
            (Treatment.Enamel, FestiveLettering.Shape.Rounded, Ornament.Sprig, "Petrol", null),
            (Treatment.Carved, FestiveLettering.Shape.Arch, Ornament.Star, null, null),
            (Treatment.Carved, FestiveLettering.Shape.Arch, Ornament.Star, null, null),
            (Treatment.Painted, null, Ornament.Sprig, "Walnut", null),
            (Treatment.Painted, null, Ornament.Sprig, "Chestnut", null),
            (Treatment.Gilt, FestiveLettering.Shape.Cut, Ornament.Bell, null, null),
            (Treatment.Painted, null, Ornament.Sprig, "Chestnut", null),
            (Treatment.Frost, FestiveLettering.Shape.Oval, Ornament.Icicles, null, null),
            (Treatment.Enamel, FestiveLettering.Shape.Plate, Ornament.Snowflake, "Ivory", new Color(.10f, .16f, .30f)),
            (Treatment.Enamel, FestiveLettering.Shape.Plate, Ornament.Star, "Ink", null),
            (Treatment.Marquee, null, null, null, null),
            (Treatment.Gilt, FestiveLettering.Shape.Plate, Ornament.Star, null, null),
        };

        void Build()
        {
            var palette = new Dictionary<string, Material>(); MeshRenderer like = null;
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>(true))
            {
                foreach (var m in renderer.sharedMaterials) if (m && !palette.ContainsKey(m.name)) palette[m.name] = m;
                if (!like && renderer.sharedMaterials.Any(m => m && m.name == "Petrol")) like = renderer;
            }
            foreach (var need in new[] { "Petrol", "Brass", "Fresh snow" }) if (!palette.ContainsKey(need)) throw new InvalidOperationException("estate material " + need + " missing");
            Strip();
            FestiveLettering.UseEstate(transform);
            // One batch per place (2.25 pass 2): each draws in one or two calls for its boards and one per face for its lettering, and
            // is culled with its place (the Noel Express platform, Frost Halt, the station, the hall's door).
            var batches = new Dictionary<string, FestiveLettering.Batch>();
            for (int i = 0; i < Boards.Length; i++)
            {
                string place = i < 4 ? "Noel platform" : i < 8 ? "Frost Halt" : i < 13 ? "station" : "hall door";
                if (!batches.TryGetValue(place, out var batch)) batches[place] = batch = new FestiveLettering.Batch(transform, "Signboards • " + place);
                var b = Boards[i]; var look = Looks[i];
                var normal = Quaternion.Euler(0, b.faces, 0) * Vector3.forward;
                var spec = new FestiveLettering.SignSpec
                {
                    Id = "signboard " + i, T = look.t, Text = b.says ?? "", At = b.at, Normal = normal, Width = b.width, Height = b.height, Outdoors = b.outdoors, Rods = b.rods,
                    Board = look.shape, Deco = look.deco, BoardMaterial = look.board, Tint = look.tint,
                };
                var text = batch.Sign(spec, "Signboard lettering");
                if (b.says == null) names.Add((text, b.height > .8f, look.t));
                Hung++;
            }
            foreach (var batch in batches.Values)
            {
                var boards = batch.Finish(like);
                if (boards && !FestiveLettering.Alive) { if (like) { var block = new MaterialPropertyBlock(); like.GetPropertyBlock(block); if (!block.isEmpty) boards.GetComponent<MeshRenderer>().SetPropertyBlock(block); } }
            }
            Say(Unnamed);
            Debug.Log("[Starlight Cabaret] Signboards: " + Removed + " triangles of the old lettering removed, " + Hung + " boards hung, " + names.Count + " of them carry the server's name; festive faces " + FestiveLettering.FontsLoaded + (FestiveLettering.LastProblem != null ? " (" + FestiveLettering.LastProblem + ")" : ""));
        }

        // The server one is on, as the room names it; a visit a player hosts has no such name.
        static string Server()
        {
            // (The same name the game's server browser and the loading caption show.)
            try { string name = CabaretLobbyCaption.LobbyName(); if (!string.IsNullOrWhiteSpace(name)) return name.Trim().Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' '); }
            catch (Exception) { }
            return null;
        }
        void Say(string name)
        {
            shown = name; Name = name; string clean = name.Replace("<", "‹").Replace(">", "›"); if (clean.Length > 28) clean = clean.Substring(0, 27) + "…";
            bool server = name != Unnamed;
            foreach (var (text, large, t) in names)
            {
                // The script faces write the name as it was typed (capitals in a script look shouted); the others in capitals.
                string said = t == Treatment.Painted ? FestiveLettering.Cased(t, clean) : clean.ToUpperInvariant();
                if (text) text.text = large && server ? "<size=30%><cspace=.35em>СЕРВЕР</cspace></size>\n" + said : said;
            }
        }
        void Update()
        {
            if (Time.unscaledTime < checkAt) return; checkAt = Time.unscaledTime + 1f;
            string now = Server() ?? Unnamed; if (now != shown) Say(now);
        }

        // Take the old boards and their lettering out of the estate's meshes.
        void Strip()
        {
            var toVenue = transform.worldToLocalMatrix;
            foreach (var filter in GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh; var renderer = filter.GetComponent<MeshRenderer>(); if (!mesh || !renderer || !mesh.isReadable) continue;
                var materials = renderer.sharedMaterials; if (!materials.Any(m => m && Array.IndexOf(OldPaint, m.name) >= 0)) continue;
                var matrix = toVenue * filter.transform.localToWorldMatrix; var reach = mesh.bounds; var corner = matrix.MultiplyPoint3x4(reach.center); float radius = reach.extents.magnitude * 1.05f * Mathf.Max(filter.transform.lossyScale.x, Mathf.Max(filter.transform.lossyScale.y, filter.transform.lossyScale.z));
                if (!Old.Any(o => (o.ClosestPoint(corner) - corner).magnitude <= radius)) continue;
                var vertices = mesh.vertices; var inside = new bool[vertices.Length]; bool any = false;
                for (int i = 0; i < vertices.Length; i++) { var p = matrix.MultiplyPoint3x4(vertices[i]); for (int k = 0; k < Old.Length; k++) if (Old[k].Contains(p)) { inside[i] = true; any = true; break; } }
                if (!any) continue;
                for (int sub = 0; sub < mesh.subMeshCount && sub < materials.Length; sub++)
                {
                    if (!materials[sub] || Array.IndexOf(OldPaint, materials[sub].name) < 0) continue;
                    var triangles = mesh.GetTriangles(sub); var kept = new List<int>(triangles.Length);
                    for (int t = 0; t < triangles.Length; t += 3)
                    {
                        if (inside[triangles[t]] && inside[triangles[t + 1]] && inside[triangles[t + 2]]) { Removed++; continue; }
                        kept.Add(triangles[t]); kept.Add(triangles[t + 1]); kept.Add(triangles[t + 2]);
                    }
                    if (kept.Count != triangles.Length) mesh.SetTriangles(kept, sub, false);
                }
            }
        }
    }
}
