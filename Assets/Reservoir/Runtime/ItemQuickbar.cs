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

        const float SlotW = 212f, SlotH = 44f, Gap = 8f;
        // bottom left, just above the bodycam VITALS / H2O rows (subtitles own the bottom centre)
        static readonly Vector2 Origin = new Vector2(54f, 162f);
        static readonly Color SlotBg = new Color(.03f, .045f, .05f, .62f);
        static readonly Color SlotFlash = new Color(.2f, .42f, .34f, .85f);
        static readonly Color Text = new Color(.86f, .92f, .88f);
        static readonly Color Dim = new Color(.5f, .56f, .55f, .55f);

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
                var c = n > 0 ? Text : Dim;
                s.key.color = s.label.color = s.count.color = c;
                var ic = RecoveryItems.IconColor(Order[i]);
                s.icon.color = n > 0 ? ic : new Color(ic.r, ic.g, ic.b, .25f);
            }
        }

        void Build()
        {
            root = new GameObject("ItemQuickbar", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 40;
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;

            slots = new Slot[Order.Length];
            for (int i = 0; i < Order.Length; i++)
            {
                var s = new Slot();
                s.bg = NewImage("Slot" + (i + 1), root.transform, SlotBg);
                var r = s.bg.rectTransform; r.anchorMin = r.anchorMax = Vector2.zero; r.pivot = Vector2.zero;
                r.sizeDelta = new Vector2(SlotW, SlotH); r.anchoredPosition = Origin + new Vector2(i * (SlotW + Gap), 0f);

                s.key = NewText("Key", s.bg.transform, "[" + (i + 1) + "]", 20, TextAlignmentOptions.MidlineLeft, new Vector2(10, 0), new Vector2(40, SlotH));
                s.icon = NewImage("Icon", s.bg.transform, RecoveryItems.IconColor(Order[i]));
                var ir = s.icon.rectTransform; ir.anchorMin = ir.anchorMax = new Vector2(0f, .5f); ir.pivot = new Vector2(0f, .5f);
                ir.sizeDelta = new Vector2(10, 30); ir.anchoredPosition = new Vector2(44, 0);
                s.label = NewText("Name", s.bg.transform, RecoveryItems.DisplayName(Order[i]), 19, TextAlignmentOptions.MidlineLeft, new Vector2(62, 0), new Vector2(SlotW - 46 - 62 - 6, SlotH));
                s.label.enableAutoSizing = true; s.label.fontSizeMin = 14; s.label.fontSizeMax = 19; // "케미라이트" fits the box
                s.count = NewText("Count", s.bg.transform, "×0", 21, TextAlignmentOptions.MidlineRight, new Vector2(SlotW - 46, 0), new Vector2(38, SlotH));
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
