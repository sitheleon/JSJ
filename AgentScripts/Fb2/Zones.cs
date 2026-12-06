using System.Linq; using System.Text; using UnityEngine; using Reservoir;
var sb = new StringBuilder();
foreach (var z in Object.FindObjectsByType<ZoneEnemyWave>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
  var f = typeof(ZoneEnemyWave).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
  string mem = string.Join(" ", f.Select(x => { var v = x.GetValue(z); if (v is System.Array a) return x.Name + "=[" + string.Join(",", a.Cast<object>().Select(o => o is Object uo && uo ? uo.name : "?")) + "]"; return x.Name + "=" + (v is Object uo2 && uo2 ? uo2.name : v); }));
  if (mem.Contains("Corridor_Enemy")) { var bc = z.GetComponent<BoxCollider>(); sb.AppendLine($"{z.name} box {bc.bounds.min:F1}..{bc.bounds.max:F1}: {mem}"); }
}
foreach (var a in Object.FindObjectsByType<AmbushDirector>(FindObjectsInactive.Include, FindObjectsSortMode.None)) sb.AppendLine("ambushdirector " + a.name);
return sb.ToString();
