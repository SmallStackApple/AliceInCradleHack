using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class BuildLiquidGlass
{
    public static void Build()
    {
        try
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            const string glass = "Assets/Shaders/LiquidGlass.shader";
            const string blur = "Assets/Shaders/LiquidGlassBlur.shader";
            foreach (var path in new[] { glass, blur })
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
                if (shader == null) throw new Exception("Shader was not imported: " + path);
                if (ShaderUtil.ShaderHasError(shader))
                {
                    foreach (var message in ShaderUtil.GetShaderMessages(shader))
                        Debug.LogError(path + ": " + message.message);
                    throw new Exception("Shader compilation failed: " + path);
                }
            }

            string project = Directory.GetParent(Application.dataPath).FullName;
            string output = Path.Combine(project, "Build");
            Directory.CreateDirectory(output);
            var build = new AssetBundleBuild
            {
                assetBundleName = "liquidglass.bundle",
                assetNames = new[] { glass, blur }
            };
            var manifest = BuildPipeline.BuildAssetBundles(
                output, new[] { build }, BuildAssetBundleOptions.None,
                BuildTarget.StandaloneWindows64);
            if (manifest == null) throw new Exception("BuildAssetBundles returned no manifest");
            Debug.Log("Liquid glass bundle built: " + Path.Combine(output, build.assetBundleName));
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorApplication.Exit(2);
        }
    }
}
