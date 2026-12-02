using System.Linq; using System.Text; using UnityEngine; using UnityEngine.InputSystem; using UnityEngine.InputSystem.LowLevel; using Reservoir;
var sb = new StringBuilder();
var gsm = GameStateManager.Instance; sb.AppendLine("state " + gsm?.State + " mainMenu " + gsm?.mainMenu);
if (gsm != null && gsm.State != ReservoirGameState.Playing) gsm.SetState(ReservoirGameState.Playing);
var p = Object.FindAnyObjectByType<ReservoirFirstPersonController>(); var hp = p.GetComponent<PlayerHealth>(); var hy = p.GetComponent<PlayerHydration>(); var bag = p.GetComponent<PlayerInventory>();
hy.SetHydration(40f); hp.TakeDamage(40);
foreach (var t in new[]{RecoveryItemType.WaterBottle, RecoveryItemType.WaterBottle, RecoveryItemType.Bacchus}) {
  var pk = Object.FindObjectsByType<RecoveryPickup>().First(x => x.ItemType == t && x != null && x.gameObject.activeInHierarchy);
  bool ok = pk.TryInteract(hp, hy, out var msg); sb.AppendLine($"pick {t} {ok} '{msg}' prompt '{pk.Prompt}'"); if (ok) Object.DestroyImmediate(pk.gameObject); }
sb.AppendLine($"after pickup: hyd {hy.CurrentHydration:0} hp {hp.CurrentHealth} water {bag.Count(RecoveryItemType.WaterBottle)} bacchus {bag.Count(RecoveryItemType.Bacchus)}");
InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.Digit1));
var corpse = Object.FindAnyObjectByType<CorpsePose>(); sb.AppendLine($"corpse head y {corpse.head.position.y:0.00} anims enabled {corpse.GetComponentsInChildren<Animator>(true).Count(a=>a.enabled)}");
return sb.ToString();
