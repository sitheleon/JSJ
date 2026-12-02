using System.Linq;
using System.Text;
using UnityEngine;

var sb = new StringBuilder();
string Path(Transform t) { var s = t.name; while (t.parent != null) { t = t.parent; s = t.name + "/" + s; } return s; }
var rs = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude);
foreach (var r in rs.Where(r => r.name.StartsWith("Mesh_") || r.name.Contains("wall") || r.name.Contains("Wall")).Take(40))
{
    var mf = r.GetComponent<MeshFilter>();
    sb.AppendLine($"{Path(r.transform)} tris {(mf && mf.sharedMesh ? mf.sharedMesh.triangles.Length/3 : 0)} mat {r.sharedMaterial?.name} bounds {r.bounds.size:F0}");
}
sb.AppendLine("--- emissive / fixture-like");
foreach (var g in rs.Where(r => r.sharedMaterial != null && r.sharedMaterial.IsKeywordEnabled("_EMISSION")).GroupBy(r => r.sharedMaterial.name + " | " + (r.transform.parent ? r.transform.parent.name : "") + " | " + r.name.Split('_')[0]).OrderByDescending(g => g.Count()).Take(20))
    sb.AppendLine($"{g.Count()}x {g.Key} e.g. {Path(g.First().transform)} size {g.First().bounds.size:F2}");
sb.AppendLine("--- plain-colour cube props (no texture)");
foreach (var g in rs.Where(r => r.GetComponent<MeshFilter>()?.sharedMesh?.name == "Cube" && r.sharedMaterial != null && r.sharedMaterial.HasProperty("_BaseMap") && r.sharedMaterial.GetTexture("_BaseMap") == null).GroupBy(r => r.transform.parent ? r.transform.parent.name : "-").OrderByDescending(g => g.Count()).Take(25))
    sb.AppendLine($"{g.Count()}x under {g.Key}: {string.Join(", ", g.Take(5).Select(r => r.name + "(" + r.sharedMaterial.name + ")"))}");
return sb.ToString();
