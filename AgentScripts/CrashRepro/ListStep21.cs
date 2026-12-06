using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
var s = EditorSceneManager.OpenScene("Assets/_Game/Scenes/Level_Reservoir_Final.unity", OpenSceneMode.Additive);
var g = s.GetRootGameObjects().First(r => r.name == "STEP21_Gameplay");
var sb = new System.Text.StringBuilder();
foreach (Transform c in g.transform) sb.Append(c.name + "(" + c.GetComponentsInChildren<Component>(true).Length + ") ");
sb.AppendLine();
foreach (var grp in g.GetComponentsInChildren<Component>(true).Where(c => c != null).GroupBy(c => c.GetType().FullName).OrderByDescending(x => x.Count()))
    sb.AppendLine(grp.Count() + " " + grp.Key);
sb.AppendLine("missing scripts: " + g.GetComponentsInChildren<Component>(true).Count(c => c == null));
EditorSceneManager.CloseScene(s, true);
return sb.ToString();
