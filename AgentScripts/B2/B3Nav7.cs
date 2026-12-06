using System.Linq; using System.Text; using UnityEngine; using UnityEngine.AI; using Unity.AI.Navigation;
var go = GameObject.Find("HallShutter");
var sb = new StringBuilder();
string S() { var s = ""; for (float z = 116f; z <= 117.5f; z += .5f) s += $"{z}:{(NavMesh.SamplePosition(new Vector3(27.9f, -13.6f, z), out _, .3f, NavMesh.AllAreas) ? "y" : "-")} "; return s; }
go.GetComponent<NavMeshObstacle>().enabled = false;
for (int i = 0; i < 10; i++) { UnityEditor.EditorApplication.QueuePlayerLoopUpdate(); await System.Threading.Tasks.Task.Delay(100); }
sb.Append("obstacle off: " + S());
go.SetActive(false);
for (int i = 0; i < 10; i++) { UnityEditor.EditorApplication.QueuePlayerLoopUpdate(); await System.Threading.Tasks.Task.Delay(100); }
sb.Append(" | GO off: " + S());
go.SetActive(true); go.GetComponent<NavMeshObstacle>().enabled = true;
return sb.ToString();
