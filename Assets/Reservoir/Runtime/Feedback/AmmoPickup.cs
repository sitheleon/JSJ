using UnityEngine;

namespace Reservoir
{
    /// <summary>A box of pistol rounds: [E] adds them to the reserve straight away.</summary>
    [DisallowMultipleComponent]
    public sealed class AmmoPickup : MonoBehaviour, IInteractable
    {
        [Min(1)] public int rounds = 16;
        public AudioClip pickupClip;
        public event System.Action Consumed;
        public GameObject InteractionObject => gameObject;
        public string Prompt => $"[E] 권총탄 상자 ({rounds}발)";

        public bool TryInteract(PlayerHealth health, PlayerHydration hydration, out string result)
        {
            var owner = health != null ? health.gameObject : hydration != null ? hydration.gameObject : null;
            var ammo = owner != null ? owner.GetComponent<WeaponAmmo>() : null;
            if (ammo == null) { result = ""; return false; }
            ammo.AddReserve(rounds);
            if (pickupClip != null) AudioSource.PlayClipAtPoint(pickupClip, transform.position, .8f);
            Consumed?.Invoke();
            result = $"권총탄 +{rounds}";
            return true;
        }
    }
}
