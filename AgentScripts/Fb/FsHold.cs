using UnityEngine; using Reservoir; using System.Linq; using System.Reflection;
public static class FsHold {
 static void Keep() { var gsm = GameStateManager.Instance; if (gsm != null && gsm.State != ReservoirGameState.Playing) gsm.SetState(ReservoirGameState.Playing); var h = Object.FindAnyObjectByType<PlayerHealth>(); if (h) { h.Invulnerable = true; h.RestoreSavedHealth(100); } }
 public static string Start() {
  Keep();
  var pump = Object.FindAnyObjectByType<MainPumpController>(); pump.RestoreSavedState(false); Object.FindAnyObjectByType<MissionManager>().RestoreSavedStage(MissionStage.Escape);
  // the residents of the walk up the hall are not part of this test
  var seq = Object.FindAnyObjectByType<ExitSequence>(FindObjectsInactive.Include);
  var hold = new System.Collections.Generic.HashSet<GameObject>(seq.waves.SelectMany(w => w.enemies));
  foreach (var e in Object.FindObjectsByType<EnemyAI>()) if (!hold.Contains(e.gameObject)) e.gameObject.SetActive(false);
  var pad = Object.FindAnyObjectByType<ExitKeypad>();
  var p = Object.FindAnyObjectByType<ReservoirFirstPersonController>(); var cc = p.GetComponent<CharacterController>();
  var at = pad.transform.position + Vector3.down * 1.4f - pad.transform.forward * 1.2f;
  cc.enabled = false; p.transform.SetPositionAndRotation(at, Quaternion.Euler(0, 180, 0)); cc.enabled = true;
  bool ok = pad.Submit(pad.code); ExitKeypad.CloseIfOpen();
  return $"submit {ok} started {seq.Started} waves {seq.WaveCount} dur {seq.duration}";
 }
 public static string Tick() {
  Keep();
  var seq = Object.FindAnyObjectByType<ExitSequence>();
  bool kill = System.IO.File.Exists("AgentScripts/Fb/fs_kill.txt");
  int killed = 0;
  var act = Object.FindObjectsByType<EnemyAI>().Where(e => e.State != EnemyState.Dead).ToList();
  if (kill) foreach (var e in act) { var h = e.GetComponent<EnemyHealth>(); for (int i = 0; i < 20 && !h.IsDead; i++) h.TakeDamage(5, HitRegion.Head, e.transform.position); killed++; }
  var pl = Object.FindAnyObjectByType<PlayerHealth>().transform.position;
  var near = act.Count == 0 ? "-" : act.Min(e => Vector3.Distance(e.transform.position, pl)).ToString("0.0");
  var states = string.Join(",", act.GroupBy(e => e.State).Select(g => g.Key + ":" + g.Count()));
  return $"t {seq.Elapsed:0.0} wave {seq.WavesReleased}/{seq.WaveCount}+{seq.ReserveReleased} alive {seq.AliveReleased} active {act.Count} [{states}] nearest {near} flooded {seq.Flooded} killed {killed}";
 }
}
