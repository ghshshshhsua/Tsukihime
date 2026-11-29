using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.Build.Reporting;
namespace Moonlit.Editor
{
 public static class BuildBlurCandidate
 {
  public static void Build()
  {
   BuildTools.Prepare();PlayerSettings.productName="月姫 -A piece of blue glass moon-";
   const string outputArgument="--moonlit-build-output=";
   var output=Environment.GetCommandLineArgs().FirstOrDefault(arg=>arg.StartsWith(outputArgument,StringComparison.Ordinal))?.Substring(outputArgument.Length)??"../build-final/Tsukihime.exe";
   Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
   var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{"Assets/Scenes/Bootstrap.unity"},locationPathName=output,target=BuildTarget.StandaloneWindows64,options=BuildOptions.None});
   var result=$"Result: {report.summary.result}\nErrors: {report.summary.totalErrors}\nWarnings: {report.summary.totalWarnings}\nBytes: {report.summary.totalSize}\n";
   if(output=="../build-final/Tsukihime.exe")File.WriteAllText("../build-result.txt",result);else Debug.Log(result);
   if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Candidate build failed");
  }
 }
}
