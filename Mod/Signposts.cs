using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    // The grounds' signposts. The model's own planks are short, blank and point nowhere in particular, so they
    // are taken off its pole and finger boards are hung there instead, one for each place, lettered on both
    // sides and turned the way one really walks first (layout.json `signposts`: the place and its bearing in degrees, 0 north,
    // 90 east; found on the map's foot paths, round the fences, not as the crow flies). Public places only: a post
    // beside something hidden says no more than the way to the hall.
    internal static class Signposts
    {
        const float Lowest = 1.30f, Highest = 2.50f;          // the old planks, over the pole's foot
        const float Width = 1.42f, Height = .25f, Step = .272f, Depth = .022f, Pole = .075f;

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
                        batch.Sign(new FestiveLettering.SignSpec
                        {
                            Id = "signpost " + stood + " " + i, T = Treatment.Painted, Text = Says((string)ways[i][0]), At = centre + normal * (Depth / 2), Normal = normal,
                            Width = Width, Height = Height, Depth = Depth, Outdoors = side > 0, Deco = Ornament.None, BoardMaterial = "Chestnut", RimMaterial = "Honey", Lamp = false,
                            // Its point is on the reader's right when he looks along the normal's back with the way on that side.
                            Board = Vector3.Dot(Vector3.Cross(Vector3.up, -normal), along) > 0 ? FestiveLettering.Shape.Finger : FestiveLettering.Shape.FingerLeft,
                        }, "Signpost lettering");
                    }
                    hung++;
                }
                batch.Finish(like); stood++;
            }
            Debug.Log("[Starlight Cabaret] Signposts: " + stood + " posts, " + hung + " boards");
        }
    }
}
