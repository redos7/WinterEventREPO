using System.IO;
using UnityEngine;

namespace StarlightCabaret
{
    /// The bartender's two outfits (64, 65) have pictures of their own, as the host's suits do: the sheet of the older ones has no tile for them.
    internal static class BarOutfits
    {
        static readonly Texture2D[] pictures = new Texture2D[2];
        internal static bool Is(int preset) => preset is ChristmasWardrobe.BartenderFirst or ChristmasWardrobe.BartenderFirst + 1;
        internal static Texture2D Portrait(int preset)
        {
            int k = preset - ChristmasWardrobe.BartenderFirst; if (pictures[k]) return pictures[k];
            pictures[k] = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = "Bartender portrait", wrapMode = TextureWrapMode.Clamp };
            using var s = typeof(BarOutfits).Assembly.GetManifestResourceStream("BarOutfits.portrait" + preset + ".png");
            if (s != null) { using var m = new MemoryStream(); s.CopyTo(m); ImageConversion.LoadImage(pictures[k], m.ToArray(), true); }
            return pictures[k];
        }
        internal static bool IsPortrait(Texture t) { if (t) foreach (var p in pictures) if (ReferenceEquals(t, p)) return true; return false; }
    }
}
