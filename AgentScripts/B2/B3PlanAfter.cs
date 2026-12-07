using System.Linq; using System.Reflection; using UnityEngine;
var t = typeof(Reservoir.Editor.FloorLayoutPass);
var plan = t.GetMethod("PlanShot", BindingFlags.NonPublic | BindingFlags.Static);
var detail = GameObject.Find("LevelGeometry/DT_Detail");
var hide = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(r => r.enabled && (r.name.Contains("_ceil") || r.name.Contains("StairCeiling") || r.name == "Strip" || r.name=="Pipe" || (detail && r.transform.IsChildOf(detail.transform)) || (r.bounds.min.y > -9.5f && r.bounds.max.y < -7f && r.bounds.min.y > -13.6f))).ToList();
foreach (var r in hide) r.enabled = false;
var ens = Object.FindObjectsByType<Reservoir.EnemyAI>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(e => e.transform.position.y < -10 && !e.gameObject.activeSelf).ToList();
foreach (var e in ens) e.gameObject.SetActive(true);
try { plan.Invoke(null, new object[] { new Vector3(27.8f, -13.6f + 6.1f, 132f), 28f, System.IO.Path.GetFullPath("Screenshots/B3/plan_after.png") }); }
finally { foreach (var r in hide) r.enabled = true; foreach (var e in ens) e.gameObject.SetActive(false); }
return "ok " + ens.Count;
