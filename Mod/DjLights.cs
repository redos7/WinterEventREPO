namespace StarlightCabaret
{
    /// (2.30) The DJ panel's lights, in one place: everything the «Свет» block reads or asks goes through here, so the
    /// panel follows the lights contract (content230/lights-contract.md, branch red/230-lights) by changing only this
    /// class. Until that branch is merged: the scenes are the host desk's own list, the DJ may set one only on a world
    /// that says `hall_lights_dj` (none does yet: the buttons stand unavailable and nothing is sent), and the music
    /// reaction control is not shown.
    internal static class DjLights
    {
        /// The world has hall lights at all (else the block is not shown).
        internal static bool Shown=>HallLightScenes.Supported;
        /// The DJ may choose the scene here.
        internal static bool CanSet=>HallLightScenes.Supported&&NativeCabaretClient.Implements("hall_lights_dj");
        internal static string[] Ids=>HallLightScenes.Ids;
        internal static string[] Names=>HallLightScenes.Names;
        /// The scene the world has now.
        internal static string Active=>HallLightScenes.Scene;
        /// What the block says when the DJ may not choose.
        internal static string Unavailable=>L.T("Свет у ведущего: этот сервер не даёт его диджею");
        internal static void Request(string id){if(CanSet)HallLightScenes.Request("scene",id);}
        // The music reaction («Свет под музыку: спокойно / живо / выкл»): HallMusic on red/230-lights.
        internal static bool ModeShown=>false;
        internal static bool CanSetMode=>false;
        internal static string ModeLabel=>"";
        internal static void NextMode(){}
    }
}
