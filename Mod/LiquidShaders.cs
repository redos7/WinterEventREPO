using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The drinks' liquid shaders (Authoring/LiquidShaders, built by the game's own Unity version for Windows/D3D11). Where they
    // cannot be had (another platform or renderer), DrinkLiquid draws the drink as before: a mesh made on the CPU.
    internal static class LiquidShaders
    {
        static bool attempted;
        static Shader opaque,glass,bottle;
        /// The bottle's own (Bottle.shader), or null.
        internal static Shader Bottle{get{For(false);return bottle&&bottle.isSupported?bottle:null;}}
        /// The shader for a kind's drink (in a glass or in an opaque vessel), or null.
        internal static Shader For(bool inGlass)
        {
            if(!attempted){attempted=true;Load();}
            var s=inGlass?glass:opaque;
            return s&&s.isSupported?s:null;
        }
        static void Load()
        {
            if(Application.platform!=RuntimePlatform.WindowsPlayer||GraphicsSettings.currentRenderPipeline||
               SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11) return;
            AssetBundle bundle=null;
            try
            {
                using var stream=typeof(LiquidShaders).Assembly.GetManifestResourceStream("CabaretShaders.liquid");
                if(stream==null)return;
                using var copy=new MemoryStream();stream.CopyTo(copy);
                bundle=AssetBundle.LoadFromMemory(copy.ToArray());
                if(!bundle)return;
                opaque=bundle.LoadAsset<Shader>("Assets/Liquid.shader");
                glass=bundle.LoadAsset<Shader>("Assets/LiquidGlass.shader");
                bottle=bundle.LoadAsset<Shader>("Assets/Bottle.shader");
                Debug.Log("[Starlight Cabaret] Liquid shaders: "+(opaque&&opaque.isSupported)+", "+(glass&&glass.isSupported));
            }
            catch(Exception error){Debug.LogWarning("[Starlight Cabaret] Liquid shaders: "+error.Message);}
            finally{if(bundle)bundle.Unload(false);}
        }
    }
}
