using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class BuildGlass
{
    public static void Build()
    {
        if (Application.unityVersion != "6000.3.28f1") throw new Exception("Use the game editor 6000.3.28f1");
        const BuildTarget target = BuildTarget.StandaloneWindows64;
        PlayerSettings.SetUseDefaultGraphicsAPIs(target,false);
        PlayerSettings.SetGraphicsAPIs(target,new[]{GraphicsDeviceType.Direct3D11});
        Directory.CreateDirectory("Bundles");
        var map = new AssetBundleBuild {assetBundleName="winter-glass",assetNames=new[]{"Assets/Pane.shader","Assets/TownPaint.shader","Assets/TownGlass.shader"}};
        if (!BuildPipeline.BuildAssetBundles("Bundles",new[]{map},
            BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode,target))
            throw new Exception("Winter glass shader build failed");
        Debug.Log("Winter glass built "+Application.unityVersion);
    }
}
