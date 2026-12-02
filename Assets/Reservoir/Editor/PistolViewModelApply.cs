#if UNITY_EDITOR
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    public static partial class PistolViewModelPass
    {
        const string HolderName = "AnimatedPistol";
        /// <summary>Where the pistol frame's centre sits in camera space (chest-mounted bodycam: hands held out in front, low centre).</summary>
        public static Vector3 GripTarget = new Vector3(.03f, -.125f, .36f);
        const float IdlePose = 8.0f;

        [MenuItem("Reservoir/STEP 18/Apply Animated Pistol")]
        static void Menu() => Debug.Log(Apply());

        public static string Apply()
        {
            OpenFinal();
            var sb = new StringBuilder();
            var weapon = Object.FindAnyObjectByType<PlayerWeapon>();
            var so = new SerializedObject(weapon);
            var vm = so.FindProperty("viewModel").objectReferenceValue as Transform;
            var flash = so.FindProperty("muzzleFlash").objectReferenceValue as GameObject;
            var cam = weapon.GetComponentInChildren<Camera>(true);
            var pres = Object.FindAnyObjectByType<WeaponPresentation>();
            var ammo = weapon.GetComponent<WeaponAmmo>();
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var clip = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>().FirstOrDefault();
            if (vm == null || asset == null || clip == null) return "missing view model / asset / clip";

            // Keep flash + casing ejector, drop the previous animated pistol if re-running.
            if (flash != null) flash.transform.SetParent(vm, true);
            var ejector = pres != null && pres.casingParticles != null ? pres.casingParticles.transform : null;
            if (ejector != null) ejector.SetParent(vm, true);
            var old = vm.Find(HolderName); if (old != null) Object.DestroyImmediate(old.gameObject);

            // View model at the camera origin; the holder carries the placement.
            vm.localPosition = Vector3.zero; vm.localRotation = Quaternion.identity; vm.localScale = Vector3.one;

            // Hide every older pistol mesh (primitives + CC0 model), keep the flash.
            int hidden = 0;
            foreach (var r in vm.GetComponentsInChildren<Renderer>(true))
            {
                if (flash != null && r.transform.IsChildOf(flash.transform)) continue;
                if (ejector != null && r.transform.IsChildOf(ejector)) continue;
                if (r.enabled) { r.enabled = false; hidden++; }
            }

            var holder = new GameObject(HolderName).transform;
            holder.SetParent(vm, false);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, SceneManager.GetActiveScene());
            model.transform.SetParent(holder, false);
            model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity; model.transform.localScale = Vector3.one;
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = vm.gameObject.layer == 0 ? 2 : vm.gameObject.layer;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = true;
                if (r is SkinnedMeshRenderer s) s.updateWhenOffscreen = true;
            }

            // Pose at idle and place the frame at the grip target in camera space.
            clip.SampleAnimation(model, IdlePose);
            var frame = model.GetComponentsInChildren<Renderer>(true).First(r => r.name.StartsWith("base_"));
            var slide = model.GetComponentsInChildren<Transform>(true).First(t => t.name == "slide");
            var baseNode = model.GetComponentsInChildren<Transform>(true).First(t => t.name == "base");
            Vector3 frameCentreCam = cam.transform.InverseTransformPoint(frame.bounds.center);
            holder.localPosition += GripTarget - frameCentreCam;
            sb.AppendLine($"frame centre cam {frameCentreCam:F3} → holder {holder.localPosition:F3}; frame size {frame.bounds.size:F3}");

            // Muzzle flash on the frame's muzzle (does not move with the slide), casings from the ejection port.
            var sbnd = slide.GetComponentInChildren<Renderer>(true).bounds;
            // Front of the slide along the camera forward.
            var slideCam = cam.transform.InverseTransformPoint(sbnd.center);
            float front = slideCam.z + Mathf.Abs(cam.transform.InverseTransformVector(new Vector3(0, 0, sbnd.extents.z)).z) + Mathf.Abs(cam.transform.InverseTransformVector(new Vector3(sbnd.extents.x, 0, 0)).z);
            var muzzleCam = new Vector3(slideCam.x, slideCam.y, front + .01f);
            if (flash != null)
            {
                flash.transform.SetParent(baseNode, false);
                flash.transform.position = cam.transform.TransformPoint(muzzleCam);
                flash.transform.rotation = cam.transform.rotation;
                var ls = flash.transform.lossyScale; var want = new Vector3(.06f, .06f, .1f);
                flash.transform.localScale = Vector3.Scale(flash.transform.localScale, new Vector3(want.x / ls.x, want.y / ls.y, want.z / ls.z));
                sb.AppendLine("flash at cam " + muzzleCam.ToString("F3"));
            }
            if (ejector != null)
            {
                ejector.SetParent(holder, true);
                ejector.position = cam.transform.TransformPoint(new Vector3(slideCam.x + .02f, slideCam.y + .01f, slideCam.z));
            }
            if (pres != null)
            {
                // The baked clip animates the reload; keep the old procedural tilt on an empty pivot.
                var empty = vm.Find("ArtReloadPivot");
                if (empty != null) pres.reloadPivot = empty;
                EditorUtility.SetDirty(pres);
            }

            var animator = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            animator.runtimeAnimatorController = null; animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var driver = model.AddComponent<PistolViewModel>();
            driver.animator = animator; driver.clip = clip; driver.weapon = weapon; driver.ammo = ammo;
            EditorUtility.SetDirty(driver);
            sb.AppendLine("hidden old renderers " + hidden + "; model " + model.name + " under " + Path(holder, null));

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            return sb.ToString();
        }

        /// <summary>Edit-mode view through the player camera with the view model sampled at given clip times.</summary>
        public static string EditShots()
        {
            OpenFinal();
            var weapon = Object.FindAnyObjectByType<PlayerWeapon>();
            var cam = weapon.GetComponentInChildren<Camera>(true);
            var driver = Object.FindAnyObjectByType<PistolViewModel>();
            if (driver == null) return "not applied";
            string dir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "Screenshots", "Pistol"));
            Directory.CreateDirectory(dir);
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var sb = new StringBuilder();
            try
            {
                foreach (var (name, t) in new[] { ("idle", 8.0f), ("fire", .15f), ("locked", 3.1f), ("reload_magout", 1.1f), ("reload_magin", 1.45f), ("rack", 6.3f) })
                {
                    driver.clip.SampleAnimation(driver.gameObject, t);
                    BodycamPass.Render(cam, rt);
                    var tex = BodycamPass.Read(rt);
                    File.WriteAllBytes(System.IO.Path.Combine(dir, "edit_" + name + ".png"), tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                    sb.Append(name + " ");
                }
                driver.clip.SampleAnimation(driver.gameObject, IdlePose);
            }
            finally { rt.Release(); Object.DestroyImmediate(rt); }
            return sb.ToString();
        }
    }
}
#endif
#if UNITY_EDITOR
namespace Reservoir.Editor
{
    public static partial class PistolViewModelPass
    {
        public static string CameraRenderers()
        {
            OpenFinal();
            var weapon = UnityEngine.Object.FindAnyObjectByType<PlayerWeapon>();
            var cam = weapon.GetComponentInChildren<UnityEngine.Camera>(true);
            var sb = new System.Text.StringBuilder();
            foreach (var r in weapon.GetComponentsInChildren<UnityEngine.Renderer>(true))
                if (r.enabled && r.gameObject.activeInHierarchy && !r.name.Contains("beretta") && r.name != "Object_83")
                    sb.AppendLine(Path(r.transform, null) + " " + r.GetType().Name + " cam " + cam.transform.InverseTransformPoint(r.bounds.center).ToString("F2"));
            return sb.ToString();
        }
    }
}
#endif
#if UNITY_EDITOR
namespace Reservoir.Editor
{
    public static partial class PistolViewModelPass
    {
        public static string WhatAt()
        {
            OpenFinal();
            var weapon = UnityEngine.Object.FindAnyObjectByType<PlayerWeapon>();
            var cam = weapon.GetComponentInChildren<UnityEngine.Camera>(true);
            var sb = new System.Text.StringBuilder();
            foreach (var vp in new[] { new UnityEngine.Vector2(.7f, .15f), new UnityEngine.Vector2(.65f, .25f), new UnityEngine.Vector2(.75f, .1f) })
            {
                var ray = cam.ViewportPointToRay(vp);
                foreach (var r in UnityEngine.Object.FindObjectsByType<UnityEngine.Renderer>(UnityEngine.FindObjectsSortMode.None))
                    if (r.enabled && r.gameObject.activeInHierarchy && r.bounds.IntersectRay(ray, out float d) && d < 4f)
                        sb.AppendLine(vp + " " + Path(r.transform, null) + " d " + d.ToString("F2"));
            }
            return sb.ToString();
        }
    }
}
#endif
#if UNITY_EDITOR
namespace Reservoir.Editor
{
    public static partial class PistolViewModelPass
    {
        public static string SideShots()
        {
            OpenFinal();
            var weapon = UnityEngine.Object.FindAnyObjectByType<PlayerWeapon>();
            var cam = weapon.GetComponentInChildren<UnityEngine.Camera>(true);
            var driver = UnityEngine.Object.FindAnyObjectByType<PistolViewModel>();
            driver.clip.SampleAnimation(driver.gameObject, 8f);
            var arms = driver.GetComponentsInChildren<UnityEngine.SkinnedMeshRenderer>(true)[0];
            var sb = new System.Text.StringBuilder("arms bounds cam-space " + cam.transform.InverseTransformPoint(arms.bounds.center).ToString("F2") + " size " + arms.bounds.size.ToString("F2") + " bones " + arms.bones.Length + " nullbones " + arms.bones.Count(b => b == null) + " root " + (arms.rootBone ? arms.rootBone.name : "null") + "\n");
            var go = new UnityEngine.GameObject("SideCam") { hideFlags = UnityEngine.HideFlags.HideAndDontSave };
            var c = go.AddComponent<UnityEngine.Camera>(); c.enabled = false; c.nearClipPlane = .01f; c.fieldOfView = 50;
            var rt = new UnityEngine.RenderTexture(960, 720, 24);
            string dir = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, "..", "Screenshots", "Pistol"));
            try
            {
                var centre = cam.transform.TransformPoint(new UnityEngine.Vector3(0, -.15f, .25f));
                foreach (var (n, off) in new[] { ("side", cam.transform.right * 1.1f), ("top", cam.transform.up * 1.1f + cam.transform.forward * .05f), ("front", cam.transform.forward * 1.4f) })
                {
                    go.transform.position = centre + off; go.transform.LookAt(centre, cam.transform.up);
                    BodycamPass.Render(c, rt); var tex = BodycamPass.Read(rt);
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "view_" + n + ".png"), tex.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(tex);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(go); rt.Release(); }
            return sb.ToString();
        }
    }
}
#endif
#if UNITY_EDITOR
namespace Reservoir.Editor
{
    /// <summary>Dev-only: play the final level and capture the view model through idle, fire, last shot, empty reload.</summary>
    [UnityEditor.InitializeOnLoad]
    static class PistolPlayShots
    {
        const string Key = "Reservoir.PistolPlayShots";
        static readonly System.Text.StringBuilder log = new System.Text.StringBuilder();
        static PistolPlayShots()
        {
            UnityEditor.EditorApplication.update += Tick;
            UnityEngine.Application.logMessageReceived += (m, s, t) => { if (UnityEditor.SessionState.GetInt(Key, 0) > 0 && (t == UnityEngine.LogType.Error || t == UnityEngine.LogType.Exception) && log.Length < 3000) log.AppendLine(t + ": " + m); };
        }
        public static string Start()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) UnityEditor.SceneManagement.EditorSceneManager.OpenScene(FrontendBuilder.FinalPath);
            UnityEditor.SessionState.SetInt(Key, 1); UnityEditor.SessionState.SetFloat(Key + ".at", 0);
            UnityEditor.EditorApplication.EnterPlaymode();
            return "play → pistol shots";
        }
        static void Shot(string name)
        {
            var weapon = UnityEngine.Object.FindAnyObjectByType<PlayerWeapon>();
            var cam = weapon.GetComponentInChildren<UnityEngine.Camera>(true);
            var go = new UnityEngine.GameObject("PistolShotCam") { hideFlags = UnityEngine.HideFlags.HideAndDontSave };
            var c = go.AddComponent<UnityEngine.Camera>(); c.CopyFrom(cam); c.enabled = false; c.targetTexture = null;
            var d = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); d.renderPostProcessing = true; d.volumeLayerMask = ~0;
            go.transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);
            var rt = new UnityEngine.RenderTexture(1280, 720, 24, UnityEngine.RenderTextureFormat.ARGB32, UnityEngine.RenderTextureReadWrite.sRGB);
            try
            {
                BodycamPass.Render(c, rt); var tex = BodycamPass.Read(rt);
                string dir = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, "..", "Screenshots", "Pistol"));
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "play_" + name + ".png"), tex.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(tex);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
            var vm = UnityEngine.Object.FindAnyObjectByType<PistolViewModel>();
            log.AppendLine(name + " state " + (vm ? vm.State + " t " + vm.ClipTime.ToString("F2") : "no driver") + " mag " + weapon.Ammo.Magazine + " reloading " + weapon.Ammo.IsReloading);
        }
        static void Tick()
        {
            int stage = UnityEditor.SessionState.GetInt(Key, 0);
            if (stage == 0 || !UnityEditor.EditorApplication.isPlaying) return;
            double now = UnityEditor.EditorApplication.timeSinceStartup;
            float at = UnityEditor.SessionState.GetFloat(Key + ".at", 0);
            if (at == 0) { UnityEditor.SessionState.SetFloat(Key + ".at", (float)(now + 6)); return; }
            if (now < at) return;
            var weapon = UnityEngine.Object.FindAnyObjectByType<PlayerWeapon>();
            var vm = UnityEngine.Object.FindAnyObjectByType<PistolViewModel>();
            float next = .1f;
            try
            {
                switch (stage)
                {
                    case 1: Shot("1_idle"); vm.PreviewShot(); next = .07f; break;
                    case 2: Shot("2_fire"); weapon.Ammo.RestoreSavedAmmo(0, 30); vm.PreviewShot(); next = .5f; break;
                    case 3: Shot("3_locked"); weapon.Ammo.BeginReload(); next = .55f; break;
                    case 4: Shot("4_reload_a"); next = .5f; break;
                    case 5: Shot("5_reload_b"); next = 1.2f; break;
                    case 6: Shot("6_after"); stage = 99; break;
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
