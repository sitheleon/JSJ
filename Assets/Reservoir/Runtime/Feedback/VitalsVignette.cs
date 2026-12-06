using UnityEngine;
using UnityEngine.UI;

namespace Reservoir
{
    /// <summary>
    /// Screen-edge tint that tracks the vitals: green creeps in from the edges as hydration drops, red as health drops
    /// (plus a red pulse on every hit). Both grow and start to throb as the value nears zero. Drawn under the bodycam HUD.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VitalsVignette : MonoBehaviour
    {
        public PlayerHealth health;
        public PlayerHydration hydration;
        [Tooltip("Tint starts below this fraction of max.")] [Range(0f, 1f)] public float hydrationStart = .45f, healthStart = .6f;
        public Color thirstColor = new Color(.16f, .62f, .2f);
        public Color hurtColor = new Color(.72f, .02f, .03f);
        [Range(0f, 1f)] public float maxAlpha = .7f;
        [Tooltip("Canvas order: under BodycamOverlay (10) and the HUD.")] public int sortingOrder = 5;

        RawImage thirst, hurt;
        float hitPulse, thirstK, hurtK;
        static Texture2D ring;

        public float ThirstAlpha => thirst != null ? thirst.color.a : 0f;
        public float HurtAlpha => hurt != null ? hurt.color.a : 0f;

        void Awake()
        {
            if (health == null) health = GetComponent<PlayerHealth>();
            if (hydration == null) hydration = GetComponent<PlayerHydration>();
            var root = new GameObject("VitalsVignette", typeof(RectTransform), typeof(Canvas));
            root.transform.SetParent(transform, false);
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = sortingOrder;
            thirst = Layer(root.transform, "Thirst");
            hurt = Layer(root.transform, "Hurt");
        }

        void OnEnable() { if (health != null) health.Damaged += OnDamaged; }
        void OnDisable() { if (health != null) health.Damaged -= OnDamaged; }
        void OnDamaged(int amount) => hitPulse = Mathf.Max(hitPulse, Mathf.Clamp01(.45f + amount * .02f));

        static RawImage Layer(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<RawImage>(); img.texture = Ring(); img.raycastTarget = false; img.color = Color.clear;
            return img;
        }

        /// <summary>White at the edges fading to clear in the middle (alpha carries the shape, colour comes from the image).</summary>
        static Texture2D Ring()
        {
            if (ring != null) return ring;
            const int w = 256, h = 144;
            ring = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "VitalsRing" };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + .5f) / w * 2f - 1f, v = (y + .5f) / h * 2f - 1f;
                    // rounded-rectangle distance so it hugs the screen edges, not a circle
                    float d = Mathf.Pow(Mathf.Pow(Mathf.Abs(u), 4f) + Mathf.Pow(Mathf.Abs(v), 4f), .25f);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.62f, 1.12f, d));
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            ring.SetPixels32(px); ring.Apply();
            return ring;
        }

        void Update()
        {
            bool live = GameStateManager.Instance == null || GameStateManager.Instance.State == ReservoirGameState.Playing || GameStateManager.Instance.State == ReservoirGameState.Paused;
            float t = Time.unscaledTime;

            float thirstTarget = 0f;
            if (live && hydration != null && hydration.MaximumHydration > 0f)
            {
                float r = hydration.CurrentHydration / hydration.MaximumHydration;
                thirstTarget = Mathf.Clamp01(Mathf.InverseLerp(hydrationStart, 0f, r));
            }
            float hurtTarget = 0f;
            if (live && health != null && health.MaxHealth > 0 && !health.IsDead)
            {
                float r = (float)health.CurrentHealth / health.MaxHealth;
                hurtTarget = Mathf.Clamp01(Mathf.InverseLerp(healthStart, 0f, r));
            }
            thirstK = Mathf.MoveTowards(thirstK, thirstTarget, Time.unscaledDeltaTime * .8f);
            hurtK = Mathf.MoveTowards(hurtK, hurtTarget, Time.unscaledDeltaTime * 1.5f);
            hitPulse = Mathf.MoveTowards(hitPulse, 0f, Time.unscaledDeltaTime * 1.6f);

            // throb harder as it gets critical
            float thirstThrob = 1f + .25f * thirstK * Mathf.Sin(t * Mathf.Lerp(1.6f, 3.2f, thirstK));
            float hurtThrob = 1f + .3f * hurtK * Mathf.Max(0f, Mathf.Sin(t * Mathf.Lerp(3f, 6.5f, hurtK)));
            SetLayer(thirst, thirstColor, Mathf.Clamp01(thirstK * .8f * thirstThrob) * maxAlpha);
            SetLayer(hurt, hurtColor, Mathf.Clamp01(Mathf.Max(hurtK * hurtThrob, hitPulse)) * maxAlpha);
        }

        static void SetLayer(RawImage img, Color c, float a)
        {
            if (img == null) return;
            c.a = a; img.color = c;
            img.enabled = a > .002f;
        }
    }
}
