using System.Linq; using UnityEngine; using UnityEditor; using Reservoir;
var p = Object.FindAnyObjectByType<MainPumpController>(FindObjectsInactive.Include);
var so = new SerializedObject(p); var sb = new System.Text.StringBuilder();
string Path(Transform x) { var s = x.name; while (x.parent) { x = x.parent; s = x.name + "/" + s; } return s; }
foreach (var n in new[] { "runningIndicator", "stoppedIndicator", "switchHandle", "statusText" }) { var o = so.FindProperty(n).objectReferenceValue; sb.AppendLine(n + " = " + (o is Component c ? Path(c.transform) : o is GameObject g ? Path(g.transform) + " active " + g.activeSelf : "null")); }
foreach (var t in p.GetComponentsInChildren<Transform>(true).Where(t => t.parent == p.transform)) sb.AppendLine($"  {t.name} act {t.gameObject.activeSelf} lp {t.localPosition:F3}");
foreach (var r in Object.FindObjectsByType<Renderer>().Where(r => Vector3.Distance(r.bounds.center, p.transform.TransformPoint(-.92f, 1.13f, .3f)) < .12f)) sb.AppendLine("near ON lamp: " + Path(r.transform));
return sb.ToString();
