using System.Linq;
using UnityEngine;
using UnityEngine.Rendering.Universal;
string P(Transform t) { var s = t.name; while (t.parent != null) { t = t.parent; s = t.name + "/" + s; } return s; }
var eye = new Vector3(1f, 1.65f, 5f);
Physics.Raycast(eye, Vector3.left, out var h, 6f);
var sb = new System.Text.StringBuilder("wall x " + h.point.x + "\n");
for (float dz = 5f; dz <= 7.01f; dz += .5f)
{
    var p = new Vector3(h.point.x + .9f, .02f, dz);
    sb.AppendLine("probe " + p + ": " + string.Join(" | ", Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled && r.bounds.SqrDistance(p) < .01f && r.bounds.size.magnitude < 30f).Select(r => P(r.transform) + " [" + r.sharedMaterial?.name + "/" + r.sharedMaterial?.shader.name + "]")));
}
sb.AppendLine("decals: " + string.Join(", ", Object.FindObjectsByType<DecalProjector>(FindObjectsSortMode.None).Where(d => (d.transform.position - new Vector3(h.point.x + .9f, 0, 6f)).magnitude < 2.5f).Select(d => d.name + " " + d.material?.name + " " + d.transform.position.ToString("F1") + " size " + d.size.ToString("F1"))));
return sb.ToString();
