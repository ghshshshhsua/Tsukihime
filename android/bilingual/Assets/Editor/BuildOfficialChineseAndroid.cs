using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
namespace Moonlit.Editor {
 public static class BuildOfficialChineseAndroid {
  public static void Run() {
   var args=Environment.GetCommandLineArgs();
   bool dual=args.Contains("--bilingual");
   string profile=dual?"full-bilingual":"full-balanced-official-cn";
   string abi=args.FirstOrDefault(a=>a.StartsWith("--mobile-abi="))?.Substring("--mobile-abi=".Length)??"x86_64";
   if(!new[]{"x86_64","arm64"}.Contains(abi))throw new ArgumentException("Unknown optimized build variant");
   PlayerSettings.companyName="LocalPrototype";PlayerSettings.bundleVersion=dual?"0.2.15":"0.2.14";PlayerSettings.Android.bundleVersionCode=dual?215:214;PlayerSettings.productName=dual?"月姫 中日双语":"月姫 Full";
   PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,dual?"local.moonlit.bilingual":"local.moonlit.full");
   PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android,ScriptingImplementation.IL2CPP);
   PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.Android,ApiCompatibilityLevel.NET_Standard);
   PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64|AndroidArchitecture.X86_64;
   PlayerSettings.Android.minSdkVersion=AndroidSdkVersions.AndroidApiLevel26;
   PlayerSettings.Android.targetSdkVersion=AndroidSdkVersions.AndroidApiLevel34;
   PlayerSettings.Android.applicationEntry=AndroidApplicationEntry.Activity;
   PlayerSettings.Android.splitApplicationBinary=false;
   PlayerSettings.Android.androidTVCompatibility=false;
   PlayerSettings.defaultInterfaceOrientation=UIOrientation.LandscapeLeft;
   PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android,false);
   PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,new[]{GraphicsDeviceType.OpenGLES3});
   PlayerSettings.colorSpace=ColorSpace.Gamma;PlayerSettings.runInBackground=false;
   // Original UI assets load serialized built-in types dynamically; native stripping removes required classes.
   PlayerSettings.SplashScreen.show=false;PlayerSettings.stripEngineCode=false;
   PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android,ManagedStrippingLevel.Low);
   EditorUserBuildSettings.buildAppBundle=false;
   var plugin=(PluginImporter)AssetImporter.GetAtPath("Assets/Plugins/Android/WebPDecoder.java");
   if(plugin!=null){plugin.SetCompatibleWithAnyPlatform(false);plugin.SetCompatibleWithPlatform(BuildTarget.Android,true);plugin.SaveAndReimport();}
   Directory.CreateDirectory("Builds");
   string name="Moonlit-"+profile;
   const string script="Assets/Resources/ParallelScript.bytes";
   if(File.Exists(script))throw new InvalidOperationException("Unexpected parallel script already in Resources");
   if(dual)File.Copy("ParallelScript.bytes",script);
   try {
   if(dual)AssetDatabase.ImportAsset(script,ImportAssetOptions.ForceSynchronousImport);
   var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{"Assets/Scenes/Bootstrap.unity"},locationPathName="Builds/"+name+".apk",target=BuildTarget.Android,options=BuildOptions.None});
   File.WriteAllText("Builds/"+name+"-result.txt","Result: "+report.summary.result+"\nErrors: "+report.summary.totalErrors+"\nWarnings: "+report.summary.totalWarnings+"\nBytes: "+report.summary.totalSize);
   if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Android build failed: "+name);
   }finally{if(dual)AssetDatabase.DeleteAsset(script);}
  }
 }
}
