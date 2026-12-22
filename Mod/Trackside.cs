using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    // The train has one stop, the cabaret's (2.34.42). The estate's model still has the canopy, the call post, the name sign and
    // the lantern of Frost Halt, 25 m down the line; the model's hash is the map's identity, so they are taken out of what is
    // drawn here. Their boxes are left out by Server/export_map.py, the canopy's icicles and the snow over the old paving
    // are Authoring/trackside.py's.
    internal static class Trackside
    {
        static readonly Bounds Halt = Between(new Vector3(25.60f, .012f, -45.40f), new Vector3(28.36f, 3.60f, -40.00f));
        // The brass line along the platform's edge, and what is left of the paving under the drift stays.
        static readonly Bounds Edge = Between(new Vector3(28.05f, .03f, -52.95f), new Vector3(28.36f, .20f, -35.90f));
        static readonly string[] Structure = { "Petrol", "Bronze", "Emerald", "Fresh snow", "Pearl", "Iron", "Ivory" };
        static Bounds Between(Vector3 a, Vector3 b) { var o = new Bounds(); o.SetMinMax(a, b); return o; }

        internal static void Clear(Transform venue)
        {
            foreach (Transform t in venue)
                if (t.name == "Express platform button FROST HALT" || t.name == "FROST HALT lantern") t.gameObject.SetActive(false);
            var way = venue.Find("Noel Express permanent way"); var filter = way ? way.GetComponent<MeshFilter>() : null; var renderer = way ? way.GetComponent<MeshRenderer>() : null;
            if (!filter || !renderer || !filter.sharedMesh || !filter.sharedMesh.isReadable) { Debug.LogWarning("[Starlight Cabaret] Trackside: the old halt could not be taken down"); return; }
            var mesh = filter.sharedMesh; var materials = renderer.sharedMaterials; int gone = 0;
            var at = venue.worldToLocalMatrix * way.localToWorldMatrix; var v = mesh.vertices; for (int i = 0; i < v.Length; i++) v[i] = at.MultiplyPoint3x4(v[i]);
            for (int sub = 0; sub < mesh.subMeshCount && sub < materials.Length; sub++)
            {
                string paint = materials[sub] ? materials[sub].name : ""; bool brass = paint == "Brass";
                if (!brass && Array.IndexOf(Structure, paint) < 0) continue;
                var all = mesh.GetTriangles(sub); var kept = new List<int>(all.Length);
                for (int t = 0; t < all.Length; t += 3)
                {
                    Vector3 a = v[all[t]], b = v[all[t + 1]], c = v[all[t + 2]];
                    if (Halt.Contains(a) && Halt.Contains(b) && Halt.Contains(c) || brass && Edge.Contains(a) && Edge.Contains(b) && Edge.Contains(c)) { gone++; continue; }
                    kept.Add(all[t]); kept.Add(all[t + 1]); kept.Add(all[t + 2]);
                }
                if (kept.Count != all.Length) mesh.SetTriangles(kept, sub, false);
            }
            Debug.Log("[Starlight Cabaret] Trackside: " + gone + " triangles of the old halt taken down");
        }
    }
}
