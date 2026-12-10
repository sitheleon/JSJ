using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Reservoir
{
    /// <summary>
    /// F1 debug menu (Editor and Development builds only; created automatically, no scene edits).
    /// Player cheats, mission skipping, teleports, enemy controls, time scale, save tools and an info overlay.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class DebugMenu : MonoBehaviour
    {
        public static DebugMenu Instance { get; private set; }
        public bool IsOpen { get; private set; }

        // toggles (persist across scene loads)
        public bool god, infiniteAmmo, noThirst, freezeEnemies, overlay, fastMove;
        public bool quickExit;   // off: the escape keeps its real 60 s even when the stage is skipped from this menu

        enum Tab { Player, Mission, Teleport, Enemies, World }
        Tab tab;
        Vector2 scroll;
        string toast; float toastUntil;
        float fps, fpsTimer; int fpsFrames;
        static readonly FieldInfo PitchField = typeof(ReservoirFirstPersonController).GetField("pitch", BindingFlags.NonPublic | BindingFlags.Instance);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (Instance != null) return;
            var go = new GameObject("[DebugMenu]");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<DebugMenu>();
        }
#endif

        /// <summary>Closes the menu if open (Esc goes here before the pause menu).</summary>
        public static bool CloseIfOpen()
        {
            if (Instance == null || !Instance.IsOpen) return false;
            Instance.SetOpen(false); return true;
        }

        // ------------------------------------------------------------------ scene refs (looked up on demand)

        ReservoirFirstPersonController Player => FindAnyObjectByType<ReservoirFirstPersonController>();
        static T Find<T>() where T : Object => FindAnyObjectByType<T>();

        void Update()
        {
            fpsFrames++; fpsTimer += Time.unscaledDeltaTime;
            if (fpsTimer >= .5f) { fps = fpsFrames / fpsTimer; fpsFrames = 0; fpsTimer = 0; }

            var kb = Keyboard.current;
            if (kb != null && kb.f1Key.wasPressedThisFrame) SetOpen(!IsOpen);
            if (IsOpen && kb != null && GameStateManager.Instance == null && kb.escapeKey.wasPressedThisFrame) SetOpen(false);
            ApplyToggles();
        }

        void ApplyToggles()
        {
            var p = Player; if (p == null) return;
            var health = p.GetComponent<PlayerHealth>();
            if (health != null) health.Invulnerable = god;
            p.DebugSpeedMultiplier = fastMove ? 2.2f : 1f;
            if (infiniteAmmo && p.TryGetComponent(out WeaponAmmo ammo) && !ammo.IsReloading && (ammo.Magazine < ammo.MagazineCapacity || ammo.Reserve < 64))
                ammo.RestoreSavedAmmo(ammo.MagazineCapacity, Mathf.Max(ammo.Reserve, 64));
            if (noThirst && p.TryGetComponent(out PlayerHydration water) && water.CurrentHydration < 99f) water.SetHydration(100f);
            if (freezeEnemies)
                foreach (var ai in FindObjectsByType<EnemyAI>())
                {
                    if (ai.enabled) ai.enabled = false;
                    if (ai.Agent != null && ai.Agent.enabled && ai.Agent.isOnNavMesh && !ai.Agent.isStopped) { ai.Agent.isStopped = true; ai.Agent.velocity = Vector3.zero; }
                }
        }

        void SetOpen(bool open)
        {
            if (IsOpen == open) return;
            IsOpen = open;
            var p = Player;
            if (p == null) { Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked; Cursor.visible = open; return; }
            var gsm = GameStateManager.Instance;
            bool playing = gsm == null || gsm.mainMenu || gsm.State == ReservoirGameState.Playing;
            p.UIBlocking = open;
            if (open) p.SetCursorCaptured(false);
            else if (playing && !p.IsDeathLocked && (InventoryWindow.Current == null || !InventoryWindow.Current.IsOpen) && (ExitKeypad.Current == null || !ExitKeypad.Current.IsOpen)) p.SetCursorCaptured(true);
        }

        void Toast(string s) { toast = s; toastUntil = Time.unscaledTime + 2.5f; Debug.Log("[DebugMenu] " + s); }

        // ------------------------------------------------------------------ GUI

        GUIStyle box, title, label, small, button, on, tabOn, tabOff, toastStyle, overlayStyle;
        Texture2D Tex(Color c) { var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave }; t.SetPixel(0, 0, c); t.Apply(); return t; }

        void Styles()
        {
            if (box != null) return;
            box = new GUIStyle(GUI.skin.box) { normal = { background = Tex(new Color(.05f, .07f, .08f, .94f)) }, padding = new RectOffset(14, 14, 12, 12) };
            title = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, normal = { textColor = new Color(.66f, .9f, .82f) } };
            label = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true, normal = { textColor = new Color(.85f, .9f, .88f) } };
            small = new GUIStyle(label) { fontSize = 15, normal = { textColor = new Color(.55f, .64f, .62f) } };
            button = new GUIStyle(GUI.skin.button) { fontSize = 17, fixedHeight = 36, normal = { background = Tex(new Color(.14f, .18f, .19f)), textColor = Color.white }, hover = { background = Tex(new Color(.22f, .3f, .3f)), textColor = Color.white }, active = { background = Tex(new Color(.3f, .42f, .4f)), textColor = Color.white } };
            on = new GUIStyle(button) { normal = { background = Tex(new Color(.12f, .42f, .26f)), textColor = Color.white }, hover = { background = Tex(new Color(.16f, .52f, .32f)), textColor = Color.white } };
            tabOff = new GUIStyle(button) { fixedHeight = 34 };
            tabOn = new GUIStyle(button) { fixedHeight = 34, normal = { background = Tex(new Color(.26f, .4f, .38f)), textColor = Color.white } };
            toastStyle = new GUIStyle(label) { fontSize = 17, alignment = TextAnchor.MiddleCenter, normal = { background = Tex(new Color(0, 0, 0, .75f)), textColor = new Color(.6f, 1f, .75f) } };
            overlayStyle = new GUIStyle(label) { fontSize = 16, wordWrap = false, normal = { background = Tex(new Color(0, 0, 0, .55f)), textColor = new Color(.8f, 1f, .85f) }, padding = new RectOffset(8, 8, 6, 6) };
        }

        bool Toggle(string text, bool value) => GUILayout.Button((value ? "■ " : "□ ") + text, value ? on : button) ? !value : value;
        bool Btn(string text) => GUILayout.Button(text, button);

        void OnGUI()
        {
            if (!IsOpen && !overlay && Time.unscaledTime > toastUntil) return;
            Styles();
            float scale = Screen.height / 1080f;
            var old = GUI.matrix; GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float w = Screen.width / scale, h = 1080f;
            GUI.depth = -1000;
            if (overlay) DrawOverlay(w);
            if (IsOpen) DrawMenu(w, h);
            if (Time.unscaledTime < toastUntil) GUI.Label(new Rect(w / 2 - 320, h - 190, 640, 40), toast, toastStyle);
            GUI.matrix = old;
        }

        void DrawOverlay(float w)
        {
            var p = Player; var m = Find<MissionManager>();
            string s = $"FPS {fps:0}   timeScale {Time.timeScale:0.##}";
            if (p != null)
            {
                var pos = p.transform.position;
                s += $"\npos {pos.x:0.0} {pos.y:0.0} {pos.z:0.0}   floor {(pos.y > -3 ? "B1" : pos.y > -10 ? "B2" : "B3")}";
                if (p.TryGetComponent(out PlayerHealth hp)) s += $"\nHP {hp.CurrentHealth}/{hp.MaxHealth}{(god ? " (GOD)" : "")}";
                if (p.TryGetComponent(out PlayerHydration hy)) s += $"   H2O {hy.CurrentHydration:0}";
                if (p.TryGetComponent(out WeaponAmmo am)) s += $"   ammo {am.Magazine}/{am.Reserve}";
                s += $"   speed x{p.MovementMultiplier:0.##}";
            }
            if (m != null) s += $"\nstage {m.Stage}   valves {m.ClosedValveCount}/2";
            var ais = FindObjectsByType<EnemyAI>();
            s += $"\nenemies active {ais.Length}, hunting {ais.Count(a => a.IsHunting)}, empowered {ais.Count(a => a.Empowered)}";
            var seq = Find<ExitSequence>();
            if (seq != null && seq.Started) s += $"\nexit {seq.Remaining:0}s  gates {(seq.GatesOpen ? "open" : "shut")}  flood {(seq.Flooded ? "yes" : "no")}  wave {seq.WavesReleased}/{seq.WaveCount}+{seq.ReserveReleased} alive {seq.AliveReleased}";
            var size = overlayStyle.CalcSize(new GUIContent(s));
            GUI.Label(new Rect(w - size.x - 20, 150, size.x, size.y), s, overlayStyle);
        }

        void DrawMenu(float w, float h)
        {
            var rect = new Rect(30, 110, 600, h - 220);
            GUILayout.BeginArea(rect, box);
            GUILayout.Label("DEBUG MENU   <size=13>F1 닫기</size>", new GUIStyle(title) { richText = true });
            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            foreach (var (t, n) in new[] { (Tab.Player, "플레이어"), (Tab.Mission, "미션"), (Tab.Teleport, "이동"), (Tab.Enemies, "적"), (Tab.World, "월드") })
                if (GUILayout.Button(n, tab == t ? tabOn : tabOff)) { tab = t; scroll = Vector2.zero; }
            GUILayout.EndHorizontal();
            GUILayout.Space(8);
            scroll = GUILayout.BeginScrollView(scroll);
            switch (tab)
            {
                case Tab.Player: PlayerTab(); break;
                case Tab.Mission: MissionTab(); break;
                case Tab.Teleport: TeleportTab(); break;
                case Tab.Enemies: EnemiesTab(); break;
                case Tab.World: WorldTab(); break;
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        // ------------------------------------------------------------------ tabs

        void PlayerTab()
        {
            var p = Player; if (p == null) { GUILayout.Label("플레이어 없음 (메뉴 화면)", label); return; }
            var hp = p.GetComponent<PlayerHealth>(); var hy = p.GetComponent<PlayerHydration>(); var am = p.GetComponent<WeaponAmmo>();
            god = Toggle("무적", god);
            infiniteAmmo = Toggle("무한 탄약", infiniteAmmo);
            noThirst = Toggle("갈증 없음", noThirst);
            fastMove = Toggle("이동 속도 x2.2", fastMove);
            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            if (Btn("체력 회복") && hp != null) { hp.RestoreSavedHealth(hp.MaxHealth); Toast("체력 회복"); }
            if (Btn("수분 회복") && hy != null) { hy.SetHydration(100f); Toast("수분 회복"); }
            if (Btn("탄약 채우기") && am != null) { am.RestoreSavedAmmo(am.MagazineCapacity, 96); Toast("탄약 채움"); }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (Btn("물병 +1")) GiveItem(p, RecoveryItemType.WaterBottle);
            if (Btn("박카스 +1")) GiveItem(p, RecoveryItemType.Bacchus);
            if (Btn("케미라이트 +1")) GiveItem(p, RecoveryItemType.Chemlight);
            if (Btn("손전등 지급")) { var f = p.GetComponentInChildren<PlayerFlashlight>(true); if (f == null) f = FindAnyObjectByType<PlayerFlashlight>(); if (f != null) { f.Grant(true); Toast("손전등 지급"); } }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (Btn("체력 10으로 (저체력 테스트)") && hp != null) { hp.RestoreSavedHealth(10); Toast("체력 10"); }
            if (Btn("수분 10으로") && hy != null) { hy.SetHydration(10f); Toast("수분 10"); }
            GUILayout.EndHorizontal();
        }

        void GiveItem(ReservoirFirstPersonController p, RecoveryItemType type)
        {
            var inv = p.GetComponent<PlayerInventory>(); if (inv == null) { Toast("인벤토리 없음"); return; }
            var sample = FindObjectsByType<RecoveryPickup>(FindObjectsInactive.Include).FirstOrDefault(r => r.ItemType == type);
            float amount = sample != null ? sample.RecoveryAmount : 35f;
            Toast(inv.TryAdd(type, amount) ? RecoveryItems.DisplayName(type) + " +1" : "인벤토리가 가득 찼습니다");
        }

        void MissionTab()
        {
            var m = Find<MissionManager>(); if (m == null) { GUILayout.Label("미션 없음", label); return; }
            var p = Player; var hp = p != null ? p.GetComponent<PlayerHealth>() : null; var hy = p != null ? p.GetComponent<PlayerHydration>() : null;
            GUILayout.Label($"현재 단계: {m.Stage}\n목표: {m.Objective}\n밸브 {m.ClosedValveCount}/2", label);
            GUILayout.Space(6);
            if (m.Stage < MissionStage.Complete && Btn("다음 단계로 진행")) AdvanceStage(m, hp, hy);
            if (Btn("탈출 단계까지 한 번에 (밸브·펌프 처리)"))
            {
                for (int guard = 0; guard < 8 && m.Stage < MissionStage.Escape; guard++) AdvanceStage(m, hp, hy, silent: true);
                Toast("단계: " + m.Stage);
            }
            GUILayout.Space(10);
            GUILayout.Label("최종 탈출", title);
            var pad = Find<ExitKeypad>(); var seq = Find<ExitSequence>(); var door = Find<EscapeDoor>();
            if (pad == null || seq == null) { GUILayout.Label("이 씬에는 탈출 시퀀스가 없습니다.", small); return; }
            GUILayout.Label($"비밀번호: {pad.code}   ·   입력됨 {pad.Unlocked}   ·   시퀀스 {(seq.Started ? $"{seq.Remaining:0}초 남음" : "대기")}", label);
            quickExit = Toggle("빠른 시퀀스 (15초) — 다음 입력부터 적용", quickExit);
            GUI.enabled = m.CanEscape && !pad.Unlocked;
            if (Btn("비밀번호 자동 입력 → 시퀀스 시작"))
            {
                if (quickExit) seq.duration = 15f;
                Toast(pad.Submit(pad.code) ? $"시퀀스 시작 ({seq.duration:0}초)" : "입력 실패");
            }
            GUI.enabled = true;
            if (!m.CanEscape) GUILayout.Label("※ 펌프를 멈춰야(탈출 단계) 입력기가 켜집니다.", small);
            if (seq.Started && !door.IsOpen) GUILayout.Label("철창 열림: " + (seq.GatesOpen ? "예" : "아니오") + "   침수: " + (seq.Flooded ? "예" : "아니오"), small);
            if (door != null && door.IsOpen && Btn("출입구 앞으로 이동")) TeleportTo(door.transform.position, door.transform.position + door.transform.forward * 3f);
        }

        void AdvanceStage(MissionManager m, PlayerHealth hp, PlayerHydration hy, bool silent = false)
        {
            string r = "";
            switch (m.Stage)
            {
                case MissionStage.CloseValves:
                    foreach (var v in FindObjectsByType<ValveController>(FindObjectsInactive.Include)) if (!v.IsClosed) v.RestoreSavedState(true);
                    m.RestoreSavedStage(MissionStage.StopPump); r = "밸브 2개 차단";
                    break;
                case MissionStage.StopPump:
                    var pump = Find<MainPumpController>();
                    if (pump != null && pump.TryInteract(hp, hy, out r)) { } else { pump?.RestoreSavedState(false); m.RestoreSavedStage(MissionStage.Escape); }
                    break;
                case MissionStage.Escape:
                    var pad = Find<ExitKeypad>(); var seq = Find<ExitSequence>();
                    if (pad != null && !pad.Unlocked) { if (quickExit && seq != null) seq.duration = 15f; pad.Submit(pad.code); r = "비밀번호 입력"; }
                    else r = "출입구가 열리면 걸어서 나가십시오";
                    break;
                default:
                    m.RestoreSavedStage(m.Stage + 1); break;
            }
            if (!silent) Toast($"단계: {m.Stage}  {r}");
        }

        List<(string name, Vector3 at, Vector3 look)> targets;

        void TeleportTab()
        {
            if (Player == null) { GUILayout.Label("플레이어 없음", label); return; }
            if (targets == null || Btn("목록 새로고침")) targets = Targets();
            GUILayout.Space(4);
            string section = null;
            foreach (var t in targets)
            {
                string s = t.name.Split('|')[0];
                if (s != section) { section = s; GUILayout.Space(6); GUILayout.Label(s, title); }
                if (Btn(t.name.Split('|')[1])) { TeleportTo(t.at, t.look); Toast("이동: " + t.name.Split('|')[1]); }
            }
        }

        static readonly Dictionary<string, string> StoryNames = new Dictionary<string, string>
        {
            { "b1_start", "B1 시작" }, { "b1_drip", "B1 기둥방 (단서 1)" }, { "incident1", "B1 사건 1 (물)" }, { "incident2", "B1 사건 2 (단서 2)" },
            { "incident3", "B1 사건 3 (박카스)" }, { "incident4", "B1 임시 저류실" }, { "b2_arrive", "B2 도착" }, { "clue_b2", "B2 밸브1 방 (단서 3)" },
            { "b3_arrive", "B3 홀 입구" }, { "clue_b3", "B3 홀 중앙 (단서 4)" }, { "b3_keypad", "B3 비상 출입구" },
        };

        List<(string, Vector3, Vector3)> Targets()
        {
            var list = new List<(string, Vector3, Vector3)>();
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include).Where(t => t.name.StartsWith("Story_")).OrderBy(t => -Mathf.Round(t.position.y)).ThenBy(t => t.position.z))
            {
                string id = t.name.Substring(6);
                list.Add(("장소|" + (StoryNames.TryGetValue(id, out var n) ? n : id), t.position, t.position + t.forward * 3f));
            }
            var session = FinalSession.Instance;
            if (session != null && session.checkpoints != null)
                foreach (var c in session.checkpoints.Where(c => c != null))
                    list.Add(("체크포인트|" + c.name.Replace("Checkpoint_", ""), c.spawn, c.spawn + Quaternion.Euler(0, c.yaw, 0) * Vector3.forward * 3f));
            foreach (var v in FindObjectsByType<ValveController>(FindObjectsInactive.Include).OrderBy(v => v.name)) list.Add(("장치|" + v.name, v.transform.position, v.transform.position));
            var pump = FindAnyObjectByType<MainPumpController>(FindObjectsInactive.Include); if (pump != null) list.Add(("장치|메인 펌프", pump.transform.position, pump.transform.position + Vector3.up));
            var pad = FindAnyObjectByType<ExitKeypad>(FindObjectsInactive.Include); if (pad != null) list.Add(("장치|비밀번호 입력기", pad.transform.position, pad.transform.position));
            return list;
        }

        /// <summary>Stands the player on the NavMesh near <paramref name="at"/> (in front of it for devices), facing <paramref name="look"/>.</summary>
        void TeleportTo(Vector3 at, Vector3 look)
        {
            var p = Player; if (p == null) return;
            Vector3 feet = at;
            bool device = (look - at).sqrMagnitude < .01f || Vector3.Distance(look, at) < 1.5f;
            if (device)
            {
                // stand 1.4 m away on the open side: floor below the spot, on the NavMesh, with a clear view of the device
                float best = float.MaxValue; bool found = false;
                for (int i = 0; i < 8; i++)
                {
                    var d = Quaternion.Euler(0, i * 45f, 0) * Vector3.forward;
                    var probe = at + d * 1.4f;
                    if (Physics.Raycast(at, d, 1.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;   // wall in between
                    if (!Physics.Raycast(probe + Vector3.up * .3f, Vector3.down, out var floor, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    if (!NavMesh.SamplePosition(floor.point, out var nh, .8f, NavMesh.AllAreas)) continue;
                    float err = Vector3.Distance(new Vector3(nh.position.x, 0, nh.position.z), new Vector3(probe.x, 0, probe.z)) + Mathf.Abs(at.y - nh.position.y - 1.3f) * .3f;
                    if (err < best) { best = err; feet = nh.position; found = true; }
                }
                if (!found && NavMesh.SamplePosition(at, out var near, 4f, NavMesh.AllAreas)) feet = near.position;
            }
            else if (NavMesh.SamplePosition(at, out var hit, 3f, NavMesh.AllAreas)) feet = hit.position;
            var cc = p.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            p.transform.position = feet + Vector3.up * .05f;
            var dir = look - (feet + Vector3.up * 1.5f); var flat = new Vector3(dir.x, 0, dir.z);
            if (flat.sqrMagnitude > .001f) p.transform.rotation = Quaternion.LookRotation(flat);
            PitchField?.SetValue(p, 0f); if (p.PlayerCamera != null) p.PlayerCamera.transform.localRotation = Quaternion.identity;
            if (cc != null) cc.enabled = true;
            Physics.SyncTransforms();
        }

        void EnemiesTab()
        {
            var ais = FindObjectsByType<EnemyAI>();
            var all = FindObjectsByType<EnemyHealth>(FindObjectsInactive.Include);
            GUILayout.Label($"활성 {ais.Length}  ·  추격 중 {ais.Count(a => a.IsHunting)}  ·  전체 {all.Length} (사망 {all.Count(e => e.IsDead)})", label);
            bool before = freezeEnemies;
            freezeEnemies = Toggle("적 정지 (AI 끄기)", freezeEnemies);
            if (before && !freezeEnemies)
            {
                var gsm = GameStateManager.Instance; bool playing = gsm == null || gsm.State == ReservoirGameState.Playing;
                foreach (var ai in FindObjectsByType<EnemyAI>()) if (ai.State != EnemyState.Dead) { ai.enabled = playing; if (ai.Agent != null && ai.Agent.enabled && ai.Agent.isOnNavMesh) ai.Agent.isStopped = !playing; }
            }
            GUILayout.Space(6);
            if (Btn("주변 적 처치 (20m)")) Toast($"처치 {Kill(20f)}");
            if (Btn("활성 적 모두 처치")) Toast($"처치 {Kill(float.MaxValue)}");
            if (Btn("가장 가까운 적 앞으로 이동"))
            {
                var p = Player; var e = ais.Where(a => a.State != EnemyState.Dead).OrderBy(a => Vector3.Distance(a.transform.position, p.transform.position)).FirstOrDefault();
                if (e != null) { var d = e.transform.forward; d.y = 0; TeleportTo(e.transform.position + d.normalized * 4f, e.transform.position + Vector3.up * 1.2f); Toast("이동: " + e.name); }
            }
            if (Btn("적 모두 플레이어 추격 시작")) { foreach (var a in ais) a.Alert(Time.time); Toast("전원 경보"); }
        }

        int Kill(float radius)
        {
            var p = Player; int n = 0;
            foreach (var h in FindObjectsByType<EnemyHealth>())
            {
                if (h.IsDead || (p != null && Vector3.Distance(h.transform.position, p.transform.position) > radius)) continue;
                if (h.TakeDamage(9999, HitRegion.Body, h.transform.position + Vector3.up)) n++;
            }
            return n;
        }

        void WorldTab()
        {
            overlay = Toggle("정보 오버레이 (FPS·위치·상태)", overlay);
            GUILayout.Space(6);
            GUILayout.Label($"시간 배속 (현재 {Time.timeScale:0.##})", label);
            var gsm = GameStateManager.Instance; bool playing = gsm == null || gsm.State == ReservoirGameState.Playing;
            GUI.enabled = playing;
            GUILayout.BeginHorizontal();
            foreach (var s in new[] { .25f, .5f, 1f, 2f, 4f }) if (GUILayout.Button("x" + s, Mathf.Approximately(Time.timeScale, s) ? on : button)) Time.timeScale = s;
            GUILayout.EndHorizontal();
            GUI.enabled = true;
            GUILayout.Label("※ 일시정지 메뉴를 열었다 닫으면 x1로 돌아갑니다.", small);
            GUILayout.Space(10);
            GUILayout.Label("세이브", title);
            GUILayout.BeginHorizontal();
            if (Btn("지금 저장") && FinalSession.Instance != null) { FinalSession.Instance.Save(out var msg); Toast(string.IsNullOrEmpty(msg) ? "저장" : msg); }
            if (Btn("세이브 삭제")) Toast(SaveManager.Clear(out var err) ? "세이브 삭제됨" : err);
            GUILayout.EndHorizontal();
            if (Btn("현재 씬 다시 시작 (새 게임)")) { Time.timeScale = 1f; SetOpen(false); GameFlow.EnterFinal(false); }
            GUILayout.Space(10);
            GUILayout.Label($"씬 {SceneManager.GetActiveScene().name}", small);
        }

        void OnDestroy() { if (Instance == this) Instance = null; }
    }
}
