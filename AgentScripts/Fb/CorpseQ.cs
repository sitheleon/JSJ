using System.Linq; using System.Text; using UnityEngine; using Reservoir;
var sb = new StringBuilder();
foreach (var c in Object.FindObjectsByType<CorpsePose>(FindObjectsInactive.Include)) {
  sb.AppendLine($"{c.name} pos {c.transform.position:F2} rot {c.transform.eulerAngles:F0} act {c.gameObject.activeInHierarchy} parent {c.transform.parent?.name}");
  var a = c.GetComponentInChildren<Animator>(true);
  sb.AppendLine($" animator {(a? a.name:"none")} ctrl {(a&&a.runtimeAnimatorController? a.runtimeAnimatorController.name:"none")} avatar {(a&&a.avatar? a.avatar.name:"none")} enabled {a?.enabled}");
  if (a && a.runtimeAnimatorController) { sb.AppendLine("  params " + string.Join(",", a.parameters.Select(p=>p.name+":"+p.type))); sb.AppendLine("  clips " + string.Join(",", a.runtimeAnimatorController.animationClips.Select(x=>x.name))); }
  sb.AppendLine(" comps " + string.Join(",", c.GetComponentsInChildren<Component>(true).Select(x=>x.GetType().Name).Distinct()));
  foreach (var r in c.GetComponentsInChildren<SkinnedMeshRenderer>(true)) sb.AppendLine($" smr {r.name} bounds {r.bounds.center:F2} {r.bounds.size:F2}");
}
var e = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include).OrderBy(x=>x.name).First();
sb.AppendLine("template " + e.name + " comps " + string.Join(",", e.GetComponentsInChildren<Component>(true).Select(x=>x.GetType().Name).Distinct()));
var ea = e.GetComponentInChildren<Animator>(true); if (ea && ea.runtimeAnimatorController) sb.AppendLine(" ctrl " + ea.runtimeAnimatorController.name + " params " + string.Join(",", ea.parameters.Select(p=>p.name)));
return sb.ToString();
