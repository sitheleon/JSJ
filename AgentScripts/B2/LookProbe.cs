using System.Threading.Tasks; using UnityEngine; using UnityEngine.InputSystem; using UnityEngine.InputSystem.LowLevel; using Reservoir;
public static class LookProbe {
 public static async Task<string> Run() {
  var g = GameStateManager.Instance; var sb = new System.Text.StringBuilder($"start state {g.State} ts {Time.timeScale}\n");
  if (g.State == ReservoirGameState.MainMenu) { g.NewGame(); float t = Time.unscaledTime; while (g.State != ReservoirGameState.Playing && Time.unscaledTime - t < 20) await Task.Yield(); if (g.State != ReservoirGameState.Playing) { g.ConfirmNewGame(); t = Time.unscaledTime; while (g.State != ReservoirGameState.Playing && Time.unscaledTime - t < 20) await Task.Yield(); } }
  float w = Time.unscaledTime; while (Time.unscaledTime - w < 4f) await Task.Yield();
  var p = Object.FindAnyObjectByType<ReservoirFirstPersonController>();
  sb.AppendLine($"state {g.State} ts {Time.timeScale} captured {p.InputCaptured} uiBlock {p.UIBlocking} death {p.IsDeathLocked} enabled {p.enabled} lock {Cursor.lockState} pos {p.transform.position:F1}");
  p.SetCursorCaptured(true); await Task.Yield(); await Task.Yield();
  float y0 = p.transform.eulerAngles.y;
  var mouse = Mouse.current ?? InputSystem.AddDevice<Mouse>();
  for (int i = 0; i < 20; i++) { InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(10, 0) }); await Task.Yield(); }
  sb.AppendLine($"after mouse: yaw {y0:F1} → {p.transform.eulerAngles.y:F1}; captured {p.InputCaptured} sens {GameSettings.Sensitivity}");
  // who else writes the player rotation?
  float y1 = p.transform.eulerAngles.y; w = Time.unscaledTime; while (Time.unscaledTime - w < 1f) await Task.Yield();
  sb.AppendLine($"idle 1s yaw {y1:F1} → {p.transform.eulerAngles.y:F1}");
  return sb.ToString();
 }
}
