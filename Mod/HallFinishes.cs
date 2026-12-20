using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // Local UVs for Authoring/hall_finishes.py. The estate shares its base paints
    // between rooms, so only replace slots on the hall's own meshes.
    internal sealed class HallFinishes
    {
        internal const string Velvet = "Wine • velvet";
        internal const string Glass = "13 | Clear conservatory glass";
        readonly List<Object> owned;
        readonly FestiveSurfaces textures;
        Material rubyPaper, ivoryPaper, foil, scarlet;

        internal HallFinishes(List<Object> owned)
        {
            this.owned = owned;
            textures = new FestiveSurfaces(owned);
        }

        Material Finish(Material original, string key, float gloss, float glow = 0)
        {
            var paint = new Material(original) { name = key == "velvet" ? Velvet : original.name + " • " + key };
            owned.Add(paint);
            var map = textures.Map("hall_" + key, false);
            map.wrapModeU = key == "frost" || key == "walnut" || key == "drape" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            map.wrapModeV = key == "runner" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            if (paint.HasProperty("_MainTex")) paint.SetTexture("_MainTex", map);
            if (paint.HasProperty("_BaseMap")) paint.SetTexture("_BaseMap", map);
            if (paint.HasProperty("_Color")) paint.SetColor("_Color", Color.white);
            if (paint.HasProperty("_BaseColor")) paint.SetColor("_BaseColor", Color.white);
            if (paint.HasProperty("_Glossiness")) paint.SetFloat("_Glossiness", gloss);
            if (paint.HasProperty("_Smoothness")) paint.SetFloat("_Smoothness", gloss);
            if (glow > 0 && paint.HasProperty("_EmissionMap"))
            {
                paint.EnableKeyword("_EMISSION");
                paint.SetTexture("_EmissionMap", map);
                paint.SetColor("_EmissionColor", new Color(glow, glow, glow));
            }
            return paint;
        }

        // Keep the roof open to the aurora. Only the vertical windows take glass.
        // Mirror the stained panels across the foyer and turn all faces inward.
        Material[] Glaze(Mesh mesh, Material glass)
        {
            var wall = Finish(glass, "landscape", .15f, .40f);
            var frost = Finish(glass, "frost", .12f, .35f);
            // The screen and all the panes are transparent renderers. Their
            // centres sort in the wrong order from the aisle. Draw glass first,
            // after the sky layers and before the screen, drinks and flames.
            frost.renderQueue = wall.renderQueue = 2900;
            var back = new List<int>();
            var sides = new List<int>();
            var points = mesh.vertices;
            var uv = new Vector2[points.Length];
            var indices = mesh.triangles;
            for (int i = 0; i < indices.Length; i += 3)
            {
                int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                var center = (points[a] + points[b] + points[c]) / 3;
                if (center.y > 4.05f) continue;
                bool foyer = center.z < -7.35f;
                bool lateral = Mathf.Abs(center.x) > 7.4f;
                var faces = foyer ? back : sides;
                Vector3 normal = Vector3.Cross(points[b] - points[a], points[c] - points[a]);
                if (Vector3.Dot(normal, center) > 0) (b, c) = (c, b);
                faces.Add(a); faces.Add(b); faces.Add(c);
                for (int j = i; j < i + 3; j++)
                {
                    int k = indices[j];
                    var p = points[k];
                    uv[k] = foyer
                        ? new Vector2((Mathf.Abs(p.x) - 1.3f) / 6.2f, (p.y - .88f) / 3.17f)
                        : new Vector2(lateral ? 6 + p.z / 1.23f : 5.5f + p.x / 1.35f, (p.y - .90f) / 3.15f);
                }
            }
            // In the shipped GLB the two landscape panes share z = -7.405
            // with the chestnut rails of the south wing. Seat them halfway
            // between those rails and the inner oak stiles at -7.35. Do this
            // after splitting the triangles, since the panes share vertices.
            foreach (int index in back) points[index].z = -7.3775f;
            mesh.vertices = points;
            mesh.uv = uv;
            mesh.subMeshCount = 2;
            mesh.SetTriangles(back, 0);
            mesh.SetTriangles(sides, 1);
            mesh.RecalculateNormals();
            return new[] { wall, frost };
        }

        void Paneling(Mesh mesh, Material[] paints)
        {
            var points = mesh.vertices;
            var uv = mesh.uv;
            for (int i = 0; i < paints.Length; i++)
            {
                // The frost texture replaces the short painted reflection marks.
                if (paints[i].name == "Snow") mesh.SetTriangles(System.Array.Empty<int>(), i);
                if (paints[i].name != "Walnut") continue;
                paints[i] = Finish(paints[i], "walnut", .24f, .20f);
                foreach (int j in mesh.GetTriangles(i))
                {
                    var p = points[j];
                    // One panel per window bay, between the existing stiles.
                    float u = p.z > 7.32f ? 5.5f + p.x / 1.35f :
                              p.z < -7.32f ? (Mathf.Abs(p.x) - 1.3f) / 1.24f : p.z / 1.23f;
                    uv[j] = new Vector2(u, p.y / .82f);
                }
            }
            mesh.uv = uv;
        }

        Material Parcel(Material original)
        {
            if (original.name == "Brass" || original.name == "Cranberry")
            {
                bool gilt = original.name == "Brass";
                var trim = gilt ? foil : scarlet;
                if (trim) return trim;
                trim = new Material(original) { name = original.name + " • gift ribbon" };
                owned.Add(trim);
                if (trim.HasProperty("_EmissionColor"))
                {
                    trim.EnableKeyword("_EMISSION");
                    trim.SetColor("_EmissionColor", gilt ? new Color(.32f,.18f,.04f) : new Color(.18f,.014f,.034f));
                }
                if (gilt) foil = trim; else scarlet = trim;
                return trim;
            }
            bool red = original.name == "Ruby";
            if (!red && original.name != "Ivory") return original;
            var paper = red ? rubyPaper : ivoryPaper;
            if (paper) return paper;
            paper = new Material(original) { name = original.name + " • star paper" };
            owned.Add(paper);
            var print = textures.Map(red ? "fir_cranberry" : "fir_cream", false);
            textures.Print(paper, print);
            paper.color = new Color(.82f,.82f,.82f);
            if (paper.HasProperty("_MainTex")) paper.SetTextureScale("_MainTex", Vector2.one*1.9f);
            if (paper.HasProperty("_BaseMap")) paper.SetTextureScale("_BaseMap", Vector2.one*1.9f);
            if (paper.HasProperty("_EmissionMap"))
            {
                paper.EnableKeyword("_EMISSION");
                paper.SetTexture("_EmissionMap", print);
                paper.SetColor("_EmissionColor", Color.white*.22f);
            }
            if (red) rubyPaper = paper; else ivoryPaper = paper;
            return paper;
        }

        internal Material[] Apply(Mesh mesh, Material[] paints)
        {
            switch (mesh.name)
            {
                case "Parcel 01":
                case "Parcel 02":
                case "Parcel 03":
                case "Parcel 04":
                    // Keep the paper attached when a parcel moves to a table.
                    FestiveSurfaces.Unwrap(mesh);
                    for (int i = 0; i < paints.Length; i++) paints[i] = Parcel(paints[i]);
                    break;
                case Glass:
                    return Glaze(mesh, paints[0]);
                case "14 | Window draperies":
                    Map(mesh, p => new Vector2(p.z / .42f, (p.y - .16f) / 3.77f));
                    for (int i = 0; i < paints.Length; i++)
                        if (paints[i].name == "Wine") paints[i] = Finish(paints[i], "drape", .16f, .18f);
                    break;
                case "02 | Conservatory timber and windows":
                    Paneling(mesh, paints);
                    break;
                case "07 | Scalloped velvet curtains":
                    // StageCurtains identifies the moving material by "Wine", and
                    // copies these rest-space coordinates as the pleats gather.
                    Map(mesh, p => new Vector2(.5f + p.x / 7.24f, (p.y - .47f) / 3.8f));
                    var fabric = mesh.uv;
                    var positions = mesh.vertices;
                    for (int i = 0; i < paints.Length; i++)
                    {
                        if (paints[i].name == "Wine") paints[i] = Finish(paints[i], "velvet", .17f, .39f);
                        if (paints[i].name != "Cranberry") continue;
                        paints[i] = Finish(paints[i], "drape", .16f, .20f);
                        foreach (int j in mesh.GetTriangles(i))
                        {
                            var p = positions[j];
                            fabric[j] = new Vector2(Mathf.Abs(p.x)/.50f, (p.y-.46f)/4.05f);
                        }
                    }
                    mesh.uv = fabric;
                    break;
                case "Cabaret proscenium and shell":
                    // The baked deck now draws all joints around the inlay.
                    // Retire the old straight strokes that crossed its centre.
                    for (int i = 0; i < paints.Length; i++)
                        if (paints[i].name == "Chestnut") mesh.SetTriangles(System.Array.Empty<int>(), i);
                    break;
                case "Cabaret woven aisle":
                    Map(mesh, p => new Vector2(.5f + p.x / .94f, (p.z + 7.31f) / 1.46f));
                    // The field, diamond and borders now form one seamless weave.
                    var field = System.Array.Find(paints, m => m.name == "Wine");
                    if (!field) return paints;
                    var strips = mesh.triangles;
                    mesh.subMeshCount = 1;
                    mesh.SetTriangles(strips, 0);
                    return new[] { Finish(field, "runner", .10f, .18f) };
                case "Cabaret pedestal table":
                    Map(mesh, p => new Vector2(.5f + p.x / 1.36f, .5f + p.z / 1.36f));
                    for (int i = 0; i < paints.Length; i++)
                        if (paints[i].name == "OakLight") paints[i] = Finish(paints[i], "table", .33f);
                    break;
                case "01 | Hearthstone floor":
                    Map(mesh, p => new Vector2(.5f + p.x / 15, .5f + p.z / 15));
                    for (int i = 0; i < paints.Length; i++)
                    {
                        if (paints[i].name == "Grout") continue;
                        Color tint = paints[i].color;
                        paints[i] = Finish(paints[i], "stone", .18f);
                        paints[i].color = tint * new Color(.73f, .68f, .77f);
                    }
                    break;
                case "06 | Cabaret stage":
                    // The deck takes the upper 896 rows. Each vertical face reuses
                    // the 64-row brass nosing strip at the foot of the same atlas.
                    var points = mesh.vertices;
                    var normals = mesh.normals;
                    var uv = new Vector2[points.Length];
                    for (int s = 0; s < mesh.subMeshCount; s++)
                    {
                        float top = paints[s].name == "OakLight" ? .47f : paints[s].name == "Oak" ? .30f : .15f;
                        foreach (int i in mesh.GetTriangles(s))
                        {
                            Vector3 p = points[i];
                            float v = Mathf.Abs(normals[i].y) > .5f
                                ? 64 + 896 * (p.z - 2.9f) / 4.5f
                                : p.y >= top - .001f ? 62 : 2;
                            uv[i] = new Vector2(.5f + p.x / 8, v / 960);
                        }
                    }
                    mesh.uv = uv;
                    var deck = Finish(paints[0], "deck", .17f, .15f);
                    for (int i = 0; i < paints.Length; i++) paints[i] = deck;
                    break;
            }
            return paints;
        }

        static void Map(Mesh mesh, System.Func<Vector3, Vector2> project)
        {
            mesh.uv = System.Array.ConvertAll(mesh.vertices, v => project(v));
        }
    }
}
