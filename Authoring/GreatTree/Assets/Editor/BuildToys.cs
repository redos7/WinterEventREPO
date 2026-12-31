using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// The glass figures' one shader in a small bundle of its own (build.py --toys), so that the tree's bundle stays as it was proven.
public static class BuildToys
{
    public static void Build()
    {
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false); PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
        const string path = "Assets/TreeToy.shader"; var s = AssetDatabase.LoadAssetAtPath<Shader>(path); Check(s);
        Directory.CreateDirectory("BundlesToys");
        if (!BuildPipeline.BuildAssetBundles("BundlesToys", new[] { new AssetBundleBuild { assetBundleName = "toys-d3d11", assetNames = new[] { path } } }, BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, BuildTarget.StandaloneWindows64)) throw new Exception("No bundle");
        Check(s); Debug.Log("Tree shaders built " + Application.unityVersion);
    }
    static void Check(Shader s)
    {
        if (!s || s.name != "StarlightCabaret/TreeToy") throw new Exception("TreeToy is missing");
        var bad = ShaderUtil.GetShaderMessages(s).Where(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).ToArray(); if (bad.Length > 0 || ShaderUtil.ShaderHasError(s)) throw new Exception("TreeToy does not compile: " + string.Join(" | ", bad.Select(m => m.message + " " + m.line)));
    }
}
