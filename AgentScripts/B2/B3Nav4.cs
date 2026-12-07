using System.Linq; using System.Text; using UnityEngine; using UnityEngine.AI; using Unity.AI.Navigation;
var t = typeof(Reservoir.Editor.FloorLayoutPass);
var m = t.GetMethod("BakeNavIgnoringDoors", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
var sb = new StringBuilder("method " + (m != null));
var nav = GameObject.Find("LevelGeometry").GetComponent<NavMeshSurface>();
sb.Append($" surface layer {nav.layerMask.value} collect {nav.collectObjects} agent {nav.agentTypeID} r {NavMesh.GetSettingsByID(nav.agentTypeID).agentRadius} h {NavMesh.GetSettingsByID(nav.agentTypeID).agentHeight} step {NavMesh.GetSettingsByID(nav.agentTypeID).agentClimb}");
sb.Append(" surfaces " + Object.FindObjectsByType<NavMeshSurface>(FindObjectsSortMode.None).Length);
var sh = GameObject.Find("HallShutter"); sb.Append(" shutter under LevelGeometry " + sh.transform.IsChildOf(nav.transform));
return sb.ToString();
