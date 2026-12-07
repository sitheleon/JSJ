using System.IO; using System.Linq; using System.Text; using System.Threading.Tasks; using UnityEngine; using Reservoir;
public static class B3News {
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
  t0 = Time.unscaledTime;
  var dir = Path.GetFullPath("Screenshots/Ending"); Directory.CreateDirectory(dir);
  foreach (var (at, n) in new[] { (1.0f, "1_whiteout"), (2.6f, "2_rec_off"), (5.5f, "3_news_h1"), (10.5f, "4_news_h2"), (15.6f, "5_news_h3"), (19.0f, "6_hook"), (21.6f, "7_glitch"), (25.5f, "8_card") }) {
   while (Time.unscaledTime - t0 < at) await Task.Yield();
   ScreenCapture.CaptureScreenshot(Path.Combine(dir, n + ".png"));
   var news = Object.FindAnyObjectByType<NewsEnding>();
   sb.AppendLine($"{at}s {n}: news playing {news?.Playing} card {g.UI.ending.activeSelf} alpha {g.UI.endingFade.alpha:F2} listener {AudioListener.volume:F2}");
  }
  return sb.ToString();
 }
}
