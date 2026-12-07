using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
string P(Transform t) { var s = t.name; while (t.parent != null) { t = t.parent; s = t.name + "/" + s; } return s; }
var sc = EditorSceneManager.OpenScene("Assets/_Game/Scenes/Level_Reservoir_Final.unity", OpenSceneMode.Additive);
var sb = new System.Text.StringBuilder();
foreach (var r in sc.GetRootGameObjects())
foreach (var t in r.GetComponentsInChildren<Transform>(true))
{
    int n = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
    if (n > 0) sb.AppendLine(n + " " + P(t));
}
EditorSceneManager.CloseScene(sc, true);
return sb.ToString();
