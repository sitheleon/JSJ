using System;
using System.Collections.Generic;
using UnityEngine;

namespace Reservoir
{
    [DisallowMultipleComponent]
    public sealed class PlayerHydration : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float maximumHydration = 100f;
        [SerializeField, Range(0f, 100f)] private float initialHydration = 100f;
        [SerializeField, Min(0f)] private float normalDrainPerSecond = .25f;
        [SerializeField, Min(0f)] private float floodedDrainPerSecond = .5f;
        [SerializeField, Min(0f)] private float speedAtHealthy = 1f;
        [SerializeField, Min(0f)] private float speedAtThirsty = .8f;
        [SerializeField, Min(0f)] private float speedAtLow = .55f;
        [SerializeField, Min(0f)] private float speedAtEmpty = .4f;

        private readonly HashSet<WaterZone> waterZones = new HashSet<WaterZone>();
        private PlayerHealth health;
        private CharacterController body;
        private ReservoirFirstPersonController movement;
        [SerializeField, Min(0f)] private float movingThreshold = .35f;
        [SerializeField, Min(1f)] private float sprintDrainMultiplier = 1.6f;
        /// <summary>Last frame: 0 standing still, 1 walking, the sprint multiplier while sprinting.</summary>
        public float Moving { get; private set; }

        public event Action<float, float> HydrationChanged;
        public float MaximumHydration => maximumHydration;
        public float CurrentHydration { get; private set; }
        public bool IsInWater => waterZones.Count > 0;
        public float SpeedMultiplier => CurrentHydration <= 0f ? speedAtEmpty
            : CurrentHydration <= 20f ? speedAtLow
            : CurrentHydration <= 50f ? speedAtThirsty : speedAtHealthy;

        private void Awake()
        {
            health = GetComponent<PlayerHealth>();
            body = GetComponent<CharacterController>();
            movement = GetComponent<ReservoirFirstPersonController>();
            CurrentHydration = Mathf.Clamp(initialHydration, 0f, maximumHydration);
        }

        private void Update()
        {
            if (health != null && health.IsDead) return;
            // Thirst only builds while the player is on the move (more while sprinting); standing still costs nothing.
            Moving = 0f;
            if (body != null && body.enabled)
            {
                Vector3 v = body.velocity; v.y = 0f;
                float speed = v.magnitude;
                if (speed > movingThreshold)
                    Moving = movement != null && speed > movement.EffectiveWalkSpeed + .25f ? sprintDrainMultiplier : 1f;
            }
            if (Moving <= 0f) return;
            float drain = (IsInWater ? floodedDrainPerSecond : normalDrainPerSecond) * Moving;
            SetHydration(CurrentHydration - drain * Time.deltaTime);
        }

        public void SetWaterZone(WaterZone zone, bool inside)
        {
            if (zone == null) return;
            if (inside) waterZones.Add(zone);
            else waterZones.Remove(zone);
        }

        public void SetHydration(float value)
        {
            float next = Mathf.Clamp(value, 0f, maximumHydration);
            if (Mathf.Approximately(next, CurrentHydration)) return;
            CurrentHydration = next;
            HydrationChanged?.Invoke(CurrentHydration, maximumHydration);
        }

        public bool TryRestore(float amount, out float restored)
        {
            float before = CurrentHydration;
            SetHydration(CurrentHydration + Mathf.Max(0f, amount));
            restored = CurrentHydration - before;
            return restored > 0f;
        }

        private void OnValidate()
        {
            maximumHydration = Mathf.Max(1f, maximumHydration);
            initialHydration = Mathf.Clamp(initialHydration, 0f, maximumHydration);
        }
    }
}