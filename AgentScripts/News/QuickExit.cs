using System.Reflection; using System.Threading.Tasks; using UnityEngine; using Reservoir;
public static class QuickExit {
 public static async Task<string> Run() {
  var f = typeof(DebugMenu).GetField("quickExit");
  if (f == null || DebugMenu.Instance == null) return "no DebugMenu";
  var g = GameStateManager.Instance; if (g.State != ReservoirGameState.Playing) g.SetState(ReservoirGameState.Playing);
  var p = Object.FindAnyObjectByType<ReservoirFirstPersonController>(); p.GetComponent<PlayerHealth>().Invulnerable = true;
  var m = Object.FindAnyObjectByType<MissionManager>(); var hp = p.GetComponent<PlayerHealth>(); var hy = p.GetComponent<PlayerHydration>();
  var adv = typeof(DebugMenu).GetMethod("AdvanceStage", BindingFlags.NonPublic | BindingFlags.Instance);
  for (int i = 0; i < 10 && m.Stage < MissionStage.Escape; i++) adv.Invoke(DebugMenu.Instance, new object[] { m, hp, hy, true });
  adv.Invoke(DebugMenu.Instance, new object[] { m, hp, hy, true });   // Escape stage: enters the code the way the menu does
  var seq = Object.FindAnyObjectByType<ExitSequence>();
  float end = Time.unscaledTime + 2; while (Time.unscaledTime < end) await Task.Yield();
  return $"quickExit default {f.GetValue(DebugMenu.Instance)} stage {m.Stage} started {seq.Started} duration {seq.duration} remaining {seq.Remaining:F1}";
 }
}
