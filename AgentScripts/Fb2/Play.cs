using System.IO; using System.Linq; using System.Text; using System.Threading.Tasks; using UnityEngine; using UnityEngine.Rendering; using UnityEngine.Rendering.Universal; using Reservoir;
public static class Fb2Play {
 static void Keep() { var g = GameStateManager.Instance; if (g != null && g.State != ReservoirGameState.Playing) g.SetState(ReservoirGameState.Playing); Time.timeScale = 1f; }
 static async Task Secs(float s) { float end = Time.time + s; while (Time.time < end) { Keep(); await Task.Yield(); } }
 static ReservoirFirstPersonController P => Object.FindAnyObjectByType<ReservoirFirstPersonController>();
 static void Put(Vector3 at, float yaw) { var p = P; var cc = p.GetComponent<CharacterController>(); cc.enabled = false; p.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0)); cc.enabled = true; p.SetCursorCaptured(true); }
 static void Shot(string name) {
  var cam = P.PlayerCamera; var go = new GameObject("ShotCam"); var c = go.AddComponent<Camera>(); c.CopyFrom(cam); c.enabled = false;
  var d = go.AddComponent<UniversalAdditionalCameraData>(); d.renderPostProcessing = true; go.transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);
  var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); c.targetTexture = rt; c.Render();
  RenderTexture.active = rt; var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = null;
  File.WriteAllBytes(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "Fb2", "play_" + name + ".png")), tex.EncodeToPNG()); Object.Destroy(tex); Object.Destroy(go); rt.Release();
 }
 public static async Task<string> Ambush(bool turn) {
  var sb = new StringBuilder(); Keep();
  foreach (var e in Object.FindObjectsByType<EnemyAI>()) e.gameObject.SetActive(false);
  var fp = Object.FindAnyObjectByType<FlashlightPickup>(); var amb = Object.FindAnyObjectByType<TorchAmbush>();
  Put(new Vector3(12.9f, .05f, 29.4f), 125f); await Secs(1f); Shot("a0_seen");
  var t = fp.transform.position; Put(new Vector3(t.x, .05f, t.z + 1.1f), 180f); await Secs(.5f);
  var h = P.GetComponent<PlayerHealth>(); bool ok = fp.TryInteract(h, P.GetComponent<PlayerHydration>(), out var msg);
  sb.AppendLine($"take {ok} '{msg}' flashlight on {P.GetComponent<PlayerFlashlight>().torch.enabled}");
  if (turn) { await Secs(amb.reliefDelay + .3f); var p0 = P.transform.position; Put(p0, 15f); }
  float tw = Time.time; while (amb.phantom != null && !amb.phantom.activeSelf && Time.time - tw < 6f) { Keep(); await Task.Yield(); }
  sb.AppendLine($"appeared after {Time.time - tw:F2}s angle {amb.SpawnAngle:F0} door {amb.FromDoor}"); await Secs(.15f);
  var cam = P.PlayerCamera; var ph = amb.phantom;
  var vp = cam.WorldToViewportPoint(ph.transform.position + Vector3.up * 1.2f);
  sb.AppendLine($"spawn {amb.SpawnPoint:F2} phantom active {ph.activeSelf} at {ph.transform.position:F2} viewport {vp:F2}"); Shot("a1_burst");
  await Secs(.4f); vp = cam.WorldToViewportPoint(ph.transform.position + Vector3.up * 1.2f); sb.AppendLine($"+.2s active {ph.activeSelf} dist {Vector3.Distance(ph.transform.position, P.transform.position):F2} viewport {vp:F2}"); Shot("a2_close");
  foreach (var e in Object.FindObjectsByType<EnemyAI>()) sb.AppendLine($"  ACTIVE enemy {e.name} at {e.transform.position:F1} parent {e.transform.parent?.name}");
  await Secs(1.5f); sb.AppendLine($"after: active {ph.activeSelf} fired {amb.Fired}");
  var subs = Object.FindAnyObjectByType<StorySubtitles>(); subs.PlayOnce("probe_line", "테스트 대사"); await Secs(.3f);
  sb.AppendLine($"subtitle: spoken {subs.HasSpoken("probe_line")} line '{subs.CurrentLine}' scare remembered {subs.HasSpoken("scare_torch_ambush")}");
  return sb.ToString();
 }
 public static string Thirst() { Keep(); var p = P; p.GetComponent<PlayerHydration>().SetHydration(8f); p.GetComponent<PlayerHealth>().RestoreSavedHealth(100); return "ok"; }
 public static string Hurt() { Keep(); var p = P; p.GetComponent<PlayerHydration>().SetHydration(100f); p.GetComponent<PlayerHealth>().RestoreSavedHealth(18); return "ok"; }
 public static string Read() { Keep(); var v = Object.FindAnyObjectByType<VitalsVignette>(); var p = P; return $"thirst a {v.ThirstAlpha:F2} hurt a {v.HurtAlpha:F2} hp {p.GetComponent<PlayerHealth>().CurrentHealth} hyd {p.GetComponent<PlayerHydration>().CurrentHydration:F0} state {GameStateManager.Instance.State}"; }
}
