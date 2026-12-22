using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace StarlightCabaret
{
    // (2.34.31) A diagnostic for --red-load-hash: the finished hall as numbers, to prove a change to how it is built
    // left it the same. At «hall complete» (before any of the hall's behaviours has had a frame, so nothing has moved
    // yet) every object under the hall's root is hashed: its path, layer, active flag, local transform; its colliders
    // (type, trigger, enabled, the shape's numbers, the mesh's content); its renderers (enabled, materials by name and
    // shader, the mesh's content). Meshes are hashed by content once (vertices, normals, uvs, every submesh's indices).
    // One line «HALL HASH» with the totals, then one line per top-level part of the hall, so a difference has a place.
    internal static class HallHash
    {
        internal static bool On; static StringBuilder dump;
        static readonly Dictionary<Mesh, string> meshes = new Dictionary<Mesh, string>();
        static long triangles, vertices; static int colliders, renderers, objects, unreadable;

        internal static void Report(Transform root)
        {
            if (!On || !root) return;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            // (2.34.40) --red-load-dump=<file>: every object's line as well, so a difference can be read, not only counted
            var to = Array.Find(Environment.GetCommandLineArgs(), a => a.StartsWith("--red-load-dump="));
            dump = to != null ? new StringBuilder() : null;
            meshes.Clear(); triangles = vertices = 0; colliders = renderers = objects = unreadable = 0;
            using var all = SHA256.Create();
            var parts = new List<string>();
            for (int i = 0; i < root.childCount; i++)
            {
                var child = root.GetChild(i);
                using var part = SHA256.Create();
                long t0 = triangles; int c0 = colliders, o0 = objects;
                Walk(child, child.name, part);
                part.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                var hex = Hex(part.Hash).Substring(0, 12);
                var line = child.name + " " + hex + " objects " + (objects - o0) + " colliders " + (colliders - c0) + " triangles " + (triangles - t0);
                parts.Add(line);
                var bytes = Encoding.UTF8.GetBytes(child.name + ":" + hex + ";");
                all.TransformBlock(bytes, 0, bytes.Length, null, 0);
            }
            all.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
            Debug.Log("HALL HASH " + Hex(all.Hash).Substring(0, 16) + " objects " + objects + " colliders " + colliders + " renderers " + renderers
                + " meshes " + meshes.Count + " triangles " + triangles + " vertices " + vertices + " unreadable meshes " + unreadable + " (" + watch.ElapsedMilliseconds + " ms)");
            if (dump != null) { System.IO.File.WriteAllText(to.Substring("--red-load-dump=".Length), dump.ToString()); dump = null; }
            parts.Sort(StringComparer.Ordinal);
            foreach (var p in parts) Debug.Log("HALL PART " + p);
        }
        static void Walk(Transform t, string path, HashAlgorithm into)
        {
            objects++;
            var sb = new StringBuilder();
            sb.Append(path).Append('|').Append(t.gameObject.layer).Append('|').Append(t.gameObject.activeSelf ? 1 : 0).Append('|')
              .Append(V(t.localPosition)).Append(V(t.localEulerAngles)).Append(V(t.localScale));
            var items = new List<string>();
            foreach (var c in t.GetComponents<Component>())
            {
                if (!c) { items.Add("missing"); continue; }
                switch (c)
                {
                    case MeshCollider m: colliders++; items.Add("MeshCollider " + m.enabled + m.isTrigger + m.convex + (int)m.cookingOptions + " " + MeshHash(m.sharedMesh) + Mat(m.sharedMaterial)); break;
                    case BoxCollider b: colliders++; items.Add("Box " + b.enabled + b.isTrigger + V(b.center) + V(b.size) + Mat(b.sharedMaterial)); break;
                    case SphereCollider s: colliders++; items.Add("Sphere " + s.enabled + s.isTrigger + V(s.center) + s.radius.ToString("R") + Mat(s.sharedMaterial)); break;
                    case CapsuleCollider k: colliders++; items.Add("Capsule " + k.enabled + k.isTrigger + V(k.center) + k.radius.ToString("R") + k.height.ToString("R") + k.direction + Mat(k.sharedMaterial)); break;
                    case Collider other: colliders++; items.Add(other.GetType().Name + " " + other.enabled + other.isTrigger); break;
                    case MeshFilter f: items.Add("Filter " + MeshHash(f.sharedMesh)); break;
                    case SkinnedMeshRenderer sk: renderers++; items.Add("Skinned " + sk.enabled + " " + MeshHash(sk.sharedMesh) + Materials(sk)); break;
                    case Renderer r: renderers++; items.Add(r.GetType().Name + " " + r.enabled + r.forceRenderingOff + (int)r.shadowCastingMode + r.receiveShadows + Materials(r)); break;
                    case Transform _: break;
                    case Behaviour be: items.Add(c.GetType().Name + " " + be.enabled); break;
                    default: items.Add(c.GetType().Name); break;
                }
            }
            items.Sort(StringComparer.Ordinal);
            foreach (var i in items) sb.Append('|').Append(i);
            sb.Append('\n');
            dump?.Append(sb);
            var bytes = Encoding.UTF8.GetBytes(sb.ToString());
            into.TransformBlock(bytes, 0, bytes.Length, null, 0);
            for (int i = 0; i < t.childCount; i++) { var ch = t.GetChild(i); Walk(ch, path + "/" + ch.name + "#" + i, into); }
        }
        static string Materials(Renderer r)
        {
            var sb = new StringBuilder();
            foreach (var m in r.sharedMaterials) sb.Append(Mat(m));
            return sb.ToString();
        }
        static string Mat(UnityEngine.Object m)
        {
            if (!m) return " -";
            if (m is Material mat) return " " + mat.name + "/" + (mat.shader ? mat.shader.name : "-") + "/" + mat.renderQueue + "/" + (mat.mainTexture ? mat.mainTexture.name : "-");
            return " " + m.name;
        }
        static string V(Vector3 v) => v.x.ToString("R") + "," + v.y.ToString("R") + "," + v.z.ToString("R") + ";";
        static string MeshHash(Mesh mesh)
        {
            if (!mesh) return "-";
            if (meshes.TryGetValue(mesh, out var known)) return known;
            string h;
            if (!mesh.isReadable) { unreadable++; h = mesh.name + "/unreadable/" + mesh.vertexCount + "/" + V(mesh.bounds.center) + V(mesh.bounds.size); }
            else
            {
                using var sha = SHA256.Create();
                void Add(byte[] b) => sha.TransformBlock(b, 0, b.Length, null, 0);
                var vs = mesh.vertices; vertices += vs.Length;
                Add(Floats(vs)); Add(Floats(mesh.normals));
                var uv = new List<Vector2>(); mesh.GetUVs(0, uv); var fl = new float[uv.Count * 2]; for (int i = 0; i < uv.Count; i++) { fl[2 * i] = uv[i].x; fl[2 * i + 1] = uv[i].y; }
                Add(Bytes(fl));
                var cs = mesh.colors32; var cb = new byte[cs.Length * 4]; for (int i = 0; i < cs.Length; i++) { cb[4 * i] = cs[i].r; cb[4 * i + 1] = cs[i].g; cb[4 * i + 2] = cs[i].b; cb[4 * i + 3] = cs[i].a; }
                Add(cb);
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var idx = mesh.GetIndices(s); triangles += idx.Length / 3;
                    var ib = new byte[idx.Length * 4]; Buffer.BlockCopy(idx, 0, ib, 0, ib.Length); Add(ib);
                    Add(BitConverter.GetBytes((int)mesh.GetTopology(s)));
                }
                Add(BitConverter.GetBytes(mesh.blendShapeCount));
                sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                h = mesh.name + "/" + Hex(sha.Hash).Substring(0, 12);
            }
            meshes[mesh] = h;
            return h;
        }
        /// (2.34.31) Pixels by content: proves the snow-print atlas made on a worker is the one the main thread made.
        internal static void Pixels(string label, params Color32[][] arrays)
        {
            if (!On) return;
            using var sha = SHA256.Create();
            foreach (var a in arrays)
            {
                if (a == null) { sha.TransformBlock(new byte[] { 0 }, 0, 1, null, 0); continue; }
                var b = new byte[a.Length * 4];
                for (int i = 0; i < a.Length; i++) { b[4 * i] = a[i].r; b[4 * i + 1] = a[i].g; b[4 * i + 2] = a[i].b; b[4 * i + 3] = a[i].a; }
                sha.TransformBlock(b, 0, b.Length, null, 0);
            }
            sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
            Debug.Log("PIXELS HASH " + label + " " + Hex(sha.Hash).Substring(0, 16));
        }
        static byte[] Floats(Vector3[] v) { var f = new float[v.Length * 3]; for (int i = 0; i < v.Length; i++) { f[3 * i] = v[i].x; f[3 * i + 1] = v[i].y; f[3 * i + 2] = v[i].z; } return Bytes(f); }
        static byte[] Bytes(float[] f) { var b = new byte[f.Length * 4]; Buffer.BlockCopy(f, 0, b, 0, b.Length); return b; }
        static string Hex(byte[] b) { var sb = new StringBuilder(b.Length * 2); foreach (var x in b) sb.Append(x.ToString("x2")); return sb.ToString(); }
    }
}
