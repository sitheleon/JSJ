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
    /// <summary>STEP 18: animated pistol view model (Assets/_Game/Assets/Gun/animated_pistol.glb).</summary>
    public static partial class PistolViewModelPass
    {
        public const string ModelPath = "Assets/_Game/Assets/Gun/animated_pistol.glb";

        static void OpenFinal()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
        }

        public static string Probe()
        {
            var sb = new StringBuilder();
            var subs = AssetDatabase.LoadAllAssetsAtPath(ModelPath);
            sb.AppendLine("sub assets: " + string.Join(", ", subs.Select(o => o.GetType().Name + ":" + o.name).Take(60)));
            foreach (var c in subs.OfType<AnimationClip>()) sb.AppendLine($"clip {c.name} len {c.length:F2} legacy {c.legacy} fr {c.frameRate} bindings {AnimationUtility.GetCurveBindings(c).Length} first {AnimationUtility.GetCurveBindings(c).FirstOrDefault().path}");
            var main = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (main != null)
            {
                sb.AppendLine("main root " + main.name + " comps " + string.Join(",", main.GetComponents<Component>().Select(c => c.GetType().Name)));
                foreach (var t in main.GetComponentsInChildren<Transform>(true).Take(12)) sb.AppendLine("  " + Path(t, main.transform) + " s" + t.localScale + " comps " + string.Join(",", t.GetComponents<Component>().Select(c => c.GetType().Name)));
                foreach (var r in main.GetComponentsInChildren<Renderer>(true)) sb.AppendLine("  R " + r.name + " " + r.GetType().Name + " mats " + string.Join("/", r.sharedMaterials.Select(m => m ? m.name + "(" + m.shader.name + ")" : "null")));
            }

            OpenFinal();
            var weapon = Object.FindAnyObjectByType<PlayerWeapon>();
            var so = new SerializedObject(weapon);
            var vm = so.FindProperty("viewModel").objectReferenceValue as Transform;
            var flash = so.FindProperty("muzzleFlash").objectReferenceValue as GameObject;
            sb.AppendLine("viewModel " + (vm ? Path(vm, null) : "null") + " lp " + (vm ? vm.localPosition.ToString("F3") + " lr " + vm.localEulerAngles.ToString("F1") + " ls " + vm.localScale.ToString("F3") : ""));
            sb.AppendLine("flash " + (flash ? Path(flash.transform, null) + " lp " + flash.transform.localPosition.ToString("F3") : "null"));
            if (vm != null)
                foreach (var t in vm.GetComponentsInChildren<Transform>(true))
                    if (t.parent == vm || t.parent == null || t.parent.parent == vm || (t.parent.parent != null && t.parent.parent.parent == vm))
                        sb.AppendLine("  " + Path(t, vm) + " active " + t.gameObject.activeSelf + " lp " + t.localPosition.ToString("F3") + " s " + t.localScale.ToString("F3") + " layer " + t.gameObject.layer + " comps " + string.Join(",", t.GetComponents<Component>().Select(c => c.GetType().Name)));
            var pres = Object.FindAnyObjectByType<WeaponPresentation>();
            if (pres != null) sb.AppendLine("presentation pivot " + (pres.reloadPivot ? pres.reloadPivot.name : "null") + " casing " + (pres.casingParticles ? Path(pres.casingParticles.transform, null) : "null"));
            var cam = weapon.GetComponentInChildren<Camera>(true);
            sb.AppendLine("camera " + Path(cam.transform, null) + " near " + cam.nearClipPlane + " fov " + cam.fieldOfView + " mask " + cam.cullingMask);
            return sb.ToString();
        }

        static string Path(Transform t, Transform root)
        {
            string p = t.name;
            while (t.parent != null && t.parent != root) { t = t.parent; p = t.name + "/" + p; }
            return p;
        }
    }
}
#endif
