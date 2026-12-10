using System.Linq; using System.Text; using System.Threading.Tasks; using UnityEngine; using Reservoir;
var sb = new StringBuilder(); var gsm = GameStateManager.Instance;
void Play() { if (gsm != null && gsm.IsReady && gsm.State != ReservoirGameState.Playing) gsm.SetState(ReservoirGameState.Playing); }
async Task Frames(int n) { for (int i = 0; i < n; i++) { Play(); await Task.Yield(); } }
await Frames(30);
var p = Object.FindAnyObjectByType<ReservoirFirstPersonController>(); p.GetComponent<PlayerHealth>().Invulnerable = true;
foreach (var e in Object.FindObjectsByType<EnemyAI>(FindObjectsSortMode.None)) e.gameObject.SetActive(false);
var ia = p.GetComponent<PlayerInteractor>() ?? Object.FindAnyObjectByType<PlayerInteractor>();
var inv = p.GetComponent<PlayerInventory>(); var ammo = p.GetComponent<WeaponAmmo>(); var cc = p.GetComponent<CharacterController>();
async Task Try(Component target, string what) {
 string nm = target.name; var col = target.GetComponent<Collider>(); var c = col.bounds.center;
 var flat = (p.transform.position - c); flat.y = 0; if (flat.sqrMagnitude < .01f) flat = Vector3.back;
 var at = c + flat.normalized * 1.5f; at.y = c.y - 0.2f;
 if (Physics.Raycast(at + Vector3.up * 1.5f, Vector3.down, out var floor, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) at.y = floor.point.y;
 cc.enabled = false; p.transform.position = at; cc.enabled = true; Physics.SyncTransforms();
 var pitchF = typeof(ReservoirFirstPersonController).GetField("pitch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
 for (int i = 0; i < 8; i++) {
  p.SetCursorCaptured(true);
  var d = c - p.PlayerCamera.transform.position; var fl = d; fl.y = 0;
  p.transform.rotation = Quaternion.LookRotation(fl);
  float pitch = -Mathf.Atan2(d.y, fl.magnitude) * Mathf.Rad2Deg; pitchF.SetValue(p, pitch);
  p.PlayerCamera.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
  await Frames(1);
 }
 string prompt = ia.CurrentPrompt; int w = inv.Count(RecoveryItemType.WaterBottle), b = inv.Count(RecoveryItemType.Bacchus), r = ammo.Reserve;
 bool ok = ia.InteractCurrent(); await Frames(2);
 sb.AppendLine($"{what} {nm}: prompt '{prompt}' used {ok} gone {target == null} | water {w}->{inv.Count(RecoveryItemType.WaterBottle)} bacchus {b}->{inv.Count(RecoveryItemType.Bacchus)} ammo {r}->{ammo.Reserve}");
}
var rec = Object.FindObjectsByType<RecoveryPickup>(FindObjectsSortMode.None);
await Try(rec.First(x => x.ItemType == RecoveryItemType.WaterBottle), "water");
await Try(rec.First(x => x.ItemType == RecoveryItemType.Bacchus), "bacchus");
await Try(Object.FindObjectsByType<AmmoPickup>(FindObjectsSortMode.None).First(), "ammo");
return sb.ToString();
