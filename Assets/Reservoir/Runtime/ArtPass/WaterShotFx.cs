using UnityEngine;

namespace Reservoir
{
    /// <summary>Gunshots that cross a water surface throw up a splash and a strong ripple where they enter.</summary>
    [DisallowMultipleComponent]
    public sealed class WaterShotFx : MonoBehaviour
    {
        public PlayerWeapon weapon;
        public int Splashes { get; private set; }
        void OnEnable() { if (weapon == null) weapon = FindAnyObjectByType<PlayerWeapon>(); if (weapon != null) weapon.ShotFired += OnShot; }
        void OnDisable() { if (weapon != null) weapon.ShotFired -= OnShot; }

        void OnShot()
        {
            var player = weapon.GetComponent<ReservoirFirstPersonController>();
            var cam = player != null ? player.PlayerCamera : Camera.main; if (cam == null) return;
            var ray = cam.ViewportPointToRay(new Vector3(.5f, .5f, 0f));
            float max = weapon.LastHitCollider != null ? Vector3.Distance(ray.origin, weapon.LastHitPoint) + .05f : weapon.Range;
            if (!WaterSurface.Raycast(ray, max, out var p)) return;
            Splashes++;
            WaterRipples.Emit(p, 1.6f);
            WaterRipples.Splash(p, 16, 2.6f, .9f, .55f);
        }
    }
}
