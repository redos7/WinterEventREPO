using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The fire place in the snowy courtyard between the main buildings (2.34.46): a ring of stones in two courses with a
    // bed of coals and a stack of burning logs, the snow melted round it, four logs hewn flat to sit on and a little pile
    // of firewood. The GLB has an older bowl and two thin logs there and may not change (its hash is the estate's
    // identity), so those triangles are taken out of the mesh as it is read. The two old logs are kept aside for a server
    // from before `court_logs`: there they stand, solid, and the new logs and their seats do not (VenueModel.ShowCourtLogs).
    // The flame, its light, sound and what the server knows of the fire stay where they were (FireWorld, fire.rs).
    internal static class CourtFire
    {
        internal const string OldYard = "18 | Snow court and lantern walks", Name = "Courtyard fire place";
        static readonly Vector3 At = new Vector3(-4.9f, 0, -18.3f);

        /// Takes the old fire out of the courtyard's mesh; returns its two logs as a mesh of their own (null: none found).
        internal static Mesh Cut(Mesh yard, Material[] paints, out Material[] logPaints)
        {
            var at = yard.vertices; var normals = yard.normals; var uv = yard.uv;
            var logs = new List<int[]>(); var used = new List<Material>();
            for (int slot = 0; slot < yard.subMeshCount && slot < paints.Length; slot++)
            {
                string paint = paints[slot] ? paints[slot].name : "";
                bool log = paint == "OakLight" || paint == "Chestnut";
                // (The bowl's stones have the paving's paint, and the paving comes near: only the bowl's own reach.)
                float reach = log ? 1.75f : paint == "Apron stone" || paint == "TileC" || paint == "Ink" || paint == "Ember skin" || paint == "Charred firewood" ? 1.15f : 0;
                if (reach == 0) continue;
                var all = yard.GetTriangles(slot); var keep = new List<int>(all.Length); var gone = new List<int>();
                for (int k = 0; k < all.Length; k += 3)
                {
                    var middle = (at[all[k]] + at[all[k + 1]] + at[all[k + 2]]) / 3 - At;
                    bool old = middle.y < .8f && middle.x * middle.x + middle.z * middle.z < reach * reach;
                    var to = old ? gone : keep; to.Add(all[k]); to.Add(all[k + 1]); to.Add(all[k + 2]);
                }
                if (gone.Count == 0) continue;
                yard.SetTriangles(keep, slot, false);
                if (log) { logs.Add(gone.ToArray()); used.Add(paints[slot]); }
            }
            logPaints = used.ToArray();
            if (logs.Count == 0) return null;
            var place = new Dictionary<int, int>(); var v = new List<Vector3>(); var n = new List<Vector3>(); var u = new List<Vector2>();
            foreach (var part in logs)
                for (int k = 0; k < part.Length; k++)
                {
                    if (!place.TryGetValue(part[k], out int to))
                    {
                        place[part[k]] = to = v.Count; v.Add(at[part[k]]); n.Add(normals[part[k]]); u.Add(uv.Length > 0 ? uv[part[k]] : Vector2.zero);
                    }
                    part[k] = to;
                }
            var mesh = new Mesh { name = "Old fireside logs", subMeshCount = logs.Count };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, u);
            for (int k = 0; k < logs.Count; k++) mesh.SetTriangles(logs[k], k);
            mesh.RecalculateBounds(); return mesh;
        }

        /// The fire place, a part a step.
        internal static IEnumerator Build(VenueModel hall, List<UnityEngine.Object> owned)
        {
            var yard = hall.Root.transform.Find(OldYard); var like = yard ? yard.GetComponent<MeshRenderer>() : null;
            if (!like) yield break;
            Material Paint(string name) => hall.Paints.First(m => m && m.name == name);
            var bark = BonfireArt.Finish(BonfireArt.Bark, owned); yield return null;
            var end = BonfireArt.Finish(BonfireArt.End, owned); yield return null;
            var stone = BonfireArt.Finish(BonfireArt.Stone, owned); yield return null;
            var coal = BonfireArt.Finish(BonfireArt.Coal, owned); yield return null;
            // The same bark where nothing burns.
            var cold = new Material(bark) { name = "Pine bark" }; owned.Add(cold);
            if (cold.HasProperty("_EmissionColor")) cold.SetColor("_EmissionColor", Color.black);

            var fire = new BonfireArt.Lathe(3); // stone, coal, bark
            Ring(fire); yield return null;
            var hearth = Show(hall.Root.transform, Name, fire.Bake("Courtyard fire place"), like, owned, stone, coal, bark);
            Slush(hearth.transform, owned);
            FireWorld.CourtFuel(hearth.GetComponent<Renderer>());
            yield return null;

            var wood = new BonfireArt.Lathe(3); // bark, cut wood, snow
            foreach (var seat in hall.CourtSeats) Log(wood, seat.at - Vector3.up * seat.at.y, seat.face, seat.index);
            if (hall.CourtWood is Vector4 pile) Pile(wood, new Vector3(pile.x, 0, pile.z), pile.w);
            yield return null;
            hall.CourtNew.Add(Show(hall.Root.transform, "Courtyard logs", wood.Bake("Courtyard logs"), like, owned, cold, end, Paint("Fresh snow")));
        }

        static GameObject Show(Transform root, string name, Mesh mesh, MeshRenderer like, List<UnityEngine.Object> owned, params Material[] paints)
        {
            owned.Add(mesh); var go = new GameObject(name); go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = paints;
            r.lightProbeUsage = like.lightProbeUsage; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            var block = new MaterialPropertyBlock(); like.GetPropertyBlock(block); if (!block.isEmpty) r.SetPropertyBlock(block);
            // Its shadow is one mesh of one paint: drawn once into each cascade instead of once a paint.
            r.shadowCastingMode = ShadowCastingMode.Off;
            var dark = UnityEngine.Object.Instantiate(mesh); dark.name = mesh.name + " shadow"; owned.Add(dark);
            var all = mesh.triangles; dark.subMeshCount = 1; dark.SetTriangles(all, 0);
            var shade = new GameObject(name + " shadow"); shade.transform.SetParent(go.transform, false); shade.AddComponent<MeshFilter>().sharedMesh = dark;
            var cast = shade.AddComponent<MeshRenderer>(); cast.sharedMaterial = like.sharedMaterials[0]; cast.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            cast.lightProbeUsage = LightProbeUsage.Off; cast.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        // A steady scatter: every client builds the same fire place.
        static float Chance(int seed) => Mathf.Repeat(Mathf.Sin(seed * 12.9898f) * 43758.547f, 1);

        static void Ring(BonfireArt.Lathe kit)
        {
            const int Stone = 0, Coal = 1, Bark = 2;
            // Two courses, the upper stones over the lower ones' joints and a hand further in.
            for (int course = 0; course < 2; course++)
                for (int i = 0; i < 13; i++)
                {
                    int seed = course * 40 + i; float turn = (i + course * .5f) * 360f / 13 + (Chance(seed) - .5f) * 4;
                    var q = Quaternion.Euler(0, turn, 0) * Quaternion.Euler((Chance(seed + 9) - .5f) * 7, (Chance(seed + 5) - .5f) * 12, (Chance(seed + 7) - .5f) * 7);
                    float out_ = course == 0 ? .81f : .785f, tall = (course == 0 ? .255f : .20f) + .035f * Chance(seed + 3);
                    var middle = At + Quaternion.Euler(0, turn, 0) * new Vector3(0, course * .232f, out_);
                    kit.Shell(Stone, middle, q, new Vector3((course == 0 ? .212f : .198f) - .012f * Chance(seed + 1), tall, .145f + .02f * Chance(seed + 2)), 9, .07f,
                        (-.06f, .84f), (.14f, 1), (.72f, .96f), (.94f, .74f), (1.03f, 0));
                }
            // Behind the joints, and under the coals.
            kit.Shell(Stone, At, Quaternion.identity, new Vector3(.70f, .37f, .70f), 18, .01f, (0, 1), (1, .97f), (1.01f, 0));
            for (int i = 0; i < 34; i++)
            {
                var q = Quaternion.Euler(0, 137.5f * i, 0); float far = .098f * Mathf.Sqrt(i);
                kit.Shell(Coal, At + q * Vector3.forward * far + Vector3.up * (.345f + .055f * (1 - far / .57f)), q, new Vector3(.095f, .10f, .085f), 7, .18f, (0, .82f), (.64f, 1), (1, 0));
            }
            // Two logs lie across the coals and four lean together over them.
            for (int i = 0; i < 2; i++)
                Stick(kit, Bark, Bark, At + Quaternion.Euler(0, 34 + i * 94, 0) * new Vector3(.10f, .475f + i * .10f, -.47f), At + Quaternion.Euler(0, 34 + i * 94, 0) * new Vector3(.05f, .49f + i * .10f, .47f), .072f);
            for (int i = 0; i < 4; i++)
            {
                var q = Quaternion.Euler(0, 12 + i * 90 + 11 * Chance(i + 70), 0);
                Stick(kit, Bark, Bark, At + q * new Vector3(.05f, .43f, .50f), At + q * new Vector3(-.05f, .93f + .05f * Chance(i + 80), -.03f), .058f + .008f * Chance(i + 90));
            }
        }

        static void Stick(BonfireArt.Lathe kit, int bark, int end, Vector3 from, Vector3 to, float thick)
        {
            var along = to - from; var q = Quaternion.FromToRotation(Vector3.up, along); var size = new Vector3(thick, along.magnitude, thick);
            kit.Shell(bark, from, q, size, 9, .05f, (0, .92f), (.05f, 1), (.5f, .95f), (.95f, 1), (1, .92f));
            kit.Shell(end, true, from, q, size, 9, 0, (1, .92f), (1.002f, 0));
            kit.Shell(end, true, to, q * Quaternion.Euler(180, 0, 0), size, 9, 0, (1, .92f), (1.002f, 0));
        }

        /// A log to sit on: along local x, its face hewn flat .46 m up; snow lies on it but where one sits.
        static void Log(BonfireArt.Lathe kit, Vector3 middle, float face, int seed)
        {
            const int Bark = 0, Wood = 1, Snow = 2; const int Sides = 16; const float Half = .65f, Deep = .262f, Top = .44f, Low = -.03f;
            var q = Quaternion.Euler(0, face, 0);
            Vector3 Rim(float x, int k)
            {
                float a = k * 2 * Mathf.PI / Sides, swell = 1 + .035f * Mathf.Sin(x * 4 + seed) + .03f * Mathf.Sin(3 * a + seed * 2.1f);
                return new Vector3(x, Mathf.Min(Top, .235f + (Low - .235f) * -Mathf.Sin(a) * swell * (Mathf.Sin(a) > 0 ? 1.12f : 1)), Mathf.Cos(a) * Deep * swell);
            }
            float[] rows = { -Half, -Half * .93f, -.22f, .24f, Half * .93f, Half };
            for (int j = 0; j + 1 < rows.Length; j++)
                for (int k = 0; k < Sides; k++)
                {
                    Vector3 a = Rim(rows[j], k), b = Rim(rows[j], k + 1), c = Rim(rows[j + 1], k + 1), d = Rim(rows[j + 1], k);
                    bool flat = a.y >= Top - .001f && b.y >= Top - .001f && c.y >= Top - .001f && d.y >= Top - .001f;
                    if (flat) kit.Quad(Wood, middle, q, a, b, c, d, new Vector2(.5f + a.z, .2f + .3f * a.x), new Vector2(.5f + b.z, .2f + .3f * b.x), new Vector2(.5f + c.z, .2f + .3f * c.x), new Vector2(.5f + d.z, .2f + .3f * d.x), Vector3.up);
                    else
                    {
                        Vector3 outward = (a + b + c + d) / 4; outward = new Vector3(0, outward.y - .22f, outward.z);
                        kit.Quad(Bark, middle, q, a, b, c, d, new Vector2(k / 8f, rows[j]), new Vector2((k + 1) / 8f, rows[j]), new Vector2((k + 1) / 8f, rows[j + 1]), new Vector2(k / 8f, rows[j + 1]), outward);
                    }
                }
            foreach (float x in new[] { -Half, Half })
                for (int k = 0; k < Sides; k++)
                {
                    Vector3 hub = new Vector3(x * 1.004f, .22f, 0), a = Rim(x, k), b = Rim(x, k + 1);
                    Vector2 Ends(Vector3 p) => new Vector2(.5f + p.z * 1.7f, .5f + (p.y - .22f) * 1.7f);
                    kit.Tri(Wood, middle, q, hub, a, b, Ends(hub), Ends(a), Ends(b), Vector3.right * x);
                }
            // Knots where a branch was.
            float side = Chance(seed) > .5f ? 1 : -1;
            kit.Shell(Bark, middle + q * new Vector3(.36f * side, .25f, -.22f), q * Quaternion.Euler(-68, 0, 8), new Vector3(.055f, .13f, .055f), 8, .06f, (0, 1.25f), (.4f, 1), (1, .9f));
            kit.Shell(Wood, true, middle + q * new Vector3(.36f * side, .25f, -.22f), q * Quaternion.Euler(-68, 0, 8), new Vector3(.055f, .13f, .055f), 8, 0, (1, .9f), (1.01f, 0));
            // Snow left along the back and at the ends, brushed off the middle.
            Drift(kit, Snow, middle + q * new Vector3(-.50f, Top - .008f, -.02f), q * Quaternion.Euler(0, 12, 0), .135f, .034f, .17f);
            Drift(kit, Snow, middle + q * new Vector3(.53f, Top - .008f, .015f), q * Quaternion.Euler(0, -9, 0), .105f, .028f, .16f);
            Drift(kit, Snow, middle + q * new Vector3(-.24f * side, Top - .012f, -.145f), q, .20f, .024f, .05f);
            // And drifted against its foot, away from the fire.
            Drift(kit, Snow, middle + q * new Vector3(.12f * side, -.02f, -.27f), q, .56f, .10f, .16f);
        }
        static void Drift(BonfireArt.Lathe kit, int snow, Vector3 at, Quaternion turn, float along, float tall, float deep) =>
            kit.Shell(snow, at, turn, new Vector3(along, tall, deep), 12, .10f, (0, 1), (.55f, .86f), (.9f, .5f), (1, 0));

        /// A dozen split logs in three rows, their ends to the walk.
        static void Pile(BonfireArt.Lathe kit, Vector3 middle, float turn)
        {
            const int Bark = 0, Wood = 1, Snow = 2; var q = Quaternion.Euler(0, turn, 0);
            for (int row = 0, seed = 200; row < 3; row++)
                for (int i = 0; i < 5 - row; i++, seed++)
                {
                    float x = (i - (4 - row) * .5f) * .168f, y = .072f + row * .131f, slip = (Chance(seed) - .5f) * .06f;
                    Stick(kit, Bark, Wood, middle + q * new Vector3(x, y, -.225f + slip), middle + q * new Vector3(x, y, .225f + slip), .074f + .009f * Chance(seed + 50));
                }
            for (int i = 0; i < 3; i++)
                Drift(kit, Snow, middle + q * new Vector3((i - 1) * .168f, .405f, .02f - .05f * i), q, .062f, .032f, .15f);
            Drift(kit, Snow, middle + q * new Vector3(0, -.02f, -.21f), q, .5f, .07f, .12f);
        }

        // The snow melted and trodden round it: the glade fire's own look, on the courtyard's flat floor. (FireFx lays its
        // ring on the lowest ground it finds, and here there is a cellar under the snow.)
        static void Slush(Transform parent, List<UnityEngine.Object> owned)
        {
            if (!FireFx.Supported) return;
            // (The shader's bare earth ends at two fifths of the way out: past the stones, short of the logs.)
            const float reach = 2.9f; const int rings = 7, sectors = 28;
            var v = new List<Vector3> { Vector3.zero }; var uv = new List<Vector2> { new Vector2(.5f, .5f) }; var tri = new List<int>();
            for (int k = 1; k <= rings; k++) for (int j = 0; j < sectors; j++)
            {
                float a = j * Mathf.PI * 2 / sectors, d = reach * k / rings; var p = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                v.Add(p); uv.Add(new Vector2(.5f + .5f * p.x / reach, .5f + .5f * p.z / reach));
            }
            for (int j = 0; j < sectors; j++) { tri.Add(0); tri.Add(1 + (j + 1) % sectors); tri.Add(1 + j); }
            for (int k = 1; k < rings; k++) for (int j = 0; j < sectors; j++)
            {
                int a = 1 + (k - 1) * sectors + j, b = 1 + (k - 1) * sectors + (j + 1) % sectors, c = a + sectors, d = b + sectors;
                tri.AddRange(new[] { a, b, c, b, d, c });
            }
            var mesh = new Mesh { name = "Courtyard melt" }; mesh.SetVertices(v); mesh.SetUVs(0, uv);
            mesh.SetUVs(1, Enumerable.Repeat(new Vector4(5.48f, 0, 0, 0), v.Count).ToList());
            mesh.colors32 = Enumerable.Repeat(new Color32(255, 255, 255, 255), v.Count).ToArray(); mesh.SetTriangles(tri, 0); mesh.RecalculateBounds(); owned.Add(mesh);
            var go = new GameObject("Courtyard melt"); go.transform.SetParent(parent, false); go.transform.localPosition = At + Vector3.up * .013f;
            go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = FireKit.Ring;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            SnowPrints.Melt(go.transform.position, 1.55f);
        }
    }
}
