#if UNITY_EDITOR
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
namespace Reservoir.Editor {
public static class Step07IntroBuild {
 public static void BuildRelease(){
  var scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray();
  if(scenes.Length<2||!scenes[0].EndsWith("MainMenu.unity")||!scenes[1].EndsWith("Level_Reservoir_Final.unity"))throw new System.InvalidOperationException("Unexpected scene order.");
  var path="Builds/Windows/Reservoir/Reservoir.exe";Directory.CreateDirectory(Path.GetDirectoryName(path));
  var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=scenes,locationPathName=path,target=BuildTarget.StandaloneWindows64,options=BuildOptions.None});
  Debug.Log("STEP07 INTRO BUILD "+report.summary.result+" errors="+report.summary.totalErrors+" warnings="+report.summary.totalWarnings);
  if(report.summary.result!=BuildResult.Succeeded||report.summary.totalErrors>0)throw new System.Exception("Release build failed.");
 }
}
}
#endif
