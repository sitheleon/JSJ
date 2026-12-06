using System.Linq; using System.Text; using UnityEngine; using UnityEditor;
var sb = new StringBuilder();
string P = "Assets/_Game/Assets/FirstPersonGun/fps_pistol_animations.glb";
var main = AssetDatabase.LoadAssetAtPath<GameObject>(P);
var go = (GameObject)Object.Instantiate(main); go.hideFlags = HideFlags.HideAndDontSave;
try {
 var clips = AssetDatabase.LoadAllAssetsAtPath(P).OfType<AnimationClip>().ToArray();
 var idle = clips.First(c => c.name.EndsWith("Idle"));
 idle.SampleAnimation(go, 0);
 foreach (var t in go.GetComponentsInChildren<Transform>(true).Skip(40)) { int d=0; var q=t; while(q.parent!=null){d++;q=q.parent;} sb.AppendLine(new string(' ', d) + t.name); }
 var hc = go.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Head_Cam_0"));
 sb.AppendLine($"HeadCam pos {hc.position:F3} fwd {hc.forward:F3} up {hc.up:F3} right {hc.right:F3}");
 foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) {
   r.updateWhenOffscreen = true;
   sb.AppendLine($"{r.name} centre(headcam local) {hc.InverseTransformPoint(r.bounds.center):F3} size {r.bounds.size:F3} root {(r.rootBone? r.rootBone.name:"-")} bones {string.Join(",", r.bones.Where(b=>b).Select(b=>b.name).Take(12))}");
 }
 foreach (var c in clips) { var paths = AnimationUtility.GetCurveBindings(c).Select(b=>b.propertyName).Distinct(); sb.AppendLine(c.name + " props " + string.Join(",", paths.Take(12))); }
} finally { Object.DestroyImmediate(go); }
return sb.ToString();
