#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    /// <summary>
    /// 2026-12-05 "존나 무섭게": installs <see cref="FearDirector"/> on the player of the final level
    /// (proximity fear: flashlight stutter, heartbeat, HR, stress grade, glitches; quiet-time haunts: footsteps behind,
    /// breath, torch death with a figure, apparitions at the edge of view, distant screams).
    /// Re-runnable: Gameplay/FR_Fear holds the phantom body and the haunt audio and is replaced on the next run.
    /// </summary>
    public static partial class FloorLayoutPass
    {
        const string FrRoot = "FR_Fear";

        [MenuItem("Reservoir/Feedback/Apply Fear Pass")]
        static void FearMenu() => Debug.Log(ApplyFear());

        public static string ApplyFear()
        {
            log.Clear();
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var scene = SceneManager.GetActiveScene();
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            gameplay = all.FirstOrDefault(t => t.name == GameplayName);
            if (gameplay == null) return "STEP 21 gameplay root not found";
            var player = Object.FindAnyObjectByType<PlayerHealth>(FindObjectsInactive.Include);
            if (player == null) return "no player";
            Backup(scene.path);

            { var o = gameplay.Find(FrRoot); if (o != null) Object.DestroyImmediate(o.gameObject); }
            var group = new GameObject(FrRoot).transform; group.SetParent(gameplay, false);

            var template = EnemyTemplate();
            GameObject phantom = null;
            if (template != null)
            {
                phantom = Object.Instantiate(template.gameObject, group); phantom.name = "FR_Phantom"; phantom.SetActive(true);
                for (int pass = 0; pass < 3; pass++)
                    foreach (var c in phantom.GetComponentsInChildren<Component>(true).Reverse())
                    {
                        if (c == null || c is Transform || c is Animator || c is Renderer || c is MeshFilter) continue;
                        bool behaviour = c is MonoBehaviour;
                        if (pass == 0 && !behaviour) continue;
                        if (behaviour || c is AudioLowPassFilter || c is AudioHighPassFilter || c is AudioReverbFilter || c is AudioDistortionFilter || c is AudioEchoFilter || c is AudioChorusFilter) { Object.DestroyImmediate(c); continue; }
                        if (pass > 0 && (c is NavMeshAgent || c is Collider || c is Rigidbody || c is AudioSource || c is CharacterJoint || c is NavMeshObstacle)) Object.DestroyImmediate(c);
                    }
                // only the visible monster: the primitive placeholder parts and the hidden rig stay off
                foreach (Transform t in phantom.transform) if (t.name != "MonsterBody") t.gameObject.SetActive(false);
                phantom.transform.position = Vector3.down * 500f;
                phantom.SetActive(false);
            }
            log.AppendLine("phantom " + (phantom != null ? "from " + template.name : "NONE"));

            var audio = Child(group, "FR_Haunt_Audio", Vector3.zero);
            var src = Src(audio, 1f, 1f, .6f, 34f);
            src.spatialBlend = 1f; src.rolloffMode = AudioRolloffMode.Logarithmic; src.minDistance = 1.2f; src.maxDistance = 40f; src.priority = 40;

            var voice = template != null ? template.GetComponent<EnemyVoice>() : null;
            var fd = player.GetComponent<FearDirector>() ?? player.gameObject.AddComponent<FearDirector>();
            fd.health = player;
            fd.flashlight = player.GetComponent<PlayerFlashlight>();
            fd.bodycam = player.GetComponent<BodycamCamera>();
            fd.overlay = Object.FindAnyObjectByType<BodycamOverlay>(FindObjectsInactive.Include);
            var fp = player.GetComponent<ReservoirFirstPersonController>();
            fd.view = fp != null ? fp.PlayerCamera : player.GetComponentInChildren<Camera>(true);
            fd.phantom = phantom;
            fd.source = src;
            fd.steps = voice != null && voice.steps != null && voice.steps.Length > 0 ? voice.steps : FeedbackSounds.Steps();
            fd.breaths = new[] { FeedbackSounds.CloseBreath() };
            fd.growls = voice != null && voice.idle != null ? voice.idle.Where(c => c != null).ToArray() : new AudioClip[0];
            var distant = new List<AudioClip> { FeedbackSounds.DistantScream(), FeedbackSounds.Slam() };
            distant.AddRange(FeedbackSounds.Shrieks());
            fd.distant = distant.Where(c => c != null).Distinct().ToArray();
            fd.stings = FeedbackSounds.Stings();

            log.AppendLine($"FearDirector on {player.name}: flashlight {fd.flashlight != null}, overlay {fd.overlay != null}, view {(fd.view != null ? fd.view.name : "NONE")}, " +
                           $"steps {fd.steps.Length}, breaths {fd.breaths.Length}, growls {fd.growls.Length}, distant {fd.distant.Length}, stings {fd.stings.Length}");

            EditorUtility.SetDirty(fd);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return log.ToString();
        }
    }
}
#endif
