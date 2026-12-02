using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Reservoir
{
    /// <summary>
    /// The B3 emergency-exit keypad. [E] opens a 4-digit pad (number keys / numpad / mouse; Backspace, Enter, Esc).
    /// It only has power once the main pump is stopped. The right code starts the ExitSequence.
    /// The code itself is spray-painted on four pillars along the way (①–④).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ExitKeypad : MonoBehaviour, IPersistentInteractable
    {
        public MissionManager mission;
        public ExitSequence sequence;
        [Tooltip("Four digits. The pillar clues and the tests read it from here.")] public string code = "7392";
        public TMP_Text worldLabel;
        public AudioSource source;
        public AudioClip pressClip, acceptClip, rejectClip;

        public static ExitKeypad Current { get; private set; }
        public event Action<bool> CodeSubmitted;

        public bool IsOpen => root != null && root.activeSelf;
        public bool Unlocked { get; private set; }
        public string Entered => entered;

        public string Prompt =>
            Unlocked ? "" :
            mission != null && !mission.CanEscape ? "[E] 비밀번호 입력기  (전원 없음)" : "[E] 비밀번호 입력";
        public GameObject InteractionObject => gameObject;

        GameObject root; TMP_Text display, status; Image displayFrame;
        string entered = "";
        ReservoirFirstPersonController movement;
        static readonly Color Panel = new Color(.06f, .07f, .07f, .97f), KeyColor = new Color(.16f, .18f, .18f, 1f), KeyHot = new Color(.26f, .3f, .3f, 1f),
            Lcd = new Color(.03f, .08f, .05f, 1f), LcdText = new Color(.45f, 1f, .55f), Bad = new Color(1f, .3f, .22f), Good = new Color(.5f, 1f, .6f);

        void OnEnable() { Current = this; }
        void OnDisable() { if (IsOpen) SetOpen(false); if (Current == this) Current = null; }
        void OnDestroy() { if (root != null) Destroy(root); }

        public static bool CloseIfOpen()
        {
            if (Current == null || !Current.IsOpen) return false;
            Current.SetOpen(false); return true;
        }

        public bool TryInteract(PlayerHealth health, PlayerHydration hydration, out string result)
        {
            if (Unlocked) { result = "출입구가 열리는 중입니다. 버티십시오!"; return false; }
            if (mission != null && !mission.CanEscape) { result = "입력기에 전원이 들어오지 않는다. 메인 펌프를 먼저 정지해야 한다."; Beep(rejectClip); return false; }
            movement = health != null ? health.GetComponent<ReservoirFirstPersonController>() : FindAnyObjectByType<ReservoirFirstPersonController>();
            SetOpen(true);
            result = "비밀번호를 입력하십시오.";
            return true;
        }

        /// <summary>Submits a code directly (tests / automation). Returns whether it was accepted.</summary>
        public bool Submit(string value)
        {
            if (Unlocked || (mission != null && !mission.CanEscape)) return false;
            bool ok = value == code;
            CodeSubmitted?.Invoke(ok);
            if (ok)
            {
                Unlocked = true;
                Beep(acceptClip);
                if (worldLabel != null) { worldLabel.text = "해제\n" + code; worldLabel.color = Good; }
                if (sequence != null) sequence.Begin();
            }
            else Beep(rejectClip);
            return ok;
        }

        void Update()
        {
            if (!IsOpen) return;
            var gsm = GameStateManager.Instance;
            bool dead = movement != null && (movement.IsDeathLocked || movement.GetComponent<PlayerHealth>().IsDead);
            if (dead || (gsm != null && !gsm.mainMenu && gsm.State != ReservoirGameState.Playing)) { SetOpen(false, false); return; }
            var kb = Keyboard.current; if (kb == null) return;
            for (int d = 0; d <= 9; d++)
            {
                var k = kb[DigitKeys[d]]; var n = kb[(Key)((int)Key.Numpad0 + d)];
                if (k.wasPressedThisFrame || n.wasPressedThisFrame) Press(d.ToString());
            }
            if (kb.backspaceKey.wasPressedThisFrame) Press("<");
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Press("OK");
            if (gsm == null && kb.escapeKey.wasPressedThisFrame) SetOpen(false);
        }

        void Press(string k)
        {
            if (busy) return;
            if (k == "<") { if (entered.Length > 0) entered = entered.Substring(0, entered.Length - 1); Beep(pressClip); }
            else if (k == "C") { entered = ""; Beep(pressClip); }
            else if (k == "OK") { if (entered.Length == code.Length) StartCoroutine(Check()); else Beep(rejectClip); }
            else if (entered.Length < code.Length) { entered += k; Beep(pressClip); if (entered.Length == code.Length) StartCoroutine(Check()); }
            Refresh();
        }

        static readonly Key[] DigitKeys = { Key.Digit0, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
        bool busy;
        IEnumerator Check()
        {
            busy = true;
            yield return new WaitForSecondsRealtime(.25f);
            bool ok = Submit(entered);
            display.color = ok ? Good : Bad; displayFrame.color = ok ? Good : Bad;
            status.text = ok ? "잠금 해제 — 출입구 개방 시작" : "비밀번호가 틀렸습니다";
            status.color = ok ? Good : Bad;
            yield return new WaitForSecondsRealtime(ok ? .9f : .8f);
            busy = false;
            if (ok) SetOpen(false);
            else { entered = ""; Refresh(); }
        }

        void Beep(AudioClip c) { if (source != null && c != null) source.PlayOneShot(c); }

        public void SetOpen(bool open, bool recapture = true)
        {
            if (open && root == null) Build();
            if (root == null || IsOpen == open) return;
            root.SetActive(open);
            if (open) { entered = ""; busy = false; Refresh(); }
            if (movement == null) movement = FindAnyObjectByType<ReservoirFirstPersonController>();
            if (movement != null)
            {
                movement.UIBlocking = open;
                if (open) movement.SetCursorCaptured(false);
                else if (recapture && !movement.IsDeathLocked) movement.SetCursorCaptured(true);
            }
        }

        void Refresh()
        {
            if (display == null) return;
            var s = "";
            for (int i = 0; i < code.Length; i++) s += (i < entered.Length ? entered[i].ToString() : "_") + (i < code.Length - 1 ? " " : "");
            display.text = s; display.color = LcdText; displayFrame.color = new Color(.25f, .4f, .3f);
            status.text = "비상 출입구  ·  4자리 비밀번호"; status.color = new Color(.6f, .7f, .66f);
        }

        // ------------------------------------------------------------------ UI (built at runtime, like the inventory)

        void Build()
        {
            var hud = FindAnyObjectByType<CombatHUD>(FindObjectsInactive.Include);
            var sample = hud != null ? hud.GetComponentInChildren<TMP_Text>(true) : FindAnyObjectByType<TMP_Text>(FindObjectsInactive.Include);
            var font = sample != null ? sample.font : TMP_Settings.defaultFontAsset;

            root = new GameObject("ExitKeypadWindow", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 210;
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
            if (FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
                new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));

            Image Box(Transform parent, string n, Color c, Vector2 pos, Vector2 size)
            {
                var r = new GameObject(n, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false);
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f); r.anchoredPosition = pos; r.sizeDelta = size;
                var i = r.gameObject.AddComponent<Image>(); i.color = c; return i;
            }
            TMP_Text Label(Transform parent, string s, float size, Color c, Vector2 pos, Vector2 box)
            {
                var r = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false);
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f); r.anchoredPosition = pos; r.sizeDelta = box;
                var t = r.gameObject.AddComponent<TextMeshProUGUI>(); t.font = font; t.text = s; t.fontSize = size; t.color = c; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false; return t;
            }

            var back = Box(root.transform, "Backdrop", new Color(0, 0, 0, .5f), Vector2.zero, Vector2.zero);
            back.rectTransform.anchorMin = Vector2.zero; back.rectTransform.anchorMax = Vector2.one; back.rectTransform.sizeDelta = Vector2.zero;
            var frame = Box(root.transform, "Frame", new Color(.35f, .38f, .36f), Vector2.zero, new Vector2(424, 624));
            var panel = Box(frame.transform, "Panel", Panel, Vector2.zero, new Vector2(416, 616));
            Label(panel.transform, "EMERGENCY EXIT  ·  B3", 20, new Color(.75f, .8f, .78f), new Vector2(0, 278), new Vector2(380, 30)).fontStyle = FontStyles.Bold;
            displayFrame = Box(panel.transform, "LcdFrame", new Color(.25f, .4f, .3f), new Vector2(0, 205), new Vector2(344, 92));
            Box(displayFrame.transform, "Lcd", Lcd, Vector2.zero, new Vector2(336, 84));
            display = Label(displayFrame.transform, "_ _ _ _", 56, LcdText, Vector2.zero, new Vector2(330, 84));
            display.characterSpacing = 8;
            status = Label(panel.transform, "", 18, Color.white, new Vector2(0, 142), new Vector2(380, 28));

            string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "C", "0", "<" };
            for (int i = 0; i < keys.Length; i++)
            {
                string k = keys[i];
                var pos = new Vector2(-112 + (i % 3) * 112, 72 - (i / 3) * 84);
                var b = Box(panel.transform, "Key" + k, KeyColor, pos, new Vector2(100, 74));
                var btn = b.gameObject.AddComponent<Button>();
                var cb = btn.colors; cb.normalColor = KeyColor; cb.highlightedColor = KeyHot; cb.pressedColor = new Color(.4f, .46f, .44f); cb.selectedColor = KeyColor; btn.colors = cb;
                btn.onClick.AddListener(() => Press(k));
                Label(b.transform, k == "<" ? "←" : k, 34, new Color(.9f, .93f, .9f), Vector2.zero, new Vector2(100, 74)).fontStyle = FontStyles.Bold;
            }
            var ok = Box(panel.transform, "KeyOK", new Color(.12f, .3f, .18f), new Vector2(0, -256), new Vector2(324, 50));
            var okBtn = ok.gameObject.AddComponent<Button>(); okBtn.onClick.AddListener(() => Press("OK"));
            Label(ok.transform, "확인  (Enter)", 24, Good, Vector2.zero, new Vector2(324, 50));
            Label(panel.transform, "Esc  닫기", 15, new Color(.5f, .56f, .54f), new Vector2(150, -294), new Vector2(120, 20));
            root.SetActive(false);
        }
    }
}
