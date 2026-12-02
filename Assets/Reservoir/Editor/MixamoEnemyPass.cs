#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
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
    /// STEP 10 — replaces every enemy body in Level_Reservoir_Final with Mixamo humanoid characters.
    /// Put files in Assets/_Game/Characters/Mixamo:
    ///   · one or more characters  (FBX for Unity, With Skin, T-pose)       e.g. Zombie_Warzombie.fbx
    ///   · animations (FBX for Unity, Without Skin), role from the file name:
    ///       idle · walk · run · attack · death/dying · hit/reaction       e.g. Zombie_Walk.fbx
    /// Required: ≥1 character, walk, attack. Optional: idle, run, death, hit.
    /// </summary>
    public static class MixamoEnemyPass
    {
        public static readonly string[] Folders = { "Assets/_Game/Characters/Mixamo", "Assets/_Game/Mixamo" };
        static string Folder = Folders[0];
        static string ControllerPath => Folder + "/EnemyHumanoid.controller";
        const float TargetHeight = 1.8f;

        static readonly string[] Roles = { "idle", "walk", "run", "attack", "death", "hit" };

        [MenuItem("Reservoir/STEP 10/Apply Mixamo Enemies")]
        public static void Menu()
        {
            string result;
            try { result = Apply(); }
            catch (Exception e) { result = e.Message; Debug.LogError("[STEP10] " + e); }
            Debug.Log("[STEP10] " + result);
            EditorUtility.DisplayDialog("Reservoir STEP 10", result, "OK");
        }

        public static string Apply()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save the open scene(s) first.");
            Folder = Folders.FirstOrDefault(f => AssetDatabase.IsValidFolder(f) && Directory.GetFiles(f, "*.fbx", SearchOption.AllDirectories).Length > 0) ?? Folders[0];
            if (!AssetDatabase.IsValidFolder(Folder))
                throw new InvalidOperationException($"{Folder} 폴더가 없습니다. Mixamo FBX를 Assets/_Game/Mixamo 또는 Assets/_Game/Characters/Mixamo에 넣어 주세요.");

            var fbxPaths = Directory.GetFiles(Folder, "*.fbx", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/')).ToList();
            var characters = new List<string>();
            var clips = new Dictionary<string, string>();
            foreach (var path in fbxPaths)
            {
                string role = RoleOf(Path.GetFileNameWithoutExtension(path));
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                bool hasMesh = go != null && go.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(s => s.sharedMesh != null && s.sharedMesh.vertexCount > 0);
                if (hasMesh && role == null) characters.Add(path);
                else if (role != null && !clips.ContainsKey(role)) clips[role] = path;
            }
            var missing = new List<string>();
            if (characters.Count == 0) missing.Add("캐릭터 FBX (With Skin)");
            if (!clips.ContainsKey("walk")) missing.Add("walk 애니메이션");
            if (!clips.ContainsKey("attack")) missing.Add("attack 애니메이션");
            if (missing.Count > 0)
                throw new InvalidOperationException("필요한 파일이 없습니다: " + string.Join(", ", missing) +
                    $"\n{Folder} 안의 FBX: " + (fbxPaths.Count == 0 ? "(없음)" : string.Join(", ", fbxPaths.Select(Path.GetFileName))));

            // 1. Characters: humanoid avatars, extracted textures (URP material import picks them up).
            var avatars = new List<(GameObject model, Avatar avatar)>();
            foreach (var path in characters)
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                bool changed = false;
                if (importer.animationType != ModelImporterAnimationType.Human) { importer.animationType = ModelImporterAnimationType.Human; changed = true; }
                if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel) { importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; changed = true; }
                if (importer.importAnimation) { importer.importAnimation = false; changed = true; }
                if (importer.materialImportMode != ModelImporterMaterialImportMode.ImportStandard) { importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; changed = true; }
                if (changed) importer.SaveAndReimport();
                string texDir = Path.GetDirectoryName(path).Replace('\\', '/') + "/" + Path.GetFileNameWithoutExtension(path) + "_Textures";
                if (!AssetDatabase.IsValidFolder(texDir))
                {
                    AssetDatabase.CreateFolder(Path.GetDirectoryName(texDir).Replace('\\', '/'), Path.GetFileName(texDir));
                    importer.ExtractTextures(texDir);
                    AssetDatabase.Refresh();
                    importer.SaveAndReimport();
                }
                FixMaterials(path);
                var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
                if (avatar == null || !avatar.isValid || !avatar.isHuman)
                    throw new InvalidOperationException(Path.GetFileName(path) + ": 휴머노이드 아바타를 만들 수 없습니다. Mixamo 'FBX for Unity'로 받았는지 확인하세요.");
                avatars.Add((AssetDatabase.LoadAssetAtPath<GameObject>(path), avatar));
            }

            // 2. Animations retargeted through the first character's avatar.
            var loaded = new Dictionary<string, AnimationClip>();
            foreach (var (role, path) in clips)
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importer.sourceAvatar = avatars[0].avatar;
                importer.importAnimation = true;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                var defaults = importer.defaultClipAnimations;
                if (defaults.Length == 0) throw new InvalidOperationException(Path.GetFileName(path) + ": 애니메이션이 없습니다.");
                var clip = defaults[0];
                clip.name = "Enemy_" + role;
                bool loop = role == "idle" || role == "walk" || role == "run";
                clip.loopTime = loop;
                clip.loopPose = loop;
                clip.lockRootRotation = true;
                clip.keepOriginalOrientation = true;
                clip.lockRootHeightY = role != "death";
                clip.keepOriginalPositionY = true;
                clip.lockRootPositionXZ = true;
                clip.keepOriginalPositionXZ = true;
                importer.clipAnimations = new[] { clip };
                importer.SaveAndReimport();
                var anim = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
                if (anim != null) loaded[role] = anim;
            }

            var controller = BuildController(loaded);

            // 3. Swap bodies in the Final scene.
            EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            int swapped = 0, index = 0;
            foreach (var ai in Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include))
            {
                var (model, avatar) = avatars[index++ % avatars.Count];
                if (SwapBody(ai, model, avatar, controller)) swapped++;
            }
            var scene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return $"{swapped} enemies → Mixamo ({characters.Count} character(s)); clips: {string.Join(", ", loaded.Keys)}." +
                   (loaded.ContainsKey("death") ? "" : " (death 애니메이션이 없어 쓰러지는 연출 없이 사라집니다)");
        }

        static string RoleOf(string fileName)
        {
            string n = fileName.ToLowerInvariant();
            if (n.Contains("death") || n.Contains("dying") || n.Contains("die")) return "death";
            if (n.Contains("attack") || n.Contains("bite") || n.Contains("punch") || n.Contains("scream")) return "attack";
            if (n.Contains("hit") || n.Contains("reaction") || n.Contains("react")) return "hit";
            if (n.Contains("run") || n.Contains("sprint")) return "run";
            if (n.Contains("walk")) return "walk";
            if (n.Contains("idle")) return "idle";
            return null;
        }

        /// <summary>Ensures every embedded material uses URP Lit (Mixamo ships Standard-style materials).</summary>
        static void FixMaterials(string fbx)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(fbx);
            var urp = Shader.Find("Universal Render Pipeline/Lit");
            string matDir = Path.GetDirectoryName(fbx).Replace('\\', '/') + "/" + Path.GetFileNameWithoutExtension(fbx) + "_Materials";
            bool remapped = false;
            foreach (var embedded in AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Material>())
            {
                if (embedded.shader == urp) continue;
                if (!AssetDatabase.IsValidFolder(matDir))
                    AssetDatabase.CreateFolder(Path.GetDirectoryName(matDir).Replace('\\', '/'), Path.GetFileName(matDir));
                string path = $"{matDir}/{embedded.name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(urp); AssetDatabase.CreateAsset(m, path); }
                Texture Tex(params string[] names) => names.Where(embedded.HasProperty).Select(embedded.GetTexture).FirstOrDefault(t => t != null);
                var main = Tex("_BaseMap", "_MainTex");
                var normal = Tex("_BumpMap", "_NormalMap");
                if (main != null) { m.SetTexture("_BaseMap", main); m.SetTexture("_MainTex", main); }
                if (normal != null) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
                m.SetColor("_BaseColor", new Color(.82f, .84f, .8f));
                m.SetFloat("_Smoothness", .28f);
                m.SetFloat("_Metallic", 0f);
                EditorUtility.SetDirty(m);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded.name), m);
                remapped = true;
            }
            if (remapped) importer.SaveAndReimport();
        }

        static AnimatorController BuildController(Dictionary<string, AnimationClip> clips)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null) AssetDatabase.DeleteAsset(ControllerPath);
            var c = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            c.AddParameter("Speed", AnimatorControllerParameterType.Float);
            c.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            c.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            c.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            var sm = c.layers[0].stateMachine;

            var loco = c.CreateBlendTreeInController("Locomotion", out var tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(clips.TryGetValue("idle", out var idle) ? idle : clips["walk"], 0f);
            tree.AddChild(clips["walk"], 1.3f);
            if (clips.TryGetValue("run", out var run)) tree.AddChild(run, 3.6f);
            sm.defaultState = loco;

            var attack = sm.AddState("Attack");
            attack.motion = clips["attack"];
            var toAttack = loco.AddTransition(attack);
            toAttack.AddCondition(AnimatorConditionMode.If, 0, "Attack");
            toAttack.hasExitTime = false; toAttack.duration = .1f;
            var fromAttack = attack.AddTransition(loco);
            fromAttack.hasExitTime = true; fromAttack.exitTime = .9f; fromAttack.duration = .15f;

            if (clips.TryGetValue("hit", out var hitClip))
            {
                var hit = sm.AddState("Hit");
                hit.motion = hitClip;
                foreach (var from in new[] { loco, attack })
                {
                    var t = from.AddTransition(hit);
                    t.AddCondition(AnimatorConditionMode.If, 0, "Hit");
                    t.hasExitTime = false; t.duration = .05f;
                }
                var back = hit.AddTransition(loco);
                back.hasExitTime = true; back.exitTime = .85f; back.duration = .15f;
            }

            if (clips.TryGetValue("death", out var deathClip))
            {
                var death = sm.AddState("Death");
                death.motion = deathClip;
                var t = sm.AddAnyStateTransition(death);
                t.AddCondition(AnimatorConditionMode.If, 0, "Dead");
                t.hasExitTime = false; t.duration = .1f; t.canTransitionToSelf = false;
            }
            EditorUtility.SetDirty(c);
            return c;
        }

        static bool SwapBody(EnemyAI ai, GameObject model, Avatar avatar, AnimatorController controller)
        {
            var root = ai.transform;
            var oldBody = root.Find("MixamoBody");
            if (oldBody != null) Object.DestroyImmediate(oldBody.gameObject);

            // Hide the procedural ArtPass resident and stop its pose code.
            var presentation = ai.GetComponent<EnemyPresentation>();
            ArtAudioCue attackCue = null, hitCue = null;
            if (presentation != null)
            {
                attackCue = presentation.attackCue; hitCue = presentation.hitCue;
                if (presentation.visual != null) presentation.visual.gameObject.SetActive(false);
                presentation.enabled = false;
                Record(presentation);
                if (presentation.visual != null) Record(presentation.visual.gameObject);
            }

            var body = (GameObject)PrefabUtility.InstantiatePrefab(model, root.gameObject.scene);
            body.name = "MixamoBody";
            body.transform.SetParent(root, false);
            body.transform.localPosition = Vector3.zero;
            body.transform.localRotation = Quaternion.identity;
            var renderers = body.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var b = renderers.Select(r => r.bounds).Aggregate((x, y) => { x.Encapsulate(y); return x; });
            float scale = TargetHeight / Mathf.Max(b.size.y, .01f);
            if (scale < .5f || scale > 2f) body.transform.localScale = Vector3.one * scale; // only fix clearly wrong units
            foreach (var r in renderers) { r.updateWhenOffscreen = false; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; }

            var animator = body.GetComponent<Animator>();
            if (animator == null) animator = body.AddComponent<Animator>();
            animator.avatar = avatar;
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            var driver = ai.GetComponent<EnemyAnimatorDriver>();
            if (driver == null) driver = ai.gameObject.AddComponent<EnemyAnimatorDriver>();
            driver.animator = animator;
            driver.ai = ai;
            driver.health = ai.GetComponent<EnemyHealth>();
            driver.attackCue = attackCue;
            driver.hitCue = hitCue;
            foreach (var box in ai.GetComponentsInChildren<EnemyHitbox>(true))
            {
                if (box.Region == HitRegion.Head) driver.headHitbox = box.transform;
                else driver.bodyHitbox = box.transform;
                foreach (var mr in box.GetComponentsInChildren<MeshRenderer>(true)) { mr.enabled = false; Record(mr); }
            }
            Record(driver);

            // Keep the corpse for the death animation instead of disabling it instantly.
            var healthSo = new SerializedObject(driver.health);
            healthSo.FindProperty("disableOnDeath").boolValue = false;
            healthSo.ApplyModifiedPropertiesWithoutUndo();
            Record(driver.health);
            var aiSo = new SerializedObject(ai);
            aiSo.FindProperty("deathCleanupDelay").floatValue = 6f;
            aiSo.ApplyModifiedPropertiesWithoutUndo();
            Record(ai);
            return true;
        }

        static void Record(Object o)
        {
            EditorUtility.SetDirty(o);
            if (PrefabUtility.IsPartOfPrefabInstance(o)) PrefabUtility.RecordPrefabInstancePropertyModifications(o);
        }
    }
}
#endif
