using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // Authoring/room_detail.py fits the trim to the baked maps. One static mesh per room,
    // one submesh per finish. No new colliders, point lights or per-frame work.
    internal sealed class RoomDetail
    {
        readonly JObject data;
        readonly List<Object> owned;
        readonly Dictionary<string, Material> paints = new Dictionary<string, Material>();

        internal RoomDetail(List<Object> owned)
        {
            this.owned = owned;
            using var source = typeof(RoomDetail).Assembly.GetManifestResourceStream("RoomDetail.json");
            using var reader = new StreamReader(source);
            data = JObject.Parse(reader.ReadToEnd());
        }

        static Vector3 Triple(JToken values, int i) =>
            new Vector3((float)values[i], (float)values[i+1], (float)values[i+2]);

        // The plinth and pads are seven boxes in the baked scales room.
        // Only move the complete original rack, never part of a revised mesh.
        internal void FitRack(Mesh mesh)
        {
            var vertices = mesh.vertices;
            bool InRack(Vector3 p) => p.x > 193 && p.x < 198 && p.y > .24f && p.y < .60f && p.z > -29.65f && p.z < -29;
            int count = 0;
            foreach (var index in mesh.triangles) if (InRack(vertices[index])) count++;
            if (count != 7*36) return;
            float center = (float)data["rack"][0], scale = (float)data["rack"][1];
            for (int i = 0; i < vertices.Length; i++)
                if (InRack(vertices[i])) vertices[i].x = center + (vertices[i].x - 195.5f)*scale;
            mesh.vertices = vertices;
        }

        internal void Fit(Transform instance)
        {
            var fit = data["fit"][instance.name];
            if (fit == null) return;
            instance.localPosition += Triple(fit, 0);
            instance.localScale = Vector3.Scale(instance.localScale, Triple(fit, 3));
        }

        (int, float, float) EstateFinish(string paint)
        {
            var color = data["finishes"]?[paint];
            if (color == null) throw new InvalidDataException("Unknown room finish " + paint);
            return ((int)color[0], (float)color[1], (float)color[2]);
        }

        Material Finish(string paint)
        {
            if (paints.TryGetValue(paint, out var result)) return result;
            var (rgb, metal, emission) = paint switch
            {
                "wood"  => (0x633c2b, 0f, .045f),
                "iron"  => (0x353440, .35f, .04f),
                "gold"  => (0xd59b53, .45f, .08f),
                "honey" => (0xffc276, .05f, 1.45f),
                "ice"   => (0xb2e6ff, .05f, 1.3f),
                "jade"  => (0xaeffcc, .05f, 1.2f),
                "red"   => (0xff5234, .05f, .95f),
                _ => EstateFinish(paint)
            };
            Color tint = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            var mat = new Material(WardrobeModels.LitShader()) { name = "Room trim " + paint };
            owned.Add(mat);
            foreach (var p in new[] { "_BaseColor", "_Color" }) if (mat.HasProperty(p)) mat.SetColor(p, tint);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metal);
            foreach (var p in new[] { "_Smoothness", "_Glossiness" }) if (mat.HasProperty(p)) mat.SetFloat(p, .28f + metal*.5f);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", tint.linear * emission);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            return paints[paint] = mat;
        }

        internal IEnumerable<string> Build(Transform estate, Transform wing)
        {
            // The wing is hidden for cameras on the estate. Keep the estate's fixtures
            // with their buildings so that their supports stay visible from the yard.
            var parlours = new ParlourFinishes(owned);
            var onEstate = new HashSet<string>(data["estate"].ToObject<string[]>());
            foreach (var room in ((JObject)data["rooms"]).Properties())
            {
                var batch = new Batch();
                var ice = room.Name == "icehouse" ? estate.GetComponent<EstateLife>() : null;
                foreach (JArray part in room.Value)
                {
                    // The original brick hood and sun plaque share the room batch
                    // with the organ pipes. Only the clock recess replaces them.
                    if (room.Name == "hearth" && (float)part[1] is >= 10.12f and <= 12.18f &&
                        (float)part[2] > 2.1f && (float)part[3] is > -8.84f and < -8.22f) continue;
                    batch.Select(Finish((string)part[0]));
                    if (part.Count == 7) batch.Box(Triple(part, 1), Triple(part, 4));
                    else if (part.Count == 13)
                    {
                        var a = Triple(part, 1); var b = Triple(part, 4);
                        var c = Triple(part, 7); var d = Triple(part, 10);
                        batch.Panel(a, b, c, d);
                        if (ice && c == d) ice.IceFacet(a, b, c);
                    }
                    else batch.Rod(Triple(part, 1), Triple(part, 4), (float)part[7], (float)part[8], (int)part[9]);
                }
                var simple = onEstate.Contains(room.Name) && room.Name != "conservatory";
                var mesh = batch.Make("Detail • " + room.Name, simple ? parlours : null);
                owned.Add(mesh);
                var child = new GameObject(mesh.name);
                child.transform.SetParent(onEstate.Contains(room.Name) ? estate : wing, false);
                child.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = child.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = batch.Materials.ToArray();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                yield return room.Name;
            }
        }

        sealed class Batch
        {
            internal readonly List<Material> Materials = new List<Material>();
            readonly List<Vector3> points = new List<Vector3>();
            readonly List<List<int>> faces = new List<List<int>>();
            List<int> indices;

            internal void Select(Material finish)
            {
                int i = Materials.IndexOf(finish);
                if (i < 0)
                {
                    i = Materials.Count;
                    Materials.Add(finish);
                    faces.Add(new List<int>());
                }
                indices = faces[i];
            }

            // Each face has its own normals, keeping the metalwork's facets crisp.
            void Face(Vector3 a, Vector3 b, Vector3 c, Vector3? d = null)
            {
                int i = points.Count;
                points.Add(a); points.Add(b); points.Add(c);
                indices.Add(i); indices.Add(i+1); indices.Add(i+2);
                if (!d.HasValue) return;
                points.Add(d.Value);
                indices.Add(i); indices.Add(i+2); indices.Add(i+3);
            }

            // Thin fabric, cut paper and floor inlays. Separate faces for the
            // two normals. Repeating the last corner denotes a triangle.
            internal void Panel(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                if (c == d) { Face(a,b,c); Face(c,b,a); }
                else { Face(a,b,c,d); Face(d,c,b,a); }
            }

            internal void Box(Vector3 center, Vector3 size)
            {
                var x = Vector3.right * (size.x/2);
                var y = Vector3.up * (size.y/2);
                var z = Vector3.forward * (size.z/2);
                void Pair(Vector3 n, Vector3 u, Vector3 v)
                {
                    var a = center + n; var b = center - n;
                    Face(a-u-v, a+u-v, a+u+v, a-u+v);
                    Face(b-u-v, b-u+v, b+u+v, b+u-v);
                }
                Pair(x,y,z); Pair(y,z,x); Pair(z,x,y);
            }

            internal void Rod(Vector3 a, Vector3 b, float r, float s, int sides)
            {
                var axis = (b-a).normalized;
                var u = Vector3.Cross(axis, Mathf.Abs(axis.y) < .95f ? Vector3.up : Vector3.right).normalized;
                var v = Vector3.Cross(axis,u);
                var last = u;
                for (int i=1; i<=sides; ++i)
                {
                    float angle = 2*Mathf.PI*i/sides;
                    var next = i == sides ? u : u*Mathf.Cos(angle) + v*Mathf.Sin(angle);
                    Face(a+r*last, a+r*next, b+s*next, b+s*last);
                    Face(a, a+r*next, a+r*last);
                    Face(b, b+s*last, b+s*next);
                    last = next;
                }
            }

            internal Mesh Make(string name, ParlourFinishes finishes)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(points);
                mesh.subMeshCount = faces.Count;
                for (int i=0; i<faces.Count; ++i) mesh.SetTriangles(faces[i], i, false);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                finishes?.Dress(mesh, Materials);
                mesh.UploadMeshData(true);
                return mesh;
            }
        }
    }
}
