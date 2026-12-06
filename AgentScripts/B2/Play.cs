using System.IO; using System.Linq; using System.Text; using System.Threading.Tasks; using UnityEngine; using UnityEngine.Rendering.Universal; using Reservoir;
public static class B2Play {
 static void Keep() { var g = GameStateManager.Instance; if (g != null && g.State != ReservoirGameState.Playing) g.SetState(ReservoirGameState.Playing); Time.timeScale = 1f; var h = Object.FindAnyObjectByType<PlayerHealth>(); if (h != null) { h.Invulnerable = true; if (h.CurrentHealth < h.MaxHealth) h.RestoreSavedHealth(h.MaxHealth); } }
 static async Task Secs(float s) { float end = Time.time + s; while (Time.time < end) { Keep(); await Task.Yield(); } }
 static ReservoirFirstPersonController P => Object.FindAnyObjectByType<ReservoirFirstPersonController>();
 static void Put(Vector3 at, float yaw) { var p = P; var cc = p.GetComponent<CharacterController>(); cc.enabled = false; p.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0)); cc.enabled = true; p.SetCursorCaptured(true); }
 static void Look(Vector3 target) { var d = target - P.transform.position; d.y = 0; Put(P.transform.position, Quaternion.LookRotation(d).eulerAngles.y); }
 static void Shot(string name) {
  var cam = P.PlayerCamera; var go = new GameObject("ShotCam"); var c = go.AddComponent<Camera>(); c.CopyFrom(cam); c.enabled = false;
  var d = go.AddComponent<UniversalAdditionalCameraData>(); d.renderPostProcessing = true; go.transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);
  var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); c.targetTexture = rt; c.Render();
  RenderTexture.active = rt; var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = null;
  File.WriteAllBytes(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "B2", "play_" + name + ".png")), tex.EncodeToPNG()); Object.Destroy(tex); Object.Destroy(go); rt.Release();
 }
 static string E(params EnemyAI[] es) { var p = P.transform.position; return string.Join(" | ", es.Where(e => e).Select(e => $"{e.name} act {e.gameObject.activeInHierarchy} d {Vector3.Distance(e.transform.position, p):F1} hunt {e.IsHunting}")); }
 static EnemyAI[] Members(EnemyWave w) => w.enemies.Where(e => e).Select(e => e.GetComponent<EnemyAI>()).ToArray();
 public static async Task<string> Run() {
  var sb = new StringBuilder(); Keep();
  var hp = P.GetComponent<PlayerHealth>(); hp.Invulnerable = true; var hy = P.GetComponent<PlayerHydration>();
  foreach (var e in Object.FindObjectsByType<EnemyAI>()) e.gameObject.SetActive(false);
  var mm = Object.FindAnyObjectByType<MissionManager>();
  var valves = Object.FindObjectsByType<ValveController>(FindObjectsSortMode.None).OrderBy(v => v.name).ToArray();
  var pump = Object.FindAnyObjectByType<MainPumpController>();
  var waves = Object.FindObjectsByType<EnemyWave>(FindObjectsSortMode.None);
  var waveA = waves.First(w => w.name == "Wave_A_ValvesClosed"); var waveB = waves.First(w => w.name == "Wave_B_PumpStopped");
  var amb = Object.FindAnyObjectByType<ValveAmbush>();
  var seqs = Object.FindObjectsByType<SoundScareSequence>(FindObjectsSortMode.None).ToDictionary(s => s.name);
  var charge = Object.FindObjectsByType<ScareEvent>(FindObjectsSortMode.None).First(s => s.id == "b2_charge");

  // 0) 괴물 갑툭튀: walk east into the top-right corridor
  var ct = charge.transform.position; Put(new Vector3(ct.x - 2.5f, -5.95f, ct.z), 90f); await Secs(.4f);
  Put(new Vector3(ct.x, -5.95f, ct.z), 90f); float t0 = Time.time; while (!charge.Fired && Time.time - t0 < 3f) { Keep(); await Task.Yield(); }
  await Secs(.55f); Shot("0_charge"); sb.AppendLine($"charge fired {charge.Fired}");
  await Secs(2.5f);

  // 1) valve 1 → pillar ambush
  sb.AppendLine("mission player: " + (mm.Player ? mm.Player.name : "NULL") + " same " + (mm.Player == hp)); if (mm.Player == null) typeof(MissionManager).GetField("player", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(mm, hp);
  mm.RestoreSavedStage(MissionStage.CloseValves); await Secs(.2f);
  var va = valves[0].transform; Put(va.position - va.forward * 1.3f + Vector3.down * 1.35f, va.eulerAngles.y); await Secs(.3f);
  sb.AppendLine($"stage {mm.Stage}; ambush enemy before: {E(amb.enemy)}");
  bool ok = valves[0].TryInteract(hp, hy, out var res); sb.AppendLine($"valve A interact {ok} '{res}'");
  t0 = Time.time; while (!valves[0].IsClosed && Time.time - t0 < 8f) { Keep(); await Task.Yield(); }
  sb.AppendLine($"valve A closed after {Time.time - t0:F1}s");
  t0 = Time.time; while (!amb.Released && Time.time - t0 < 4f) { Keep(); await Task.Yield(); }
  Look(amb.hideSpot.position); await Secs(.1f); Shot("1_pillar_a"); sb.AppendLine($"ambush released {amb.Released} after {Time.time - t0:F2}s: {E(amb.enemy)}");
  await Secs(.9f); Shot("1_pillar_b"); sb.AppendLine("+1s: " + E(amb.enemy));
  await Secs(1.5f); sb.AppendLine("+2.5s: " + E(amb.enemy));
  amb.enemy.gameObject.SetActive(false);

  // 2) valve 2 → wave A
  var vb = valves[1].transform; Put(vb.position - vb.forward * 1.3f + Vector3.down * 1.35f, vb.eulerAngles.y); await Secs(.3f);
  ok = valves[1].TryInteract(hp, hy, out res); t0 = Time.time; while (!valves[1].IsClosed && Time.time - t0 < 8f) { Keep(); await Task.Yield(); }
  await Secs(.5f); sb.AppendLine($"valve B {ok}; stage {mm.Stage}; wave A spawned {waveA.Spawned}: {E(Members(waveA))}");
  await Secs(3f); sb.AppendLine("wave A +3s: " + E(Members(waveA)));
  foreach (var e in Members(waveA)) e.gameObject.SetActive(false);

  // 3) pump → wave B
  var pt = pump.transform; Put(pt.position - pt.forward * 1.5f + Vector3.up * .05f, pt.eulerAngles.y); await Secs(.3f);
  sb.AppendLine($"pre-pump: stage {mm.Stage} all {mm.AllValvesClosed} can {mm.CanStopPump} dead {hp.IsDead} player {mm.Player == hp} hp {hp.CurrentHealth}");
  ok = pump.TryInteract(hp, hy, out res); await Secs(.6f);
  sb.AppendLine($"pump {ok} '{res}' stage {mm.Stage}; wave B {waveB.Spawned}: {E(Members(waveB))}");
  foreach (var e in Members(waveB)) e.gameObject.SetActive(false);

  // 4) sound scares on the way to B3
  foreach (var (n, yaw) in new[] { ("SC_Sound_EscapeNorth", 0f), ("SC_Sound_StairTop", 0f) }) {
   var s = seqs[n]; var at = s.transform.position; Put(new Vector3(at.x, -5.95f, at.z - 2f), yaw); await Secs(.3f);
   Put(new Vector3(at.x, -5.95f, at.z), yaw); t0 = Time.time; await Secs(.3f);
   sb.Append($"{n}: fired {s.Fired}"); await Secs(5f); sb.AppendLine($" played {s.Played}/{s.cues.Length} ({string.Join(",", s.cues.Select(c => c.clip ? c.clip.name : "NULL"))})");
  }
  return sb.ToString();
 }
}
