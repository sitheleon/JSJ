using System.Linq; using System.Reflection; using UnityEngine;
var t = System.AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Reservoir.Editor.FloorLayoutPass")).First(x => x != null);
var plan = t.GetMethod("PlanShot", BindingFlags.NonPublic | BindingFlags.Static);
var detail = GameObject.Find("LevelGeometry/DT_Detail");
var hide = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(r => r.enabled && (r.name.Contains("_ceil") || r.name.Contains("StairCeiling") || r.name == "Strip" || r.name=="Pipe" || (detail && r.transform.IsChildOf(detail.transform)) || (r.bounds.min.y > -9.5f && r.bounds.max.y < -7f && r.bounds.min.y > -13.6f))).ToList();
foreach (var r in hide) r.enabled = false;
try { plan.Invoke(null, new object[] { new Vector3(27.8f, -13.6f + 6.1f, 128f), 24f, System.IO.Path.GetFullPath("Screenshots/B3/plan_after.png") }); }
finally { foreach (var r in hide) r.enabled = true; }
var sb = new System.Text.StringBuilder();
foreach (var n in new[]{"STEP21_FloorLayout/B3","STEP21_FloorLayout/FB_B3Narrow","STEP21_FloorLayout/ExitClues"}) { var g = GameObject.Find("LevelGeometry/"+n); sb.AppendLine(n + ": " + (g? string.Join(", ", g.transform.Cast<Transform>().Select(c=>c.name)) : "-")); }
var gp = GameObject.Find("STEP21_Gameplay").transform;
sb.AppendLine("gameplay B3-ish: " + string.Join(", ", gp.Cast<Transform>().Where(c => c.position.y < -10 || c.name.StartsWith("B3") || c.name.StartsWith("FS_") || c.name.Contains("Exit")).Select(c => c.name + c.position.ToString("F0"))));
var es = Object.FindAnyObjectByType<Reservoir.ExitSequence>(FindObjectsInactive.Include);
sb.AppendLine($"exit seq at {es.transform.position:F1} duration {es.duration} waves {es.waves.Length} [{string.Join(",", es.waves.Select(w=>w.enemies.Length))}] reserve {es.reserve.Length} gates {es.gates.Length} door {es.door?.name} {es.door?.transform.position:F1}");
foreach (var z in Object.FindObjectsByType<Reservoir.ZoneEnemyWave>(FindObjectsInactive.Include, FindObjectsSortMode.None)) sb.AppendLine($"zone {z.name} {z.transform.position:F1} n {z.enemies.Length}");
return sb.ToString();
