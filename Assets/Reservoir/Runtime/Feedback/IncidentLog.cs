using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Reservoir
{
    /// <summary>
    /// 사건일지 — the officer's case notes. Entries unlock as the story zones fire (incident sites, floors, first
    /// sighting); a HUD line announces each new one. [J] opens / closes the log (the game pauses while it is open).
    /// Unlock state comes from the saved subtitle ids, so a loaded game shows the same log.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class IncidentLog : MonoBehaviour
    {
        public sealed class Entry
        {
            public string unlock, title, body;
            public Entry(string unlock, string title, string body) { this.unlock = unlock; this.title = title; this.body = body; }
        }

        public static readonly Entry[] Entries =
        {
            new Entry(null, "출동 — 단수 및 실종 신고",
                "관리사무소 신고. 아파트 한 동 전체 3일째 단수.\n같은 동 주민 실종 신고 4건. 마지막 목격 장소는 모두 지하.\n관리실 요청: 지하 급수시설부터 확인 바람. 단독 출동, 바디캠 녹화 중."),
            new Entry("incident1_0", "사건 1 — 지하 1층, 물 소리",
                "단수라면서 지하 곳곳에서 물 흐르는 소리가 난다. 바닥에 물이 고여 있다.\n물속에서는 걸음이 무거워지고, 이상하게 목이 빨리 탄다."),
            new Entry("incident2_0", "사건 2 — 물 위를 걷는 사람",
                "주민 목격 진술: \"물 위를 아주 빠르게 지나다니는 사람을 봤다.\"\n현장에서 손전등 발견 — 실종자 소지품으로 추정."),
            new Entry("enemy", "목격 — 젖은 사람 형체",
                "사람의 형체. 말이 통하지 않고 곧장 달려든다.\n물에 들어가면 훨씬 빨라진다. 가능하면 물 밖에서 상대할 것."),
            new Entry("incident3_0", "사건 3 — 오염된 물",
                "단수 문제는 이미 해결되어 있었다. 그런데 물 색이 탁하고 냄새가 난다.\n주민들이 이 물을 마신 건가? 실종과 관계가 있을 수 있다."),
            new Entry("incident4_0", "사건 4 — 임시 저류실의 시신",
                "신원 미상 시신 1구. 입에서 물이 계속 흘러나온다.\n사람인지 아닌지 판단 불가. 원인은 물로 추정 — 급수를 끊어야 한다."),
            new Entry("b2_arrive_0", "지하 2층 — 급수 제어실",
                "제어실 확인. 밸브 2개를 잠근 뒤 메인 펌프를 정지하면\n오염수 공급을 막을 수 있다. 주변에 놈들이 많다."),
            new Entry("b3_arrive_0", "지하 3층 — 기둥 홀",
                "기둥 뒤에 무언가가 숨어 있다. 홀 끝에 비상 출입구.\n출입구는 비밀번호로 잠겨 있다. 기둥에 빨간 스프레이로 숫자가 적혀 있다."),
        };

        public static IncidentLog Current { get; private set; }
        public bool IsOpen => root != null && root.activeSelf;
        public int UnlockedCount { get; private set; }

        readonly HashSet<int> unlocked = new HashSet<int>();
        StorySubtitles subtitles; CombatHUD hud; ReservoirFirstPersonController movement;
        GameObject root; TMP_Text body, footer;
        float nextPoll, armedAt; float previousTimeScale = 1f;
        AudioSource paper;

        public static void Attach(GameObject player)
        {
            if (player == null || player.GetComponent<IncidentLog>() != null) return;
            player.AddComponent<IncidentLog>();
        }

        public static bool CloseIfOpen()
        {
            if (Current == null || !Current.IsOpen) return false;
            Current.SetOpen(false); return true;
        }

        void OnEnable() => Current = this;
        void OnDisable() { if (IsOpen) SetOpen(false); if (Current == this) Current = null; }
        void OnDestroy() { if (root != null) Destroy(root); }

        void Start()
        {
            movement = GetComponent<ReservoirFirstPersonController>();
            subtitles = FindAnyObjectByType<StorySubtitles>(FindObjectsInactive.Include);
            hud = FindAnyObjectByType<CombatHUD>(FindObjectsInactive.Include);
            paper = gameObject.AddComponent<AudioSource>(); paper.playOnAwake = false; paper.spatialBlend = 0f;
            armedAt = Time.unscaledTime + 3f;   // entries restored from a save do not announce themselves
        }

        bool IsUnlocked(int i) => Entries[i].unlock == null || (subtitles != null && subtitles.HasSpoken(Entries[i].unlock));

        void Update()
        {
            if (Time.unscaledTime >= nextPoll)
            {
                nextPoll = Time.unscaledTime + .4f;
                for (int i = 0; i < Entries.Length; i++)
                {
                    if (unlocked.Contains(i) || !IsUnlocked(i)) continue;
                    unlocked.Add(i);
                    if (Time.unscaledTime >= armedAt && hud != null) hud.ShowItemMessage("사건일지 갱신: " + Entries[i].title + "  —  [J] 사건일지", true);
                }
                UnlockedCount = unlocked.Count;
                if (IsOpen) Refresh();
            }

            var kb = Keyboard.current; if (kb == null) return;
            var gsm = GameStateManager.Instance;
            bool playing = gsm == null || gsm.mainMenu || gsm.State == ReservoirGameState.Playing;
            if (IsOpen)
            {
                if (kb.jKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame || (gsm == null && kb.escapeKey.wasPressedThisFrame)) SetOpen(false);
                else if (gsm != null && !gsm.mainMenu && gsm.State != ReservoirGameState.Playing && gsm.State != ReservoirGameState.Paused) SetOpen(false, false);
                return;
            }
            if (!playing || movement == null || !movement.InputCaptured || movement.IsDeathLocked || movement.UIBlocking) return;
            if (kb.jKey.wasPressedThisFrame) SetOpen(true);
        }

        public void SetOpen(bool open, bool recapture = true)
        {
            if (open && root == null) Build();
            if (root == null || IsOpen == open) return;
            root.SetActive(open);
            if (open) { Refresh(); previousTimeScale = Time.timeScale; Time.timeScale = 0f; }
            else Time.timeScale = previousTimeScale <= 0f ? 1f : previousTimeScale;
            if (movement != null)
            {
                movement.UIBlocking = open;
                if (open) movement.SetCursorCaptured(false);
                else if (recapture && !movement.IsDeathLocked) movement.SetCursorCaptured(true);
            }
        }

        void Refresh()
        {
            if (body == null) return;
            var sb = new System.Text.StringBuilder();
            int n = 0;
            for (int i = 0; i < Entries.Length; i++)
            {
                bool open = IsUnlocked(i);
                n += open ? 1 : 0;
                if (open)
                    sb.Append("<color=#E8D9A8><b>").Append(i == 0 ? "■ " : $"■ {i:00}  ").Append(Entries[i].title).Append("</b></color>\n")
                      .Append("<color=#C9C4B6>").Append(Entries[i].body).Append("</color>\n\n");
                else
                    sb.Append("<color=#5E5A52>□ ").Append($"{i:00}  ").Append("—  아직 확인되지 않은 기록").Append("</color>\n\n");
            }
            body.text = sb.ToString();
            footer.text = $"기록 {n} / {Entries.Length}        [J] · [Tab] · [Esc]  닫기";
        }

        void Build()
        {
            var sample = hud != null ? hud.GetComponentInChildren<TMP_Text>(true) : FindAnyObjectByType<TMP_Text>(FindObjectsInactive.Include);
            var font = sample != null ? sample.font : TMP_Settings.defaultFontAsset;
            root = new GameObject("IncidentLogWindow", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 220;
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;

            Image Box(Transform parent, string n, Color c, Vector2 pos, Vector2 size)
            {
                var r = new GameObject(n, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false);
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f); r.anchoredPosition = pos; r.sizeDelta = size;
                var i = r.gameObject.AddComponent<Image>(); i.color = c; i.raycastTarget = false; return i;
            }
            TMP_Text Label(Transform parent, string s, float size, Color c, Vector2 pos, Vector2 box, TextAlignmentOptions align)
            {
                var r = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false);
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f); r.anchoredPosition = pos; r.sizeDelta = box;
                var t = r.gameObject.AddComponent<TextMeshProUGUI>(); t.font = font; t.text = s; t.fontSize = size; t.color = c; t.alignment = align; t.raycastTarget = false; t.richText = true; return t;
            }
            var back = Box(root.transform, "Backdrop", new Color(0, 0, 0, .72f), Vector2.zero, Vector2.zero);
            back.rectTransform.anchorMin = Vector2.zero; back.rectTransform.anchorMax = Vector2.one;
            var frame = Box(root.transform, "Frame", new Color(.32f, .29f, .22f), Vector2.zero, new Vector2(1128, 868));
            var panel = Box(frame.transform, "Panel", new Color(.075f, .072f, .062f, .99f), Vector2.zero, new Vector2(1120, 860));
            Label(panel.transform, "사건일지", 40, new Color(.93f, .86f, .64f), new Vector2(-330, 382), new Vector2(400, 56), TextAlignmentOptions.Left).fontStyle = FontStyles.Bold;
            Label(panel.transform, "출동 기록  ·  지하 급수시설  ·  바디캠 연동", 18, new Color(.6f, .57f, .5f), new Vector2(230, 382), new Vector2(560, 40), TextAlignmentOptions.Right);
            Box(panel.transform, "Rule", new Color(.5f, .45f, .33f, .7f), new Vector2(0, 348), new Vector2(1040, 2));
            body = Label(panel.transform, "", 21, Color.white, new Vector2(0, -22), new Vector2(1030, 700), TextAlignmentOptions.TopLeft);
            body.lineSpacing = 6; body.enableAutoSizing = true; body.fontSizeMin = 14; body.fontSizeMax = 21;
            footer = Label(panel.transform, "", 17, new Color(.55f, .52f, .46f), new Vector2(0, -398), new Vector2(1040, 30), TextAlignmentOptions.Right);
            root.SetActive(false);
        }
    }
}
