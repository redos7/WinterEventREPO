using System;
using System.Collections.Generic;
using UnityEngine;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    // (2.34.47, owner: «проверь все предметы, на которых снег сверху») Snow on the things the client builds itself: uneven, deeper in
    // the middle, rolled over the edge it lies on, as on the signposts, where it was a flat white plate.
    internal static class SoftSnow
    {
        /// A pillow on a level rectangle `size` (x, z before `turn`) about `at`; `peak` lifts its middle into a ridge or a hip.
        internal static void Pillow(this Signposts.Bank bank, Vector3 at, Quaternion turn, Vector2 size, float thick, float seed, float peak = 0, float over = .5f, int sides = 20)
        {
            float half = Mathf.Min(size.x, size.y) / 2; var rings = new List<Vector3[]>();
            // How far in from the edge (of the half width), how high (of the thickness), how far out over it.
            foreach (var (inward, up, lip) in new[] { (0f, -.42f, .72f), (0f, .10f, 1f), (.05f, .62f, .55f), (.22f, .93f, 0f), (.55f, 1f, 0f), (1f, 1.03f, 0f) })
            {
                var ring = new Vector3[sides]; float grow = over * thick * lip - inward * half;
                for (int i = 0; i < sides; i++)
                {
                    // A rectangle with round corners, its points spread evenly by angle.
                    float a = i * Mathf.PI * 2 / sides, x = Mathf.Sin(a), z = Mathf.Cos(a), square = Mathf.Pow(Mathf.Pow(Mathf.Abs(x), 7) + Mathf.Pow(Mathf.Abs(z), 7), -1 / 7f);
                    float px = x * square * Mathf.Max(0, size.x / 2 + grow), pz = z * square * Mathf.Max(0, size.y / 2 + grow);
                    float lump = .78f + .44f * Mathf.PerlinNoise(seed + px * 3.1f + 5, seed * 1.7f + pz * 3.1f + 9);
                    ring[i] = at + turn * new Vector3(px, up * thick * lump + peak * inward, pz);
                }
                rings.Add(ring);
            }
            Up(bank, () => bank.Skin(rings, true));
        }
        // Whatever way its rings ran, the skin faces up.
        static void Up(Signposts.Bank bank, Action lay)
        {
            int from = bank.T.Count; lay(); float up = 0;
            for (int k = from; k < bank.T.Count; k += 3) up += Vector3.Cross(bank.V[bank.T[k + 1]] - bank.V[bank.T[k]], bank.V[bank.T[k + 2]] - bank.V[bank.T[k]]).y;
            if (up < 0) for (int k = from; k < bank.T.Count; k += 3) (bank.T[k + 1], bank.T[k + 2]) = (bank.T[k + 2], bank.T[k + 1]);
        }
        /// Into a flat-shaded shape, with soft normals of its own.
        internal static void Into(this Signposts.Bank bank, Shape shape, string paint = "Fresh snow")
        {
            var normals = new Vector3[bank.V.Count];
            for (int k = 0; k < bank.T.Count; k += 3)
            {
                int a = bank.T[k], b = bank.T[k + 1], c = bank.T[k + 2]; var n = Vector3.Cross(bank.V[b] - bank.V[a], bank.V[c] - bank.V[a]); normals[a] += n; normals[b] += n; normals[c] += n;
            }
            // (points that lie together, as at a ridge, are shaded together)
            var same = new Dictionary<Vector3Int, Vector3>(); Vector3Int Key(Vector3 v) => Vector3Int.RoundToInt(v * 2000);
            for (int i = 0; i < normals.Length; i++) { same.TryGetValue(Key(bank.V[i]), out var sum); same[Key(bank.V[i])] = sum + normals[i]; }
            int first = shape.V.Count; if (!shape.T.TryGetValue(paint, out var list)) shape.T[paint] = list = new List<int>();
            for (int i = 0; i < normals.Length; i++) { shape.V.Add(bank.V[i]); shape.N.Add(same[Key(bank.V[i])].normalized); shape.U.Add(Vector2.zero); }
            foreach (int i in bank.T) list.Add(first + i);
        }
        internal static void Pillow(Shape shape, Vector3 at, Quaternion turn, Vector2 size, float thick, float seed, float peak = 0, float over = .5f, int sides = 20)
        {
            var bank = new Signposts.Bank(); bank.Pillow(at, turn, size, thick, seed, peak, over, sides); bank.Into(shape);
        }
    }
}
