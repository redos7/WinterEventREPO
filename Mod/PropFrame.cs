namespace StarlightCabaret
{
    /// How many props there are and which one an entry is about, in the prop stream (event 188, NP01). Up to 255 the two bytes for each are what they always were; past that (2.38: the bar's
    /// glasses) the count's two high bits stand over the number of entries (at most 40), an index' upper four over its flags (one bit asleep, three for up to four holders).
    /// The adapter writes it: ServerHost/adapter/native_props.hpp. Checked by ci/glass-tests with the same bytes as its own test.
    internal static class PropFrame
    {
        internal const int Most = 1023, EntriesMost = 40;
        internal static int Props(byte count, byte entries) => count | entries >> 6 << 8;
        internal static int Entries(byte entries) => entries & 63;
        internal static int Index(byte index, byte flags) => index | flags >> 4 << 8;
        internal static bool Asleep(byte flags) => (flags & 1) != 0;
        internal static int Holders(byte flags) => flags >> 1 & 7;
    }
}
