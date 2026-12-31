using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    /// (2.37) The small pictures of YouTube and VK videos, for the host's queue, the suggestions, the device and the hall's screen:
    /// <the segments' address><id>-card/poster.jpg, from our own server and nowhere else. Asked for by whoever shows one, a few times a
    /// second: that keeps it; what nobody has asked for in a while is let go. Four at a time, read and decoded away from the main thread.
    internal static class VideoPosters
    {
        sealed class Entry { internal Texture2D Texture; internal Sprite Sprite; internal Task<WorkerImage> Coming; internal float Seen, Next; internal int Tries; }
        static readonly Dictionary<string, Entry> all = new(); static readonly List<string> gone = new();
        const int AtOnce = 4, Most = 200_000; const float Kept = 25;
        static Texture2D none; static Sprite noneSprite; static float swept;
        /// The picture, or null while it is not here (yet).
        internal static Texture2D Get(string id) => Ask(id)?.Texture;
        /// The picture, or the drawn stand-in.
        internal static Texture2D Or(string id) { var t = id == null ? null : Get(id); return t ? t : None; }
        internal static Sprite SpriteOr(string id)
        {
            var e = id == null ? null : Ask(id); if (e == null || !e.Texture) { if (!noneSprite) noneSprite = Cut(None); return noneSprite; }
            return e.Sprite ? e.Sprite : e.Sprite = Cut(e.Texture);
        }
        static Sprite Cut(Texture2D t) => Sprite.Create(t, new Rect(0, 0, t.width, t.height), Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect);
        /// How many are held (for the checks).
        internal static int Held => all.Values.Count(e => e.Texture);

        static bool Sound(string id) => !string.IsNullOrEmpty(id) && id.Length <= 40 && id.All(c => c < 128 && (char.IsLetterOrDigit(c) || c == '_' || c == '-'));
        static string[] Bases()
        {
            var s = NativeCabaretClient.World?["screen"]; var first = (string)s?["poster_base"];
            return new[] { first }.Concat((s?["bases"] as JArray)?.Select(b => (string)b) ?? Enumerable.Empty<string>()).Where(b => !string.IsNullOrEmpty(b) && b.EndsWith("/")).Distinct().Take(4).ToArray();
        }
        static Entry Ask(string id)
        {
            if (!Sound(id)) return null; float now = Time.unscaledTime;
            if (!all.TryGetValue(id, out var e)) all[id] = e = new Entry(); e.Seen = now;
            if (e.Coming != null && e.Coming.IsCompleted) Take(id, e);
            if (!e.Texture && e.Coming == null && now >= e.Next && all.Values.Count(x => x.Coming != null) < AtOnce)
            {
                var from = Bases(); if (from.Length > 0) e.Coming = Task.Run(() => Fetch(from, id));
            }
            if (now - swept > 5) Sweep(now); return e;
        }
        static void Take(string id, Entry e)
        {
            var image = e.Coming.Status == TaskStatus.RanToCompletion ? e.Coming.Result : null; e.Coming = null;
            if (image != null)
            {
                var t = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = "Video picture " + id, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                using (image) if (image.Upload(t, null)) { e.Texture = t; e.Tries = 0; return; }
                UnityEngine.Object.Destroy(t);
            }
            e.Next = Time.unscaledTime + Mathf.Min(60, 3 << Mathf.Min(4, e.Tries++));
        }
        /// What nobody looks at any more goes. (Also what came for nobody.)
        internal static void Sweep(float now)
        {
            swept = now; gone.Clear();
            foreach (var pair in all) { var e = pair.Value; if (e.Coming != null && e.Coming.IsCompleted) Take(pair.Key, e); if (now - e.Seen > Kept && e.Coming == null) gone.Add(pair.Key); }
            foreach (string id in gone) { var e = all[id]; if (e.Sprite) UnityEngine.Object.Destroy(e.Sprite); if (e.Texture) UnityEngine.Object.Destroy(e.Texture); all.Remove(id); }
        }
        internal static void Tick() { if (all.Count > 0 && Time.unscaledTime - swept > 5) Sweep(Time.unscaledTime); }

        static WorkerImage Fetch(string[] bases, string id)
        {
            foreach (string b in bases)
            {
                try
                {
                    // (Its own connections: the segments of what plays never wait for a picture.)
                    var request = (HttpWebRequest)WebRequest.Create(b + id + "-card/poster.jpg"); request.Timeout = 8000; request.ReadWriteTimeout = 8000; request.AllowAutoRedirect = false; request.ConnectionGroupName = "pictures";
                    using var response = (HttpWebResponse)request.GetResponse(); if (response.StatusCode != HttpStatusCode.OK) continue;
                    using var input = response.GetResponseStream(); using var data = new MemoryStream(); var block = new byte[8192]; int n;
                    while ((n = input.Read(block, 0, block.Length)) > 0) { if (data.Length + n > Most) return null; data.Write(block, 0, n); }
                    var bytes = data.ToArray(); if (bytes.Length < 300 || bytes[0] != 0xFF || bytes[1] != 0xD8 || !Small(bytes)) return null;
                    return WorkerImage.Decode(bytes);
                }
                catch (Exception) { }
            }
            return null;
        }
        /// A JPEG of no more than 640 x 640, by its own header, before anything decodes it.
        static bool Small(byte[] b)
        {
            for (int i = 2; i + 9 < b.Length;)
            {
                if (b[i] != 0xFF) return false; int m = b[i + 1]; if (m == 0xFF) { i++; continue; }
                if (m >= 0xC0 && m <= 0xC2) { int h = b[i + 5] << 8 | b[i + 6], w = b[i + 7] << 8 | b[i + 8]; return w > 0 && h > 0 && w <= 640 && h <= 640; }
                i += 2 + (b[i + 2] << 8 | b[i + 3]);
            }
            return false;
        }
        /// Where there is no picture: night blue with a pale triangle.
        internal static Texture2D None
        {
            get
            {
                if (none) return none; const int w = 128, h = 72; none = new Texture2D(w, h, TextureFormat.RGB24, false) { name = "Video without a picture", wrapMode = TextureWrapMode.Clamp }; var px = new Color32[w * h];
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    float u = x + .5f - w / 2f, v = Mathf.Abs(y + .5f - h / 2f), inside = Mathf.Min(u + 10, (14 - u - v * 1.6f) / 1.9f), a = Mathf.Clamp01(inside + .5f) * .55f, k = 1 - .45f * new Vector2(u / 64, v / 36).sqrMagnitude;
                    px[y * w + x] = Color.Lerp(new Color(.10f * k, .13f * k, .22f * k), new Color(.75f, .80f, .92f), a);
                }
                none.SetPixels32(px); none.Apply(false, true); return none;
            }
        }
    }
}
