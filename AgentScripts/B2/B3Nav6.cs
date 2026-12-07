using System.Linq; using System.Text; using UnityEngine; using UnityEngine.AI; using Unity.AI.Navigation;
var nav = GameObject.Find("LevelGeometry").GetComponent<NavMeshSurface>();
var col = GameObject.Find("HallShutter").GetComponent<BoxCollider>();
var sb = new StringBuilder();
string S() { var s = ""; for (float z = 116f; z <= 117.5f; z += .5f) s += $"{z}:{(NavMesh.SamplePosition(new Vector3(27.9f, -13.6f, z), out _, .3f, NavMesh.AllAreas) ? "y" : "-")} "; return s; }
col.enabled = false; Physics.SyncTransforms(); nav.BuildNavMesh(); sb.Append("off: " + S());
var mods = NavMeshModifier.activeModifiers.Count; sb.Append(" mods " + mods);
col.enabled = true;
return sb.ToString();
