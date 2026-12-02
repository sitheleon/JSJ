using UnityEngine; using System.Linq; using System.Text;
var sb = new StringBuilder();
foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
{
  var m = r.sharedMaterial; if (m == null) continue;
  if (m.name.Contains("spray") || m.name.Contains("Spray") || m.name.Contains("clue") || r.name.Contains("Spray"))
  { var t = r.transform; string path = t.name; while (t.parent != null) { t = t.parent; path = t.name + "/" + path; } sb.AppendLine($"{path} mat {m.name} pos {r.transform.position:F1} act {r.gameObject.activeInHierarchy}"); }
}
return sb.ToString();
