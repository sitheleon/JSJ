using System.Linq; using System.Text; using UnityEngine; using Reservoir;
string P(Transform t, Transform stop) { if (t==null) return "null"; var s = t.name; while (t.parent && t.parent != stop) { t = t.parent; s = t.name + "/" + s; } return s; }
var sb = new StringBuilder(); var body = Object.FindAnyObjectByType<CorpsePose>(FindObjectsInactive.Include);
foreach (Transform c in body.transform) sb.AppendLine($"child {c.name} active {c.gameObject.activeSelf}");
var e = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include).OrderBy(x=>x.name).First(); var rd = e.GetComponent<EnemyRagdoll>();
sb.AppendLine("template " + e.name);
foreach (var f in typeof(EnemyRagdoll).GetFields().Where(f=>f.FieldType==typeof(Transform))) sb.AppendLine($" {f.Name} {P((Transform)f.GetValue(rd), e.transform)}");
sb.AppendLine(" animator " + P(rd.animator? rd.animator.transform:null, e.transform));
var ma = body.transform.Find("MonsterBody").GetComponent<Animator>(); sb.AppendLine($"monster ctrl {ma.runtimeAnimatorController?.name} clips {string.Join(",", ma.runtimeAnimatorController.animationClips.Select(c=>c.name+":"+c.length.ToString("0.0")))} params {string.Join(",", ma.parameters.Select(p=>p.name))}");
return sb.ToString();
