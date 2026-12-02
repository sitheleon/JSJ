#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    /// <summary>
    /// Replaces the primitive Bacchus pickup visuals with Assets/_Game/Assets/BKS.gltf (glass body + ROPP cap).
    /// The model has no textures, so it is dressed like the real drink: dark amber-brown glass, gold aluminium cap,
    /// and a yellow label band cut from the straight part of the body and pushed slightly outward.
    /// Only PF_Bacchus is edited, so every placed Bacchus uses it.
    /// </summary>
    public static class BacchusPass
    {
        const string ModelPath = "Assets/_Game/Assets/BKS.gltf";
        const string PrefabPath = "Assets/Reservoir/Prefabs/Recovery/PF_Bacchus.prefab";
        const string OutFolder = "Assets/_Game/Assets/Bacchus";
        const float Height = .3f, Base = .45f;
        static readonly string[] OldParts = { "YellowLabel", "AmberBottle", "BottleShoulder", "GoldCap", "BottleNeck", "BacchusModel" };

        [MenuItem("Reservoir/STEP 17/Apply Bacchus Model")]
        static void Menu() => Debug.Log(Apply());

        public static string Apply()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model == null) return "model not found " + ModelPath;
            if (!AssetDatabase.IsValidFolder(OutFolder)) AssetDatabase.CreateFolder("Assets/_Game/Assets", "Bacchus");
            var sb = new System.Text.StringBuilder();

            var temp = (GameObject)Object.Instantiate(model);
            Mesh bottle, label;
            try
            {
                temp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); temp.transform.localScale = Vector3.one;
                var filters = temp.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).ToArray();
                var body = filters.First(f => f.name == "Body");
                var cap = filters.First(f => f != body);
                var bounds = new Bounds(body.transform.TransformPoint(body.sharedMesh.bounds.center), Vector3.zero);
                foreach (var f in filters)
                    foreach (var v in f.sharedMesh.vertices) bounds.Encapsulate(f.transform.TransformPoint(v));
                float s = Height / bounds.size.y;
                var normalize = Matrix4x4.Scale(Vector3.one * s) * Matrix4x4.Translate(-new Vector3(bounds.center.x, bounds.min.y, bounds.center.z));
                sb.AppendLine($"model bounds {bounds.size} → scale {s:F5}");

                Mesh One(MeshFilter f) { var m = new Mesh { indexFormat = IndexFormat.UInt32 }; m.CombineMeshes(new[] { new CombineInstance { mesh = f.sharedMesh, transform = normalize * f.transform.localToWorldMatrix } }, true, true); return m; }
                var glass = One(body); var gold = One(cap);
                bottle = new Mesh { name = "Bacchus", indexFormat = IndexFormat.UInt32 };
                bottle.CombineMeshes(new[] { new CombineInstance { mesh = glass, transform = Matrix4x4.identity }, new CombineInstance { mesh = gold, transform = Matrix4x4.identity } }, false, false);
                bottle.RecalculateBounds();

                label = LabelBand(glass, sb);
                Object.DestroyImmediate(glass); Object.DestroyImmediate(gold);
                sb.AppendLine($"bottle {bottle.vertexCount} verts size {bottle.bounds.size:F3}; label {label.vertexCount} verts");
            }
            finally { Object.DestroyImmediate(temp); }

            bottle = WaterBottlePass.SaveMesh(bottle, OutFolder + "/Bacchus_Mesh.asset");
            label = WaterBottlePass.SaveMesh(label, OutFolder + "/Bacchus_Label.asset");
            var glassMat = WaterBottlePass.Mat("M_Bacchus_Glass", new Color(.13f, .045f, .012f, .95f), true, .93f, OutFolder);
            var capMat = WaterBottlePass.Mat("M_Bacchus_Cap", new Color(.86f, .68f, .32f, 1f), false, .72f, OutFolder, 1f);
            var labelMat = WaterBottlePass.Mat("M_Bacchus_Label", new Color(.96f, .78f, .14f, 1f), false, .35f, OutFolder);

            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                foreach (var name in OldParts)
                {
                    var t = root.transform.Find(name);
                    if (t != null) { Object.DestroyImmediate(t.gameObject); sb.AppendLine("removed " + name); }
                }
                var visual = new GameObject("BacchusModel", typeof(MeshFilter), typeof(MeshRenderer));
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = new Vector3(0, Base, 0);
                visual.GetComponent<MeshFilter>().sharedMesh = bottle;
                visual.GetComponent<MeshRenderer>().sharedMaterials = new[] { glassMat, capMat };
                var lab = new GameObject("Label", typeof(MeshFilter), typeof(MeshRenderer));
                lab.transform.SetParent(visual.transform, false);
                lab.GetComponent<MeshFilter>().sharedMesh = label;
                lab.GetComponent<MeshRenderer>().sharedMaterial = labelMat;

                var glow = root.transform.Find("PickupGlow");
                if (glow != null) glow.localPosition = new Vector3(0, Base + Height + .25f, 0);
                var box = root.GetComponent<BoxCollider>();
                if (box != null) { box.center = new Vector3(0, Base + Height * .5f, 0); box.size = new Vector3(.45f, 1.1f, .45f); }
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            sb.AppendLine("PF_Bacchus updated");
            return sb.ToString();
        }

        /// <summary>Triangles of the straight (full-radius) part of the body, middle 60 %, pushed out 1.5 %.</summary>
        internal static Mesh LabelBand(Mesh glass, System.Text.StringBuilder sb, float from = .18f, float to = .74f)
        {
            var v = glass.vertices; var n = glass.normals; var tris = glass.triangles;
            float R(Vector3 p) => new Vector2(p.x, p.z).magnitude;
            float maxR = v.Max(R);
            var wall = v.Where(p => R(p) > maxR * .97f).Select(p => p.y).ToArray();
            float y0 = wall.Min(), y1 = wall.Max();
            float lo = Mathf.Lerp(y0, y1, from), hi = Mathf.Lerp(y0, y1, to);
            sb.AppendLine($"straight wall y {y0:F3}–{y1:F3}, label {lo:F3}–{hi:F3}");
            // The wall is a few long triangles, so the label is a generated sleeve just outside it.
            const int seg = 64; float r = maxR * 1.012f;
            var nv = new List<Vector3>(); var nn = new List<Vector3>(); var uv = new List<Vector2>(); var nt = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                nv.Add(d * r + Vector3.up * lo); nv.Add(d * r + Vector3.up * hi); nn.Add(d); nn.Add(d);
                uv.Add(new Vector2(i / (float)seg, 0)); uv.Add(new Vector2(i / (float)seg, 1));
                if (i < seg) { int k = i * 2; nt.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 }); }
            }
            var m = new Mesh { name = "BacchusLabel" };
            m.SetVertices(nv); m.SetNormals(nn); m.SetUVs(0, uv); m.SetTriangles(nt, 0); m.RecalculateBounds();
            return m;
        }

        /// <summary>Close-ups of the Bacchus pickups in the final level (edit mode) → Screenshots/Bacchus.</summary>
        public static string Shots()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "Bacchus"));
            Directory.CreateDirectory(dir);
            var items = Object.FindObjectsByType<RecoveryPickup>(FindObjectsSortMode.None).Where(p => p.ItemType == RecoveryItemType.Bacchus).OrderBy(p => p.name).ToArray();
            var sb = new System.Text.StringBuilder("bacchus " + items.Length + "\n");
            var go = new GameObject("BksShotCam") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>(); cam.enabled = false; cam.fieldOfView = 45; cam.nearClipPlane = .02f;
            var lightGo = new GameObject("BksShotLight") { hideFlags = HideFlags.HideAndDontSave };
            var key = lightGo.AddComponent<Light>(); key.type = LightType.Spot; key.range = 6; key.spotAngle = 50; key.intensity = 1.6f; key.transform.SetParent(go.transform, false);
            var rt = new RenderTexture(960, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            try
            {
                int i = 0;
                foreach (var p in items.Take(3))
                {
                    var model = p.transform.Find("BacchusModel");
                    var target = model != null ? model.position + Vector3.up * Height * .5f : p.transform.position + Vector3.up * .6f;
                    sb.AppendLine(p.name + " model " + (model != null) + " at " + p.transform.position);
                    foreach (var (tag, dist) in new[] { ("close", .75f), ("room", 2.6f) })
                    {
                        go.transform.position = target + new Vector3(.6f, .3f, -.75f).normalized * dist;
                        go.transform.LookAt(target);
                        BodycamPass.Render(cam, rt);
                        var tex = BodycamPass.Read(rt);
                        File.WriteAllBytes(Path.Combine(dir, $"bks{i}_{tag}.png"), tex.EncodeToPNG());
                        Object.DestroyImmediate(tex);
                    }
                    i++;
                }
            }
            finally { Object.DestroyImmediate(lightGo); Object.DestroyImmediate(go); rt.Release(); Object.DestroyImmediate(rt); }
            return sb.ToString();
        }
    }
}
#endif
