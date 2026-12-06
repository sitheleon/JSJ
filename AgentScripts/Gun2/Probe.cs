using System.Linq; using System.Text; using UnityEngine; using UnityEditor;
var sb = new StringBuilder();
string P = "Assets/_Game/Assets/FirstPersonGun/fps_pistol_animations.glb";
var subs = AssetDatabase.LoadAllAssetsAtPath(P);
sb.AppendLine("subs " + subs.Length + ": " + string.Join(", ", subs.GroupBy(o => o.GetType().Name).Select(g => g.Key + " x" + g.Count())));
foreach (var c in subs.OfType<AnimationClip>()) sb.AppendLine($"clip '{c.name}' len {c.length:F2} legacy {c.legacy} fr {c.frameRate} bindings {AnimationUtility.GetCurveBindings(c).Length}");
var main = AssetDatabase.LoadAssetAtPath<GameObject>(P);
if (main != null) {
  sb.AppendLine("root " + main.name + " comps " + string.Join(",", main.GetComponents<Component>().Select(c => c.GetType().Name)));
  foreach (var t in main.GetComponentsInChildren<Transform>(true).Take(40)) { int d=0; var q=t; while(q.parent!=null){d++;q=q.parent;} sb.AppendLine(new string(' ', d*2) + t.name + " s" + t.localScale.ToString("F3") + " " + string.Join(",", t.GetComponents<Component>().Where(c=>!(c is Transform)).Select(c => c.GetType().Name))); }
  sb.AppendLine("transforms total " + main.GetComponentsInChildren<Transform>(true).Length);
  foreach (var r in main.GetComponentsInChildren<Renderer>(true)) sb.AppendLine("R " + r.name + " " + r.GetType().Name + " b " + r.bounds.size.ToString("F3") + " mats " + string.Join("/", r.sharedMaterials.Select(m => m ? m.name + "(" + m.shader.name + ")" : "null")));
}
return sb.ToString();
