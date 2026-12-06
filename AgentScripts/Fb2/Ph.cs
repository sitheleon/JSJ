using System.Linq; using System.Text; using UnityEngine; using Reservoir;
var sb = new StringBuilder(); var amb = Object.FindAnyObjectByType<TorchAmbush>(FindObjectsInactive.Include);
foreach (var t in amb.phantom.GetComponentsInChildren<Transform>(true).Take(12)) sb.AppendLine($"{t.name} lp {t.localPosition:F2} act {t.gameObject.activeSelf} {string.Join(",", t.GetComponents<Component>().Where(c => !(c is Transform)).Select(c => c.GetType().Name + (c is Renderer r ? "(" + r.enabled + ")" : "")))}");
foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(r => Vector3.Distance(r.bounds.center, new Vector3(16f, 1f, 31f)) < 2.5f)) sb.AppendLine($"near door R {r.name} parent {r.transform.parent?.name} active {r.gameObject.activeInHierarchy} {r.enabled} b {r.bounds.center:F2}");
return sb.ToString();
