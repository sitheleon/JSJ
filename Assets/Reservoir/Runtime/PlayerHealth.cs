using System;
using UnityEngine;

namespace Reservoir
{
    [DisallowMultipleComponent]
    public sealed class PlayerHealth : MonoBehaviour
    {
        [SerializeField, Min(1)] private int maxHealth = 100;
        [SerializeField] private ReservoirFirstPersonController movement;
        [SerializeField] private PlayerWeapon weapon;

        public event Action<int, int> HealthChanged;
        public event Action Died;
        public event Action<int> Damaged;
        public int MaxHealth => maxHealth;
        public int CurrentHealth { get; private set; }
        public bool IsDead => CurrentHealth <= 0;
        /// <summary>Debug menu god mode.</summary>
        public bool Invulnerable { get; set; }

        private void Awake()
        {
            CurrentHealth = maxHealth;
            if (movement == null) movement = GetComponent<ReservoirFirstPersonController>();
            if (weapon == null) weapon = GetComponent<PlayerWeapon>();
        }

        public bool TakeDamage(int amount)
        {
            if (IsDead || amount <= 0 || Invulnerable) return false;
            CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
            HealthChanged?.Invoke(CurrentHealth, maxHealth);
            Damaged?.Invoke(amount);
            if (IsDead)
            {
                if (movement != null) movement.SetDeathLocked(true);
                if (weapon != null) weapon.enabled = false;
                Died?.Invoke();
            }
            return true;
        }

        public bool TryRestoreHealth(int amount, out int restored)
        {
            restored = 0;
            if (IsDead || amount <= 0) return false;
            int before = CurrentHealth;
            CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
            restored = CurrentHealth - before;
            if (restored <= 0) return false;
            HealthChanged?.Invoke(CurrentHealth, maxHealth);
            return true;
        }
        public void RestoreSavedHealth(int value) { CurrentHealth=Mathf.Clamp(value,1,maxHealth); if(movement!=null)movement.SetDeathLocked(false); HealthChanged?.Invoke(CurrentHealth,maxHealth); }
    }
}

