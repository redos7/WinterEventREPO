using System;
using System.IO;
using UnityEngine;

namespace StarlightCabaret
{
    /// What belongs to this computer and to nobody a mod profile is shared with. Mod managers put ALL of BepInEx/config into a
    /// shared profile (r2modman and Gale: file or code), and from elsewhere in the profile only files ending in .cfg .txt .json
    /// .yml .yaml .ini. So photos, saved room passwords and the guest profile's key (WardrobeProfile) live in
    /// BepInEx/StarlightCabaret, where nothing may ever be named like that. Music, karaoke and the desk's settings stay in the
    /// config: those one wants to share.
    internal static class PrivateFolder
    {
        internal static string Root=>Path.Combine(BepInEx.Paths.BepInExRootPath,"StarlightCabaret");
        internal static string Photos=>Path.Combine(Root,"Photos");

        /// Up to 2.34.100 the photo booth saved into the config. Once, at the start of the game: all of them move over. Never a
        /// reason to fail; what cannot be moved now is tried again next time. (No Exists: under CrossOver it lies, see WardrobeProfile.)
        internal static void TakeOverPhotos()
        {
            string old=Path.Combine(BepInEx.Paths.ConfigPath,"StarlightCabaret","Photos");
            string[] files;
            try{files=Directory.GetFiles(old);}catch(Exception){return;}
            int moved=0,left=0;
            try
            {
                Directory.CreateDirectory(Root);
                try{Directory.Move(old,Photos);Debug.Log("[Starlight Cabaret] "+files.Length+" photos moved out of the config folder");return;}
                catch(IOException){Directory.CreateDirectory(Photos);} // there is a folder already: one by one
                foreach(string file in files)
                {
                    try{File.Move(file,Path.Combine(Photos,Path.GetFileName(file)));moved++;}
                    catch(Exception e) when(e is IOException||e is UnauthorizedAccessException){left++;}
                }
                if(left==0)Directory.Delete(old,false);
            }
            catch(Exception e) when(e is IOException||e is UnauthorizedAccessException)
            {Debug.LogWarning("[Starlight Cabaret] Photos stay in the config folder for now: "+e.GetType().Name);}
            if(moved+left>0)Debug.Log("[Starlight Cabaret] "+moved+" photos moved out of the config folder, "+left+" stay for now");
        }
    }
}
