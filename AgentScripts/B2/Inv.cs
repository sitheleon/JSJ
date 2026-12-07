using System.Linq; using System.Text; using UnityEngine; using Reservoir;
var sb = new StringBuilder();
string Path(Transform t, int depth) { var parts = new System.Collections.Generic.List<string>(); while (t != null) { parts.Insert(0, t.name); t = t.parent; } return string.Join("/", parts.Take(depth)); }
var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
// leaf-ish objects with a renderer/collider/behaviour in the B2 band
var inB2 = all.Where(t => t.position.y > -6.5f && t.position.y < -2.0f && (t.GetComponent<Renderer>() || t.GetComponent<Collider>() || t.GetComponent<Light>() || t.GetComponent<AudioSource>() || t.GetComponents<MonoBehaviour>().Length > 0));
foreach (var g in inB2.GroupBy(t => Path(t, 3)).OrderByDescending(g => g.Count())) sb.AppendLine($"{g.Count(),5}  {g.Key}");
sb.AppendLine("--- gameplay behaviours in B2:");
foreach (var m in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(m => m.transform.position.y > -6.5f && m.transform.position.y < -2f).Where(m => m.GetType().Namespace == "Reservoir"))
  { var n = m.GetType().Name; if (n is "EnemyHitbox" or "SpatialAudioOcclusion" or "LightFlicker") continue; sb.AppendLine($"  {n} {Path(m.transform, 9)} {m.transform.position:F1} act {m.gameObject.activeInHierarchy}"); }
return sb.ToString();
