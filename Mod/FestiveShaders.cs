using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // Windows is the shipping R.E.P.O. player. Other renderers keep the game's native materials.
    internal static class FestiveShaders
    {
        static bool attempted;
        static readonly Dictionary<string,Shader> shaders = new();
        internal static Shader Wardrobe(string model) => Find("StarlightCabaret/Wardrobe/"+model, Shader.Find("Sprites/Default"));
        internal static Shader Find(string name, Shader fallback)
        {
            if (!attempted) { attempted=true; Load(); }
            return shaders.TryGetValue(name, out var shader) && shader && shader.isSupported ? shader : fallback;
        }
        static void Load()
        {
            if (Application.platform!=RuntimePlatform.WindowsPlayer || GraphicsSettings.currentRenderPipeline ||
                SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11) return;
            LoadBundle("CabaretShaders.festive");
            LoadBundle("CabaretShaders.librarySky");
            LoadBundle("CabaretShaders.finery");
            LoadBundle("CabaretShaders.winterGlass");
            LoadBundle("CabaretShaders.stillWater");
            LoadBundle("CabaretShaders.highRoad");
            LoadBundle("CabaretShaders.bulb");
            LoadBundle("CabaretShaders.silentFilm");
            LoadBundle("CabaretShaders.midnight");
        }
        /// Something few rooms ever show: read when it is first wanted, not with the level.
        internal static void Late(string resource) { Find("", null); if (shaders.Count > 0) LoadBundle(resource); }
        static void LoadBundle(string resource)
        {
            AssetBundle bundle=null;
            try
            {
                using var stream=typeof(FestiveShaders).Assembly.GetManifestResourceStream(resource);
                if (stream==null) return;
                using var copy=new MemoryStream();stream.CopyTo(copy);
                bundle=AssetBundle.LoadFromMemory(copy.ToArray());
                if (!bundle) return;
                foreach (var shader in bundle.LoadAllAssets<Shader>())
                    if (shader) shaders[shader.name] = shader;
            }
            catch(Exception error) { Debug.LogWarning("[Starlight Cabaret] Festive shaders: "+error.Message); }
            finally { if(bundle)bundle.Unload(false); }
        }
    }
}
