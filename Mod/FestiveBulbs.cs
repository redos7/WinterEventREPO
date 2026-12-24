using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Rendering;
namespace StarlightCabaret
{
    // The garlands' bulbs as solid things (2.34.74). Until then every shape painted "Filament" was drawn as a bulb, a flat picture
    // turned to the eye and as long as a forearm: a lantern's one glass became a heap of four, a coach's gilt stars a row of pears.
    //
    // What is a bulb is now read from the shapes themselves (Study): a small closed body, one of four or more alike that hang one
    // after another at the same step. Those are taken out of the map's mesh with the cap over them, and a turned bulb is hung from
    // the wire in their place: a brass cap and coloured glass with a light in it (BulbShader). The rest is a lamp's glass, which
    // keeps its own shape and gets one soft glow, or a trim, which gets a fainter one.
    internal sealed partial class FestiveLights
    {
        /// One body of a part's mesh, in the mesh's own metres. `Hook`: from its middle up to its cap, `Lead`: from there on to the wire. `Old`: how many lamps it
        /// counted for when the light the garlands give the hall was set (Pools).
        sealed class Piece { internal Vector3 Centre, Half; internal int Triangles, Paint, Old; internal bool Bulb; internal float Hook, Lead; internal int[] Corners; }
        // The coaches share their meshes, and a mesh is read and thinned once.
        static readonly ConditionalWeakTable<Mesh, List<Piece>> studied = new ConditionalWeakTable<Mesh, List<Piece>>();
        static bool Lit(Material m) => m && (m.name.StartsWith("Filament ", StringComparison.Ordinal) || m.name.StartsWith("Tree lamp ", StringComparison.Ordinal));

        /// Reads the bodies painted as lamps in `mesh`; with `take`, the bulbs among them leave it.
        static IEnumerator Study(Mesh mesh, Material[] paints, bool take)
        {
            var bodies = new List<Piece>(); var points = mesh.vertices; int work = 0; int parts = Mathf.Min(paints.Length, mesh.subMeshCount);
            var faces = new int[parts][]; var ofLamp = new bool[points.Length];
            for (int s = 0; s < parts; s++)
            {
                if (!Lit(paints[s])) continue;
                var tri = faces[s] = mesh.GetTriangles(s); var id = new Dictionary<Vector3Int, int>(tri.Length / 4); var up = new List<int>(); var corner = new int[tri.Length];
                int Root(int a) { while (up[a] != a) a = up[a] = up[up[a]]; return a; }
                for (int i = 0; i < tri.Length; i++)
                {
                    var p = points[tri[i]]; ofLamp[tri[i]] = true; var key = new Vector3Int(Mathf.RoundToInt(p.x * 2000), Mathf.RoundToInt(p.y * 2000), Mathf.RoundToInt(p.z * 2000));
                    if (!id.TryGetValue(key, out int at)) { id[key] = at = up.Count; up.Add(at); }
                    corner[i] = at; if (i % 3 != 0) up[Root(at)] = Root(corner[i - 1]);
                    if (++work % 5000 == 0) yield return null;
                }
                var of = new Dictionary<int, int>(); var low = new List<Vector3>(); var high = new List<Vector3>(); var own = new List<List<int>>();
                for (int i = 0; i < tri.Length; i++)
                {
                    int r = Root(corner[i]); var p = points[tri[i]];
                    if (!of.TryGetValue(r, out int b)) { of[r] = b = low.Count; low.Add(p); high.Add(p); own.Add(new List<int>()); }
                    low[b] = Vector3.Min(low[b], p); high[b] = Vector3.Max(high[b], p); own[b].Add(tri[i]);
                    if (++work % 5000 == 0) yield return null;
                }
                for (int b = 0; b < low.Count; b++) bodies.Add(new Piece { Centre = (low[b] + high[b]) / 2, Half = (high[b] - low[b]) / 2, Triangles = own[b].Count / 3, Paint = s, Corners = own[b].ToArray() });
                yield return null;
            }
            // The fir's string stays with the fir: the part that holds its star.
            bool fir = bodies.Any(b => b.Half.y > .2f && paints[b.Paint].name[0] == 'T');
            var small = fir ? new List<Piece>() : bodies.Where(b => { float least = Mathf.Min(b.Half.x, Mathf.Min(b.Half.y, b.Half.z)), most = Mathf.Max(b.Half.x, Mathf.Max(b.Half.y, b.Half.z)); return least > .028f && most < .075f && most < least * 1.9f; }).ToList();
            // Threaded: from each to every other within three quarters of a metre; four and more on one thread are a garland.
            var free = new HashSet<Piece>(small); var thread = new List<Piece>();
            foreach (var first in small)
            {
                if (!free.Remove(first)) continue;
                thread.Clear(); thread.Add(first);
                for (int k = 0; k < thread.Count; k++) foreach (var next in small) if (free.Contains(next) && (next.Centre - thread[k].Centre).sqrMagnitude < .75f * .75f && Mathf.Abs(next.Half.y - first.Half.y) < .012f) { free.Remove(next); thread.Add(next); }
                if (thread.Count >= 4) foreach (var b in thread) b.Bulb = true;
                yield return null;
            }
            var bulbs = bodies.Where(b => b.Bulb).ToList();
            if (bulbs.Count > 0)
            {
                // Where each hangs from: the wire over it, or the bronze cap the map gave it, which goes too.
                const float cell = .16f; var grid = new Dictionary<Vector3Int, List<Piece>>();
                Vector3Int Cell(Vector3 p) => new Vector3Int(Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.y / cell), Mathf.FloorToInt(p.z / cell));
                foreach (var b in bulbs) for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++) { var k = Cell(b.Centre) + new Vector3Int(x, y, z); if (!grid.TryGetValue(k, out var list)) grid[k] = list = new List<Piece>(1); list.Add(b); }
                var cap = new int[points.Length]; var wire = new Dictionary<Piece, float>(); var capped = new HashSet<Piece>();
                for (int v = 0; v < points.Length; v++)
                {
                    if (++work % 9000 == 0) yield return null;
                    if (ofLamp[v] || !grid.TryGetValue(Cell(points[v]), out var near)) continue;
                    foreach (var b in near)
                    {
                        var d = points[v] - b.Centre; float aside = d.x * d.x + d.z * d.z; if (d.y < -.02f || d.y > .13f || aside > .04f * .04f) continue;
                        if (d.y > .02f && d.y < .105f && aside < .033f * .033f) cap[v] = bulbs.IndexOf(b) + 1;
                        if (!wire.TryGetValue(b, out float over) || d.y > over) wire[b] = d.y;
                    }
                }
                for (int s = 0; s < parts; s++)
                {
                    if (!paints[s] || paints[s].name != "Bronze") continue;
                    var tri = mesh.GetTriangles(s); var left = new List<int>(tri.Length);
                    for (int i = 0; i + 2 < tri.Length; i += 3)
                    {
                        int c = cap[tri[i]]; if (c > 0 && cap[tri[i + 1]] == c && cap[tri[i + 2]] == c) { capped.Add(bulbs[c - 1]); continue; }
                        left.Add(tri[i]); left.Add(tri[i + 1]); left.Add(tri[i + 2]);
                        if (++work % 9000 == 0) yield return null;
                    }
                    if (take && left.Count < tri.Length) { yield return null; mesh.SetTriangles(left, s, false); yield return null; }
                }
                // A bulb the map hung under a swag on a long cap hangs as low as it did, clear of the greenery, on a lead of that length.
                foreach (var b in bulbs) if (capped.Contains(b)) { b.Hook = .016f; b.Lead = .083f; } else b.Hook = wire.TryGetValue(b, out float over) ? Mathf.Clamp(over - .012f, .004f, .09f) : .045f;
                // How many lamps each was before, by the finder the hall's light was balanced with.
                foreach (int s in bulbs.Select(b => b.Paint).Distinct().ToArray())
                {
                    int seen = 0;
                    foreach (var (centre, _) in Bulbs(points, faces[s])) { Piece best = null; float d = .12f * .12f; foreach (var b in bulbs) if (b.Paint == s && (b.Centre - centre).sqrMagnitude < d) { d = (b.Centre - centre).sqrMagnitude; best = b; } if (best != null) best.Old++; if (++seen % 12 == 0) yield return null; }
                    if (!take) continue;
                    var left = new List<int>(); foreach (var b in bodies) if (b.Paint == s && !b.Bulb) left.AddRange(b.Corners);
                    mesh.SetTriangles(left, s, false); yield return null;
                }
            }
            foreach (var b in bodies) b.Corners = null;
            studied.Remove(mesh); studied.Add(mesh, bodies);
        }

        // ---- the solid bulbs: one mesh for every part they hang from
        const int LevelsWide = 64;
        Material solid; Texture2D levels; byte[] level = Array.Empty<byte>(); bool levelsNew;
        MeshRenderer[] shells = Array.Empty<MeshRenderer>(); Renderer[] shellOf = Array.Empty<Renderer>();
        Vector3[] axes = Array.Empty<Vector3>();
        static Shader BulbShader => FestiveShaders.Find("StarlightCabaret/Bulb", null);
        /// Half the height of the sprite a bulb fills, by how far it is: 7.5 cm of brass and glass near by; from two
        /// metres it keeps the angle it is seen under, up to what a garland's lamp was before, and from there as it always was.
        static float Half(float own, float far) => Mathf.Max(Mathf.Min(Mathf.Max(.0436f, .021f * far), own), .0072f * far);
        const float SpriteFrom = 9.6f, SpriteFull = 13f;

        // Down the bulb: how far (in its lengths), how wide, what of. The same outline as the sprite's picture.
        static readonly (float t, float r, float of)[] Turn =
        {
            (-.10f, .035f, 0), (.02f, .035f, 0),
            (0, .06f, 1), (.022f, .134f, 1), (.221f, .134f, 1),
            (.205f, .112f, 2), (.31f, .172f, 2), (.42f, .262f, 2), (.53f, .328f, 2), (.651f, .349f, 2), (.79f, .320f, 2), (.91f, .234f, 2), (.975f, .125f, 2), (1f, 0, 2),
        };
        IEnumerator Shells()
        {
            var bulbs = Enumerable.Range(0, lamps.Length).Where(i => lamps[i].Kind == Kind.String).ToArray(); if (bulbs.Length == 0) yield break;
            for (int n = 0; n < bulbs.Length; n++) lamps[bulbs[n]].Bulb = n;
            int tall = (bulbs.Length + LevelsWide - 1) / LevelsWide; level = new byte[LevelsWide * tall];
            levels = new Texture2D(LevelsWide, tall, TextureFormat.R8, false, true) { name = "Garland levels", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp }; owned.Add(levels); levels.SetPixelData(level, 0); levels.Apply(false);
            solid.SetTexture("_Levels", levels);
            const int sides = 8; int rings = Turn.Length; var drawn = new List<MeshRenderer>(); var source = new List<Renderer>(); var faces = new List<int>();
            for (int r = 0; r + 1 < rings; r++)
            {
                if (Turn[r].of != Turn[r + 1].of) continue;
                for (int k = 0; k < sides; k++) { int a = r * sides + k, b = r * sides + (k + 1) % sides; faces.Add(a); faces.Add(b); faces.Add(b + sides); if (Turn[r + 1].r > 0) { faces.Add(a); faces.Add(b + sides); faces.Add(a + sides); } }
            }
            foreach (var part in bulbs.GroupBy(i => lamps[i].Parent))
            {
                var mine = part.ToArray(); int each = rings * sides, total = mine.Length * each;
                var at = new Vector3[total]; var normal = new Vector3[total]; var axis = new Vector4[total]; var tint = new Color32[total]; var own = new Vector3[total]; var offset = new Vector3[total]; var tri = new int[mine.Length * faces.Count]; var bounds = new Bounds();
                for (int m = 0; m < mine.Length; m++)
                {
                    var lamp = lamps[mine[m]]; var hang = lamp.Local + lamp.Hook; var down = lamp.Axis; var turned = Quaternion.AngleAxis(lamp.Seed * 57, down) * Quaternion.FromToRotation(Vector3.down, down);
                    if (m == 0) bounds = new Bounds(hang, Vector3.zero); else bounds.Encapsulate(hang);
                    for (int r = 0; r < rings; r++)
                    {
                        // The slope of the outline, for a round shading.
                        var (t, wide, of) = Turn[r]; int before = r > 0 && Turn[r - 1].of == of ? r - 1 : r, after = r + 1 < rings && Turn[r + 1].of == of ? r + 1 : r;
                        float run = Turn[after].t - Turn[before].t, rise = Turn[after].r - Turn[before].r; if (r == rings - 1) { run = 0; rise = -1; }
                        for (int k = 0; k < sides; k++)
                        {
                            float a = k * Mathf.PI * 2 / sides, c = Mathf.Cos(a), s = Mathf.Sin(a); int v = (m * rings + r) * sides + k;
                            at[v] = hang; offset[v] = turned * new Vector3(c * wide, r == 0 ? -t + lamp.Lead / .075f : -t, s * wide); normal[v] = turned * new Vector3(c * run, rise, s * run).normalized;
                            axis[v] = new Vector4(down.x, down.y, down.z, of); tint[v] = lamp.Tint; own[v] = new Vector3(lamp.Bulb, t, lamp.Size);
                        }
                    }
                    for (int f = 0; f < faces.Count; f++) tri[m * faces.Count + f] = m * each + faces[f];
                    if (m % 12 == 11) yield return null;
                }
                // Far off a bulb stands larger than it is: room for that.
                bounds.Expand(3.6f);
                var shape = new Mesh { name = "Garland bulbs", indexFormat = total > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; owned.Add(shape);
                shape.vertices = at; shape.normals = normal; shape.tangents = axis; shape.colors32 = tint; shape.SetUVs(0, own); shape.SetUVs(1, offset); shape.SetTriangles(tri, 0, false); shape.bounds = bounds; shape.UploadMeshData(true);
                var go = new GameObject("Garland bulbs"); go.transform.SetParent(part.Key, false); go.layer = part.Key.gameObject.layer; go.AddComponent<MeshFilter>().sharedMesh = shape;
                var shell = go.AddComponent<MeshRenderer>(); shell.sharedMaterial = solid; shell.shadowCastingMode = ShadowCastingMode.Off; shell.receiveShadows = false; shell.lightProbeUsage = LightProbeUsage.Off; shell.reflectionProbeUsage = ReflectionProbeUsage.Off;
                drawn.Add(shell); source.Add(part.Key.GetComponent<Renderer>());
                yield return null;
            }
            shells = drawn.ToArray(); shellOf = source.ToArray();
        }
        /// Shown exactly when the part they hang from is.
        void ShowShells()
        {
            for (int k = 0; k < shells.Length; k++)
            {
                var shell = shells[k]; var part = shellOf[k]; if (!shell || !part) continue;
                if (shell.enabled != part.enabled) shell.enabled = part.enabled;
                if (shell.forceRenderingOff != part.forceRenderingOff) shell.forceRenderingOff = part.forceRenderingOff;
            }
        }
        void SendLevels() { if (!levelsNew || !levels) return; levelsNew = false; levels.SetPixelData(level, 0); levels.Apply(false); }

        /// How a bulb hangs: from its wire, square to it as far as its weight lets it, none quite like the next. All in venue metres.
        static Vector3 Hang(Vector3 along, int place)
        {
            var down = Vector3.down;
            if (along.sqrMagnitude > .0001f) { along.Normalize(); var square = Vector3.down - along * Vector3.Dot(Vector3.down, along); if (square.sqrMagnitude > .2f) down = Vector3.Lerp(down, square.normalized, .7f); }
            float a = place * 2.4f, sway = .05f + .05f * ((place * 7) % 5) / 4f; return (down + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * sway).normalized;
        }

        /// The glow of a lamp that is no bulb of a garland: from the middle of its glass, the size of its glass.
        void Glasses(List<Lamp> found, List<(Transform part, Piece body, Color tint)> rest)
        {
            var lanterns = found.Where(l => l.Kind == Kind.Lantern).Select(l => l.Parent.TransformPoint(l.Local)).ToArray(); int made = 0;
            foreach (var (part, body, tint) in rest)
            {
                float most = Mathf.Max(body.Half.x, Mathf.Max(body.Half.y, body.Half.z)), least = Mathf.Min(body.Half.x, Mathf.Min(body.Half.y, body.Half.z));
                if (body.Triangles < 8 || most < .06f || most > .2f) continue;   // sparkles, window panes, rails
                var at = part.TransformPoint(body.Centre); bool trim = least < .01f;
                if (lanterns.Any(l => (l - at).sqrMagnitude < .45f * .45f)) continue;   // it has its lantern's glow already
                found.Add(new Lamp { Parent = part, Local = body.Centre, Tint = Color.Lerp(tint, Color.white, .12f), Size = trim ? most * 1.5f : Mathf.Clamp(most * 3.1f, .2f, .42f), Order = trim ? .42f : 1, Circuit = (byte)(trim ? 1 : 0), Seed = found.Count * .77f, Kind = Kind.Glass }); made++;
            }
            Debug.Log("[Starlight Cabaret] Lamp glasses: " + made + " of " + rest.Count + " shapes that are no garland glow on their own");
        }
    }
}
