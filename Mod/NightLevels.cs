using UnityEngine;

namespace StarlightCabaret
{
    // How bright the night is, in one place (2.18: the estate read too bright for a winter midnight). These are the
    // lights that fall on everything at once: the sky's own glow (ambient), the moon and the snow's bounce of it, the
    // faint light that snow, stone and the far range give off so that they never go quite black, the sky seen in
    // anything with a sheen, the painted sky itself, and how far the lamps' light reaches across what they stand
    // among. The lamps' own glass and bulbs, the windows, the garlands, candles, fires and the stage keep their
    // brightness: with the rest of the night turned down they stand out the more.
    internal static class NightLevels
    {
        // The estate's night bounce, the ambient every surface of the venue gets (was .045, .038, .065).
        internal static readonly Color Bounce = new Color(.027f, .023f, .039f);
        // The moon (MoonLight's key, the shafts under the vault) and the blue lamps that stand for its bounce off the
        // snow, against what they were in 2.17.
        internal const float Moonlight = .50f;
        // The sky reflected in the estate (a realtime probe; was .65). At .65 it gave every floor, table and field a
        // pale sheen, as if wet or iced over.
        internal const float Reflections = .30f;
        // Surfaces that glow only enough not to go black (emissive strength up to GlowUpTo: snow, ice, stone, the range,
        // the grounds' models) give off this much of it. The lamps' own glass and bulbs are far stronger and keep theirs.
        internal const float Glow = .50f, GlowUpTo = .2f;
        // The painted sky (the dome with its Milky Way and the far mountains it shows; was white).
        internal const float Sky = .72f;
        // The light the estate's lamps cast on what is round them: room lamps, lanterns, lamp posts, the garlands' pools
        // in the hall (not the candles on the tables, the stage's key light or the fires). Their bulbs are not dimmed.
        internal const float Lamps = .80f;
        // The game's own ambient, from the level (EnvironmentDirector): it lights the players, their faces and what
        // they carry, not the venue (was .24, .25, .30 and, once the eyes adapt, .29, .30, .34). Turned down less than
        // the rest, so that faces still read.
        internal static readonly Color Ambient = new Color(.185f, .195f, .23f), AmbientAdapted = new Color(.225f, .235f, .265f);
        // The game's bloom on the level (was .45): the bulbs and flames bleed a little more light into the dark round them.
        internal const float Bloom = .58f;
    }
}
