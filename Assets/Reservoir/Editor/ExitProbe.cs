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
    /// <summary>
    /// Play-mode walk-through of the final exit: clue pillars, keypad UI, wrong / right code, cage gates, flood + empower,
    /// door opening and the escape. Uses a shortened hold-out (<see cref="TestDuration"/>) so it finishes quickly.
    /// Screenshots → Screenshots/Exit, log → Logs/ClaudeBridge/play.txt.
    /// </summary>
    [InitializeOnLoad]
    static class ExitProbe
    {
        const string Key = "Reservoir.ExitProbe";
        const float TestDuration = 24f;
        static double at; static int step; static readonly StringBuilder sb = new StringBuilder();
        static ReservoirFirstPersonController player; static PlayerHealth health; static ExitSequence seq; static ExitKeypad pad; static EscapeDoor door; static MissionManager mission;
        static string dir; static Vector3 walkDir; static int walkTicks;
        static readonly FieldInfo PitchField = typeof(ReservoirFirstPersonController).GetField("pitch", BindingFlags.NonPublic | BindingFlags.Instance);

        static ExitProbe() { EditorApplication.update += Tick; }

        public static string Start()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            SessionState.SetBool(Key, true); at = 0; step = 0; sb.Clear(); EditorApplication.EnterPlaymode();
            return "play → exit probe (play.txt)";
        }

        static void Wait(double s) => at = EditorApplication.timeSinceStartup + s;

        static void Place(Vector3 feet, Vector3 lookAt)
        {
            var cc = player.GetComponent<CharacterController>(); cc.enabled = false;
            player.transform.position = feet;
            var d = lookAt - (feet + Vector3.up * 1.5f);
            player.transform.rotation = Quaternion.Euler(0, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0);
            float pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            PitchField.SetValue(player, pitch); player.PlayerCamera.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            cc.enabled = true; Physics.SyncTransforms();
        }

        static void Shot(string name) => sb.Append("  " + CrosshairPass.Capture(player, Path.Combine(dir, name + ".png"), 300));

        static void Tick()
        {
            if (!SessionState.GetBool(Key, false) || !EditorApplication.isPlaying) return;
            if (at == 0) { Wait(5); return; }
            if (EditorApplication.timeSinceStartup < at) return;
            try
            {
                var gsm = GameStateManager.Instance;
                if (gsm != null && gsm.IsReady && gsm.State != ReservoirGameState.Playing) gsm.SetState(ReservoirGameState.Playing);
                if (health != null && !health.IsDead) health.RestoreSavedHealth(health.MaxHealth);
                switch (step)
                {
                    case 0:
                        player = Object.FindAnyObjectByType<ReservoirFirstPersonController>(); health = player.GetComponent<PlayerHealth>();
                        seq = Object.FindAnyObjectByType<ExitSequence>(); pad = Object.FindAnyObjectByType<ExitKeypad>(); door = Object.FindAnyObjectByType<EscapeDoor>(); mission = Object.FindAnyObjectByType<MissionManager>();
                        dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "Exit")); Directory.CreateDirectory(dir);
                        sb.AppendLine($"found: sequence {seq != null}, keypad {pad != null} (code {pad?.code}), door {door != null} requiresCode {door?.RequiresCode}, caged {seq?.caged.Length}, gates {seq?.gates.Length}");
                        // clue pillars
                        foreach (Transform clue in GameObject.Find("ExitClues").transform)
                        {
                            if (!clue.name.StartsWith("Clue_")) continue;
                            var c = clue.position; var eye = c + Vector3.up * 1.5f; Vector3 best = Vector3.back; float bestD = 0;
                            foreach (var n in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                            { float d0 = Physics.Raycast(eye + n * 1.2f, n, out var h, 6f, ~0, QueryTriggerInteraction.Ignore) ? h.distance : 6f; if (d0 > bestD) { bestD = d0; best = n; } }
                            Place(c + best * Mathf.Min(2.6f, bestD + .9f) + Vector3.Cross(best, Vector3.up) * .3f, c + Vector3.up * 1.05f);
                            Shot(clue.name);
                        }
                        // pump off → Escape stage
                        foreach (var v in Object.FindObjectsByType<ValveController>()) v.RestoreSavedState(true);
                        mission.RestoreSavedStage(MissionStage.StopPump);
                        var pump = Object.FindAnyObjectByType<MainPumpController>();
                        bool stopped = pump.TryInteract(health, player.GetComponent<PlayerHydration>(), out var pr);
                        sb.AppendLine($"pump stop {stopped} → stage {mission.Stage}, CanEscape {mission.CanEscape}, door open {door.IsOpen}, objective \"{mission.Objective}\"");
                        Place(pad.transform.position - pad.transform.forward * 1.25f - Vector3.up * 1.45f, pad.transform.position + Vector3.up * .1f);
                        player.SetCursorCaptured(true);
                        step = 1; Wait(.6); return;
                    case 1:
                        if (player.CursorCapturedFrame >= Time.frameCount) { Wait(.1); return; }
                        sb.AppendLine($"interaction prompt at keypad: \"{player.GetComponent<PlayerInteractor>().CurrentPrompt}\"");
                        Shot("keypad_world");
                        pad.TryInteract(health, player.GetComponent<PlayerHydration>(), out var r1);
                        var press = typeof(ExitKeypad).GetMethod("Press", BindingFlags.NonPublic | BindingFlags.Instance);
                        press.Invoke(pad, new object[] { "7" }); press.Invoke(pad, new object[] { "3" });
                        sb.AppendLine($"keypad UI open {pad.IsOpen}, cursor captured {player.InputCaptured}, entered \"{pad.Entered}\"");
                        Shot("keypad_ui");
                        pad.SetOpen(false);
                        bool wrong = pad.Submit("1111");
                        sb.AppendLine($"wrong code accepted {wrong}, sequence started {seq.Started}, door opening {door.IsOpening}");
                        seq.duration = TestDuration;
                        bool right = pad.Submit(pad.code);
                        sb.AppendLine($"right code accepted {right}, sequence started {seq.Started}, door opening {door.IsOpening} (test duration {TestDuration}s, real {60}s)");
                        // stand in the hall looking at the west cage
                        var west = seq.gates.First(g => g.name.EndsWith("_W"));
                        Place(west.position + new Vector3(5.5f, 0, -1.5f), west.position + Vector3.up * 1.4f);
                        player.SetCursorCaptured(true);
                        step = 2; Wait(1.0); return;
                    case 2:
                        sb.AppendLine($"t={seq.Elapsed:0.0}s objective \"{mission.Objective}\" countdown \"{seq.countdownText?.text}\" alarm lights on {seq.alarmLights.Count(l => l.enabled)}");
                        Shot("seq_1_alarm");
                        step = 3; Wait(seq.gateDelay + seq.gateTime + .6f - 1.0); return;
                    case 3:
                        sb.AppendLine($"t={seq.Elapsed:0.0}s gates open {seq.GatesOpen}, gate y {string.Join(",", seq.gates.Select(g => g.position.y.ToString("0.0")))}, caged active {seq.caged.Count(c => c != null && c.activeInHierarchy)}/{seq.caged.Length}, hunting {seq.caged.Count(c => c != null && c.activeInHierarchy && c.GetComponent<EnemyAI>().IsHunting)}");
                        Shot("seq_2_gates");
                        step = 4; Wait(.2); return;
                    case 4:
                    {
                        if (!seq.Flooded || seq.Elapsed < TestDuration * seq.floodAt + seq.floodTime + .3f) { Wait(.2); return; }  // game time, not editor time
                        var ais = Object.FindObjectsByType<EnemyAI>();
                        var emp = ais.Where(a => a.Empowered).ToList();
                        sb.AppendLine($"t={seq.Elapsed:0.0}s flooded {seq.Flooded}, surface y {seq.floodSurface.position.y:0.00} (floor {FloorLayoutPass.B3Y}), zone on {seq.floodZone.enabled}, player in water {player.WaterZoneMultiplier < 1f}");
                        sb.AppendLine($"  empowered {emp.Count}: " + string.Join("; ", emp.Take(4).Select(a => $"{a.name} speed {a.CurrentSpeed:0.0} (land {a.LandSpeed:0.0} water {a.WaterSpeed:0.0}) dmg {a.AttackDamage:0} hp {a.GetComponent<EnemyHealth>().CurrentHealth}/{a.GetComponent<EnemyHealth>().MaxHealth} inWater {a.IsInWater}")));
                        sb.AppendLine($"  objective \"{mission.Objective}\" countdown \"{seq.countdownText?.text}\"");
                        Place(player.transform.position, door.transform.position + Vector3.up * 1.2f);
                        Shot("seq_3_flood");
                        step = 5; Wait(.2); return;
                    }
                    case 5:
                        if (!door.IsOpen) { Wait(.2); return; }
                        sb.AppendLine($"t={seq.Elapsed:0.0}s door open {door.IsOpen} progress {door.Progress:0.00}, objective \"{mission.Objective}\", countdown \"{seq.countdownText?.text}\"");
                        var apse = door.transform.position;
                        Place(apse - door.transform.forward * 6f + Vector3.down * (apse.y - FloorLayoutPass.B3Y), apse + Vector3.up * 1.2f);
                        Shot("seq_4_open");
                        var trig = Object.FindAnyObjectByType<EscapeTrigger>(); var tb = trig.GetComponent<BoxCollider>().bounds;
                        var toward = tb.center - seq.transform.position; toward.y = 0; toward.Normalize();
                        Place(new Vector3(tb.center.x, FloorLayoutPass.B3Y + .05f, tb.center.z) - toward * 3f, tb.center);
                        sb.AppendLine($"escape trigger bounds c{tb.center:F1} s{tb.size:F1}; walking in from 3 m");
                        walkDir = toward; walkTicks = 0; step = 6; Wait(.1); return;
                    case 6:
                        if (mission.Stage != MissionStage.Complete && walkTicks++ < 60) { player.GetComponent<CharacterController>().Move(walkDir * .12f + Vector3.down * .05f); Wait(.05); return; }
                        sb.AppendLine($"after walking into the escape trigger: stage {mission.Stage} (player {player.transform.position:F1})");
                        break;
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
