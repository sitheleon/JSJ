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
    /// Replaces the primitive water bottle pickup visuals with the Assets/_Game/Assets/Water.gltf model.
    /// The model (body, top ring, cap and 90 cap ribs, ~3.6 m tall in the file) is merged into one mesh with two
    /// submeshes (clear plastic, blue cap) scaled to a real bottle, plus an inner water volume. Only PF_WaterBottle
    /// is edited, so every placed water bottle (final level and prototypes) picks it up.
    /// </summary>
    public static class WaterBottlePass
    {
        const string ModelPath = "Assets/_Game/Assets/Water.gltf";
        const string PrefabPath = "Assets/Reservoir/Prefabs/Recovery/PF_WaterBottle.prefab";
        const string OutFolder = "Assets/_Game/Assets/WaterBottle";
        const float Height = .5f, Base = .34f;
        static readonly string[] OldParts = { "BottleBody", "BottleNeck", "BlueCap", "BottleLabel", "WaterBottleModel", "WaterFill" };

        [MenuItem("Reservoir/STEP 17/Apply Water Bottle Model")]
        static void Menu() => Debug.Log(Apply());

        public static string Apply()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model == null) return "model not found " + ModelPath;
            if (!AssetDatabase.IsValidFolder(OutFolder)) AssetDatabase.CreateFolder("Assets/_Game/Assets", "WaterBottle");
            var sb = new System.Text.StringBuilder();

            var temp = (GameObject)Object.Instantiate(model);
            Mesh bottle, water, label;
            try
            {
                temp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); temp.transform.localScale = Vector3.one;
                var filters = temp.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).ToArray();
                var bounds = new Bounds(filters[0].transform.TransformPoint(filters[0].sharedMesh.bounds.center), Vector3.zero);
                foreach (var f in filters)
                {
                    var b = f.sharedMesh.bounds;
                    for (int i = 0; i < 8; i++)
                        bounds.Encapsulate(f.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
                }
                float s = Height / bounds.size.y;
                var normalize = Matrix4x4.Scale(Vector3.one * s) * Matrix4x4.Translate(-new Vector3(bounds.center.x, bounds.min.y, bounds.center.z));
                sb.AppendLine($"model bounds {bounds.size} → scale {s:F5}, {filters.Length} meshes");

                bool IsCap(MeshFilter f) => f.GetComponent<Renderer>() is Renderer r && r.sharedMaterial != null ? r.sharedMaterial.name.StartsWith("Cap") : f.name.StartsWith("Cap");
                Mesh Merge(IEnumerable<MeshFilter> parts, Matrix4x4 extra)
                {
                    var m = new Mesh { indexFormat = IndexFormat.UInt32 };
                    m.CombineMeshes(parts.Select(f => new CombineInstance { mesh = f.sharedMesh, transform = extra * normalize * f.transform.localToWorldMatrix }).ToArray(), true, true);
                    return m;
                }
                var plastic = Merge(filters.Where(f => !IsCap(f)), Matrix4x4.identity);
                var cap = Merge(filters.Where(IsCap), Matrix4x4.identity);
                bottle = new Mesh { name = "WaterBottle", indexFormat = IndexFormat.UInt32 };
                bottle.CombineMeshes(new[] { new CombineInstance { mesh = plastic, transform = Matrix4x4.identity }, new CombineInstance { mesh = cap, transform = Matrix4x4.identity } }, false, false);
                bottle.RecalculateBounds();
                Object.DestroyImmediate(plastic); Object.DestroyImmediate(cap);

                // Water inside: the body shell shrunk towards the axis, filled to ~85 % of the body.
                var body = filters.FirstOrDefault(f => f.name == "Body");
                water = null;
                var bodyOnly = Merge(new[] { body }, Matrix4x4.identity);
                label = BacchusPass.LabelBand(bodyOnly, sb, .3f, .66f); label.name = "WaterBottleLabel";
                water = SolidFill(bodyOnly);
                Object.DestroyImmediate(bodyOnly);
                water.name = "WaterBottleFill"; water.RecalculateBounds();
                sb.AppendLine($"bottle mesh {bottle.vertexCount} verts, size {bottle.bounds.size:F3}; fill {water.bounds.size:F3}");
            }
            finally { Object.DestroyImmediate(temp); }

            bottle = SaveMesh(bottle, OutFolder + "/WaterBottle_Mesh.asset");
            water = SaveMesh(water, OutFolder + "/WaterBottle_Fill.asset");
            label = SaveMesh(label, OutFolder + "/WaterBottle_Label.asset");
            var labelMat = Mat("M_WaterBottle_Label", new Color(.12f, .48f, .98f, 1f), false, .45f);
            labelMat.EnableKeyword("_EMISSION"); labelMat.SetColor("_EmissionColor", new Color(.12f, .45f, 1.2f)); labelMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            var plasticMat = Mat("M_WaterBottle_Plastic", new Color(.78f, .9f, 1f, .34f), true, .95f);
            var capMat = Mat("M_WaterBottle_Cap", new Color(.16f, .3f, .78f, 1f), false, .55f);
            var waterMat = Mat("M_WaterBottle_Water", new Color(.22f, .6f, 1f, .62f), true, .97f);
            waterMat.EnableKeyword("_EMISSION"); waterMat.SetColor("_EmissionColor", new Color(.2f, .65f, 1.6f)); waterMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                foreach (var name in OldParts)
                {
                    var t = root.transform.Find(name);
                    if (t != null) { Object.DestroyImmediate(t.gameObject); sb.AppendLine("removed " + name); }
                }
                var visual = new GameObject("WaterBottleModel", typeof(MeshFilter), typeof(MeshRenderer));
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = new Vector3(0, Base, 0);
                visual.GetComponent<MeshFilter>().sharedMesh = bottle;
                var r = visual.GetComponent<MeshRenderer>(); r.sharedMaterials = new[] { plasticMat, capMat }; r.shadowCastingMode = ShadowCastingMode.On;

                var fill = new GameObject("WaterFill", typeof(MeshFilter), typeof(MeshRenderer));
                fill.transform.SetParent(visual.transform, false);
                fill.GetComponent<MeshFilter>().sharedMesh = water;
                var fr = fill.GetComponent<MeshRenderer>(); fr.sharedMaterial = waterMat; fr.shadowCastingMode = ShadowCastingMode.Off;

                var glow = root.transform.Find("PickupGlow");
                if (glow != null) { glow.localPosition = new Vector3(0, Base + Height + .25f, 0); var gl = glow.GetComponent<Light>(); if (gl != null) { gl.intensity = 2.6f; gl.range = 3.6f; } }
                var labGo = new GameObject("Label", typeof(MeshFilter), typeof(MeshRenderer));
                labGo.transform.SetParent(visual.transform, false);
                labGo.GetComponent<MeshFilter>().sharedMesh = label; labGo.GetComponent<MeshRenderer>().sharedMaterial = labelMat;
                var box = root.GetComponent<BoxCollider>();
                if (box != null) { box.center = new Vector3(0, Base + Height * .5f, 0); box.size = new Vector3(.45f, Mathf.Max(1.1f, Height + .4f), .45f); }
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            sb.AppendLine("PF_WaterBottle updated");

            // STEP 15 dimmed every room light, pickup glows included, as scene overrides: clear them for water bottles.
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            int reverted = 0;
            foreach (var p in Object.FindObjectsByType<RecoveryPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(p => p.ItemType == RecoveryItemType.WaterBottle))
                foreach (var l in p.GetComponentsInChildren<Light>(true))
                    if (PrefabUtility.IsPartOfPrefabInstance(l)) { PrefabUtility.RevertObjectOverride(l, InteractionMode.AutomatedAction); reverted++; }
            foreach (var rec in Object.FindObjectsByType<AtmosphereRecord>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var keep = Enumerable.Range(0, rec.lights.Length).Where(i => rec.lights[i] == null || rec.lights[i].GetComponentInParent<RecoveryPickup>() == null).ToArray();
                rec.lights = keep.Select(i => rec.lights[i]).ToArray(); rec.ranges = keep.Select(i => rec.ranges[i]).ToArray(); rec.intensities = keep.Select(i => rec.intensities[i]).ToArray();
                EditorUtility.SetDirty(rec);
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene()); EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            sb.AppendLine("pickup glow overrides reverted " + reverted);
            return sb.ToString();
        }


        /// <summary>Closed water cylinder inside the straight part of the body (outward normals, top and bottom caps).</summary>
        static Mesh SolidFill(Mesh body)
        {
            var v = body.vertices;
            float R(Vector3 p) => new Vector2(p.x, p.z).magnitude;
            float maxR = v.Max(R);
            var wall = v.Where(p => R(p) > maxR * .97f).Select(p => p.y).ToArray();
            float y0 = wall.Min() + .008f, y1 = Mathf.Lerp(wall.Min(), wall.Max(), .96f), r = maxR * .9f;
            const int seg = 48;
            var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nt = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                nv.Add(d * r + Vector3.up * y0); nv.Add(d * r + Vector3.up * y1); nn.Add(d); nn.Add(d);
                if (i < seg) { int k = i * 2; nt.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 }); }
            }
            foreach (var (y, up) in new[] { (y1, true), (y0, false) })
            {
                int c = nv.Count; nv.Add(Vector3.up * y); nn.Add(up ? Vector3.up : Vector3.down);
                for (int i = 0; i <= seg; i++) { float a = i / (float)seg * Mathf.PI * 2f; nv.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r)); nn.Add(up ? Vector3.up : Vector3.down); }
                for (int i = 0; i < seg; i++) { if (up) nt.AddRange(new[] { c, c + i + 2, c + i + 1 }); else nt.AddRange(new[] { c, c + i + 1, c + i + 2 }); }
            }
            var m = new Mesh { name = "WaterBottleFill" };
            m.SetVertices(nv); m.SetNormals(nn); m.SetTriangles(nt, 0); m.RecalculateBounds();
            return m;
        }

        internal static Mesh SaveMesh(Mesh mesh, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, existing); Object.DestroyImmediate(mesh); EditorUtility.SetDirty(existing); return existing;
        }

        internal static Material Mat(string name, Color color, bool transparent, float smooth, string folder = OutFolder, float metallic = 0f)
        {
            string path = folder + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", color); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metallic);
            if (transparent)
            {
                m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_ZWrite", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = (int)RenderQueue.Transparent;
                m.SetOverrideTag("RenderType", "Transparent");
            }
            else
            {
                m.SetFloat("_Surface", 0f); m.SetFloat("_ZWrite", 1f); m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Geometry; m.SetOverrideTag("RenderType", "Opaque");
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Close-up of every water bottle in the final level (edit mode, no post) → Screenshots/WaterBottle.</summary>
        public static string Shots()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "WaterBottle"));
            Directory.CreateDirectory(dir);
            var bottles = Object.FindObjectsByType<RecoveryPickup>(FindObjectsSortMode.None).Where(p => p.ItemType == RecoveryItemType.WaterBottle).OrderBy(p => p.name).ToArray();
            var sb = new System.Text.StringBuilder("bottles " + bottles.Length + "\n");
            var go = new GameObject("BottleShotCam") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>(); cam.enabled = false; cam.fieldOfView = 50; cam.nearClipPlane = .02f;
            var lightGo = new GameObject("BottleShotLight") { hideFlags = HideFlags.HideAndDontSave };
            var key = lightGo.AddComponent<Light>(); key.type = LightType.Spot; key.range = 6; key.spotAngle = 50; key.intensity = 1.6f; key.transform.SetParent(go.transform, false);
            var rt = new RenderTexture(960, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            try
            {
                int i = 0;
                foreach (var p in bottles.Take(3))
                {
                    var model = p.transform.Find("WaterBottleModel");
                    var target = model != null ? model.position + Vector3.up * Height * .5f : p.transform.position + Vector3.up * .6f;
                    sb.AppendLine(p.name + " model " + (model != null) + " at " + p.transform.position);
                    var dirFlat = new Vector3(.6f, .35f, -.75f).normalized;
                    foreach (var (tag, dist) in new[] { ("close", 1.1f), ("room", 3.2f) })
                    {
                        go.transform.position = target + dirFlat * dist;
                        go.transform.LookAt(target);
                        BodycamPass.Render(cam, rt);
                        var tex = BodycamPass.Read(rt);
                        File.WriteAllBytes(Path.Combine(dir, $"bottle{i}_{tag}.png"), tex.EncodeToPNG());
                        Object.DestroyImmediate(tex);
                    }
                    i++;
                }
            }
            finally { Object.DestroyImmediate(lightGo); Object.DestroyImmediate(go); rt.Release(); Object.DestroyImmediate(rt); }
            return sb.ToString();
        }

        /// <summary>Play mode: player's eye view of each water bottle with the bodycam post and the player's torch → Screenshots/WaterBottle/play_*.</summary>
        public static string PlayShots()
        {
            if (!Application.isPlaying) return "not playing";
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "WaterBottle"));
            var player = Object.FindAnyObjectByType<ReservoirFirstPersonController>();
            var pcam = player.GetComponentInChildren<Camera>(true);
            var bottles = Object.FindObjectsByType<RecoveryPickup>(FindObjectsSortMode.None).Where(p => p.ItemType == RecoveryItemType.WaterBottle).OrderBy(p => p.name).ToArray();
            var sb = new System.Text.StringBuilder("play bottles " + bottles.Length + "\n");
            var go = new GameObject("BottlePlayCam") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>(); cam.CopyFrom(pcam); cam.targetTexture = null; cam.enabled = false;
            var data = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); data.renderPostProcessing = true; data.volumeLayerMask = ~0;
            var flash = player.GetComponent<PlayerFlashlight>(); var torch = flash != null ? flash.torch : null;
            Transform tp = torch != null ? torch.transform.parent : null; Vector3 tl = torch != null ? torch.transform.localPosition : Vector3.zero; Quaternion tr = torch != null ? torch.transform.localRotation : Quaternion.identity;
            if (torch != null) torch.transform.SetParent(go.transform, false);
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            try
            {
                int i = 0;
                foreach (var p in bottles.Take(4))
                {
                    var target = p.transform.position + Vector3.up * (Base + Height * .5f);
                    foreach (var (tag, dist, torchOn) in new[] { ("near", 1.6f, true), ("far", 4.5f, true), ("dark", 4.5f, false) })
                    {
                        var flat = new Vector3(.55f, 0, -.83f).normalized;
                        for (int k = 0; k < 16; k++) { var d = Quaternion.Euler(0, k * 22.5f, 0) * new Vector3(.55f, 0, -.83f).normalized; var from = new Vector3(target.x, p.transform.position.y + 1.45f, target.z) + d * dist; if (!Physics.Linecast(from, target, ~0, QueryTriggerInteraction.Ignore)) { flat = d; break; } }
                        go.transform.position = new Vector3(target.x, p.transform.position.y + 1.45f, target.z) + flat * dist;
                        go.transform.LookAt(target);
                        if (torch != null) torch.enabled = torchOn;
                        BodycamPass.Render(cam, rt);
                        var tex = BodycamPass.Read(rt);
                        File.WriteAllBytes(Path.Combine(dir, $"play_bottle{i}_{tag}.png"), tex.EncodeToPNG());
                        Object.DestroyImmediate(tex);
                    }
                    sb.AppendLine(p.name + " pos " + p.transform.position + " renderers: " + string.Join(", ", p.GetComponentsInChildren<Renderer>().Select(x => x.name + "[" + string.Join("/", x.sharedMaterials.Select(m => m == null ? "null" : m.name + "{" + string.Join(" ", m.shaderKeywords) + "}")) + "] on=" + x.enabled + " vis=" + x.isVisible)) + " light " + (p.GetComponentInChildren<Light>() is Light L ? L.intensity + "/" + L.range : "none"));
                    i++;
                }
            }
            finally
            {
                if (torch != null) { torch.enabled = true; torch.transform.SetParent(tp, false); torch.transform.localPosition = tl; torch.transform.localRotation = tr; }
                Object.DestroyImmediate(go); rt.Release(); Object.DestroyImmediate(rt);
            }
            return sb.ToString();
        }
    }

    /// <summary>Dev-only: opens the final level, plays, runs a bridge command after 5 s, writes play.txt, exits.</summary>
    [InitializeOnLoad]
    static class PlayModeRunner
    {
        const string Key = "Reservoir.PlayModeRunner";
        static double at;
        static PlayModeRunner() { EditorApplication.update += Tick; }
        public static string Start(string cmd)
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            SessionState.SetString(Key, cmd); at = 0; EditorApplication.EnterPlaymode();
            return "play → " + cmd;
        }
        static void Tick()
        {
            string cmd = SessionState.GetString(Key, "");
            if (cmd == "" || !EditorApplication.isPlaying) return;
            if (at == 0) { at = EditorApplication.timeSinceStartup + 5; return; }
            if (EditorApplication.timeSinceStartup < at) return;
            SessionState.SetString(Key, "");
            string r; try { r = ClaudeEditorBridge.RunAll(cmd); } catch (System.Exception e) { r = "ERROR " + e; }
            File.WriteAllText(Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "ClaudeBridge")), "play.txt"), r + "\nDONE");
            EditorApplication.ExitPlaymode();
        }
    }
}
#endif
