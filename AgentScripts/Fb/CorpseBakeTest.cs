using System.Linq; using System.Text; using UnityEngine; using UnityEngine.Playables; using UnityEngine.Animations; using UnityEditor; using Reservoir;
var sb = new StringBuilder();
var body = Object.FindAnyObjectByType<CorpsePose>(FindObjectsInactive.Include); var a = body.GetComponentInChildren<Animator>(true);
var clip = a.runtimeAnimatorController.animationClips.First(c => c.name == "Enemy_death");
var head = body.GetComponentsInChildren<Transform>(true).First(t=>t.name.EndsWith("Head"));
var bones = a.GetComponentsInChildren<Transform>(true);
var g = PlayableGraph.Create("bake"); var outp = AnimationPlayableOutput.Create(g, "o", a); var cp = AnimationClipPlayable.Create(g, clip); cp.SetApplyFootIK(false); outp.SetSourcePlayable(cp);
foreach (var f in new[]{0f,.5f,.99f}) { cp.SetTime(clip.length*f); g.Evaluate(0); sb.AppendLine($" t{f} head {head.position:F2}"); }
var saved = bones.Select(b=>(b, b.localPosition, b.localRotation)).ToArray();
g.Destroy();
sb.AppendLine($" after destroy head {head.position:F2}");
foreach (var s in saved) { s.b.localPosition = s.Item2; s.b.localRotation = s.Item3; }
sb.AppendLine($" restored head {head.position:F2}");
foreach (var r in body.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { var m = new Mesh(); r.BakeMesh(m); sb.AppendLine($" smr {r.name} bounds {r.bounds.center:F2} {r.bounds.size:F2}"); }
return sb.ToString();
