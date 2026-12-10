using System.Linq; using System.Text; using UnityEditor; using UnityEngine;
public static class Inspect {
 public static string Run() {
  var sb = new StringBuilder();
  foreach (var p in new[] { "Assets/Reservoir/Prefabs/Recovery/PF_WaterBottle.prefab", "Assets/Reservoir/Prefabs/Recovery/PF_Bacchus.prefab" }) {
   var go = AssetDatabase.LoadAssetAtPath<GameObject>(p); sb.AppendLine("== " + p + " comps: " + string.Join(",", go.GetComponents<Component>().Select(c => c.GetType().Name)));
   foreach (var t in go.GetComponentsInChildren<Transform>(true)) {
    var r = t.GetComponent<Renderer>(); var mf = t.GetComponent<MeshFilter>();
    sb.AppendLine($"  {t.name} pos {t.localPosition} scl {t.localScale} active {t.gameObject.activeSelf}" + (r ? $" mesh {(mf && mf.sharedMesh ? mf.sharedMesh.name + " v" + mf.sharedMesh.vertexCount + " sub" + mf.sharedMesh.subMeshCount + " uv " + (mf.sharedMesh.uv.Length > 0) : "-")} en {r.enabled} mats [{string.Join("; ", r.sharedMaterials.Select(m => m ? $"{m.name}({m.shader.name} col {(m.HasColor("_BaseColor") ? m.GetColor("_BaseColor").ToString() : "")} surf {(m.HasFloat("_Surface") ? m.GetFloat("_Surface") : -1)} smooth {(m.HasFloat("_Smoothness") ? m.GetFloat("_Smoothness") : -1)} emis {m.IsKeywordEnabled("_EMISSION")} tex {(m.HasTexture("_BaseMap") && m.GetTexture("_BaseMap") ? m.GetTexture("_BaseMap").name : "-")})" : "null"))}]" : ""));
   }
  }
  var scene = Object.FindObjectsByType<Reservoir.AmmoPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
  foreach (var a in scene.Take(2)) { sb.AppendLine("== ammo " + a.name + " prefab " + PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(a.gameObject) + " comps " + string.Join(",", a.GetComponents<Component>().Select(c => c.GetType().Name)));
   foreach (var t in a.GetComponentsInChildren<Transform>(true)) { var r = t.GetComponent<Renderer>(); sb.AppendLine($"  {t.name} scl {t.lossyScale} {(r ? r.sharedMaterial?.name : "")}"); } }
  return sb.ToString();
 }
}
