using System.Linq; using System.Text; using UnityEngine; using UnityEngine.SceneManagement; using Reservoir;
var sb = new StringBuilder();
sb.AppendLine("scene " + SceneManager.GetActiveScene().path);
Physics.SyncTransforms();
foreach (var z in Object.FindObjectsByType<StoryZone>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(z => z.name)) {
  var p = z.transform.position; var bc = z.GetComponent<BoxCollider>();
  string ground = Physics.Raycast(p + Vector3.up, Vector3.down, out var h, 6f, ~0, QueryTriggerInteraction.Ignore) ? $"{h.point:F2} {h.collider.name}" : "none";
  // nearby walls in 4 dirs
  string walls = string.Join(" ", new[]{Vector3.forward,Vector3.back,Vector3.left,Vector3.right}.Select(d => Physics.Raycast(p, d, out var w, 12f, ~0, QueryTriggerInteraction.Ignore) ? $"{d}:{w.distance:F1}({w.collider.name})" : $"{d}:-"));
  sb.AppendLine($"{z.name} pos {p:F2} size {bc.size:F1} ground {ground}\n   {walls}");
}
var n = GameObject.Find("LastIncidentNote"); if (n) sb.AppendLine("LastIncidentNote " + n.transform.position.ToString("F2") + " path " + n.transform.parent.name + " col " + (n.GetComponent<Collider>()!=null));
return sb.ToString();
