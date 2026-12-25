using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // One of the two who live in the mine: a skin and its joints from a PRC1 file (Authoring/prison/export_characters.py).
    // Joints are unturned at rest, facing +z, the feet at the origin; every frame sets its turns anew.
    internal sealed class PrisonFigure
    {
        internal readonly Transform Root;
        readonly Dictionary<string, Transform> joints = new Dictionary<string, Transform>();
        readonly Dictionary<string, Vector3> rest = new Dictionary<string, Vector3>();

        internal sealed class Read
        {
            internal WorkerTexture.Prepared Picture;
            internal byte[] Jpeg;
            internal string[] Names;
            internal int[] Parents;
            internal Vector3[] At, Points, Normals;
            internal Vector2[] Uv;
            internal BoneWeight[] Weights;
            internal ushort[] Faces;
        }

        /// No Unity objects: for a worker.
        internal static Read Parse(string resource)
        {
            using var file = typeof(PrisonFigure).Assembly.GetManifestResourceStream(resource) ?? throw new InvalidDataException("Missing " + resource);
            using var r = new BinaryReader(file);
            if (r.ReadUInt32() != 0x31435250) throw new InvalidDataException("Invalid PRC1 file " + resource);
            int jpeg = r.ReadInt32(), vertices = r.ReadInt32(), indices = r.ReadInt32(), bones = r.ReadInt32();
            Vector3 Triple() => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            var d = new Read
            {
                Jpeg = r.ReadBytes(jpeg), Names = new string[bones], Parents = new int[bones], At = new Vector3[bones], Points = new Vector3[vertices],
                Normals = new Vector3[vertices], Uv = new Vector2[vertices], Weights = new BoneWeight[vertices], Faces = new ushort[indices]
            };
            for (int i = 0; i < bones; i++)
            {
                d.Names[i] = Encoding.ASCII.GetString(r.ReadBytes(r.ReadByte()));
                d.Parents[i] = r.ReadInt32();
                d.At[i] = Triple();
            }
            for (int i = 0; i < vertices; i++)
            {
                d.Points[i] = Triple();
                d.Normals[i] = new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()).normalized; r.ReadSByte();
                d.Uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                d.Weights[i] = new BoneWeight
                {
                    boneIndex0 = r.ReadByte(), boneIndex1 = r.ReadByte(), boneIndex2 = r.ReadByte(), boneIndex3 = r.ReadByte(),
                    weight0 = r.ReadByte() / 255f, weight1 = r.ReadByte() / 255f, weight2 = r.ReadByte() / 255f, weight3 = r.ReadByte() / 255f
                };
            }
            for (int i = 0; i < indices; i++) d.Faces[i] = r.ReadUInt16();
            d.Picture = WorkerTexture.Prepare(d.Jpeg, (w, h) => true, true);
            return d;
        }

        internal PrisonFigure(string name, Read d, Transform parent, float glow, List<Object> owned)
        {
            Root = new GameObject(name).transform;
            Root.SetParent(parent, false);
            var bones = new Transform[d.Names.Length];
            var binds = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                var from = d.Parents[i] < 0 ? Vector3.zero : d.At[d.Parents[i]];
                bones[i] = new GameObject(d.Names[i]).transform;
                bones[i].SetParent(d.Parents[i] < 0 ? Root : bones[d.Parents[i]], false);
                bones[i].localPosition = d.At[i] - from;
                binds[i] = Matrix4x4.Translate(-d.At[i]);
                joints[d.Names[i]] = bones[i];
                rest[d.Names[i]] = bones[i].localPosition;
            }
            var mesh = new Mesh { name = name, vertices = d.Points, normals = d.Normals, uv = d.Uv, boneWeights = d.Weights, bindposes = binds };
            mesh.SetTriangles(d.Faces, 0);
            mesh.RecalculateBounds();
            owned.Add(mesh);
            var picture = new Texture2D(2, 2, TextureFormat.RGB24, true) { name = name + " paint", filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            owned.Add(picture);
            if (d.Picture != null) WorkerTexture.Fill(picture, d.Picture); else HallPictures.Load(picture, d.Jpeg, true);
            var paint = QuestReplaceKit.Lit(Color.white, 0, .34f, Color.white * glow, owned);
            paint.mainTexture = picture;
            if (paint.HasProperty("_EmissionMap")) paint.SetTexture("_EmissionMap", picture);
            var skin = new GameObject("Skin").AddComponent<SkinnedMeshRenderer>();
            skin.transform.SetParent(Root, false);
            skin.sharedMesh = mesh; skin.sharedMaterial = paint; skin.bones = bones; skin.rootBone = Root;
            var bounds = mesh.bounds; bounds.Expand(bounds.size.y * .6f); skin.localBounds = bounds;
            skin.shadowCastingMode = ShadowCastingMode.On; skin.receiveShadows = true;
            skin.lightProbeUsage = LightProbeUsage.Off; skin.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        internal Transform this[string joint] => joints[joint];
        /// How far a joint goes this frame towards the turn it is told: one pose runs into the next.
        internal float Ease = 1;
        internal void Turn(string joint, float x, float y = 0, float z = 0)
        {
            var j = joints[joint];
            j.localRotation = Quaternion.Slerp(j.localRotation, Quaternion.Euler(x, y, z), Ease);
        }
        internal void Shift(string joint, Vector3 by) => joints[joint].localPosition = Vector3.Lerp(joints[joint].localPosition, rest[joint] + by, Ease);
    }
}
