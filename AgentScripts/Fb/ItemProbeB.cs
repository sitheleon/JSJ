using System.Linq; using System.Text; using UnityEngine; using UnityEngine.InputSystem; using UnityEngine.InputSystem.LowLevel; using Reservoir;
var sb = new StringBuilder(); var gsm = GameStateManager.Instance; if (gsm != null && gsm.State != ReservoirGameState.Playing) gsm.SetState(ReservoirGameState.Playing);
var p = Object.FindAnyObjectByType<ReservoirFirstPersonController>(); var hp = p.GetComponent<PlayerHealth>(); var hy = p.GetComponent<PlayerHydration>(); var bag = p.GetComponent<PlayerInventory>(); var bar = p.GetComponent<ItemQuickbar>(); var hud = Object.FindAnyObjectByType<CombatHUD>();
sb.AppendLine($"hyd {hy.CurrentHydration:0} hp {hp.CurrentHealth} water {bag.Count(RecoveryItemType.WaterBottle)} bacchus {bag.Count(RecoveryItemType.Bacchus)} bar visible {bar.Visible} shown water {bar.CountShown(RecoveryItemType.WaterBottle)} msg '{hud.ItemMessage}'");
InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
Object.FindAnyObjectByType<StorySubtitles>().PlayOnce("probe_sub_" + Time.frameCount, "물이 차오르고 있다. 서둘러 급수 밸브를 찾아야 한다.");
hud.ShowItemMessage("물병 사용: 수분 +35", true);
var corpse = Object.FindAnyObjectByType<CorpsePose>(); sb.AppendLine($"corpse head y {corpse.head.position.y:0.00}");
return sb.ToString();
