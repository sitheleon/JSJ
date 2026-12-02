using UnityEngine;

namespace Reservoir
{
    // append only: saves store the int value. Chemlight is thrown (light), not drunk.
    public enum RecoveryItemType { WaterBottle, Bacchus, Vita500, Chemlight }

    /// <summary>
    /// An item lying in the level. [E] puts it in the player's bag; it is used later from the HUD quickbar
    /// (<see cref="ItemQuickbar"/>, keys 1–3). Without a bag on the player it is drunk on the spot.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RecoveryPickup : MonoBehaviour, IInteractable
    {
        [SerializeField] private RecoveryItemType itemType;
        [SerializeField, Min(1f)] private float recoveryAmount = 35f;

        public event System.Action Consumed;
        public RecoveryItemType ItemType => itemType;
        public float RecoveryAmount => recoveryAmount;
        public GameObject InteractionObject => gameObject;
        public string Prompt => $"[E] {DisplayName} 줍기";

        private string DisplayName => RecoveryItems.DisplayName(itemType);

        public bool TryInteract(PlayerHealth health, PlayerHydration hydration, out string result)
        {
            if (health != null && health.IsDead) { result = "사용할 수 없습니다."; return false; }
            var owner = health != null ? health.gameObject : hydration != null ? hydration.gameObject : null;
            var inventory = owner != null ? owner.GetComponent<PlayerInventory>() : null;
            if (inventory != null)
            {
                if (!inventory.TryAdd(itemType, recoveryAmount)) { result = "더 이상 들 수 없습니다."; return false; }
                result = $"{DisplayName} 획득  —  [{ItemQuickbar.KeyFor(itemType)}] 키로 {RecoveryItems.UseVerb(itemType)}";
                Consumed?.Invoke();
                return true;
            }
            if (!RecoveryItems.TryUse(itemType, recoveryAmount, health, hydration, out result)) return false;
            Consumed?.Invoke();
            return true;
        }
    }
}
