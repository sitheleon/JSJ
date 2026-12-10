using System.Linq; using System.Text; using UnityEngine; using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine.SceneManagement; using Reservoir;
var sb = new StringBuilder();
sb.AppendLine("scene " + SceneManager.GetActiveScene().path + " dirty " + SceneManager.GetActiveScene().isDirty);
string Path(Transform t) { var p = t.name; while (t.parent) { t = t.parent; p = t.name + "/" + p; } return p; }
foreach (var p in Object.FindObjectsByType<MainPumpController>(FindObjectsInactive.Include)) {
  sb.AppendLine($"PUMP {Path(p.transform)} pos {p.transform.position:F2} rot {p.transform.eulerAngles:F0}");
  foreach (var t in p.GetComponentsInChildren<Transform>(true)) sb.AppendLine($"   {t.name} lp {t.localPosition:F2} ls {t.localScale:F2} act {t.gameObject.activeSelf} {string.Join(",", t.GetComponents<Component>().Where(c => !(c is Transform)).Select(c => c.GetType().Name))}");
}
foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Where(t => t.name.Contains("PumpVisual") || t.name.StartsWith("PumpHum")))
  sb.AppendLine($"VIS {Path(t)} pos {t.position:F2} act {t.gameObject.activeInHierarchy}");
return sb.ToString();
