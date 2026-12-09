using System.IO; using System.Linq; using System.Text; using System.Threading.Tasks; using UnityEngine; using UnityEngine.Rendering.Universal; using Reservoir;
public static class B3Play {
 static bool god = true;
 static void Keep() { var g = GameStateManager.Instance; if (g != null && g.State != ReservoirGameState.Playing && g.State != ReservoirGameState.Ending && g.State != ReservoirGameState.GameOver) g.SetState(ReservoirGameState.Playing); Time.timeScale = 1f; var h = Object.FindAnyObjectByType<PlayerHealth>(); if (h != null && god) { h.Invulnerable = true; if (h.CurrentHealth < h.MaxHealth && !h.IsDead) h.RestoreSavedHealth(h.MaxHealth); } }
 static async Task Secs(float s) { float end = Time.time + s; while (Time.time < end) { Keep(); await Task.Yield(); } }
 static ReservoirFirstPersonController P => Object.FindAnyObjectByType<ReservoirFirstPersonController>();
 static void Put(Vector3 at, float yaw) { var p = P; var cc = p.GetComponent<CharacterController>(); cc.enabled = false; p.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0)); cc.enabled = true; p.SetCursorCaptured(true); }
 static void Shot(string name) {
  var cam = P.PlayerCamera; var go = new GameObject("ShotCam"); var c = go.AddComponent<Camera>(); c.CopyFrom(cam); c.enabled = false;
  var d = go.AddComponent<UniversalAdditionalCameraData>(); d.renderPostProcessing = true; go.transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);
  var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); c.targetTexture = rt; c.Render();
  RenderTexture.active = rt; var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = null;
  File.WriteAllBytes(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "B3", "play_" + name + ".png")), tex.EncodeToPNG()); Object.Destroy(tex); Object.Destroy(go); rt.Release();
 }
 static Vector3 W(float x, float z) => new Vector3(x, -13.5f, z);
 static string State(ExitSequence s) {
  var ais = Object.FindObjectsByType<EnemyAI>(FindObjectsSortMode.None).Where(e => e.transform.position.y < -10).ToArray();
  var p = P.transform.position;
  return $"t {s.Elapsed:F1} rem {s.Remaining:F0} waves {s.WavesReleased}/{s.WaveCount}+{s.ReserveReleased} gates {s.GatesOpen} flood {s.Flooded} inner {s.InnerOpen} failed {s.Failed} | active {ais.Length} hunting {ais.Count(a => a.IsHunting)} near(<8m) {ais.Count(a => Vector3.Distance(a.transform.position, p) < 8f)} | HUD '{s.countdownText?.text}'";
 }
 static async Task<(MissionManager, PlayerHealth, ExitSequence, ExitKeypad, EscapeDoor)> Setup() {
  Keep();
  var hp = P.GetComponent<PlayerHealth>(); var mm = Object.FindAnyObjectByType<MissionManager>();
  if (mm.Player == null) typeof(MissionManager).GetField("player", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(mm, hp);
  Object.FindAnyObjectByType<MainPumpController>()?.RestoreSavedState(false); mm.RestoreSavedStage(MissionStage.Escape); await Secs(.2f);
  return (mm, hp, Object.FindAnyObjectByType<ExitSequence>(), Object.FindAnyObjectByType<ExitKeypad>(FindObjectsInactive.Include), Object.FindAnyObjectByType<EscapeDoor>());
 }
 public static async Task<string> Run() {
  var sb = new StringBuilder(); god = true;
  var (mm, hp, seq, pad, door) = await Setup();
  var subs = Object.FindAnyObjectByType<StorySubtitles>();
  // corridor
  Put(W(27.9f, 109.4f), 0f); await Secs(.4f); Put(W(27.9f, 111.6f), 0f); await Secs(1.2f);
  var shutter = GameObject.Find("HallShutter");
  sb.AppendLine($"corridor: note spoken {subs.HasSpoken("note_b3_arrive")} log entries {IncidentLog.Current?.UnlockedCount} shutterBlock {shutter.GetComponent<Collider>().enabled} stage {mm.Stage}");
  Put(W(27.9f, 113.8f), 0f); await Secs(.5f); Shot("0_corridor");
  // walk into the shutter: must not pass
  for (int i = 0; i < 40; i++) { P.GetComponent<CharacterController>().Move(Vector3.forward * .1f); await Task.Yield(); }
  sb.AppendLine($"push into shutter → z {P.transform.position.z:F2} (shutter at 116.8)");
  // wrong then right code
  bool bad = pad.Submit("1111"), good = pad.Submit("7392"); await Secs(.6f);
  sb.AppendLine($"code 1111 {bad}, 7392 {good}; started {seq.Started} objective '{mm.Objective}'");
  sb.AppendLine("+0.6s " + State(seq)); Put(W(27.9f, 114.2f), 0f); Shot("1_alarm");
  await Secs(2.6f); sb.AppendLine("+3.2s " + State(seq) + $" exitDoor open {door.IsOpen}");
  Shot("2_door_open");
  // up the hall, through each trigger
  foreach (var z in new[] { 120.6f, 122f, 126f, 128.4f, 131.6f, 135.4f, 139.2f, 142.4f, 147f })
  { Put(W(27.9f, z), 0f); await Secs(1.3f); sb.AppendLine($"z {z}: " + State(seq)); if (z == 131.6f) Shot("3_gates"); }
  Put(W(27.9f, 150f), 0f); await Secs(.3f); Shot("4_exit_light");
  sb.AppendLine("before escape: " + State(seq));
  Put(W(28f, 161f), 0f); await Secs(.2f); Put(W(28f, 162.7f), 0f); await Secs(1.5f);
  sb.AppendLine($"escape: stage {mm.Stage} escaped {seq.Escaped} failed {seq.Failed} state {GameStateManager.Instance?.State}");
  return sb.ToString();
 }
 public static async Task<string> RunFail() {
  var sb = new StringBuilder(); god = true;
  var (mm, hp, seq, pad, door) = await Setup();
  seq.duration = 7f;
  Put(W(27.9f, 113.8f), 0f); await Secs(.3f);
  pad.Submit("7392"); await Secs(3f); sb.AppendLine("+3s " + State(seq) + $" door {door.IsOpen}");
  god = false; hp.Invulnerable = false;
  Put(W(27.9f, 150f), 0f);
  foreach (var e in Object.FindObjectsByType<EnemyAI>(FindObjectsSortMode.None)) e.gameObject.SetActive(false);
  float t0 = Time.time; while (!seq.Failed && Time.time - t0 < 8f) { Keep(); await Task.Yield(); }
  sb.AppendLine($"failed {seq.Failed} at t {seq.Elapsed:F1}; door open {door.IsOpen}; HUD '{seq.countdownText?.text}'");
  await Secs(.5f); Shot("5_fail_locked");
  t0 = Time.time; while (!hp.IsDead && Time.time - t0 < 4f) { Keep(); await Task.Yield(); }
  sb.AppendLine($"player dead {hp.IsDead} hp {hp.CurrentHealth} state {GameStateManager.Instance?.State} objective '{mm.Objective}'");
  Put(W(28f, 162.7f), 0f); await Secs(.5f); sb.AppendLine($"walk-through after lock: stage {mm.Stage}");
  return sb.ToString();
 }
}
public static class B3Real {
 public static async Task<string> Run() {
  var sb = new StringBuilder();
  var g = GameStateManager.Instance; void K() { if (g != null && g.State == ReservoirGameState.Paused) g.SetState(ReservoirGameState.Playing); Time.timeScale = 1f; }
  var p = Object.FindAnyObjectByType<ReservoirFirstPersonController>(); var hp = p.GetComponent<PlayerHealth>(); var cc = p.GetComponent<CharacterController>();
  var mm = Object.FindAnyObjectByType<MissionManager>();
  if (mm.Player == null) typeof(MissionManager).GetField("player", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(mm, hp);
  Object.FindAnyObjectByType<MainPumpController>()?.RestoreSavedState(false); mm.RestoreSavedStage(MissionStage.Escape);
  hp.Invulnerable = false; hp.RestoreSavedHealth(hp.MaxHealth);
  var seq = Object.FindAnyObjectByType<ExitSequence>(); var pad = Object.FindAnyObjectByType<ExitKeypad>(FindObjectsInactive.Include);
  cc.enabled = false; p.transform.SetPositionAndRotation(new Vector3(27.9f, -13.5f, 114f), Quaternion.identity); cc.enabled = true;
  for (int i = 0; i < 20; i++) { K(); await Task.Yield(); }
  pad.Submit("7392");
  float t0 = Time.time; while (!seq.InnerOpen) { K(); await Task.Yield(); }
  sb.AppendLine($"shutter passable after {Time.time - t0:F1}s");
  { float w = Time.time + 15f; while (Time.time < w) { K(); await Task.Yield(); } }
  int minHp = hp.CurrentHealth; int hits = 0; int last = hp.CurrentHealth;
  var path = new[] { new Vector3(27.9f, 0, 120f), new Vector3(27.9f, 0, 134f), new Vector3(27.9f, 0, 140f), new Vector3(28f, 0, 163f) };
  int wp = 0; float tStart = Time.time;
  while (mm.Stage != MissionStage.Complete && !hp.IsDead && Time.time - tStart < 70f)
  {
   K();
   var pos = p.transform.position; var tgt = path[Mathf.Min(wp, path.Length - 1)]; tgt.y = pos.y;
   if (Vector3.Distance(pos, tgt) < .6f && wp < path.Length - 1) wp++;
   var dir = (tgt - pos).normalized;
   // steer around residents like a player would (sidestep, keep going forward)
   var push = Vector3.zero; foreach (var e in Object.FindObjectsByType<EnemyAI>()) { var d = pos - e.transform.position; d.y = 0; if (e.State != EnemyState.Dead && d.magnitude < 3f && d.z < 1.5f) push += new Vector3(d.x, 0, 0).normalized * (3f - d.magnitude); }
   var side = dir + push * .45f; side.x = Mathf.Clamp(side.x, -1.2f, 1.2f); if (pos.x < 25.6f) side.x = Mathf.Max(side.x, 0); if (pos.x > 30.2f) side.x = Mathf.Min(side.x, 0); dir = side.normalized; float mul = p.EffectiveWalkSpeed / Mathf.Max(.01f, p.WalkSpeed);
   cc.Move((dir * 4.3f * mul + Vector3.down * 2f) * Time.deltaTime);
   if (hp.CurrentHealth < last) { hits++; last = hp.CurrentHealth; var near = Object.FindObjectsByType<EnemyAI>().Where(e => e.State != EnemyState.Dead).OrderBy(e => Vector3.Distance(e.transform.position, pos)).Take(3).Select(e => $"{e.name}({e.State} {Vector3.Distance(e.transform.position, pos):0.0}m spd {e.CurrentSpeed:0.0} water {e.IsInWater})"); sb.AppendLine($"  hit t {seq.Elapsed:F1} z {pos.z:F1} x {pos.x:F1} hp {hp.CurrentHealth}: " + string.Join(", ", near)); } minHp = Mathf.Min(minHp, hp.CurrentHealth);
   await Task.Yield();
  }
  sb.AppendLine($"result: stage {mm.Stage} dead {hp.IsDead} time {Time.time - tStart:F1}s (seq t {seq.Elapsed:F1}) hits {hits} hp {hp.CurrentHealth}/{hp.MaxHealth} min {minHp} at z {p.transform.position.z:F1}");
  return sb.ToString();
 }
}
return await B3Real.Run();
