using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace StarlightCabaret
{
    // (2.34.30) A JPEG/PNG atlas decoded and block-compressed on the main thread costs 100-700 ms a texture (about 10 s of
    // a join's long frames in all). Unity's own result of that — the compressed texture with its mips, exactly as
    // LoadImage + Compress made it — is kept on disk the first time, keyed by the image's bytes and the recipe, and the
    // next join loads those bytes straight back (LoadRawTextureData: a few ms). The texture is the same to the byte;
    // --red-tex-verify proves it by decoding anyway and comparing. Only what is compressed is kept (an uncompressed
    // map would be as large as it is slow to read), and only a texture nobody reads back after (no GetPixels after).
    // The folder belongs to this version of the mod: an older version's is deleted on the first use.
    internal static class TextureCache
    {
        const string Version = "2.34.30";
        static string folder;
        static bool verify, disabled;
        static Task<ConcurrentDictionary<string, byte[]>> ahead;
        internal static int Hits, Misses, Stored, Mismatches;
        internal static double HitMs, MissMs;

        static string Folder
        {
            get
            {
                if (folder != null) return folder;
                var root = Path.Combine(BepInEx.Paths.CachePath, "StarlightCabaret-textures");
                folder = Path.Combine(root, Version);
                try
                {
                    Directory.CreateDirectory(folder);
                    foreach (var old in Directory.GetDirectories(root)) if (Path.GetFileName(old) != Version) Directory.Delete(old, true);
                }
                catch (Exception ex) { Debug.LogWarning("[Starlight Cabaret] Texture cache unavailable: " + ex.Message); disabled = true; }
                return folder;
            }
        }
        internal static void Configure(string[] args)
        {
            verify = args.Contains("--red-tex-verify");
            disabled = args.Contains("--red-tex-nocache");
        }
        /// From the join's click: the cache's files are read on a worker while the connection is made.
        internal static void PrepareAhead()
        {
            if (disabled || ahead != null) return;
            var dir = Folder; if (disabled) return;
            ahead = Task.Run(() =>
            {
                var read = new ConcurrentDictionary<string, byte[]>();
                foreach (var f in Directory.GetFiles(dir, "*.tex")) { try { read[Path.GetFileNameWithoutExtension(f)] = File.ReadAllBytes(f); } catch (Exception) { } }
                return read;
            });
        }
        /// The hall is complete: what was read ahead is let go.
        internal static void Forget()
        {
            if (Hits + Misses > 0)
                Debug.Log("TEX CACHE hits " + Hits + " (" + HitMs.ToString("F0") + " ms) misses " + Misses + " (" + MissMs.ToString("F0") + " ms) stored " + Stored
                    + (verify ? " verified, mismatches " + Mismatches : ""));
            ahead = null; Hits = Misses = Stored = Mismatches = 0; HitMs = MissMs = 0;
        }

        /// LoadImage(tex, bytes, false) then, if compress (given the decoded texture) says so, tex.Compress(highQuality):
        /// from the cache when it has this. The caller's Apply follows as before. False: the image is not readable.
        internal static bool LoadCompressed(Texture2D tex, byte[] bytes, bool highQuality = true, Func<Texture2D, bool> compress = null)
        {
            double t0 = LoadTrace.NowMs; var initial = tex.format; bool mipped = tex.mipmapCount > 1;
            string key = disabled ? null : Key(bytes, tex, highQuality);
            if (key != null && TryRead(key, out var entry) && Restore(tex, entry))
            {
                if (verify) Verify(tex, bytes, highQuality, initial, mipped);
                Hits++; HitMs += LoadTrace.NowMs - t0;
                return true;
            }
            if (!ImageConversion.LoadImage(tex, bytes, false)) return false;
            if (compress != null && !compress(tex)) { MissMs += LoadTrace.NowMs - t0; return true; }
            tex.Compress(highQuality);
            Misses++;
            if (key != null) Write(key, tex);
            MissMs += LoadTrace.NowMs - t0;
            return true;
        }

        static string Key(byte[] bytes, Texture2D tex, bool hq)
        {
            using var sha = SHA256.Create();
            var h = sha.ComputeHash(bytes);
            var recipe = (int)tex.format + "-" + (tex.mipmapCount > 1 ? 1 : 0) + "-" + (hq ? 1 : 0) + "-" + (int)SystemInfo.graphicsDeviceType;
            return BitConverter.ToString(h, 0, 16).Replace("-", "").ToLowerInvariant() + "-" + recipe;
        }
        static bool TryRead(string key, out byte[] entry)
        {
            entry = null;
            var task = ahead;
            if (task != null)
            {
                try { if (task.Result.TryGetValue(key, out entry)) return true; } catch (Exception) { }
            }
            var path = Path.Combine(Folder, key + ".tex");
            try { if (File.Exists(path)) { entry = File.ReadAllBytes(path); return true; } } catch (Exception) { }
            return false;
        }
        // Entry: "SCTX" int width, int height, int format, int mips, long length, data.
        static bool Restore(Texture2D tex, byte[] entry)
        {
            try
            {
                if (entry.Length < 28 || entry[0] != 'S' || entry[1] != 'C' || entry[2] != 'T' || entry[3] != 'X') return false;
                int w = BitConverter.ToInt32(entry, 4), h = BitConverter.ToInt32(entry, 8), format = BitConverter.ToInt32(entry, 12), mips = BitConverter.ToInt32(entry, 16);
                long length = BitConverter.ToInt64(entry, 20);
                if (length != entry.Length - 28 || w <= 0 || h <= 0) return false;
                if (!tex.Reinitialize(w, h, (TextureFormat)format, mips > 1)) return false;
                if (tex.mipmapCount != mips || tex.format != (TextureFormat)format) return false;
                var data = new byte[length]; Buffer.BlockCopy(entry, 28, data, 0, (int)length);
                tex.LoadRawTextureData(data);
                return true;
            }
            catch (Exception ex) { Debug.LogWarning("[Starlight Cabaret] Texture cache: an entry is not used (" + ex.Message + ")"); return false; }
        }
        static void Write(string key, Texture2D tex)
        {
            try
            {
                var data = tex.GetRawTextureData();
                var entry = new byte[28 + data.Length];
                entry[0] = (byte)'S'; entry[1] = (byte)'C'; entry[2] = (byte)'T'; entry[3] = (byte)'X';
                Buffer.BlockCopy(BitConverter.GetBytes(tex.width), 0, entry, 4, 4);
                Buffer.BlockCopy(BitConverter.GetBytes(tex.height), 0, entry, 8, 4);
                Buffer.BlockCopy(BitConverter.GetBytes((int)tex.format), 0, entry, 12, 4);
                Buffer.BlockCopy(BitConverter.GetBytes(tex.mipmapCount), 0, entry, 16, 4);
                Buffer.BlockCopy(BitConverter.GetBytes((long)data.Length), 0, entry, 20, 8);
                Buffer.BlockCopy(data, 0, entry, 28, data.Length);
                var dir = Folder; if (disabled) return;
                // (written off the main thread: atomically, so a half-written file is never read)
                Task.Run(() =>
                {
                    try
                    {
                        var path = Path.Combine(dir, key + ".tex"); var temp = path + "." + Guid.NewGuid().ToString("N") + ".part";
                        File.WriteAllBytes(temp, entry);
                        if (File.Exists(path)) File.Delete(temp); else File.Move(temp, path);
                    }
                    catch (Exception) { }
                });
                Stored++;
            }
            catch (Exception ex) { Debug.LogWarning("[Starlight Cabaret] Texture cache: not stored (" + ex.Message + ")"); }
        }
        static void Verify(Texture2D restored, byte[] bytes, bool hq, TextureFormat initial, bool mipped)
        {
            var fresh = new Texture2D(2, 2, initial, mipped);
            try
            {
                ImageConversion.LoadImage(fresh, bytes, false); fresh.Compress(hq);
                var a = restored.GetRawTextureData(); var b = fresh.GetRawTextureData();
                bool same = a.Length == b.Length && fresh.format == restored.format && fresh.width == restored.width && fresh.height == restored.height;
                for (int i = 0; same && i < a.Length; i++) if (a[i] != b[i]) same = false;
                if (!same) { Mismatches++; Debug.LogWarning("TEX CACHE MISMATCH " + restored.name + " " + fresh.format + "/" + restored.format + " " + b.Length + "/" + a.Length); }
            }
            finally { UnityEngine.Object.Destroy(fresh); }
        }
    }
}
