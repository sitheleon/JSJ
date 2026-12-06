using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Reservoir
{
    /// <summary>
    /// 사건일지 — the officer's case notes. Entries unlock when the case note at each site is picked up ([E], <see cref="CaseNote"/>;
    /// the sighting entry unlocks on first contact); a HUD line announces each new one. [J] opens / closes the log (the game pauses while it is open).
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
            new Entry("note_incident1", "사건노트 1 — 단수와 실종",
                "최근 들어 동일한 세대에서 단수 신고가 반복적으로 접수되고 있다. 급수 시설을 확인한 결과, 현재까지 특별한 이상은 발견되지 않았다. 물이 나오지 않는 현상도 일정 시간이 지나면 자연스럽게 정상화되고 있어 정확한 원인을 파악하기 어려운 상황이다.\n그런데 이상한 점이 있다. 단수 신고가 접수되기 시작한 시점부터 몇몇 주민들이 하나둘씩 사라지고 있다. 단순한 우연이라고 보기에는 실종되는 주민들의 수가 점점 늘어나고 있다.\n도대체 물 공급에 무슨 문제가 있는 걸까? 주민들의 실종과도 관련이 있는 걸까?"),
            new Entry("note_incident2", "사건노트 2 — 물 위의 무언가",
                "지하 저수조를 확인하던 중 물 위로 무언가 지나가는 것을 목격했다. 처음에는 사람인 줄 알았다. 실종된 주민 중 한 명일지도 모른다는 생각에 뒤쫓아가 보았지만, 움직임이 이상하다.\n분명 물 위를 걷고 있었는데 발소리가 너무 빠르다. 사람이 내는 소리라고 보기 어려울 정도였다. 그런데 물 밖으로 나오자 움직임이 눈에 띄게 느려졌다.\n물속에서만 빨라지는 건가? 아직 정확히 확인하지 못했다. 저것이 정말 실종된 주민들인지, 아니면 전혀 <color=#E0574A>다른 무언가인지..</color>"),
            new Entry("enemy", "목격 — 젖은 사람 형체",
                "사람의 형체. 말이 통하지 않고 곧장 달려든다.\n물에 들어가면 훨씬 빨라진다. 가능하면 물 밖에서 상대할 것."),
            new Entry("note_incident3", "사건노트 3 — 오염된 물",
                "확인 결과, 단수 문제 자체는 해결된 것으로 보인다. 급수 시설도 정상적으로 작동하고 있다. 하지만 이상한 점을 발견했다.\n저수조의 물 색깔이 평소와 다르다. 바닥에는 정체를 알 수 없는 침전물이 쌓여 있고, 물에서는 심한 악취가 난다. 급수 시설이 정상적으로 작동한다는 건 오히려 더 큰 문제다. 오염된 물이 이미 각 세대로 공급되고 있었을 가능성이 있다.\n지하에서 발견한 그것들... 정말 실종된 주민들이 맞는 걸까? 혹시 오염된 물을 마신 사람들이 저렇게 변한 건 아닐까.\n더 이상 여기에 머물러서는 안 된다. <color=#E0574A>급수 시설을 차단해야 한다.</color>"),
            new Entry("note_b3_arrive", "사건노트 4 — 마지막 기록",
                "혹시 이 기록을 발견했다면 아직 늦지 않았을지도 모른다.\n탈출문 비밀번호는 <color=#E0574A><b>7392</b></color>.\n저것들이 밖으로 나가게 해서는 절대 안 된다. 급수 시설을 차단했다면 이제 남은 건 탈출뿐이다.\n문이 열리면 반드시 1분 안에 빠져나가야 한다. 시간이 지나면 문은 자동으로 다시 닫힌다. 한 번 닫히면 다시 열 수 없을지도 모른다.\n무슨 일이 있어도 저것들을 밖으로 내보내서는 안 된다. 부디... 늦지 않기를."),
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
