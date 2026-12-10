using System.Linq; using System.Text; using UnityEditor; using UnityEngine; using Reservoir;
public static class PickCheck {
 public static string Run() {
  var sb = new StringBuilder();
  foreach (var p in Object.FindObjectsByType<RecoveryPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(p => p.name).Take(8)) {
   var c = p.GetComponent<Collider>(); var rs = p.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
   var rb = rs.Length > 0 ? rs.Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; }) : default;
   var mods = PrefabUtility.GetPropertyModifications(p.gameObject)?.Where(m => m.target is BoxCollider || m.target is PickupVisual).Select(m => m.propertyPath + "=" + m.value) ?? new string[0];
   sb.AppendLine($"{p.name}: col {(c ? c.bounds.center.ToString("F2") + " size " + c.bounds.size.ToString("F2") + " trig " + c.isTrigger + " en " + c.enabled : "none")} | model {rb.center:F2} size {rb.size:F2} | layer {p.gameObject.layer} | overrides {string.Join(",", mods)}");
  }
  var ia = Object.FindAnyObjectByType<PlayerInteractor>(); 
  sb.AppendLine("interactor mask " + new SerializedObject(ia).FindProperty("interactionMask").intValue);
  return sb.ToString();
 }
}
