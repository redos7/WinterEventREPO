using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class FestiveBundle
{
    public static void Build()
    {
        var target = BuildTarget.StandaloneWindows64;
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone,target))
            throw new Exception("Windows Standalone build support is required");
        PlayerSettings.SetUseDefaultGraphicsAPIs(target,false);
        PlayerSettings.SetGraphicsAPIs(target,new[]{GraphicsDeviceType.Direct3D11});
        var wardrobe = new[]{"Pippa","Odette","Marta","Vesper","Belle","Kitty","Pixie","Ruby","Cleo","Nyx"};
        // 2.28 (merge of 2.25 and 2.27): the festive surface and spark, the fire's flame (2.25 FireFx) and the wardrobe's ten.
        var paths = new[]{"Assets/Surface.shader","Assets/Spark.shader","Assets/Flame.shader"}
            .Concat(wardrobe.Select(n => "Assets/"+n+".shader")).ToArray();
        var names = new[]{"StarlightCabaret/FestiveSurface","StarlightCabaret/Spark","StarlightCabaret/Flame"}
            .Concat(wardrobe.Select(n => "StarlightCabaret/Wardrobe/"+n)).ToArray();
        for (int i=0; i<paths.Length; ++i)
        {
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(paths[i]);
            if (!shader || shader.name!=names[i]) throw new Exception("Unexpected shader in "+paths[i]);
        }
        var dir = Path.GetFullPath("Bundles");
        Directory.CreateDirectory(dir);
        var map = new AssetBundleBuild {assetBundleName="starlight-festive-d3d11",assetNames=paths};
        var manifest=BuildPipeline.BuildAssetBundles(dir,new[]{map},
            BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode,target);
        if (!manifest || !manifest.GetAllAssetBundles().Contains(map.assetBundleName)) throw new Exception("Failed to build festive shaders");
        foreach (string path in paths)
        {
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(path);
            var errors=ShaderUtil.GetShaderMessages(shader).Where(m=>m.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).ToArray();
            if (errors.Length>0) throw new Exception(path+" "+string.Join("\n",errors.Select(m=>m.message)));
        }
        Debug.Log("Festive shader bundle ready: "+Application.unityVersion);
    }
}
