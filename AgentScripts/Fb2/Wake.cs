using System.Linq; using System.Text; using UnityEngine; using Reservoir;
var sb = new StringBuilder();
var targets = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(e => e.name.StartsWith("Corridor_Enemy_0")).Select(e => e.gameObject).ToArray();
foreach (var e in targets) sb.AppendLine($"{e.name} pos {e.transform.position:F1} active {e.activeSelf}");
foreach (var m in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
  foreach (var f in m.GetType().GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)) {
    var v = f.GetValue(m); bool hit = false;
    if (v is GameObject g && targets.Contains(g)) hit = true;
    if (v is Component c && c != null && targets.Contains(c.gameObject)) hit = true;
    if (v is System.Collections.IEnumerable en && !(v is string) && !(v is Transform)) foreach (var o in en) { if ((o is GameObject g2 && targets.Contains(g2)) || (o is Component c2 && c2 != null && targets.Contains(c2.gameObject))) hit = true; }
    if (hit && !targets.Contains(m.gameObject)) { var bc = m.GetComponent<BoxCollider>(); sb.AppendLine($"ref {m.GetType().Name} {m.name}.{f.Name} at {m.transform.position:F1}" + (bc ? $" box {bc.bounds.min:F1}-{bc.bounds.max:F1}" : "")); }
  }
}
return sb.ToString();
