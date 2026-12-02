using UnityEngine;
using System;

namespace Reservoir
{
    [DisallowMultipleComponent]
    public sealed class EnemyHealth : MonoBehaviour
    {
        [SerializeField, Min(1)] private int maxHealth = 3;
        [SerializeField, Min(.01f)] private float hitFlashDuration = .12f;
        [SerializeField] private bool disableOnDeath = true;
        private Renderer[] renderers;
        private MaterialPropertyBlock[] originalBlocks;
        private MaterialPropertyBlock flashBlock;
        private float flashEndsAt;
        private bool flashing;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public event Action<int, HitRegion, Vector3> HitReceived;
        public event Action Died;
        public int MaxHealth => maxHealth;
        public int CurrentHealth { get; private set; }
        public bool IsDead => CurrentHealth <= 0;
        public bool IsFlashing => flashing;

        /// <summary>Exit hold-out flood: tougher (a single headshot no longer drops it).</summary>
        public void Empower(int extraHealth)
        {
            if (IsDead || extraHealth <= 0) return;
            maxHealth += extraHealth; CurrentHealth += extraHealth;
        }

        private void Awake()
        {
            CurrentHealth = maxHealth;
            renderers = GetComponentsInChildren<Renderer>();
            originalBlocks = new MaterialPropertyBlock[renderers.Length];
            flashBlock = new MaterialPropertyBlock();
            for (int i = 0; i < renderers.Length; i++)
            {
                originalBlocks[i] = new MaterialPropertyBlock();
                renderers[i].GetPropertyBlock(originalBlocks[i]);
            }
        }

        public bool TakeDamage(int amount, HitRegion region, Vector3 worldPoint)
        {
            if (IsDead || amount <= 0 || !gameObject.activeInHierarchy) return false;
            CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
            HitReceived?.Invoke(amount, region, worldPoint);
            string zone = region == HitRegion.Head ? "HEADSHOT" : "BODY";
            Debug.Log($"[Combat] {zone} {name}: damage={amount}, HP={CurrentHealth}/{maxHealth}, point={worldPoint:F3}", this);

            if (IsDead)
            {
                RestoreColors();
                Died?.Invoke();
                if (disableOnDeath) gameObject.SetActive(false);
                return true;
            }

            flashBlock.SetColor(BaseColor, region == HitRegion.Head
                ? new Color(1f, .2f, .1f) : new Color(1f, .72f, .3f));
            foreach (var renderer in renderers) renderer.SetPropertyBlock(flashBlock);
            flashing = true;
            flashEndsAt = Time.time + hitFlashDuration;
            return true;
        }

        private void Update()
        {
            if (flashing && Time.time >= flashEndsAt) RestoreColors();
        }

        private void RestoreColors()
        {
            if (renderers != null)
                for (int i = 0; i < renderers.Length; i++)
                    if (renderers[i] != null) renderers[i].SetPropertyBlock(originalBlocks[i]);
            flashing = false;
        }

        private void OnDisable() => RestoreColors();
    }
}
