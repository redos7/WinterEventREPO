using UnityEngine;

namespace StarlightCabaret
{
    // 2.25 pass 4 (stall-e): the market stall's real warm lamps, measured in the stall model's own space (Unity: x across,
    // y up, z out of the back; the counter is at z -0.4 .. -1.5, the hut's walls x +-1.4, z -0.43 .. 1.31, eaves 2.42 m, ridge
    // 3.22 m). Soft and low: the baked glow (MarketStallLife.Glow) carries the stall from afar, these only warm what is near.
    // No shadows; Auto render mode, so they never outrank a lamp that asks to be Important. Off past 35 m or off-screen.
    internal static class StallLamps
    {
        internal const string Ridge = "Stall ridge lamp", Canopy = "Stall canopy lamp";
        internal static readonly Color Warm2800 = new Color(1f, .69f, .42f);
        // under the ridge beam, a little behind the hut's middle: the shelves on the back wall, both side walls, the ceiling
        internal static readonly Vector3 RidgeAt = new Vector3(0, 2.50f, .50f);
        internal const float RidgeLevel = 1.6f, RidgeRange = 3.3f;
        // under the canopy, over the counter's front edge: the counter top, the canopy's underside, a customer's front, the snow
        internal static readonly Vector3 CanopyAt = new Vector3(0, 1.86f, -1.42f);
        internal const float CanopyLevel = 1.75f, CanopyRange = 4.6f;
        // what the lamps (the lantern's 8 m included) can light: if none of it is on screen, they are switched off
        internal static readonly Vector3 LitCentre = new Vector3(0, 1.5f, -1.5f), LitSize = new Vector3(16f, 8f, 17f);

        static BepInEx.Configuration.ConfigEntry<bool> warm;
        /// Config "Graphics / Stall warm lamps" (default on; read live). Off: the stall keeps pass 3's two lights (lantern + one glow).
        internal static bool Warm
        {
            get
            {
                if (warm == null && CabaretPlugin.Active != null)
                    try { warm = CabaretPlugin.Active.Config.Bind("Graphics", "Stall warm lamps", true,
                        "The market stall's soft warm lamps inside (two small lights). Turn off on a weak PC: the stall keeps its baked glow and its lantern."); }
                    catch { }
                return warm == null || warm.Value;
            }
        }

        internal static void Tame(Light l)
        {
            l.renderMode = LightRenderMode.Auto; l.shadows = LightShadows.None; l.bounceIntensity = 0;
        }
    }
}
