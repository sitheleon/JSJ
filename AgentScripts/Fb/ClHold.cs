using UnityEngine; using Reservoir;
var gsm = GameStateManager.Instance; gsm.SetState(ReservoirGameState.Playing); Time.timeScale = 1;
var p = Object.FindAnyObjectByType<ReservoirFirstPersonController>(); var bar = p.GetComponent<ItemQuickbar>();
p.PlayerCamera.transform.localRotation = Quaternion.Euler(8, 0, 0);
var th = p.GetComponent<ChemlightThrower>();
var f = typeof(ChemlightThrower).GetField("holdTime", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
f.SetValue(th, float.Parse(System.IO.File.ReadAllText("AgentScripts/Fb/hold.txt").Trim()));
p.GetComponent<PlayerInventory>().TryAdd(RecoveryItemType.Chemlight, 1f); bool ok = bar.Use(RecoveryItemType.Chemlight);
return $"use {ok} holding {th.Holding}";
