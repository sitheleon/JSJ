using System.Linq; using System.Text; using UnityEngine; using Reservoir;
var sb = new StringBuilder();
foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(c => !c.isTrigger && c.bounds.center.y < -9 && c.bounds.center.y > -16 && c.bounds.center.z < 120 && c.bounds.center.z > 104 && c.GetComponentInParent<EnemyAI>() == null))
  sb.AppendLine($"COL {c.transform.parent?.name}/{c.name} c{c.bounds.center:F1} s{c.bounds.size:F1}");
var kp = Object.FindAnyObjectByType<ExitKeypad>(FindObjectsInactive.Include); sb.AppendLine($"KEYPAD on {kp.transform.parent?.name}/{kp.name} {kp.transform.position:F2} fwd {kp.transform.forward:F2} label {kp.worldLabel?.name}");
foreach (var z in Object.FindObjectsByType<StoryZone>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(z => z.transform.position.y < -10)) sb.AppendLine($"STORY {z.name} {z.id} {z.transform.position:F1} parent {z.transform.parent?.name}");
foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.position.y < -10 && t.position.y > -16 && (t.name.StartsWith("Water_") || t.name.Contains("Pillar") && t.GetComponent<EnemyAI>()==null && t.parent!=null && !t.parent.name.Contains("Pillar")))) sb.AppendLine($"T {t.parent?.name}/{t.name} {t.position:F1} sc {t.lossyScale:F1}");
foreach (var t in Object.FindObjectsByType<ZoneEnemyWave>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (t.transform.position.y<-10) sb.AppendLine($"ZW {t.name} {t.transform.position:F1} size {t.GetComponent<BoxCollider>().size:F1}");
return sb.ToString();
