using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class BuildChimes
{
    public static void Build()
    {
        if (Application.unityVersion != "6000.3.28f1")
            throw new InvalidOperationException("Use R.E.P.O. editor 6000.3.28f1 to build Midnight shaders.");
        const BuildTarget target = BuildTarget.StandaloneWindows64;
        PlayerSettings.SetUseDefaultGraphicsAPIs(target,false);
        PlayerSettings.SetGraphicsAPIs(target,new[]{GraphicsDeviceType.Direct3D11});
        Directory.CreateDirectory("Bundles");
        var map = new AssetBundleBuild {assetBundleName="midnight-d3d11",
            assetNames=Array.ConvertAll(AssetDatabase.FindAssets("t:Shader",new[]{"Assets"}),AssetDatabase.GUIDToAssetPath)};
        Array.Sort(map.assetNames,StringComparer.Ordinal);
        if (map.assetNames.Length != 2) throw new InvalidOperationException("Expected two shaders");
        if (!BuildPipeline.BuildAssetBundles("Bundles",new[]{map},
            BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode,target))
            throw new Exception("Midnight shader build failed");
        foreach (var file in map.assetNames)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(file);
            if (ShaderUtil.ShaderHasError(shader)) throw new InvalidDataException(file);
        }
        Debug.Log("Chimes built "+Application.unityVersion);
    }
}
