#if UNITY_EDITOR
using System.Collections.Generic;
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
    /// Play-mode check of the floor case notes and the 사건일지 layout (bridge "noteplay" → Logs/ClaudeBridge/play.txt,
    /// Screenshots/CaseNotesFloor): for every note a far shot (OSD marker expected), a near shot looking down at it
    /// ([E] prompt expected), a pickup; then the log on a fresh entry, a locked entry, the last entry and the zoomed page.
    /// </summary>
    [InitializeOnLoad]
    static class CaseNoteProbe
    {
        const string Key = "Reservoir.CaseNoteProbe";
        static double at; static int step; static readonly StringBuilder sb = new StringBuilder();
        static ReservoirFirstPersonController player; static PlayerInteractor interactor; static string dir;
        static List<CaseNote> notes; static readonly List<System.Action> plan = new List<System.Action>();
        static readonly FieldInfo Pitch = typeof(ReservoirFirstPersonController).GetField("pitch", BindingFlags.NonPublic | BindingFlags.Instance);

        static CaseNoteProbe() { EditorApplication.update += Tick; }

        public static string Start()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            SessionState.SetBool(Key, true); at = 0; step = 0; sb.Clear(); plan.Clear();
            EditorApplication.EnterPlaymode();
            return "play → case note probe (play.txt)";
        }

        static void Shot(string n) { ScreenCapture.CaptureScreenshot(Path.Combine(dir, n + ".png")); sb.AppendLine("  shot " + n); }

        /// <summary>Stands the player <paramref name="dist"/> m from the note (clear side, on the NavMesh) looking down at it.</summary>
        static void StandAt(Transform note, float dist)
        {
            Vector3 n = note.position, best = n; float bestErr = float.MaxValue;
            for (int i = 0; i < 16; i++)
            {
                var d = Quaternion.Euler(0, i * 22.5f, 0) * Vector3.forward; var p = n + d * dist;
                if (Physics.Linecast(n + Vector3.up * 1.2f, p + Vector3.up * 1.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                if (!UnityEngine.AI.NavMesh.SamplePosition(p, out var h, .5f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                float err = Mathf.Abs(Vector3.Distance(new Vector3(h.position.x, 0, h.position.z), new Vector3(n.x, 0, n.z)) - dist) + Mathf.Abs(h.position.y - n.y);
                if (err < bestErr) { bestErr = err; best = h.position; }
            }
            var cc = player.GetComponent<CharacterController>(); cc.enabled = false;
            player.transform.position = best + Vector3.up * .05f;
            var flat = new Vector3(n.x - best.x, 0, n.z - best.z); if (flat.sqrMagnitude > .001f) player.transform.rotation = Quaternion.LookRotation(flat);
            var cam = player.PlayerCamera;
            Physics.SyncTransforms();
            float pitch = Mathf.Atan2(cam.transform.position.y - n.y, Mathf.Max(.1f, flat.magnitude)) * Mathf.Rad2Deg;
            Pitch.SetValue(player, pitch); cam.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            cc.enabled = true; Physics.SyncTransforms();
        }

        static void Build()
        {
            player = Object.FindAnyObjectByType<ReservoirFirstPersonController>(); interactor = player.GetComponent<PlayerInteractor>();
            dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "CaseNotesFloor")); Directory.CreateDirectory(dir);
            notes = Object.FindObjectsByType<CaseNote>(FindObjectsSortMode.None).OrderBy(n => n.noteId).ToList();
            sb.AppendLine($"notes {notes.Count}: " + string.Join(", ", notes.Select(n => $"{n.noteId} y {n.transform.position.y:0.00} up·n {Vector3.Dot(-n.transform.forward, Vector3.up):0.00}")));
            foreach (var e in Object.FindObjectsByType<EnemyAI>()) e.enabled = false;   // keep the residents out of the pictures

            foreach (var note in notes)
            {
                var nt = note;
                plan.Add(() => StandAt(nt.transform, 5f));
                plan.Add(() =>
                {
                    var b = nt.GetComponent<CaseNoteBeacon>();
                    sb.AppendLine($"{nt.noteId} far {Vector3.Distance(player.PlayerCamera.transform.position, nt.transform.position):0.0} m: marker {(b != null && b.MarkerVisible)}");
                    Shot(nt.noteId + "_far");
                });
                plan.Add(() => StandAt(nt.transform, 1.3f));
                plan.Add(() =>
                {
                    sb.AppendLine($"{nt.noteId} near: prompt \"{interactor.CurrentPrompt}\"");
                    Shot(nt.noteId + "_near");
                });
                if (nt.noteId != "b3_arrive")
                    plan.Add(() =>
                    {
                        bool ok = interactor.InteractCurrent();
                        sb.AppendLine($"{nt.noteId} pickup {ok}, log unlocked {IncidentLog.Current?.UnlockedCount}");
                    });
            }
            plan.Add(() => { sb.AppendLine("log entries unlocked " + IncidentLog.Current.UnlockedCount); IncidentLog.Current.SetOpen(true); });
            plan.Add(() => { sb.AppendLine($"log open {IncidentLog.Current.IsOpen}, selected {IncidentLog.Current.Selected}"); Shot("log_fresh"); });
            plan.Add(() => IncidentLog.Current.Select(5));
            plan.Add(() => Shot("log_locked"));
            plan.Add(() =>
            {
                var subs = Object.FindAnyObjectByType<StorySubtitles>(FindObjectsInactive.Include);
                foreach (var e in IncidentLog.Entries) if (e.unlock != null) subs.MarkSpoken(e.unlock);
            });
            plan.Add(() => IncidentLog.Current.Select(5));
            plan.Add(() => Shot("log_last"));
            plan.Add(() => IncidentLog.Current.Select(3));
            plan.Add(() => Shot("log_sighting"));
            plan.Add(() => { IncidentLog.Current.Select(4); typeof(IncidentLog).GetMethod("ShowZoom", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(IncidentLog.Current, null); });
            plan.Add(() => Shot("log_zoom"));
        }

        static void Tick()
        {
            if (!SessionState.GetBool(Key, false) || !EditorApplication.isPlaying) return;
            if (at == 0) { at = EditorApplication.timeSinceStartup + 5; return; }
            if (EditorApplication.timeSinceStartup < at) return;
            at = EditorApplication.timeSinceStartup + 1.2;
            try
            {
                var gsm = GameStateManager.Instance;
                if (gsm != null && gsm.IsReady && gsm.State != ReservoirGameState.Playing && !(IncidentLog.Current != null && IncidentLog.Current.IsOpen)) gsm.SetState(ReservoirGameState.Playing);
                if (step == 0) Build();
                bool logOpen = IncidentLog.Current != null && IncidentLog.Current.IsOpen;
                if (!logOpen && !player.InputCaptured) player.SetCursorCaptured(true);   // the editor's Game view may not have focus
                if (step < plan.Count) { plan[step++].Invoke(); return; }
            }
            catch (System.Exception e) { sb.AppendLine("ERROR " + e); }
            SessionState.SetBool(Key, false);
            File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "ClaudeBridge", "play.txt")), sb + "\nDONE");
            EditorApplication.ExitPlaymode();
        }
    }
}
#endif
