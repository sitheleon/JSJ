using System.Linq; using System.Text; using UnityEngine; using UnityEditor;
var sb = new StringBuilder();
var b2 = GameObject.Find("STEP21_FloorLayout/B2").transform;
var kinds = b2.GetComponentsInChildren<Transform>(true).Where(t => t.parent == b2).GroupBy(t => System.Text.RegularExpressions.Regex.Replace(t.name, @"\d+", "#")).Select(g => g.Key + " x" + g.Count());
sb.AppendLine("children: " + string.Join(", ", kinds));
foreach (var t in b2.GetComponentsInChildren<Transform>(true).Where(t => t.parent == b2 && t.name.StartsWith("Lamp_"))) sb.AppendLine($"  {t.name} {t.position:F1} comps {string.Join(",", t.GetComponentsInChildren<Component>(true).Select(c => c.GetType().Name).Distinct())}");
// external references into B2
foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
  if (mb == null || mb.transform.IsChildOf(b2)) continue;
  var so = new SerializedObject(mb); var it = so.GetIterator();
  while (it.Next(true)) if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue != null) {
    var o = it.objectReferenceValue; Transform tt = o is Component c ? c.transform : o is GameObject g ? g.transform : null;
    if (tt != null && tt.IsChildOf(b2)) sb.AppendLine($"REF {mb.GetType().Name} on {mb.name}.{it.propertyPath} -> {tt.name}/{tt.parent.name}");
  }
}
// other roots with B2 content
foreach (var t in GameObject.Find("STEP21_FloorLayout").transform.Cast<Transform>()) sb.AppendLine("layout child " + t.name + " " + t.childCount);
foreach (var t in GameObject.Find("LevelGeometry").transform.Cast<Transform>()) sb.AppendLine("LG child " + t.name + " " + t.childCount);
return sb.ToString();
