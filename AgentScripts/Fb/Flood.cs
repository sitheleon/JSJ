using UnityEngine; using Reservoir; using System.Reflection;
public static class Flood {
 public static string Start() {
  var seq = Object.FindAnyObjectByType<ExitSequence>(FindObjectsInactive.Include);
  var pump = Object.FindAnyObjectByType<MainPumpController>(); pump.RestoreSavedState(false); Object.FindAnyObjectByType<MissionManager>().RestoreSavedStage(MissionStage.Escape);
  seq.Begin();
  typeof(ExitSequence).GetField("<Elapsed>k__BackingField", BindingFlags.NonPublic|BindingFlags.Instance).SetValue(seq, 29.0f);
  // keep the player alive and unbothered for the shots
  foreach (var e in Object.FindObjectsByType<EnemyAI>()) e.enabled = false;
  return "started " + seq.Started + " elapsed " + seq.Elapsed;
 }
 public static string State() {
  var gsm = GameStateManager.Instance; if (gsm.State != ReservoirGameState.Playing) gsm.SetState(ReservoirGameState.Playing);
  foreach (var e in Object.FindObjectsByType<EnemyAI>()) e.gameObject.SetActive(false);
  Object.FindAnyObjectByType<PlayerHealth>().RestoreSavedHealth(100);
  var seq = Object.FindAnyObjectByType<ExitSequence>();
  var s = seq.floodSurface; return $"elapsed {seq.Elapsed:0.0} flooded {seq.Flooded} surf {(s.gameObject.activeSelf ? s.position.y.ToString("0.000") : "off")} src0 {(seq.floodSources.Length>0 ? seq.floodSources[0].isPlaying + " " + seq.floodSources[0].particleCount : "-")}";
 }
}
