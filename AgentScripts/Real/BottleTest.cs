using System.Linq; using System.Text; using UnityEditor; using UnityEngine;
public static class BottleTest {
 public static string Run() {
  var sb = new StringBuilder();
  var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Reservoir/Prefabs/Recovery/PF_WaterBottle.prefab");
  foreach (var mode in new[] { "all", "noFill", "noBody", "noLabel", "onlyBody" }) {
   var pru = new PreviewRenderUtility();
   try {
    var go = pru.InstantiatePrefabInScene(asset);
    var rs = go.GetComponentsInChildren<Renderer>(true);
    foreach (var r in rs) {
     if (mode == "noFill" && r.name == "WaterFill") r.enabled = false;
     if (mode == "noBody" && r.name == "WaterBottleModel") r.enabled = false;
     if (mode == "noLabel" && r.name == "Label") r.enabled = false;
     if (mode == "onlyBody" && r.name != "WaterBottleModel") r.enabled = false;
    }
    var b = new Bounds(go.transform.position + Vector3.up * .1f, Vector3.one * .25f);
    var cam = pru.camera; cam.fieldOfView = 18; cam.nearClipPlane = .01f; cam.farClipPlane = 20;
    cam.transform.position = b.center + new Vector3(0, .05f, -1f); cam.transform.LookAt(b.center);
    pru.lights[0].intensity = 1.2f; pru.lights[0].transform.rotation = Quaternion.Euler(35, -40, 0); pru.lights[1].intensity = .5f;
    cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
    pru.BeginStaticPreview(new Rect(0, 0, 128, 128)); pru.Render(true); var t = pru.EndStaticPreview();
    // mean brightness of the middle column of the bottle (body, below label is at ~40%..)
    float sum = 0; int n = 0; for (int y = 70; y < 100; y++) for (int x = 58; x < 70; x++) { var c = t.GetPixel(x, y); sum += c.grayscale; n++; }
    sb.AppendLine($"{mode}: body-region brightness {sum / n:F3}");
    System.IO.File.WriteAllBytes("Screenshots/Real/test_" + mode + ".png", t.EncodeToPNG());
   } finally { pru.Cleanup(); }
  }
  var body = asset.GetComponentsInChildren<MeshFilter>(true).First(f => f.name == "WaterBottleModel").sharedMesh;
  sb.AppendLine($"body mesh: sub0 tris {body.GetIndexCount(0) / 3} sub1 tris {body.GetIndexCount(1) / 3} bounds {body.bounds.size}");
  var n0 = body.normals; int inward = 0; var v = body.vertices; for (int i = 0; i < v.Length; i++) { var radial = new Vector3(v[i].x - body.bounds.center.x, 0, v[i].z - body.bounds.center.z); if (Vector3.Dot(radial, n0[i]) < 0) inward++; }
  sb.AppendLine($"normals pointing inward: {inward}/{v.Length}");
  return sb.ToString();
 }
}
