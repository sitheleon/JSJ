using System.Linq; using System.Text; using System.Threading.Tasks; using UnityEngine; using UnityEngine.InputSystem; using UnityEngine.InputSystem.LowLevel; using Reservoir;
public static class Probe {
 static void Keep() { var g = GameStateManager.Instance; if (g != null && g.State != ReservoirGameState.Playing) g.SetState(ReservoirGameState.Playing); }
 static void Keys(params Key[] k) { InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(k)); }
 static async Task Secs(float s) { float end = Time.time + s; while (Time.time < end) { Keep(); await Task.Yield(); } }
 static async Task Hold(float s, params Key[] k) { float end = Time.time + s; while (Time.time < end) { Keep(); Keys(k); await Task.Yield(); } Keys(); }
 static ReservoirFirstPersonController P => Object.FindAnyObjectByType<ReservoirFirstPersonController>();
 static void Put(Vector3 at, float yaw) { var p = P; var cc = p.GetComponent<CharacterController>(); cc.enabled = false; p.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0)); cc.enabled = true; p.SetCursorCaptured(true); }
 public static string Resume() { Time.timeScale = 1f; Keep(); return "ok"; }
 public static async Task<string> Move() {
  var sb = new StringBuilder(); var p = P; var h = p.GetComponent<PlayerHydration>(); var f = p.GetComponent<PlayerFoley>(); var cam = p.GetComponent<BodycamCamera>();
  foreach (var e in Object.FindObjectsByType<EnemyAI>()) e.gameObject.SetActive(false);
  Put(new Vector3(0, .05f, 12.5f), 0); await Secs(.5f);
  float h0 = h.CurrentHydration; await Secs(3f); sb.AppendLine($"idle 3s: hydration {h0:0.00} → {h.CurrentHydration:0.00}");
  // walk (alley north, dry)
  Put(new Vector3(29f, .05f, 45.9f), 90); await Secs(.3f);
  Vector3 a = p.transform.position; h0 = h.CurrentHydration; int s0 = f.Steps; float t0 = Time.time; float minY = 9, maxY = -9;
  float end = Time.time + 2f; while (Time.time < end) { Keep(); Keys(Key.W); var o = cam.CurrentOffset.y; minY = Mathf.Min(minY, o); maxY = Mathf.Max(maxY, o); await Task.Yield(); } Keys();
  float dt = Time.time - t0; sb.AppendLine($"walk {dt:0.0}s: {Vector3.Distance(a, p.transform.position) / dt:0.00} m/s, steps {f.Steps - s0}, bob range {(maxY - minY) * 100:0.0} cm, hydration {h0:0.00} → {h.CurrentHydration:0.00}, surface {f.LastSurface}");
  Put(new Vector3(29f, .05f, 45.9f), 90); await Secs(.3f);
  a = p.transform.position; s0 = f.Steps; t0 = Time.time; await Hold(2f, Key.W, Key.LeftShift); dt = Time.time - t0;
  sb.AppendLine($"sprint: {Vector3.Distance(a, p.transform.position) / dt:0.00} m/s, steps {f.Steps - s0}");
  // jump
  float y0 = p.transform.position.y; float maxUp = 0; end = Time.time + .8f; while (Time.time < end) { Keep(); Keys(Key.Space); maxUp = Mathf.Max(maxUp, p.transform.position.y - y0); await Task.Yield(); } Keys();
  sb.AppendLine($"space held: max rise {maxUp * 100:0.0} cm");
  return sb.ToString();
 }
 public static async Task<string> Bottle() {
  var p = P; foreach (var e in Object.FindObjectsByType<EnemyAI>()) e.gameObject.SetActive(false); var h = p.GetComponent<PlayerHydration>(); h.SetHydration(40);
  var b = Object.FindObjectsByType<RecoveryPickup>().Where(r => r.ItemType == RecoveryItemType.WaterBottle).OrderBy(r => Vector3.Distance(r.transform.position, p.transform.position)).First();
  var at = b.transform.position; var from = at + new Vector3(0, 0, -1.6f); from.y = at.y + .05f;
  Put(from, 0); var pitch = typeof(ReservoirFirstPersonController).GetField("pitch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
  var eye = p.PlayerCamera.transform.position; pitch.SetValue(p, Mathf.Atan2(eye.y - at.y - .1f, 1.6f) * Mathf.Rad2Deg);
  await Secs(.4f); var it = p.GetComponent<PlayerInteractor>(); string prompt = it.CurrentPrompt;
  Keys(Key.E); await Task.Yield(); Keys(); await Secs(.3f);
  return $"bottle prompt '{prompt}', hydration 40 → {h.CurrentHydration:0}, bottle gone {b == null}, inventory {(p.GetComponent<PlayerInventory>() != null ? p.GetComponent<PlayerInventory>().Slots.Count.ToString() : "none")}, window {(InventoryWindow.Current != null)}";
 }
 public static async Task<string> Ambush() {
  var sb = new StringBuilder(); var d = Object.FindAnyObjectByType<AmbushDirector>(); var p = P;
  var a = d.ambushes.First(x => x.enemy.name == "Corridor_Enemy_01"); var at = a.enemy.transform.position;
  // stand 6 m away looking straight at the spot: must NOT release while visible (if the spot is in clear view)
  var nav = UnityEngine.AI.NavMesh.SamplePosition(at + (Vector3.back * 6f), out var hit, 3f, UnityEngine.AI.NavMesh.AllAreas) ? hit.position : at + Vector3.back * 6f;
  var dir = at - nav; Put(nav + Vector3.up * .05f, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg); await Secs(1f);
  sb.AppendLine($"looking at spot from {Vector3.Distance(nav, at):0.0} m: released {d.Released}, enemy active {a.enemy.activeSelf}");
  Put(nav + Vector3.up * .05f, Mathf.Atan2(-dir.x, -dir.z) * Mathf.Rad2Deg); await Secs(1f);
  sb.AppendLine($"turned away: released {d.Released}, enemy active {a.enemy.activeSelf}, state {a.enemy.GetComponent<EnemyAI>().State}");
  await Secs(1.5f); sb.AppendLine($"after 1.5 s: distance {Vector3.Distance(a.enemy.transform.position, p.transform.position):0.0} m, state {a.enemy.GetComponent<EnemyAI>().State}, speed {a.enemy.GetComponent<EnemyAI>().CurrentSpeed:0.0}");
  a.enemy.SetActive(false);
  return sb.ToString();
 }
 public static async Task<string> Scare(string id) {
  var s = Object.FindObjectsByType<JumpScare>().First(j => j.id == id); var p = P;
  var at = s.transform.position; at.y -= 1.45f;
  foreach (var e in Object.FindObjectsByType<EnemyAI>()) e.gameObject.SetActive(false);
  Put(at + Vector3.back * .01f, s.phantom != null ? Mathf.Atan2((s.phantomTo - at).x, (s.phantomTo - at).z) * Mathf.Rad2Deg : 0);
  float end = Time.time + 2f; while (Time.time < end && !(s.phantom != null && s.phantom.activeSelf && Time.time > end - 1.6f)) { Keep(); await Task.Yield(); }
  Time.timeScale = 0f;
  return $"scare {id}: fired {s.Fired}, lights {s.lights.Length}, phantom active {(s.phantom ? s.phantom.activeSelf : false)}";
 }
}
