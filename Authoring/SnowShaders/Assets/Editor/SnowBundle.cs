using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class SnowBundle
{
    public static void Build()
    {
        var target = BuildTarget.StandaloneWindows64;
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
            throw new Exception("Windows Standalone build support is required");
        PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
        PlayerSettings.SetGraphicsAPIs(target, new[] { GraphicsDeviceType.Direct3D11 });
        // The wind ripples are a normal map (BC5 on Windows), tiling, mipmapped, filtered smoothly.
        var importer = (TextureImporter)AssetImporter.GetAtPath("Assets/SnowRipples.png");
        importer.textureType = TextureImporterType.NormalMap; importer.wrapMode = TextureWrapMode.Repeat;
        importer.mipmapEnabled = true; importer.anisoLevel = 4; importer.filterMode = FilterMode.Trilinear;
        importer.textureCompression = TextureImporterCompression.CompressedHQ; importer.maxTextureSize = 512;
        importer.SaveAndReimport();
        var paths = new[] { "Assets/Snow.shader", "Assets/Spindrift.shader", "Assets/SnowRipples.png" };
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(paths[0]);
        if (!shader || shader.name != "StarlightCabaret/Snow") throw new Exception("Unexpected shader in " + paths[0]);
        foreach (var path in paths.Where(p => p.EndsWith(".shader")))
        {
            var s = AssetDatabase.LoadAssetAtPath<Shader>(path);
            var errors = ShaderUtil.GetShaderMessages(s).Where(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).ToArray();
            if (errors.Length > 0) throw new Exception(path + " " + string.Join("\n", errors.Select(m => m.message + " line " + m.line)));
        }
        var dir = Path.GetFullPath("Bundles");
        Directory.CreateDirectory(dir);
        var map = new AssetBundleBuild { assetBundleName = "starlight-snow-d3d11", assetNames = paths };
        var manifest = BuildPipeline.BuildAssetBundles(dir, new[] { map },
            BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, target);
        if (!manifest || !manifest.GetAllAssetBundles().Contains(map.assetBundleName)) throw new Exception("Failed to build the snow bundle");
        Debug.Log("Snow shader bundle ready: " + Application.unityVersion);
    }
}
