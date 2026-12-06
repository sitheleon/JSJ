using System.IO; using System.Linq; using System.Text; using System.Threading.Tasks; using UnityEngine; using UnityEngine.Rendering.Universal; using Reservoir;
public static class Fb2Play2 {
 static void Keep() { var g = GameStateManager.Instance; if (g != null && g.State != ReservoirGameState.Playing) g.SetState(ReservoirGameState.Playing); Time.timeScale = 1f; }
 static async Task Secs(float s) { float end = Time.time + s; while (Time.time < end) { Keep(); await Task.Yield(); } }
 static ReservoirFirstPersonController P => Object.FindAnyObjectByType<ReservoirFirstPersonController>();
 static void Put(Vector3 at, float yaw) { var p = P; var cc = p.GetComponent<CharacterController>(); cc.enabled = false; p.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0)); cc.enabled = true; p.SetCursorCaptured(true); }
 static void Shot(string name) {
  var cam = P.PlayerCamera; var go = new GameObject("ShotCam"); var c = go.AddComponent<Camera>(); c.CopyFrom(cam); c.enabled = false;
  var d = go.AddComponent<UniversalAdditionalCameraData>(); d.renderPostProcessing = true; go.transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);
  var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); c.targetTexture = rt; c.Render();
  RenderTexture.active = rt; var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = null;
  File.WriteAllBytes(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "Fb2", "real_" + name + ".png")), tex.EncodeToPNG()); Object.Destroy(tex); Object.Destroy(go); rt.Release();
 }
 static string Enemies(TorchAmbush amb) { var p = P.transform.position; return string.Join(" | ", amb.enemies.Select(e => $"{e.name} act {e.gameObject.activeInHierarchy} d {Vector3.Distance(e.transform.position, p):F1} hunt {e.IsHunting}")); }
 public static async Task<string> Run(bool turn) {
  var sb = new StringBuilder(); Keep();
  var amb = Object.FindAnyObjectByType<TorchAmbush>(); var fp = Object.FindAnyObjectByType<FlashlightPickup>();
  foreach (var e in Object.FindObjectsByType<EnemyAI>()) e.gameObject.SetActive(false);   // only the active ones: the residents are held back
  P.GetComponent<PlayerHealth>().Invulnerable = true;
  // walk-in: approach along the corridor to the torch
  Put(new Vector3(6f, .05f, 30.5f), 90f); await Secs(.8f); sb.AppendLine("approach: " + Enemies(amb));
  Put(new Vector3(11.5f, .05f, 29.5f), 110f); await Secs(.8f); sb.AppendLine("near torch: " + Enemies(amb));
  var t = fp.transform.position; Put(new Vector3(t.x, .05f, t.z + 1.1f), 180f); await Secs(.6f); sb.AppendLine("at torch: " + Enemies(amb));
  fp.TryInteract(P.GetComponent<PlayerHealth>(), P.GetComponent<PlayerHydration>(), out _);
  if (turn) { await Secs(amb.reliefDelay + .3f); Put(P.transform.position, 15f); }
  float tw = Time.time; while (!amb.Released && Time.time - tw < 6f) { Keep(); await Task.Yield(); }
  sb.AppendLine($"released after {Time.time - tw:F2}s door {amb.FromDoor} angle {amb.SpawnAngle:F0}");
  await Secs(.35f); Shot("1_" + turn); sb.AppendLine("+.35: " + Enemies(amb));
  await Secs(.8f); Shot("2_" + turn); sb.AppendLine("+1.15: " + Enemies(amb));
  await Secs(1.2f); sb.AppendLine("+2.35: " + Enemies(amb));
  return sb.ToString();
 }
}
