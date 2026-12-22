using System;
using System.Runtime.InteropServices;

namespace StarlightCabaret
{
    /// (2.34.32) Native memory for a worker-made texture: large images are never managed arrays, so making them on a
    /// worker gives the garbage collector nothing to do (a managed 16-48 MB array per texture forced full collections
    /// of the whole heap, each a long frame). Freed after the upload; the finalizer frees one nobody took.
    internal sealed class NativeBuffer : IDisposable
    {
        internal IntPtr Ptr { get; private set; }
        internal readonly long Length;
        internal NativeBuffer(long length) { Length = length; Ptr = Marshal.AllocHGlobal(new IntPtr(length)); }
        NativeBuffer(IntPtr ptr, long length) { Ptr = ptr; Length = length; }
        /// Adopts memory from AllocHGlobal (StbImageSharp's CRuntime.malloc).
        internal static NativeBuffer Adopt(IntPtr ptr, long length) => new NativeBuffer(ptr, length);
        public void Dispose() { var p = Ptr; Ptr = IntPtr.Zero; if (p != IntPtr.Zero) Marshal.FreeHGlobal(p); GC.SuppressFinalize(this); }
        ~NativeBuffer() { var p = Ptr; Ptr = IntPtr.Zero; if (p != IntPtr.Zero) Marshal.FreeHGlobal(p); }
    }

    // (2.34.32) DXT1/DXT5 (BC1/BC3) with box-filtered mips, on a worker thread: what Texture2D.Compress(true) and
    // Apply(true) do on the main thread (100-300 ms for a 2048² atlas). The block encoder follows stb_dxt (Sean Barrett,
    // public domain): endpoints from the colours' principal axis, refined by least squares twice. Input: rows bottom-up
    // as Unity keeps them, RGB (3 bytes) or RGBA (4). Output: every mip level after another, as GetRawTextureData has
    // them for a texture with a full mip chain.
    internal static unsafe class WorkerDxt
    {
        /// Mip levels Unity gives a texture of this size with a full chain.
        internal static int Levels(int w, int h) { int n = 1; while (w > 1 || h > 1) { w = Math.Max(1, w >> 1); h = Math.Max(1, h >> 1); n++; } return n; }

        internal static NativeBuffer Encode(byte* pixels, int width, int height, int channels, bool alpha, bool mips, out int levels)
        {
            levels = mips ? Levels(width, height) : 1;
            int blockBytes = alpha ? 16 : 8;
            long total = 0;
            for (int l = 0, w = width, h = height; l < levels; l++, w = Math.Max(1, w >> 1), h = Math.Max(1, h >> 1)) total += (long)((w + 3) / 4) * ((h + 3) / 4) * blockBytes;
            var output = new NativeBuffer(total);
            byte* outp = (byte*)output.Ptr;
            // the smaller levels go through two scratch buffers (RGBA), level 0 is read where it is
            long half = (long)Math.Max(1, width >> 1) * Math.Max(1, height >> 1) * 4;
            NativeBuffer a = levels > 1 ? new NativeBuffer(half) : null, b = levels > 2 ? new NativeBuffer(Math.Max(4, half / 4)) : null;
            try
            {
                byte* level = pixels; int stride = channels, lw = width, lh = height; long at = 0;
                byte* block = stackalloc byte[64];
                for (int l = 0; l < levels; l++)
                {
                    for (int by = 0; by < (lh + 3) / 4; by++)
                        for (int bx = 0; bx < (lw + 3) / 4; bx++)
                        {
                            for (int y = 0; y < 4; y++)
                                for (int x = 0; x < 4; x++)
                                {
                                    int sx = Math.Min(bx * 4 + x, lw - 1), sy = Math.Min(by * 4 + y, lh - 1);
                                    byte* s = level + (long)stride * (sy * (long)lw + sx); byte* d = block + 4 * (y * 4 + x);
                                    d[0] = s[0]; d[1] = s[1]; d[2] = s[2]; d[3] = stride == 4 ? s[3] : (byte)255;
                                }
                            if (alpha) { AlphaBlock(block, outp + at); at += 8; }
                            ColourBlock(block, outp + at); at += 8;
                        }
                    if (l + 1 < levels)
                    {
                        byte* next = (byte*)(l % 2 == 0 ? a.Ptr : b.Ptr);
                        Half(level, stride, lw, lh, next, 4, out int nw, out int nh);
                        level = next; stride = 4; lw = nw; lh = nh;
                    }
                }
            }
            finally { a?.Dispose(); b?.Dispose(); }
            return output;
        }

        /// Uncompressed: level 0 and every smaller level after it, channels 3 or 4, as Unity lays out a mipped
        /// RGB24/RGBA32 texture's raw data.
        internal static NativeBuffer MipChain(byte* pixels, int width, int height, int channels, out int levels)
        {
            levels = Levels(width, height);
            long total = 0;
            for (int l = 0, w = width, h = height; l < levels; l++, w = Math.Max(1, w >> 1), h = Math.Max(1, h >> 1)) total += (long)w * h * channels;
            var output = new NativeBuffer(total);
            byte* o = (byte*)output.Ptr;
            long first = (long)width * height * channels;
            Buffer.MemoryCopy(pixels, o, total, first);
            byte* src = o; long at = first; int sw = width, sh = height;
            for (int l = 1; l < levels; l++)
            {
                Half(src, channels, sw, sh, o + at, channels, out int nw, out int nh);
                src = o + at; at += (long)nw * nh * channels; sw = nw; sh = nh;
            }
            return output;
        }

        // 2x2 box filter (an odd edge takes its last row/column twice); the output may have its own channel count.
        static void Half(byte* src, int sc, int w, int h, byte* dst, int dc, out int nw, out int nh)
        {
            nw = Math.Max(1, w >> 1); nh = Math.Max(1, h >> 1);
            for (int y = 0; y < nh; y++)
            {
                int y0 = Math.Min(2 * y, h - 1), y1 = Math.Min(2 * y + 1, h - 1);
                for (int x = 0; x < nw; x++)
                {
                    int x0 = Math.Min(2 * x, w - 1), x1 = Math.Min(2 * x + 1, w - 1);
                    byte* p = src + (long)sc * (y0 * (long)w + x0), q = src + (long)sc * (y0 * (long)w + x1), r = src + (long)sc * (y1 * (long)w + x0), t = src + (long)sc * (y1 * (long)w + x1);
                    byte* o = dst + (long)dc * (y * (long)nw + x);
                    for (int k = 0; k < 3; k++) o[k] = (byte)((p[k] + q[k] + r[k] + t[k] + 2) >> 2);
                    if (dc == 4) o[3] = sc == 4 ? (byte)((p[3] + q[3] + r[3] + t[3] + 2) >> 2) : (byte)255;
                }
            }
        }

        // ---- the colour block (stb_dxt's stb__CompressColorBlock, high quality: two refinements) ----
        static int To565(int r, int g, int b) => ((Mul8(r, 31) << 11) | (Mul8(g, 63) << 5) | Mul8(b, 31));
        static int Mul8(int a, int b) { int t = a * b + 128; return (t + (t >> 8)) >> 8; }
        static void From565(int c, int* rgb)
        {
            int rv = (c >> 11) & 31, gv = (c >> 5) & 63, bv = c & 31;
            rgb[0] = (rv << 3) | (rv >> 2); rgb[1] = (gv << 2) | (gv >> 4); rgb[2] = (bv << 3) | (bv >> 2);
        }
        static void Palette(int c0, int c1, int* pal)
        {
            From565(c0, pal); From565(c1, pal + 4);
            for (int k = 0; k < 3; k++) { pal[8 + k] = (2 * pal[k] + pal[4 + k]) / 3; pal[12 + k] = (pal[k] + 2 * pal[4 + k]) / 3; }
        }
        static void ColourBlock(byte* block, byte* output)
        {
            bool solid = true;
            for (int i = 1; i < 16 && solid; i++) if (block[4 * i] != block[0] || block[4 * i + 1] != block[1] || block[4 * i + 2] != block[2]) solid = false;
            int max16, min16; uint mask;
            if (solid) { max16 = min16 = To565(block[0], block[1], block[2]); mask = 0; }
            else
            {
                OptimizeColours(block, out max16, out min16);
                mask = max16 != min16 ? MatchColours(block, max16, min16) : 0;
                for (int pass = 0; pass < 2; pass++)
                {
                    int lastMax = max16, lastMin = min16; uint lastMask = mask;
                    if (Refine(block, ref max16, ref min16, mask)) { if (max16 != min16) mask = MatchColours(block, max16, min16); else { mask = 0; break; } }
                    if (lastMax == max16 && lastMin == min16 && lastMask == mask) break;
                }
            }
            // DXT1 four-colour mode needs c0 > c1
            if (max16 < min16) { int t = max16; max16 = min16; min16 = t; mask ^= 0x55555555; }
            output[0] = (byte)max16; output[1] = (byte)(max16 >> 8); output[2] = (byte)min16; output[3] = (byte)(min16 >> 8);
            output[4] = (byte)mask; output[5] = (byte)(mask >> 8); output[6] = (byte)(mask >> 16); output[7] = (byte)(mask >> 24);
        }
        static uint MatchColours(byte* block, int c0, int c1)
        {
            int* pal = stackalloc int[16]; Palette(c0, c1, pal);
            uint mask = 0;
            for (int i = 15; i >= 0; i--)
            {
                int r = block[4 * i], g = block[4 * i + 1], b = block[4 * i + 2], best = 0, bestD = int.MaxValue;
                for (int k = 0; k < 4; k++)
                {
                    int dr = r - pal[4 * k], dg = g - pal[4 * k + 1], db = b - pal[4 * k + 2], d = dr * dr + dg * dg + db * db;
                    if (d < bestD) { bestD = d; best = k; }
                }
                mask = (mask << 2) | (uint)best;
            }
            return mask;
        }
        static void OptimizeColours(byte* block, out int max16, out int min16)
        {
            int* mu = stackalloc int[3]; int* mn = stackalloc int[3]; int* mx = stackalloc int[3];
            for (int ch = 0; ch < 3; ch++)
            {
                int sum = 0, lo = 255, hi = 0;
                for (int i = 0; i < 16; i++) { int v = block[4 * i + ch]; sum += v; if (v < lo) lo = v; if (v > hi) hi = v; }
                mu[ch] = (sum + 8) >> 4; mn[ch] = lo; mx[ch] = hi;
            }
            double c0 = 0, c1 = 0, c2 = 0, c3 = 0, c4 = 0, c5 = 0;
            for (int i = 0; i < 16; i++)
            {
                int r = block[4 * i] - mu[0], g = block[4 * i + 1] - mu[1], b = block[4 * i + 2] - mu[2];
                c0 += r * r; c1 += r * g; c2 += r * b; c3 += g * g; c4 += g * b; c5 += b * b;
            }
            double vr = mx[0] - mn[0], vg = mx[1] - mn[1], vb = mx[2] - mn[2];
            for (int iter = 0; iter < 4; iter++)
            {
                double r = vr * c0 + vg * c1 + vb * c2, g = vr * c1 + vg * c3 + vb * c4, b = vr * c2 + vg * c4 + vb * c5;
                vr = r; vg = g; vb = b;
            }
            double magn = Math.Max(Math.Abs(vr), Math.Max(Math.Abs(vg), Math.Abs(vb)));
            int axr, axg, axb;
            if (magn < 4.0) { axr = 299; axg = 587; axb = 114; }
            else { magn = 512.0 / magn; axr = (int)(vr * magn); axg = (int)(vg * magn); axb = (int)(vb * magn); }
            int minDot = int.MaxValue, maxDot = int.MinValue, minI = 0, maxI = 0;
            for (int i = 0; i < 16; i++)
            {
                int dot = block[4 * i] * axr + block[4 * i + 1] * axg + block[4 * i + 2] * axb;
                if (dot < minDot) { minDot = dot; minI = i; }
                if (dot > maxDot) { maxDot = dot; maxI = i; }
            }
            max16 = To565(block[4 * maxI], block[4 * maxI + 1], block[4 * maxI + 2]);
            min16 = To565(block[4 * minI], block[4 * minI + 1], block[4 * minI + 2]);
        }
        // the weight of c0 (in thirds) for stored index 0..3
        static int W1(uint i) => i == 0 ? 3 : i == 1 ? 0 : i == 2 ? 2 : 1;
        static bool Refine(byte* block, ref int max16, ref int min16, uint mask)
        {
            int oldMin = min16, oldMax = max16;
            if ((mask ^ (mask << 2)) < 4) // all the same index
            {
                int r = 0, g = 0, b = 0;
                for (int i = 0; i < 16; i++) { r += block[4 * i]; g += block[4 * i + 1]; b += block[4 * i + 2]; }
                r = (r + 8) >> 4; g = (g + 8) >> 4; b = (b + 8) >> 4;
                max16 = min16 = To565(r, g, b);
            }
            else
            {
                double aa = 0, ab = 0, bb = 0; double* ax = stackalloc double[3]; double* bx = stackalloc double[3];
                ax[0] = ax[1] = ax[2] = bx[0] = bx[1] = bx[2] = 0;
                uint m = mask;
                for (int i = 0; i < 16; i++, m >>= 2)
                {
                    int a = W1(m & 3), bw = 3 - a;
                    aa += a * a; ab += a * bw; bb += bw * bw;
                    for (int ch = 0; ch < 3; ch++) { ax[ch] += a * block[4 * i + ch]; bx[ch] += bw * block[4 * i + ch]; }
                }
                double det = aa * bb - ab * ab;
                if (Math.Abs(det) < 1e-6) return false;
                double f = 3.0 / det; // the weights are in thirds
                int r0 = Clamp((int)Math.Round((ax[0] * bb - bx[0] * ab) * f)), g0 = Clamp((int)Math.Round((ax[1] * bb - bx[1] * ab) * f)), b0 = Clamp((int)Math.Round((ax[2] * bb - bx[2] * ab) * f));
                int r1 = Clamp((int)Math.Round((bx[0] * aa - ax[0] * ab) * f)), g1 = Clamp((int)Math.Round((bx[1] * aa - ax[1] * ab) * f)), b1 = Clamp((int)Math.Round((bx[2] * aa - ax[2] * ab) * f));
                max16 = To565(r0, g0, b0); min16 = To565(r1, g1, b1);
            }
            return oldMin != min16 || oldMax != max16;
        }
        static int Clamp(int v) => v < 0 ? 0 : v > 255 ? 255 : v;

        // ---- the alpha block (DXT5: eight levels between the extremes) ----
        static void AlphaBlock(byte* block, byte* output)
        {
            int lo = 255, hi = 0;
            for (int i = 0; i < 16; i++) { int a = block[4 * i + 3]; if (a < lo) lo = a; if (a > hi) hi = a; }
            output[0] = (byte)hi; output[1] = (byte)lo;
            ulong bits = 0;
            if (hi != lo)
            {
                int* levels = stackalloc int[8]; levels[0] = hi; levels[1] = lo;
                for (int k = 1; k < 7; k++) levels[k + 1] = ((7 - k) * hi + k * lo) / 7;
                for (int i = 0; i < 16; i++)
                {
                    int a = block[4 * i + 3], best = 0, bestD = int.MaxValue;
                    for (int k = 0; k < 8; k++) { int d = Math.Abs(a - levels[k]); if (d < bestD) { bestD = d; best = k; } }
                    bits |= (ulong)best << (3 * i);
                }
            }
            for (int k = 0; k < 6; k++) output[2 + k] = (byte)(bits >> (8 * k));
        }
    }
}
