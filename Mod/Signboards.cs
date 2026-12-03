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
        readonly List<(TextMeshPro text, bool large)> names = new List<(TextMeshPro, bool)>();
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
            var font = Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().Select(t => t.font).FirstOrDefault(f => f);
            var shape = new ClockTower.Shape(); var block = new MaterialPropertyBlock(); if (like) like.GetPropertyBlock(block);
            foreach (var b in Boards)
            {
                bool alongX = b.faces % 180 == 0;   // a board that faces north or south is wide from west to east
                Vector2 Flat(float wide, float deep) => alongX ? new Vector2(wide, deep) : new Vector2(deep, wide);
                var at = b.at; float w = b.width, h = b.height, low = at.y - h / 2, high = at.y + h / 2;
                shape.Block("Petrol", at, Flat(w, .07f), Flat(w, .07f), low, high);
                // The rim stands a little proud of the plate all round.
                shape.Block("Brass", at, Flat(w + .07f, .10f), Flat(w + .07f, .10f), high, high + .035f);
                shape.Block("Brass", at, Flat(w + .07f, .10f), Flat(w + .07f, .10f), low - .035f, low);
                foreach (int side in new[] { -1, 1 })
                {
                    var end = at + (alongX ? Vector3.right : Vector3.forward) * (side * (w / 2 + .0175f));
                    shape.Block("Brass", end, Flat(.035f, .10f), Flat(.035f, .10f), low, high);
                    if (b.rods > 0) shape.Block("Brass", at + (alongX ? Vector3.right : Vector3.forward) * (side * (w / 2 - .22f)), Flat(.03f, .03f), Flat(.03f, .03f), high + .035f, high + .035f + b.rods);
                }
                // Snow lies on it out of doors.
                if (b.outdoors) shape.Block("Fresh snow", at, Flat(w + .12f, .15f), Flat(w - .06f, .07f), high + .035f, high + .035f + Mathf.Min(.075f, h * .14f));
                var normal = Quaternion.Euler(0, b.faces, 0) * Vector3.forward;
                var text = Letter(at + normal * .042f, normal, new Vector2(w - .26f, h - Mathf.Min(.13f, h * .33f)), font, b.says == null && h > .8f);
                if (b.says == null) names.Add((text, h > .8f)); else text.text = b.says;
                Hung++;
            }
            var order = shape.T.Keys.ToList(); var mesh = shape.Bake("Signboards", order); owned.Add(mesh);
            var go = new GameObject("Signboards"); go.transform.SetParent(transform, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var painted = go.AddComponent<MeshRenderer>(); painted.sharedMaterials = order.Select(name => palette[name]).ToArray(); painted.shadowCastingMode = ShadowCastingMode.On; painted.receiveShadows = true;
            if (like) { painted.lightProbeUsage = like.lightProbeUsage; painted.reflectionProbeUsage = like.reflectionProbeUsage; if (!block.isEmpty) painted.SetPropertyBlock(block); }
            Say(Unnamed);
            Debug.Log("[Starlight Cabaret] Signboards: " + Removed + " triangles of the old lettering removed, " + Hung + " boards hung, " + names.Count + " of them carry the server's name; type " + (font ? font.name : "none"));
        }

        TextMeshPro Letter(Vector3 at, Vector3 normal, Vector2 size, TMP_FontAsset font, bool large)
        {
            var go = new GameObject("Signboard lettering"); go.transform.SetParent(transform, false); go.transform.localPosition = at; go.transform.localRotation = Quaternion.LookRotation(-normal, Vector3.up);
            var text = go.AddComponent<TextMeshPro>(); if (font) text.font = font;
            text.rectTransform.sizeDelta = size; text.alignment = TextAlignmentOptions.Center; text.enableAutoSizing = true; text.fontSizeMin = .3f; text.fontSizeMax = 40f;
            text.color = new Color(.95f, .89f, .74f, 1); text.richText = true; text.textWrappingMode = TextWrappingModes.NoWrap; text.overflowMode = TextOverflowModes.Overflow;
            text.characterSpacing = 5f; text.lineSpacing = -22f; text.margin = Vector4.zero;
            return text;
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
            foreach (var (text, large) in names)
                if (text) text.text = large && server ? "<size=30%><cspace=.35em>СЕРВЕР</cspace></size>\n" + clean.ToUpperInvariant() : clean.ToUpperInvariant();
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
