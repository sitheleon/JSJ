#if UNITY_EDITOR
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    /// <summary>STEP 20: physical (ragdoll) deaths for the final level's residents; corpses stay where they fall.</summary>
    public static class EnemyDeathPass
    {
        [MenuItem("Reservoir/STEP 20/Apply Ragdoll Deaths")]
        static void Menu() => Debug.Log(Apply());

        static Transform Bone(Transform root, string exact, string fallback)
        {
            var all = root.GetComponentsInChildren<Transform>(true);
            return all.FirstOrDefault(t => t.name == exact) ?? all.FirstOrDefault(t => t.name.ToLowerInvariant().Contains(fallback));
        }

        public static string Apply()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var sb = new StringBuilder(); int n = 0, missing = 0;
            foreach (var drv in Object.FindObjectsByType<EnemyAnimatorDriver>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var model = drv.animator != null ? drv.animator.transform : drv.transform;
                var rag = drv.GetComponent<EnemyRagdoll>(); if (rag == null) rag = drv.gameObject.AddComponent<EnemyRagdoll>();
                rag.health = drv.health != null ? drv.health : drv.GetComponent<EnemyHealth>(); rag.animator = drv.animator;
                rag.pelvis = Bone(model, "_rootJoint", "spinebase"); rag.chest = Bone(model, "chest_03", "chest"); rag.head = Bone(model, "head_05", "head");
                rag.upperArmL = Bone(model, "Arm.L_09", "arm.l"); rag.forearmL = Bone(model, "Forearm.L_010", "forearm.l");
                rag.upperArmR = Bone(model, "Arm.R_022", "arm.r"); rag.forearmR = Bone(model, "Forearm.R_023", "forearm.r");
                rag.thighL = Bone(model, "leg.L_036", "leg.l"); rag.shinL = Bone(model, "sheen.L_037", "sheen.l");
                rag.thighR = Bone(model, "leg.R_041", "leg.r"); rag.shinR = Bone(model, "sheen.R_042", "sheen.r");
                if (new[] { rag.pelvis, rag.chest, rag.head, rag.thighL, rag.thighR }.Any(b => b == null)) missing++;
                drv.proceduralDeath = false;
                if (rag.health != null) { var hs = new SerializedObject(rag.health); var dod = hs.FindProperty("disableOnDeath"); if (dod != null && dod.boolValue) { dod.boolValue = false; hs.ApplyModifiedPropertiesWithoutUndo(); sb.AppendLine("disableOnDeath off: " + drv.name); } }
                var ai = drv.GetComponent<EnemyAI>();
                if (ai != null) { var so = new SerializedObject(ai); so.FindProperty("deathCleanupDelay").floatValue = 0f; so.ApplyModifiedPropertiesWithoutUndo(); }
                EditorUtility.SetDirty(rag); EditorUtility.SetDirty(drv);
                n++;
                if (n == 1)
                {
                    var pres = drv.GetComponent<EnemyPresentation>();
                    sb.AppendLine("old presentation visual " + (pres && pres.visual ? pres.visual.name + " active " + pres.visual.gameObject.activeInHierarchy + " renderers on " + pres.visual.GetComponentsInChildren<Renderer>().Count(r => r.enabled) : "-"));
                }
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            sb.AppendLine($"ragdoll on {n} enemies, missing bones {missing}; corpses persist");
            return sb.ToString();
        }
    }

    /// <summary>Dev-only: play, put the camera in front of a resident, kill it with a body shot, capture the fall.</summary>
    [InitializeOnLoad]
    static class RagdollPlayShots
    {
        const string Key = "Reservoir.RagdollPlayShots";
        static readonly StringBuilder log = new StringBuilder();
        static RagdollPlayShots()
        {
            EditorApplication.update += Tick;
            Application.logMessageReceived += (m, s, t) => { if (SessionState.GetInt(Key, 0) > 0 && (t == LogType.Error || t == LogType.Exception) && log.Length < 3000) log.AppendLine(t + ": " + m); };
        }
        public static string Start(bool head = false)
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath);
            SessionState.SetInt(Key, 1); SessionState.SetFloat(Key + ".at", 0); SessionState.SetBool(Key + ".head", head);
            EditorApplication.EnterPlaymode();
            return "play → ragdoll shots";
        }
        static EnemyHealth target;
        static void Shot(string name)
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "Ragdoll"));
            Directory.CreateDirectory(dir);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
            var rag = target != null ? target.GetComponent<EnemyRagdoll>() : null;
            log.AppendLine(name + " ragdoll " + (rag ? "active " + rag.Active + " settled " + rag.Settled + " fallSounds " + rag.Impacts + " bodies " + rag.Bodies.Count + " pelvis y " + (rag.pelvis ? rag.pelvis.position.y.ToString("F2") : "-") + " head y " + (rag.head ? rag.head.position.y.ToString("F2") : "-") : "none") + " exists " + (target != null));
        }
        static void Tick()
        {
            int stage = SessionState.GetInt(Key, 0);
            if (stage == 0 || !EditorApplication.isPlaying) return;
            double now = EditorApplication.timeSinceStartup; float at = SessionState.GetFloat(Key + ".at", 0);
            if (at == 0) { SessionState.SetFloat(Key + ".at", (float)(now + 5)); return; }
            if (now < at) return;
            float next = .3f;
            try
            {
                switch (stage)
                {
                    case 1:
                    {
                        var player = Object.FindAnyObjectByType<PlayerWeapon>();
                        target = Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None).Where(e => !e.IsDead).OrderBy(e => Vector3.Distance(e.transform.position, player.transform.position)).First();
                        foreach (var other in Object.FindObjectsByType<EnemyAI>(FindObjectsSortMode.None)) if (other.gameObject != target.gameObject) other.gameObject.SetActive(false);
                        var ai = target.GetComponent<EnemyAI>(); if (ai != null && ai.Agent != null) ai.Agent.enabled = false; if (ai != null) ai.enabled = false;
                        var cc = player.GetComponent<CharacterController>(); cc.enabled = false;
                        var fwd = target.transform.forward; fwd.y = 0; fwd.Normalize();
                        player.transform.position = target.transform.position + fwd * 4.2f;
                        player.transform.rotation = Quaternion.LookRotation(-fwd);
                        cc.enabled = true;
                        var ctrl = player.GetComponent<ReservoirFirstPersonController>();
                        typeof(ReservoirFirstPersonController).GetField("pitch", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(ctrl, 8f);
                        log.AppendLine("target " + target.name + " at " + target.transform.position);
                        next = .8f; break;
                    }
                    case 2: Shot("0_before"); { var col = target.GetComponentsInChildren<EnemyHitbox>().FirstOrDefault(h => h.Region == (SessionState.GetBool(Key + ".head", false) ? HitRegion.Head : HitRegion.Body)); var hb = col != null ? col : target.GetComponentInChildren<EnemyHitbox>(); for (int i = 0; i < 20 && !target.IsDead; i++) hb.ApplyHit(hb.transform.position); } next = .05f; break;
                    case 3: Shot("1_t0.05"); next = .25f; break;
                    case 4: Shot("2_t0.3"); next = .4f; break;
                    case 5: Shot("3_t0.7"); next = 1.3f; break;
                    case 6: Shot("4_t2.0"); next = 4.5f; break;
                    case 7: Shot("5_settled"); next = .5f; break;
                    case 8:
                    {
                        var rag = target.GetComponent<EnemyRagdoll>(); var c = rag.pelvis.position;
                        var go = new GameObject("CorpseCam"); var cam = go.AddComponent<Camera>(); cam.depth = 100; cam.nearClipPlane = .02f; cam.fieldOfView = 55;
                        go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = false;
                        go.transform.position = c + new Vector3(1.6f, 1.5f, 1.2f); go.transform.LookAt(c + Vector3.up * .1f);
                        var l = new GameObject("CorpseLight").AddComponent<Light>(); l.type = LightType.Spot; l.range = 6; l.spotAngle = 60; l.intensity = 4; l.transform.SetParent(go.transform, false);
                        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "Ragdoll"));
                        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "6_corpse_close.png"));
                        next = .5f; break;
                    }
                    case 9: stage = 99; break;
                }
            }
            catch (System.Exception e) { log.AppendLine("ERROR " + e); stage = 99; }
            if (stage < 99) { SessionState.SetInt(Key, stage + 1); SessionState.SetFloat(Key + ".at", (float)(now + next)); return; }
            SessionState.SetInt(Key, 0);
            File.WriteAllText(Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "ClaudeBridge")), "play.txt"), log + "\nDONE");
            log.Clear();
            EditorApplication.ExitPlaymode();
        }
    }
}
#endif
