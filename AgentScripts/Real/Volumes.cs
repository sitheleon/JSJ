using System.Linq; using System.Text; using UnityEngine; using UnityEngine.Rendering; using UnityEngine.Rendering.Universal;
public static class Volumes {
 public static string Run() {
  var sb = new StringBuilder();
  foreach (var v in Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
   sb.AppendLine($"== {v.name} global {v.isGlobal} prio {v.priority} weight {v.weight} active {v.isActiveAndEnabled} profile {(v.sharedProfile ? v.sharedProfile.name : "-")}");
   if (v.sharedProfile == null || v.name.Contains("Stress")) continue;
   foreach (var c in v.sharedProfile.components.Where(c => c.active)) {
    sb.Append("   " + c.GetType().Name + ": ");
    foreach (var p in c.parameters.Select((p, i) => (p, i)).Where(x => x.p.overrideState)) {
     var f = c.GetType().GetFields().FirstOrDefault(fi => fi.GetValue(c) == p.p);
     sb.Append((f != null ? f.Name : "#" + p.i) + "=" + p.p.GetType().GetProperty("value").GetValue(p.p) + " ");
    }
    sb.AppendLine();
   }
  }
  var cam = Camera.main; var d = cam ? cam.GetComponent<UniversalAdditionalCameraData>() : null;
  sb.AppendLine($"cam {cam?.name} fov {cam?.fieldOfView} post {d?.renderPostProcessing} AA {d?.antialiasing}");
  return sb.ToString();
 }
}
