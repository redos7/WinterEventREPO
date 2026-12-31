using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class BuildFireworks
{
    static readonly string[] Names = { "SaluteStars", "SaluteSparks", "SaluteSmoke", "SaluteGlow", "SaluteLight", "SaluteHeight", "SaluteFlake", "SaluteBird", "SaluteVeil", "SaluteWheel", "SaluteGalaxy", "SaluteSolid" };
    public static void Build()
    {
        var target = BuildTarget.StandaloneWindows64;
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target)) throw new Exception("Windows Standalone build support is required");
        PlayerSettings.SetUseDefaultGraphicsAPIs(target, false); PlayerSettings.SetGraphicsAPIs(target, new[] { GraphicsDeviceType.Direct3D11 });
        var paths = Names.Select(n => "Assets/" + n + ".shader").ToArray();
        foreach (var n in Names) { var s = AssetDatabase.LoadAssetAtPath<Shader>("Assets/" + n + ".shader"); if (!s || s.name != "StarlightCabaret/" + n) throw new Exception("Unexpected shader " + n); }
        Directory.CreateDirectory("Bundles"); var map = new AssetBundleBuild { assetBundleName = "fireworks-d3d11", assetNames = paths };
        var manifest = BuildPipeline.BuildAssetBundles("Bundles", new[] { map }, BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, target); if (!manifest) throw new Exception("No bundle");
        foreach (var p in paths)
        {
            var bad = ShaderUtil.GetShaderMessages(AssetDatabase.LoadAssetAtPath<Shader>(p)).Where(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).ToArray();
            if (bad.Length > 0) throw new Exception(p + " " + string.Join("\n", bad.Select(m => m.message + " " + m.line)));
        }
        Debug.Log("Firework shaders built " + Application.unityVersion);
    }
}
