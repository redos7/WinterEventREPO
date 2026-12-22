using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace StarlightCabaret
{
    // (2.34.40) The twenty-seven painted pages of the places (4096 by 4096 each), decoded from the moment the hall's build
    // begins and made textures one a frame while the rest is built. (Not from the click: the scene is being loaded then and the
    // other workers are at their busiest; measured, that made the join longer, not shorter.)
    //
    // They used to be begun only when the build came to them, three ahead: measured, the build then stood waiting for the
    // decoder for some ten seconds of every join, with nothing else to do. A decoded page is 64 MB, so no more than Ahead
    // are held at once: the next is begun when one has gone to the graphics card.
    internal static class PlacePages
    {
        const int Ahead = 4, Workers = 3;
        sealed class Page { internal string Key, Name; internal byte[] Bytes; internal readonly TaskCompletionSource<WorkerImage> Done = new TaskCompletionSource<WorkerImage>(); internal Texture2D Tex; internal bool Begun, Up; }
        static readonly Dictionary<string, Page> pages = new Dictionary<string, Page>();
        static readonly List<Page> order = new List<Page>();
        static int visit, next, shown, working; static double uploadMs, worstMs; static int ups;
        static bool running;

        internal static void PrepareAhead(params string[] resources)
        {
            Forget(); int mine = visit; running = true;
            Task.Run(() =>
            {
                try
                {
                    foreach (var resource in resources)
                    {
                        var images = Places.PageImages(resource); if (visit != mine) return;
                        lock (pages)
                            for (int i = 0; i < images.Count; i++)
                            {
                                var page = new Page { Key = resource + "#" + i, Name = resource + " atlas " + i, Bytes = images[i] };
                                pages[page.Key] = page; order.Add(page);
                            }
                        More(mine);
                    }
                }
                catch (Exception ex) { Debug.LogWarning("[Starlight Cabaret] Places' pages ahead: " + ex.Message); }
            });
        }
        static void More(int mine)
        {
            while (true)
            {
                Page page;
                lock (pages)
                {
                    if (visit != mine || next >= order.Count || working >= Workers || next - shown >= Ahead) return;
                    page = order[next++]; page.Begun = true; working++;
                }
                HallWork.Post(HallWork.Pages, () =>
                {
                    WorkerImage image = null;
                    if (visit == mine) try { image = WorkerImage.Decode(page.Bytes, alwaysAlpha: true); } catch (Exception) { }
                    lock (pages) if (visit == mine) working--;
                    page.Done.TrySetResult(image);
                    More(mine);
                });
            }
        }
        /// Every frame of a join (HallStaging): the next page that is decoded goes to the graphics card.
        internal static void Tick()
        {
            if (!running) return;
            Page page; lock (pages) page = shown < order.Count ? order[shown] : null;
            if (page == null || !page.Done.Task.IsCompleted) return;
            Raise(page);
        }
        static void Raise(Page page)
        {
            if (page.Up) return;
            page.Up = true; lock (pages) while (shown < order.Count && order[shown].Up) shown++;
            More(visit);
            var image = page.Done.Task.Result; if (image == null) return;
            double t0 = LoadTrace.NowMs;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = page.Name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, ignoreMipmapLimit = true };
            if (image.Upload(tex, null)) page.Tex = tex; else { UnityEngine.Object.Destroy(tex); image.Dispose(); }
            double ms = LoadTrace.NowMs - t0; uploadMs += ms; ups++; if (ms > worstMs) worstMs = ms;
            if (LoadTrace.Running) LoadTrace.Add("place page", ms);
        }
        /// What a step waits on before Take (yield it), or null.
        internal static Task Pending(string resource, int page)
        {
            lock (pages) return pages.TryGetValue(resource + "#" + page, out var p) && p.Begun && !p.Done.Task.IsCompleted ? p.Done.Task : null;
        }
        /// The page's texture, the taker's from now on; null when there is none ahead.
        internal static Texture2D Take(string resource, int index)
        {
            Page page;
            lock (pages)
            {
                if (!pages.TryGetValue(resource + "#" + index, out page)) return null;
                pages.Remove(page.Key);
                if (!page.Begun) { order.Remove(page); return null; }
            }
            if (!page.Done.Task.IsCompleted) return null;
            Raise(page);
            var tex = page.Tex; page.Tex = null; page.Bytes = null; return tex;
        }
        /// The load is over, or left: what nobody took is let go.
        internal static void Forget()
        {
            if (!running) return; running = false;
            if (ups > 0) Debug.Log("PLACE PAGES " + ups + " raised, " + uploadMs.ToString("F0") + " ms in all, the longest " + worstMs.ToString("F0") + " ms; left " + pages.Count);
            lock (pages)
            {
                visit++;
                foreach (var p in order) { if (p.Tex) UnityEngine.Object.Destroy(p.Tex); if (p.Begun && !p.Up) p.Done.Task.ContinueWith(t => t.Result?.Dispose()); }
                pages.Clear(); order.Clear(); next = shown = working = 0; uploadMs = worstMs = 0; ups = 0;
            }
        }
    }
}
