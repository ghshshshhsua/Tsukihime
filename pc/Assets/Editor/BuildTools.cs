using System;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace Moonlit.Editor
{
    public static class BuildTools
    {
        [InitializeOnLoadMethod] static void AutoPrepare() {EditorApplication.delayCall+=()=>{if(!EditorApplication.isPlayingOrWillChangePlaymode&&!File.Exists("Assets/Scenes/Bootstrap.unity"))Prepare();};}
        [MenuItem("Moonlit/Prepare Project")]
        public static void Prepare()
        {
            ConfigureOriginalFonts();
            ConfigureOriginalBranding();
            PlayerSettings.companyName="LocalPrototype";PlayerSettings.productName="Moonlit Chapter 01";
            PlayerSettings.defaultScreenWidth=2560;PlayerSettings.defaultScreenHeight=1440;PlayerSettings.fullScreenMode=FullScreenMode.Windowed;PlayerSettings.runInBackground=true;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.Standalone,ApiCompatibilityLevel.NET_Standard);
            PlayerSettings.colorSpace=ColorSpace.Gamma;
            if(!File.Exists("Assets/Scenes/Bootstrap.unity")) {var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorSceneManager.SaveScene(scene,"Assets/Scenes/Bootstrap.unity");}
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene("Assets/Scenes/Bootstrap.unity",true)};
            AssetDatabase.SaveAssets();Debug.Log("Moonlit project prepared");
        }
        static void ConfigureOriginalFonts()
        {
            foreach(var path in AssetDatabase.FindAssets("t:Font",new[]{"Assets/Resources/Fonts"}).Select(AssetDatabase.GUIDToAssetPath))
            {
                if(AssetImporter.GetAtPath(path) is TrueTypeFontImporter importer&&!importer.includeFontData){importer.includeFontData=true;importer.SaveAndReimport();}
            }
        }
        static void ConfigureOriginalBranding()
        {
            PlayerSettings.SplashScreen.show=false;
            PlayerSettings.SplashScreen.showUnityLogo=false;
            const string path="Assets/Branding/GameIcon.png";
            if(!File.Exists(path))return;
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var icon=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(icon==null)throw new InvalidOperationException("Application icon could not be imported");
            var sizes=PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone,IconKind.Application);
            if(sizes.Length==0)throw new InvalidOperationException("Windows application icon sizes unavailable");
            PlayerSettings.SetIcons(NamedBuildTarget.Standalone,sizes.Select(_=>icon).ToArray(),IconKind.Application);
        }
        [MenuItem("Moonlit/Build Windows Chapter 01")]
        public static void BuildWindows()
        {
            Prepare();var packPath="Assets/StreamingAssets/Chapter01/chapter.json";if(!File.Exists(packPath))throw new FileNotFoundException("Run Tools/prepare_chapter.py before building");
            var pack=JsonUtility.FromJson<Chapter>(File.ReadAllText(packPath));foreach(var media in pack.media)if(!File.Exists(Path.Combine("Assets/StreamingAssets/Chapter01",media.path)))throw new FileNotFoundException(media.path);
            var output=Environment.GetCommandLineArgs().FirstOrDefault(a=>a.StartsWith("--moonlit-build-output="))?.Substring("--moonlit-build-output=".Length)??"Builds/Windows/Moonlit-Chapter01.exe";
            if(Environment.GetCommandLineArgs().Contains("--moonlit-full-story-build"))PlayerSettings.productName="Moonlit Full Story";
            if(Environment.GetCommandLineArgs().Contains("--moonlit-product-build"))PlayerSettings.productName="月姫 -A piece of blue glass moon-";
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{"Assets/Scenes/Bootstrap.unity"},locationPathName=output,target=BuildTarget.StandaloneWindows64,options=BuildOptions.None});
            var text="Result: "+report.summary.result+"\nErrors: "+report.summary.totalErrors+"\nWarnings: "+report.summary.totalWarnings+"\nBytes: "+report.summary.totalSize+"\nProductName: "+PlayerSettings.productName+"\nUnitySplash: "+PlayerSettings.SplashScreen.show+"\nUnityLogo: "+PlayerSettings.SplashScreen.showUnityLogo+"\nIcon: Assets/Branding/GameIcon.png\n";
            var reportPath=Environment.GetCommandLineArgs().FirstOrDefault(a=>a.StartsWith("--moonlit-build-report="))?.Substring("--moonlit-build-report=".Length)??"Reports/unity-build.txt";
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath));File.WriteAllText(reportPath,text);
            if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Unity build failed: "+text);Debug.Log(text);
        }
    }
}
