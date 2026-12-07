using System.Linq; using UnityEngine; using Reservoir;
var e = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include).First(x => !x.name.Contains("Phantom"));
var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public;
string F(object o, string n) { var f = o.GetType().GetField(n, bf); return f == null ? "?" : f.GetValue(o)?.ToString(); }
var v = e.GetComponent<EnemyVoice>();
var speeds = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include).Select(x => $"{F(x,"landSpeed")}/{F(x,"waterSpeed")}/{F(x,"lungeSpeedMul")}").GroupBy(s=>s).Select(g=>g.Key+" x"+g.Count());
return $"{e.name} speeds {string.Join(" | ", speeds)} stride {v?.stride} wader {e.GetComponentInChildren<WaterWader>() != null}";
