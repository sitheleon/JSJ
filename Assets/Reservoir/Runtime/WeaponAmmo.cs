using System;
using UnityEngine;

namespace Reservoir
{
    [DisallowMultipleComponent]
    public sealed class WeaponAmmo : MonoBehaviour
    {
        [SerializeField, Min(1)] private int magazineCapacity = 8;
        [SerializeField, Min(0)] private int magazine = 8;
        [SerializeField, Min(0)] private int reserve = 24;
        [SerializeField, Min(.01f)] private float reloadDuration = 1.5f;
        private float reloadEndsAt;

        public event Action Changed;
        public int MagazineCapacity => magazineCapacity;
        public int Magazine => magazine;
        public int Reserve => reserve;
        public float ReloadDuration => reloadDuration;
        public bool IsReloading { get; private set; }

        private void Awake()
        {
            magazine = Mathf.Clamp(magazine, 0, magazineCapacity);
            reserve = Mathf.Max(0, reserve);
        }

        private void Update()
        {
            if (!IsReloading || Time.time < reloadEndsAt) return;
            int transfer = Mathf.Min(magazineCapacity - magazine, reserve);
            magazine += transfer;
            reserve -= transfer;
            IsReloading = false;
            Changed?.Invoke();
        }

        public bool TryConsumeRound()
        {
            if (IsReloading || magazine <= 0) return false;
            magazine--;
            Changed?.Invoke();
            return true;
        }

        public bool BeginReload()
        {
            if (IsReloading || magazine >= magazineCapacity || reserve <= 0) return false;
            IsReloading = true;
            reloadEndsAt = Time.time + reloadDuration;
            Changed?.Invoke();
            return true;
        }

        private void OnDisable()
        {
            if (!IsReloading) return;
            // Cancelling never spends reserve ammunition.
            IsReloading = false;
            Changed?.Invoke();
        }
        public void AddReserve(int rounds) { if (rounds <= 0) return; reserve = Mathf.Clamp(reserve + rounds, 0, 999); Changed?.Invoke(); }
        public void RestoreSavedAmmo(int loaded,int spare) { IsReloading=false;magazine=Mathf.Clamp(loaded,0,magazineCapacity);reserve=Mathf.Clamp(spare,0,999);Changed?.Invoke(); }
    }
}

