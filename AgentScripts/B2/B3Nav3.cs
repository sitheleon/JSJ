using System.Linq; using System.Text; using UnityEngine; using UnityEngine.AI;
var obs = Object.FindObjectsByType<NavMeshObstacle>(FindObjectsSortMode.None).Where(o => o.transform.position.y < -10).ToArray();
foreach (var o in obs) o.enabled = false;
await System.Threading.Tasks.Task.Delay(300);
var sb = new StringBuilder("obstacles " + obs.Length + " off: ");
for (float z = 115.5f; z <= 118; z += .5f) sb.Append($"{z}:{(NavMesh.SamplePosition(new Vector3(27.9f, -13.6f, z), out _, .3f, NavMesh.AllAreas) ? "y" : "-")} ");
var p = new NavMeshPath(); NavMesh.CalculatePath(new Vector3(27.9f,-13.58f,110f), new Vector3(28f,-13.58f,150f), NavMesh.AllAreas, p); sb.Append(" path " + p.status);
foreach (var o in obs) o.enabled = true;
return sb.ToString();
