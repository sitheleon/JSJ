using System.Linq; using System.Text; using UnityEngine;
var sb = new StringBuilder();
var t = System.AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Reservoir.Editor.FloorLayoutPass")).First(x => x != null);
// world of sketch points via known mapping: origin.x 30.5 at old px 1041.5, origin.z 61 at old py 1430, S .04
System.Func<float,float,Vector3> W = (x,y) => { float qx = 975 + (x-1095)*.75f, qy = 665 + (y-315)*.75f; return new Vector3(30.5f + (qx-1041.5f)*.04f, -4.6f, 61f + (1430-qy)*.04f); };
foreach (var y in new[]{330f, 395f, 420f}) {
  var a = W(1590, y); var b = W(1830, y);
  var hits = Physics.RaycastAll(a, (b-a).normalized, (b-a).magnitude, ~0, QueryTriggerInteraction.Ignore).OrderBy(h=>h.distance);
  sb.AppendLine($"y{y} from {a:F1}: " + string.Join(" | ", hits.Select(h => $"{h.collider.name}/{h.collider.transform.parent?.name} @{h.point.x:F1}")));
}
return sb.ToString();
