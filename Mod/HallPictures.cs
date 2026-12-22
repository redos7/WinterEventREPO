using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace StarlightCabaret
{
    // (2.34.40) Every picture the hall is dressed with, decoded and given its mips on worker threads from the click on Join.
    //
    // WorkerTexture does it for the big models' colour maps, each place knowing its own recipe. The rest (the surfaces'
    // sheets, cabinets, wreaths, toys, posters: some eighty pictures) were still decoded on the main thread, 5 to 120 ms
    // each. Here Load stands in for ImageConversion.LoadImage: same arguments, same result; it takes the picture ready
    // from a worker when there is one and decodes on the spot when there is not. The workers follow HallPictures.txt, the
    // pictures in the order the build asks for them (written by the build itself: --red-load-pictures logs it), and
    // keep no more than Held bytes ahead of it. A picture is known by its bytes, so a changed file only costs its lead.
    internal static unsafe class HallPictures
    {
        sealed class Job { internal bool Mips; internal volatile bool Begun; internal readonly TaskCompletionSource<WorkerTexture.Prepared> Done = new TaskCompletionSource<WorkerTexture.Prepared>(); internal long Bytes; }
        static readonly Dictionary<ulong, Job> jobs = new Dictionary<ulong, Job>();
        const long Held = 192L << 20;
        static long held; static int visit;
        static int taken, missed; static double uploadMs, waitedMs;
        internal static bool Log;

        internal static ulong Key(byte[] b)
        {
            ulong h = 14695981039346656037UL ^ (ulong)b.Length;
            void Add(byte x) { h = (h ^ x) * 1099511628211UL; }
            int edge = Math.Min(64, b.Length);
            for (int i = 0; i < edge; i++) { Add(b[i]); Add(b[b.Length - 1 - i]); }
            for (int i = 0, step = Math.Max(1, b.Length / 256); i < b.Length; i += step) Add(b[i]);
            return h;
        }

        internal static void PrepareAhead()
        {
            Forget();
            int mine = visit;
            Task.Run(() =>
            {
                try
                {
                    var list = new List<(string resource, int image, bool mips)>();
                    using (var s = typeof(HallPictures).Assembly.GetManifestResourceStream("HallPictures.txt"))
                    {
                        if (s == null) return;
                        using var r = new StreamReader(s);
                        for (string line; (line = r.ReadLine()) != null;)
                        {
                            var p = line.Split(' '); if (p.Length != 3) continue;
                            list.Add((p[0].Replace("%20", " "), int.Parse(p[1]), p[2] == "mips"));
                        }
                    }
                    lock (jobs) { if (visit != mine) return; todo = list; next = 0; working = 0; }
                    More(mine);
                }
                catch (Exception ex) { Debug.LogWarning("[Starlight Cabaret] Pictures ahead: " + ex.Message); }
            });
        }
        static List<(string resource, int image, bool mips)> todo; static int next, working;
        /// Keeps three pictures in the pool while there is room for what they make.
        static void More(int mine)
        {
            while (true)
            {
                (string resource, int image, bool mips) one;
                lock (jobs)
                {
                    if (visit != mine || todo == null || next >= todo.Count || working >= 3 || Interlocked.Read(ref held) > Held) return;
                    one = todo[next++]; working++;
                }
                HallWork.Post(HallWork.Pictures, () =>
                {
                    try { One(one.resource, one.image, one.mips, mine); } catch (Exception) { }
                    lock (jobs) if (visit == mine) working--;
                    More(mine);
                });
            }
        }
        static void One(string resource, int image, bool mips, int mine)
        {
            byte[] bytes;
            if (image < 0)
            {
                using var s = typeof(HallPictures).Assembly.GetManifestResourceStream(resource); if (s == null) return;
                bytes = new byte[s.Length]; for (int at = 0, n; at < bytes.Length && (n = s.Read(bytes, at, bytes.Length - at)) > 0;) at += n;
            }
            else
            {
                // (only while the model is still ahead: one the build has taken already has decoded its pictures itself)
                if (!StaticGltf.AwaitAhead(resource, out var parsed)) return;
                var (doc, buffer) = parsed; bytes = StaticGltf.ImageBytes(doc, buffer, doc["images"][image]);
            }
            var job = new Job { Mips = mips, Begun = true };
            lock (jobs) { if (visit != mine) return; var key = Key(bytes); if (jobs.ContainsKey(key)) return; jobs[key] = job; }
            WorkerTexture.Prepared made = null;
            try { made = WorkerTexture.Prepare(bytes, null, mips); }
            catch (Exception) { }
            if (made != null) { job.Bytes = made.Data.Length; Interlocked.Add(ref held, job.Bytes); }
            job.Done.SetResult(made);
        }

        /// As ImageConversion.LoadImage(tex, bytes, noLongerReadable).
        internal static bool Load(Texture2D tex, byte[] bytes, bool noLongerReadable)
        {
            bool mips = tex.mipmapCount > 1; ulong key = Key(bytes); Job job;
            if (Log) Debug.Log("PICTURE " + key.ToString("x16") + " " + (mips ? "mips" : "flat") + " " + tex.name);
            lock (jobs) if (jobs.TryGetValue(key, out job)) jobs.Remove(key);
            if (job == null) { if (LoadTrace.Running) missed++; return ImageConversion.LoadImage(tex, bytes, noLongerReadable); }
            double t0 = LoadTrace.NowMs;
            var made = job.Done.Task.Result; Interlocked.Add(ref held, -job.Bytes); More(visit);
            double t1 = LoadTrace.NowMs; waitedMs += t1 - t0;
            if (made == null) return ImageConversion.LoadImage(tex, bytes, noLongerReadable);
            try
            {
                if (job.Mips != mips || !tex.Reinitialize(made.Width, made.Height, made.Format, mips) || tex.mipmapCount != made.Levels) { missed++; return ImageConversion.LoadImage(tex, bytes, noLongerReadable); }
                tex.LoadRawTextureData(made.Data.Ptr, (int)made.Data.Length);
            }
            finally { made.Data.Dispose(); }
            if (WorkerImage.Verify) WorkerTexture.Compare(tex, made, bytes);
            tex.Apply(false, noLongerReadable);
            uploadMs += LoadTrace.NowMs - t1; taken++;
            return true;
        }
        /// For a step that can wait: the picture's work under way (yield it before Load), or null.
        internal static Task Pending(byte[] bytes)
        {
            lock (jobs) return jobs.TryGetValue(Key(bytes), out var job) && !job.Done.Task.IsCompleted ? job.Done.Task : null;
        }
        /// The load is over (or another begins): what nobody took gives its memory back, the workers stop.
        internal static void Forget()
        {
            if (taken + missed > 0) Debug.Log("HALL PICTURES taken " + taken + " (upload " + uploadMs.ToString("F0") + " ms, waited " + waitedMs.ToString("F0") + " ms), decoded here " + missed + ", left " + jobs.Count);
            lock (jobs)
            {
                visit++; todo = null;
                foreach (var job in jobs.Values) { var j = job; j.Done.Task.ContinueWith(t => { t.Result?.Data?.Dispose(); Interlocked.Add(ref held, -j.Bytes); }); }
                jobs.Clear();
            }
            taken = missed = 0; uploadMs = waitedMs = 0;
        }
    }
}
