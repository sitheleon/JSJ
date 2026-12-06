using System.Linq; using System.Text; using UnityEngine; using UnityEditor;
var sb = new StringBuilder(); int n = 0;
foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
  if (mb == null) { n++; continue; }
  var so = new SerializedObject(mb); var it = so.GetIterator();
  while (it.Next(true)) if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue == null && it.objectReferenceEntityIdValue != default) { sb.AppendLine($"MISSING {mb.name}.{mb.GetType().Name}.{it.propertyPath}"); }
}
return $"null MBs {n}\n" + sb.ToString();
