using System.Linq; using System.Text; using UnityEngine; using Reservoir;
var sb = new StringBuilder(); var fp = Object.FindAnyObjectByType<FlashlightPickup>(FindObjectsInactive.Include); var p = fp.transform.position;
foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Where(c => !c.isTrigger && c.bounds.size.y > 1.5f && c.bounds.size.x < 2f && c.bounds.size.z < 2f).OrderBy(c => Vector3.Distance(c.bounds.center, p)).Take(8))
  sb.AppendLine($"{c.name} parent {c.transform.parent?.name} b {c.bounds.center:F2} size {c.bounds.size:F2} d {Vector3.Distance(new Vector3(c.bounds.center.x, p.y, c.bounds.center.z), p):F1}");
return sb.ToString();
