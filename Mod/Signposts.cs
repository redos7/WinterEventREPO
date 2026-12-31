using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;

namespace StarlightCabaret
{
    // The grounds' signposts: one hewn post on the middle of the solid the map has there, and finger boards
    // held to it by an iron collar with two straps each, one for each place, lettered on both
    // sides and turned straight at the place itself: its door, its middle (Targets). The angles are written nowhere: layout.json
    // `signposts` only says which places a post names, top board first, so a post or a place can be moved and the boards
    // follow. Public places only: a post beside something hidden says no more than the way to the hall.
    // The order: a board coming toward the usual reader hangs above one going away from him, whose snow would else hide the
    // feet of the letters over it.
    internal static class Signposts
    {
        const float Highest = 2.50f;                           // over the foot
        const float Width = 1.42f, Height = .25f, Step = .272f, Depth = .022f, Pole = .075f;   // Pole: half its thickness
        const float Brow = 2.74f;                              // the edge of the post's cap
        // (radius, height): a stout foot let into the snow, the shaft, a cap to shed the snow.
        static readonly (float r, float y)[] Post =
        {
            (.125f, -.35f), (.125f, .15f), (.112f, .175f), (.086f, .195f), (Pole, .205f), (Pole, 2.655f), (.092f, 2.685f), (.105f, 2.70f), (.105f, Brow), (.030f, 2.86f), (0f, 2.872f),
        };
        const float Capital = .12f;                            // the capitals' height, the same on every board: just under half of it

        static string Says(string place)
        {
            switch (place)
            {
                case "hall": return L.T("Зал");
                case "station": return L.T("Вокзал");
                case "market": return L.T("Рынок");
                case "booth": return L.T("Фотобудка");
                case "pond": return L.T("Пруд");
                case "bar": return L.T("Бар"); // (on the bar's own post, Bar.Post)
                case "tree": return L.T("Ёлка"); // (on the great tree's own post, GreatTree.Post)
                default: throw new ArgumentException("no such place on a signpost: " + place);
            }
        }

        /// Where each place is (map metres), out of the map's own things.
        static Dictionary<string, Vector2> Targets(Transform venue, JObject layout)
        {
            var boxes = new Dictionary<string, List<Vector3>>();
            foreach (Transform t in venue)
                if (t.name == "Door lintel collision" || t.name == "Arrival lintel collision" || t.name == "Fixture platform canopy collision")
                { if (!boxes.TryGetValue(t.name, out var l)) boxes[t.name] = l = new List<Vector3>(); l.Add(t.localPosition); }
            Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);
            Vector2 Middle(IEnumerable<Vector2> all) { var sum = Vector2.zero; int n = 0; foreach (var p in all) { sum += p; n++; } if (n == 0) throw new InvalidOperationException("nothing to point at"); return sum / n; }
            // The hall: its front door on the courtyard, which is the doorway nearest to the inner one straight behind it.
            var inner = Flat(boxes["Arrival lintel collision"][0]);
            var door = boxes["Door lintel collision"].Select(Flat).Where(p => Mathf.Abs(p.x - inner.x) < .5f).OrderBy(p => (p - inner).sqrMagnitude).First();
            // The market: the middle of its stalls. The pond: the middle of its ice (of the area inside the shore).
            var stalls = layout["props"].Where(p => (string)p["model"] == "MarketStall").Select(p => new Vector2((float)p["at"][0], (float)p["at"][1]));
            var pond = layout["pond"]; var shore = pond["shore"].Select(k => (float)k).ToArray(); var ice = Vector2.zero; float area = 0;
            for (int i = 0; i < shore.Length; i++)
            {
                Vector2 At(int k) { float a = k * Mathf.PI * 2 / shore.Length, r = shore[k % shore.Length]; return new Vector2((float)pond["rx"] * r * Mathf.Cos(a), (float)pond["rz"] * r * Mathf.Sin(a)); }
                Vector2 p = At(i), q = At(i + 1); float piece = p.x * q.y - q.x * p.y; area += piece; ice += (p + q) * piece;
            }
            return new Dictionary<string, Vector2>
            {
                ["hall"] = door,
                ["station"] = Middle(boxes["Fixture platform canopy collision"].Select(Flat)),   // the platform where the train stops
                ["market"] = Middle(stalls),
                ["booth"] = Flat(PhotoBooth.Entrance),
                ["pond"] = new Vector2((float)pond["at"][0], (float)pond["at"][1]) + ice / (3 * area),
            };
        }
        /// The posts with their places and the bearing of each (degrees, 0 north, 90 east). Once the venue's boxes stand.
        internal static List<(float x, float z, (string place, float bearing)[] ways)> Aim(Transform venue, JObject layout)
        {
            var at = Targets(venue, layout); EveningPlaces.Spots.Clear(); foreach (var spot in at) EveningPlaces.Spots[spot.Key] = spot.Value; var all = new List<(float, float, (string, float)[])>();
            foreach (var post in layout["signposts"])
            {
                float x = (float)post["at"][0], z = (float)post["at"][1];
                all.Add((x, z, post["places"].Select(p => { var to = at[(string)p]; return ((string)p, Mathf.Repeat(Mathf.Atan2(to.x - x, to.y - z) * Mathf.Rad2Deg, 360)); }).ToArray()));
            }
            return all;
        }

        /// The baked snow on the heads of the posts there were before: it would hang beside these.
        internal static int[] Uncap(Vector3[] v, int[] t, JObject layout, Func<float, float, float> ground)
        {
            var heads = layout["signposts"].Select(p => { float x = (float)p["at"][0], z = (float)p["at"][1]; return new Vector3(x, ground(x, z) + 2.5f, z); }).ToArray();
            bool Off(Vector3 p) { foreach (var h in heads) if (p.y > h.y && new Vector2(p.x - h.x, p.z - h.z).sqrMagnitude < .25f) return true; return false; }
            var kept = new List<int>(t.Length);
            for (int k = 0; k < t.Length; k += 3) if (!Off(v[t[k]])) { kept.Add(t[k]); kept.Add(t[k + 1]); kept.Add(t[k + 2]); }
            return kept.ToArray();
        }

        /// (2.34.41) a post a step
        internal static System.Collections.IEnumerator Letter(Transform venue, List<(float x, float z, (string place, float bearing)[] ways)> posts, Func<float, float, float> ground, Renderer like)
        {
            FestiveLettering.UseEstate(venue); int hung = 0, stood = 0;
            var painted = venue.GetComponent<PaintInTheDark>() ?? venue.gameObject.AddComponent<PaintInTheDark>();
            foreach (var (x, z, ways) in posts)
            {
                var foot = new Vector3(x, ground(x, z), z);
                // One batch a post, so that each is culled by itself.
                var batch = new FestiveLettering.Batch(venue, "Signpost " + stood);
                batch.Geometry.Turned("Oak", foot, Post, 8, true);
                for (int i = 0; i < ways.Length; i++)
                {
                    float bearing = ways[i].bearing; var along = Quaternion.Euler(0, bearing, 0) * Vector3.forward;
                    // The tail is let into the pole and the rest stands clear of it, so the pole covers no letter.
                    var centre = Centre(foot, i, along);
                    foreach (float side in new[] { -1f, 1f })
                    {
                        var normal = Quaternion.Euler(0, bearing + 90 * side, 0) * Vector3.forward;
                        var text = batch.Sign(new FestiveLettering.SignSpec
                        {
                            Id = "signpost " + stood + " " + i, T = Treatment.Waymark, Text = Says(ways[i].place), At = centre + normal * (Depth / 2), Normal = normal,
                            Width = Width, Height = Height, Depth = Depth, Outdoors = false, Deco = Ornament.None, BoardMaterial = "Chestnut", RimMaterial = "Honey", Lamp = false,
                            // Its point is on the reader's right when he looks along the normal's back with the way on that side.
                            Board = Vector3.Dot(Vector3.Cross(Vector3.up, -normal), along) > 0 ? FestiveLettering.Shape.Finger : FestiveLettering.Shape.FingerLeft,
                        }, "Signpost lettering");
                        // One size for all the words, not each stretched to its board; painted on the wood, not hung before it
                        // (Sign leaves the letters over the rim, 18 mm off the face).
                        text.enableAutoSizing = false; text.fontSize = Size(text.font); text.overflowMode = TextOverflowModes.Overflow;
                        text.transform.localPosition -= normal * .014f;
                        painted.Add(text, normal);
                    }
                    Hold(batch.Geometry, centre, bearing);
                    hung++;
                }
                yield return null;
                batch.Finish(like); stood++;
                yield return null;
            }
            Debug.Log("[Starlight Cabaret] Signposts: " + stood + " posts, " + hung + " boards");
        }

        // A collar round the post at the middle of the board, and from it a strap along either side of the board's tail, two bolts in each.
        static void Hold(FestiveLettering.Mesher m, Vector3 centre, float bearing)
        {
            var turn = Quaternion.Euler(0, bearing, 0); var axis = centre - turn * Vector3.forward * (Width / 2 + Pole - .03f);
            m.Pose = Matrix4x4.TRS(axis, turn, Vector3.one);
            m.Turned("Iron", Vector3.zero, new[] { (Pole - .002f, -.031f), (Pole + .009f, -.027f), (Pole + .009f, .027f), (Pole - .002f, .031f) }, 8, true);
            foreach (float side in new[] { -1f, 1f })
            {
                m.Box("Iron", new Vector3(side * (Depth + .016f), 0, Pole + .042f), new Vector3(.008f, .044f, .125f));
                foreach (float far in new[] { .045f, .085f }) m.Box("Brass", new Vector3(side * (Depth + .022f), 0, Pole + far), new Vector3(.006f, .014f, .014f));
            }
            m.Pose = Matrix4x4.identity;
        }

        static Vector3 Centre(Vector3 foot, int i, Vector3 along) => foot + Vector3.up * (Highest - .05f - Step * i) + along * (Width / 2 + Pole - .03f);

        // ---- the snow on them: along the top of every board, on the post's cap, and a drift about the foot.
        // The boards of one direction are 22 mm apart: under another board there is only a dusting that fits the gap, and a board
        // that swings out from under those above it carries more the farther it is from the pole. No bank stands high before the
        // letters of the board over it.
        internal sealed class Bank
        {
            internal readonly List<Vector3> V = new List<Vector3>(); internal readonly List<int> T = new List<int>();
            // Rings of equally many points (open or closed), joined by faces and shaded as one soft thing.
            internal void Skin(List<Vector3[]> rings, bool closed)
            {
                int first = V.Count, m = rings[0].Length; foreach (var r in rings) V.AddRange(r);
                for (int k = 0; k + 1 < rings.Count; k++)
                    for (int i = 0; i < (closed ? m : m - 1); i++)
                    {
                        int a = first + k * m + i, b = first + k * m + (i + 1) % m, c = a + m, d = b + m;
                        if (closed) (a, b, c, d) = (b, a, d, c);   // a heap's rings run round it, a board's sections along it
                        T.Add(a); T.Add(c); T.Add(b); T.Add(b); T.Add(c); T.Add(d);
                    }
            }
            // A round heap about an upright line: (radius, height) from the edge to the crown; `reach` widens it by direction.
            internal void Heap(Vector3 at, (float r, float y)[] line, int sides, float seed, float uneven, Func<float, float> reach = null)
            {
                var rings = new List<Vector3[]>();
                foreach (var (r, y) in line)
                {
                    var ring = new Vector3[sides];
                    for (int i = 0; i < sides; i++)
                    {
                        float a = i * Mathf.PI * 2 / sides, rough = 1 + uneven * (Mathf.PerlinNoise(seed + 3 + Mathf.Cos(a) * 1.3f, seed + 7 + Mathf.Sin(a) * 1.3f) * 2 - 1);
                        ring[i] = at + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * (r * rough * (reach?.Invoke(a) ?? 1)) + Vector3.up * y;
                    }
                    rings.Add(ring);
                }
                Skin(rings, true);
            }
        }

        /// Two paints: what lies on the wood, and the drifts about the feet, which are the ground's own snow.
        internal static Mesh Snow(List<(float x, float z, (string place, float bearing)[] ways)> posts, Func<float, float, float> ground)
        {
            var bank = new Bank(); var drifts = new List<int>(); int n = 0; const int Pieces = 14;
            foreach (var (x, z, ways) in posts)
            {
                var foot = new Vector3(x, ground(x, z), z); float seed = 11.3f * ++n;
                for (int i = 0; i < ways.Length; i++)
                {
                    float bearing = ways[i].bearing; var along = Quaternion.Euler(0, bearing, 0) * Vector3.forward; var across = Quaternion.Euler(0, bearing + 90, 0) * Vector3.forward;
                    float tip = Height * .55f, half = Depth + .012f; var middle = Centre(foot, i, along); var sections = new List<Vector3[]>();
                    for (int k = 0; k <= Pieces; k++)
                    {
                        // From the pole to a little way down the point's slope.
                        float u = Mathf.Lerp(.03f + .004f, Width - tip * .55f, k / (float)Pieces), over = u - (Width - tip);
                        float top = Height / 2 - Mathf.Max(0, over) * (Height / 2 / tip) - .003f;
                        float open = 1; for (int j = 0; j < i; j++) open = Mathf.Min(open, Mathf.InverseLerp(.08f, .30f, 2 * u * Mathf.Sin(Mathf.Abs(Mathf.DeltaAngle(bearing, ways[j].bearing)) * Mathf.Deg2Rad / 2)));
                        float lump = Mathf.PerlinNoise(u * 4.7f + seed, i * 1.7f + seed), fine = Mathf.PerlinNoise(u * 11f + seed, i * 2.9f), ends = Mathf.Min(1, Mathf.Min(k + .15f, Pieces - k) / 2.2f);
                        float t = Mathf.Lerp(.013f + .006f * lump, i == 0 ? .062f + .062f * lump : .034f + .034f * lump, open) * Mathf.Lerp(.12f, 1, ends);
                        float lip = Mathf.Lerp(.014f, .020f + .020f * fine, open) * ends + .002f, hang = (.006f + Mathf.Lerp(.016f, .022f, open) * fine) * ends + .001f;
                        var on = middle + along * (u - Width / 2) + Vector3.up * top;
                        Vector3 P(float side, float y) => on + across * side + Vector3.up * y;
                        sections.Add(new[] { P(-half - .002f, -hang), P(-half - lip, t * .18f), P(-half - lip * .55f, t * .68f), P(-half * .1f, t), P(half + lip * .5f, t * .7f), P(half + lip, t * .2f), P(half + .002f, -hang) });
                    }
                    bank.Skin(sections, false);
                }
                // On the cap, and a drift about the foot, a little longer on the lee side.
                bank.Heap(foot + Vector3.up * Brow, new[] { (.100f, -.006f), (.120f, .004f), (.123f, .022f), (.108f, .054f), (.068f, .100f), (.030f, .140f), (0f, .150f) }, 14, seed + 5, .06f);
                float lee = Mathf.Atan2(EstateWind.Prevailing.x, EstateWind.Prevailing.y);
                int above = bank.T.Count;
                bank.Heap(foot, new[] { (.74f, -.075f), (.58f, -.012f), (.43f, .048f), (.31f, .105f), (.22f, .148f), (.155f, .166f), (.105f, .168f) }, 26, seed + 9, .30f, a => 1 + .25f * Mathf.Pow(Mathf.Max(0, Mathf.Cos(a - lee)), 2));
                drifts.AddRange(bank.T.GetRange(above, bank.T.Count - above)); bank.T.RemoveRange(above, bank.T.Count - above);
            }
            var mesh = new Mesh { name = "Signpost snow" }; mesh.SetVertices(bank.V); mesh.SetUVs(0, new Vector2[bank.V.Count]); mesh.subMeshCount = 2; mesh.SetTriangles(bank.T, 0); mesh.SetTriangles(drifts, 1); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            Debug.Log("[Starlight Cabaret] Signposts: snow, " + (bank.T.Count + drifts.Count) / 3 + " triangles");
            return mesh;
        }

        /// The font size (metres of capital, for a 3D text) that gives capitals of `Capital`.
        static float Size(TMP_FontAsset font)
        {
            var f = font.faceInfo; float cap = f.capLine > 0 ? f.capLine : f.pointSize * .7f;
            return Capital / (cap / f.pointSize * f.scale * .1f);
        }

        // The letters have no light of their own to answer to (their shader knows none), so on the dark wood they would shine.
        // Each side's colour is dimmed and tinted by what falls on that side of the board: the night's own light, the moon and the lamps and
        // fires near it. Looked at a few times a second in turn, and changed only when the light has.
        internal sealed class PaintInTheDark : MonoBehaviour
        {
            readonly List<(TextMeshPro text, Vector3 normal, Color paint)> sides = new List<(TextMeshPro, Vector3, Color)>();
            Light[] lights = Array.Empty<Light>(); float next, found; int turn, looked;
            internal void Add(TextMeshPro text, Vector3 normal) => sides.Add((text, normal, text.color));
            void Update()
            {
                if (sides.Count == 0 || Time.unscaledTime < next) return;
                next = Time.unscaledTime + .1f;
                if (Time.unscaledTime > found) { found = Time.unscaledTime + (looked++ < 4 ? 5 : 60);   /* the lamps are still being hung at first */ lights = GetComponentsInChildren<Light>(true); }
                var (text, normal, paint) = sides[turn = (turn + 1) % sides.Count]; if (!text) return;
                var at = text.transform.position; var face = transform.TransformDirection(normal);
                var sum = RenderSettings.ambientLight * RenderSettings.ambientIntensity;
                foreach (var l in lights)
                {
                    if (!l || !l.isActiveAndEnabled || l.intensity <= 0 || (l.type != LightType.Directional && l.type != LightType.Point)) continue;
                    if (l.type == LightType.Directional) { sum += l.color * l.intensity * Mathf.Max(0, -Vector3.Dot(l.transform.forward, face)); continue; }
                    var way = l.transform.position - at; float far = way.magnitude; if (far >= l.range) continue;
                    float near = 1 - far * far / (l.range * l.range); sum += l.color * l.intensity * near * near * Mathf.Max(0, Vector3.Dot(way / far, face));
                }
                float most = Mathf.Max(sum.r, Mathf.Max(sum.g, sum.b)), bright = Mathf.Lerp(Least, 1, Mathf.Clamp01(most));
                var hue = most > .001f ? Color.Lerp(Color.white, sum / most, .35f) : Color.white;
                var shown = new Color(paint.r * hue.r * bright, paint.g * hue.g * bright, paint.b * hue.b * bright, 1);
                var was = text.color; if (Mathf.Abs(was.r - shown.r) + Mathf.Abs(was.g - shown.g) + Mathf.Abs(was.b - shown.b) < .08f) return;   // (a fire's flicker is not followed)
                text.color = shown; text.GetComponentInParent<LetteringFx.Merged>()?.Touch();
            }
            const float Least = .72f;   // read by nobody's lamp, still read
        }
    }
}
