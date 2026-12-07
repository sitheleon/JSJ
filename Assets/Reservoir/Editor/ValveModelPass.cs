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
    /// <summary>
    /// Replaces every ValveController's primitive body + lever with Assets/_Game/Assets/Valve 1/industrial_valve.glb.
    /// The handwheel (rim + hub) goes under the valve's Handle so ValveController still turns it; the bonnet/stem stays on the root.
    /// Old renderers are disabled (colliders kept). Re-runnable: drops the previous VM_* objects first.
    /// </summary>
    public static class ValveModelPass
    {
        public const string ModelPath = "Assets/_Game/Assets/Valve 1/industrial_valve.glb";
        /// <summary>Handwheel diameter in metres.</summary>
        public static float WheelDiameter = .55f;
        static readonly string[] WheelParts = { "Torus001_01", "Torus001_05" };
        static readonly string[] OldParts = { "ValveBody", "Lever", "LeverTip" };

        [MenuItem("Reservoir/Valves/Apply Industrial Valve Model")]
        static void Menu() => Debug.Log(Apply());

        static void OpenFinal()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
        }

        public static string Apply()
        {
            OpenFinal();
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (asset == null) return "missing " + ModelPath;
            var sb = new StringBuilder();
            foreach (var v in Object.FindObjectsByType<ValveController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var root = v.transform;
                var handle = new SerializedObject(v).FindProperty("handle").objectReferenceValue as Transform;
                if (handle == null) { sb.AppendLine(v.name + ": no handle, skipped"); continue; }

                foreach (var t in root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("VM_")).ToArray())
                    if (t != null) Object.DestroyImmediate(t.gameObject);
                foreach (var n in OldParts)
                {
                    var p = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == n);
                    if (p != null) foreach (var r in p.GetComponents<Renderer>()) r.enabled = false;
                    // The lever stuck out ~1.1 m; the root collider still takes the [E] ray.
                    if (p != null && n != "ValveBody" && root.GetComponent<Collider>() != null) foreach (var c in p.GetComponents<Collider>()) c.enabled = false;
                }

                // Build the model at the root, sized so the wheel has the wanted diameter, wheel facing local -Z.
                var model = (GameObject)Object.Instantiate(asset);
                model.name = "VM_Model";
                model.transform.SetParent(root, false);
                model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity; model.transform.localScale = Vector3.one;
                Renderer Part(string n) => model.GetComponentsInChildren<Renderer>(true).First(r => r.name.StartsWith(n));
                var rim = Part("Torus001_01");
                float s = WheelDiameter / Mathf.Max(rim.bounds.size.x, rim.bounds.size.y) * root.lossyScale.x;
                model.transform.localScale = Vector3.one * s;
                // Wheel faces the player (local -Z), stem runs back into the pipe (+Z): turn the rim→stem axis onto root forward.
                var stem = Part("Torus001_09");
                var axis = (stem.bounds.center - rim.bounds.center).normalized;
                var turn = Quaternion.FromToRotation(axis, root.forward);
                model.transform.rotation = turn * model.transform.rotation;
                // Wheel centre on the handle axis; the back of the body sits on the mount plate's front face.
                model.transform.position += handle.position - rim.bounds.center;
                float back = float.MinValue;
                foreach (var r in model.GetComponentsInChildren<Renderer>(true).Where(r => !WheelParts.Any(w => r.name.StartsWith(w))))
                {
                    var bb = r.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var corner = bb.center + Vector3.Scale(bb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                        back = Mathf.Max(back, root.InverseTransformPoint(corner).z);
                    }
                }
                var mount = root.Find("PipeMount");
                float face = mount != null ? mount.localPosition.z - mount.localScale.z * .5f : 0f;
                model.transform.position += root.forward * (face - back);

                var body = new GameObject("VM_Body").transform; body.SetParent(root, false);
                var wheel = new GameObject("VM_Wheel").transform; wheel.SetParent(handle, false);
                wheel.localPosition = Vector3.zero; wheel.localRotation = Quaternion.identity;
                foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
                {
                    r.transform.SetParent(WheelParts.Any(w => r.name.StartsWith(w)) ? wheel : body, true);
                    r.gameObject.layer = root.gameObject.layer;
                    r.gameObject.isStatic = false;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }
                Object.DestroyImmediate(model);

                var b = new Bounds(root.position, Vector3.zero);
                foreach (var r in root.GetComponentsInChildren<Renderer>().Where(r => r.transform.IsChildOf(body) || r.transform.IsChildOf(wheel))) b.Encapsulate(r.bounds);
                sb.AppendLine($"{v.name}: scale {s:F5}, model size {b.size:F2}, wheel {wheel.childCount} parts, body {body.childCount} parts");
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            return sb.ToString();
        }

        /// <summary>Front and three-quarter views of each valve, plus the handle turned 90° → Screenshots/Valves.</summary>
        public static string Shots(string tag)
        {
            OpenFinal();
            string dir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "Screenshots", "Valves"));
            System.IO.Directory.CreateDirectory(dir);
            var go = new GameObject("ValveShotCam") { hideFlags = HideFlags.HideAndDontSave };
            var c = go.AddComponent<Camera>(); c.enabled = false; c.nearClipPlane = .02f; c.fieldOfView = 55;
            var rt = new RenderTexture(960, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var sb = new StringBuilder();
            try
            {
                foreach (var v in Object.FindObjectsByType<ValveController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    var t = v.transform; var handle = v.Handle;
                    var centre = t.TransformPoint(0, .1f, 0);
                    foreach (var (n, off, turned) in new[] { ("front", new Vector3(0, .25f, -1.6f), false), ("side", new Vector3(1.1f, .35f, -1.1f), false), ("closed", new Vector3(.3f, .2f, -1.3f), true) })
                    {
                        var rest = handle.localRotation;
                        if (turned) handle.localRotation = rest * Quaternion.Euler(0, 0, 90);
                        go.transform.position = t.TransformPoint(off); go.transform.LookAt(centre);
                        BodycamPass.Render(c, rt); var tex = BodycamPass.Read(rt);
                        System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, $"{tag}_{v.name}_{n}.png"), tex.EncodeToPNG()); Object.DestroyImmediate(tex);
                        handle.localRotation = rest;
                    }
                    sb.Append(v.name + " ");
                }
            }
            finally { Object.DestroyImmediate(go); rt.Release(); Object.DestroyImmediate(rt); }
            return sb.ToString();
        }
    }
}
#endif
