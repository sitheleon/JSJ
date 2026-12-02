using System.Linq; using System.Text; using UnityEngine; using Reservoir;
var sb = new StringBuilder(); Physics.SyncTransforms();
foreach (var an in new[]{"Bacchus_FormerVita_0","WaterBottle_7"}) {
 var a = Object.FindObjectsByType<RecoveryPickup>(FindObjectsSortMode.None).First(p=>p.name==an).transform.position;
 sb.AppendLine(an + " " + a);
 for (int i=0;i<8;i++){ var p = a + Quaternion.Euler(0,i*45,0)*Vector3.forward*1.2f;
  string r="";
  if (Physics.Raycast(p+Vector3.up*1.2f, Vector3.down, out var h, 2f, ~0, QueryTriggerInteraction.Ignore)) r += $"floor {h.collider.name} y{h.point.y:F2} "; else r+="nofloor ";
  var cs = Physics.OverlapCapsule(p+Vector3.up*.35f, p+Vector3.up*1.4f, .35f, ~0, QueryTriggerInteraction.Ignore); r += "overlap " + string.Join(",", cs.Select(c=>c.name).Take(4));
  sb.AppendLine($"  {i}: {r}"); }
}
return sb.ToString();
