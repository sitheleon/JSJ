using System.IO; using System.Linq; using System.Text; using System.Threading.Tasks; using UnityEngine; using Reservoir;
public static class NarrPlay {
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
  var vf = typeof(NewsEnding).GetField("voice", System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
  int shot = 0; float last = -9;
  while (Time.unscaledTime - t0 < 60) {
   await Task.Yield();
   float el = Time.unscaledTime - t0; if (el - last < 2f) continue; last = el;
   var news = Object.FindAnyObjectByType<NewsEnding>();
   var v = news != null ? vf.GetValue(news) as AudioSource : null;
   var hl = Object.FindObjectsByType<TMPro.TMP_Text>().Where(t => t.transform.parent != null && t.transform.parent.name == "Headline").Select(t => t.text).FirstOrDefault();
   sb.AppendLine($"{el:F1}s playing {news?.Playing} voice {(v != null && v.isPlaying)} t {(v != null ? v.time : -1):F1} vol {(v != null ? v.volume : -1):F2} card {g.UI.ending.activeSelf} | {hl}");
   if (v != null && v.isPlaying && shot++ % 5 == 0) ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"narr_{el:00}.png"));
   if (g.UI.ending.activeSelf) break;
  }
  return sb.ToString();
 }
}

