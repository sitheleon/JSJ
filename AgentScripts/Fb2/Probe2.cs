using System.Linq; using System.Text; using UnityEngine; using UnityEditor; using Reservoir;
var sb = new StringBuilder();
string Path(Transform t) { var p = t.name; while (t.parent) { t = t.parent; p = t.name + "/" + p; } return p; }
var fp = Object.FindAnyObjectByType<FlashlightPickup>(FindObjectsInactive.Include); var p = fp.transform.position;
foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.bounds.Contains(p + Vector3.down * .3f) || (Vector3.Distance(r.bounds.center, p) < 1.2f && r.bounds.size.magnitude < 3f)) sb.AppendLine($"near R {Path(r.transform)} b {r.bounds.center:F2} {r.bounds.size:F2}");
foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (Vector3.Distance(l.transform.position, p) < 9f) sb.AppendLine($"light {Path(l.transform)} {l.type} i{l.intensity:F1} r{l.range:F1} at {l.transform.position:F1}");
foreach (var s in Object.FindObjectsByType<ScareEvent>(FindObjectsInactive.Include, FindObjectsSortMode.None)) sb.AppendLine($"scare {s.id} {s.kind} phantom {(s.phantom ? Path(s.phantom.transform) : "-")} src {(s.source ? s.source.name : "-")} sting {(s.sting ? s.sting.name : "-")} payoff {(s.payoff ? s.payoff.name : "-")}");
var ph = Object.FindObjectsByType<ScareEvent>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(s => s.phantom).FirstOrDefault(x => x);
if (ph) { sb.AppendLine("phantom comps " + string.Join(",", ph.GetComponentsInChildren<Component>(true).Select(c => c.GetType().Name).Distinct())); var an = ph.GetComponentInChildren<Animator>(true); sb.AppendLine("animator ctrl " + (an && an.runtimeAnimatorController ? an.runtimeAnimatorController.name : "-")); }
var player = Object.FindAnyObjectByType<PlayerHealth>(); sb.AppendLine("player " + Path(player.transform) + " comps " + string.Join(",", player.GetComponents<Component>().Select(c => c.GetType().Name)));
var subs = Object.FindAnyObjectByType<StorySubtitles>(FindObjectsInactive.Include); sb.AppendLine("subs " + Path(subs.transform));
foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (c.isRootCanvas) sb.AppendLine($"canvas {Path(c.transform)} {c.renderMode} order {c.sortingOrder} active {c.gameObject.activeInHierarchy}");
var hud = Object.FindAnyObjectByType<CombatHUD>(FindObjectsInactive.Include); var so = new SerializedObject(hud);
sb.AppendLine("hud hydrationEffects " + so.FindProperty("enableHydrationEffects").boolValue + " vignettes " + so.FindProperty("hydrationVignette").arraySize + " damageFlash " + (so.FindProperty("damageFlash").objectReferenceValue ? "yes" : "no"));
return sb.ToString();
