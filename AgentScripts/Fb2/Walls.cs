using System.Linq; using System.Text; using UnityEngine; using Reservoir;
var sb = new StringBuilder(); var p = new Vector3(13.84f, 1.2f, 28.6f);
foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Where(c => !c.isTrigger && c.bounds.size.y > 1.5f && Vector3.Distance(c.ClosestPointOnBounds(p), p) < 4.5f).OrderBy(c => c.bounds.center.x))
  sb.AppendLine($"{c.name}/{c.transform.parent?.name} min {c.bounds.min:F2} max {c.bounds.max:F2}");
// free-space map 1 m cells around
for (float z = 31.5f; z >= 23.5f; z -= .5f) { sb.Append($"{z,5:F1} "); for (float x = 9f; x <= 19.5f; x += .5f) { var q = new Vector3(x, 1.2f, z); sb.Append(Physics.CheckSphere(q, .2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? '#' : (Mathf.Abs(x - 13.84f) < .26f && Mathf.Abs(z - 27.6f) < .3f ? 'T' : '.')); } sb.AppendLine(); }
return sb.ToString();
