using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace StarlightCabaret
{
    // (2.34.32) A model's colour maps made ready on worker threads from the join's click on: decoded (WorkerImage),
    // given their mip chain and, where the hall compresses them, block-compressed (WorkerDxt), chained on the model's
    // parse ahead (StaticGltf.Prefetch). The place that used to call LoadImage (+ Compress) on the main thread takes the
    // result and only uploads it (Load). Nothing ahead (a model parsed on the main thread, a join without a click, a
    // decode that failed): Load says so and the place does what it always did.
    // Formats as LoadImage gives them: a JPEG is RGB24 (compressed: DXT1), a PNG RGBA32 (compressed: DXT5).
    internal static unsafe class WorkerTexture
    {
        internal sealed class Prepared
        {
            internal int Width, Height, Levels; internal TextureFormat Format; internal NativeBuffer Data;
        }
        sealed class Job { internal volatile bool Started; internal Task<Prepared> Task; }
        static readonly Dictionary<string, Job> jobs = new Dictionary<string, Job>();
        internal static int Taken, Missed; internal static double UploadMs;

        /// What the hall reads: (model, which images, compressed?). Compression of a model's map may hang on its size
        /// (Grounds: only 2 k maps): compressWhen gets the decoded width and height.
        internal static void Ahead(string recipe, string resource, Func<JObject, IEnumerable<int>> images, Func<int, int, bool> compressWhen, bool mips = true)
        {
            Task parse;
            try { parse = StaticGltf.Prefetch(resource); } catch (Exception) { return; }
            if (!(parse is Task<(JObject, byte[])> parsed)) return;
            parsed.ContinueWith(t =>
            {
                if (t.Status != TaskStatus.RanToCompletion) return;
                var (doc, buffer) = t.Result;
                List<int> list;
                try { list = images(doc).Distinct().ToList(); } catch (Exception) { return; }
                foreach (int index in list)
                {
                    var job = new Job();
                    lock (jobs) { var key = Key(recipe, resource, index); if (jobs.ContainsKey(key)) continue; jobs[key] = job; }
                    job.Task = HallWork.Run(HallWork.Early, () =>
                    {
                        job.Started = true;
                        return Prepare(StaticGltf.ImageBytes(doc, buffer, doc["images"][index]), compressWhen, mips);
                    });
                }
            }, TaskScheduler.Default);
        }
        /// A job for a model already read (the quest wing starts its own, for exactly the materials it will use).
        internal static void Start(string recipe, StaticGltf source, JToken image, Func<int, int, bool> compressWhen, bool mips = true)
        {
            if (source?.Resource == null || image == null) return;
            int index = ((JArray)source.Document["images"]).IndexOf(image);
            if (index < 0) return;
            var job = new Job();
            lock (jobs) { var key = Key(recipe, source.Resource, index); if (jobs.ContainsKey(key)) return; jobs[key] = job; }
            job.Task = HallWork.Run(HallWork.Early, () =>
            {
                job.Started = true; return Prepare(source.ImageBytes(image), compressWhen, mips);
            });
        }
        static string Key(string recipe, string resource, int image) => recipe + "|" + resource + "#" + image;

        internal static Prepared Prepare(byte[] bytes, Func<int, int, bool> compressWhen, bool mips)
        {
            bool png = bytes.Length > 8 && bytes[0] == 0x89 && bytes[1] == 'P' && bytes[2] == 'N' && bytes[3] == 'G';
            using var image = WorkerImage.Decode(bytes, alwaysAlpha: png);
            if (image == null) return null;
            int channels = image.Alpha ? 4 : 3;
            bool compress = compressWhen != null && compressWhen(image.Width, image.Height);
            var p = new Prepared { Width = image.Width, Height = image.Height };
            if (compress)
            {
                p.Data = WorkerDxt.Encode(image.Data, image.Width, image.Height, channels, image.Alpha, mips, out p.Levels);
                p.Format = image.Alpha ? TextureFormat.DXT5 : TextureFormat.DXT1;
            }
            else
            {
                if (mips) p.Data = WorkerDxt.MipChain(image.Data, image.Width, image.Height, channels, out p.Levels);
                else { p.Levels = 1; p.Data = image.Pixels; image.Pixels = null; }
                p.Format = image.Alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24;
            }
            return p;
        }

        /// The ahead work for this image: done → true and tex is it (format, size, mips; Apply(false, noLongerReadable)
        /// done). Under way → waits for it. None → false, tex untouched.
        internal static bool Load(Texture2D tex, StaticGltf source, JToken image, string recipe, bool noLongerReadable)
        {
            var job = Find(recipe, source, image, remove: true);
            if (job == null || !job.Started) { Missed++; if (LoadTrace.Running) LoadTrace.Note("tex worker missed " + recipe + " " + source?.Resource + (job == null ? " (none)" : " (not begun)")); return false; }
            Prepared p;
            try { p = job.Task.Result; } catch (Exception) { p = null; }
            if (p == null) { Missed++; return false; }
            double t0 = LoadTrace.NowMs;
            try
            {
                if (!tex.Reinitialize(p.Width, p.Height, p.Format, p.Levels > 1) || tex.mipmapCount != p.Levels) { Missed++; return false; }
                tex.LoadRawTextureData(p.Data.Ptr, (int)p.Data.Length);
            }
            finally { p.Data.Dispose(); }
            if (WorkerImage.Verify) Compare(tex, p, source.ImageBytes(image));
            tex.Apply(false, noLongerReadable);
            UploadMs += LoadTrace.NowMs - t0; Taken++;
            return true;
        }
        /// Fills a texture from prepared data and gives that back.
        internal static void Fill(Texture2D tex, Prepared p)
        {
            try { if (!tex.Reinitialize(p.Width, p.Height, p.Format, p.Levels > 1)) throw new InvalidOperationException("texture " + tex.name); tex.LoadRawTextureData(p.Data.Ptr, (int)p.Data.Length); }
            finally { p.Data.Dispose(); }
            tex.Apply(false, true);
        }
        /// For a coroutine: the task to wait on (yield it) before Load, or null when there is nothing ahead.
        internal static Task Pending(StaticGltf source, JToken image, string recipe)
        {
            var job = Find(recipe, source, image, remove: false);
            // (a job exists only once its model is read, so it always runs: waiting for one still queued is safe)
            return job != null && !job.Task.IsCompleted ? job.Task : null;
        }
        static Job Find(string recipe, StaticGltf source, JToken image, bool remove)
        {
            if (source?.Resource == null || image == null) return null;
            int index = ((JArray)source.Document["images"]).IndexOf(image);
            if (index < 0) return null;
            var key = Key(recipe, source.Resource, index);
            lock (jobs)
            {
                if (!jobs.TryGetValue(key, out var job)) return null;
                if (remove) jobs.Remove(key);
                return job;
            }
        }
        // ---- what the hall reads (each place passes its recipe's name to Load)
        static int BaseColour(JObject doc, int material) => (int)doc["textures"][(int)doc["materials"][material]["pbrMetallicRoughness"]["baseColorTexture"]["index"]]["source"];
        static IEnumerable<int> FirstBaseColour(JObject doc) { yield return BaseColour(doc, (int)doc["meshes"][0]["primitives"][0]["material"]); }
        static IEnumerable<int> FirstEmissive(JObject doc)
        {
            var index = doc["materials"]?[(int?)doc["meshes"]?[0]?["primitives"]?[0]?["material"] ?? 0]?["emissiveTexture"]?["index"];
            if (index != null) yield return (int)doc["textures"][(int)index]["source"];
        }
        static IEnumerable<int> MeshZeroColours(JObject doc)
        {
            foreach (var p in doc["meshes"][0]["primitives"])
                if (doc["materials"][(int)p["material"]]["pbrMetallicRoughness"]?["baseColorTexture"] != null) yield return BaseColour(doc, (int)p["material"]);
        }
        static IEnumerable<int> WingColours(JObject doc)
        {
            var materials = (JArray)doc["materials"];
            for (int m = 0; m < materials.Count; m++)
                if ((string)materials[m]["name"] != "Glass" && materials[m]["pbrMetallicRoughness"]?["baseColorTexture"] != null) yield return BaseColour(doc, m);
        }
        static IEnumerable<string> Models(string json)
        {
            using var stream = typeof(WorkerTexture).Assembly.GetManifestResourceStream(json);
            if (stream == null) yield break;
            var text = new System.IO.StreamReader(stream).ReadToEnd();
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text, "\"model\"\\s*:\\s*\"([A-Za-z]+)\"")) yield return m.Groups[1].Value;
        }
        static bool started;
        /// From the join's click (after StaticGltf.PrefetchHall).
        internal static void PrepareHall()
        {
            if (started) return; started = true;
            Task.Run(() =>
            {
                try
                {
                    foreach (var f in Models("GroundsLayout.json").Distinct()) { string file = f; Ahead("grounds", "Grounds." + file + ".glb", FirstBaseColour, (w, h) => file == "MarketStall" || w >= 2048); }
                    foreach (var f in Models("Places.json").Distinct()) Ahead("places", "Grounds." + f + ".glb", FirstBaseColour, (w, h) => true);
                    Ahead("stallprops", "Grounds.MarketStallProps.glb", FirstBaseColour, (w, h) => true);
                    Ahead("stallglow", "Grounds.MarketStall.glb", FirstEmissive, (w, h) => true);
                    Ahead("cat", "Grounds.StallCat.glb", d => new[] { 0 }, (w, h) => true);
                    Ahead("festive", "StageProps.ShopDisplay.glb", MeshZeroColours, (w, h) => true);
                }
                catch (Exception ex) { Debug.LogWarning("[Starlight Cabaret] Worker textures: " + ex.Message); }
            });
        }
        /// The load is over: what nobody took is let go (its work still finishes, unreferenced).
        internal static void Forget()
        {
            if (Taken + Missed > 0) Debug.Log("WORKER TEXTURES taken " + Taken + " (upload " + UploadMs.ToString("F0") + " ms), missed " + Missed + ", left " + jobs.Count);
            lock (jobs)
            {
                // (what nobody took gives its native memory back now, or when its work ends)
                foreach (var job in jobs.Values) job.Task?.ContinueWith(t => { if (t.Status == TaskStatus.RanToCompletion) t.Result?.Data?.Dispose(); });
                jobs.Clear();
            }
            Taken = Missed = 0; UploadMs = 0; started = false;
        }

        // --red-tex-verify: how close the texture is to the image, against LoadImage (+ Compress) on the same bytes.
        internal static void Compare(Texture2D tex, Prepared p, byte[] bytes)
        {
            bool compressed = p.Format == TextureFormat.DXT1 || p.Format == TextureFormat.DXT5;
            var stock = new Texture2D(2, 2, TextureFormat.RGBA32, p.Levels > 1);
            try
            {
                ImageConversion.LoadImage(stock, bytes, false);
                var reference = stock.GetPixels32(0);
                if (compressed) stock.Compress(true);
                var stockPx = stock.GetPixels32(0); var mine = tex.GetPixels32(0);
                if (mine.Length != reference.Length) { Debug.LogWarning("TEX WORKER MISMATCH " + tex.name + " size"); return; }
                Debug.Log("TEX WORKER " + tex.name + " " + p.Width + "x" + p.Height + " " + p.Format + " levels " + p.Levels + "/" + stock.mipmapCount
                    + ": PSNR vs image, ours " + Psnr(mine, reference).ToString("F2") + " dB, stock " + (compressed ? Psnr(stockPx, reference).ToString("F2") + " dB" : "exact")
                    + "; mip 1 " + (p.Levels > 1 && stock.mipmapCount > 1 ? Psnr(tex.GetPixels32(1), stock.GetPixels32(1)).ToString("F2") + " dB apart" : "-"));
            }
            catch (Exception ex) { Debug.LogWarning("TEX WORKER compare " + tex.name + ": " + ex.Message); }
            finally { UnityEngine.Object.Destroy(stock); }
        }
        static double Psnr(Color32[] a, Color32[] b)
        {
            double sum = 0;
            for (int i = 0; i < a.Length; i++) { int r = a[i].r - b[i].r, g = a[i].g - b[i].g, bl = a[i].b - b[i].b, al = a[i].a - b[i].a; sum += r * r + g * g + bl * bl + al * al; }
            double mse = sum / (a.Length * 4.0);
            return mse <= 0 ? 99 : 10 * Math.Log10(255.0 * 255.0 / mse);
        }
    }
}
