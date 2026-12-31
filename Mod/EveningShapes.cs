using UnityEngine;

namespace StarlightCabaret
{
    /// The few shapes the device's stock face has not, as distances: how many pixels a point lies within the shape. Plain, one
    /// colour, like the stock screen's own; no picture files. x from the left, y from the bottom, both 0 .. 1.
    internal static class EveningShapes
    {
        /// A five-pointed star, 96 pixels wide: the edge from a point (radius 1) to the notch beside it (.46).
        internal static float Star(float x, float y)
        {
            float u = x * 2 - 1, v = y * 2 - 1, part = Mathf.PI * 2 / 5, a = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(u, v) + part / 2, part) - part / 2);
            var tip = new Vector2(1, 0); var notch = new Vector2(Mathf.Cos(part / 2), Mathf.Sin(part / 2)) * .46f; var p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Mathf.Sqrt(u * u + v * v); var e = notch - tip; var d = p - tip;
            return (e.x * d.y - e.y * d.x) / e.magnitude * 48;
        }
        /// The same, empty.
        internal static float Hollow(float x, float y) { float d = Star(x, y); return Mathf.Min(d, 8 - d); }
        /// The frame of a hint, 44 by 30 units, eight pixels to a unit: two units thick, its corners six round. Always drawn whole, at
        /// this shape: a stretched one had its line lost on the host's desk.
        internal static float Frame(float u, float v) { float d = Box(u * 44, (1 - v) * 30, 22, 15, 44, 30, 6); return Mathf.Min(d, 2 - d) * 8; }
        /// Points to the right, 56 by 64 pixels.
        internal static float Arrow(float x, float y) => Mathf.Min((x - .12f) * 56, (.88f - Mathf.Abs(y - .5f) * 2 * .86f - (x - .06f) * .94f) * 34);
        /// A mouse: 0 its left button filled, 1 its right one, 2 neither, with its wheel. In a box of 15 by 21 units, eight pixels to a unit.
        internal static float Mouse(int part, float u, float v)
        {
            float x = u * 15, y = (1 - v) * 21, body = Box(x, y, 7.5f, 10.5f, 12, 19, 6), d = 1 - Mathf.Abs(body);
            if (part == 2) return Mathf.Max(d, Mathf.Min(1 - Mathf.Abs(x - 7.5f), 1.9f - Mathf.Abs(y - 6.2f))) * 8;
            return Mathf.Max(d, Mathf.Min(body, Mathf.Min(part == 0 ? 7 - x : x - 8, 9.5f - y))) * 8;
        }
        /// How far a point lies within a box with round corners.
        static float Box(float x, float y, float cx, float cy, float w, float h, float round)
        {
            float dx = Mathf.Abs(x - cx) - w / 2 + round, dy = Mathf.Abs(y - cy) - h / 2 + round, ox = Mathf.Max(dx, 0), oy = Mathf.Max(dy, 0); return round - Mathf.Sqrt(ox * ox + oy * oy) - Mathf.Min(Mathf.Max(dx, dy), 0);
        }
    }
}
