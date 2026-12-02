#if UNITY_EDITOR
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    /// <summary>Play-mode check of the F1 debug menu: screenshots of every tab (Game view capture, IMGUI included) and its actions.</summary>
    [InitializeOnLoad]
    static class DebugMenuProbe
    {
        const string Key = "Reservoir.DebugMenuProbe";
        static double at; static int step; static readonly StringBuilder sb = new StringBuilder();
        static DebugMenu menu; static ReservoirFirstPersonController player; static string dir;
        const BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;

        static DebugMenuProbe() { EditorApplication.update += Tick; }

        public static string Start()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            SessionState.SetBool(Key, true); at = 0; step = 0; sb.Clear(); EditorApplication.EnterPlaymode();
            return "play → debug menu probe (play.txt)";
        }

        static object Call(string m, params object[] a) => typeof(DebugMenu).GetMethod(m, NP).Invoke(menu, a);
        static void SetTab(int t) { var f = typeof(DebugMenu).GetField("tab", NP); f.SetValue(menu, System.Enum.ToObject(f.FieldType, t)); }
        static void Shot(string n) { ScreenCapture.CaptureScreenshot(Path.Combine(dir, n + ".png")); sb.AppendLine("  shot " + n); }

        static void Tick()
        {
            if (!SessionState.GetBool(Key, false) || !EditorApplication.isPlaying) return;
            if (at == 0) { at = EditorApplication.timeSinceStartup + 5; return; }
            if (EditorApplication.timeSinceStartup < at) return;
            at = EditorApplication.timeSinceStartup + 1.0;   // one action per second so captures land
            try
            {
                var gsm = GameStateManager.Instance;
                if (gsm != null && gsm.IsReady && gsm.State != ReservoirGameState.Playing) gsm.SetState(ReservoirGameState.Playing);
                if (menu != null && step > 0 && step < 12 && !menu.IsOpen) Call("SetOpen", true);   // focus loss can close nothing, but keep it open
                switch (step++)
                {
                    case 0:
                        menu = DebugMenu.Instance; player = Object.FindAnyObjectByType<ReservoirFirstPersonController>();
                        dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "DebugMenu")); Directory.CreateDirectory(dir);
                        sb.AppendLine($"DebugMenu instance {menu != null}");
                        Call("SetOpen", true); menu.overlay = true; SetTab(0);
                        sb.AppendLine($"open {menu.IsOpen}, cursor captured {player.InputCaptured}, UIBlocking {player.UIBlocking}");
                        return;
                    case 1: Shot("tab_0_player"); return;
                    case 2:
                    {
                        var hp = player.GetComponent<PlayerHealth>();
                        menu.god = true; Call("ApplyToggles");
                        int before = hp.CurrentHealth; hp.TakeDamage(50);
                        sb.AppendLine($"god mode: hp {before} → {hp.CurrentHealth} after 50 damage");
                        menu.god = false; Call("ApplyToggles"); hp.TakeDamage(5);
                        sb.AppendLine($"god off: hp → {hp.CurrentHealth} after 5 damage");
                        menu.fastMove = true; Call("ApplyToggles"); sb.AppendLine($"fast move multiplier {player.MovementMultiplier:0.##}"); menu.fastMove = false; Call("ApplyToggles");
                        Call("GiveItem", player, RecoveryItemType.WaterBottle);
                        sb.AppendLine($"water bottles in inventory {player.GetComponent<PlayerInventory>().Count(RecoveryItemType.WaterBottle)}");
                        SetTab(1); return;
                    }
                    case 3: Shot("tab_1_mission"); return;
                    case 4:
                    {
                        var m = Object.FindAnyObjectByType<MissionManager>();
                        var hp = player.GetComponent<PlayerHealth>(); var hy = player.GetComponent<PlayerHydration>();
                        var trail = m.Stage.ToString();
                        for (int i = 0; i < 6 && m.Stage < MissionStage.Escape; i++) { Call("AdvanceStage", m, hp, hy, true); trail += " → " + m.Stage; }
                        sb.AppendLine("advance: " + trail + $", valves {m.ClosedValveCount}/2, pump running {Object.FindAnyObjectByType<MainPumpController>().IsRunning}");
                        Call("AdvanceStage", m, hp, hy, true);
                        var seq = Object.FindAnyObjectByType<ExitSequence>();
                        sb.AppendLine($"escape advance → keypad unlocked {Object.FindAnyObjectByType<ExitKeypad>().Unlocked}, sequence started {seq.Started} duration {seq.duration}");
                        SetTab(2); menu.GetType().GetField("targets", NP).SetValue(menu, null);
                        return;
                    }
                    case 5: Shot("tab_2_teleport"); return;
                    case 6:
                    {
                        var list = (System.Collections.IList)Call("Targets");
                        sb.AppendLine($"teleport targets {list.Count}");
                        var pad = Object.FindAnyObjectByType<ExitKeypad>();
                        Call("TeleportTo", pad.transform.position, pad.transform.position);
                        sb.AppendLine($"teleport to keypad: distance {Vector3.Distance(player.transform.position + Vector3.up * 1.45f, pad.transform.position):0.00} m, height diff {pad.transform.position.y - player.transform.position.y:0.00}");
                        var valve = Object.FindObjectsByType<ValveController>().OrderBy(v => v.name).First();
                        Call("TeleportTo", valve.transform.position, valve.transform.position);
                        sb.AppendLine($"teleport to {valve.name}: distance {Vector3.Distance(player.transform.position, valve.transform.position):0.00} m");
                        var story = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).First(t => t.name == "Story_b2_arrive");
                        Call("TeleportTo", story.position, story.position + story.forward * 3f);
                        sb.AppendLine($"teleport to B2 arrive: player y {player.transform.position.y:0.0}");
                        SetTab(3); return;
                    }
                    case 7: Shot("tab_3_enemies"); return;
                    case 8:
                    {
                        menu.freezeEnemies = true; Call("ApplyToggles");
                        var ais = Object.FindObjectsByType<EnemyAI>();
                        sb.AppendLine($"freeze: {ais.Count(a => !a.enabled)}/{ais.Length} AI disabled");
                        menu.freezeEnemies = false;
                        int killed = (int)Call("Kill", float.MaxValue);
                        sb.AppendLine($"kill all: {killed}, alive active after {Object.FindObjectsByType<EnemyHealth>().Count(h => !h.IsDead)}");
                        SetTab(4); return;
                    }
                    case 9: Shot("tab_4_world"); return;
                    case 10: Time.timeScale = 2f; sb.AppendLine($"timeScale {Time.timeScale}"); Time.timeScale = 1f; return;
                    case 11:
                        Call("SetOpen", false);
                        sb.AppendLine($"closed: open {menu.IsOpen}, cursor captured {player.InputCaptured}, UIBlocking {player.UIBlocking}");
                        return;
                    case 12: Shot("closed_overlay"); return;
                    default: break;
                }
            }
            catch (System.Exception e) { sb.AppendLine("ERROR " + e); }
            SessionState.SetBool(Key, false);
            File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "ClaudeBridge", "play.txt")), sb + "\nDONE");
            EditorApplication.ExitPlaymode();
        }
    }
}
#endif
