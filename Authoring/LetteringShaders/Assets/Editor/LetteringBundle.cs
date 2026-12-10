using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class LetteringBundle
{
    public static void Build()
    {
        var target = BuildTarget.StandaloneWindows64;
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
            throw new Exception("Windows Standalone build support is required");
        PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
        PlayerSettings.SetGraphicsAPIs(target, new[] { GraphicsDeviceType.Direct3D11 });
        var paths = new[] { "Assets/LetteringText.shader", "Assets/LetteringBoard.shader", "Assets/LetteringGlow.shader" };
        string[] names = { "StarlightCabaret/LetteringText", "StarlightCabaret/LetteringBoard", "StarlightCabaret/LetteringGlow" };
        for (int i = 0; i < paths.Length; ++i)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(paths[i]);
            if (!shader || shader.name != names[i]) throw new Exception("Unexpected shader in " + paths[i]);
            var errors = ShaderUtil.GetShaderMessages(shader).Where(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).ToArray();
            if (errors.Length > 0) throw new Exception(paths[i] + " " + string.Join("\n", errors.Select(m => m.message + " line " + m.line)));
        }
        var dir = Path.GetFullPath("Bundles");
        Directory.CreateDirectory(dir);
        var map = new AssetBundleBuild { assetBundleName = "starlight-lettering-d3d11", assetNames = paths };
        var manifest = BuildPipeline.BuildAssetBundles(dir, new[] { map }, BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, target);
        if (!manifest || !manifest.GetAllAssetBundles().Contains(map.assetBundleName)) throw new Exception("Failed to build lettering shaders");
        foreach (string path in paths)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
            var errors = ShaderUtil.GetShaderMessages(shader).Where(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).ToArray();
            if (errors.Length > 0) throw new Exception(path + " " + string.Join("\n", errors.Select(m => m.message + " line " + m.line)));
        }
        Debug.Log("Lettering shader bundle ready: " + Application.unityVersion);
    }
}
