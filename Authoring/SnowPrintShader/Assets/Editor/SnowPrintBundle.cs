using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Builds Mod/SnowPrints/starlight-snowprint-d3d11 (2.25 steps-c): the SnowPrint shader alone, for Windows/D3D11 (the game's).
// Its own bundle so it never has to be rebuilt together with the snow's (drifts) bundle.
public static class SnowPrintBundle
{
    public static void Build()
    {
        var target = BuildTarget.StandaloneWindows64;
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
            throw new Exception("Windows Standalone build support is required");
        PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
        PlayerSettings.SetGraphicsAPIs(target, new[] { GraphicsDeviceType.Direct3D11 });
        const string path = "Assets/SnowPrint.shader";
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
        if (!shader || shader.name != "StarlightCabaret/SnowPrint") throw new Exception("Unexpected shader in " + path);
        var errors = ShaderUtil.GetShaderMessages(shader).Where(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).ToArray();
        if (errors.Length > 0) throw new Exception(path + " " + string.Join("\n", errors.Select(m => m.message + " line " + m.line)));
        var dir = Path.GetFullPath("Bundles");
        Directory.CreateDirectory(dir);
        var map = new AssetBundleBuild { assetBundleName = "starlight-snowprint-d3d11", assetNames = new[] { path } };
        var manifest = BuildPipeline.BuildAssetBundles(dir, new[] { map },
            BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, target);
        if (!manifest || !manifest.GetAllAssetBundles().Contains(map.assetBundleName)) throw new Exception("Failed to build the snow print bundle");
        Debug.Log("Snow print bundle ready: " + Application.unityVersion);
    }
}
