// Renders candidate model assets in a preview scene → Screenshots/Pump/asset_*.png, plus bounds/hierarchy
using System.IO; using System.Linq; using System.Text; using UnityEngine; using UnityEditor; using UnityEditor.SceneManagement;
var sb = new StringBuilder();
string dir = Path.GetFullPath("Screenshots/Pump"); Directory.CreateDirectory(dir);
var paths = new[] { "Assets/_Game/Assets/NEWaRT/electric_box_-_19mb.glb", "Assets/_Game/Realistic/Models/power_box_01/power_box_01_1k.fbx", "Assets/_Game/Realistic/Models/utility_box_01/utility_box_01_1k.fbx", "Assets/_Game/Assets/pressure_gauge_animated.glb", "Assets/_Game/Assets/poppy_playtime_chapter_3__electric_pipes.glb" };
foreach (var p in paths) {
  var asset = AssetDatabase.LoadAssetAtPath<GameObject>(p); if (!asset) { sb.AppendLine("missing " + p); continue; }
  var scene = EditorSceneManager.NewPreviewScene();
  var go = (GameObject)Object.Instantiate(asset); SceneManagement_Move(go, scene);
  var rs = go.GetComponentsInChildren<Renderer>(); var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
  sb.AppendLine($"{Path.GetFileName(p)} bounds c {b.center:F2} size {b.size:F2} renderers {rs.Length} tris {go.GetComponentsInChildren<MeshFilter>().Sum(f => f.sharedMesh ? f.sharedMesh.triangles.Length / 3 : 0)} mats {string.Join("/", rs.SelectMany(r => r.sharedMaterials).Where(m => m).Select(m => m.name).Distinct().Take(8))}");
  var lg = new GameObject("L"); var l = lg.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.6f; lg.transform.rotation = Quaternion.Euler(35, -30, 0); SceneManagement_Move(lg, scene);
  var cg = new GameObject("C"); var cam = cg.AddComponent<Camera>(); cam.scene = scene; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.25f, .25f, .27f); SceneManagement_Move(cg, scene);
  float rad = b.extents.magnitude;
  foreach (var (tag, dirv) in new[] { ("a", new Vector3(.6f, .35f, -1f)), ("b", new Vector3(-.6f, .35f, 1f)) }) {
    cg.transform.position = b.center + dirv.normalized * rad * 2.4f; cg.transform.LookAt(b.center); cam.nearClipPlane = rad * .05f; cam.farClipPlane = rad * 10;
    var rt = new RenderTexture(640, 480, 24); cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
    var tex = new Texture2D(640, 480, TextureFormat.RGB24, false); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 640, 480), 0, 0); tex.Apply(); RenderTexture.active = null;
    File.WriteAllBytes(Path.Combine(dir, "asset_" + Path.GetFileNameWithoutExtension(p).Replace(" ", "_") + "_" + tag + ".png"), tex.EncodeToPNG()); rt.Release();
  }
  EditorSceneManager.ClosePreviewScene(scene);
}
return sb.ToString();
static void SceneManagement_Move(GameObject g, UnityEngine.SceneManagement.Scene s) => UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(g, s);
