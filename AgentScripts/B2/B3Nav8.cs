using System.Linq; using System.Text; using UnityEngine; using UnityEngine.AI; using Unity.AI.Navigation;
var nav = GameObject.Find("LevelGeometry").GetComponent<NavMeshSurface>();
var v2 = GameObject.Find("LevelGeometry/STEP21_FloorLayout/B3/B3V2");
var sb = new StringBuilder();
string S() { var s = ""; for (float z = 116f; z <= 117.5f; z += .25f) s += $"{z}:{(NavMesh.SamplePosition(new Vector3(27.9f, -13.6f, z), out var h, .3f, NavMesh.AllAreas) ? "y" : "-")} "; return s; }
v2.SetActive(false); nav.BuildNavMesh(); sb.Append("B3V2 off: " + S());
v2.SetActive(true);
var sh = GameObject.Find("HallShutter"); sh.SetActive(false); nav.BuildNavMesh(); sb.Append(" | shutter GO off: " + S());
sh.SetActive(true);
var srcs = new System.Collections.Generic.List<NavMeshBuildSource>();
NavMeshBuilder.CollectSources(nav.transform, nav.layerMask, NavMeshCollectGeometry.PhysicsColliders, 0, new System.Collections.Generic.List<NavMeshBuildMarkup>(), srcs);
var b = new Bounds(new Vector3(27.9f, -13f, 116.8f), new Vector3(1f, 2f, .6f));
sb.Append("\nsources near: " + string.Join(", ", srcs.Where(s => s.component != null && s.component is Collider c && c.bounds.Intersects(b)).Select(s => s.component.name + "/" + s.shape)));
return sb.ToString();
