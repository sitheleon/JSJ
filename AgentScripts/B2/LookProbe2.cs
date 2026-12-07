using System.Threading.Tasks; using UnityEngine; using UnityEngine.InputSystem; using UnityEngine.InputSystem.LowLevel; using Reservoir;
public static class LookProbe2 {
 public static async Task<string> Run() {
  var sb = new System.Text.StringBuilder();
  var p = Object.FindAnyObjectByType<ReservoirFirstPersonController>(); p.SetCursorCaptured(true); await Task.Yield(); await Task.Yield();
  var mouse = Mouse.current; sb.AppendLine($"mouse {mouse?.name} enabled {mouse?.enabled} devices {InputSystem.devices.Count} bg {InputSystem.settings.backgroundBehavior} editor {InputSystem.settings.editorInputBehaviorInPlayMode} focus {Application.isFocused}");
  float y0 = p.transform.eulerAngles.y; Vector2 seen = Vector2.zero;
  for (int i = 0; i < 20; i++) { InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(10, 0)); await Task.Yield(); seen += mouse.delta.ReadValue(); }
  sb.AppendLine($"delta seen {seen}; yaw {y0:F1} → {p.transform.eulerAngles.y:F1}; captured {p.InputCaptured} skip? ");
  // controller field check
  var f = typeof(ReservoirFirstPersonController).GetField("mouseSensitivity", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
  sb.AppendLine("mouseSensitivity field " + f?.GetValue(p));
  return sb.ToString();
 }
}
