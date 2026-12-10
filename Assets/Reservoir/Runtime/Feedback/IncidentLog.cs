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
    /// <para>2026-12-09 layout (read at a glance instead of a wall of text):</para>
    /// <list type="bullet">
    /// <item>top: the case as a timeline of nodes (출동 → … → 마지막 기록), locked ones as "?", new ones flagged NEW;</item>
    /// <item>middle: the selected record as 분류 / 장소 chips, 3–4 one-line key points and one highlighted 단서;</item>
    /// <item>right: the picked-up page itself (the note's own texture); [Space] or a click shows it full size;</item>
    /// <item>bottom: every 단서 found so far, in order.</item>
    /// </list>
    /// ←/→ (A/D), 1–6 or a click on a node selects; [J] / [Tab] / [Esc] closes.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class IncidentLog : MonoBehaviour
    {
        public sealed class Entry
        {
            public readonly string unlock, title, node, mark, kind, place, clue, lockedHint;
            public readonly string[] points;
            public readonly bool critical;
            public Entry(string unlock, string title, string node, string mark, string kind, string place, string[] points, string clue, bool critical, string lockedHint)
            {
                this.unlock = unlock; this.title = title; this.node = node; this.mark = mark; this.kind = kind; this.place = place;
                this.points = points; this.clue = clue; this.critical = critical; this.lockedHint = lockedHint;
            }
        }

        const string Red = "#E0574A";

        public static readonly Entry[] Entries =
        {
            new Entry(null, "출동 — 단수 및 실종 신고", "출동", "출", "무전 지령", "아파트 지하 급수시설",
                new[] { "아파트 한 동 전체 <b>3일째 단수</b>", "같은 동 주민 <b>4명 실종</b> — 마지막 목격 장소는 모두 지하", "단독 출동 · 바디캠 녹화 중" },
                "지하 급수시설부터 확인할 것", false, ""),
            new Entry("note_incident1", "사건노트 1 — 단수와 실종", "단수·실종", "1", "현장 노트", "지하 1층",
                new[] { "같은 세대에서 단수 신고가 반복된다", "급수시설 점검: <b>이상 없음</b> — 시간이 지나면 저절로 정상화", "단수가 시작된 무렵부터 <b>주민이 하나둘 사라진다</b>" },
                "단수와 실종은 연결되어 있다?", false, "지하 1층 현장 바닥에 떨어져 있다"),
            new Entry("note_incident2", "사건노트 2 — 물 위의 무언가", "물 위의 형체", "2", "현장 노트", "지하 1층 · 저수조",
                new[] { "저수조 물 위로 <b>사람 형체</b>가 지나갔다", "발소리가 사람이라기엔 <b>너무 빠르다</b>", "물 밖으로 나오자 <b>눈에 띄게 느려졌다</b>" },
                "물속에서만 빨라진다", true, "지하 1층 현장 바닥에 떨어져 있다"),
            new Entry("enemy", "목격 — 젖은 사람 형체", "첫 접촉", "목", "바디캠 관찰", "첫 접촉 지점",
                new[] { "사람의 형체 — 말이 통하지 않는다", "보자마자 <b>곧장 달려든다</b>", "물에 들어가면 <b>훨씬 빨라진다</b>" },
                "가능하면 물 밖에서 상대할 것", true, "아직 마주치지 않았다"),
            new Entry("note_incident3", "사건노트 3 — 오염된 물", "오염된 물", "3", "현장 노트", "지하 1층",
                new[] { "단수 해결 · 급수시설 정상 작동 중", "물 색 변화 · 바닥 침전물 · <b>심한 악취</b>", "오염된 물이 이미 <b>각 세대로 공급</b>됐을 수 있다", "변한 것들 = 이 물을 마신 주민들?" },
                "급수 시설을 차단해야 한다", true, "지하 1층 현장 바닥에 떨어져 있다"),
            new Entry("note_b3_arrive", "사건노트 4 — 마지막 기록", "마지막 기록", "4", "현장 노트", "지하 3층 · 비상 출입구 앞",
                new[] { "급수를 차단했다면 남은 건 <b>탈출</b>뿐", "문이 열리면 <b>1분 안에</b> 나갈 것 — 자동으로 다시 닫힌다", "저것들을 <b>밖으로 내보내선 안 된다</b>" },
                "탈출문 비밀번호  7392", true, "지하 3층 어딘가에 떨어져 있다"),
        };

        public static IncidentLog Current { get; private set; }
        public bool IsOpen => root != null && root.activeSelf;
        public int UnlockedCount { get; private set; }
        /// <summary>Records unlocked but not opened yet (HUD badge next to [J]).</summary>
        public int UnreadCount { get { int n = 0; foreach (var i in unlocked) if (!seen.Contains(i)) n++; return n; } }
        public int Selected => selected;

        readonly HashSet<int> unlocked = new HashSet<int>(), seen = new HashSet<int>();
        readonly Dictionary<string, Texture> pages = new Dictionary<string, Texture>();
        StorySubtitles subtitles; CombatHUD hud; ReservoirFirstPersonController movement;
        float nextPoll, armedAt; float previousTimeScale = 1f;
        int selected = -1;

        // view
        GameObject root, zoom; TMP_FontAsset font;
        sealed class Node { public RectTransform rect; public Image dot, ring, link; public TMP_Text num, label, kind; public GameObject badge; }
        readonly List<Node> nodes = new List<Node>();
        TMP_Text title, footer, progress, clueHead, clueText, lockedText, pageCaption, cluesRow;
        RectTransform chips, points, clueBox, pageFrame;
        RawImage page, zoomImage;
        static Sprite circle, ringSprite;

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
            armedAt = Time.unscaledTime + 3f;   // entries restored from a save do not announce themselves
            // the page textures, cached now: a note is destroyed when it is picked up
            foreach (var note in FindObjectsByType<CaseNote>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var r = note.GetComponent<Renderer>();
                if (r != null && r.sharedMaterial != null && r.sharedMaterial.mainTexture != null) pages[note.UnlockKey] = r.sharedMaterial.mainTexture;
            }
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
                    else seen.Add(i);   // start of the level / restored from a save: not news
                }
                UnlockedCount = unlocked.Count;
                if (IsOpen) Refresh();
            }

            var kb = Keyboard.current; if (kb == null) return;
            var gsm = GameStateManager.Instance;
            bool playing = gsm == null || gsm.mainMenu || gsm.State == ReservoirGameState.Playing;
            if (IsOpen)
            {
                if (zoom != null && zoom.activeSelf)
                {
                    if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame
                        || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)) zoom.SetActive(false);
                    return;
                }
                if (kb.jKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame || (gsm == null && kb.escapeKey.wasPressedThisFrame)) { SetOpen(false); return; }
                if (gsm != null && !gsm.mainMenu && gsm.State != ReservoirGameState.Playing && gsm.State != ReservoirGameState.Paused) { SetOpen(false, false); return; }
                if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) Select(Mathf.Min(Entries.Length - 1, selected + 1));
                if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) Select(Mathf.Max(0, selected - 1));
                for (int i = 0; i < Entries.Length && i < 9; i++)
                    if (kb[Key.Digit1 + i].wasPressedThisFrame || kb[Key.Numpad1 + i].wasPressedThisFrame) Select(i);
                if ((kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) && PageFor(selected) != null) ShowZoom();
                var mouse = Mouse.current;
                if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                {
                    Vector2 m = mouse.position.ReadValue();
                    for (int i = 0; i < nodes.Count; i++)
                        if (RectTransformUtility.RectangleContainsScreenPoint(nodes[i].rect, m, null)) Select(i);
                    if (pageFrame.gameObject.activeSelf && RectTransformUtility.RectangleContainsScreenPoint(pageFrame, m, null)) ShowZoom();
                }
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
            if (zoom != null) zoom.SetActive(false);
            if (open)
            {
                // open on the newest unread record, else where the reader left off, else the latest one
                int newest = -1; for (int i = 0; i < Entries.Length; i++) if (IsUnlocked(i) && !seen.Contains(i)) newest = i;
                if (newest >= 0) selected = newest;
                else if (selected < 0) for (int i = 0; i < Entries.Length; i++) if (IsUnlocked(i)) selected = i;
                Select(Mathf.Max(0, selected));
                previousTimeScale = Time.timeScale; Time.timeScale = 0f;
            }
            else Time.timeScale = previousTimeScale <= 0f ? 1f : previousTimeScale;
            if (movement != null)
            {
                movement.UIBlocking = open;
                if (open) movement.SetCursorCaptured(false);
                else if (recapture && !movement.IsDeathLocked) movement.SetCursorCaptured(true);
            }
        }

        public void Select(int i)
        {
            if (i < 0 || i >= Entries.Length) return;
            selected = i;
            if (IsUnlocked(i)) seen.Add(i);
            Refresh();
        }

        Texture PageFor(int i) => i >= 0 && Entries[i].unlock != null && pages.TryGetValue(Entries[i].unlock, out var t) ? t : null;

        void ShowZoom()
        {
            var t = PageFor(selected); if (t == null || zoom == null) return;
            zoomImage.texture = t;
            float h = 1000f, w = h * t.width / Mathf.Max(1f, t.height);
            zoomImage.rectTransform.sizeDelta = new Vector2(w, h);
            zoom.SetActive(true);
        }

        // ------------------------------------------------------------------ refresh

        static readonly Color Gold = new Color(.93f, .84f, .6f), Ink = new Color(.86f, .83f, .76f), Dim = new Color(.42f, .4f, .36f),
            Faint = new Color(.25f, .24f, .21f), Hot = new Color(.88f, .34f, .29f), Panel = new Color(.075f, .072f, .062f, .99f);

        void Refresh()
        {
            if (root == null) return;
            int n = 0;
            for (int i = 0; i < Entries.Length; i++) if (IsUnlocked(i)) n++;
            progress.text = $"기록  <b>{n}</b> / {Entries.Length}";

            // timeline
            for (int i = 0; i < nodes.Count; i++)
            {
                var nd = nodes[i]; bool open = IsUnlocked(i), sel = i == selected, fresh = open && !seen.Contains(i);
                var e = Entries[i];
                nd.dot.color = open ? (e.critical ? Hot : Gold) : Faint;
                nd.ring.color = sel ? Color.white : new Color(1, 1, 1, 0);
                nd.rect.localScale = Vector3.one * (sel ? 1.18f : 1f);
                nd.num.text = open ? e.mark : "?";
                nd.num.color = open ? new Color(.08f, .07f, .06f) : Dim;
                nd.label.text = open ? e.node : "미확인";
                nd.label.color = sel ? Color.white : open ? Ink : Dim;
                nd.kind.text = e.kind; nd.kind.color = open ? Dim : Faint;
                nd.badge.SetActive(fresh);
                if (nd.link != null) nd.link.color = open && IsUnlocked(i - 1) ? new Color(.62f, .55f, .4f) : Faint;
            }

            // detail
            var s = Entries[Mathf.Clamp(selected, 0, Entries.Length - 1)];
            bool unlockedSel = IsUnlocked(selected);
            title.text = unlockedSel ? s.title : "미확인 기록";
            title.color = unlockedSel ? Gold : Dim;
            BuildChips(unlockedSel ? new[] { s.kind, s.place } : new[] { s.kind });
            for (int i = 0; i < points.childCount; i++)
            {
                var row = points.GetChild(i); bool on = unlockedSel && i < s.points.Length;
                row.gameObject.SetActive(on);
                if (on) row.GetComponentInChildren<TMP_Text>().text = s.points[i];
            }
            lockedText.gameObject.SetActive(!unlockedSel);
            lockedText.text = "아직 확인되지 않은 기록\n<size=70%><color=#8A8474>" + s.lockedHint + "</color></size>";
            clueBox.gameObject.SetActive(unlockedSel && !string.IsNullOrEmpty(s.clue));
            clueText.text = s.clue; clueText.color = s.critical ? new Color(1f, .62f, .55f) : Gold;
            clueBox.GetComponent<Image>().color = s.critical ? new Color(.35f, .08f, .06f, .55f) : new Color(.3f, .26f, .16f, .45f);
            clueBox.GetChild(0).GetComponent<Image>().color = s.critical ? Hot : Gold;
            clueText.fontSize = s.unlock == "note_b3_arrive" ? 40 : 30;

            var tex = unlockedSel ? PageFor(selected) : null;
            page.gameObject.SetActive(tex != null); pageFrame.gameObject.SetActive(tex != null);
            if (tex != null)
            {
                page.texture = tex;
                float h = 470f, w = h * tex.width / Mathf.Max(1f, tex.height);
                if (w > 430f) { w = 430f; h = w * tex.height / Mathf.Max(1f, tex.width); }
                page.rectTransform.sizeDelta = new Vector2(w, h);
                pageFrame.sizeDelta = new Vector2(w + 10, h + 10);
            }
            pageCaption.text = tex != null ? "원본 기록  ·  [Space] 크게 보기"
                : unlockedSel ? (s.unlock == null ? "무전 지령 — 원본 없음" : "바디캠 관찰 — 원본 없음") : "";

            // clues found so far
            var sb = new System.Text.StringBuilder("<color=#8A8474>확보한 단서</color>    ");
            bool any = false;
            for (int i = 0; i < Entries.Length; i++)
            {
                if (!IsUnlocked(i) || string.IsNullOrEmpty(Entries[i].clue) || Entries[i].unlock == null) continue;
                if (any) sb.Append("<color=#5E5A52>   →   </color>");
                sb.Append(Entries[i].critical ? $"<color={Red}>" : "<color=#E8D9A8>").Append(Entries[i].clue).Append("</color>");
                any = true;
            }
            if (!any) sb.Append("<color=#5E5A52>— 아직 없음</color>");
            cluesRow.text = sb.ToString();
            footer.text = "[←][→] · [1–6] · 클릭  기록 선택        [Space] 원본 보기        [J] · [Tab] · [Esc]  닫기";
        }

        void BuildChips(string[] texts)
        {
            for (int i = chips.childCount - 1; i >= 0; i--) Destroy(chips.GetChild(i).gameObject);
            float x = 0f;
            foreach (var t in texts)
            {
                if (string.IsNullOrEmpty(t)) continue;
                var bg = Box(chips, "Chip", new Color(.2f, .19f, .16f), Vector2.zero, Vector2.zero);
                var r = bg.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, .5f);
                var label = Label(r, t, 19, Ink, Vector2.zero, new Vector2(400, 34), TextAlignmentOptions.Center);
                float w = label.GetPreferredValues(t, 400, 34).x + 30f;
                r.sizeDelta = new Vector2(w, 34); r.anchoredPosition = new Vector2(x, 0);
                label.rectTransform.sizeDelta = new Vector2(w, 34);
                x += w + 10f;
            }
        }

        // ------------------------------------------------------------------ build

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
            var t = r.gameObject.AddComponent<TextMeshProUGUI>(); t.font = font; t.text = s; t.fontSize = size; t.color = c; t.alignment = align;
            t.raycastTarget = false; t.richText = true; return t;
        }

        static Sprite Disc(bool hollow)
        {
            const int s = 96; var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float c = (s - 1) * .5f, r = s * .5f - 1f;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float a = Mathf.Clamp01(r - d + .5f);
                    if (hollow) a *= Mathf.Clamp01(d - (r - 5f) + .5f);
                    tex.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(.5f, .5f), 100f);
        }

        void Build()
        {
            var sample = hud != null ? hud.GetComponentInChildren<TMP_Text>(true) : FindAnyObjectByType<TMP_Text>(FindObjectsInactive.Include);
            font = sample != null ? sample.font : TMP_Settings.defaultFontAsset;
            if (circle == null) { circle = Disc(false); ringSprite = Disc(true); }

            root = new GameObject("IncidentLogWindow", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 220;
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;

            var back = Box(root.transform, "Backdrop", new Color(0, 0, 0, .78f), Vector2.zero, Vector2.zero);
            back.rectTransform.anchorMin = Vector2.zero; back.rectTransform.anchorMax = Vector2.one;
            var frame = Box(root.transform, "Frame", new Color(.32f, .29f, .22f), Vector2.zero, new Vector2(1608, 908));
            var panel = Box(frame.transform, "Panel", Panel, Vector2.zero, new Vector2(1600, 900)).transform;

            // header
            Label(panel, "사건일지", 42, Gold, new Vector2(-560, 405), new Vector2(420, 60), TextAlignmentOptions.Left).fontStyle = FontStyles.Bold;
            Label(panel, "출동 기록  ·  지하 급수시설  ·  바디캠 연동", 18, Dim, new Vector2(-170, 400), new Vector2(520, 40), TextAlignmentOptions.Left);
            progress = Label(panel, "", 24, Ink, new Vector2(600, 405), new Vector2(300, 50), TextAlignmentOptions.Right);
            Box(panel, "Rule", new Color(.5f, .45f, .33f, .6f), new Vector2(0, 368), new Vector2(1520, 2));

            // timeline: 6 nodes on a line, linked left to right
            const float y = 255f, x0 = -625f, dx = 250f;
            Label(panel, "사건 흐름", 16, Dim, new Vector2(-690, 335), new Vector2(160, 26), TextAlignmentOptions.Left);
            for (int i = 0; i < Entries.Length; i++)
            {
                var nd = new Node();
                float x = x0 + dx * i;
                if (i > 0) nd.link = Box(panel, "Link", Faint, new Vector2(x - dx * .5f, y), new Vector2(dx - 64f, 4f));
                nd.rect = new GameObject("Node" + i, typeof(RectTransform)).GetComponent<RectTransform>();
                nd.rect.SetParent(panel, false); nd.rect.anchoredPosition = new Vector2(x, y); nd.rect.sizeDelta = new Vector2(70, 70);
                nd.ring = Box(nd.rect, "Ring", Color.white, Vector2.zero, new Vector2(70, 70)); nd.ring.sprite = ringSprite;
                nd.dot = Box(nd.rect, "Dot", Gold, Vector2.zero, new Vector2(52, 52)); nd.dot.sprite = circle;
                nd.num = Label(nd.rect, "", 22, Color.black, Vector2.zero, new Vector2(60, 40), TextAlignmentOptions.Center); nd.num.fontStyle = FontStyles.Bold;
                nd.kind = Label(panel, "", 15, Dim, new Vector2(x, y + 52), new Vector2(220, 24), TextAlignmentOptions.Center);
                nd.label = Label(panel, "", 21, Ink, new Vector2(x, y - 58), new Vector2(230, 30), TextAlignmentOptions.Center);
                var badge = Box(nd.rect, "New", Hot, new Vector2(36, 32), new Vector2(48, 20));
                Label(badge.transform, "NEW", 14, Color.white, Vector2.zero, new Vector2(48, 20), TextAlignmentOptions.Center).fontStyle = FontStyles.Bold;
                nd.badge = badge.gameObject;
                nodes.Add(nd);
            }
            Box(panel, "Rule2", new Color(.5f, .45f, .33f, .35f), new Vector2(0, 150), new Vector2(1520, 1));

            // detail: left column
            const float lx = -300f;   // centre of the 880 px wide left column
            title = Label(panel, "", 34, Gold, new Vector2(lx, 105), new Vector2(880, 50), TextAlignmentOptions.Left); title.fontStyle = FontStyles.Bold;
            chips = new GameObject("Chips", typeof(RectTransform)).GetComponent<RectTransform>(); chips.SetParent(panel, false);
            chips.anchoredPosition = new Vector2(lx - 440f, 55); chips.sizeDelta = new Vector2(10, 34);
            chips.anchorMin = chips.anchorMax = new Vector2(.5f, .5f); chips.pivot = new Vector2(0f, .5f);
            Label(panel, "핵심 정리", 16, Dim, new Vector2(lx, 8), new Vector2(880, 24), TextAlignmentOptions.Left);
            points = new GameObject("Points", typeof(RectTransform)).GetComponent<RectTransform>(); points.SetParent(panel, false);
            points.anchoredPosition = new Vector2(lx, -90); points.sizeDelta = new Vector2(880, 180);
            for (int i = 0; i < 4; i++)
            {
                var row = new GameObject("Point" + i, typeof(RectTransform)).GetComponent<RectTransform>(); row.SetParent(points, false);
                row.anchoredPosition = new Vector2(0, 66 - i * 46); row.sizeDelta = new Vector2(880, 44);
                Box(row, "Mark", Gold, new Vector2(-430, 0), new Vector2(9, 9));
                Label(row, "", 25, Ink, new Vector2(15, 0), new Vector2(850, 44), TextAlignmentOptions.Left);
            }
            lockedText = Label(panel, "", 30, Dim, new Vector2(lx, -60), new Vector2(880, 160), TextAlignmentOptions.Left);

            clueBox = Box(panel, "Clue", new Color(.35f, .08f, .06f, .55f), new Vector2(lx, -262), new Vector2(880, 104)).rectTransform;
            Box(clueBox, "Bar", Hot, new Vector2(-436, 0), new Vector2(8, 104));
            clueHead = Label(clueBox, "단서", 16, new Color(.75f, .7f, .6f), new Vector2(15, 30), new Vector2(820, 24), TextAlignmentOptions.Left);
            clueText = Label(clueBox, "", 30, Hot, new Vector2(15, -10), new Vector2(820, 56), TextAlignmentOptions.Left); clueText.fontStyle = FontStyles.Bold;

            // detail: right column — the page
            pageFrame = Box(panel, "PageFrame", new Color(.32f, .29f, .22f), new Vector2(470, -95), new Vector2(440, 480)).rectTransform;
            page = new GameObject("Page", typeof(RectTransform)).AddComponent<RawImage>(); page.rectTransform.SetParent(pageFrame, false); page.raycastTarget = false;
            pageCaption = Label(panel, "", 17, Dim, new Vector2(470, -355), new Vector2(460, 26), TextAlignmentOptions.Center);

            // bottom: clues so far + keys
            Box(panel, "Rule3", new Color(.5f, .45f, .33f, .35f), new Vector2(0, -378), new Vector2(1520, 1));
            cluesRow = Label(panel, "", 20, Ink, new Vector2(0, -403), new Vector2(1520, 30), TextAlignmentOptions.Left);
            cluesRow.enableAutoSizing = true; cluesRow.fontSizeMin = 13; cluesRow.fontSizeMax = 20;
            footer = Label(panel, "", 16, Dim, new Vector2(0, -436), new Vector2(1520, 24), TextAlignmentOptions.Right);

            // full-size page
            zoom = new GameObject("Zoom", typeof(RectTransform)); var zr = (RectTransform)zoom.transform; zr.SetParent(root.transform, false);
            zr.anchorMin = Vector2.zero; zr.anchorMax = Vector2.one; zr.offsetMin = zr.offsetMax = Vector2.zero;
            var zb = Box(zr, "Backdrop", new Color(0, 0, 0, .96f), Vector2.zero, Vector2.zero); zb.rectTransform.anchorMin = Vector2.zero; zb.rectTransform.anchorMax = Vector2.one;
            zoomImage = new GameObject("Page", typeof(RectTransform)).AddComponent<RawImage>(); zoomImage.rectTransform.SetParent(zr, false); zoomImage.raycastTarget = false;
            Label(zr, "[Space] · [Esc] · 클릭  닫기", 16, Dim, new Vector2(0, -520), new Vector2(600, 24), TextAlignmentOptions.Center);
            zoom.SetActive(false);
            root.SetActive(false);
        }
    }
}
