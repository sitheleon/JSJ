using System.Linq; using System.Text; using UnityEngine; using Reservoir;
var sb = new StringBuilder();
foreach (var n in new[]{"FB_B3Narrow","EmergencyDoor","SteelJamb_Left","Keypad","CageGate_W"}) { var g = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t=>t.name==n); if (g==null){sb.AppendLine(n+" missing");continue;} foreach (var r in g.GetComponentsInChildren<Renderer>(true).Take(4)) sb.AppendLine($"{n}: {r.name} mat {r.sharedMaterial?.name} sh {r.sharedMaterial?.shader.name} {AssetDatabaseHelper(r.sharedMaterial)}"); }
string AssetDatabaseHelper(Material m) => m==null?"":UnityEditor.AssetDatabase.GetAssetPath(m);
foreach (var v in Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { var p = v.sharedProfile; if (p==null) continue; sb.AppendLine($"VOL {v.name} global {v.isGlobal}: " + string.Join(",", p.components.Select(c=>c.GetType().Name+(c.active?"":"(off)")))); if (p.TryGet<UnityEngine.Rendering.Universal.Bloom>(out var b)) sb.AppendLine($"  bloom thr {b.threshold.value} int {b.intensity.value}"); }
var kp = GameObject.Find("STEP21_FloorLayout/Signs/Keypad") ?? Object.FindAnyObjectByType<ExitKeypad>(FindObjectsInactive.Include).gameObject; foreach (Transform c in kp.transform) sb.AppendLine($"KP child {c.name} {c.localPosition:F2}");
var lab = Object.FindAnyObjectByType<ExitKeypad>(FindObjectsInactive.Include).worldLabel; sb.AppendLine($"label {lab.transform.parent?.name}/{lab.name} {lab.transform.position:F2}");
return sb.ToString();
