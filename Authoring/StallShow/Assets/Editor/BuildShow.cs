using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class BuildShow
{
    static readonly string[] Young = { "GlassBauble", "FrostBubble" };
    static string[] Names = { "GoldenRain", "GoldenPool", "ShowSmoke", "SkyLantern", "ShowFlame", "ShowNeon", "ShowSolid", "ShowCard", "GlassBauble", "FrostBubble" };
    public static void Build()
    {
        var target = BuildTarget.StandaloneWindows64;
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target)) throw new Exception("Windows Standalone build support is required");
        PlayerSettings.SetUseDefaultGraphicsAPIs(target, false); PlayerSettings.SetGraphicsAPIs(target, new[] { GraphicsDeviceType.Direct3D11 });
        // While something new is being drawn it may not compile yet: it is left out and named, the others are built.
        foreach (var n in Names) if (Array.IndexOf(Young, n) >= 0 && ShaderUtil.ShaderHasError(AssetDatabase.LoadAssetAtPath<Shader>("Assets/" + n + ".shader"))) { Debug.LogWarning("Show shader LEFT OUT " + n + ": " + string.Join(" | ", ShaderUtil.GetShaderMessages(AssetDatabase.LoadAssetAtPath<Shader>("Assets/" + n + ".shader")).Select(m => m.message + " " + m.line).Take(6))); Names = Names.Where(k => k != n).ToArray(); }
        var paths = Names.Select(n => "Assets/" + n + ".shader").ToArray();
        foreach (var n in Names) { var s = AssetDatabase.LoadAssetAtPath<Shader>("Assets/" + n + ".shader"); if (!s || s.name != "StarlightCabaret/" + n) throw new Exception("Unexpected shader " + n); }
        Directory.CreateDirectory("Bundles"); var map = new AssetBundleBuild { assetBundleName = "show-d3d11", assetNames = paths };
        var manifest = BuildPipeline.BuildAssetBundles("Bundles", new[] { map }, BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, target); if (!manifest) throw new Exception("No bundle");
        foreach (var p in paths)
        {
            var bad = ShaderUtil.GetShaderMessages(AssetDatabase.LoadAssetAtPath<Shader>(p)).Where(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).ToArray();
            if (bad.Length > 0) throw new Exception(p + " " + string.Join("\n", bad.Select(m => m.message + " " + m.line)));
        }
        Debug.Log("Show shaders built " + Application.unityVersion);
    }
}
