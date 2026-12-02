using System.Linq; using System.Text; using UnityEngine; using Reservoir;
string P(Transform t, Transform stop) { var s = t.name; while (t.parent && t.parent != stop) { t = t.parent; s = t.name + "/" + s; } return s; }
var sb = new StringBuilder(); var body = Object.FindAnyObjectByType<CorpsePose>(FindObjectsInactive.Include);
foreach (var r in body.GetComponentsInChildren<SkinnedMeshRenderer>(true)) {
  sb.AppendLine($"{P(r.transform, body.transform)} root {(r.rootBone? P(r.rootBone, body.transform):"null")} bones {r.bones.Length} mats {string.Join(",", r.sharedMaterials.Select(m=>m? m.name+"/"+m.shader.name:"null"))} layer {r.gameObject.layer} shadowOnly {r.shadowCastingMode}");
}
foreach (var a in body.GetComponentsInChildren<Animator>(true)) sb.AppendLine($"animator {P(a.transform, body.transform)} en {a.enabled} human {a.isHuman}");
foreach (var mb in Object.FindAnyObjectByType<EnemyAI>(FindObjectsInactive.Include).GetComponentsInChildren<MonoBehaviour>(true)) sb.AppendLine("tmpl mb " + mb.GetType().Name + " on " + mb.name);
void Tree(Transform t, int d) { if (d > 3) return; sb.AppendLine(new string(' ', d*2) + t.name); foreach (Transform c in t) Tree(c, d+1); }
Tree(body.transform, 0);
return sb.ToString();
