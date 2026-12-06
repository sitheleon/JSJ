using System.Linq; using UnityEngine; using Reservoir;
var sb = new System.Text.StringBuilder();
foreach (var v in Object.FindObjectsByType<ValveController>(FindObjectsSortMode.None)) {
  var bc = v.GetComponent<BoxCollider>(); sb.AppendLine($"{v.name} root box {bc.center:F2} {bc.size:F2} enabled {bc.enabled}; colliders on: {string.Join(",", v.GetComponentsInChildren<Collider>().Where(c => c.enabled).Select(c => c.name))}");
}
return sb.ToString();
