using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class BuildRoad
{
    public static void Build()
    {
        if (Application.unityVersion != "6000.3.28f1") throw new Exception("Use the game editor 6000.3.28f1");
        const BuildTarget target = BuildTarget.StandaloneWindows64;
        PlayerSettings.SetUseDefaultGraphicsAPIs(target,false);
        PlayerSettings.SetGraphicsAPIs(target,new[]{GraphicsDeviceType.Direct3D11});
        Directory.CreateDirectory("Bundles");
        var map = new AssetBundleBuild {assetBundleName="high-road",assetNames=Array.ConvertAll(AssetDatabase.FindAssets("t:Shader",new[]{"Assets"}),AssetDatabase.GUIDToAssetPath)};
        if (!BuildPipeline.BuildAssetBundles("Bundles",new[]{map},
            BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode,target))
            throw new Exception("High road shader build failed");
        Debug.Log("High road built "+Application.unityVersion);
    }
}
