using System.IO;
using System.IO.Compression;
namespace StarlightCabaret
{
    // The two big models (the estate and the quest wing) are stored gzip-compressed in the
    // assembly: together they are most of its size. Everything reads them through here and
    // gets the original bytes, whichever way this build carries them.
    internal static class Packed
    {
        internal static int MainThread = -1;
        internal static bool Has(string resource)
        {
            var assembly = typeof(Packed).Assembly;
            return assembly.GetManifestResourceInfo(resource) != null || assembly.GetManifestResourceInfo(resource + ".gz") != null;
        }
        /// The resource as it was before packing, or null when this build has neither form of it.
        internal static Stream Open(string resource)
        {
            var assembly = typeof(Packed).Assembly;
            var plain = assembly.GetManifestResourceStream(resource);
            if (plain != null) return plain;
            using var packed = assembly.GetManifestResourceStream(resource + ".gz");
            if (packed == null) return null;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            using var unpack = new GZipStream(packed, CompressionMode.Decompress);
            var whole = new MemoryStream();
            unpack.CopyTo(whole);
            whole.Position = 0;
            LoadTrace.Note("unzip " + resource + " " + watch.ElapsedMilliseconds + " ms" + (System.Threading.Thread.CurrentThread.ManagedThreadId == MainThread ? " (main)" : ""));
            return whole;
        }
    }
}
