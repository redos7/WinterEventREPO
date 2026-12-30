using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // The garden and the clock share the same small mesh format, shaders and doorway.
        abstract class EnamelRoom
        {
            protected readonly Places room;
            protected readonly List<Object> made = new();
            protected readonly Dictionary<string, Mesh> parts = new();
            protected Transform root;
            protected Material bark, night, fire;
            protected EnamelRoom(Places owner) => room = owner;

            protected void ClearRoom()
            {
                Camera.onPreCull -= PlaceVeil;
                foreach (var o in made) if (o) Destroy(o);
                made.Clear(); parts.Clear(); root = null;
                veil = null; iris = 0; crossing = -100;
            }

            // Close over the picture and open
            // onto the new scene. A rejected request must always return the view.
            protected MeshRenderer veil;
            protected float iris, crossing = -100;
            protected void Transition()
            {
                bool closing = Time.unscaledTime - crossing < .54f;
                if (iris <= 0 && !closing) return;
                iris = Mathf.MoveTowards(iris, closing ? 1 : 0, Time.unscaledDeltaTime * (closing ? 6 : 1.24f));
                var eye = Camera.main;
                if (!eye || iris <= 0) { if (veil) veil.enabled = false; return; }
                if (!veil)
                {
                    var m = new Mesh { name = "Across the threshold",
                        vertices = new[] { new Vector3(-.5f,-.5f,0), new Vector3(.5f,-.5f,0), new Vector3(.5f,.5f,0), new Vector3(-.5f,.5f,0) },
                        triangles = new[] { 0,1,2,0,2,3 } };
                    made.Add(m);
                    var tr = Node(room.transform, "Across the threshold", Vector3.zero);
                    made.Add(tr.gameObject);
                    tr.gameObject.AddComponent<MeshFilter>().sharedMesh = m;
                    veil = tr.gameObject.AddComponent<MeshRenderer>();
                    veil.shadowCastingMode = ShadowCastingMode.Off;
                    veil.sharedMaterial = Paint("StillVeil", "Firelight");
                    veil.sharedMaterial.SetFloat("_Warm", 1);
                    Camera.onPreCull += PlaceVeil;
                }
                veil.sharedMaterial.SetFloat("_Amount", iris);
                veil.enabled = true;
            }

            // Camera aim and head bob settle after Tick, especially on the first frame across the door.
            void PlaceVeil(Camera eye)
            {
                if (!veil || !veil.enabled || eye != Camera.main) return;
                float depth = Mathf.Max(.13f, eye.nearClipPlane * 1.3f);
                float h = 2 * depth * Mathf.Tan(eye.fieldOfView * Mathf.Deg2Rad * .5f) * 1.12f;
                veil.transform.SetPositionAndRotation(eye.transform.position + eye.transform.forward * depth, eye.transform.rotation);
                veil.transform.localScale = new Vector3(h * eye.aspect, h, 1);
            }

            // One entry per material or moving part. No Mesh or GameObject work on the worker.
            protected sealed class Piece
            {
                internal string Name;
                internal Vector3[] P, N;
                internal Vector2[] UV, Wind;
                internal Color32[] C;
                internal int[] T;
            }
            protected static List<Piece> Unpack(string resource)
            {
                using var packed = new GZipStream(typeof(Places).Assembly.GetManifestResourceStream(resource) ?? throw new InvalidDataException(resource), CompressionMode.Decompress);
                using var buffer = new MemoryStream();
                packed.CopyTo(buffer); buffer.Position = 0;
                using var r = new BinaryReader(buffer);
                var pieces = new List<Piece>();
                int count = r.ReadInt32();
                for (int j = 0; j < count; j++)
                {
                    int len = r.ReadInt32(), n = r.ReadInt32(), t = r.ReadInt32();
                    string name = System.Text.Encoding.UTF8.GetString(r.ReadBytes(len));
                    var p = new Piece { Name = name, P = new Vector3[n], N = new Vector3[n], UV = new Vector2[n],
                        Wind = new Vector2[n], C = new Color32[n], T = new int[t] };
                    for (int i = 0; i < n; i++)
                    {
                        p.P[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                        p.N[i] = new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()) / 127;
                        int k = r.ReadByte();
                        p.C[i] = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
                        p.Wind[i] = new Vector2(r.ReadUInt16() * .001f, r.ReadByte() / 255f);
                        r.ReadByte();
                        p.UV[i] = name[0] == '*' ? new Vector2(k == 0 || k == 3 ? -1 : 1, k < 2 ? -1 : 1) : new Vector2(k / 255f, 0);
                    }
                    for (int i = 0; i < t; i++) p.T[i] = r.ReadInt32();
                    pieces.Add(p);
                }
                return pieces;
            }

            protected Material Paint(string shader, string name)
            {
                var surface = FestiveShaders.Find("StarlightCabaret/" + shader, null);
                if (!surface) throw new InvalidDataException(shader);
                var m = new Material(surface) { name = name };
                made.Add(m);
                return m;
            }
            protected Transform Node(Transform parent, string name, Vector3 position)
            {
                var o = new GameObject(name);
                o.transform.SetParent(parent, false); o.transform.localPosition = position;
                return o.transform;
            }
            protected Transform Put(string name, Transform parent, Vector3 at, Material paint = null)
            {
                var tr = Node(parent, name, at);
                tr.gameObject.AddComponent<MeshFilter>().sharedMesh = parts[name];
                var r = tr.gameObject.AddComponent<MeshRenderer>();
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                r.sharedMaterial = paint ? paint : name[0] == '*' ? fire : name[0] == '@' ? night : bark;
                return tr;
            }
            protected void Upload(Piece p)
            {
                var m = new Mesh { name = p.Name };
                if (p.P.Length > 65535) m.indexFormat = IndexFormat.UInt32;
                made.Add(m); parts[p.Name] = m;
                m.vertices = p.P; m.normals = p.N; m.colors32 = p.C; m.uv = p.UV; m.uv2 = p.Wind;
                m.triangles = p.T;
                var b = m.bounds;
                b.Expand(p.Name == "*Sun fire" ? 60 : p.Name[0] == '*' ? 2 : .36f); m.bounds = b;
                m.UploadMeshData(true);
            }
        }
    }
}
