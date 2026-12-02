using System.Linq; using System.Text; using UnityEngine; using UnityEditor; using UnityEditor.SceneManagement; using Reservoir;
var sb = new StringBuilder();
var sc = EditorSceneManager.GetActiveScene(); sb.AppendLine("scene " + sc.path + " dirty " + sc.isDirty);
sb.AppendLine($"ambient {RenderSettings.ambientMode} sky {RenderSettings.ambientSkyColor} eq {RenderSettings.ambientEquatorColor} gr {RenderSettings.ambientGroundColor} int {RenderSettings.ambientIntensity} fog {RenderSettings.fog} {RenderSettings.fogDensity} refl {RenderSettings.reflectionIntensity}");
foreach (var v in Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsInactive.Include)) {
  string e = ""; if (v.sharedProfile != null && v.sharedProfile.TryGet<UnityEngine.Rendering.Universal.ColorAdjustments>(out var ca)) e = "exp " + (ca.postExposure.overrideState ? ca.postExposure.value.ToString() : "-");
  sb.AppendLine($"vol {v.name} active {v.gameObject.activeInHierarchy} global {v.isGlobal} prio {v.priority} w {v.weight} {e} profile {(v.sharedProfile? v.sharedProfile.name:"")}"); }
var lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include);
sb.AppendLine("lights " + lights.Length + " sum int " + lights.Sum(l=>l.intensity));
foreach (var g in lights.GroupBy(l => l.type + " " + (l.transform.position.y < -10 ? "B3" : l.transform.position.y < -3 ? "B2" : "B1"))) sb.AppendLine($" {g.Key}: {g.Count()} avg {g.Average(l=>l.intensity):0.00} max {g.Max(l=>l.intensity):0.00} range {g.Average(l=>l.range):0.0}");
foreach (var l in lights.Where(l => l.GetComponentInParent<ReservoirFirstPersonController>() != null || l.type==LightType.Directional)) sb.AppendLine($" special {l.name} {l.type} {l.intensity} act {l.gameObject.activeInHierarchy}");
var pf = Object.FindAnyObjectByType<PlayerFlashlight>(FindObjectsInactive.Include); if (pf) sb.AppendLine($"torch int {pf.intensity} range {pf.range}");
return sb.ToString();
