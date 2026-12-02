using System.Reflection; using System.Text; using UnityEngine; using UnityEditor; using UnityEditor.SceneManagement;
var t = System.Type.GetType("Reservoir.Editor.FloorLayoutPass, Assembly-CSharp-Editor");
var log = (StringBuilder)t.GetField("log", BindingFlags.NonPublic|BindingFlags.Static).GetValue(null); log.Clear();
t.GetMethod("FbLighting", BindingFlags.NonPublic|BindingFlags.Static).Invoke(null, null);
EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene()); EditorSceneManager.SaveOpenScenes(); AssetDatabase.SaveAssets();
return log.ToString();
