using System.Linq; using System.Text; using UnityEngine; using Reservoir;
var sb = new StringBuilder();
foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include).Where(c => c.name.StartsWith("Water_") && c.bounds.center.y < -10)) sb.AppendLine($"W {c.name} {c.bounds.center:F1} {c.bounds.size:F1}");
foreach (var z in Object.FindObjectsByType<MissionZoneTrigger>(FindObjectsInactive.Include)) { var b = z.GetComponent<Collider>(); sb.AppendLine($"MZ {z.name} {(b? b.bounds.center : z.transform.position):F1} {(b? b.bounds.size: Vector3.zero):F1}"); }
foreach (var z in Object.FindObjectsByType<ZoneEnemyWave>(FindObjectsInactive.Include)) { var b = z.GetComponent<Collider>(); sb.AppendLine($"ZW {z.name} {(b? b.bounds.center : z.transform.position):F1} {(b? b.bounds.size: Vector3.zero):F1}"); }
var ad = Object.FindAnyObjectByType<AmbushDirector>(FindObjectsInactive.Include);
if (ad) foreach (var a in ad.ambushes) sb.AppendLine($"AMB {a.enemy?.name} {a.enemy?.transform.position:F1}");
return sb.ToString();
