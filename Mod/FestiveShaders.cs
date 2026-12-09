using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // Windows is the shipping R.E.P.O. player. Other renderers keep the game's native materials.
    internal static class FestiveShaders
    {
        const string SurfaceName="StarlightCabaret/FestiveSurface", SparkName="StarlightCabaret/Spark", FlameName="StarlightCabaret/Flame";
        static bool attempted;
        static Shader surface,spark,flame;
        internal static Shader Find(string name, Shader fallback)
        {
            if (!attempted) { attempted=true; Load(); }
            var shader=name==SurfaceName?surface:name==SparkName?spark:name==FlameName?flame:null;
            return shader && shader.isSupported ? shader : fallback;
        }
        static void Load()
        {
            if (Application.platform!=RuntimePlatform.WindowsPlayer || GraphicsSettings.currentRenderPipeline ||
                SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11) return;
            AssetBundle bundle=null;
            try
            {
                using var stream=typeof(FestiveShaders).Assembly.GetManifestResourceStream("CabaretShaders.festive");
                if (stream==null) return;
                using var copy=new MemoryStream();stream.CopyTo(copy);
                bundle=AssetBundle.LoadFromMemory(copy.ToArray());
                if (!bundle) return;
                surface=bundle.LoadAsset<Shader>("Assets/Surface.shader");
                spark=bundle.LoadAsset<Shader>("Assets/Spark.shader");
                flame=bundle.LoadAsset<Shader>("Assets/Flame.shader"); // 2.25 (FireFx)
            }
            catch(Exception error) { Debug.LogWarning("[Starlight Cabaret] Festive shaders: "+error.Message); }
            finally { if(bundle)bundle.Unload(false); }
        }
    }
}
