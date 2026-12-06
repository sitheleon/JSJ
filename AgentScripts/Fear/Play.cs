using System.IO; using System.Linq; using System.Text; using System.Threading.Tasks; using UnityEngine; using UnityEngine.AI; using UnityEngine.Rendering.Universal; using Reservoir;
public static class FearPlay {
 static void Keep() { var g = GameStateManager.Instance; if (g != null && g.State != ReservoirGameState.Playing) g.SetState(ReservoirGameState.Playing); Time.timeScale = 1f; var h = Object.FindAnyObjectByType<PlayerHealth>(); if (h != null) { h.Invulnerable = true; if (h.CurrentHealth < h.MaxHealth) h.RestoreSavedHealth(h.MaxHealth); } }
 static async Task Secs(float s) { float end = Time.time + s; while (Time.time < end) { Keep(); await Task.Yield(); } }
 static ReservoirFirstPersonController P => Object.FindAnyObjectByType<ReservoirFirstPersonController>();
 static void Put(Vector3 at, float yaw) { var p = P; var cc = p.GetComponent<CharacterController>(); cc.enabled = false; p.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0)); cc.enabled = true; p.SetCursorCaptured(true); }
 static void Shot(string name) {
  var cam = P.PlayerCamera; var go = new GameObject("ShotCam"); var c = go.AddComponent<Camera>(); c.CopyFrom(cam); c.enabled = false;
  var d = go.AddComponent<UniversalAdditionalCameraData>(); d.renderPostProcessing = true; go.transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);
  var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); c.targetTexture = rt; c.Render();
  RenderTexture.active = rt; var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = null;
  File.WriteAllBytes(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "Fear", name + ".png")), tex.EncodeToPNG()); Object.Destroy(tex); Object.Destroy(go); rt.Release();
 }
 public static async Task<string> Run() {
  var sb = new StringBuilder(); Keep();
  var fd = Object.FindAnyObjectByType<FearDirector>(); if (fd == null) return "no FearDirector";
  fd.haunts = false;
  var hud = Object.FindAnyObjectByType<BodycamHud>(); var foley = P.GetComponent<PlayerFoley>(); var torch = P.GetComponent<PlayerFlashlight>();
  torch.Grant(true);
  foreach (var e in Object.FindObjectsByType<EnemyAI>()) e.gameObject.SetActive(false);
  var start = P.transform.position; var startYaw = P.transform.eulerAngles.y;
  await Secs(1.5f);
  sb.AppendLine($"calm: fear {FearDirector.Fear:F2} HR {hud?.HeartRate:F0} torch {torch.torch.intensity:F2}/{torch.intensity:F2} stress {hud?.Stress:F2}");

  // 1) a resident 6 m ahead
  var en = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include).Where(e => e.name.StartsWith("Corridor_Enemy")).OrderBy(e => e.name).First();
  var ep = en.transform.position; var fw = en.transform.forward; fw.y = 0; fw.Normalize();
  Vector3 spot = ep + fw * 7f; if (NavMesh.SamplePosition(spot, out var nh, 3f, NavMesh.AllAreas)) spot = nh.position;
  Put(spot + Vector3.up * .05f, Quaternion.LookRotation(-fw).eulerAngles.y); await Secs(.3f);
  en.gameObject.SetActive(true);
  float minI = 99, maxI = 0; bool lunged = false; float maxSpeed = 0;
  for (float t = 0; t < 5f; t += Time.deltaTime) {
   Keep(); var dirE = en.transform.position - P.transform.position; dirE.y = 0; if (dirE.sqrMagnitude > .01f) Put(P.transform.position, Quaternion.LookRotation(dirE).eulerAngles.y);
   minI = Mathf.Min(minI, torch.torch.intensity); maxI = Mathf.Max(maxI, torch.torch.intensity); lunged |= en.Lunging; maxSpeed = Mathf.Max(maxSpeed, en.CurrentSpeed);
   if (Mathf.Abs(t - 2f) < Time.deltaTime) { Shot("1_near"); sb.AppendLine($"t2: d {Vector3.Distance(en.transform.position, P.transform.position):F1} state {en.State} fear {FearDirector.Fear:F2} HR {hud?.HeartRate:F0} stress {hud?.Stress:F2}"); }
   await Task.Yield();
  }
  sb.AppendLine($"near: fear {FearDirector.Fear:F2} HR {hud?.HeartRate:F0} stress {hud?.Stress:F2} torch range {minI:F2}..{maxI:F2} lunged {lunged} land {en.LandSpeed:F2} maxSpeed {maxSpeed:F2} state {en.State} d {Vector3.Distance(en.transform.position, P.transform.position):F1}");
  Shot("2_close");
  en.gameObject.SetActive(false);
  await Secs(6f); sb.AppendLine($"after 6s: fear {FearDirector.Fear:F2}");

  // 2) haunts at the level start
  Put(start, startYaw); await Secs(.5f);
  foreach (var yaw in new[] { 0f, 90f, 180f, 270f }) {
   Put(start, startYaw + yaw); await Secs(.2f);
   bool ok = fd.Play(FearDirector.Haunt.Apparition); float t0 = Time.time; bool shown = false;
   while (fd.Busy && Time.time - t0 < 10f) { Keep(); if (!shown && fd.phantom.activeSelf) { shown = true; await Secs(.1f); Shot("3_apparition_" + yaw); sb.AppendLine($"apparition yaw {yaw}: at {fd.phantom.transform.position:F1} d {Vector3.Distance(fd.phantom.transform.position, P.transform.position):F1}");
     var to = fd.phantom.transform.position - P.transform.position; to.y = 0; Put(P.transform.position, Quaternion.LookRotation(to).eulerAngles.y); }
    await Task.Yield(); }
   sb.AppendLine($"apparition yaw {yaw}: started {ok} shown {shown} ended {!fd.Busy} after {Time.time - t0:F1}s");
   if (shown) break;
  }
  await Secs(1f);
  Put(start, startYaw); await Secs(.3f);
  {
   bool ok = fd.Play(FearDirector.Haunt.TorchDeath); float t0 = Time.time; bool shown = false; int shots = 0;
   while (fd.Busy && Time.time - t0 < 10f) { Keep(); if (fd.phantom.activeSelf && torch.torch.intensity > .3f * torch.intensity && shots < 1) { shots++; shown = true; Shot("4_torchdeath_flash"); } await Task.Yield(); }
   sb.AppendLine($"torchdeath: started {ok} figure-in-flash {shown} took {Time.time - t0:F1}s torch after {torch.torch.intensity:F2}");
  }
  {
   bool ok = fd.Play(FearDirector.Haunt.Footsteps); float t0 = Time.time; var src = fd.source; var seen = new System.Collections.Generic.List<string>(); Vector3 last = Vector3.zero;
   while (fd.Busy && Time.time - t0 < 10f) { Keep(); if ((src.transform.position - last).sqrMagnitude > .01f) { last = src.transform.position; seen.Add(Vector3.Distance(last, P.PlayerCamera.transform.position).ToString("F1")); } await Task.Yield(); }
   sb.AppendLine($"footsteps: {ok} distances {string.Join(",", seen)} took {Time.time - t0:F1}s");
  }
  foreach (var h in new[] { FearDirector.Haunt.Breath, FearDirector.Haunt.Distant }) { bool ok = fd.Play(h); float t0 = Time.time; while (fd.Busy && Time.time - t0 < 8f) { Keep(); await Task.Yield(); } sb.AppendLine($"{h}: {ok} {Time.time - t0:F1}s"); }
  sb.AppendLine("played " + fd.HauntsPlayed);
  fd.haunts = true;
  return sb.ToString();
 }
}
