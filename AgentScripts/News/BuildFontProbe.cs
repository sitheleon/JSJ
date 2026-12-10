using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using TMPro;
public static class BuildFontProbe {
 public static string Run() {
  AssetDatabase.Refresh();
  var probeType = System.Type.GetType("NewsFontProbe, TmpNewsProbe");
  if (probeType == null) { UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation(); return "probe not compiled yet"; }
  const string path = "Assets/_TmpNewsProbe/NewsFontProbe.unity";
  var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
  var cam = new GameObject("Main Camera", typeof(Camera)); cam.tag = "MainCamera"; cam.GetComponent<Camera>().backgroundColor = new Color(.15f, .18f, .2f); cam.GetComponent<Camera>().clearFlags = CameraClearFlags.SolidColor;
  var go = new GameObject("Probe"); var p = go.AddComponent(probeType);
  probeType.GetField("font").SetValue(p, AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Reservoir/Fonts/SurvivalKoreanSDF.asset"));
  SceneManager_Move(cam, s); SceneManager_Move(go, s);
  EditorSceneManager.SaveScene(s, path); EditorSceneManager.CloseScene(s, true);
  var outDir = @"C:\Users\pxvne\AppData\Local\Temp\claude\s\250142131765\scratchpad\NewsFontBuild";
  var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { path }, locationPathName = outDir + @"\Probe.exe", target = BuildTarget.StandaloneWindows64, options = BuildOptions.None });
  return $"build {r.summary.result} errors {r.summary.totalErrors} size {r.summary.totalSize / 1048576} MB";
 }
 static void SceneManager_Move(GameObject g, UnityEngine.SceneManagement.Scene s) => UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(g, s);
}
