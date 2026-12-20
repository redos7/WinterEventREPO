using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class QuestWing
    {
        // The yard's collision slab is flat. The fence drifts taper to below the
        // paint at 19.5 cm, inside the player's radius but not a leg's reach.
        // Keep the original gallery boundary on the open side of the yard.
        Rect yard;
        float yardTop;
        readonly List<Rect> yardPatches = new List<Rect>();

        void SnowYard(Rect field, float top)
        {
            var origin = transform.position;
            field.position += new Vector2(origin.x, origin.z);
            yard = field;
            yardTop = top + origin.y;
            yardPatches.Clear();
            yardPatches.Add(Rect.MinMaxRect(field.xMin + .2f, field.yMin, field.xMax - .2f, field.yMax - .2f));
        }

        // Some models (notably the barrel by the bench) overhang their solid
        // boxes. Cache the clear rectangles on either side of each model once.
        void YardDressing(Bounds b)
        {
            if (b.min.y > yardTop + .025f || b.max.y < yardTop) return;
            var footprint = Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z);
            if (!footprint.Overlaps(yard)) return;
            for (int i = yardPatches.Count - 1; i >= 0; --i)
            {
                var a = yardPatches[i];
                if (!a.Overlaps(footprint)) continue;
                yardPatches.RemoveAt(i);
                if (a.xMin < footprint.xMin) yardPatches.Add(Rect.MinMaxRect(a.xMin, a.yMin, footprint.xMin, a.yMax));
                if (a.xMax > footprint.xMax) yardPatches.Add(Rect.MinMaxRect(footprint.xMax, a.yMin, a.xMax, a.yMax));
                if (a.yMin < footprint.yMin) yardPatches.Add(Rect.MinMaxRect(a.xMin, a.yMin, a.xMax, footprint.yMin));
                if (a.yMax > footprint.yMax) yardPatches.Add(Rect.MinMaxRect(a.xMin, footprint.yMax, a.xMax, a.yMax));
            }
        }

        internal static bool FitYardPrint(ref Vector3 point, Vector3 f, Vector3 r, ref float width, ref float length, bool powder)
        {
            var wing = Instance;
            if (!Contains(point) || !wing || Mathf.Abs(point.y - wing.yardTop) > .04f) return true;
            var at = new Vector2(point.x, point.z);
            if (!wing.yard.Contains(at)) return true;
            // The actual half-extents of the oriented print, including its lip.
            float x = .5f * (Mathf.Abs(r.x) * width + Mathf.Abs(f.x) * length);
            float z = .5f * (Mathf.Abs(r.z) * width + Mathf.Abs(f.z) * length);
            // Do not move a mark farther than the width of the stance.
            const float reach = .25f;
            float best = float.PositiveInfinity, scale = 0;
            var centre = at;
            foreach (var patch in wing.yardPatches)
            {
                float dx = Mathf.Min(at.x - patch.xMin, patch.xMax - at.x);
                float dz = Mathf.Min(at.y - patch.yMin, patch.yMax - at.y);
                if (dx >= x && dz >= z) return true;
                if (powder || dx < -reach || dz < -reach) continue;
                // Prefer a smaller print on the planted spot. Where the leg
                // enters a bank, show the part that reached the open snow.
                float fit = Mathf.Max(.375f, Mathf.Min(dx / x, dz / z));
                fit = Mathf.Min(fit, Mathf.Min(.5f * patch.width / x, .5f * patch.height / z));
                if (fit * width < .018f) continue;
                var q = new Vector2(Mathf.Clamp(at.x, patch.xMin + x * fit, patch.xMax - x * fit),
                                    Mathf.Clamp(at.y, patch.yMin + z * fit, patch.yMax - z * fit));
                float cost = (q - at).sqrMagnitude;
                if (cost > reach * reach) continue;
                // Prefer any normal quarter-sole over a sliver of snow
                // between two objects, then the nearest equally good fit.
                if (fit < .375f) cost += reach * reach;
                if (cost > best || (cost == best && fit <= scale)) continue;
                best = cost;
                scale = fit;
                centre = q;
            }
            if (scale == 0) return false;
            point.x = centre.x;
            point.z = centre.y;
            width *= scale;
            length *= scale;
            return true;
        }
    }
}
