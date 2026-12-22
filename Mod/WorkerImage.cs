using System;
using System.IO;
using System.Linq;
using StbImageSharp;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace StarlightCabaret
{
    // (2.34.32) A JPEG/PNG decoded on a worker thread (StbImageSharp, ThirdParty/), so the main thread only uploads it:
    // ImageConversion.LoadImage decodes on the main thread (a 4096² atlas ~175 ms). Rows are bottom-up as LoadImage
    // leaves them. The pixels stay in the native memory stb decoded them into (NativeBuffer): a managed copy per image
    // made the garbage collector stop the game for whole-heap collections.
    // --red-tex-verify decodes with LoadImage too and logs how far the two decodes are apart (JPEG decoders may differ
    // by a level or two in a few texels; PNG is exact).
    internal sealed unsafe class WorkerImage : IDisposable
    {
        internal int Width, Height; internal bool Alpha; internal NativeBuffer Pixels;
        internal byte* Data => (byte*)Pixels.Ptr;
        static bool configured; static readonly object gate = new object();
        internal static bool Verify;
        internal static void Configure(string[] args) => Verify = args.Contains("--red-tex-verify");
        public void Dispose() { Pixels?.Dispose(); Pixels = null; }

        /// On a worker. Null when the decoder cannot read it (the caller then uses LoadImage).
        /// alwaysAlpha: four channels whatever the file has (a PNG: LoadImage makes every PNG RGBA).
        internal static WorkerImage Decode(byte[] bytes, bool alwaysAlpha = false)
        {
            if (bytes == null) return null;
            lock (gate) { if (!configured) { StbImage.stbi_set_flip_vertically_on_load(1); configured = true; } }
            try
            {
                int want = alwaysAlpha ? 4 : 3, x, y, comp;
                byte* result;
                using (var stream = new MemoryStream(bytes, false))
                {
                    var context = new StbImage.stbi__context(stream);
                    result = StbImage.stbi__load_and_postprocess_8bit(context, &x, &y, &comp, want);
                }
                if (result == null || x <= 0 || y <= 0) return null;
                return new WorkerImage { Width = x, Height = y, Alpha = want == 4, Pixels = NativeBuffer.Adopt(new IntPtr(result), (long)x * y * want) };
            }
            catch (Exception) { return null; }
        }

        /// On the main thread: tex becomes this image (RGB24 or RGBA32, no mips) and is given to the GPU only
        /// (as LoadImage(tex, bytes, true) for a texture made without mips). False: nothing was changed.
        internal bool Upload(Texture2D tex, byte[] source)
        {
            if (Pixels == null || Pixels.Ptr == IntPtr.Zero) return false;
            var format = Alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24;
            if (!tex.Reinitialize(Width, Height, format, false)) return false;
            tex.LoadRawTextureData(Pixels.Ptr, (int)Pixels.Length);
            if (Verify && source != null) Compare(tex, source);
            tex.Apply(false, true);
            Dispose();
            return true;
        }
        void Compare(Texture2D tex, byte[] source)
        {
            var stock = new Texture2D(2, 2, tex.format, false);
            try
            {
                ImageConversion.LoadImage(stock, source, false);
                if (stock.width != tex.width || stock.height != tex.height || stock.format != tex.format) { Debug.LogWarning("TEX DECODE MISMATCH " + tex.name + " " + stock.width + "x" + stock.height + " " + stock.format + " vs " + tex.width + "x" + tex.height + " " + tex.format); return; }
                var a = stock.GetRawTextureData(); var b = tex.GetRawTextureData();
                int differ = 0, worst = 0; long sum = 0;
                for (int i = 0; i < a.Length; i++) { int d = Math.Abs(a[i] - b[i]); if (d > 0) { differ++; sum += d; if (d > worst) worst = d; } }
                Debug.Log("TEX DECODE " + tex.name + " " + tex.width + "x" + tex.height + ": " + differ + " of " + a.Length + " bytes differ, worst " + worst + ", mean " + (differ > 0 ? (sum / (double)differ).ToString("F2") : "0"));
            }
            finally { UnityEngine.Object.Destroy(stock); }
        }
    }
}
