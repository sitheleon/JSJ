using System.IO; using System.Linq; using System.Text; using UnityEngine; using UnityEditor; using UnityEditor.SceneManagement;
var sb = new StringBuilder(); string dir = Path.GetFullPath("Screenshots/Pump"); Directory.CreateDirectory(dir);
void Render(GameObject src, string name, Vector3[] dirs) {
  var scene = EditorSceneManager.NewPreviewScene();
  var go = Object.Instantiate(src); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene); go.transform.position = Vector3.zero;
  var rs = go.GetComponentsInChildren<Renderer>(); var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
  var lg = new GameObject("L"); var l = lg.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.5f; lg.transform.rotation = Quaternion.Euler(40, -30, 0); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(lg, scene);
  var cg = new GameObject("C"); var cam = cg.AddComponent<Camera>(); cam.scene = scene; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.3f, .3f, .32f); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cg, scene);
  float rad = b.extents.magnitude; int k = 0;
  foreach (var d in dirs) {
    cg.transform.position = b.center + d.normalized * rad * 2.6f; cg.transform.LookAt(b.center); cam.nearClipPlane = .01f; cam.farClipPlane = 100;
    var rt = new RenderTexture(400, 400, 24); cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
    var tex = new Texture2D(400, 400, TextureFormat.RGB24, false); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 400, 400), 0, 0); tex.Apply(); RenderTexture.active = null;
    File.WriteAllBytes(Path.Combine(dir, $"piece_{name}_{k++}.png"), tex.EncodeToPNG()); rt.Release();
  }
  EditorSceneManager.ClosePreviewScene(scene);
}
var cab = AssetDatabase.LoadAssetAtPath<GameObject>(Reservoir.Editor.PumpRealPass.CabinetFbx);
Render(cab, "cab", new[] { new Vector3(.3f, .2f, -1), new Vector3(.3f, .2f, 1) });
var pipes = AssetDatabase.LoadAssetAtPath<GameObject>(Reservoir.Editor.PumpRealPass.PipesFbx);
foreach (Transform c in pipes.transform) Render(c.gameObject, c.name.Replace("modular_industrial_pipes_01_", ""), new[] { new Vector3(.2f, .15f, -1), new Vector3(1, .15f, .2f) });
return "ok";
