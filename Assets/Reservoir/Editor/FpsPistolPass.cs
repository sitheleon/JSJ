#if UNITY_EDITOR
using System.Collections.Generic;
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
    /// <summary>
    /// Swaps the first-person pistol for Assets/_Game/Assets/FirstPersonGun/fps_pistol_animations.glb (arms + pistol, 5 clips).
    /// The clips are baked back to back into one .anim so PistolViewModel's section player drives them unchanged.
    /// Re-runnable: replaces whatever model sits under the AnimatedPistol holder; keeps flash, MuzzleFX, casings, recoil.
    /// </summary>
    public static class FpsPistolPass
    {
        public const string ModelPath = "Assets/_Game/Assets/FirstPersonGun/fps_pistol_animations.glb";
        public const string CombinedPath = "Assets/_Game/Assets/FirstPersonGun/fps_pistol_combined.anim";
        const string HolderName = "AnimatedPistol";
        const float Gap = .1f;
        /// <summary>Head_Cam bone offset from the player camera (camera space). Zero = the rig's own eye point.</summary>
        public static Vector3 EyeOffset = new Vector3(0f, 0f, -.06f); // closer: the rig was authored for a narrower FOV than the bodycam's 82°

        static readonly (string key, string suffix)[] Order =
        {
            ("fire", "FPS_Pistol_Fire"), ("reload", "FPS_Pistol_Reload_easy"), ("emptyReload", "FPS_Pistol_Reload_full"),
            ("idle", "FPS_Pistol_Idle"), ("walk", "FPS_Pistol_Walk"),
        };

        [MenuItem("Reservoir/Weapon/Apply FPS Pistol (FirstPersonGun)")]
        static void Menu() => Debug.Log(Apply());

        /// <summary>Concatenates the GLB clips into one clip; missing bindings in a segment hold the rest pose.</summary>
        static AnimationClip Bake(GameObject asset, Dictionary<string, PistolViewModel.Section> sections, StringBuilder sb)
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>().ToArray();
            var segs = new List<(AnimationClip clip, float start)>();
            float at = 0f;
            foreach (var (key, suffix) in Order)
            {
                var c = clips.First(x => x.name.EndsWith(suffix));
                segs.Add((c, at));
                sections[key] = new PistolViewModel.Section(at, at + c.length);
                at += c.length + Gap;
            }

            var all = segs.SelectMany(s => AnimationUtility.GetCurveBindings(s.clip)).Distinct().ToArray();
            var outClip = new AnimationClip { name = "fps_pistol_combined", frameRate = 60f };
            foreach (var b in all)
            {
                var keys = new List<Keyframe>();
                foreach (var (clip, start) in segs)
                {
                    var curve = AnimationUtility.GetEditorCurve(clip, b);
                    if (curve != null && curve.length > 0)
                    {
                        foreach (var k in curve.keys) { var kk = k; kk.time += start; keys.Add(kk); }
                        // Hold the last value up to the segment end so the gap never bleeds into it.
                        var last = curve.keys[curve.length - 1];
                        if (last.time < clip.length - 1e-4f) keys.Add(new Keyframe(start + clip.length, last.value));
                    }
                    else
                    {
                        AnimationUtility.GetFloatValue(asset, b, out float rest);
                        keys.Add(new Keyframe(start, rest)); keys.Add(new Keyframe(start + clip.length, rest));
                    }
                }
                var outCurve = new AnimationCurve(keys.OrderBy(k => k.time).ToArray());
                AnimationUtility.SetEditorCurve(outClip, b, outCurve);
            }
            outClip.EnsureQuaternionContinuity();
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(CombinedPath);
            if (existing != null) { EditorUtility.CopySerialized(outClip, existing); Object.DestroyImmediate(outClip); outClip = existing; EditorUtility.SetDirty(existing); }
            else AssetDatabase.CreateAsset(outClip, CombinedPath);
            AssetDatabase.SaveAssets();
            sb.AppendLine($"baked {all.Length} bindings, {at - Gap:F2}s: " + string.Join(", ", sections.Select(kv => $"{kv.Key} {kv.Value.start:F2}-{kv.Value.end:F2}")));
            return outClip;
        }

        static Transform Bone(GameObject model, string prefix) => model.GetComponentsInChildren<Transform>(true).First(t => t.name.StartsWith(prefix));

        public static string Apply()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var sb = new StringBuilder();
            var weapon = Object.FindAnyObjectByType<PlayerWeapon>();
            var so = new SerializedObject(weapon);
            var vm = so.FindProperty("viewModel").objectReferenceValue as Transform;
            var flash = so.FindProperty("muzzleFlash").objectReferenceValue as GameObject;
            var cam = weapon.GetComponentInChildren<Camera>(true);
            var pres = Object.FindAnyObjectByType<WeaponPresentation>();
            var ammo = weapon.GetComponent<WeaponAmmo>();
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (vm == null || asset == null || cam == null) return "missing view model / asset / camera";

            var sections = new Dictionary<string, PistolViewModel.Section>();
            var clip = Bake(asset, sections, sb);

            // Carry the old driver's foley over (reload takes keyed to the reload starts).
            var oldDriver = vm.GetComponentInChildren<PistolViewModel>(true);
            AudioSource evSource = null; float evVolume = .7f; var evTimes = new List<float>(); var evClips = new List<AudioClip>();
            if (oldDriver != null)
            {
                evSource = oldDriver.eventSource; evVolume = oldDriver.eventVolume;
                for (int i = 0; oldDriver.eventTimes != null && i < oldDriver.eventTimes.Length && i < oldDriver.eventClips.Length; i++)
                {
                    float t = oldDriver.eventTimes[i];
                    foreach (var (key, s) in new[] { ("reload", oldDriver.reload), ("emptyReload", oldDriver.emptyReload) })
                        if (t >= s.start && t < s.end && s.Length > 0)
                        {
                            var n = sections[key]; evTimes.Add(n.start + (t - s.start) / s.Length * n.Length); evClips.Add(oldDriver.eventClips[i]);
                        }
                }
            }

            // Holder: reuse it (WeaponFeel recoils it); keep flash / muzzle fx / casings alive while the old model goes.
            var holder = vm.Find(HolderName);
            if (holder == null) { holder = new GameObject(HolderName).transform; holder.SetParent(vm, false); }
            var muzzleFx = holder.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "MuzzleFX");
            if (muzzleFx != null) muzzleFx.SetParent(vm, true);
            if (flash != null) flash.transform.SetParent(vm, true);
            var ejector = pres != null && pres.casingParticles != null ? pres.casingParticles.transform : null;
            if (ejector != null) ejector.SetParent(vm, true);
            for (int i = holder.childCount - 1; i >= 0; i--) Object.DestroyImmediate(holder.GetChild(i).gameObject);
            vm.localPosition = Vector3.zero; vm.localRotation = Quaternion.identity; vm.localScale = Vector3.one;
            holder.localPosition = Vector3.zero; holder.localRotation = Quaternion.identity; holder.localScale = Vector3.one;

            int hidden = 0;
            foreach (var r in vm.GetComponentsInChildren<Renderer>(true))
            {
                if (r.transform.IsChildOf(holder)) continue;
                if (flash != null && r.transform.IsChildOf(flash.transform)) continue;
                if (ejector != null && r.transform.IsChildOf(ejector)) continue;
                if (muzzleFx != null && r.transform.IsChildOf(muzzleFx)) continue;
                if (r.enabled) { r.enabled = false; hidden++; }
            }

            var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, SceneManager.GetActiveScene());
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            model.name = "FpsPistol";
            model.transform.SetParent(holder, false);
            model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity; model.transform.localScale = Vector3.one;
            int layer = vm.gameObject.layer == 0 ? 2 : vm.gameObject.layer;
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = true;
                if (r is SkinnedMeshRenderer s) s.updateWhenOffscreen = true;
            }

            // Put the rig's Head_Cam bone on the player camera (idle pose).
            float idlePose = sections["idle"].start;
            clip.SampleAnimation(model, idlePose);
            var headCam = Bone(model, "Head_Cam_0");
            var rel = Quaternion.Inverse(holder.rotation) * headCam.rotation;
            holder.rotation = cam.transform.rotation * Quaternion.Inverse(rel);
            Vector3 eyeCam = cam.transform.InverseTransformPoint(headCam.position);
            holder.position += cam.transform.TransformPoint(EyeOffset) - headCam.position;
            sb.AppendLine($"head cam was at cam {eyeCam:F3}; holder lp {holder.localPosition:F3} lr {holder.localEulerAngles:F1}");

            // Muzzle: front of the pistol frame along camera forward; flash + fx ride the frame bone.
            var body = Bone(model, "PBody_0");
            var slide = Bone(model, "Rif_0");
            var gunRenderers = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.name != "Object_9").ToArray();
            var gb = gunRenderers[0].bounds; foreach (var r in gunRenderers.Skip(1)) gb.Encapsulate(r.bounds);
            Vector3 c = cam.transform.InverseTransformPoint(gb.center), e = cam.transform.InverseTransformVector(gb.extents);
            Vector3 slideCam = cam.transform.InverseTransformPoint(slide.position);
            var muzzleCam = new Vector3(c.x, slideCam.y, c.z + Mathf.Abs(e.z) + .01f);
            sb.AppendLine($"gun bounds cam {c:F3} ext {e:F3}; muzzle cam {muzzleCam:F3}");
            if (flash != null)
            {
                flash.transform.SetParent(body, true);
                flash.transform.position = cam.transform.TransformPoint(muzzleCam);
                flash.transform.rotation = cam.transform.rotation;
            }
            if (muzzleFx != null)
            {
                muzzleFx.SetParent(body, true);
                muzzleFx.position = cam.transform.TransformPoint(muzzleCam); muzzleFx.rotation = cam.transform.rotation;
            }
            if (ejector != null)
            {
                ejector.SetParent(body, true);
                ejector.position = cam.transform.TransformPoint(new Vector3(c.x + .02f, slideCam.y + .01f, c.z));
            }

            var animator = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            animator.runtimeAnimatorController = null; animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var driver = model.AddComponent<PistolViewModel>();
            driver.animator = animator; driver.clip = clip; driver.weapon = weapon; driver.ammo = ammo;
            driver.fire = sections["fire"]; driver.reload = sections["reload"]; driver.emptyReload = sections["emptyReload"];
            driver.idle = sections["idle"]; driver.walk = sections["walk"];
            // No slide-lock / rack takes in this set: the last shot plays the fire take and settles.
            driver.lastShot = sections["fire"]; driver.rack = sections["idle"]; driver.rackOnStart = false;
            driver.fireSpeed = 1f;
            driver.mover = weapon.GetComponentInParent<CharacterController>();
            driver.eventSource = evSource; driver.eventVolume = evVolume; driver.eventTimes = evTimes.ToArray(); driver.eventClips = evClips.ToArray();
            EditorUtility.SetDirty(driver);
            clip.SampleAnimation(model, idlePose);

            var feel = weapon.GetComponent<WeaponFeel>();
            if (feel != null) { feel.recoilTarget = holder; EditorUtility.SetDirty(feel); }
            sb.AppendLine($"hidden {hidden}; events {evTimes.Count}; mover {(driver.mover ? driver.mover.name : "none")}; muzzleFx {(muzzleFx ? "kept" : "none")}");

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            return sb.ToString();
        }

        /// <summary>Edit-mode views through the player camera at each section → Screenshots/FpsPistol.</summary>
        public static string Shots()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var weapon = Object.FindAnyObjectByType<PlayerWeapon>();
            var cam = weapon.GetComponentInChildren<Camera>(true);
            var d = Object.FindAnyObjectByType<PistolViewModel>();
            if (d == null) return "not applied";
            string dir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "Screenshots", "FpsPistol"));
            System.IO.Directory.CreateDirectory(dir);
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var sb = new StringBuilder($"cam near {cam.nearClipPlane} fov {cam.fieldOfView}\n");
            try
            {
                foreach (var (n, t) in new[] { ("idle", d.idle.start), ("fire", d.fire.start + .05f), ("reload_mid", d.reload.start + d.reload.Length * .45f), ("empty_mid", d.emptyReload.start + d.emptyReload.Length * .5f), ("walk", d.walk.start + .3f) })
                {
                    d.clip.SampleAnimation(d.gameObject, t); BodycamPass.Render(cam, rt); var tex = BodycamPass.Read(rt);
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, n + ".png"), tex.EncodeToPNG()); Object.DestroyImmediate(tex); sb.Append(n + " ");
                }
                d.clip.SampleAnimation(d.gameObject, d.idle.start);
            }
            finally { rt.Release(); Object.DestroyImmediate(rt); }
            return sb.ToString();
        }
    }
}
#endif
