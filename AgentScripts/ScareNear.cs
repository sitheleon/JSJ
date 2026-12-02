using System.Linq; using System.Text; using UnityEngine; using Reservoir;
var sb = new StringBuilder();
var pts = new[] { ("torch", new Vector3(56.8f,-4.5f,83f)), ("pool", new Vector3(40.8f,-3.8f,73f)), ("poolfig", new Vector3(46.4f,-6f,67.4f)) };
foreach (var (n, p) in pts)
{
  sb.Append(n + ": ");
  foreach (var e in Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include).Where(e => !e.name.StartsWith("FB_Phantom") && !e.name.StartsWith("SC_")).OrderBy(e => Vector3.Distance(e.transform.position, p)).Take(3))
    sb.Append($"{e.name} {Vector3.Distance(e.transform.position, p):0.0}m active={e.gameObject.activeSelf} parent={e.transform.parent?.name}; ");
  sb.AppendLine();
}
foreach (var c in Physics.OverlapCapsule(new Vector3(46.4f,-5.6f,67.4f), new Vector3(46.4f,-4.3f,67.4f), .3f)) sb.Append("blk " + c.name + " " + c.isTrigger + "; ");
sb.AppendLine();
foreach (var c in Object.FindObjectsByType<Collider>().Where(c => c.name.StartsWith("Water_") && c.bounds.center.y < -3 && c.bounds.center.y > -8)) sb.AppendLine($"W {c.name} {c.bounds.center:F1} {c.bounds.size:F1}");
return sb.ToString();
