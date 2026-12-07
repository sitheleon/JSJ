using System.Linq; using System.Text; using UnityEngine; using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine.SceneManagement; using Reservoir;
var sb = new StringBuilder();
if (SceneManager.GetActiveScene().path != "Assets/_Game/Scenes/Level_Reservoir_Final.unity") EditorSceneManager.OpenScene("Assets/_Game/Scenes/Level_Reservoir_Final.unity");
string Path(Transform t) { var p = t.name; while (t.parent) { t = t.parent; p = t.name + "/" + p; } return p; }
foreach (var v in Object.FindObjectsByType<ValveController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
  var so = new SerializedObject(v); var h = so.FindProperty("handle").objectReferenceValue as Transform;
  sb.AppendLine($"VALVE {Path(v.transform)} pos {v.transform.position:F2} rot {v.transform.eulerAngles:F0} handle {(h ? Path(h) : "null")} src {PrefabUtility.GetCorrespondingObjectFromSource(v.gameObject)?.name}");
  foreach (var t in v.GetComponentsInChildren<Transform>(true).Take(30)) sb.AppendLine($"   {t.name} lp {t.localPosition:F2} ls {t.localScale:F2} act {t.gameObject.activeSelf} {string.Join(",", t.GetComponents<Component>().Where(c => !(c is Transform)).Select(c => c.GetType().Name))}");
}
var named = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name.ToLower().Contains("valve") && t.GetComponentInParent<ValveController>(true) == null).ToArray();
sb.AppendLine("other 'valve' objects: " + named.Length);
foreach (var t in named.Take(60)) sb.AppendLine($"  {Path(t)} act {t.gameObject.activeInHierarchy} src {PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)?.name} r {t.GetComponentsInChildren<Renderer>(true).Length}");
var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Assets/Valve 1/industrial_valve.glb");
sb.AppendLine("NEW asset " + (asset ? asset.name : "null"));
if (asset) { foreach (var t in asset.GetComponentsInChildren<Transform>(true)) { int d = 0; var q = t; while (q.parent) { d++; q = q.parent; } sb.AppendLine(new string(' ', d * 2) + t.name + " lp " + t.localPosition.ToString("F3") + " lr " + t.localEulerAngles.ToString("F0") + " ls " + t.localScale.ToString("F3") + " " + string.Join(",", t.GetComponents<Component>().Where(c => !(c is Transform)).Select(c => c.GetType().Name))); }
  foreach (var r in asset.GetComponentsInChildren<Renderer>(true)) sb.AppendLine("  R " + r.name + " b " + r.bounds.center.ToString("F3") + " size " + r.bounds.size.ToString("F3") + " mats " + string.Join("/", r.sharedMaterials.Select(m => m ? m.name : "null")));
  sb.AppendLine("clips " + string.Join(",", AssetDatabase.LoadAllAssetsAtPath("Assets/_Game/Assets/Valve 1/industrial_valve.glb").OfType<AnimationClip>().Select(c => c.name + ":" + c.length)));
}
return sb.ToString();
