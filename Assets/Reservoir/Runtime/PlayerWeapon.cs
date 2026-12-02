using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Reservoir
{
    [DisallowMultipleComponent]
    // After BodycamCamera (100): the shot uses the camera pose this frame is rendered with, so it lands on the screen centre / crosshair.
    [DefaultExecutionOrder(110)]
    [RequireComponent(typeof(WeaponAmmo), typeof(ReservoirFirstPersonController))]
    public sealed class PlayerWeapon : MonoBehaviour
    {
        [SerializeField] private ReservoirFirstPersonController player;
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private WeaponAmmo ammo;
        [SerializeField] private Camera aimCamera;
        [SerializeField, Min(.01f)] private float range = 50f;
        [SerializeField, Min(.01f)] private float fireInterval = .25f;
        [SerializeField] private LayerMask hitMask = Physics.DefaultRaycastLayers;
        [SerializeField] private Transform viewModel;
        [SerializeField] private GameObject muzzleFlash;
        [SerializeField, Min(.01f)] private float flashDuration = .055f;
        [Header("Optional audio")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip shotClip;
        [SerializeField] private AudioClip reloadClip;

        private Vector3 restPosition;
        private Quaternion restRotation;
        private float nextShotAt;
        private float flashEndsAt;

        public event Action ShotFired;
        /// <summary>Trigger pulled on an empty magazine (not while reloading).</summary>
        public event Action DryFired;
        public event Action<bool> HitConfirmed;
        public WeaponAmmo Ammo => ammo;
        public float Range => range;
        public float FireInterval => fireInterval;
        public int ShotsFired { get; private set; }
        public bool FlashVisible => muzzleFlash != null && muzzleFlash.activeSelf;
        public Collider LastHitCollider { get; private set; }
        public Vector3 LastHitPoint { get; private set; }
        public Vector3 LastHitNormal { get; private set; }

        private void Awake()
        {
            if (player == null) player = GetComponent<ReservoirFirstPersonController>();
            if (playerHealth == null) playerHealth = GetComponent<PlayerHealth>();
            if (ammo == null) ammo = GetComponent<WeaponAmmo>();
            if (aimCamera == null) aimCamera = player.PlayerCamera;
            if (viewModel != null)
            {
                restPosition = viewModel.localPosition;
                restRotation = viewModel.localRotation;
            }
            if (muzzleFlash != null) muzzleFlash.SetActive(false);
        }

        private bool ControlsAvailable => (playerHealth == null || !playerHealth.IsDead)
            && player != null && !player.IsDeathLocked && player.InputCaptured
            && Time.frameCount > player.CursorCapturedFrame && Time.timeScale > 0f;

        private void LateUpdate()
        {
            if (muzzleFlash != null && Time.time >= flashEndsAt) muzzleFlash.SetActive(false);
            if (viewModel != null)
            {
                float t = 1f - Mathf.Exp(-18f * Time.deltaTime);
                viewModel.localPosition = Vector3.Lerp(viewModel.localPosition, restPosition, t);
                viewModel.localRotation = Quaternion.Slerp(viewModel.localRotation, restRotation, t);
            }

            // After movement/look Update, cast along this frame's camera centre.
            if (!ControlsAvailable) return;
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            {
                if (ammo.BeginReload() && audioSource != null && reloadClip != null)
                    audioSource.PlayOneShot(reloadClip);
            }
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                TryFire();
        }

        public bool TryFire()
        {
            if (!isActiveAndEnabled || !ControlsAvailable || aimCamera == null ||
                Time.time < nextShotAt) return false;
            if (!ammo.TryConsumeRound())
            {
                if (ammo.Magazine == 0 && !ammo.IsReloading) DryFired?.Invoke();
                return false;
            }

            nextShotAt = Time.time + fireInterval;
            ShotsFired++;
            LastHitCollider = null;
            if (muzzleFlash != null)
            {
                muzzleFlash.SetActive(true);
                flashEndsAt = Time.time + flashDuration;
            }
            if (viewModel != null)
            {
                viewModel.localPosition = restPosition + Vector3.back * .035f;
                viewModel.localRotation = restRotation * Quaternion.Euler(-5f, 0f, 0f);
            }
            if (audioSource != null && shotClip != null) audioSource.PlayOneShot(shotClip);

            Ray ray = aimCamera.ViewportPointToRay(new Vector3(.5f, .5f, 0f));
            if (Physics.Raycast(ray, out RaycastHit hit, range, hitMask, QueryTriggerInteraction.Ignore))
            {
                LastHitCollider = hit.collider;
                LastHitPoint = hit.point;
                LastHitNormal = hit.normal;
                // Only the collider actually hit determines the hit region.
                var hitbox = hit.collider.GetComponent<EnemyHitbox>();
                if (hitbox != null && hitbox.ApplyHit(hit.point))
                    HitConfirmed?.Invoke(hitbox.Region == HitRegion.Head);
            }
            ShotFired?.Invoke();
            return true;
        }

        private void OnDisable()
        {
            if (muzzleFlash != null) muzzleFlash.SetActive(false);
            if (viewModel != null)
            {
                viewModel.localPosition = restPosition;
                viewModel.localRotation = restRotation;
            }
        }
    }
}
