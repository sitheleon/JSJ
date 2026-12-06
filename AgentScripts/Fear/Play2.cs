using System.Linq; using System.Text; using System.Threading.Tasks; using UnityEngine; using UnityEngine.AI; using Reservoir;
public static class FearPlay2 {
 static void Keep() { var g = GameStateManager.Instance; if (g != null && g.State != ReservoirGameState.Playing) g.SetState(ReservoirGameState.Playing); Time.timeScale = 1f; var h = Object.FindAnyObjectByType<PlayerHealth>(); if (h != null) h.Invulnerable = true; }
 static ReservoirFirstPersonController P => Object.FindAnyObjectByType<ReservoirFirstPersonController>();
 static void Put(Vector3 at, float yaw) { var p = P; var cc = p.GetComponent<CharacterController>(); cc.enabled = false; p.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0)); cc.enabled = true; p.SetCursorCaptured(true); }
 public static async Task<string> Run() {
  var sb = new StringBuilder(); Keep();
  var fd = Object.FindAnyObjectByType<FearDirector>(); fd.haunts = false;
  foreach (var e in Object.FindObjectsByType<EnemyAI>()) e.gameObject.SetActive(false);
  var spots = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include).OrderBy(e => e.name).Select(e => e.transform.position).Where((p, i) => i % 5 == 0).Take(6).ToList();
  int n = 0;
  foreach (var s in spots) {
   if (!NavMesh.SamplePosition(s, out var nh, 3f, NavMesh.AllAreas)) continue;
   for (int k = 0; k < 4 && n < 3; k++) {
    Put(nh.position + Vector3.up * .05f, k * 90f); float w = Time.time + .3f; while (Time.time < w) { Keep(); await Task.Yield(); }
    fd.Play(FearDirector.Haunt.Apparition); float t0 = Time.time; bool shown = false; float vanished = -1;
    while (fd.Busy && Time.time - t0 < 10f) { Keep();
     if (!shown && fd.phantom.activeSelf) { shown = true; float w2 = Time.time + .15f; while (Time.time < w2) { Keep(); await Task.Yield(); } FearShot.Shot("5_apparition_" + n);
      var to = fd.phantom.transform.position - P.transform.position; to.y = 0; Put(P.transform.position, Quaternion.LookRotation(to).eulerAngles.y); t0 = Time.time; }
     if (shown && vanished < 0 && !fd.phantom.activeSelf) { vanished = Time.time - t0; FearShot.Shot("6_gone_" + n); }
     await Task.Yield(); }
    sb.AppendLine($"spot {nh.position:F1} yaw {k*90}: shown {shown} vanished after look {vanished:F2}s");
    if (shown) { n++; break; }
   }
  }
  fd.haunts = true;
  return sb.ToString();
 }
}
public static class FearShot {
 public static void Shot(string name) {
  var cam = Object.FindAnyObjectByType<ReservoirFirstPersonController>().PlayerCamera; var go = new GameObject("ShotCam"); var c = go.AddComponent<Camera>(); c.CopyFrom(cam); c.enabled = false;
  var d = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); d.renderPostProcessing = true; go.transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);
  var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); c.targetTexture = rt; c.Render();
  RenderTexture.active = rt; var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = null;
  System.IO.File.WriteAllBytes(System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "Screenshots", "Fear", name + ".png")), tex.EncodeToPNG()); Object.Destroy(tex); Object.Destroy(go); rt.Release();
 }
}
