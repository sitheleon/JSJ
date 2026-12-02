using System.Linq; using System.Text; using UnityEngine; using UnityEditor; using Reservoir;
var sb = new StringBuilder();
sb.AppendLine(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path + " playing " + Application.isPlaying);
foreach (var p in Object.FindObjectsByType<RecoveryPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(p=>p.name))
  sb.AppendLine($"{p.name} {p.ItemType} {p.transform.position:F1} parent {p.transform.parent?.name} prefab {AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(p.gameObject))}");
var pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Reservoir/Prefabs/Recovery/PF_Bacchus.prefab");
foreach (var t in pf.GetComponentsInChildren<Transform>(true)) sb.AppendLine($" pf {t.name} lp {t.localPosition:F2} comps {string.Join(",", t.GetComponents<Component>().Select(c=>c.GetType().Name))}");
var glow = pf.transform.Find("PickupGlow"); if (glow) { var l = glow.GetComponent<Light>(); if (l) sb.AppendLine($" glow light {l.color} {l.intensity} {l.range}"); }
var player = Object.FindAnyObjectByType<ReservoirFirstPersonController>(); sb.AppendLine("player " + player.transform.position);
return sb.ToString();
