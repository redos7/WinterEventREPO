using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class FoxBundle
{
    public static void Build()
    {
        var target = BuildTarget.StandaloneWindows64; if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target)) throw new Exception("Windows Standalone build support is required");
        PlayerSettings.colorSpace = ColorSpace.Linear; PlayerSettings.SetUseDefaultGraphicsAPIs(target, false); PlayerSettings.SetGraphicsAPIs(target, new[] { GraphicsDeviceType.Direct3D11 });
        var paths = new[] { "FoxFur", "FoxSkin", "FoxEye" }.Select(n => "Assets/" + n + ".shader").ToArray();
        foreach (var path in paths)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(path); if (!shader || shader.name != "StarlightCabaret/" + Path.GetFileNameWithoutExtension(path)) throw new Exception("Unexpected shader in " + path);
            var errors = ShaderUtil.GetShaderMessages(shader).Where(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).ToArray(); if (errors.Length > 0) throw new Exception(path + " " + string.Join("\n", errors.Select(m => m.message)));
        }
        var dir = Path.GetFullPath("Bundles"); Directory.CreateDirectory(dir); var map = new AssetBundleBuild { assetBundleName = "fox-d3d11", assetNames = paths };
        var manifest = BuildPipeline.BuildAssetBundles(dir, new[] { map }, BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, target);
        if (!manifest || !manifest.GetAllAssetBundles().Contains(map.assetBundleName)) throw new Exception("Failed to build the fox's shaders"); Debug.Log("Fox shader bundle ready: " + Application.unityVersion);
    }
}
