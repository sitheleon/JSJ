using System.Linq; using System.Text; using UnityEngine; using UnityEngine.AI;
var sb = new StringBuilder();
for (float z = 113; z <= 121; z += .5f) { bool ok = NavMesh.SamplePosition(new Vector3(27.9f, -13.6f, z), out var h, .3f, NavMesh.AllAreas); sb.Append($"{z}:{(ok ? h.position.y.ToString("F2") : "-")} "); }
sb.AppendLine();
foreach (var c in Physics.OverlapBox(new Vector3(27.9f, -12.5f, 116.8f), new Vector3(1.5f, 1f, 1.5f), Quaternion.identity, ~0, QueryTriggerInteraction.Collide)) sb.AppendLine($"{c.transform.parent?.name}/{c.name} trig {c.isTrigger} {c.bounds.center:F2} {c.bounds.size:F2}");
var sh = GameObject.Find("HallShutter"); sb.AppendLine("mods " + string.Join(",", sh.GetComponents<Component>().Select(c => c.GetType().Name)));
return sb.ToString();
