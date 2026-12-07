using System.Threading.Tasks; using UnityEngine; using Reservoir;
public static class Fb2Vit {
 static void Keep() { var g = GameStateManager.Instance; if (g != null && g.State != ReservoirGameState.Playing) g.SetState(ReservoirGameState.Playing); Time.timeScale = 1f; }
 static async Task Secs(float s) { float end = Time.time + s; while (Time.time < end) { Keep(); await Task.Yield(); } }
 static ReservoirFirstPersonController P => Object.FindAnyObjectByType<ReservoirFirstPersonController>();
 static string Read() { var v = Object.FindAnyObjectByType<VitalsVignette>(); var p = P; return $"thirst a {v.ThirstAlpha:F2} hurt a {v.HurtAlpha:F2} hp {p.GetComponent<PlayerHealth>().CurrentHealth}/{p.GetComponent<PlayerHealth>().MaxHealth} hyd {p.GetComponent<PlayerHydration>().CurrentHydration:F0}"; }
 public static async Task<string> Set(float hyd, int hp) {
  foreach (var e in Object.FindObjectsByType<EnemyAI>()) e.gameObject.SetActive(false);
  var p = P; p.GetComponent<PlayerHydration>().SetHydration(hyd); p.GetComponent<PlayerHealth>().RestoreSavedHealth(hp);
  await Secs(2.5f); return Read();
 }
 public static async Task<string> Hit() { var h = P.GetComponent<PlayerHealth>(); h.Invulnerable = false; h.TakeDamage(10); await Secs(.05f); return "hit: " + Read(); }
}
