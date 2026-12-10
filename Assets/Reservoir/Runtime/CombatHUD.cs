using UnityEngine;

namespace Reservoir
{
    public sealed class CombatHUD : MonoBehaviour
    {
        [SerializeField] private WeaponAmmo ammo;
        [SerializeField] private PlayerWeapon weapon;
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private PlayerHydration hydration;
        [SerializeField] private TMPro.TMP_Text ammoText;
        [SerializeField] private TMPro.TMP_Text reloadText;
        [SerializeField] private TMPro.TMP_Text healthText;
        [SerializeField] private TMPro.TMP_Text hydrationText;
        [SerializeField] private UnityEngine.UI.Image hydrationFill;
        [SerializeField] private TMPro.TMP_Text lowHydrationText;
        [SerializeField] private UnityEngine.UI.Image[] hydrationVignette;
        [SerializeField] private bool enableHydrationEffects = true;
        [SerializeField] private TMPro.TMP_Text interactionText;
        [SerializeField] private TMPro.TMP_Text itemMessageText;
        [SerializeField] private TMPro.TMP_Text deathText;
        [SerializeField] private GameObject deathPanel;
        [SerializeField] private UnityEngine.UI.Image damageFlash;
        [SerializeField] private UnityEngine.UI.Image[] crosshair;
        [SerializeField, Min(.1f)] private float itemMessageDuration = 2f;
        private float markerEndsAt;
        private float flashEndsAt;
        private float itemMessageEndsAt;
        private bool markerVisible;
        private readonly Color normalColor = new Color(.86f, .92f, .88f);
        private readonly Color hydrationBlue = new Color(.1f, .65f, .95f);
        private readonly Color hydrationYellow = new Color(1f, .72f, .12f);
        private readonly Color hydrationRed = new Color(.95f, .12f, .1f);

        public string AmmoLabel => ammoText != null ? ammoText.text : "";
        public string ReloadLabel => reloadText != null ? reloadText.text : "";
        public string HealthLabel => healthText != null ? healthText.text : "";
        public string HydrationLabel => hydrationText != null ? hydrationText.text : "";
        public float HydrationFill => hydrationFill != null ? hydrationFill.fillAmount : 0f;
        public string InteractionLabel => interactionText != null ? interactionText.text : "";
        public string ItemMessage => itemMessageText != null ? itemMessageText.text : "";
        public bool LowHydrationVisible => lowHydrationText != null && lowHydrationText.gameObject.activeSelf;
        public bool DeathVisible => deathPanel != null && deathPanel.activeSelf;

        private void OnEnable()
        {
            if (ammo != null) ammo.Changed += Refresh;
            if (weapon != null) weapon.HitConfirmed += ShowHit;
            if (playerHealth != null)
            {
                playerHealth.HealthChanged += RefreshHealth;
                playerHealth.Damaged += ShowDamageFeedback;
                playerHealth.Died += ShowDeath;
            }
            if (hydration != null) hydration.HydrationChanged += RefreshHydration;
            Refresh();
            if (playerHealth != null) RefreshHealth(playerHealth.CurrentHealth, playerHealth.MaxHealth);
            if (hydration != null) RefreshHydration(hydration.CurrentHydration, hydration.MaximumHydration);
            if (playerHealth != null && playerHealth.IsDead) ShowDeath();
            else if (deathPanel != null) deathPanel.SetActive(false);
            SetInteractionPrompt("");
            SetCrosshairColor(normalColor);
        }

        private void Start()
        {
            Refresh();
            if (playerHealth != null) RefreshHealth(playerHealth.CurrentHealth, playerHealth.MaxHealth);
            if (hydration != null) RefreshHydration(hydration.CurrentHydration, hydration.MaximumHydration);
            if (playerHealth != null && playerHealth.IsDead) ShowDeath();
            else if (deathPanel != null) deathPanel.SetActive(false);
        }

        private void OnDisable()
        {
            if (ammo != null) ammo.Changed -= Refresh;
            if (weapon != null) weapon.HitConfirmed -= ShowHit;
            if (playerHealth != null)
            {
                playerHealth.HealthChanged -= RefreshHealth;
                playerHealth.Damaged -= ShowDamageFeedback;
                playerHealth.Died -= ShowDeath;
            }
            if (hydration != null) hydration.HydrationChanged -= RefreshHydration;
        }

        private void Refresh()
        {
            if (ammoText != null && ammo != null) ammoText.text = $"AMMO: {ammo.Magazine} / {ammo.Reserve}";
            if (reloadText != null) reloadText.text = ammo != null && ammo.IsReloading ? "RELOADING" : "";
        }

        private void RefreshHealth(int current, int max)
        {
            if (healthText != null) healthText.text = $"HP: {current} / {max}";
        }

        private void RefreshHydration(float current, float max)
        {
            float ratio = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            if (hydrationText != null) hydrationText.text = $"HYDRATION: {Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
            if (hydrationFill != null)
            {
                hydrationFill.fillAmount = ratio;
                hydrationFill.color = current > 50f ? hydrationBlue : current > 20f ? hydrationYellow : hydrationRed;
            }
            bool low = current <= 20f;
            if (lowHydrationText != null) lowHydrationText.gameObject.SetActive(enableHydrationEffects && low);
            if (hydrationVignette != null)
                foreach (var image in hydrationVignette)
                    if (image != null) image.gameObject.SetActive(enableHydrationEffects && low);
        }

        private void ShowDamageFeedback(int amount)
        {
            if (damageFlash == null) return;
            damageFlash.color = new Color(.55f, .015f, .02f, .42f);
            flashEndsAt = Time.unscaledTime + .18f;
        }

        public void SetInteractionPrompt(string prompt)
        {
            if (interactionText == null) return;
            interactionText.text = prompt ?? "";
            interactionText.gameObject.SetActive(!string.IsNullOrEmpty(prompt));
        }

        public void ShowItemMessage(string message, bool success)
        {
            if (itemMessageText == null) return;
            itemMessageText.text = message ?? "";
            itemMessageText.color = success ? new Color(.93f, .95f, .93f, .95f) : new Color(1f, .72f, .26f, .95f);   // neutral OSD text, amber for "can't"
            itemMessageText.gameObject.SetActive(!string.IsNullOrEmpty(message));
            itemMessageEndsAt = Time.unscaledTime + itemMessageDuration;
        }

        private void ShowDeath()
        {
            if (deathPanel != null) deathPanel.SetActive(true);
            if (deathText != null) deathText.text = "YOU ARE DEAD";
        }

        private void ShowHit(bool headshot)
        {
            SetCrosshairColor(headshot ? new Color(1f, .3f, .16f) : new Color(1f, .78f, .35f));
            markerVisible = true;
            markerEndsAt = Time.time + .16f;
        }

        private void Update()
        {
            if (markerVisible && Time.time >= markerEndsAt)
            {
                markerVisible = false;
                SetCrosshairColor(normalColor);
            }
            if (damageFlash != null && damageFlash.color.a > 0f && Time.unscaledTime >= flashEndsAt)
                damageFlash.color = new Color(.55f, .015f, .02f, 0f);
            if (itemMessageText != null && itemMessageText.gameObject.activeSelf &&
                Time.unscaledTime >= itemMessageEndsAt)
                itemMessageText.gameObject.SetActive(false);
            if (enableHydrationEffects && lowHydrationText != null && lowHydrationText.gameObject.activeSelf)
            {
                float pulse = .65f + .25f * Mathf.Sin(Time.unscaledTime * 2.4f);
                lowHydrationText.alpha = pulse;
                if (hydrationVignette != null)
                    foreach (var image in hydrationVignette)
                        if (image != null)
                        {
                            var color = image.color;
                            color.a = .035f + .035f * (Mathf.Sin(Time.unscaledTime * 2f) * .5f + .5f);
                            image.color = color;
                        }
            }
        }

        private void SetCrosshairColor(Color color)
        {
            if (crosshair == null) return;
            foreach (var image in crosshair) if (image != null) image.color = color;
        }
    }
}