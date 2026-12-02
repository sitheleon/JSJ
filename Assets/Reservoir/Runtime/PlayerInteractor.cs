using UnityEngine;
using UnityEngine.InputSystem;

namespace Reservoir
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ReservoirFirstPersonController))]
    public sealed class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] private ReservoirFirstPersonController movement;
        [SerializeField] private PlayerHealth health;
        [SerializeField] private PlayerHydration hydration;
        [SerializeField] private CombatHUD hud;
        [SerializeField, Min(.1f)] private float interactionDistance = 2.5f;
        [SerializeField] private LayerMask interactionMask = Physics.DefaultRaycastLayers;

        private IInteractable current;
        private Camera viewCamera;

        public float InteractionDistance => interactionDistance;
        public string CurrentPrompt => current != null ? current.Prompt : string.Empty;

        private void Awake()
        {
            if (movement == null) movement = GetComponent<ReservoirFirstPersonController>();
            if (health == null) health = GetComponent<PlayerHealth>();
            if (hydration == null) hydration = GetComponent<PlayerHydration>();
            viewCamera = movement != null ? movement.PlayerCamera : GetComponentInChildren<Camera>();
        }

        private void Update()
        {
            if (movement == null || health != null && health.IsDead || !movement.InputCaptured)
            {
                SetCurrent(null);
                return;
            }

            current = FindTarget();
            if (hud != null) hud.SetInteractionPrompt(current != null ? current.Prompt : string.Empty);

            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                InteractCurrent();
        }

        private IInteractable FindTarget()
        {
            if (viewCamera == null) return null;
            Ray ray = viewCamera.ViewportPointToRay(new Vector3(.5f, .5f, 0f));
            if (!Physics.Raycast(ray, out RaycastHit hit, interactionDistance, interactionMask,
                    QueryTriggerInteraction.Ignore))
                return null;
            return hit.collider.GetComponentInParent<IInteractable>();
        }

        public bool InteractCurrent()
        {
            if (current == null) return false;
            bool succeeded = current.TryInteract(health, hydration, out string result);
            if (hud != null) hud.ShowItemMessage(result, succeeded);
            if (succeeded)
            {
                GameObject pickedObject = current is IPersistentInteractable ? null : current.InteractionObject;
                SetCurrent(null);
                if (pickedObject != null) Destroy(pickedObject);
            }
            return succeeded;
        }

        private void SetCurrent(IInteractable target)
        {
            current = target;
            if (hud != null) hud.SetInteractionPrompt(target != null ? target.Prompt : string.Empty);
        }

        private void OnDisable() => SetCurrent(null);
    }

    public interface IInteractable
    {
        string Prompt { get; }
        GameObject InteractionObject { get; }
        bool TryInteract(PlayerHealth health, PlayerHydration hydration, out string result);
    }
}