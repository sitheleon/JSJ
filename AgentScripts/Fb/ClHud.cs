using UnityEngine; using Reservoir;
GameStateManager.Instance.SetState(ReservoirGameState.Playing);
var p = Object.FindAnyObjectByType<ReservoirFirstPersonController>(); var bag = p.GetComponent<PlayerInventory>();
bag.TryAdd(RecoveryItemType.WaterBottle, 35f); bag.TryAdd(RecoveryItemType.Chemlight, 1f); bag.TryAdd(RecoveryItemType.Chemlight, 1f);
var l = GameObject.Find("ItemQuickbar/Slot3/Name").GetComponent<TMPro.TMP_Text>(); l.ForceMeshUpdate();
return $"label '{l.text}' size {l.fontSize} pref {l.preferredWidth:F0} box {l.rectTransform.rect.width}";
