using System;

namespace StarlightCabaret
{
    /// (2.30) The DJ panel's lights, in one place: everything the «Свет» row reads or asks goes through here, on the lights
    /// contract (content230/lights-contract.md; HallLightScenes and HallMusic from red/230-lights 7244611). On a world
    /// without `hall_lights_dj` (2.29 and older) the scene buttons stand unavailable with the reason and nothing is sent;
    /// the music-reaction control is not shown there.
    internal static class DjLights
    {
        /// The world has hall lights at all (else the row is not shown).
        internal static bool Shown=>HallLightScenes.Supported;
        /// The DJ may choose the scene here.
        internal static bool CanSet=>HallLightScenes.CanSetScene;
        internal static string[] Ids=>HallLightScenes.Ids;
        internal static string[] Names=>HallLightScenes.Names;
        /// (2.30.2) The desk's plate words: one type size for every scene, so the longest is said shorter.
        internal static string Label(int i)=>HallLightScenes.Ids[i]=="slow_dance"?L.T("Медл. танец"):HallLightScenes.Names[i];
        /// (2.30.2) The four new scenes need a world that lists `hall_scenes_more`; elsewhere they stand unavailable.
        internal static bool Available(int i)=>HallLightScenes.Available(HallLightScenes.Ids[i]);
        internal static bool MoreShown=>HallLightScenes.MoreScenes;
        internal static string MoreUnavailable=>HallLightScenes.MoreUnavailable;
        /// The scene the world has now, and one asked for that the world has not said yet.
        internal static string Active=>HallLightScenes.Scene;
        internal static string Asked=>HallLightScenes.AskedScene;
        /// What the row says when the DJ may not choose.
        internal static string Unavailable=>HallLightScenes.DjUnavailable;
        internal static void Request(string id)=>HallLightScenes.RequestScene(id);
        // The music reaction («Свет под музыку: спокойно / живо / выкл»): one press steps to the next mode.
        internal static bool ModeShown=>HallMusic.ModeSupported;
        internal static bool CanSetMode=>HallMusic.CanSetMode;
        static string ModeNow=>HallMusic.AskedMode??HallMusic.Mode;
        internal static string ModeLabel=>HallMusic.ModeLabel+": "+HallMusic.ModeNames[Math.Max(0,Array.IndexOf(HallMusic.ModeIds,ModeNow))].ToLowerInvariant();
        /// (2.30 c) The mode alone, for the toggle's state chip; lit unless the reaction is off.
        internal static string ModeName=>HallMusic.ModeNames[Math.Max(0,Array.IndexOf(HallMusic.ModeIds,ModeNow))];
        internal static bool ModeOn=>ModeNow!="off";
        internal static void NextMode(){if(!CanSetMode)return;int i=Array.IndexOf(HallMusic.ModeIds,ModeNow);HallMusic.RequestMode(HallMusic.ModeIds[(i+1+HallMusic.ModeIds.Length)%HallMusic.ModeIds.Length]);}
    }
}
