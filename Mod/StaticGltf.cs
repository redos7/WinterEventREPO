using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Threading.Tasks;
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
        internal readonly string Resource;

        internal StaticGltf(string resource)
        {
            Resource = resource;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            bool early = Taken(resource, out var parsed);
            if (!early) parsed = Parse(resource);
            (Document, buffer) = parsed;
            if (LoadTrace.Running) LoadTrace.Note("gltf " + resource + (early ? " (ready)" : "") + " " + watch.ElapsedMilliseconds + " ms");
        }
        /// The file as bytes and JSON: no Unity call, so it may run on a worker thread.
        static (JObject, byte[]) Parse(string resource)
        {
            using var stream = Packed.Open(resource)
                ?? throw new FileNotFoundException("Missing model", resource);
            using var input = new BinaryReader(stream);
            if (input.ReadUInt32() != 0x46546C67 || input.ReadUInt32() != 2 || input.ReadUInt32() != stream.Length)
                throw new InvalidDataException("Invalid GLB header in " + resource);
            int size = input.ReadInt32();
            if (input.ReadUInt32() != 0x4E4F534A) throw new InvalidDataException("Missing GLB JSON");
            var document = JObject.Parse(Encoding.UTF8.GetString(input.ReadBytes(size)));
            size = input.ReadInt32();
            if (input.ReadUInt32() != 0x004E4942) throw new InvalidDataException("Missing GLB buffer");
            var buffer = input.ReadBytes(size);
            if (buffer.Length != size) throw new EndOfStreamException(resource);
            return (document, buffer);
        }

        // (2.34.19) Models the hall will read are parsed ahead on worker threads (from the join's click on): the
        // constructor takes a ready parse, waits for one under way, or parses itself as before (one not yet begun).
        sealed class Ahead { internal bool Begun; internal readonly TaskCompletionSource<(JObject, byte[])> Done = new TaskCompletionSource<(JObject, byte[])>(); }
        static readonly Dictionary<string, Ahead> ahead = new Dictionary<string, Ahead>();
        static readonly Queue<string> waiting = new Queue<string>();
        static int workers;
        /// Queues a model for a worker thread; the task completes when it is parsed.
        internal static Task Prefetch(string resource)
        {
            lock (ahead)
            {
                if (ahead.TryGetValue(resource, out var known)) return known.Done.Task;
                if (!Packed.Has(resource)) return Task.CompletedTask;
                var entry = new Ahead(); ahead[resource] = entry; waiting.Enqueue(resource);
                if (workers < 2) { workers++; Task.Run(Work); }
                return entry.Done.Task;
            }
        }
        /// For a worker that wants a model's data while it is still ahead: waits for its parse; false when there is none, or
        /// when the build took the model before its parse began (that parse never ends: nothing may wait for it blindly).
        internal static bool AwaitAhead(string resource, out (JObject, byte[]) parsed)
        {
            parsed = default; Task<(JObject, byte[])> task;
            lock (ahead) { if (!ahead.TryGetValue(resource, out var known)) return false; task = known.Done.Task; }
            while (!task.IsCompleted)
            {
                System.Threading.Thread.Sleep(5);
                lock (ahead) if (!task.IsCompleted && (!ahead.TryGetValue(resource, out var still) || still.Done.Task != task) && !Parsing.Contains(resource)) return false;
            }
            if (task.Status != TaskStatus.RanToCompletion) return false;
            parsed = task.Result; return true;
        }
        static readonly HashSet<string> Parsing = new HashSet<string>();
        static void Work()
        {
            while (true)
            {
                string next; Ahead entry;
                lock (ahead)
                {
                    do
                    {
                        if (waiting.Count == 0) { workers--; return; }
                        next = waiting.Dequeue();
                    } while (!ahead.TryGetValue(next, out entry) || entry.Begun);
                    entry.Begun = true; Parsing.Add(next);
                }
                try { entry.Done.SetResult(Parse(next)); }
                catch (Exception ex) { entry.Done.SetException(ex); }
                finally { lock (ahead) Parsing.Remove(next); }
            }
        }
        /// The hall's own models, in about the order the build reads them.
        static readonly string[] HallFirst = { "StarlightCabaret.glb" };
        internal static void PrefetchHall()
        {
            var names = typeof(StaticGltf).Assembly.GetManifestResourceNames();
            foreach (var name in HallFirst) Prefetch(name);
            foreach (var raw in names)
            {
                var name = raw.EndsWith(".glb.gz") ? raw.Substring(0, raw.Length - 3) : raw;
                if (!name.EndsWith(".glb") || name.StartsWith("Wardrobe.")) continue;
                Prefetch(name);
            }
        }
        static bool Taken(string resource, out (JObject, byte[]) parsed)
        {
            Ahead entry;
            lock (ahead)
            {
                if (!ahead.TryGetValue(resource, out entry)) { parsed = default; return false; }
                ahead.Remove(resource);
                // Not begun on a worker: parsing here is no slower than waiting for one.
                if (!entry.Begun) { entry.Begun = true; parsed = default; return false; }
            }
            try { parsed = entry.Done.Task.Result; return true; }
            catch { parsed = default; return false; }
        }
        /// Drops parses nobody took (the load is over or failed).
        internal static void ForgetAhead() { lock (ahead) { foreach (var e in ahead.Values) e.Begun = true; ahead.Clear(); waiting.Clear(); } }

        internal byte[] ImageBytes(JToken image) => ImageBytes(Document, buffer, image);
        /// (2.34.32: also for a parse on a worker, WorkerTexture)
        internal static byte[] ImageBytes(JObject document, byte[] buffer, JToken image)
        {
            var view = document["bufferViews"][(int)image["bufferView"]];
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

        /// Four numbers a vertex, the first three a direction (which way hair lies, how long it is).
        internal Vector4[] Directions(int accessor)
        {
            var (p, count, step) = Access(accessor, 16); var v = new Vector4[count];
            for (int i = 0; i < count; i++, p += step) v[i] = new Vector4(BitConverter.ToSingle(buffer, p), BitConverter.ToSingle(buffer, p + 4), -BitConverter.ToSingle(buffer, p + 8), BitConverter.ToSingle(buffer, p + 12));
            return v;
        }

        /// (2.34.33) What FillMesh gives a one-primitive mesh, as arrays: no Unity call, so a worker may read it.
        internal (Vector3[] vertices, Vector3[] normals, Vector2[] uv, int[] triangles) MeshArrays(int meshIndex)
        {
            var prim = (JArray)Document["meshes"][meshIndex]["primitives"];
            var attr = prim[0]["attributes"];
            var vertices = Vectors((int)attr["POSITION"], false); var normals = Vectors((int)attr["NORMAL"], false);
            var (start, count, stride) = Access((int)attr["TEXCOORD_0"], 8);
            var uv = new Vector2[count];
            for (int i = 0; i < count; i++, start += stride) uv[i] = new Vector2(BitConverter.ToSingle(buffer, start), 1f - BitConverter.ToSingle(buffer, start + 4));
            int index = (int)prim[0]["indices"];
            bool wide = (int)Document["accessors"][index]["componentType"] == 5125;
            var (p, n, step) = Access(index, wide ? 4 : 2);
            var triangles = new int[n];
            for (int k = 0; k < n; k++, p += step) triangles[k] = wide ? BitConverter.ToInt32(buffer, p) : BitConverter.ToUInt16(buffer, p);
            for (int k = 0; k < n; k += 3) (triangles[k + 1], triangles[k + 2]) = (triangles[k + 2], triangles[k + 1]);
            return (vertices, normals, uv, triangles);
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
            if (attr["TEXCOORD_0"] != null)
            {
                var (start, count, stride) = Access((int)attr["TEXCOORD_0"], 8);
                var uv = new Vector2[count];
                for (int i = 0; i < count; i++, start += stride)
                    uv[i] = new Vector2(BitConverter.ToSingle(buffer, start), 1f - BitConverter.ToSingle(buffer, start+4));
                mesh.uv = uv;
            }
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
