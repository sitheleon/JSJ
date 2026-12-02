#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    /// <summary>
    /// STEP 14 — replaces every enemy body in Level_Reservoir_Final with the "Smily horror monster" glb
    /// (Sketchfab, Bento, CC-BY 4.0). Generic rig with a single animation:
    ///  · the clip is copied as a looping asset and reused for idle / walk / run / attack at different playback rates
    ///  · hitboxes track the bones head_05 / chest_03 / spinebase_01 (EnemyAnimatorDriver generic mode)
    ///  · no death clip → the driver freezes the pose and topples the body
    /// Re-runnable (replaces MonsterBody / MixamoBody).
    /// </summary>
    public static class MonsterEnemyPass
    {
        public const string ModelPath = "Assets/_Game/Characters/Monster/smily_horror_monster.glb";
        const string Dir = "Assets/_Game/Characters/Monster";
        const string LoopClipPath = Dir + "/Monster_Loop.anim";
        const string ControllerPath = Dir + "/Monster.controller";
        public const float TargetHeight = 2.0f;
        const string BodyName = "MonsterBody";

        [MenuItem("Reservoir/STEP 14/Apply Monster Enemies")]
        public static void Menu()
        {
            string result;
            try { result = Apply(); }
            catch (Exception e) { result = e.Message; Debug.LogError("[STEP14] " + e); }
            Debug.Log("[STEP14] " + result);
            EditorUtility.DisplayDialog("Reservoir STEP 14", result, "OK");
        }

        public static string Apply()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model == null) throw new InvalidOperationException(ModelPath + " not found (or not imported by glTFast).");
            var source = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (source == null)
                throw new InvalidOperationException("No AnimationClip in the glb. Set the glTF importer's Animation to 'Mecanim' and reimport.");

            var clip = LoopClip(source);
            var controller = BuildController(clip);

            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath)
            {
                for (int i = 0; i < SceneManager.sceneCount; i++)
                    if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save the open scene(s) first.");
                EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            }

            int swapped = 0;
            string bones = "";
            foreach (var ai in Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (SwapBody(ai, model, controller, ref bones)) swapped++;

            WriteCredits();
            var scene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return $"{swapped} enemies → smily_horror_monster (clip '{source.name}' {source.length:0.00}s, looped). Bones: {bones}";
        }

        /// <summary>Imported glTF clips are read-only sub-assets; copy one into a looping .anim.</summary>
        static AnimationClip LoopClip(AnimationClip source)
        {
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(LoopClipPath);
            if (existing != null) AssetDatabase.DeleteAsset(LoopClipPath);
            var clip = Object.Instantiate(source);
            clip.name = "Monster_Loop";
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            clip.wrapMode = WrapMode.Loop;
            AssetDatabase.CreateAsset(clip, LoopClipPath);
            return clip;
        }

        static AnimatorController BuildController(AnimationClip clip)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null) AssetDatabase.DeleteAsset(ControllerPath);
            var c = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            c.AddParameter("Speed", AnimatorControllerParameterType.Float);
            c.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            c.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            c.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            var sm = c.layers[0].stateMachine;

            // One clip, three playback rates: slow sway when idle, normal while walking, frantic while running.
            var loco = c.CreateBlendTreeInController("Locomotion", out var tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.children = new[]
            {
                new ChildMotion { motion = clip, threshold = 0f, timeScale = .45f },
                new ChildMotion { motion = clip, threshold = 1.3f, timeScale = .8f },
                new ChildMotion { motion = clip, threshold = 3.6f, timeScale = 1.2f },
            };
            sm.defaultState = loco;

            var attack = sm.AddState("Attack");
            attack.motion = clip;
            attack.speed = 2.6f; // a fast lunge of the same motion (jaw + arms)
            var toAttack = loco.AddTransition(attack);
            toAttack.AddCondition(AnimatorConditionMode.If, 0, "Attack");
            toAttack.hasExitTime = false; toAttack.duration = .08f;
            var fromAttack = attack.AddTransition(loco);
            fromAttack.hasExitTime = true; fromAttack.exitTime = .35f; fromAttack.duration = .15f;

            var hit = sm.AddState("Hit");
            hit.motion = clip;
            hit.speed = 3.5f;
            foreach (var from in new[] { loco, attack })
            {
                var t = from.AddTransition(hit);
                t.AddCondition(AnimatorConditionMode.If, 0, "Hit");
                t.hasExitTime = false; t.duration = .05f;
            }
            var back = hit.AddTransition(loco);
            back.hasExitTime = true; back.exitTime = .12f; back.duration = .1f;
            EditorUtility.SetDirty(c);
            return c;
        }

        static bool SwapBody(EnemyAI ai, GameObject model, AnimatorController controller, ref string boneReport)
        {
            var root = ai.transform;
            foreach (var old in new[] { BodyName, "MixamoBody" })
            {
                var t = root.Find(old);
                if (t == null) continue;
                if (old == BodyName) Object.DestroyImmediate(t.gameObject);
                else { t.gameObject.SetActive(false); Record(t.gameObject); }
            }

            // Procedural ArtPass resident (pre-STEP 10 scenes): hide it and keep its audio cues.
            var presentation = ai.GetComponent<EnemyPresentation>();
            ArtAudioCue attackCue = null, hitCue = null;
            if (presentation != null)
            {
                attackCue = presentation.attackCue; hitCue = presentation.hitCue;
                if (presentation.visual != null) { presentation.visual.gameObject.SetActive(false); Record(presentation.visual.gameObject); }
                presentation.enabled = false;
                Record(presentation);
            }

            var body = (GameObject)PrefabUtility.InstantiatePrefab(model, root.gameObject.scene);
            body.name = BodyName;
            body.transform.SetParent(root, false);
            body.transform.localPosition = Vector3.zero;
            body.transform.localRotation = Quaternion.identity;
            body.transform.localScale = Vector3.one;

            // Scale to TargetHeight and stand the feet on the enemy's pivot.
            var renderers = body.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) { Object.DestroyImmediate(body); return false; }
            var b = renderers.Select(r => r.bounds).Aggregate((x, y) => { x.Encapsulate(y); return x; });
            float s = TargetHeight / Mathf.Max(b.size.y, .01f);
            body.transform.localScale = Vector3.one * s;
            b = renderers.Select(r => r.bounds).Aggregate((x, y) => { x.Encapsulate(y); return x; });
            var footOffset = root.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z));
            body.transform.localPosition = -new Vector3(footOffset.x, footOffset.y, footOffset.z);
            foreach (var r in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                r.updateWhenOffscreen = false;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }

            // Animator on the glTF root (clip curve paths are relative to it).
            var animator = body.GetComponent<Animator>();
            if (animator == null) animator = body.AddComponent<Animator>();
            animator.avatar = null;
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // the procedural gait is additive: bones must be rewritten every frame
            // Legacy Animation component from older glTF imports would fight the Animator.
            var legacy = body.GetComponent<Animation>();
            if (legacy != null) Object.DestroyImmediate(legacy);

            Transform Bone(string name) => body.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name)
                                           ?? body.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith(name.Split('_')[0]));
            var head = Bone("head_05");
            var chest = Bone("chest_03");
            var hips = Bone("spinebase_01");
            if (string.IsNullOrEmpty(boneReport))
                boneReport = $"head={(head ? head.name : "-")}, chest={(chest ? chest.name : "-")}, hips={(hips ? hips.name : "-")}, scale={s:0.###}";

            var driver = ai.GetComponent<EnemyAnimatorDriver>();
            if (driver == null) driver = ai.gameObject.AddComponent<EnemyAnimatorDriver>();
            driver.animator = animator;
            driver.ai = ai;
            driver.health = ai.GetComponent<EnemyHealth>();
            if (attackCue != null) driver.attackCue = attackCue;
            if (hitCue != null) driver.hitCue = hitCue;
            driver.genericHead = head;
            driver.genericChest = chest;
            driver.genericHips = hips;
            driver.proceduralDeath = true;
            // The glb has no walk cycle: legs step procedurally in sync with the distance travelled.
            driver.thighL = Bone("leg.L_036"); driver.thighR = Bone("leg.R_041");
            driver.shinL = Bone("sheen.L_037"); driver.shinR = Bone("sheen.R_042");
            driver.armL = Bone("Arm.L_09"); driver.armR = Bone("Arm.R_022");
            foreach (var box in ai.GetComponentsInChildren<EnemyHitbox>(true))
            {
                if (box.Region == HitRegion.Head) driver.headHitbox = box.transform;
                else driver.bodyHitbox = box.transform;
                foreach (var mr in box.GetComponentsInChildren<MeshRenderer>(true)) { mr.enabled = false; Record(mr); }
            }
            Record(driver);

            // Keep the corpse on screen for the topple instead of disabling it instantly.
            var health = driver.health;
            if (health != null)
            {
                var hs = new SerializedObject(health);
                var p = hs.FindProperty("disableOnDeath");
                if (p != null) { p.boolValue = false; hs.ApplyModifiedPropertiesWithoutUndo(); Record(health); }
            }
            var aiSo = new SerializedObject(ai);
            var cleanup = aiSo.FindProperty("deathCleanupDelay");
            if (cleanup != null) { cleanup.floatValue = 6f; aiSo.ApplyModifiedPropertiesWithoutUndo(); Record(ai); }
            return true;
        }

        /// <summary>Close-ups of a few enemies with the clip sampled at different times (edit mode has no Animator update).</summary>
        public static string CaptureShots()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath)
                EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(LoopClipPath);
            string dir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "Screenshots", "Monster"));
            System.IO.Directory.CreateDirectory(dir);
            var go = new GameObject("MonsterReviewCamera") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 60f; cam.nearClipPlane = .05f; cam.farClipPlane = 60f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.09f, .14f, .15f);
            var data = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            data.renderPostProcessing = true; data.volumeLayerMask = ~0;
            var light = new GameObject("MonsterReviewLight") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Light>();
            light.type = LightType.Point; light.range = 8f; light.intensity = 3f;
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            int n = 0;
            try
            {
                var enemies = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                                    .Where(e => e.transform.Find(BodyName) != null).OrderBy(e => e.transform.position.z).ToList();
                foreach (var (ai, i) in enemies.Where((e, k) => k % Math.Max(1, enemies.Count / 3) == 0).Take(3).Select((e, k) => (e, k)))
                {
                    var body = ai.transform.Find(BodyName).gameObject;
                    if (clip != null) clip.SampleAnimation(body, clip.length * (.2f + .3f * i));
                    var p = ai.transform.position;
                    var eye = p + ai.transform.forward * 2.6f + Vector3.up * 1.5f;
                    go.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(p + Vector3.up * 1.1f - eye));
                    light.transform.position = eye + Vector3.up * .5f;
                    var request = new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = rt };
                    if (UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(cam, request)) UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(cam, request);
                    else { cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; }
                    var prev = RenderTexture.active; RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = prev;
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, $"m{i}_{ai.name}.png"), tex.EncodeToPNG());
                    n++;
                }
            }
            finally
            {
                Object.DestroyImmediate(go); Object.DestroyImmediate(light.gameObject);
                rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
            }
            // Shots must not leave sampled poses in the saved scene.
            EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            return "monster shots: " + n + " → Screenshots/Monster";
        }

        static void WriteCredits()
        {
            const string path = Dir + "/CREDITS.md";
            if (System.IO.File.Exists(path)) return;
            System.IO.File.WriteAllText(path,
                "# Enemy model\n\n- \"Smily horror monster\" by Bento — https://sketchfab.com/3d-models/smily-horror-monster-3d3fc31eddaa409a8f2df564823154e1\n" +
                "  License: CC BY 4.0 — https://creativecommons.org/licenses/by/4.0/\n");
            AssetDatabase.ImportAsset(path);
        }

        static void Record(Object o)
        {
            EditorUtility.SetDirty(o);
            if (PrefabUtility.IsPartOfPrefabInstance(o)) PrefabUtility.RecordPrefabInstancePropertyModifications(o);
        }
    }
}
#endif
