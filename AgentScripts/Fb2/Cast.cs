using System.Text; using UnityEngine; using Reservoir;
public static class Fb2Cast { public static string Run() {
 var p = Object.FindAnyObjectByType<ReservoirFirstPersonController>(); var sb = new StringBuilder("player " + p.transform.position.ToString("F2") + "\n");
 var fwd = p.PlayerCamera.transform.forward; fwd.y = 0; fwd.Normalize(); sb.AppendLine("fwd " + fwd.ToString("F2"));
 foreach (float a in new[] { 48f, 72f, 96f, -48f, -72f, -96f }) { var dir = Quaternion.Euler(0, a, 0) * fwd;
  bool hit = Physics.SphereCast(p.transform.position + Vector3.up, .35f, dir, out var h, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
  sb.AppendLine($"{a} dir {dir:F2} {(hit ? h.collider.name + " @" + h.distance.ToString("F2") + " " + h.collider.GetType().Name : "clear")}"); }
 return sb.ToString(); } }
