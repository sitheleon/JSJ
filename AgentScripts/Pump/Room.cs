using System.Linq; using System.Text; using UnityEngine; using Reservoir;
var sb = new StringBuilder();
var t = Object.FindAnyObjectByType<MainPumpController>(FindObjectsInactive.Include).transform;
string Path(Transform x) { var p = x.name; while (x.parent) { x = x.parent; p = x.name + "/" + p; } return p; }
foreach (var (n, o, d) in new[] { ("back", new Vector3(0, 1.2f, .3f), Vector3.forward), ("back_l", new Vector3(-1.2f, 1.2f, .3f), Vector3.forward), ("back_r", new Vector3(1.2f, 1.2f, .3f), Vector3.forward),
  ("left", new Vector3(0, 1.2f, -.5f), Vector3.left), ("right", new Vector3(0, 1.2f, -.5f), Vector3.right), ("up", new Vector3(0, 1.2f, -.5f), Vector3.up), ("up_r", new Vector3(1.8f, 1.2f, .2f), Vector3.up), ("down", new Vector3(1.8f, 1.2f, .2f), Vector3.down), ("front", new Vector3(0, 1.2f, -.5f), Vector3.back) }) {
  var hits = Physics.RaycastAll(t.TransformPoint(o), t.TransformDirection(d), 15f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).Take(3);
  sb.AppendLine(n + ": " + string.Join(" | ", hits.Select(h => $"{h.distance:F2} {Path(h.collider.transform)}")));
}
foreach (var c in Physics.OverlapBox(t.TransformPoint(0, 1.5f, 0), new Vector3(3f, 1.4f, 2f), t.rotation, ~0, QueryTriggerInteraction.Collide).Where(c => !c.transform.IsChildOf(t)))
  sb.AppendLine("near " + Path(c.transform) + " at " + t.InverseTransformPoint(c.bounds.center).ToString("F2") + " sz " + c.bounds.size.ToString("F2") + " trig " + c.isTrigger);
foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => !r.transform.IsChildOf(t) && Vector3.Distance(r.bounds.center, t.position + Vector3.up) < 3.2f && r.bounds.size.magnitude < 3f))
  sb.AppendLine("rend " + Path(r.transform) + " at " + t.InverseTransformPoint(r.bounds.center).ToString("F2"));
var src = System.IO.File.ReadAllText("Assets/Reservoir/Runtime/Missions/MainPumpController.cs");
return sb.ToString();
