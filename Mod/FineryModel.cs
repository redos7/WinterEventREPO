using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    /// The brass suit's meshes and surfaces (Authoring/ChristmasWardrobe/brass_suit.py, Authoring/FineryShader). Read once,
    /// the first time somebody in the room wears it. One mesh a socket; the vertex shader turns what turns.
    internal sealed class FineryModel : IDisposable
    {
        internal sealed class Piece { internal string Socket; internal int Detail; internal bool Clear; internal Mesh Mesh; }
        internal readonly List<Piece> Pieces = new();
        internal readonly Material Lit, Clear, Glow;
        internal readonly Texture2D Art;
        /// The form it waits on, the rest pose of the sockets, and its few words.
        internal Mesh Stand;
        internal readonly Dictionary<string, (Vector3 At, Quaternion Turn)> Rest = new();
        internal string Words;

        internal FineryModel(Stream suit, byte[] art, Shader lit, Shader clear, Shader glow)
        {
            Art = new Texture2D(2, 2, TextureFormat.RGBA32, true, true) { name = "Finery", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            ImageConversion.LoadImage(Art, art, true);
            Lit = new Material(lit) { name = "Finery" }; Lit.SetTexture("_Art", Art);
            Clear = new Material(clear) { name = "Finery • clear" };
            Glow = new Material(glow) { name = "Finery • glow", mainTexture = Art };
            try { Read(suit); } catch { Dispose(); throw; }
        }

        void Read(Stream packed)
        {
            using var plain = new MemoryStream();
            using (var inflate = new DeflateStream(packed, CompressionMode.Decompress)) inflate.CopyTo(plain);
            plain.Position = 0;
            using var r = new BinaryReader(plain);
            if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "SUIT" || r.ReadInt32() != 2) throw new InvalidDataException("suit");
            Words = Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
            for (int k = r.ReadInt32(); k > 0; k--)
                Rest["Cosmetic Parent - " + Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()))] = (new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
                    new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()));
            for (int k = r.ReadInt32(); k > 0; k--)
            {
                var piece = new Piece { Socket = "Cosmetic Parent - " + Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32())), Detail = r.ReadInt32(), Clear = r.ReadInt32() == 1 };
                int n = r.ReadInt32(), m = r.ReadInt32();
                Vector3[] Threes() { var a = new Vector3[n]; for (int i = 0; i < n; i++) a[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); return a; }
                Vector4[] Fours() { var a = new Vector4[n]; for (int i = 0; i < n; i++) a[i] = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); return a; }
                var mesh = piece.Mesh = new Mesh { name = "Finery " + Pieces.Count };
                if (piece.Socket.EndsWith("Stand", StringComparison.Ordinal)) Stand = mesh; else Pieces.Add(piece);
                mesh.vertices = Threes(); mesh.normals = Threes();
                var colours = new Color32[n];
                for (int i = 0; i < n; i++) colours[i] = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
                mesh.colors32 = colours;
                for (int u = 0; u < 4; u++) mesh.SetUVs(u, Fours());
                var index = new ushort[m];
                for (int i = 0; i < m; i++) index[i] = r.ReadUInt16();
                mesh.SetIndexBufferParams(m, IndexFormat.UInt16);
                mesh.SetTriangles(index, 0, true);
                // Wheels, folds and the moon leave the resting shape.
                var b = mesh.bounds; b.Expand(piece.Socket.EndsWith("Body Top", StringComparison.Ordinal) ? .5f : .12f); mesh.bounds = b;
                mesh.UploadMeshData(true);
            }
        }

        /// Socket by socket. The renderers come back in the order of the pieces.
        internal GameObject[] Attach(Func<string, Transform> mountFor, int layer, List<Renderer> near, List<Renderer> far)
        {
            var roots = new Dictionary<string, GameObject>();
            try
            {
                foreach (var piece in Pieces)
                {
                    if (!roots.TryGetValue(piece.Socket, out var root))
                    {
                        var mount = mountFor(piece.Socket);
                        if (!mount) throw new InvalidDataException("Missing socket " + piece.Socket);
                        roots[piece.Socket] = root = new GameObject("Christmas wardrobe • finery") { layer = layer };
                        root.transform.SetParent(mount, false);
                    }
                    var go = new GameObject("Finery") { layer = layer };
                    go.transform.SetParent(root.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = piece.Mesh;
                    var renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = piece.Clear ? Clear : Lit;
                    if (piece.Clear || piece.Detail == 1) renderer.shadowCastingMode = ShadowCastingMode.Off;
                    (piece.Detail == 2 ? far : near).Add(renderer);
                }
            }
            catch { foreach (var root in roots.Values) { root.SetActive(false); Object.Destroy(root); } throw; }
            var all = new GameObject[roots.Count]; roots.Values.CopyTo(all, 0); return all;
        }

        public void Dispose()
        {
            foreach (var piece in Pieces) if (piece.Mesh) Object.Destroy(piece.Mesh);
            Pieces.Clear(); if (Stand) Object.Destroy(Stand);
            foreach (var thing in new Object[] { Lit, Clear, Glow, Art }) if (thing) Object.Destroy(thing);
        }
    }
}
