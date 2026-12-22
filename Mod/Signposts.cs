using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;

namespace StarlightCabaret
{
    // The grounds' signposts. The model's own planks are short, blank and point nowhere in particular, so they
    // are taken off its pole and finger boards are hung there instead, one for each place, lettered on both
    // sides and turned the way one really walks first (layout.json `signposts`: the place and its bearing in degrees, 0 north,
    // 90 east; found on the map's foot paths, round the fences, not as the crow flies). Public places only: a post
    // beside something hidden says no more than the way to the hall.
    // Boards of one direction hang together at the top and those that swing away from them below, near the eye's height: higher
    // up, the snowy board under a receding one hides the feet of its letters.
    internal static class Signposts
    {
        const float Lowest = 1.30f, Highest = 2.50f;          // the old planks, over the pole's foot
        const float Width = 1.42f, Height = .25f, Step = .272f, Depth = .022f, Pole = .075f;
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
                default: throw new ArgumentException("no such place on a signpost: " + place);
            }
        }

        /// Take the blank planks off the (shared) model, once.
        internal static void Bare(Mesh mesh)
        {
            if (mesh.name.EndsWith(" bare")) return;
            var v = mesh.vertices; float foot = mesh.bounds.min.y;
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                var all = mesh.GetTriangles(sub); var kept = new List<int>(all.Length);
                for (int t = 0; t < all.Length; t += 3)
                {
                    float y = (v[all[t]].y + v[all[t + 1]].y + v[all[t + 2]].y) / 3 - foot;
                    if (y > Lowest && y < Highest) continue;
                    kept.Add(all[t]); kept.Add(all[t + 1]); kept.Add(all[t + 2]);
                }
                mesh.SetTriangles(kept, sub, false);
            }
            mesh.name += " bare";
        }

        internal static void Letter(Transform venue, JArray posts, Func<float, float, float> ground, Renderer like)
        {
            FestiveLettering.UseEstate(venue); int hung = 0, stood = 0;
            var painted = venue.GetComponent<PaintInTheDark>() ?? venue.gameObject.AddComponent<PaintInTheDark>();
            foreach (var post in posts)
            {
                var ways = (JArray)post["ways"];
                float x = (float)post["at"][0], z = (float)post["at"][1];
                var foot = new Vector3(x, ground(x, z), z);
                // One batch a post, so that each is culled by itself.
                var batch = new FestiveLettering.Batch(venue, "Signpost " + stood);
                batch.Geometry.Bar("Walnut", foot + Vector3.up * (Lowest - .12f), foot + Vector3.up * (Highest + .12f), 2 * Pole, 2 * Pole);
                for (int i = 0; i < ways.Count; i++)
                {
                    float bearing = (float)ways[i][1]; var along = Quaternion.Euler(0, bearing, 0) * Vector3.forward;
                    // The tail is let into the pole and the rest stands clear of it, so the pole covers no letter.
                    var centre = foot + Vector3.up * (Highest - .05f - Step * i) + along * (Width / 2 + Pole - .03f);
                    foreach (float side in new[] { -1f, 1f })
                    {
                        var normal = Quaternion.Euler(0, bearing + 90 * side, 0) * Vector3.forward;
                        var text = batch.Sign(new FestiveLettering.SignSpec
                        {
                            Id = "signpost " + stood + " " + i, T = Treatment.Waymark, Text = Says((string)ways[i][0]), At = centre + normal * (Depth / 2), Normal = normal,
                            Width = Width, Height = Height, Depth = Depth, Outdoors = side > 0, Deco = Ornament.None, BoardMaterial = "Chestnut", RimMaterial = "Honey", Lamp = false,
                            // Its point is on the reader's right when he looks along the normal's back with the way on that side.
                            Board = Vector3.Dot(Vector3.Cross(Vector3.up, -normal), along) > 0 ? FestiveLettering.Shape.Finger : FestiveLettering.Shape.FingerLeft,
                        }, "Signpost lettering");
                        // One size for all the words, not each stretched to its board; painted on the wood, not hung before it
                        // (Sign leaves the letters over the rim, 18 mm off the face).
                        text.enableAutoSizing = false; text.fontSize = Size(text.font); text.overflowMode = TextOverflowModes.Overflow;
                        text.transform.localPosition -= normal * .014f;
                        painted.Add(text, normal);
                    }
                    hung++;
                }
                batch.Finish(like); stood++;
            }
            Debug.Log("[Starlight Cabaret] Signposts: " + stood + " posts, " + hung + " boards");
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
