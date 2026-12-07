using System;
using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// Burned-in body camera overlay: blinking REC marker, running timestamp, unit label and battery.
    /// The hierarchy is built by the STEP 16 editor pass; this only updates it. Briefly drops to a "signal" glitch on damage.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BodycamOverlay : MonoBehaviour
    {
        public UnityEngine.UI.Image recDot;
        public TMPro.TMP_Text recLabel, timestamp, unitLabel, batteryLabel;
        public CanvasGroup group;
        public UnityEngine.UI.Image glitchBar;
        public PlayerHealth health;
        [Tooltip("Recording clock at level start (local time, ISO 8601).")]
        public string startTime = "2026-11-24T02:47:13";
        public string unit = "RSV-PD  BODYCAM  B-07";
        [Header("Playback (main menu)")]
        [Tooltip("When set, the overlay shows recovered footage being played back: timecode and a timeline.")]
        public TMPro.TMP_Text playbackTime;
        public RectTransform playbackFill, playbackHead;
        public float clipStart = 13f, clipLength = 2833f;
        [Tooltip("Random short tape/signal glitches while idle.")]
        public bool ambientGlitch;

        DateTime start;
        float glitchUntil, nextAmbient;
        int lastSecond = -1;

        void Awake()
        {
            if (!DateTime.TryParse(startTime, out start)) start = new DateTime(2026, 11, 24, 2, 47, 13);
            if (unitLabel != null) unitLabel.text = unit;
            nextAmbient = Time.unscaledTime + UnityEngine.Random.Range(3f, 7f);
        }

        void OnEnable() { if (health != null) health.Damaged += OnDamaged; }
        void OnDisable() { if (health != null) health.Damaged -= OnDamaged; }
        void OnDamaged(int amount) => glitchUntil = Time.unscaledTime + .22f;
        /// <summary>Drops the recording into a signal glitch for <paramref name="seconds"/> (FearDirector).</summary>
        public void Glitch(float seconds) => glitchUntil = Mathf.Max(glitchUntil, Time.unscaledTime + seconds);

        void Update()
        {
            float t = Time.timeSinceLevelLoad;
            int sec = Mathf.FloorToInt(t);
            if (sec != lastSecond && timestamp != null)
            {
                lastSecond = sec;
                timestamp.text = start.AddSeconds(sec).ToString("yyyy-MM-dd  HH:mm:ss") + "  +0900";
                if (batteryLabel != null) batteryLabel.text = "BAT " + Mathf.Clamp(87 - sec / 90, 5, 100) + "%";
            }
            if (recDot != null) recDot.enabled = Mathf.Repeat(Time.unscaledTime, 1f) < .6f;

            if (playbackTime != null)
            {
                float clip = Mathf.Repeat(clipStart + t, clipLength);
                playbackTime.text = Clock(clip) + "<color=#FFFFFF66>  /  " + Clock(clipLength) + "</color>";
                float k = clip / clipLength;
                if (playbackFill != null) playbackFill.anchorMax = new Vector2(k, 1f);
                if (playbackHead != null) playbackHead.anchorMin = playbackHead.anchorMax = new Vector2(k, .5f);
            }
            if (ambientGlitch && Time.unscaledTime > nextAmbient)
            {
                glitchUntil = Time.unscaledTime + UnityEngine.Random.Range(.08f, .2f);
                nextAmbient = Time.unscaledTime + UnityEngine.Random.Range(4f, 11f);
            }

            bool glitch = Time.unscaledTime < glitchUntil;
            if (glitchBar != null)
            {
                glitchBar.enabled = glitch;
                if (glitch)
                {
                    var r = glitchBar.rectTransform;
                    r.anchoredPosition = new Vector2(UnityEngine.Random.Range(-30f, 30f), UnityEngine.Random.Range(-400f, 400f));
                    r.sizeDelta = new Vector2(r.sizeDelta.x, UnityEngine.Random.Range(6f, 40f));
                }
            }
            if (group != null) group.alpha = glitch ? UnityEngine.Random.Range(.35f, 1f) : 1f;
        }

        static string Clock(float seconds)
        {
            int s = Mathf.FloorToInt(seconds);
            return (s / 3600).ToString("D2") + ":" + (s / 60 % 60).ToString("D2") + ":" + (s % 60).ToString("D2");
        }
    }
}
