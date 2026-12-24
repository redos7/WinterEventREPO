using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Builds Mod/SnowSplats/starlight-snowsplat-d3d11 (2.34.67): the SnowSplat shader, for Windows/D3D11 (the game's).
// Its own bundle so it never has to be rebuilt together with the snow's or the prints.
public static class SnowSplatBundle
{
    public static void Build()
    {
        var target = BuildTarget.StandaloneWindows64;
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
            throw new Exception("Windows Standalone build support is required");
        PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
        PlayerSettings.SetGraphicsAPIs(target, new[] { GraphicsDeviceType.Direct3D11 });
        var paths = new[] { ("Assets/SnowSplat.shader", "StarlightCabaret/SnowSplat") };
        foreach (var (path, name) in paths)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
            if (!shader || shader.name != name) throw new Exception("Unexpected shader in " + path);
            var errors = ShaderUtil.GetShaderMessages(shader).Where(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).ToArray();
            if (errors.Length > 0) throw new Exception(path + " " + string.Join("\n", errors.Select(m => m.message + " line " + m.line)));
        }
        var dir = Path.GetFullPath("Bundles");
        Directory.CreateDirectory(dir);
        var map = new AssetBundleBuild { assetBundleName = "starlight-snowsplat-d3d11", assetNames = paths.Select(p => p.Item1).ToArray() };
        var manifest = BuildPipeline.BuildAssetBundles(dir, new[] { map },
            BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, target);
        if (!manifest || !manifest.GetAllAssetBundles().Contains(map.assetBundleName)) throw new Exception("Failed to build the snow splat bundle");
        Debug.Log("Snow splat bundle ready: " + Application.unityVersion);
    }
}
