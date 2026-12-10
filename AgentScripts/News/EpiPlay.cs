using System.IO; using System.Linq; using System.Text; using System.Threading.Tasks; using UnityEngine; using Reservoir;
public static class EpiPlay {
 static async Task Real(float s) { float end = Time.unscaledTime + s; while (Time.unscaledTime < end) await Task.Yield(); }
 public static async Task<string> Run() {
  var sb = new StringBuilder();
  var g = GameStateManager.Instance; if (g.State != ReservoirGameState.Playing) g.SetState(ReservoirGameState.Playing);
  var p = Object.FindAnyObjectByType<ReservoirFirstPersonController>(); var hp = p.GetComponent<PlayerHealth>(); hp.Invulnerable = true; var cc = p.GetComponent<CharacterController>();
  var mm = Object.FindAnyObjectByType<MissionManager>();
  Object.FindAnyObjectByType<MainPumpController>()?.RestoreSavedState(false); mm.RestoreSavedStage(MissionStage.Escape);
  foreach (var e in Object.FindObjectsByType<EnemyAI>()) e.gameObject.SetActive(false);
  var seq = Object.FindAnyObjectByType<ExitSequence>(); var pad = Object.FindAnyObjectByType<ExitKeypad>(FindObjectsInactive.Include);
  void Put(Vector3 at) { cc.enabled = false; p.transform.SetPositionAndRotation(at, Quaternion.identity); cc.enabled = true; }
  Put(new Vector3(27.9f, -13.5f, 114f)); await Real(.3f);
  pad.Submit("7392"); await Real(3f);
  Put(new Vector3(28f, -13.5f, 157.5f)); await Real(.4f);
  Put(new Vector3(28f, -13.5f, 162.7f));
  float t0 = Time.unscaledTime; while (g.State != ReservoirGameState.Ending && Time.unscaledTime - t0 < 3) await Task.Yield();
  sb.AppendLine($"state {g.State} stage {mm.Stage}");
  var skipF = typeof(NewsEnding).GetField("skip", System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
  await Real(2.5f); var news = Object.FindAnyObjectByType<NewsEnding>(); skipF.SetValue(news, true);
  t0 = Time.unscaledTime; while (!g.UI.ending.activeSelf && Time.unscaledTime - t0 < 15) await Task.Yield();
  sb.AppendLine($"card after skip {Time.unscaledTime - t0:F1}s");
  var dir = Path.GetFullPath("Screenshots/Ending"); Directory.CreateDirectory(dir);
  t0 = Time.unscaledTime;
  foreach (var at in new[] { 3.5f, 9.5f, 16.5f, 21f, 27f }) {
   while (Time.unscaledTime - t0 < at) await Task.Yield();
   ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"epi_{at:00}.png"));
   var ep = g.UI.ending.transform.GetComponentsInChildren<CanvasGroup>().Select(c => c.name + "=" + c.alpha.ToString("F2"));
   sb.AppendLine($"{at}s {string.Join(" ", ep)} interact {g.UI.endingFade.interactable} sel {(UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject != null ? UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject.name : "-")}");
  }
  return sb.ToString();
 }
}
