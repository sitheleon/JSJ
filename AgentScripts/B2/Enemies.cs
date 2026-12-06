using System.Linq; using System.Text; using UnityEngine; using Reservoir;
var sb = new StringBuilder();
bool InB2(Vector3 p) => p.y > -8f && p.y < -2f;
var dir = Object.FindAnyObjectByType<AmbushDirector>(FindObjectsInactive.Include);
var ambushed = dir.ambushes.Where(a => a.enemy).ToDictionary(a => a.enemy, a => a.radius);
var waves = Object.FindObjectsByType<EnemyWave>(FindObjectsInactive.Include, FindObjectsSortMode.None);
var zones = Object.FindObjectsByType<ZoneEnemyWave>(FindObjectsInactive.Include, FindObjectsSortMode.None);
var packs = Object.FindObjectsByType<EnemyPack>(FindObjectsInactive.Include, FindObjectsSortMode.None);
foreach (var e in Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(e => InB2(e.transform.position)).OrderBy(e => e.name)) {
  var g = e.gameObject; var tags = new System.Collections.Generic.List<string>();
  if (ambushed.ContainsKey(g)) tags.Add("ambush r" + ambushed[g]);
  foreach (var w in waves) if (w.enemies.Contains(g)) tags.Add("wave " + w.name + " stage " + w.requiredStage);
  foreach (var z in zones) if (z.enemies.Contains(g)) tags.Add("zone " + z.name);
  foreach (var p in packs) if (p.Members.Contains(e)) tags.Add("pack " + p.name);
  sb.AppendLine($"{e.name} {e.transform.position:F1} act {g.activeSelf} [{string.Join("; ", tags)}]");
}
foreach (var w in waves) sb.AppendLine($"WAVE {w.name} stage {w.requiredStage} n {w.enemies.Length} at {w.transform.position:F1}");
foreach (var s in Object.FindObjectsByType<ScareEvent>(FindObjectsInactive.Include, FindObjectsSortMode.None)) sb.AppendLine($"SCARE {s.id} {s.kind} {s.transform.position:F1} from {s.figureFrom:F1} to {s.figureTo:F1}");
foreach (var j in Object.FindObjectsByType<JumpScare>(FindObjectsInactive.Include, FindObjectsSortMode.None)) sb.AppendLine($"JUMP {j.name} {j.transform.position:F1}");
foreach (var h in Object.FindObjectsByType<HorrorEventTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None)) sb.AppendLine($"HORROR {h.name} {h.transform.position:F1}");
foreach (var c in Object.FindObjectsByType<RecoveryPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(c => InB2(c.transform.position))) sb.AppendLine($"PICK {c.name} {c.transform.position:F1}");
foreach (var c in Object.FindObjectsByType<AmmoPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(c => InB2(c.transform.position))) sb.AppendLine($"AMMO {c.name} {c.transform.position:F1}");
return sb.ToString();
