using System;using System.IO;using System.Linq;using UnityEditor;using UnityEngine;using UnityEngine.Rendering;
/// The three shaders of the cocktails for the game (Windows, Direct3D 11): Bundles/cocktail-d3d11.
public static class CocktailBundle
{
    public static void Build()
    {
        try
        {
            const BuildTarget target=BuildTarget.StandaloneWindows64;if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone,target))throw new Exception("Windows Standalone build support is required");
            PlayerSettings.colorSpace=ColorSpace.Linear;PlayerSettings.SetUseDefaultGraphicsAPIs(target,false);PlayerSettings.SetGraphicsAPIs(target,new[]{GraphicsDeviceType.Direct3D11});
            var paths=new[]{"Assets/Cocktail.shader","Assets/CocktailMist.shader","Assets/CocktailFlame.shader"};var dir=Path.GetFullPath("Bundles");Directory.CreateDirectory(dir);
            var made=BuildPipeline.BuildAssetBundles(dir,new[]{new AssetBundleBuild{assetBundleName="cocktail-d3d11",assetNames=paths}},BuildAssetBundleOptions.ChunkBasedCompression|BuildAssetBundleOptions.StrictMode,target);
            if(!made||!made.GetAllAssetBundles().Contains("cocktail-d3d11"))throw new Exception("the bundle was not built");
            foreach(var p in paths)foreach(var m in ShaderUtil.GetShaderMessages(AssetDatabase.LoadAssetAtPath<Shader>(p)))if(m.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)throw new Exception(p+" line "+m.line+" "+m.message);
            Debug.Log("STUDIO bundle ready: "+Application.unityVersion+" "+new FileInfo(Path.Combine(dir,"cocktail-d3d11")).Length);EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogError("STUDIO BUNDLE FAILED "+e);EditorApplication.Exit(3);}
    }
}
