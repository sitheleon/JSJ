using System.Linq;
using System.Text;
using UnityEngine;
using Reservoir;

var sb = new StringBuilder();
Physics.SyncTransforms();
var ps = Object.FindObjectsByType<RecoveryPickup>(FindObjectsInactive.Include);
foreach (var name in new[] { "WaterBottle_Wing_9", "Bacchus_Wing_10", "WaterBottle_0", "Bacchus_FormerVita_1" })
{
    var a = ps.First(p => p.name == name).transform.position;
    var reasons = new System.Collections.Generic.Dictionary<string, int>();
    void R(string k) { reasons[k] = reasons.TryGetValue(k, out var v) ? v + 1 : 1; }
    string firstHit = "";
    for (int i = 0; i < 24; i++)
    {
        float ang = i * 45f + (i / 8 == 1 ? 22.5f : 0f);
        float dist = i < 8 ? 1.2f : i < 16 ? 1.7f : 2.4f;
        var p = a + Quaternion.Euler(0, ang, 0) * Vector3.forward * dist;
        if (!Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out var hit, 2f, ~0, QueryTriggerInteraction.Ignore)) { R("noground"); continue; }
        if (Mathf.Abs(hit.point.y - a.y) > .15f) { R($"height {hit.point.y - a.y:F2} ({hit.collider.name})"); continue; }
        var cols = Physics.OverlapCapsule(hit.point + Vector3.up * .5f, hit.point + Vector3.up * 1.4f, .35f, ~0, QueryTriggerInteraction.Ignore);
        if (cols.Length > 0) { R("capsule"); if (firstHit == "") firstHit = string.Join(",", cols.Select(c => c.name).Distinct().Take(4)); continue; }
        if (Physics.Linecast(a + Vector3.up * .6f, hit.point + Vector3.up * .6f, out var lh, ~0, QueryTriggerInteraction.Ignore)) { R("los " + lh.collider.name); continue; }
        R("OK");
    }
    sb.AppendLine($"{name} {a:F2}: " + string.Join("; ", reasons.Select(kv => kv.Key + " x" + kv.Value)) + (firstHit != "" ? " | capsule hits " + firstHit : ""));
}
return sb.ToString();
