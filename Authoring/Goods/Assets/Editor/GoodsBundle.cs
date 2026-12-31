using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// The Windows/D3D11 bundle of the treats' shaders, for the game's own version of Unity.
public static class GoodsBundle
{
    public static void Build()
    {
        var shaders = Directory.GetFiles("Assets", "*.shader").Select(f => f.Replace('\\', '/')).ToArray(); Directory.CreateDirectory("Bundles"); bool bad = false;
        foreach (var f in shaders) { var s = AssetDatabase.LoadAssetAtPath<Shader>(f); foreach (var m in ShaderUtil.GetShaderMessages(s)) { Debug.Log("GOODS SHADER " + f + ":" + m.line + " " + m.severity + " " + m.message); bad |= m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error; } }
        BuildPipeline.BuildAssetBundles("Bundles", new[] { new AssetBundleBuild { assetBundleName = "goods-d3d11", assetNames = shaders } }, BuildAssetBundleOptions.ForceRebuildAssetBundle | BuildAssetBundleOptions.StrictMode, BuildTarget.StandaloneWindows64);
        foreach (var f in shaders) foreach (var m in ShaderUtil.GetShaderMessages(AssetDatabase.LoadAssetAtPath<Shader>(f))) { Debug.Log("GOODS SHADER " + f + ":" + m.line + " " + m.severity + " " + m.platform + " " + m.message); bad |= m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error; }
        Debug.Log(bad ? "Goods bundle has errors" : "Goods bundle ready: " + Application.unityVersion); if (bad) EditorApplication.Exit(3);
    }
}
