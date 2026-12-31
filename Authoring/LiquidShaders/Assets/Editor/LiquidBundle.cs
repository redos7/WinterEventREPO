using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class LiquidBundle
{
    public static void Build()
    {
        var target = BuildTarget.StandaloneWindows64;
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone,target))
            throw new Exception("Windows Standalone build support is required");
        PlayerSettings.SetUseDefaultGraphicsAPIs(target,false);
        PlayerSettings.SetGraphicsAPIs(target,new[]{GraphicsDeviceType.Direct3D11});
        var paths = new[]{"Assets/Liquid.shader","Assets/LiquidGlass.shader","Assets/Bottle.shader"};
        string[] names = {"StarlightCabaret/Liquid","StarlightCabaret/LiquidGlass","StarlightCabaret/Bottle"};
        for (int i=0; i<paths.Length; ++i)
        {
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(paths[i]);
            if (!shader || shader.name!=names[i]) throw new Exception("Unexpected shader in "+paths[i]);
        }
        var dir = Path.GetFullPath("Bundles");
        Directory.CreateDirectory(dir);
        var map = new AssetBundleBuild {assetBundleName="starlight-liquid-d3d11",assetNames=paths};
        var manifest=BuildPipeline.BuildAssetBundles(dir,new[]{map},
            BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode,target);
        if (!manifest || !manifest.GetAllAssetBundles().Contains(map.assetBundleName)) throw new Exception("Failed to build liquid shaders");
        foreach (string path in paths)
        {
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(path);
            var errors=ShaderUtil.GetShaderMessages(shader).Where(m=>m.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).ToArray();
            if (errors.Length>0) throw new Exception(path+" "+string.Join("\n",errors.Select(m=>m.message)));
        }
        Debug.Log("Liquid shader bundle ready: "+Application.unityVersion);
    }
}
