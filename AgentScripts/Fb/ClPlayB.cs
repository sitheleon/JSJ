using System.Linq; using System.Text; using UnityEngine; using UnityEngine.InputSystem; using UnityEngine.InputSystem.LowLevel; using Reservoir;
var sb = new StringBuilder(); var gsm = GameStateManager.Instance; if (gsm != null && gsm.State != ReservoirGameState.Playing) gsm.SetState(ReservoirGameState.Playing);
InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
var p = Object.FindAnyObjectByType<ReservoirFirstPersonController>(); var bag = p.GetComponent<PlayerInventory>(); var hud = Object.FindAnyObjectByType<CombatHUD>(); var bar = p.GetComponent<ItemQuickbar>();
sb.AppendLine($"bag chem {bag.Count(RecoveryItemType.Chemlight)} shown {bar.CountShown(RecoveryItemType.Chemlight)} msg '{hud.ItemMessage}'");
foreach (var s in Object.FindObjectsByType<ThrownChemlight>(FindObjectsSortMode.None))
  sb.AppendLine($"stick {s.transform.position:F2} v {s.GetComponent<Rigidbody>().linearVelocity.magnitude:F2} bright {s.Brightness:F2} light {s.Glow.intensity:F2} lod {s.GetComponentInChildren<LODGroup>() != null}");
return sb.ToString();
