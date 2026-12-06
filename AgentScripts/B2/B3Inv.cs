using System.Linq; using System.Text; using UnityEngine; using Reservoir;
var sb = new StringBuilder();
var es = Object.FindAnyObjectByType<ExitSequence>(FindObjectsInactive.Include);
var zones = Object.FindObjectsByType<ZoneEnemyWave>(FindObjectsInactive.Include, FindObjectsSortMode.None);
var dir = Object.FindAnyObjectByType<AmbushDirector>(FindObjectsInactive.Include);
string Tag(GameObject g) {
  var t = new System.Collections.Generic.List<string>();
  for (int i = 0; i < es.waves.Length; i++) if (es.waves[i].enemies.Contains(g)) t.Add("w" + i + "@" + es.waves[i].at.ToString("F2"));
  if (es.reserve.Contains(g)) t.Add("reserve"); if (es.caged.Contains(g)) t.Add("caged");
  foreach (var z in zones) if (z.enemies.Contains(g)) t.Add(z.name);
  if (dir.ambushes.Any(a => a.enemy == g)) t.Add("ambush");
  return string.Join(",", t);
}
foreach (var e in Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(e => e.transform.position.y < -10).OrderBy(e => e.transform.position.z))
  sb.AppendLine($"{e.name} {e.transform.position:F1} [{Tag(e.gameObject)}] parent {e.transform.parent?.name}");
foreach (var p in Object.FindObjectsByType<RecoveryPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(p => p.transform.position.y < -10)) sb.AppendLine($"PICK {p.name} {p.ItemType} {p.transform.position:F1}");
var ns = Object.FindAnyObjectByType<Unity.AI.Navigation.NavMeshSurface>(); sb.AppendLine($"nav collect {ns.collectObjects} layers {ns.layerMask.value} useGeom {ns.useGeometry}");
foreach (var t in es.GetComponentsInChildren<Transform>(true).Where(t => t.parent == es.transform)) sb.Append(t.name + " ");
sb.AppendLine(); var ex = GameObject.Find("STEP21_Gameplay/ExitAssembly"); foreach (Transform t in ex.transform) sb.AppendLine($"EXIT {t.name} {t.position:F1} {string.Join(",", t.GetComponents<Component>().Select(c=>c.GetType().Name))}");
var b3 = GameObject.Find("LevelGeometry/STEP21_FloorLayout/B3"); foreach (var l in b3.GetComponentsInChildren<Light>()) sb.AppendLine($"LAMP {l.transform.parent.name} {l.transform.position:F1} I {l.intensity:F1} r {l.range:F0}");
foreach (var c in Object.FindObjectsByType<FinalCheckpoint>(FindObjectsInactive.Include, FindObjectsSortMode.None)) sb.AppendLine($"CP {c.name} {c.transform.position:F1}");
return sb.ToString();
