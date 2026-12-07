using System.Threading.Tasks; using UnityEngine; using Reservoir;
public static class B3Skip {
 public static async Task<string> Run() {
  var g = GameStateManager.Instance; if (g.State != ReservoirGameState.Playing) g.SetState(ReservoirGameState.Playing);
  var p = Object.FindAnyObjectByType<ReservoirFirstPersonController>(); p.GetComponent<PlayerHealth>().Invulnerable = true;
  var mm = Object.FindAnyObjectByType<MissionManager>(); Object.FindAnyObjectByType<MainPumpController>()?.RestoreSavedState(false); mm.RestoreSavedStage(MissionStage.Escape);
  var seq = Object.FindAnyObjectByType<ExitSequence>();
  Object.FindAnyObjectByType<ExitKeypad>(FindObjectsInactive.Include).Submit("7392");
  float t0 = Time.unscaledTime; while (Time.unscaledTime - t0 < 3f) await Task.Yield();
  bool alarmBefore = seq.alarmSource != null && seq.alarmSource.isPlaying;
  var cc = p.GetComponent<CharacterController>(); cc.enabled = false; p.transform.position = new Vector3(28f, -13.5f, 162.7f); cc.enabled = true;
  t0 = Time.unscaledTime; while (Time.unscaledTime - t0 < 6f) await Task.Yield();
  var n = Object.FindAnyObjectByType<NewsEnding>();
  bool alarmAfter = seq.alarmSource != null && seq.alarmSource.isPlaying;
  typeof(NewsEnding).GetField("skip", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(n, true);
  t0 = Time.unscaledTime; while (!g.UI.ending.activeSelf && Time.unscaledTime - t0 < 5f) await Task.Yield();
  return $"state {g.State}; alarm before {alarmBefore} after escape {alarmAfter}; skip → card after {Time.unscaledTime - t0:F2}s, listener {AudioListener.volume:F2}";
 }
}
