using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
var sc = EditorSceneManager.OpenScene("Assets/_Game/Scenes/Level_Reservoir_Final.unity", OpenSceneMode.Additive);
var g = sc.GetRootGameObjects().First(r => r.name == "STEP21_Gameplay").transform;
var sb = new System.Text.StringBuilder();
foreach (Transform c in g) if (c.name.StartsWith("Water") || c.name == "Puddle")
{
    sb.Append(c.name + ": ");
    foreach (var comp in c.GetComponents<Component>()) sb.Append(comp == null ? "MISSING " : comp.GetType().Name + " ");
    var mf = c.GetComponent<MeshFilter>();
    if (mf && mf.sharedMesh) { var m = mf.sharedMesh; sb.Append("| mesh=" + m.name + " path=" + AssetDatabase.GetAssetPath(m) + " v=" + m.vertexCount + " fmt=" + m.indexFormat + " streams=" + string.Join(",", m.GetVertexAttributes().Select(a => a.attribute + ":" + a.format + "x" + a.dimension + "@" + a.stream)) + " readable=" + m.isReadable); }
    var mr = c.GetComponent<MeshRenderer>();
    if (mr) sb.Append(" mats=" + string.Join(",", mr.sharedMaterials.Select(x => x ? x.name + "[" + AssetDatabase.GetAssetPath(x) + "]" : "null")));
    sb.AppendLine();
}
EditorSceneManager.CloseScene(sc, true);
return sb.ToString();
