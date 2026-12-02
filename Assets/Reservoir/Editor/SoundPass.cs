#if UNITY_EDITOR
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    /// <summary>STEP 19: game-wide sound pass (survey + synthesized assets + wiring).</summary>
    public static partial class SoundPass
    {
        public static string Probe()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var sb = new StringBuilder();
            foreach (var c in Object.FindObjectsByType<ArtAudioCue>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(c => c.name))
                sb.AppendLine($"cue {c.name} loop {c.loop} pump {c.stopWithPump} clip {(c.clip ? c.clip.name : "NULL")} src {(c.source ? $"3d {c.source.spatialBlend} vol {c.source.volume} min {c.source.minDistance} max {c.source.maxDistance}" : "null")} at {c.transform.position:F1} parent {(c.transform.parent ? c.transform.parent.name : "-")}");
            foreach (var s in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(s => s.GetComponent<ArtAudioCue>() == null))
                sb.AppendLine($"src {s.name} clip {(s.clip ? s.clip.name : "NULL")} parent {(s.transform.parent ? s.transform.parent.name : "-")}");
            sb.AppendLine("enemies " + Object.FindObjectsByType<EnemyHealth>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length + " valves " + Object.FindObjectsByType<ValveController>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length + " horror " + Object.FindObjectsByType<HorrorEventTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length + " waterzones " + Object.FindObjectsByType<WaterZone>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length + " pickups " + Object.FindObjectsByType<RecoveryPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
            foreach (var h in Object.FindObjectsByType<HorrorEventTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None)) sb.AppendLine("horror " + h.name + " kind " + h.kind);
            var fl = Object.FindAnyObjectByType<PlayerFlashlight>(); sb.AppendLine("flashlight click " + (fl && fl.clickSource ? (fl.clickSource.clip ? fl.clickSource.clip.name : "NULL clip") : "no source"));
            return sb.ToString();
        }
    }
}
#endif
#if UNITY_EDITOR
namespace Reservoir.Editor
{
    public static partial class SoundPass
    {
        public static string EnemyCheck()
        {
            var sb = new System.Text.StringBuilder();
            var ais = UnityEngine.Object.FindObjectsByType<EnemyAI>(UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None);
            sb.AppendLine("EnemyAI " + ais.Length + " with voice " + ais.Count(a => a.GetComponent<EnemyVoice>() != null) + " active " + ais.Count(a => a.gameObject.activeInHierarchy));
            foreach (var h in UnityEngine.Object.FindObjectsByType<EnemyHealth>(UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None).Where(h => h.GetComponentInParent<EnemyAI>(true) == null).Take(8))
                sb.AppendLine("health without AI: " + h.name + " parent " + (h.transform.parent ? h.transform.parent.name : "-") + " activeInHierarchy " + h.gameObject.activeInHierarchy);
            return sb.ToString();
        }
    }
}
#endif
#if UNITY_EDITOR
namespace Reservoir.Editor
{
    /// <summary>Dev-only: play the final level, walk forward, reload, and report what the sound systems did.</summary>
    [UnityEditor.InitializeOnLoad]
    static class SoundPlayCheck
    {
        const string Key = "Reservoir.SoundPlayCheck";
        static readonly System.Text.StringBuilder log = new System.Text.StringBuilder();
        static SoundPlayCheck()
        {
            UnityEditor.EditorApplication.update += Tick;
            UnityEngine.Application.logMessageReceived += (m, s, t) => { if (UnityEditor.SessionState.GetInt(Key, 0) > 0 && (t == UnityEngine.LogType.Error || t == UnityEngine.LogType.Exception) && log.Length < 3000) log.AppendLine(t + ": " + m); };
        }
        public static string Start()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) UnityEditor.SceneManagement.EditorSceneManager.OpenScene(FrontendBuilder.FinalPath);
            UnityEditor.SessionState.SetInt(Key, 1); UnityEditor.SessionState.SetFloat(Key + ".at", 0);
            UnityEditor.EditorApplication.EnterPlaymode();
            return "play → sound check";
        }
        static void Report(string tag)
        {
            var playing = UnityEngine.Object.FindObjectsByType<UnityEngine.AudioSource>(UnityEngine.FindObjectsSortMode.None).Where(s => s.isPlaying).Select(s => s.name + (s.clip ? "(" + s.clip.name + ")" : "")).ToArray();
            var foley = UnityEngine.Object.FindAnyObjectByType<PlayerFoley>(); var vm = UnityEngine.Object.FindAnyObjectByType<PistolViewModel>();
            log.AppendLine(tag + ": playing " + playing.Length + " [" + string.Join(", ", playing.Distinct().Take(14)) + "]");
            log.AppendLine("  steps " + (foley ? foley.Steps + " " + foley.LastSurface + " wade " + (foley.wadeLoop ? foley.wadeLoop.volume.ToString("F2") + "/" + foley.WadeTarget.ToString("F2") + " playing " + foley.wadeLoop.isPlaying : "-") + " inWater " + (foley.hydration && foley.hydration.IsInWater) + " breath " + foley.breathLoop.volume.ToString("F2") + " heart " + foley.heartLoop.volume.ToString("F2") : "no foley") + " | reload events " + (vm ? vm.EventsPlayed + " last " + vm.LastEvent + " state " + vm.State : "-") + " | listener vol " + UnityEngine.AudioListener.volume);
        }
        static void Tick()
        {
            int stage = UnityEditor.SessionState.GetInt(Key, 0);
            if (stage == 0 || !UnityEditor.EditorApplication.isPlaying) return;
            double now = UnityEditor.EditorApplication.timeSinceStartup;
            float at = UnityEditor.SessionState.GetFloat(Key + ".at", 0);
            var w = UnityEngine.Object.FindAnyObjectByType<PlayerWeapon>();
            if (stage == 2 && w != null) { var cc = w.GetComponent<UnityEngine.CharacterController>(); cc.Move((w.transform.forward * 1.8f + UnityEngine.Vector3.down * 2f) * UnityEngine.Time.deltaTime); }
            if (at == 0) { UnityEditor.SessionState.SetFloat(Key + ".at", (float)(now + 6)); return; }
            if (now < at) return;
            float next = 1f;
            try
            {
                switch (stage)
                {
                    case 1:
                        Report("idle");
                        var zone = UnityEngine.Object.FindObjectsByType<WaterZone>(UnityEngine.FindObjectsSortMode.None).Select(z => z.GetComponent<UnityEngine.Collider>()).FirstOrDefault(c => c != null);
                        if (zone != null) { var cc0 = w.GetComponent<UnityEngine.CharacterController>(); cc0.enabled = false; w.transform.position = new UnityEngine.Vector3(zone.bounds.center.x, zone.bounds.min.y + .05f, zone.bounds.center.z); cc0.enabled = true; log.AppendLine("  warped into " + zone.name + " size " + zone.bounds.size.ToString("F1")); }
                        next = 1.3f; break;
                    case 2: Report("after walking"); w.Ammo.RestoreSavedAmmo(0, 30); next = .1f; break;
                    case 3: w.Ammo.BeginReload(); next = 2.6f; break;
                    case 4: Report("after empty reload"); var h = w.GetComponent<PlayerHealth>(); h.TakeDamage(h.CurrentHealth - 15); next = 2.5f; break;
                    case 5: Report("low health"); stage = 99; break;
                }
            }
            catch (System.Exception e) { log.AppendLine("ERROR " + e); stage = 99; }
            if (stage < 99) { UnityEditor.SessionState.SetInt(Key, stage + 1); UnityEditor.SessionState.SetFloat(Key + ".at", (float)(now + next)); return; }
            UnityEditor.SessionState.SetInt(Key, 0);
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, "..", "Logs", "ClaudeBridge")), "play.txt"), log + "\nDONE");
            log.Clear();
            UnityEditor.EditorApplication.ExitPlaymode();
        }
    }
}
#endif
#if UNITY_EDITOR
namespace Reservoir.Editor
{
    public static class DeathProbe
    {
        public static string Run()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) UnityEditor.SceneManagement.EditorSceneManager.OpenScene(FrontendBuilder.FinalPath);
            var sb = new System.Text.StringBuilder();
            foreach (var ai in UnityEngine.Object.FindObjectsByType<EnemyAI>(UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None).Take(4))
            {
                var so = new UnityEditor.SerializedObject(ai); var del = so.FindProperty("deathCleanupDelay");
                var drv = ai.GetComponent<EnemyAnimatorDriver>(); var pres = ai.GetComponent<EnemyPresentation>();
                var anim = drv ? drv.animator : ai.GetComponentInChildren<UnityEngine.Animator>(true);
                string clips = anim && anim.runtimeAnimatorController ? string.Join(",", anim.runtimeAnimatorController.animationClips.Select(c => c.name + ":" + c.length.ToString("F1"))) : "none";
                var smr = ai.GetComponentsInChildren<UnityEngine.SkinnedMeshRenderer>(true);
                sb.AppendLine(ai.name + " delay " + (del != null ? del.floatValue.ToString() : "?") + " driver " + (drv ? "procedural " + drv.proceduralDeath + " generic " + (drv.genericHips ? drv.genericHips.name : "-") : "none") + " pres " + (pres != null) + " human " + (anim && anim.isHuman) + " ctrl " + (anim && anim.runtimeAnimatorController ? anim.runtimeAnimatorController.name : "none") + " clips [" + clips + "] skinned " + smr.Length + " bones " + (smr.Length > 0 ? smr[0].bones.Length : 0) + " colliders " + ai.GetComponentsInChildren<UnityEngine.Collider>(true).Length + " rb " + ai.GetComponentsInChildren<UnityEngine.Rigidbody>(true).Length);
                if (anim) sb.AppendLine("   model " + anim.gameObject.name + " lp " + anim.transform.localPosition + " bones sample: " + string.Join(",", anim.GetComponentsInChildren<UnityEngine.Transform>(true).Select(t => t.name).Where(n => n.ToLower().Contains("spine") || n.ToLower().Contains("hip") || n.ToLower().Contains("pelvis") || n.ToLower().Contains("head") || n.ToLower().Contains("thigh") || n.ToLower().Contains("upperleg")).Take(12)));
            }
            return sb.ToString();
        }
    }
}
#endif
#if UNITY_EDITOR
namespace Reservoir.Editor
{
    public static class BoneProbe
    {
        public static string Run()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) UnityEditor.SceneManagement.EditorSceneManager.OpenScene(FrontendBuilder.FinalPath);
            var drv = UnityEngine.Object.FindAnyObjectByType<EnemyAnimatorDriver>(UnityEngine.FindObjectsInactive.Include);
            var sb = new System.Text.StringBuilder();
            var smr = drv.GetComponentInChildren<UnityEngine.SkinnedMeshRenderer>(true);
            var used = new System.Collections.Generic.HashSet<UnityEngine.Transform>(smr.bones);
            void Walk(UnityEngine.Transform t, int d) { if (d > 14) return; float len = t.childCount > 0 ? UnityEngine.Vector3.Distance(t.position, t.GetChild(0).position) : 0; sb.AppendLine(new string(' ', d) + t.name + (used.Contains(t) ? "" : " (unused)") + " len " + len.ToString("F2") + " y " + t.position.y.ToString("F2")); foreach (UnityEngine.Transform c in t) Walk(c, d + 1); }
            Walk(drv.genericHips.parent != null ? drv.genericHips.parent : drv.genericHips, 0);
            sb.AppendLine("root " + drv.transform.name + " pos " + drv.transform.position + " anim " + drv.animator.transform.name + " scale " + drv.animator.transform.lossyScale + " thighs " + (drv.thighL ? drv.thighL.name : "-") + "/" + (drv.shinL ? drv.shinL.name : "-") + " arms " + (drv.armL ? drv.armL.name : "-"));
            var pres = drv.GetComponent<EnemyPresentation>(); sb.AppendLine("presentation visual " + (pres && pres.visual ? pres.visual.name + " isAncestorOfModel " + drv.animator.transform.IsChildOf(pres.visual) : "-"));
            foreach (var c in drv.GetComponentsInChildren<UnityEngine.Collider>(true)) sb.AppendLine("collider " + c.name + " " + c.GetType().Name + " trigger " + c.isTrigger + " layer " + c.gameObject.layer);
            return sb.ToString();
        }
    }
}
#endif
#if UNITY_EDITOR
namespace Reservoir.Editor
{
    public static class TextProbe
    {
        public static string Run()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) UnityEditor.SceneManagement.EditorSceneManager.OpenScene(FrontendBuilder.FinalPath);
            var sb = new System.Text.StringBuilder();
            foreach (var t in UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>(UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None).Where(t => t.canvas == null || t.canvas.renderMode == UnityEngine.RenderMode.WorldSpace))
            {
                var p = t.transform; string path = p.name; while (p.parent != null) { p = p.parent; path = p.name + "/" + path; }
                sb.AppendLine("TMP " + path + " @" + t.transform.position.ToString("F1") + " size " + t.fontSize + " active " + t.gameObject.activeInHierarchy + " : " + t.text.Replace("\n", " ⏎ "));
            }
            foreach (var r in UnityEngine.Object.FindObjectsByType<UnityEngine.Renderer>(UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None))
            {
                var n = r.name.ToLowerInvariant(); var m = r.sharedMaterial ? r.sharedMaterial.name.ToLowerInvariant() : "";
                if (n.Contains("sign") || n.Contains("label") || n.Contains("notice") || n.Contains("poster") || n.Contains("plate") && !n.Contains("floor") || m.Contains("sign") || m.Contains("label") || m.Contains("notice"))
                    sb.AppendLine("RND " + r.name + " mat " + m + " @" + r.transform.position.ToString("F1") + " parent " + (r.transform.parent ? r.transform.parent.name : "-"));
            }
            return sb.ToString();
        }
    }
}
#endif
