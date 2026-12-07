using System.Linq; using System.Text; using UnityEngine; using Reservoir;
var sb = new StringBuilder();
foreach (var z in Object.FindObjectsByType<WaterZone>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
  var bc = z.GetComponent<BoxCollider>();
  sb.AppendLine($"ZONE {z.transform.parent?.name}/{z.name} {z.transform.position:F1} size {bc?.size:F1} act {z.gameObject.activeInHierarchy} comps {string.Join(",", z.GetComponents<Component>().Select(c=>c.GetType().Name))}");
}
foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(r => r.name.Contains("Surface") || r.name.Contains("Water"))) if (r.transform.position.y < -3 && r.transform.position.y > -9) sb.AppendLine($"R {r.transform.parent?.name}/{r.name} {r.transform.position:F2} scale {r.transform.lossyScale:F1} mat {r.sharedMaterial?.name} comps {string.Join(",", r.GetComponents<Component>().Select(c=>c.GetType().Name))}");
foreach (var n in new[]{"Mesh_B2_wall","Mesh_B2_floor","Mesh_B2_ceil","Mesh_B2_pillar"}) { var g = GameObject.Find("STEP21_FloorLayout/B2/"+n); sb.AppendLine(n + " " + string.Join(",", g.GetComponent<Renderer>().sharedMaterials.Select(m=>m.name)) + " layer " + g.layer + " static " + g.isStatic); }
var lg = GameObject.Find("LevelGeometry").transform; foreach (Transform t in lg) sb.AppendLine("LG " + t.name + " active " + t.gameObject.activeSelf);
var amb = GameObject.FindObjectsByType<Reservoir.ArtAudioCue>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(a=>a.transform.position.y<-3&&a.transform.position.y>-9); foreach (var a in amb) sb.AppendLine("AMB " + a.transform.parent?.name + "/" + a.name + " " + a.transform.position.ToString("F1"));
return sb.ToString();
