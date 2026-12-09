using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Reservoir
{
    /// <summary>
    /// Makes a case note lying on the floor noticeable (2026-12-09):
    /// <list type="bullet">
    /// <item>a warm pool of light from above that breathes slowly,</item>
    /// <item>the page itself glows faintly in time with it (emission through a property block), so it reads even in the dark,</item>
    /// <item>an OSD marker on the bodycam picture (diamond + "사건노트 3m") while the page is in view and within
    /// <see cref="markerRange"/>, fading in with distance and gone when walls or props hide it.</item>
    /// </list>
    /// Built by Editor/CaseNotePass.cs. Hidden and destroyed with the note when it is picked up.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CaseNoteBeacon : MonoBehaviour
    {
        public Light glow;
        public Renderer page;
        [Min(0f)] public float glowIntensity = 1.6f;
        public Color emission = new Color(1f, .84f, .58f);
        [Min(0f)] public float emissionMin = .08f, emissionMax = .3f;
        [Tooltip("The OSD marker shows within this distance (m) while the page is in view.")]
        [Min(1f)] public float markerRange = 8f;
        [Tooltip("Closer than this the interaction prompt takes over and the marker fades out.")]
        [Min(0f)] public float markerHideBelow = 1.3f;

        static Canvas canvas;
        static Sprite diamond;
        RectTransform marker; TMP_Text label; Image icon; CanvasGroup group;
        MaterialPropertyBlock block;
        ReservoirFirstPersonController player;
        float phase, alpha;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        public bool MarkerVisible => group != null && group.alpha > .05f;

        void Start()
        {
            phase = (transform.position.x * 1.7f + transform.position.z) % 6.28f;
            block = new MaterialPropertyBlock();
            player = FindAnyObjectByType<ReservoirFirstPersonController>();
        }

        void OnDisable() { if (group != null) group.alpha = alpha = 0f; }
        void OnDestroy() { if (marker != null) Destroy(marker.gameObject); }

        void LateUpdate()
        {
            float pulse = .5f + .5f * Mathf.Sin(Time.time * 2.1f + phase);
            if (glow != null) glow.intensity = glowIntensity * (.7f + .45f * pulse);
            if (page != null)
            {
                page.GetPropertyBlock(block);
                block.SetColor(EmissionId, emission * Mathf.Lerp(emissionMin, emissionMax, pulse));
                page.SetPropertyBlock(block);
            }
            UpdateMarker();
        }

        void UpdateMarker()
        {
            if (player == null) { player = FindAnyObjectByType<ReservoirFirstPersonController>(); if (player == null) return; }
            var cam = player.PlayerCamera;
            float target = 0f; Vector3 screen = default; float dist = 0f;
            if (cam != null && player.InputCaptured && !player.UIBlocking && Time.timeScale > 0f)
            {
                Vector3 point = transform.position + Vector3.up * .05f;
                dist = Vector3.Distance(cam.transform.position, point);
                screen = cam.WorldToScreenPoint(point + Vector3.up * .3f);
                if (dist < markerRange && screen.z > 0f && Visible(cam.transform.position, point, dist))
                    target = Mathf.Clamp01((markerRange - dist) / 2f) * Mathf.Clamp01((dist - markerHideBelow) / .8f);
            }
            alpha = Mathf.MoveTowards(alpha, target, Time.unscaledDeltaTime * 3f);
            if (alpha <= 0f && marker == null) return;
            if (marker == null) Build();
            group.alpha = alpha;
            if (alpha <= 0f) return;

            var rect = (RectTransform)canvas.transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screen, null, out var local);
            float bob = Mathf.Sin(Time.unscaledTime * 3f + phase) * 4f;
            marker.anchoredPosition = local + new Vector2(0f, bob);
            label.text = $"사건노트  {dist:0}m";
        }

        bool Visible(Vector3 from, Vector3 to, float dist)
        {
            if (!Physics.Linecast(from, to, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return true;
            return hit.transform == transform || hit.transform.IsChildOf(transform) || hit.distance > dist - .25f;
        }

        void Build()
        {
            if (canvas == null)
            {
                var root = new GameObject("CaseNoteMarkers", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 150;
                var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
            }
            if (diamond == null) diamond = MakeDiamond();
            var hud = FindAnyObjectByType<CombatHUD>(FindObjectsInactive.Include);
            var sample = hud != null ? hud.GetComponentInChildren<TMP_Text>(true) : FindAnyObjectByType<TMP_Text>(FindObjectsInactive.Include);

            marker = new GameObject("Marker_" + name, typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            marker.SetParent(canvas.transform, false); marker.sizeDelta = new Vector2(220, 70);
            group = marker.GetComponent<CanvasGroup>(); group.blocksRaycasts = false; group.interactable = false;

            icon = new GameObject("Diamond", typeof(RectTransform)).AddComponent<Image>();
            icon.rectTransform.SetParent(marker, false); icon.rectTransform.sizeDelta = new Vector2(22, 22); icon.rectTransform.anchoredPosition = new Vector2(0, -14);
            icon.sprite = diamond; icon.color = new Color(1f, .86f, .55f, .95f); icon.raycastTarget = false;

            label = new GameObject("Label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(marker, false); label.rectTransform.sizeDelta = new Vector2(220, 30); label.rectTransform.anchoredPosition = new Vector2(0, 14);
            if (sample != null) label.font = sample.font;
            label.fontSize = 19; label.alignment = TextAlignmentOptions.Center; label.color = new Color(1f, .9f, .68f); label.raycastTarget = false;
            label.outlineWidth = .2f; label.outlineColor = new Color32(0, 0, 0, 200);
        }

        /// <summary>A hollow diamond with a filled centre dot (bodycam OSD style).</summary>
        static Sprite MakeDiamond()
        {
            const int s = 48; var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float c = (s - 1) * .5f;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Mathf.Abs(x - c) + Mathf.Abs(y - c);   // L1 distance → diamond
                    float edge = Mathf.Clamp01(c - d + .5f) * Mathf.Clamp01(d - (c - 6f) + .5f);
                    float dot = Mathf.Clamp01(8f - d + .5f);
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Max(edge, dot)));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(.5f, .5f), 100f);
        }
    }
}
