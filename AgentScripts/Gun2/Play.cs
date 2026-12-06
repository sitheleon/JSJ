using System.IO; using System.Linq; using System.Text; using System.Threading.Tasks; using UnityEngine; using UnityEngine.InputSystem; using UnityEngine.InputSystem.LowLevel; using Reservoir;
public static class GunPlay {
 static void Keep() { var g = GameStateManager.Instance; if (g != null && g.State != ReservoirGameState.Playing) g.SetState(ReservoirGameState.Playing); Time.timeScale = 1f; }
 static async Task Secs(float s) { float end = Time.time + s; while (Time.time < end) { Keep(); await Task.Yield(); } }
 static void Shot(string name, StringBuilder sb) {
  var w = Object.FindAnyObjectByType<PlayerWeapon>(); var cam = w.GetComponentInChildren<Camera>(true);
  var go = new GameObject("ShotCam"); var c = go.AddComponent<Camera>(); c.CopyFrom(cam); c.enabled = false;
  var d = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); d.renderPostProcessing = true;
  go.transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);
  var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); c.targetTexture = rt; c.Render();
  RenderTexture.active = rt; var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = null;
  string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "FpsPistol")); Directory.CreateDirectory(dir);
  File.WriteAllBytes(Path.Combine(dir, "play_" + name + ".png"), tex.EncodeToPNG());
  Object.Destroy(tex); Object.Destroy(go); rt.Release();
  var vm = Object.FindAnyObjectByType<PistolViewModel>(); sb.AppendLine($"{name}: state {vm.State} t {vm.ClipTime:F2} mag {w.Ammo.Magazine} reloading {w.Ammo.IsReloading} events {vm.EventsPlayed}");
 }
 public static async Task<string> Run() {
  var sb = new StringBuilder(); Keep();
  foreach (var e in Object.FindObjectsByType<EnemyAI>()) e.gameObject.SetActive(false);
  var w = Object.FindAnyObjectByType<PlayerWeapon>(); var vm = Object.FindAnyObjectByType<PistolViewModel>();
  await Secs(1f); Shot("1_idle", sb);
  w.TryFire(); await Task.Yield(); await Task.Yield(); Shot("2_fire", sb);
  await Secs(.5f); w.Ammo.BeginReload(); await Secs(w.Ammo.ReloadDuration * .4f); Shot("3_reload", sb);
  await Secs(w.Ammo.ReloadDuration * .8f); Shot("4_after_reload", sb);
  w.Ammo.RestoreSavedAmmo(0, 30); vm.PreviewShot(); await Secs(.4f); Shot("5_empty", sb);
  w.Ammo.BeginReload(); await Secs(w.Ammo.ReloadDuration * .5f); Shot("6_empty_reload", sb); await Secs(w.Ammo.ReloadDuration * .7f); Shot("7_after_empty", sb);
  float end = Time.time + 1.2f; while (Time.time < end) { Keep(); InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.W)); await Task.Yield(); }
  Shot("8_walk", sb); InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState()); await Secs(.6f); Shot("9_stopped", sb);
  return sb.ToString();
 }
}
