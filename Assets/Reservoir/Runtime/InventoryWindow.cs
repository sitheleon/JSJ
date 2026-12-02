using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Reservoir
{
    /// <summary>
    /// Item window. Tab / I toggles it, mouse hover or arrow keys select a slot,
    /// left click / Enter / E uses the item, 1–8 select a slot directly, Esc or Tab closes.
    /// The UI is built at runtime so no scene or prefab edits are required.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerInventory))]
    public sealed class InventoryWindow : MonoBehaviour
    {
        private const int Columns = 4;
        private const float SlotSize = 132f, SlotGap = 14f, Pad = 36f;

        private static readonly Color Backdrop = new Color(0f, 0f, 0f, .55f);
        private static readonly Color PanelColor = new Color(.045f, .065f, .075f, .97f);
        private static readonly Color BorderColor = new Color(.32f, .45f, .44f, .9f);
        private static readonly Color SlotColor = new Color(.09f, .125f, .14f, 1f);
        private static readonly Color SlotSelected = new Color(.19f, .3f, .3f, 1f);
        private static readonly Color Primary = new Color(.86f, .92f, .88f);
        private static readonly Color Secondary = new Color(.55f, .64f, .63f);
        private static readonly Color Accent = new Color(.66f, .81f, .79f);
        private static readonly Color Good = new Color(.55f, .95f, .72f);
        private static readonly Color Bad = new Color(1f, .7f, .35f);

        public static InventoryWindow Current { get; private set; }

        [SerializeField] private TMP_FontAsset font;

        private PlayerInventory inventory;
        private ReservoirFirstPersonController movement;
        private PlayerHealth health;
        private GameObject root;
        private Slot[] slots;
        private TMP_Text capacityText, nameText, effectText, descriptionText, feedbackText;
        private int selected;
        private float feedbackEndsAt;

        public bool IsOpen => root != null && root.activeSelf;
        public int Selected => selected;

        private sealed class Slot
        {
            public RectTransform rect;
            public Image background, border, icon, cap, band;
            public TMP_Text name, count;
        }

        /// <summary>Adds an inventory + window to the player if it has none.</summary>
        public static InventoryWindow Attach(GameObject player)
        {
            if (player == null) return null;
            if (player.GetComponent<PlayerInventory>() == null) player.AddComponent<PlayerInventory>();
            var window = player.GetComponent<InventoryWindow>();
            return window != null ? window : player.AddComponent<InventoryWindow>();
        }

        /// <summary>Closes the open window. Returns true if something was closed (consumes Esc).</summary>
        public static bool CloseIfOpen()
        {
            if (Current == null || !Current.IsOpen) return false;
            Current.SetOpen(false);
            return true;
        }

        private void Awake()
        {
            inventory = GetComponent<PlayerInventory>();
            movement = GetComponent<ReservoirFirstPersonController>();
            health = GetComponent<PlayerHealth>();
            Build();
            root.SetActive(false);
        }

        private void OnEnable()
        {
            Current = this;
            inventory.Changed += Refresh;
        }

        private void OnDisable()
        {
            inventory.Changed -= Refresh;
            if (IsOpen) SetOpen(false);
            if (Current == this) Current = null;
        }

        private void OnDestroy()
        {
            if (root != null) Destroy(root);
        }

        private bool GameplayActive
        {
            get
            {
                if (health != null && health.IsDead) return false;
                if (movement != null && (!movement.enabled || movement.IsDeathLocked)) return false;
                var manager = GameStateManager.Instance;
                return manager == null || manager.mainMenu || manager.State == ReservoirGameState.Playing;
            }
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (IsOpen && !GameplayActive)
            {
                SetOpen(false, recapture: false);
                return;
            }
            if (keyboard == null) return;

            bool toggle = keyboard.tabKey.wasPressedThisFrame || keyboard.iKey.wasPressedThisFrame;
            if (!IsOpen)
            {
                // Only open from normal play (cursor captured), not from a released cursor.
                if (toggle && GameplayActive && (movement == null || movement.InputCaptured)) SetOpen(true);
                return;
            }

            if (toggle || (GameStateManager.Instance == null && keyboard.escapeKey.wasPressedThisFrame))
            {
                SetOpen(false);
                return;
            }

            HandleKeyboard(keyboard);
            HandleMouse(Mouse.current);
            if (feedbackText.gameObject.activeSelf && Time.unscaledTime >= feedbackEndsAt)
                feedbackText.gameObject.SetActive(false);
        }

        private void HandleKeyboard(Keyboard keyboard)
        {
            int move = 0;
            if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame) move = 1;
            if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame) move = -1;
            if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame) move = Columns;
            if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame) move = -Columns;
            if (move != 0) Select((selected + move + slots.Length) % slots.Length);

            Key[] digits = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8 };
            for (int i = 0; i < Mathf.Min(digits.Length, slots.Length); i++)
                if (keyboard[digits[i]].wasPressedThisFrame) Select(i);

            if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame ||
                keyboard.eKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)
                UseSelected();
        }

        private void HandleMouse(Mouse mouse)
        {
            if (mouse == null) return;
            Vector2 point = mouse.position.ReadValue();
            for (int i = 0; i < slots.Length; i++)
            {
                if (!RectTransformUtility.RectangleContainsScreenPoint(slots[i].rect, point, null)) continue;
                if (mouse.delta.ReadValue().sqrMagnitude > 0f && i != selected) Select(i);
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    Select(i);
                    UseSelected();
                }
                break;
            }
        }

        public void SetOpen(bool open, bool recapture = true)
        {
            if (root == null || IsOpen == open) return;
            root.SetActive(open);
            if (open)
            {
                Current = this;
                feedbackText.gameObject.SetActive(false);
                Refresh();
                if (movement != null)
                {
                    movement.UIBlocking = true;
                    movement.SetCursorCaptured(false);
                }
            }
            else if (movement != null)
            {
                movement.UIBlocking = false;
                if (recapture && GameplayActive) movement.SetCursorCaptured(true);
            }
        }

        public bool UseSelected()
        {
            if (inventory.GetSlot(selected) == null) return false;
            bool success = inventory.TryUse(selected, out string result);
            ShowFeedback(result, success);
            var hud = FindAnyObjectByType<CombatHUD>();
            if (hud != null) hud.ShowItemMessage(result, success);
            return success;
        }

        private void Select(int index)
        {
            selected = Mathf.Clamp(index, 0, slots.Length - 1);
            Refresh();
        }

        private void ShowFeedback(string message, bool success)
        {
            feedbackText.text = message;
            feedbackText.color = success ? Good : Bad;
            feedbackText.gameObject.SetActive(true);
            feedbackEndsAt = Time.unscaledTime + 2f;
        }

        private void Refresh()
        {
            if (slots == null) return;
            int used = inventory.Slots.Count;
            capacityText.text = $"{used} / {inventory.SlotCount}";
            for (int i = 0; i < slots.Length; i++)
            {
                var view = slots[i];
                var stack = inventory.GetSlot(i);
                bool isSelected = i == selected;
                view.background.color = isSelected ? SlotSelected : SlotColor;
                view.border.color = isSelected ? Accent : new Color(BorderColor.r, BorderColor.g, BorderColor.b, .35f);
                bool filled = stack != null;
                view.icon.gameObject.SetActive(filled);
                view.name.text = filled ? RecoveryItems.DisplayName(stack.type) : "";
                view.count.text = filled && stack.count > 1 ? $"x{stack.count}" : "";
                if (!filled) continue;
                Color c = RecoveryItems.IconColor(stack.type);
                view.icon.color = c;
                view.cap.color = stack.type == RecoveryItemType.WaterBottle ? new Color(.15f, .4f, .85f) : new Color(.85f, .8f, .55f);
                view.band.color = stack.type == RecoveryItemType.WaterBottle ? new Color(1f, 1f, 1f, .75f) : new Color(1f, .93f, .45f, .9f);
            }

            var current = inventory.GetSlot(selected);
            if (current == null)
            {
                nameText.text = used == 0 ? "비어 있음" : "빈 슬롯";
                effectText.text = "";
                descriptionText.text = used == 0 ? "회복 아이템을 주우면 이곳에 보관됩니다." : "";
            }
            else
            {
                nameText.text = RecoveryItems.DisplayName(current.type) + $"  <color=#8CA3A1><size=70%>x{current.count}</size></color>";
                effectText.text = RecoveryItems.Effect(current.type, current.amount);
                effectText.color = current.type == RecoveryItemType.WaterBottle ? new Color(.45f, .78f, 1f) : Good;
                descriptionText.text = RecoveryItems.Description(current.type);
            }
        }

        // ---------------------------------------------------------------- UI construction

        private void Build()
        {
            if (font == null)
            {
                var hud = FindAnyObjectByType<CombatHUD>(FindObjectsInactive.Include);
                var sample = hud != null ? hud.GetComponentInChildren<TMP_Text>(true) : FindAnyObjectByType<TMP_Text>(FindObjectsInactive.Include);
                font = sample != null ? sample.font : TMP_Settings.defaultFontAsset;
            }

            root = new GameObject("InventoryWindow", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;

            Stretch(Img(root.transform, "Backdrop", Backdrop).rectTransform);

            int rows = Mathf.CeilToInt(inventory.SlotCount / (float)Columns);
            float gridW = Columns * SlotSize + (Columns - 1) * SlotGap;
            float gridH = rows * SlotSize + (rows - 1) * SlotGap;
            float width = gridW + Pad * 2f;
            float height = 96f + gridH + 24f + 150f + 56f;

            var border = Img(root.transform, "Border", BorderColor).rectTransform;
            Center(border, new Vector2(width + 4f, height + 4f));
            var panel = Img(border, "Panel", PanelColor).rectTransform;
            Center(panel, new Vector2(width, height));

            Text(panel, "Title", "INVENTORY", new Vector2(Pad, -28f), new Vector2(400, 40), 30, Primary, TextAlignmentOptions.TopLeft).fontStyle = FontStyles.Bold;
            Text(panel, "Subtitle", "아이템", new Vector2(Pad + 178f, -36f), new Vector2(200, 30), 20, Secondary, TextAlignmentOptions.TopLeft);
            capacityText = Text(panel, "Capacity", "", new Vector2(width - Pad - 200f, -34f), new Vector2(200, 30), 20, Secondary, TextAlignmentOptions.TopRight);
            var rule = Img(panel, "Rule", new Color(BorderColor.r, BorderColor.g, BorderColor.b, .4f)).rectTransform;
            TopLeft(rule, new Vector2(Pad, -80f), new Vector2(gridW, 2f));

            slots = new Slot[inventory.SlotCount];
            for (int i = 0; i < slots.Length; i++)
            {
                float x = Pad + (i % Columns) * (SlotSize + SlotGap);
                float y = -96f - (i / Columns) * (SlotSize + SlotGap);
                slots[i] = BuildSlot(panel, i, new Vector2(x, y));
            }

            float detailY = -96f - gridH - 24f;
            var detail = Img(panel, "Detail", new Color(.07f, .1f, .115f, 1f)).rectTransform;
            TopLeft(detail, new Vector2(Pad, detailY), new Vector2(gridW, 136f));
            nameText = Text(detail, "Name", "", new Vector2(20, -14), new Vector2(gridW - 260, 40), 28, Primary, TextAlignmentOptions.TopLeft);
            nameText.fontStyle = FontStyles.Bold;
            effectText = Text(detail, "Effect", "", new Vector2(gridW - 240, -18), new Vector2(220, 34), 24, Good, TextAlignmentOptions.TopRight);
            descriptionText = Text(detail, "Description", "", new Vector2(20, -60), new Vector2(gridW - 40, 60), 20, Secondary, TextAlignmentOptions.TopLeft);
            feedbackText = Text(detail, "Feedback", "", new Vector2(20, -100), new Vector2(gridW - 40, 30), 19, Good, TextAlignmentOptions.TopRight);
            feedbackText.gameObject.SetActive(false);

            Text(panel, "Hint", "클릭 / Enter  사용     1–8 · 방향키  선택     Tab · Esc  닫기",
                new Vector2(Pad, -height + 46f), new Vector2(gridW, 30), 17, Secondary, TextAlignmentOptions.Center);
        }

        private Slot BuildSlot(RectTransform parent, int index, Vector2 position)
        {
            var slot = new Slot();
            slot.border = Img(parent, $"Slot{index + 1}", BorderColor);
            slot.rect = slot.border.rectTransform;
            TopLeft(slot.rect, position, new Vector2(SlotSize, SlotSize));
            slot.background = Img(slot.rect, "Background", SlotColor);
            Center(slot.background.rectTransform, new Vector2(SlotSize - 4f, SlotSize - 4f));

            // Simple bottle icon: body + cap + label band.
            slot.icon = Img(slot.background.rectTransform, "Icon", Color.white);
            var body = slot.icon.rectTransform;
            body.anchorMin = body.anchorMax = new Vector2(.5f, .5f);
            body.sizeDelta = new Vector2(34f, 56f);
            body.anchoredPosition = new Vector2(0f, 6f);
            slot.cap = Img(body, "Cap", Color.white);
            var cap = slot.cap.rectTransform;
            cap.anchorMin = cap.anchorMax = new Vector2(.5f, 1f);
            cap.sizeDelta = new Vector2(18f, 12f);
            cap.anchoredPosition = new Vector2(0f, 6f);
            slot.band = Img(body, "Label", Color.white);
            var band = slot.band.rectTransform;
            band.anchorMin = band.anchorMax = new Vector2(.5f, .5f);
            band.sizeDelta = new Vector2(34f, 14f);
            band.anchoredPosition = new Vector2(0f, -4f);

            Text(slot.background.rectTransform, "Key", (index + 1).ToString(), new Vector2(8, -6), new Vector2(30, 22), 15, Secondary, TextAlignmentOptions.TopLeft);
            slot.count = Text(slot.background.rectTransform, "Count", "", new Vector2(SlotSize - 64f, -6), new Vector2(52, 24), 18, Primary, TextAlignmentOptions.TopRight);
            slot.name = Text(slot.background.rectTransform, "Name", "", new Vector2(4, -SlotSize + 32f), new Vector2(SlotSize - 12f, 24), 16, Primary, TextAlignmentOptions.Center);
            return slot;
        }

        private static Image Img(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private TMP_Text Text(Transform parent, string name, string value, Vector2 position, Vector2 size,
            float fontSize, Color color, TextAlignmentOptions alignment)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TopLeft((RectTransform)go.transform, position, size);
            var text = go.GetComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.text = value;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.richText = true;
            text.overflowMode = TextOverflowModes.Ellipsis;
            return text;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void Center(RectTransform rect, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = Vector2.zero;
        }

        private static void TopLeft(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }
    }
}
