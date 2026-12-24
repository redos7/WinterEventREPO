using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class BuildBulb
{
    public static void Build()
    {
        if (Application.unityVersion != "6000.3.28f1") throw new Exception("Use the game editor 6000.3.28f1");
        const BuildTarget target = BuildTarget.StandaloneWindows64;
        PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
        PlayerSettings.SetGraphicsAPIs(target, new[] { GraphicsDeviceType.Direct3D11 });
        Directory.CreateDirectory("Bundles");
        var paths = Array.ConvertAll(AssetDatabase.FindAssets("t:Shader", new[] { "Assets" }), AssetDatabase.GUIDToAssetPath);
        var map = new AssetBundleBuild { assetBundleName = "bulb-d3d11", assetNames = paths };
        if (!BuildPipeline.BuildAssetBundles("Bundles", new[] { map }, BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, target))
            throw new Exception("Bulb shader build failed");
        foreach (var path in paths)
        {
            var errors = ShaderUtil.GetShaderMessages(AssetDatabase.LoadAssetAtPath<Shader>(path)).Where(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).ToArray();
            if (errors.Length > 0) throw new Exception(path + " " + string.Join("\n", errors.Select(m => m.message + " line " + m.line)));
        }
        Debug.Log("Bulb shader built " + Application.unityVersion);
    }
}
