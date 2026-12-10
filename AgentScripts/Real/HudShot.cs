// Play-mode HUD frames: normal (items, torch on), and stressed (low HP/water, 1 round, unread case log). Screenshots/Real/hud_*.png
using System.IO; using System.Linq; using System.Text; using System.Threading.Tasks; using UnityEngine; using Reservoir;
var sb = new StringBuilder(); var gsm = GameStateManager.Instance;
void Play() { if (gsm != null && gsm.IsReady && gsm.State != ReservoirGameState.Playing) gsm.SetState(ReservoirGameState.Playing); }
async Task Frames(int n) { for (int i = 0; i < n; i++) { Play(); await Task.Yield(); } }
await Frames(30);
var p = Object.FindAnyObjectByType<ReservoirFirstPersonController>(); p.GetComponent<PlayerHealth>().Invulnerable = true;
foreach (var e in Object.FindObjectsByType<EnemyAI>(FindObjectsSortMode.None)) e.gameObject.SetActive(false);
var torch = p.GetComponent<PlayerFlashlight>(); if (!torch.Owned) torch.Grant(true);
var inv = p.GetComponent<PlayerInventory>();
var add = typeof(PlayerInventory).GetMethods().First(m => m.Name.StartsWith("TryAdd") && m.GetParameters().Length >= 1 && m.GetParameters()[0].ParameterType == typeof(RecoveryItemType));
object[] Args(RecoveryItemType t) { var ps = add.GetParameters(); var a = new object[ps.Length]; a[0] = t; for (int i = 1; i < ps.Length; i++) a[i] = ps[i].ParameterType == typeof(float) ? 25f : ps[i].ParameterType == typeof(int) ? 1 : (ps[i].HasDefaultValue ? ps[i].DefaultValue : null); return a; }
add.Invoke(inv, Args(RecoveryItemType.WaterBottle)); add.Invoke(inv, Args(RecoveryItemType.WaterBottle)); add.Invoke(inv, Args(RecoveryItemType.Chemlight));
string dir = Path.GetFullPath("Screenshots/Real"); Directory.CreateDirectory(dir);
await Frames(20);
ScreenCapture.CaptureScreenshot(Path.Combine(dir, "hud_normal.png")); await Frames(5);
// stressed
p.GetComponent<PlayerHealth>().RestoreSavedHealth(22);
p.GetComponent<PlayerHydration>().SetHydration(15);
var ammo = p.GetComponent<WeaponAmmo>(); ammo.RestoreSavedAmmo(1, 24);
var subs = Object.FindAnyObjectByType<StorySubtitles>(FindObjectsInactive.Include); foreach (var e in IncidentLog.Entries) if (e.unlock != null) { subs.MarkSpoken(e.unlock); break; }
torch.torch.enabled = false;
await Frames(60);
ScreenCapture.CaptureScreenshot(Path.Combine(dir, "hud_stress.png")); await Frames(5);
sb.Append($"unread {IncidentLog.Current?.UnreadCount} water {inv.Count(RecoveryItemType.WaterBottle)}");
return sb.ToString();
