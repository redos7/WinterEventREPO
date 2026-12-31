using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    /// A file of small models with everything their corners carry (Authoring/StallShow/models.py, write): 'SHOW', the length of the
    /// JSON, the JSON, then the arrays it names.
    internal sealed class ShowPieces
    {
        readonly JObject doc; readonly byte[] data; readonly int start;
        internal ShowPieces(byte[] file)
        {
            data = file; if (Encoding.ASCII.GetString(data, 0, 4) != "SHOW") throw new InvalidDataException("not a file of show pieces");
            int head = BitConverter.ToInt32(data, 4); doc = JObject.Parse(Encoding.UTF8.GetString(data, 8, head)); start = 8 + head;
        }
        T[] Read<T>(int at, int count) where T : struct
        {
            var a = new T[count]; int size = Marshal.SizeOf<T>(); var h = GCHandle.Alloc(a, GCHandleType.Pinned);
            try { Marshal.Copy(data, start + at, h.AddrOfPinnedObject(), count * size); } finally { h.Free(); }
            return a;
        }
        struct Three { public sbyte X, Y, Z; }
        internal Mesh Read(string name, out string[] finishes)
        {
            JToken e = null; foreach (var m in doc["meshes"]) if ((string)m["name"] == name) e = m;
            if (e == null) throw new InvalidDataException("No show mesh " + name);
            int n = (int)e["n"]; var mesh = new Mesh { name = "Show " + name, indexFormat = (bool)e["wide"] ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(Read<Vector3>((int)e["pos"], n)); var nrm = Read<Three>((int)e["nrm"], n); var normals = new Vector3[n]; for (int i = 0; i < n; i++) normals[i] = new Vector3(nrm[i].X, nrm[i].Y, nrm[i].Z).normalized;
            mesh.SetNormals(normals); mesh.SetUVs(0, Read<Vector2>((int)e["uv"], n)); mesh.SetColors(Read<Color32>((int)e["col"], n));
            if (e["a"] != null) mesh.SetUVs(1, Read<Vector4>((int)e["a"], n)); if (e["b"] != null) mesh.SetUVs(2, Read<Vector4>((int)e["b"], n));
            var subs = (JArray)e["subs"]; mesh.subMeshCount = subs.Count; finishes = new string[subs.Count];
            for (int s = 0; s < subs.Count; s++)
            {
                finishes[s] = (string)subs[s]["finish"]; int count = (int)subs[s]["count"], at = (int)subs[s]["at"];
                if ((bool)e["wide"]) mesh.SetIndices(Read<int>(at, count), MeshTopology.Triangles, s, false); else mesh.SetIndices(Read<ushort>(at, count), MeshTopology.Triangles, s, false);
            }
            mesh.RecalculateTangents(); mesh.RecalculateBounds(); return mesh;
        }
    }
}
