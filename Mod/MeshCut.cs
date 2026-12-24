using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    // A large still mesh in quarters, as seen from above: each goes to the card in a frame of its own, and the ones behind
    // the eye are not drawn. Plain arithmetic, so it runs on a worker thread.
    internal static class MeshCut
    {
        /// For every quarter: which of the old vertices it has, and its triangles in its own count. Null: small enough whole.
        internal static List<(int[] from, int[] triangles)> Quarters(Vector3[] v, int[] t, int most)
        {
            if (t.Length / 3 <= most) return null;
            var middle = Vector3.zero;
            foreach (var p in v) middle += p;
            middle /= Mathf.Max(1, v.Length);
            var answer = new List<(int[], int[])>();
            var lists = new List<int>[4];
            for (int q = 0; q < 4; q++) lists[q] = new List<int>(t.Length / 3);
            for (int i = 0; i < t.Length; i += 3)
            {
                float x = v[t[i]].x + v[t[i + 1]].x + v[t[i + 2]].x - 3 * middle.x, z = v[t[i]].z + v[t[i + 1]].z + v[t[i + 2]].z - 3 * middle.z;
                var list = lists[(x < 0 ? 0 : 1) + (z < 0 ? 0 : 2)];
                list.Add(t[i]); list.Add(t[i + 1]); list.Add(t[i + 2]);
            }
            var known = new int[v.Length];
            foreach (var list in lists)
            {
                if (list.Count == 0) continue;
                Array.Fill(known, -1);
                var from = new List<int>(); var own = new int[list.Count];
                for (int i = 0; i < own.Length; i++)
                {
                    int k = list[i];
                    if (known[k] < 0) { known[k] = from.Count; from.Add(k); }
                    own[i] = known[k];
                }
                answer.Add((from.ToArray(), own));
            }
            return answer;
        }
        internal static T[] Pick<T>(T[] all, int[] which)
        {
            var some = new T[which.Length];
            for (int i = 0; i < some.Length; i++) some[i] = all[which[i]];
            return some;
        }
    }
}
