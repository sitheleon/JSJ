using UnityEngine;

namespace Reservoir
{
    /// <summary>The flashlight lying at incident site 2. Picking it up lets the player use [F].</summary>
    [DisallowMultipleComponent]
    public sealed class FlashlightPickup : MonoBehaviour, IInteractable
    {
        public event System.Action Consumed;
        public GameObject InteractionObject => gameObject;
        public string Prompt => "[E] 손전등 획득";

        public bool TryInteract(PlayerHealth health, PlayerHydration hydration, out string result)
        {
            var owner = health != null ? health.gameObject : hydration != null ? hydration.gameObject : null;
            var light = owner != null ? owner.GetComponent<PlayerFlashlight>() : null;
            if (light == null) { result = ""; return false; }
            light.Grant(true);
            Consumed?.Invoke();
            gameObject.SetActive(false);
            result = "손전등 획득 — [F] 켜기/끄기";
            return true;
        }

        /// <summary>Save restore: the player already has it.</summary>
        public void RestoreTaken(PlayerFlashlight light)
        {
            if (light != null) light.Grant(false);
            gameObject.SetActive(false);
        }
    }
}
