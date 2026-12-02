using UnityEngine;
using UnityEngine.UI;

namespace Reservoir
{
    /// <summary>
    /// Minimal centre crosshair in the bodycam OSD style: a dot and four short ticks with a gap.
    /// The ticks open on each shot and settle back; hits flash an X marker (amber body, red head).
    /// Hidden while the cursor is free (menus, pause) or the player is dead.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BodycamCrosshair : MonoBehaviour
    {
        public PlayerWeapon weapon;
        public ReservoirFirstPersonController player;
        public PlayerHealth health;
        public CanvasGroup group;
        public Image dot;
        [Tooltip("Up, down, left, right.")] public RectTransform[] ticks = new RectTransform[4];
        [Tooltip("Four diagonal strokes of the hit marker.")] public Image[] marker = new Image[4];

        [Header("Shape (reference pixels at 1080p)")]
        public float gap = 7f;
        public float shotGap = 9f;
        public float settle = 12f;
        public float markerTime = .2f;

        public static readonly Color Body = new Color(1f, .74f, .25f, 1f);
        public static readonly Color Head = new Color(1f, .24f, .16f, 1f);

        float kick, markerEndsAt;

        void OnEnable()
        {
            if (weapon != null) { weapon.ShotFired += OnShot; weapon.HitConfirmed += OnHit; }
            SetMarker(false, Body);
        }

        void OnDisable()
        {
            if (weapon != null) { weapon.ShotFired -= OnShot; weapon.HitConfirmed -= OnHit; }
        }

        void OnShot() => kick = 1f;

        void OnHit(bool headshot)
        {
            markerEndsAt = Time.unscaledTime + markerTime;
            SetMarker(true, headshot ? Head : Body);
        }

        void SetMarker(bool on, Color c)
        {
            foreach (var m in marker) if (m != null) { m.enabled = on; m.color = c; }
        }

        void LateUpdate()
        {
            bool show = (player == null || (player.InputCaptured && !player.IsDeathLocked)) && (health == null || !health.IsDead) && Time.timeScale > 0f;
            if (group != null) group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, Time.unscaledDeltaTime * 8f);

            kick = Mathf.MoveTowards(kick, 0f, Time.unscaledDeltaTime * settle * kick + Time.unscaledDeltaTime * .5f);
            float g = gap + shotGap * kick * kick;
            if (ticks != null && ticks.Length == 4)
            {
                if (ticks[0] != null) ticks[0].anchoredPosition = new Vector2(0f, g);
                if (ticks[1] != null) ticks[1].anchoredPosition = new Vector2(0f, -g);
                if (ticks[2] != null) ticks[2].anchoredPosition = new Vector2(-g, 0f);
                if (ticks[3] != null) ticks[3].anchoredPosition = new Vector2(g, 0f);
            }
            if (markerEndsAt > 0f && Time.unscaledTime >= markerEndsAt) { markerEndsAt = 0f; SetMarker(false, Body); }
        }
    }
}
