using System.Text; using UnityEngine; using Reservoir;
var gsm = GameStateManager.Instance; gsm.SetState(ReservoirGameState.Playing); Time.timeScale = 1;
var p = Object.FindAnyObjectByType<ReservoirFirstPersonController>(); var bar = p.GetComponent<ItemQuickbar>();
p.PlayerCamera.transform.localRotation = Quaternion.Euler(8, 0, 0);
p.GetComponent<PlayerInventory>().TryAdd(RecoveryItemType.Chemlight, 1f); bool ok = bar.Use(RecoveryItemType.Chemlight);
return $"use {ok} msg '{Object.FindAnyObjectByType<CombatHUD>().ItemMessage}' state {gsm.State}";
