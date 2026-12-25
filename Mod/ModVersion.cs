using Newtonsoft.Json.Linq;

namespace StarlightCabaret
{
    // A mod older than the world does not go in: the world says the version of the mod it was built with ("mod" in its state,
    // Server/src/mod_version.rs), and this says its own with every ping. A newer mod than the world's is fine. What the player
    // reads then, and where the mod is to be had, comes from the server as well ("mod_old"): no address is kept here.
    internal static class ModVersion
    {
        internal static readonly string Own = BepInEx.MetadataHelper.GetMetadata(typeof(CabaretPlugin)).Version.ToString();

        /// The server's words for a mod older than its world; null when it is not.
        internal static (string title, string text)? TooOld(JObject state)
        {
            if (!System.Version.TryParse((string)state["mod"], out var theirs) || !System.Version.TryParse(Own, out var own) || own >= theirs) return null;
            var words = state["mod_old"]?[L.Ru ? "ru" : "en"];
            string title = (string)words?["title"], text = (string)words?["text"];
            return (string.IsNullOrEmpty(title) ? L.T("Обновите мод") : title, string.IsNullOrEmpty(text) ? theirs.ToString() : text.Replace("{yours}", Own));
        }
    }
}
