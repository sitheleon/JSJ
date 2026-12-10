using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Reservoir
{
    /// <summary>
    /// Always-on HUD strip for the items in the bag: one slot per item type with its count,
    /// and the number key that uses one (1 물병, 2 박카스 drink; 3 케미라이트 is cracked and thrown). No window, no pause.
    /// Vita500 (prototype scenes only) has no slot but can still be used through <see cref="Use"/>.
    /// The UI is built at runtime.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerInventory))]
    public sealed class ItemQuickbar : MonoBehaviour
    {
        public static readonly RecoveryItemType[] Order = { RecoveryItemType.WaterBottle, RecoveryItemType.Bacchus, RecoveryItemType.Chemlight };
        static readonly Key[] Keys = { Key.Digit1, Key.Digit2, Key.Digit3 };
        static readonly Key[] PadKeys = { Key.Numpad1, Key.Numpad2, Key.Numpad3 };
        public static int KeyFor(RecoveryItemType type) => System.Array.IndexOf(Order, type) + 1;

        const float SlotSize = 74f, Gap = 8f;
        // bottom left, above the 체력 / 수분 bars (subtitles own the bottom centre)
        static readonly Vector2 Origin = new Vector2(54f, 148f);
        static readonly string[] IconNames = { "water", "bacchus", "chemlight" };
        static readonly Color SlotBg = new Color(.02f, .03f, .03f, .55f);
        static readonly Color SlotFlash = new Color(.93f, .95f, .93f, .35f);
        static readonly Color Text = new Color(.93f, .95f, .93f, .92f);
        static readonly Color Dim = new Color(.93f, .95f, .93f, .3f);

        [SerializeField] private TMP_FontAsset font;

        PlayerInventory inventory;
        PlayerHealth health;
        ReservoirFirstPersonController movement;
        CombatHUD hud;
        GameObject root;
        Slot[] slots;

        sealed class Slot { public Image bg, icon; public TMP_Text key, label, count; public float flashUntil; }

        public bool Visible => root != null && root.activeSelf;
        public int CountShown(RecoveryItemType type) => slots != null && KeyFor(type) > 0 && int.TryParse(slots[KeyFor(type) - 1].count.text.TrimStart('×'), out int n) ? n : 0;

        void Awake()
        {
            inventory = GetComponent<PlayerInventory>();
            health = GetComponent<PlayerHealth>();
            movement = GetComponent<ReservoirFirstPersonController>();
        }

        void Start()
        {
            hud = FindAnyObjectByType<CombatHUD>(FindObjectsInactive.Include);
            if (font == null && hud != null)
            {
                var t = hud.GetComponentInChildren<TMP_Text>(true);
                if (t != null) font = t.font;
            }
            Build();
            Refresh();
        }

        void OnEnable() { if (inventory != null) inventory.Changed += Refresh; if (slots != null) Refresh(); }
        void OnDisable() { if (inventory != null) inventory.Changed -= Refresh; if (root != null) root.SetActive(false); }
        void OnDestroy() { if (root != null) Destroy(root); }

        bool Playing
        {
            get
            {
                var m = GameStateManager.Instance;
                return m == null || m.State == ReservoirGameState.Playing;
            }
        }

        bool CanUse
        {
            get
            {
                if (!Playing) return false;
                if (health != null && health.IsDead) return false;
                if (movement != null && (!movement.enabled || movement.IsDeathLocked)) return false;
                if (ExitKeypad.Current != null && ExitKeypad.Current.IsOpen) return false;
                if (IncidentLog.Current != null && IncidentLog.Current.IsOpen) return false;
                if (InventoryWindow.Current != null && InventoryWindow.Current.IsOpen) return false;
                return true;
            }
        }

        void Update()
        {
            if (root == null) return;
            bool show = Playing && (health == null || !health.IsDead);
            if (root.activeSelf != show) root.SetActive(show);

            var kb = Keyboard.current;
            if (kb != null && CanUse)
                for (int i = 0; i < Order.Length; i++)
                    if (kb[Keys[i]].wasPressedThisFrame || kb[PadKeys[i]].wasPressedThisFrame) Use(Order[i]);

            for (int i = 0; i < slots.Length; i++)
                slots[i].bg.color = Time.unscaledTime < slots[i].flashUntil ? SlotFlash : SlotBg;
        }

        /// <summary>Uses one item of this type (same as pressing its number key).</summary>
        public bool Use(RecoveryItemType type)
        {
            bool ok = inventory.TryUseType(type, out string result);
            if (hud != null) hud.ShowItemMessage(result, ok);
            if (ok && slots != null && KeyFor(type) > 0) slots[KeyFor(type) - 1].flashUntil = Time.unscaledTime + .25f;
            return ok;
        }

        void Refresh()
        {
            if (slots == null) return;
            for (int i = 0; i < Order.Length; i++)
            {
                int n = inventory.Count(Order[i]);
                var s = slots[i];
                s.count.text = "×" + n;
                s.key.color = s.count.color = n > 0 ? Text : Dim;
                s.label.color = n > 0 ? new Color(Text.r, Text.g, Text.b, .7f) : Dim;
                if (s.icon.sprite != null) s.icon.color = new Color(1f, 1f, 1f, n > 0 ? 1f : .28f);
                else { var ic = RecoveryItems.IconColor(Order[i]); s.icon.color = n > 0 ? ic : new Color(ic.r, ic.g, ic.b, .25f); }
            }
        }

        void Build()
        {
            root = new GameObject("ItemQuickbar", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 40;
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;

            // one square per item: a picture of the real thing, its number key and the count
            slots = new Slot[Order.Length];
            for (int i = 0; i < Order.Length; i++)
            {
                var s = new Slot();
                s.bg = NewImage("Slot" + (i + 1), root.transform, SlotBg);
                var r = s.bg.rectTransform; r.anchorMin = r.anchorMax = Vector2.zero; r.pivot = Vector2.zero;
                r.sizeDelta = new Vector2(SlotSize, SlotSize); r.anchoredPosition = Origin + new Vector2(i * (SlotSize + Gap), 0f);
                var edge = NewImage("Edge", s.bg.transform, new Color(.93f, .95f, .93f, .22f));
                var er = edge.rectTransform; er.anchorMin = new Vector2(0, 1); er.anchorMax = new Vector2(1, 1); er.pivot = new Vector2(.5f, 1); er.sizeDelta = new Vector2(0, 2); er.anchoredPosition = Vector2.zero;

                s.icon = NewImage("Icon", s.bg.transform, Color.white);
                var sprite = Resources.Load<Sprite>("HudIcons/" + IconNames[i]);
                var ir = s.icon.rectTransform; ir.anchorMin = ir.anchorMax = ir.pivot = new Vector2(.5f, .5f);
                if (sprite != null) { s.icon.sprite = sprite; s.icon.preserveAspect = true; ir.sizeDelta = new Vector2(64, 64); ir.anchoredPosition = new Vector2(2, 2); }
                else { ir.sizeDelta = new Vector2(12, 34); ir.anchoredPosition = Vector2.zero; }

                s.key = NewText("Key", s.bg.transform, (i + 1).ToString(), 16, TextAlignmentOptions.TopLeft, new Vector2(6, 26), new Vector2(20, 20));
                s.key.fontStyle = FontStyles.Bold;
                s.count = NewText("Count", s.bg.transform, "×0", 17, TextAlignmentOptions.BottomRight, new Vector2(SlotSize - 46, -24), new Vector2(42, 20));
                s.count.fontStyle = FontStyles.Bold;
                // the name sits under the square, small (the picture says most of it)
                s.label = NewText("Name", s.bg.transform, RecoveryItems.DisplayName(Order[i]), 13, TextAlignmentOptions.Center, new Vector2(-4, -44), new Vector2(SlotSize + 8, 18));
                s.label.gameObject.SetActive(false);
                slots[i] = s;
            }
        }

        Image NewImage(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>(); img.color = color; img.raycastTarget = false; return img;
        }

        TMP_Text NewText(string name, Transform parent, string text, float size, TextAlignmentOptions align, Vector2 pos, Vector2 box)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>(); if (font != null) t.font = font;
            t.text = text; t.fontSize = size; t.alignment = align; t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.NoWrap;
            var r = t.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0f, .5f); r.pivot = new Vector2(0f, .5f);
            r.sizeDelta = box; r.anchoredPosition = pos;
            return t;
        }
    }
}
