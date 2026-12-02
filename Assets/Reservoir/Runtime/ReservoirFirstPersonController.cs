using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

namespace Reservoir
{
    /// <summary>Metre-based FPS movement using the project's new Input System.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed class ReservoirFirstPersonController : MonoBehaviour
    {
        [Header("Movement (metres / second)")]
        [SerializeField, Min(0f)] private float walkSpeed = 2.5f;
        [SerializeField, Min(0f)] private float sprintSpeed = 4.3f;
        [SerializeField, Min(0.01f), Tooltip("Unused: the player cannot jump.")] private float jumpHeight = 1.2f;
        [SerializeField] private float gravity = -24f;

        [Header("View")]
        [SerializeField] private Camera playerCamera;
        [SerializeField, Min(0.1f)] private float eyeHeight = 1.65f;
        [SerializeField, Range(0.01f, 1f)] private float mouseSensitivity = 0.09f;
        [SerializeField, Range(1f, 89f)] private float pitchLimit = 85f;

        private CharacterController controller;
        private float verticalSpeed;
        private float pitch;
        private bool skipLookFrame;
        private bool deathLocked;
        [SerializeField] private PlayerHydration hydration;
        private readonly HashSet<WaterZone> waterZones = new HashSet<WaterZone>();

        public float MouseSensitivity { get => mouseSensitivity; set => mouseSensitivity=Mathf.Clamp(value,.02f,.3f); }
        public bool ExternalPauseControl { get; set; }
        /// <summary>True while an in-game window (e.g. inventory) owns the cursor.</summary>
        public bool UIBlocking { get; set; }
        public float WalkSpeed => walkSpeed;
        public float EffectiveWalkSpeed => walkSpeed * MovementMultiplier;
        public float EffectiveSprintSpeed => sprintSpeed * MovementMultiplier;
        public float WaterZoneMultiplier => waterZones.Count > 0 ? 0.6f : 1f;
        public float HydrationMultiplier => hydration != null ? hydration.SpeedMultiplier : 1f;
        /// <summary>Debug menu speed boost (1 = normal).</summary>
        public float DebugSpeedMultiplier { get; set; } = 1f;
        public float MovementMultiplier => WaterZoneMultiplier * HydrationMultiplier * DebugSpeedMultiplier;
        public bool IsDeathLocked => deathLocked;
        public float SprintSpeed => sprintSpeed;
        public float EyeHeight => eyeHeight;
        public float JumpHeight => jumpHeight;
        public float Pitch => pitch;
        public float VerticalSpeed => verticalSpeed;
        public bool InputCaptured { get; private set; }
        public int CursorCapturedFrame { get; private set; } = -1;
        public Camera PlayerCamera => playerCamera;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (hydration == null) hydration = GetComponent<PlayerHydration>();
            if (playerCamera == null)
                playerCamera = GetComponentInChildren<Camera>();
            if (playerCamera == null)
            {
                Debug.LogError("The FPS controller requires a child Camera.", this);
                enabled = false;
                return;
            }

            playerCamera.transform.localPosition = new Vector3(0f, eyeHeight, 0f);
            playerCamera.transform.localRotation = Quaternion.identity;
        }

        private void Start() => SetCursorCaptured(true);

        public void SetDeathLocked(bool locked)
        {
            deathLocked = locked;
            if (locked) SetCursorCaptured(false);
        }

        public void SetWaterZone(WaterZone zone, bool inside)
        {
            if (zone == null) return;
            if (inside) waterZones.Add(zone);
            else waterZones.Remove(zone);
        }

        public void SetCursorCaptured(bool captured)
        {
            InputCaptured = captured;
            CursorCapturedFrame = captured ? Time.frameCount : -1;
            Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !captured;
            skipLookFrame = true;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (UIBlocking) { }
            else if (!ExternalPauseControl && !deathLocked && keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                SetCursorCaptured(false);
            else if (!deathLocked && !InputCaptured && mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                SetCursorCaptured(true);
                // Do not apply the click's accumulated mouse motion to the view.
            }

            Vector2 movement = Vector2.zero;
            bool sprint = false;
            if (InputCaptured && !deathLocked)
            {
                if (keyboard != null)
                {
                    movement.x = (keyboard.dKey.isPressed ? 1f : 0f)
                               - (keyboard.aKey.isPressed ? 1f : 0f);
                    movement.y = (keyboard.wKey.isPressed ? 1f : 0f)
                               - (keyboard.sKey.isPressed ? 1f : 0f);
                    movement = Vector2.ClampMagnitude(movement, 1f);
                    sprint = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
                }

                if (!skipLookFrame && mouse != null)
                {
                    // Mouse delta is already displacement per frame; do not multiply by deltaTime.
                    Vector2 look = mouse.delta.ReadValue() * mouseSensitivity;
                    transform.Rotate(0f, look.x, 0f, Space.World);
                    pitch = Mathf.Clamp(pitch - look.y, -pitchLimit, pitchLimit);
                    playerCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                }
            }
            skipLookFrame = false;

            if (controller.isGrounded && verticalSpeed < 0f)
                verticalSpeed = -2f;
            // No jumping: the player is a bodycam-wearing officer in a flooded basement.

            verticalSpeed += gravity * Time.deltaTime;
            Vector3 horizontal = (transform.right * movement.x + transform.forward * movement.y)
                               * (sprint ? sprintSpeed : walkSpeed) * MovementMultiplier;
            CollisionFlags collision = controller.Move(
                (horizontal + Vector3.up * verticalSpeed) * Time.deltaTime);

            if ((collision & CollisionFlags.Above) != 0 && verticalSpeed > 0f)
                verticalSpeed = 0f;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && InputCaptured)
                SetCursorCaptured(false);
        }

        private void OnDisable()
        {
            if (InputCaptured)
                SetCursorCaptured(false);
        }

        private void OnValidate()
        {
            gravity = Mathf.Min(gravity, -0.1f);
            sprintSpeed = Mathf.Max(sprintSpeed, walkSpeed);
            if (playerCamera != null && !Application.isPlaying)
                playerCamera.transform.localPosition = new Vector3(0f, eyeHeight, 0f);
        }
    }
}

