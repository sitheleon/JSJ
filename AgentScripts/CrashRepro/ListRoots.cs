using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
var s = EditorSceneManager.OpenScene("Assets/_Game/Scenes/Level_Reservoir_Final.unity", OpenSceneMode.Additive);
var sb = new System.Text.StringBuilder();
foreach (var r in s.GetRootGameObjects())
{
    sb.AppendLine(r.name + " children=" + r.transform.childCount + " comps=" + r.GetComponentsInChildren<Component>(true).Length);
    foreach (Transform c in r.transform)
        sb.AppendLine("   " + c.name + " comps=" + c.GetComponentsInChildren<Component>(true).Length);
}
EditorSceneManager.CloseScene(s, true);
return sb.ToString();
