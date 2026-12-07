using System.Linq; using System.Text; using UnityEngine; using UnityEditor; using Reservoir;
var d = Object.FindAnyObjectByType<PistolViewModel>(); var sb = new StringBuilder();
var bs = AnimationUtility.GetCurveBindings(d.clip); sb.AppendLine("bindings " + bs.Length + " first " + bs[0].path + " " + bs[0].type.Name);
sb.AppendLine("resolves: " + (d.transform.Find(bs[0].path) != null));
var hand = d.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Hand_R_")); var mag = d.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Pmag_"));
var cam = Object.FindAnyObjectByType<PlayerWeapon>().GetComponentInChildren<Camera>();
foreach (var t in new[] { d.idle.start, d.reload.start + .6f, d.emptyReload.start + .8f, d.fire.start + .05f }) { d.clip.SampleAnimation(d.gameObject, t); sb.AppendLine($"t {t:F2} hand {cam.transform.InverseTransformPoint(hand.position):F3} mag {cam.transform.InverseTransformPoint(mag.position):F3}"); }
var src = AssetDatabase.LoadAllAssetsAtPath("Assets/_Game/Assets/FirstPersonGun/fps_pistol_animations.glb").OfType<AnimationClip>().First(c => c.name.EndsWith("Reload_full"));
src.SampleAnimation(d.gameObject, .8f); sb.AppendLine($"src full .8 mag {cam.transform.InverseTransformPoint(mag.position):F3}");
var b0 = AnimationUtility.GetCurveBindings(src)[0]; sb.AppendLine("src path " + b0.path);
d.clip.SampleAnimation(d.gameObject, d.idle.start);
foreach (var r in d.GetComponentsInChildren<SkinnedMeshRenderer>()) sb.AppendLine(r.name + " enabled " + r.enabled + " active " + r.gameObject.activeInHierarchy + " b " + cam.transform.InverseTransformPoint(r.bounds.center).ToString("F2"));
return sb.ToString();
