using System.Linq; using System.Text; using UnityEngine; using Reservoir;
var sb = new StringBuilder();
foreach (var v in Object.FindObjectsByType<ValveController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
  var t = v.transform; float maxZ = float.MinValue;
  foreach (var r in v.GetComponentsInChildren<Renderer>().Where(r => r.enabled)) { var b = r.bounds; for (int i=0;i<8;i++){ var c = b.center + Vector3.Scale(b.extents, new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)); maxZ = Mathf.Max(maxZ, t.InverseTransformPoint(c).z);} }
  var pm = t.Find("PipeMount");
  sb.AppendLine($"{v.name} maxZ {maxZ:F2} pipemount {(pm? pm.localPosition.ToString("F2")+" s "+pm.localScale.ToString("F2"):"-")} cols {string.Join(",", v.GetComponentsInChildren<Collider>().Select(c=>c.name+":"+c.enabled))}");
}
return sb.ToString();
