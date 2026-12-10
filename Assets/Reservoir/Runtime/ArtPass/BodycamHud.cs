using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Reservoir
{
    /// <summary>
    /// Body camera on-screen display for the player's state, styled like text burned into the recording:
    /// dispatch objective (top left, typed in on change), wearer biometrics (vitals / H2O segment bars and heart rate, bottom left),
    /// weapon readout (bottom right). Low health or water push a "stress" volume (heavier vignette, aberration, grain, colour loss).
    /// Built by the STEP 16 editor pass; the original HUD components keep running underneath with their panels hidden.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BodycamHud : MonoBehaviour
    {
        public PlayerHealth health;
        public PlayerHydration hydration;
        public WeaponAmmo ammo;
        public MissionManager mission;
        public ReservoirFirstPersonController movement;
        public Volume stressVolume;

        [Header("Objective")]
        public TMP_Text objectiveTag, objectiveText, valveText;
        public Image objectiveBar;
        [Header("Biometrics")]
        public Image[] vitalSegments, waterSegments;
        public TMP_Text vitalLabel, vitalValue, waterLabel, waterValue, heartText;
        public Image heartDot;
        [Header("Weapon")]
        public TMP_Text ammoText, weaponLabel, reloadText;
        public Image[] roundPips;

        public static readonly Color Ink = new Color(.93f, .95f, .93f, .95f);
        public static readonly Color Dim = new Color(.93f, .95f, .93f, .22f);
        public static readonly Color Amber = new Color(1f, .74f, .25f, .95f);
        public static readonly Color Alarm = new Color(1f, .22f, .16f, .95f);
        public static readonly Color VitalGreen = new Color(.36f, .92f, .46f, .95f);
        public static readonly Color WaterBlue = new Color(.3f, .68f, 1f, .95f);

        int healthValue = 100, waterValue2 = 100;
        float healthRatio = 1f, waterRatio = 1f, heartRate = 72f, heartPhase, stress;
        Coroutine typing;

        public float HeartRate => heartRate;
        public float Stress => stress;

        void OnEnable()
        {
            if (health != null) health.HealthChanged += OnHealth;
            if (hydration != null) hydration.HydrationChanged += OnWater;
            if (ammo != null) ammo.Changed += OnAmmo;
            if (mission != null) { mission.StageChanged += OnStage; mission.ValveCountChanged += OnValves; mission.ObjectiveChanged += OnObjective; }
        }

        void OnDisable()
        {
            if (health != null) health.HealthChanged -= OnHealth;
            if (hydration != null) hydration.HydrationChanged -= OnWater;
            if (ammo != null) ammo.Changed -= OnAmmo;
            if (mission != null) { mission.StageChanged -= OnStage; mission.ValveCountChanged -= OnValves; mission.ObjectiveChanged -= OnObjective; }
        }

        void Start()
        {
            if (GetComponent<HudLayout>() == null) gameObject.AddComponent<HudLayout>();   // calmer layout + key hints
            if (health != null) OnHealth(health.CurrentHealth, health.MaxHealth);
            if (hydration != null) OnWater(hydration.CurrentHydration, hydration.MaximumHydration);
            OnAmmo();
            if (mission != null) { SetObjective(mission.Objective, false); OnValves(mission.ClosedValveCount); }
        }

        void OnHealth(int current, int max)
        {
            healthRatio = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
            healthValue = current;
        }

        void OnWater(float current, float max)
        {
            waterRatio = max > 0 ? Mathf.Clamp01(current / max) : 0f;
            waterValue2 = Mathf.CeilToInt(current);
        }

        void OnAmmo()
        {
            if (ammo == null) return;
            if (ammoText != null) ammoText.text = ammo.Magazine.ToString("D2") + "<color=#FFFFFF55> | </color>" + ammo.Reserve.ToString("D3");
            if (roundPips != null)
                for (int i = 0; i < roundPips.Length; i++)
                    if (roundPips[i] != null) roundPips[i].color = i < ammo.Magazine ? (ammo.Magazine <= 2 ? Amber : Ink) : Dim;
        }

        void OnStage(MissionStage stage) { SetObjective(mission.Objective, true); OnValves(mission.ClosedValveCount); }
        void OnObjective() { SetObjective(mission.Objective, true); }

        void OnValves(int count)
        {
            if (valveText == null || mission == null) return;
            bool show = mission.Stage >= MissionStage.CloseValves && mission.Stage < MissionStage.Complete;
            valveText.gameObject.SetActive(show);
            valveText.text = "VALVES  " + new string('■', count) + new string('□', Mathf.Max(0, 2 - count)) + "  " + count + "/2";
        }

        void SetObjective(string text, bool announce)
        {
            if (objectiveText == null) return;
            objectiveText.text = text;
            if (typing != null) StopCoroutine(typing);
            if (announce && isActiveAndEnabled) typing = StartCoroutine(TypeIn());
            else { objectiveText.maxVisibleCharacters = 99999; SetTag(false); }
        }

        IEnumerator TypeIn()
        {
            SetTag(true);
            objectiveText.ForceMeshUpdate();
            int total = objectiveText.textInfo.characterCount;
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / .7f)
            {
                objectiveText.maxVisibleCharacters = Mathf.CeilToInt(total * t);
                yield return null;
            }
            objectiveText.maxVisibleCharacters = 99999;
            yield return new WaitForSecondsRealtime(2.2f);
            SetTag(false);
            typing = null;
        }

        void SetTag(bool fresh)
        {
            if (objectiveTag != null) { objectiveTag.text = fresh ? "NEW DIRECTIVE" : "DISPATCH  ·  현재 목표"; objectiveTag.color = fresh ? Amber : Ink * new Color(1, 1, 1, .7f); }
            if (objectiveBar != null) objectiveBar.color = fresh ? Amber : Ink;
        }

        void Update()
        {
            float now = Time.unscaledTime;
            bool blink = Mathf.Repeat(now, .8f) < .45f;
            bool hurt = healthRatio <= .3f, dry = waterRatio <= .2f;

            Bar(vitalSegments, healthRatio, hurt, blink, VitalGreen);
            Bar(waterSegments, waterRatio, dry, blink, WaterBlue);
            if (vitalLabel != null) vitalLabel.color = hurt ? Alarm : VitalGreen;
            if (waterLabel != null) waterLabel.color = dry ? Alarm : WaterBlue;
            if (vitalValue != null) vitalValue.color = VitalGreen;
            if (waterValue != null) waterValue.color = WaterBlue;
            if (vitalValue != null) vitalValue.text = healthValue.ToString("D3") + (hurt ? (blink ? "  <color=#FF3828>CRITICAL</color>" : "  <color=#FF382860>CRITICAL</color>") : "");
            if (waterValue != null) waterValue.text = waterValue2.ToString("D3") + (dry ? (blink ? "  <color=#FF3828>DEHYDRATED</color>" : "  <color=#FF382860>DEHYDRATED</color>") : "");

            // Heart rate follows injury, thirst and exertion.
            float speed = 0f;
            if (movement != null && movement.TryGetComponent<CharacterController>(out var cc)) { var v = cc.velocity; v.y = 0; speed = v.magnitude; }
            bool dead = health != null && health.IsDead;
            float target = dead ? 0f : 68f + (1f - healthRatio) * 62f + (dry ? 14f : 0f) + Mathf.Clamp01((speed - 4.2f) / 2.5f) * 38f + Mathf.Clamp01(speed / 4f) * 10f + FearDirector.Fear * 52f;
            heartRate = Mathf.MoveTowards(heartRate, target, Time.deltaTime * (dead ? 60f : 12f));
            heartPhase += Time.deltaTime * heartRate / 60f;
            if (heartText != null) heartText.text = dead ? "HR  ---" : "HR  " + Mathf.RoundToInt(heartRate).ToString("D3") + " bpm";
            if (heartDot != null)
            {
                float beat = Mathf.Repeat(heartPhase, 1f);
                heartDot.color = dead ? Dim : Color.Lerp(heartRate > 110 ? Alarm : Ink, Dim, Mathf.Clamp01(beat / .35f));
            }

            if (reloadText != null)
            {
                bool reloading = ammo != null && ammo.IsReloading;
                bool empty = ammo != null && ammo.Magazine == 0 && !reloading;
                reloadText.gameObject.SetActive(reloading || empty);
                reloadText.text = reloading ? "RELOADING" : "EMPTY  [R]";
                reloadText.color = (reloading || blink) ? Amber : Dim;
            }

            stress = Mathf.MoveTowards(stress, dead ? 1f : Mathf.Max(Mathf.Max(Mathf.InverseLerp(.45f, .1f, healthRatio), dry ? .55f : 0f), FearDirector.Fear * .6f), Time.deltaTime * .8f);
            if (stressVolume != null) stressVolume.weight = stress * (dead ? 1f : .85f + .15f * Mathf.Sin(heartPhase * Mathf.PI * 2f));
        }

        static void Bar(Image[] segments, float ratio, bool alarm, bool blink, Color fill)
        {
            if (segments == null) return;
            int lit = Mathf.CeilToInt(ratio * segments.Length - .001f);
            for (int i = 0; i < segments.Length; i++)
            {
                if (segments[i] == null) continue;
                segments[i].color = i < lit ? (alarm ? (blink ? Alarm : Alarm * new Color(1, 1, 1, .45f)) : fill) : new Color(fill.r, fill.g, fill.b, .18f);
            }
        }
    }
}
