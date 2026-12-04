using UnityEngine;

namespace StarlightCabaret
{
    // How the night is lit, in one place. 2.18 first turned the whole night down (it read too bright for a winter
    // midnight), the moon with the rest: it read as a dim evening, not as moonlight. Under a moon the moon is the light:
    // what faces it, the snow above all, is bright and a little silver, its shadows are long, sharp and deep blue, and
    // the rest of the night is lit only by the sky, low and blue. The lamps' own glass and bulbs, the windows, the
    // garlands, candles, fires and the stage keep their brightness: warm against the blue they stand out the more.
    internal static class NightLevels
    {
        // The moon (MoonLight's key): a cool white, bluer than lamplight but not deep blue, as the snow's own paint is
        // blue already (a blue moon on blue snow read as paint, not as snow in moonlight). Was .58 in 2.17, .29 in 2.18's
        // first darkening.
        internal static readonly Color MoonColour = new Color(.74f, .84f, 1f);
        internal const float MoonKey = .56f;
        // How much of the moon its shadows keep out (1: only the sky's light gets in). At .88 they read grey.
        internal const float MoonShadow = .96f;
        // The moon's stand-ins: the pale shafts in the air under the vault and the blue light at the hall's east
        // casements, against what they were in 2.17.
        internal const float Moonlight = .50f;
        // The blue lamps low over the far fields that stood in for the moon's light off the snow (2.17: 1, 2.18 at
        // first .5). With a real moon and a blue sky light they only made blue pools in its light.
        internal const float SnowReturn = .15f;
        // What lights everything the moon does not: the sky. Every surface of the estate gets this much (was a dim
        // mauve .027, .023, .039): low, and blue, so that the shadow side of a wall and the shadows on the snow are
        // deep blue, not grey and not black.
        internal static readonly Color SkyFill = new Color(.008f, .015f, .050f);
        // The estate's packed snow ("Ice blue" on the plain, the drifts and the embankment): the map painted it a dark
        // slate blue (.19, .27, .40 linear) that no moonlight could make read as snow. Lighter and a little less blue;
        // where the same paint is ice or stone (the icehouse, the mirrors, the station's walls, the courtyard's plinth,
        // the creek's frost) it keeps the map's colour.
        internal static readonly Color PackedSnow = new Color(.30f, .38f, .50f);
        // The sky reflected in the estate (a realtime probe; was .65). At .65 it gave every floor, table and field a
        // pale sheen, as if wet or iced over.
        internal const float Reflections = .30f;
        // Surfaces that glow only enough not to go black (emissive strength up to GlowUpTo: snow, ice, stone, the range,
        // the grounds' models) give off this much of it (2.17: 1). The sky light does that work now, in blue: a grey glow
        // as strong as the shadows themselves turned them grey. The lamps' own glass and bulbs keep theirs.
        internal const float Glow = .20f, GlowUpTo = .2f;
        // The painted sky (the dome with its Milky Way and the far mountains it shows; was white).
        internal const float Sky = .72f;
        // The light the estate's lamps cast on what is round them: room lamps, lanterns, lamp posts, the garlands' pools
        // in the hall (not the candles on the tables, the stage's key light or the fires). Their bulbs are not dimmed.
        // Nearly as in 2.17 (2.18 at first .80): on moonlit snow a lamp's warm pool has to hold its own.
        internal const float Lamps = .95f;
        // Lamp posts and lanterns out on the snow (the grounds' posts, the courtyard's lanterns, the line's lanterns and
        // markers, the halts' lanterns, the snow shed's oil lamps). The moon now makes the snow round them bright and the
        // snow is paler: at .95 their warm pools lost about half their warm ground (light audit, 2.18 moonlight) and the
        // lamps stood out only as bulbs. Brighter than indoors and than 2.17, so a pool reads warm on moonlit snow.
        internal const float LampsOutdoors = 1.35f;
        // The game's own ambient (EnvironmentDirector): it lights the players, their faces and what they carry, not the
        // venue. Out of doors it is the sky's, bluer and lower than the stock .30, .30, .34 (the moon lights faces now);
        // under a roof (the hall, the station) and in the quest wing it stays as it was.
        internal static readonly Color Ambient = new Color(.20f, .235f, .32f), AmbientIndoors = new Color(.30f, .30f, .34f);
        // The game's bloom on the level (was .45): the bulbs and flames bleed a little more light into the dark round them.
        internal const float Bloom = .58f;
    }
}
