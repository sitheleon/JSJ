using System.Linq; using System.Text; using UnityEngine; using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine.SceneManagement; using Reservoir;
var sb = new StringBuilder();
string Path(Transform t) { var p = t.name; while (t.parent) { t = t.parent; p = t.name + "/" + p; } return p; }
var fp = Object.FindAnyObjectByType<FlashlightPickup>(FindObjectsInactive.Include);
sb.AppendLine($"pickup {Path(fp.transform)} pos {fp.transform.position:F2} rot {fp.transform.eulerAngles:F0} active {fp.gameObject.activeInHierarchy}");
foreach (var t in fp.GetComponentsInChildren<Transform>(true)) sb.AppendLine($"  {t.name} lp {t.localPosition:F2} lr {t.localEulerAngles:F0} ls {t.localScale:F2} {string.Join(",", t.GetComponents<Component>().Where(c => !(c is Transform)).Select(c => c.GetType().Name + (c is Light l ? $"({l.type} r{l.range:F1} i{l.intensity:F1} spot{l.spotAngle:F0})" : "")))}");
var p = fp.transform.position + Vector3.up * .5f;
foreach (var d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right }) sb.AppendLine($"  ray {d} hit {(Physics.Raycast(p, d, out var h, 30f, ~0, QueryTriggerInteraction.Ignore) ? h.distance.ToString("F2") + " " + h.collider.name : "none")}");
var fm = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(m => m.GetType().Name.Contains("Incident") || m.GetType().Name.Contains("Scare") || m.GetType().Name.Contains("JumpScare")).ToArray();
foreach (var m in fm) { float dist = Vector3.Distance(m.transform.position, fp.transform.position); if (dist < 25) sb.AppendLine($"near {m.GetType().Name} {Path(m.transform)} d {dist:F1} pos {m.transform.position:F2}"); }
foreach (var m in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
  var f = m.GetType().GetFields().FirstOrDefault(x => x.FieldType == typeof(FlashlightPickup)); if (f != null) sb.AppendLine($"ref by {m.GetType().Name} {Path(m.transform)}.{f.Name}");
}
var player = Object.FindAnyObjectByType<ReservoirFirstPersonController>(); sb.AppendLine("player start " + player.transform.position.ToString("F1"));
return sb.ToString();
