using System.Linq; using System.Text; using UnityEngine; using UnityEditor;
var sb = new StringBuilder(Reservoir.Editor.PumpRealPass.Import() + "\n");
foreach (var p in new[] { Reservoir.Editor.PumpRealPass.CabinetFbx, Reservoir.Editor.PumpRealPass.PipesFbx }) {
  var a = AssetDatabase.LoadAssetAtPath<GameObject>(p);
  foreach (var t in a.GetComponentsInChildren<Transform>(true)) {
    var mf = t.GetComponent<MeshFilter>(); var mr = t.GetComponent<MeshRenderer>();
    sb.AppendLine($"{t.name} lp {t.localPosition:F3} lr {t.localEulerAngles:F0} ls {t.localScale:F3} {(mr ? "b " + mr.bounds.center.ToString("F3") + " sz " + mr.bounds.size.ToString("F3") + " mat " + string.Join("/", mr.sharedMaterials.Select(m => m ? m.name : "-")) : "")}");
  }
}
return sb.ToString();
