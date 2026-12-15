using System;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The authoring pipelines write indexed triangles. Primitives of one
    // mesh share their vertex attributes and may have separate material indices.
    internal sealed class StaticGltf
    {
        internal readonly JObject Document;
        readonly byte[] buffer;

        internal StaticGltf(string resource)
        {
            using var stream = Packed.Open(resource)
                ?? throw new FileNotFoundException("Missing model", resource);
            using var input = new BinaryReader(stream);
            if (input.ReadUInt32() != 0x46546C67 || input.ReadUInt32() != 2 || input.ReadUInt32() != stream.Length)
                throw new InvalidDataException("Invalid GLB header in " + resource);
            int size = input.ReadInt32();
            if (input.ReadUInt32() != 0x4E4F534A) throw new InvalidDataException("Missing GLB JSON");
            Document = JObject.Parse(Encoding.UTF8.GetString(input.ReadBytes(size)));
            size = input.ReadInt32();
            if (input.ReadUInt32() != 0x004E4942) throw new InvalidDataException("Missing GLB buffer");
            buffer = input.ReadBytes(size);
            if (buffer.Length != size) throw new EndOfStreamException(resource);
        }

        internal byte[] ImageBytes(JToken image)
        {
            var view = Document["bufferViews"][(int)image["bufferView"]];
            var bytes = new byte[(int)view["byteLength"]];
            Buffer.BlockCopy(buffer, (int?)view["byteOffset"] ?? 0, bytes, 0, bytes.Length);
            return bytes;
        }

        (int start, int count, int stride) Access(int index, int elementSize)
        {
            var a = Document["accessors"][index];
            var view = Document["bufferViews"][(int)a["bufferView"]];
            return (((int?)view["byteOffset"] ?? 0) + ((int?)a["byteOffset"] ?? 0),
                    (int)a["count"], (int?)view["byteStride"] ?? elementSize);
        }

        Vector3[] Vectors(int accessor, bool reflectX)
        {
            var (p, count, stride) = Access(accessor, 12);
            var data = new Vector3[count];
            for (int i = 0; i < count; i++, p += stride)
            {
                float x = BitConverter.ToSingle(buffer, p);
                float y = BitConverter.ToSingle(buffer, p + 4);
                float z = BitConverter.ToSingle(buffer, p + 8);
                data[i] = reflectX ? new Vector3(-x,y,z) : new Vector3(x,y,-z);
            }
            return data;
        }

        internal void AddBlink(Mesh mesh, JToken primitive)
        {
            int i = 0;
            foreach (var target in primitive["targets"])
            {
                var delta = Vectors((int)target["POSITION"], false);
                mesh.AddBlendShapeFrame(i++ == 0 ? "LidLeft" : "LidRight", 100, delta, null, null);
            }
        }

        // The tabby exporter writes byte joint indices and float weights in decreasing order.
        internal BoneWeight[] SkinWeights(JToken attributes)
        {
            var (j, count, js) = Access((int)attributes["JOINTS_0"], 4);
            var (w, _, ws) = Access((int)attributes["WEIGHTS_0"], 16);
            var weights = new BoneWeight[count];
            for (int i = 0; i < count; i++, j += js, w += ws)
            {
                weights[i] = new BoneWeight {
                    boneIndex0 = buffer[j], weight0 = BitConverter.ToSingle(buffer, w),
                    boneIndex1 = buffer[j+1], weight1 = BitConverter.ToSingle(buffer, w+4),
                    boneIndex2 = buffer[j+2], weight2 = BitConverter.ToSingle(buffer, w+8),
                    boneIndex3 = buffer[j+3], weight3 = BitConverter.ToSingle(buffer, w+12)
                };
            }
            return weights;
        }

        internal void FillMesh(Mesh mesh, int meshIndex, bool reflectX, string omittedMaterial = null)
        {
            var source = Document["meshes"][meshIndex];
            mesh.name = (string)source["name"];
            var prim = (JArray)source["primitives"];
            var attr = prim[0]["attributes"];
            var vertices = Vectors((int)attr["POSITION"], reflectX);
            if (vertices.Length > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = vertices;
            mesh.normals = Vectors((int)attr["NORMAL"], reflectX);
            var (start, count, stride) = Access((int)attr["TEXCOORD_0"], 8);
            var uv = new Vector2[count];
            for (int i = 0; i < count; i++, start += stride)
                uv[i] = new Vector2(BitConverter.ToSingle(buffer, start), 1f - BitConverter.ToSingle(buffer, start+4));
            mesh.uv = uv;
            mesh.subMeshCount = prim.Count;
            for (int slot = 0; slot < prim.Count; slot++)
            {
                var item = prim[slot];
                if (omittedMaterial != null && (string)Document["materials"][(int)item["material"]]["name"] == omittedMaterial)
                {
                    mesh.SetTriangles(Array.Empty<int>(), slot, false);
                    continue;
                }
                int index = (int)item["indices"];
                bool wide = (int)Document["accessors"][index]["componentType"] == 5125;
                var (p, n, step) = Access(index, wide ? 4 : 2);
                var triangles = new int[n];
                for (int k = 0; k < n; k++, p += step)
                    triangles[k] = wide ? BitConverter.ToInt32(buffer, p) : BitConverter.ToUInt16(buffer, p);
                for (int k = 0; k < n; k += 3)
                    (triangles[k+1], triangles[k+2]) = (triangles[k+2], triangles[k+1]);
                mesh.SetTriangles(triangles, slot, false);
            }
            mesh.RecalculateBounds();
        }
    }
}
