#if UNITY_EDITOR
using System;
using System.Collections.Generic;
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
    /// <summary>
    /// STEP 13 — replaces the visible shell of corridor rooms in Level_Reservoir_Final with downloaded sewer models.
    ///  · each slot (see SewerEnvironmentSettings) maps a model folder to a room root under LevelGeometry
    ///  · the model is measured with raycasts (walkway height, inner width, inner ceiling) and fitted to the room,
    ///    then tiled along the room's long axis (or placed once)
    ///  · the blockout floor / ceiling / side wall renderers are hidden, their colliders stay → gameplay and NavMesh unchanged
    ///  · non-URP materials are converted to URP/Lit copies
    /// Re-runnable: previous SewerEnv_* roots are removed and hidden renderers restored first.
    /// </summary>
    public static class SewerEnvironmentPass
    {
        const string SewerRoot = "Assets/_Game/Sewer";
        const string SettingsPath = SewerRoot + "/SewerEnvironmentSettings.asset";
        const string MaterialDir = SewerRoot + "/Materials_URP";
        const string EnvPrefix = "SewerEnv_";
        const float WallInset = .15f;          // half thickness of the blockout wall cubes
        static readonly Vector3 ProbeOrigin = new Vector3(0, -5000, 0);
        static readonly string[] ModelExt = { ".fbx", ".obj", ".glb", ".gltf", ".blend", ".dae" };

        [MenuItem("Reservoir/STEP 13/Apply Sewer Environment")]
        public static void ApplyMenu()
        {
            try
            {
                string result = Apply();
                Debug.Log("[STEP13] " + result);
                EditorUtility.DisplayDialog("Reservoir STEP 13", result, "OK");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorUtility.DisplayDialog("Reservoir STEP 13", e.Message, "OK");
            }
        }

        [MenuItem("Reservoir/STEP 13/Remove Sewer Environment")]
        public static void RemoveMenu() => EditorUtility.DisplayDialog("Reservoir STEP 13", Remove(), "OK");

        public static string Remove()
        {
            OpenFinal();
            int n = RemoveExisting();
            string spawn = StartPlacePass.UpdateSpawn(false);
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            return "Removed " + n + " sewer environment root(s). " + spawn;
        }

        /// <summary>Extra review shots for the sewer rooms + a top-down plan cut at 2.6 m (everything above is clipped).</summary>
        public static string CaptureSewerShots()
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "Sewer"));
            Directory.CreateDirectory(dir);
            var shots = new (string name, Vector3 eye, Vector3 look)[]
            {
                ("s01_reservoir_entry", new Vector3(0, 1.65f, 18.8f), new Vector3(0, 1.2f, 32f)),
                ("s02_reservoir_back", new Vector3(3, 1.65f, 40.5f), new Vector3(-2, 1.2f, 24f)),
                ("s03_reservoir_side", new Vector3(-7, 2.4f, 30f), new Vector3(8, 1.5f, 30f)),
                ("s04_control_center", new Vector3(0, 1.65f, 50f), new Vector3(10, 1.4f, 49f)),
                ("s05_control_entry", new Vector3(0, 1.65f, 42.8f), new Vector3(0, 1.4f, 58f)),
                ("s06_corridor_back", new Vector3(0, 1.65f, 83f), new Vector3(0, 1.5f, 58f)),
                ("s07_west_end", new Vector3(-27f, 1.65f, 49f), new Vector3(-8f, 1.4f, 49f)),
                ("s08_east_end", new Vector3(27f, 1.65f, 51f), new Vector3(8f, 1.4f, 48f)),
                ("s09_control_ne", new Vector3(-3f, 1.65f, 46f), new Vector3(6f, 1.6f, 57f)),
                ("s10_control_sw", new Vector3(3f, 1.65f, 55f), new Vector3(-6f, 1.6f, 43f)),
                ("s11_west_from_door", new Vector3(-8.5f, 1.65f, 49f), new Vector3(-28f, 0f, 49f)),
            };
            var go = new GameObject("SewerReviewCamera") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 75f; cam.nearClipPlane = .05f; cam.farClipPlane = 150f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.09f, .14f, .15f); // as FirstPersonPlayer
            var data = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            data.renderPostProcessing = true; data.volumeLayerMask = ~0; data.renderShadows = true;
            const int w = 1280, h = 720;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            int saved = 0;
            try
            {
                foreach (var (name, eye, look) in shots)
                {
                    go.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
                    Save(cam, rt, Path.Combine(dir, name + ".png")); saved++;
                }
                // Plan: orthographic, looking down from 2.6 m, covers x -31..31, z -1..93.
                cam.orthographic = true; cam.orthographicSize = 47f; cam.nearClipPlane = 0f; cam.farClipPlane = 12f;
                data.renderPostProcessing = false;
                var planRt = new RenderTexture(660, 1000, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                go.transform.SetPositionAndRotation(new Vector3(0, 2.6f, 46f), Quaternion.Euler(90, 0, 0));
                var amb = RenderSettings.ambientLight; var mode = RenderSettings.ambientMode; var fog = RenderSettings.fog;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(.6f, .6f, .6f); RenderSettings.fog = false;
                try { Save(cam, planRt, Path.Combine(dir, "s00_plan_cut_2m6.png")); saved++; }
                finally { RenderSettings.ambientMode = mode; RenderSettings.ambientLight = amb; RenderSettings.fog = fog; planRt.Release(); Object.DestroyImmediate(planRt); }
            }
            finally { Object.DestroyImmediate(go); rt.Release(); Object.DestroyImmediate(rt); }
            return "sewer shots: " + saved + " → Screenshots/Sewer";
        }

        /// <summary>Debug: glTF axis check + world bounds of every placed environment root.</summary>
        public static string Dump()
        {
            var sb = new StringBuilder();
            var kit = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Sewer/Corridor2/sewer.glb");
            if (kit != null)
            {
                var k = Object.Instantiate(kit);
                foreach (var name in new[] { "sewerCross", "sewerSraight" })
                {
                    var t = k.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name);
                    if (t != null) sb.AppendLine("kit " + name + " bounds " + B(t.gameObject));
                }
                Object.DestroyImmediate(k);
            }
            OpenFinal();
            sb.AppendLine("-- large renderers outside SewerEnv (>18 m):");
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (r.GetComponentInParent<EnvironmentShellHidden>() != null || !r.enabled) continue;
                var sz = r.bounds.size;
                if (Mathf.Max(sz.x, sz.z) < 18f) continue;
                string path = r.name; for (var t = r.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
                sb.AppendLine("  " + path + " " + r.bounds.min.ToString("F1") + " .. " + r.bounds.max.ToString("F1"));
            }
            foreach (var m in Object.FindObjectsByType<EnvironmentShellHidden>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                sb.AppendLine("== " + m.name + " hidden=" + m.hiddenRenderers.Length + " bounds " + B(m.gameObject));
                foreach (Transform piece in m.transform)
                    sb.AppendLine("  " + piece.name + " lp=" + piece.localPosition + " ls=" + piece.localScale + " renderers=" +
                                  piece.GetComponentsInChildren<Renderer>(true).Length + " " + B(piece.gameObject));
                foreach (var r in m.GetComponentsInChildren<Renderer>(true).OrderByDescending(r => r.bounds.size.sqrMagnitude).Take(6))
                    sb.AppendLine("    big " + r.name + " " + r.bounds.min.ToString("F1") + " .. " + r.bounds.max.ToString("F1"));
            }
            return sb.ToString();
        }

        static string B(GameObject g)
        {
            var rs = g.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return "(none)";
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            return b.min.ToString("F2") + " .. " + b.max.ToString("F2");
        }

        static void Save(Camera cam, RenderTexture rt, string path)
        {
            var request = new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = rt };
            if (UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(cam, request)) UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(cam, request);
            else { cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; }
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        [MenuItem("Reservoir/STEP 13/Select Settings")]
        public static void SelectSettings()
        {
            Selection.activeObject = LoadOrCreateSettings();
            EditorGUIUtility.PingObject(Selection.activeObject);
        }

        public static string Apply()
        {
            var settings = LoadOrCreateSettings();
            OpenFinal();
            var geometry = GameObject.Find("LevelGeometry");
            if (geometry == null) throw new InvalidOperationException("LevelGeometry not found in Final scene.");
            RemoveExisting();

            var log = new StringBuilder();
            int applied = 0;
            foreach (var slot in settings.slots)
            {
                if (!slot.enabled) { log.AppendLine(slot.label + ": disabled"); continue; }
                var models = FindModels(slot);
                if (models.Count == 0) { log.AppendLine(slot.label + ": no model in " + slot.folder + " (skipped)"); continue; }
                var room = geometry.transform.Find(slot.room);
                if (room == null) { log.AppendLine(slot.label + ": room " + slot.room + " not found (skipped)"); continue; }
                try
                {
                    log.AppendLine(slot.label + ": " + ApplySlot(slot, room, models));
                    applied++;
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    log.AppendLine(slot.label + ": FAILED — " + e.Message);
                }
            }

            log.AppendLine(StartPlacePass.UpdateSpawn(geometry.transform.Find(EnvPrefix + StartPlacePass.Room) != null));
            log.AppendLine(CollisionFixPass.Apply()); // hidden walls the model is open behind → shown again, etc.
            WriteCredits();
            var scene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return applied + " corridor(s) applied.\n" + log;
        }

        // ---------------------------------------------------------------- slot

        struct Fit
        {
            public float yaw;
            public Vector3 anchor;      // model-space point (inner centre X, walkway Y, start Z) after yaw
            public float innerWidth, innerHeight, length, outerWidth, outerCenterX;
        }

        /// <summary>A chosen spot of a big model: regionCenter goes to the room centre (length 0 → centred by the Single placement).</summary>
        static Fit RegionFit(SewerSlot slot)
        {
            float yaw = slot.yawOverride >= 0 ? slot.yawOverride : 0f;
            return new Fit
            {
                yaw = yaw,
                anchor = Quaternion.Euler(0, yaw, 0) * slot.regionCenter,
                innerWidth = 1, innerHeight = 1, outerWidth = 1, length = 0,
            };
        }

        static string ApplySlot(SewerSlot slot, Transform room, List<GameObject> models)
        {
            // Room footprint from the blockout floor / ceiling cubes.
            var floor = room.Find("Floor")?.GetComponent<Renderer>();
            if (floor == null) throw new InvalidOperationException("Floor renderer missing in " + room.name);
            var ceiling = room.Find("Ceiling")?.GetComponent<Renderer>();
            Bounds fb = floor.bounds;
            float floorTop = fb.max.y;
            float roomHeight = (ceiling != null ? ceiling.bounds.min.y : floorTop + 4f) - floorTop;
            bool runZ = fb.size.z >= fb.size.x;
            float roomLength = runZ ? fb.size.z : fb.size.x;
            float roomWidth = runZ ? fb.size.x : fb.size.z;
            float innerW = roomWidth - 2 * WallInset;

            // Env root sits at the start of the run; its +Z is the run direction, +X lateral.
            var envRoot = new GameObject(EnvPrefix + room.name);
            envRoot.transform.SetParent(room.parent, false);
            envRoot.transform.SetPositionAndRotation(
                runZ ? new Vector3(fb.center.x, floorTop, fb.min.z) : new Vector3(fb.min.x, floorTop, fb.center.z),
                Quaternion.Euler(0, runZ ? 0 : 90, 0));
            envRoot.isStatic = true;

            // Measure each distinct model once and derive its scale.
            var fits = new Dictionary<GameObject, Fit>();
            var scales = new Dictionary<GameObject, Vector3>();
            foreach (var model in models)
            {
                var f = slot.useRegion ? RegionFit(slot) : Measure(model, slot);
                fits[model] = f;
                float sx, sy;
                if (slot.fixedScale > 0) sx = sy = slot.fixedScale;
                else if (slot.fit == SewerFitMode.StretchAll)
                {
                    f.anchor.x = f.outerCenterX; fits[model] = f;
                    sx = roomWidth / f.outerWidth;
                    float szAll = roomLength / f.length;
                    sy = slot.heightScale > 0 ? slot.heightScale : (sx + szAll) * .5f; // vault may rise above the hidden ceiling
                    scales[model] = new Vector3(sx, sy, szAll) * slot.scaleMultiplier;
                    continue;
                }
                else if (slot.fit == SewerFitMode.StretchToRoom) { sx = innerW / f.innerWidth; sy = roomHeight / f.innerHeight; }
                else
                {
                    sx = sy = innerW / f.innerWidth;
                    if (f.innerHeight * sy < 2.4f) sx = sy = 2.4f / f.innerHeight; // keep head room
                }
                if (slot.heightScale > 0) sy = slot.heightScale;
                sx *= slot.scaleMultiplier; sy *= slot.scaleMultiplier;
                float sz = slot.fixedScale > 0 || slot.fit == SewerFitMode.Uniform ? sx : (sx + sy) * .5f;
                scales[model] = new Vector3(sx, sy, sz);
            }

            // Sequence of pieces along the run.
            var sequence = new List<GameObject>();
            float total = 0;
            if (slot.placement == SewerPlacement.Tile)
            {
                for (int i = 0; i < 400; i++)
                {
                    var m = models[i % models.Count];
                    float len = fits[m].length * scales[m].z;
                    if (sequence.Count > 0 && total + len * .5f > roomLength) break;
                    sequence.Add(m); total += len;
                }
            }
            else { sequence.Add(models[0]); total = fits[models[0]].length * scales[models[0]].z; }
            // Tile: stretch slightly so the run ends exactly at the room's end. Single: centre it.
            float zStretch = slot.placement == SewerPlacement.Tile ? roomLength / total : 1f;
            float z = slot.placement == SewerPlacement.Tile ? 0f : (roomLength - total) * .5f;

            var instantiated = new List<GameObject>();
            for (int i = 0; i < sequence.Count; i++)
            {
                var model = sequence[i];
                var f = fits[model];
                var s = scales[model]; s.z *= zStretch;
                var piece = new GameObject(model.name + "_" + i.ToString("00"));
                piece.transform.SetParent(envRoot.transform, false);
                piece.transform.localPosition = new Vector3(0, 0, z) + slot.offset;
                piece.transform.localScale = s;
                var inst = MakeInstance(model, slot, piece.transform);
                inst.transform.localRotation = Quaternion.Euler(0, f.yaw, 0) * model.transform.localRotation;
                inst.transform.localPosition = -f.anchor;
                instantiated.Add(inst);
                z += f.length * s.z;
            }

            int cropped = 0;
            if (slot.cropToRoom)
            {
                float h = Mathf.Max(roomHeight, slot.cropHeight);
                var size = runZ ? new Vector3(fb.size.x + 2 * slot.cropMargin.x, h + 3f, fb.size.z + 2 * slot.cropMargin.y)
                                : new Vector3(fb.size.x + 2 * slot.cropMargin.y, h + 3f, fb.size.z + 2 * slot.cropMargin.x);
                var box = new Bounds(new Vector3(fb.center.x, floorTop + h * .5f - 1.5f, fb.center.z), size);
                for (int i = 0; i < instantiated.Count; i++)
                    cropped += CropTriangles(instantiated[i], box, room.name + "_" + i);
            }

            int converted = 0, colliders = 0;
            foreach (var inst in instantiated)
            {
                foreach (var t in inst.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    bool changed = false;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        var fixedMat = EnsureUrp(mats[m]);
                        if (fixedMat != mats[m]) { mats[m] = fixedMat; changed = true; converted++; }
                    }
                    if (changed) r.sharedMaterials = mats;
                }
                if (slot.addMeshColliders)
                    foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
                        if (mf.sharedMesh != null && mf.GetComponent<Collider>() == null)
                        { mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh; colliders++; }
            }

            var hidden = new List<Renderer>();
            if (slot.hideShell)
            {
                var roots = new List<Transform> { room };
                var art = GameObject.Find(room.name + "_Art");
                if (art != null) roots.Add(art.transform);
                foreach (var root in roots)
                    foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                        if (r.enabled && IsShell(r, root, fb, floorTop, roomHeight, runZ))
                        { r.enabled = false; hidden.Add(r); }
            }
            // Props whose bounds are far larger than the room (a failed STEP 09 fit) → hide, show their cover cube instead.
            var shown = new List<Renderer>();
            var roomBox = new Bounds(fb.center, fb.size + new Vector3(6, 100, 6));
            foreach (var r in room.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled || r.transform.IsChildOf(envRoot.transform)) continue;
                var rb = r.bounds;
                if (roomBox.Contains(rb.min) && roomBox.Contains(rb.max)) continue;
                if (Mathf.Max(rb.size.x, rb.size.z) < 8f) continue;
                if (r.name == "Floor" || r.name == "Ceiling" || r.name.StartsWith("Wall") || r.name.Contains("Pipe")) continue;
                r.enabled = false; hidden.Add(r);
                for (var t = r.transform; t != null && t != room; t = t.parent)
                    if (t.name.StartsWith("CC0_")) { var cube = FindCover(t, room); if (cube != null && !cube.enabled) { cube.enabled = true; shown.Add(cube); } break; }
            }

            var disabledColliders = new List<Collider>();
            if (slot.hideDressing) HideDressing(room, envRoot.transform, fb, floorTop, roomHeight, hidden, disabledColliders);

            if (slot.hideShell)
            {
                AddVoidCap(envRoot.transform, fb, slot);
                AddCurtains(envRoot.transform, fb, floorTop, roomHeight, runZ, slot);
                if (slot.fillFloor) AddFillFloor(envRoot.transform, fb, floorTop);
                if (slot.sideWalls) AddSideWalls(envRoot.transform, fb, floorTop, runZ, slot);
                if (slot.channelWaterDepth > 0) AddChannelWater(envRoot.transform, fb, floorTop, slot.channelWaterDepth);
            }
            var marker = envRoot.AddComponent<EnvironmentShellHidden>();
            marker.hiddenRenderers = hidden.Distinct().ToArray();
            marker.shownRenderers = shown.ToArray();
            marker.disabledColliders = disabledColliders.Distinct().ToArray();

            var f0 = fits[models[0]]; var s0 = scales[models[0]];
            return string.Format("{0} piece(s) [{1}] in {2} ({3:0.0}×{4:0.0}×{5:0.0} m); first piece inner {6:0.00}×{7:0.00} len {8:0.00}, " +
                                 "scale {9:0.###}/{10:0.###}/{11:0.###}, yaw {12}; {13} shell renderer(s) hidden, {14} part(s) cropped, " +
                                 "{15} material(s) converted, {16} mesh collider(s), {17} dressing collider(s) off",
                sequence.Count, string.Join(", ", models.Select(m => m.name)), room.name, roomWidth, roomHeight, roomLength,
                f0.innerWidth, f0.innerHeight, f0.length, s0.x, s0.y, s0.z * zStretch, f0.yaw, hidden.Count, cropped, converted, colliders,
                marker.disabledColliders.Length);
        }

        static readonly string[] DressingRoots = { "RealisticProps", "RealisticProps2" };
        static readonly string[] KeepNames = { "Sign", "Guide", "Label", "Portal", "Lintel", "Jamb", "Header", "RearWall", "Trigger", "Water" };

        /// <summary>
        /// Old room dressing inside the footprint: the room's own pipes / fixtures / doors, its ArtPass trims and the CC0 prop roots.
        /// Gameplay objects live under other roots (pickups, STEP 15 baffles, session) and are never touched.
        /// </summary>
        static void HideDressing(Transform room, Transform envRoot, Bounds fb, float floorTop, float roomHeight, List<Renderer> hidden, List<Collider> colliders)
        {
            var roots = new List<Transform> { room };
            var art = GameObject.Find(room.name + "_Art"); if (art != null) roots.Add(art.transform);
            foreach (var n in DressingRoots) { var g = GameObject.Find(n); if (g != null) roots.Add(g.transform); }
            // Footprint, minus the doorway frame at the far end.
            float x0 = fb.min.x - .6f, x1 = fb.max.x + .6f, z0 = fb.min.z - .3f, z1 = fb.max.z - .4f, yMax = floorTop + roomHeight + .5f;
            foreach (var root in roots)
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.enabled || r is ParticleSystemRenderer || r.transform.IsChildOf(envRoot)) continue;
                    var c = r.bounds.center;
                    if (c.x < x0 || c.x > x1 || c.z < z0 || c.z > z1 || c.y > yMax) continue;
                    if (KeepNames.Any(k => r.name.Contains(k))) continue;
                    if (r.name == "Floor" || r.name == "Ceiling" || r.name.StartsWith("Wall_")) continue; // structural colliders stay
                    if (r.GetComponentInParent<RecoveryPickup>() != null || r.GetComponentInParent<HorrorEventTrigger>() != null) continue;
                    r.enabled = false; hidden.Add(r);
                    // Solid colliders of the prop (on the renderer or its prop root below the dressing root).
                    for (var t = r.transform; t != null && t != root; t = t.parent)
                        foreach (var col in t.GetComponents<Collider>())
                            if (col.enabled && !col.isTrigger) { col.enabled = false; colliders.Add(col); }
                }
        }

        /// <summary>Unlit black slab just above the model so gaps above the vault read as darkness, not background.</summary>
        static void AddVoidCap(Transform envRoot, Bounds floor, SewerSlot slot)
        {
            var rs = envRoot.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return;
            float top = rs.Max(r => r.bounds.max.y);
            const string path = SewerRoot + "/M_SewerVoid.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "M_SewerVoid" };
                mat.SetColor("_BaseColor", new Color(.01f, .012f, .012f));
                AssetDatabase.CreateAsset(mat, path);
            }
            var cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cap.name = "VoidCap";
            Object.DestroyImmediate(cap.GetComponent<Collider>());
            cap.transform.SetParent(envRoot, true);
            float m = Mathf.Max(slot.cropMargin.x, slot.cropMargin.y) + 2f;
            cap.transform.position = new Vector3(floor.center.x, top + .35f, floor.center.z);
            cap.transform.rotation = Quaternion.identity;
            cap.transform.localScale = new Vector3(floor.size.x + 2 * m, .3f, floor.size.z + 2 * m);
            var cr = cap.GetComponent<Renderer>();
            cr.sharedMaterial = mat;
            cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cap.isStatic = true;
        }

        /// <summary>Nearest disabled "Crate" cube in the room (the cover object a CC0 prop was fitted over).</summary>
        static Renderer FindCover(Transform prop, Transform room)
        {
            var parent = prop.parent != null ? prop.parent : room;
            Vector3 p = prop.position;
            return parent.GetComponentsInChildren<MeshRenderer>(true)
                         .Where(r => r.name == "Crate" && !r.enabled)
                         .OrderBy(r => (r.transform.position - p).sqrMagnitude).FirstOrDefault();
        }

        /// <summary>
        /// Bulkhead walls just outside the room's run ends, with a 4 × 3 m doorway (the level's portal size), from the floor
        /// up to the void cap. They close the gaps where a neighbouring room's model is narrower / lower than this one.
        /// </summary>
        static void AddCurtains(Transform envRoot, Bounds floor, float floorTop, float roomHeight, bool runZ, SewerSlot slot)
        {
            var cap = envRoot.Find("VoidCap");
            if (cap == null) return;
            float top = cap.position.y;
            float bottom = Mathf.Min(floorTop, envRoot.GetComponentsInChildren<Renderer>(true).Where(r => r.name != "VoidCap")
                                                     .Select(r => r.bounds.min.y).DefaultIfEmpty(floorTop).Min()) - .2f;
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/ArtPass/Materials/M_Concrete_Damp.mat")
                      ?? cap.GetComponent<Renderer>().sharedMaterial;
            const float doorW = 4f, doorH = 3f, t = .2f;
            float half = (runZ ? floor.size.x : floor.size.z) * .5f + slot.cropMargin.x + 2f;
            float centre = runZ ? floor.center.x : floor.center.z;
            var ends = new List<(float pos, float outward)>();
            if (slot.curtainStart) ends.Add((runZ ? floor.min.z : floor.min.x, -1f));
            if (slot.curtainEnd) ends.Add((runZ ? floor.max.z : floor.max.x, 1f));
            foreach (var (pos, outward) in ends)
            {
                float run = pos + outward * (.25f + t * .5f);
                // (lateral min, lateral max, y min, y max) in room space
                var parts = new[]
                {
                    (-half, -doorW * .5f, bottom, top),
                    (doorW * .5f, half, bottom, top),
                    (-doorW * .5f, doorW * .5f, floorTop + doorH, top),
                    (-doorW * .5f, doorW * .5f, bottom, floorTop - .02f), // under the doorway (channel / pit)
                };
                foreach (var (l0, l1, y0, y1) in parts)
                {
                    if (y1 - y0 < .05f) continue;
                    var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    g.name = "Bulkhead";
                    Object.DestroyImmediate(g.GetComponent<Collider>());
                    g.transform.SetParent(envRoot, true);
                    float lc = centre + (l0 + l1) * .5f, lw = l1 - l0, yc = (y0 + y1) * .5f, h = y1 - y0;
                    g.transform.position = runZ ? new Vector3(lc, yc, run) : new Vector3(run, yc, lc);
                    g.transform.rotation = Quaternion.identity;
                    g.transform.localScale = runZ ? new Vector3(lw, h, t) : new Vector3(t, h, lw);
                    g.GetComponent<Renderer>().sharedMaterial = mat;
                    g.isStatic = true;
                }
            }
        }

        /// <summary>Solid walls along both long sides, just outside the crop box (for cropped level models).</summary>
        static void AddSideWalls(Transform envRoot, Bounds floor, float floorTop, bool runZ, SewerSlot slot)
        {
            var cap = envRoot.Find("VoidCap");
            if (cap == null) return;
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/ArtPass/Materials/M_Concrete_Damp.mat");
            float top = cap.position.y, bottom = floorTop - 3f;
            float half = (runZ ? floor.size.x : floor.size.z) * .5f + slot.cropMargin.x + .25f;
            float len = (runZ ? floor.size.z : floor.size.x) + 2 * slot.cropMargin.y;
            foreach (float side in new[] { -1f, 1f })
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.name = "SideWall";
                Object.DestroyImmediate(g.GetComponent<Collider>());
                g.transform.SetParent(envRoot, true);
                g.transform.position = runZ ? new Vector3(floor.center.x + side * half, (top + bottom) * .5f, floor.center.z)
                                            : new Vector3(floor.center.x, (top + bottom) * .5f, floor.center.z + side * half);
                g.transform.rotation = Quaternion.identity;
                g.transform.localScale = runZ ? new Vector3(.3f, top - bottom, len) : new Vector3(len, top - bottom, .3f);
                g.GetComponent<Renderer>().sharedMaterial = mat;
                g.isStatic = true;
            }
        }

        /// <summary>Murky water sheet a little below the walkway: fills open channels the player walks over.</summary>
        static void AddChannelWater(Transform envRoot, Bounds floor, float floorTop, float depth)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/ArtPass/Materials/M_Water_Dirty.mat");
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = "ChannelWater";
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(envRoot, true);
            g.transform.position = new Vector3(floor.center.x, floorTop - depth, floor.center.z);
            g.transform.rotation = Quaternion.identity;
            g.transform.localScale = new Vector3(floor.size.x, .02f, floor.size.z);
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (mat != null) g.AddComponent<WaterSurfaceMotion>().surface = r;
            g.isStatic = true;
        }

        /// <summary>Visual-only floor slab just under the walkway, for models whose floor was partly cropped away.</summary>
        static void AddFillFloor(Transform envRoot, Bounds floor, float floorTop)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/ArtPass/Materials/M_Floor_Wet.mat")
                      ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/ArtPass/Materials/M_Concrete_Damp.mat");
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = "FillFloor";
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(envRoot, true);
            g.transform.position = new Vector3(floor.center.x, floorTop - .06f, floor.center.z);
            g.transform.rotation = Quaternion.identity;
            g.transform.localScale = new Vector3(floor.size.x, .08f, floor.size.z);
            g.GetComponent<Renderer>().sharedMaterial = mat;
            g.isStatic = true;
        }

        /// <summary>Unpacked copy of the model, optionally reduced to the nodes named in slot.nodeFilter (and their children).</summary>
        static GameObject MakeInstance(GameObject prefab, SewerSlot slot, Transform parent)
        {
            var inst = Object.Instantiate(prefab, parent);
            inst.name = prefab.name;
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = prefab.transform.localRotation; // glTF roots carry the axis conversion
            if (slot.nodeFilter == null || slot.nodeFilter.Length == 0) return inst;

            var keep = new HashSet<string>(slot.nodeFilter);
            var keepSet = new HashSet<Transform>();
            foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                if (keep.Contains(t.name))
                {
                    foreach (var d in t.GetComponentsInChildren<Transform>(true)) keepSet.Add(d);
                    for (var a = t; a != null; a = a.parent) keepSet.Add(a);
                }
            if (keepSet.Count == 0) throw new InvalidOperationException("No node named " + string.Join("/", slot.nodeFilter) + " in " + prefab.name);
            foreach (var t in inst.GetComponentsInChildren<Transform>(true).Reverse())
                if (t != null && !keepSet.Contains(t)) Object.DestroyImmediate(t.gameObject);
            return inst;
        }

        /// <summary>Blockout floor / ceiling / long side walls (and things hugging them). End walls and portals stay visible.</summary>
        static bool IsShell(Renderer r, Transform root, Bounds room, float floorTop, float height, bool runZ)
        {
            if (r is ParticleSystemRenderer || r is SkinnedMeshRenderer) return false;
            // Anything scripted (valves, doors, signs, water, lights) stays.
            for (var t = r.transform; t != null && t != root; t = t.parent)
                if (t.GetComponents<MonoBehaviour>().Length > 0) return false;
            string n = r.name;
            if (n.Contains("Water") || n.Contains("Sign") || n.Contains("Label") || n.Contains("Door") || n.Contains("Jamb")) return false;

            Bounds b = r.bounds;
            float run = runZ ? b.size.z : b.size.x;
            float lateralSize = runZ ? b.size.x : b.size.z;
            float lateralCentre = runZ ? b.center.x - room.center.x : b.center.z - room.center.z;
            float halfW = (runZ ? room.size.x : room.size.z) * .5f;

            bool floorLike = b.size.y < .6f && b.max.y <= floorTop + .3f && Mathf.Max(run, lateralSize) > 1.5f;
            bool ceilingLike = b.size.y < .7f && b.min.y >= floorTop + height - .7f;
            bool wallLike = lateralSize < .6f && Mathf.Abs(Mathf.Abs(lateralCentre) - halfW) < .55f && run > 3f;
            return floorLike || ceilingLike || wallLike;
        }

        // ---------------------------------------------------------------- measuring

        /// <summary>
        /// Instantiates the model far below the level, adds temporary colliders and raycasts from the inside to find the
        /// walkway height, inner width and inner ceiling. Falls back to renderer bounds where rays miss.
        /// </summary>
        static Fit Measure(GameObject prefab, SewerSlot slot)
        {
            var probe = new GameObject("__SewerProbe");
            probe.transform.position = ProbeOrigin;
            var inst = MakeInstance(prefab, slot, probe.transform);
            inst.transform.localPosition = Vector3.zero;
            bool backfaces = Physics.queriesHitBackfaces;
            try
            {
                // Shell = the renderer with the largest bounds (ignores stray cables / props sticking out of a module).
                Bounds Shell()
                {
                    Bounds best = default; float vol = -1;
                    foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r is ParticleSystemRenderer) continue;
                        var s = r.bounds.size; float v = Mathf.Max(s.x, .01f) * Mathf.Max(s.y, .01f) * Mathf.Max(s.z, .01f);
                        if (v > vol) { vol = v; best = r.bounds; }
                    }
                    if (vol < 0) throw new InvalidOperationException(prefab.name + " has no renderers.");
                    best.center -= probe.transform.position;
                    return best;
                }
                Bounds b0 = Shell();
                float yaw = slot.yawOverride >= 0 ? slot.yawOverride : (b0.size.x > b0.size.z * 1.15f ? 90f : 0f);
                inst.transform.localRotation = Quaternion.Euler(0, yaw, 0) * prefab.transform.localRotation;
                foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh != null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                Physics.queriesHitBackfaces = true;
                Physics.SyncTransforms();

                Bounds b = Shell();
                var o = probe.transform.position;
                float ray = b.size.magnitude * 2f;
                float Cast(Vector3 from, Vector3 dir, float fallback, Func<Vector3, float> pick)
                {
                    var hits = Physics.RaycastAll(o + from, dir, ray).Where(h => h.collider.transform.IsChildOf(probe.transform))
                                      .OrderBy(h => h.distance).ToArray();
                    return hits.Length > 0 ? pick(hits[0].point - o) : fallback;
                }
                var c = b.center;
                // Walkway: first surface below the shell centre.
                float floorY = Cast(c, Vector3.down, b.min.y, p => p.y);
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    var rb = r.bounds; float y = rb.center.y - o.y;
                    if (rb.size.y < b.size.y * .02f && rb.size.x > b.size.x * .3f && rb.size.z > b.size.z * .3f && y < c.y && y > floorY)
                        floorY = y; // walkway plane
                }
                float h0 = b.max.y - floorY;
                float ceilY = Cast(new Vector3(c.x, floorY + h0 * .05f, c.z), Vector3.up, b.max.y, p => p.y);
                float wallY = floorY + (ceilY - floorY) * .45f;
                float minX = Cast(new Vector3(c.x, wallY, c.z), Vector3.left, b.min.x, p => p.x);
                float maxX = Cast(new Vector3(c.x, wallY, c.z), Vector3.right, b.max.x, p => p.x);

                return new Fit
                {
                    yaw = yaw,
                    anchor = new Vector3((minX + maxX) * .5f, floorY, b.min.z),
                    innerWidth = Mathf.Max(maxX - minX, b.size.x * .2f),
                    innerHeight = Mathf.Max(ceilY - floorY, b.size.y * .2f),
                    length = Mathf.Max(b.size.z, 1e-3f),
                    outerWidth = Mathf.Max(b.size.x, 1e-3f),
                    outerCenterX = b.center.x,
                };
            }
            finally
            {
                Physics.queriesHitBackfaces = backfaces;
                Object.DestroyImmediate(probe);
                Physics.SyncTransforms();
            }
        }

        /// <summary>
        /// Rebuilds every mesh of the instance keeping only triangles whose centre lies inside the box (world space).
        /// Needed for level-sized models whose meshes are merged per material across the whole map.
        /// Cropped meshes are saved as assets so the scene keeps them.
        /// </summary>
        static int CropTriangles(GameObject inst, Bounds box, string tag)
        {
            string dir = SewerRoot + "/Cropped";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(SewerRoot, "Cropped");
            foreach (var old in AssetDatabase.FindAssets("t:Mesh " + tag + "_", new[] { dir }))
                AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(old));
            int removed = 0, n = 0;
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                var src = mf.sharedMesh;
                if (src == null) continue;
                var m = mf.transform.localToWorldMatrix;
                var v = src.vertices;
                var world = new Vector3[v.Length];
                for (int i = 0; i < v.Length; i++) world[i] = m.MultiplyPoint3x4(v[i]);
                var remap = new Dictionary<int, int>();
                var subs = new List<List<int>>();
                for (int s = 0; s < src.subMeshCount; s++)
                {
                    var t = src.GetTriangles(s);
                    var keep = new List<int>();
                    for (int i = 0; i + 2 < t.Length; i += 3)
                    {
                        if (!box.Contains(world[t[i]]) || !box.Contains(world[t[i + 1]]) || !box.Contains(world[t[i + 2]])) continue;
                        for (int k = 0; k < 3; k++)
                        {
                            if (!remap.TryGetValue(t[i + k], out int idx)) { idx = remap.Count; remap[t[i + k]] = idx; }
                            keep.Add(idx);
                        }
                    }
                    subs.Add(keep);
                }
                if (remap.Count == 0)
                {
                    var r = mf.GetComponent<Renderer>();
                    if (r != null) Object.DestroyImmediate(r);
                    Object.DestroyImmediate(mf);
                    removed++;
                    continue;
                }
                var order = new int[remap.Count];
                foreach (var kv in remap) order[kv.Value] = kv.Key;
                T[] Pick<T>(T[] a) => a == null || a.Length != v.Length ? null : order.Select(i => a[i]).ToArray();
                var dst = new Mesh { name = tag + "_" + n++ + "_" + src.name };
                dst.indexFormat = remap.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
                dst.vertices = Pick(v);
                var nor = Pick(src.normals); if (nor != null) dst.normals = nor;
                var tan = Pick(src.tangents); if (tan != null) dst.tangents = tan;
                var uv = Pick(src.uv); if (uv != null) dst.uv = uv;
                var uv2 = Pick(src.uv2); if (uv2 != null) dst.uv2 = uv2;
                var col = Pick(src.colors); if (col != null) dst.colors = col;
                dst.subMeshCount = subs.Count;
                for (int s = 0; s < subs.Count; s++) dst.SetTriangles(subs[s], s);
                dst.RecalculateBounds();
                AssetDatabase.CreateAsset(dst, dir + "/" + dst.name.Replace(':', '_').Replace('/', '_') + ".asset");
                mf.sharedMesh = dst;
            }
            return removed;
        }

        static bool IsProbe(RaycastHit hit, GameObject probe) => hit.collider.transform.IsChildOf(probe.transform);

        static Bounds LocalBounds(GameObject go, Transform space)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            bool any = false; var b = new Bounds();
            foreach (var r in rs)
            {
                if (r is ParticleSystemRenderer) continue;
                var wb = r.bounds;
                var c = space.InverseTransformPoint(wb.center);
                var lb = new Bounds(c, wb.size);
                if (!any) { b = lb; any = true; } else b.Encapsulate(lb);
            }
            return b;
        }

        static float Median(List<float> v) { v.Sort(); return v[v.Count / 2]; }

        static float Mode(List<float> v, float tol)
        {
            float best = v[0]; int bestCount = 0;
            foreach (var a in v)
            {
                int c = v.Count(x => Mathf.Abs(x - a) <= tol);
                if (c > bestCount || (c == bestCount && a > best)) { best = a; bestCount = c; }
            }
            return best;
        }

        // ---------------------------------------------------------------- assets

        static List<GameObject> FindModels(SewerSlot slot)
        {
            string folder = slot.folder;
            var list = new List<GameObject>();
            if (!AssetDatabase.IsValidFolder(folder)) return list;
            var filter = slot.modelFilter != null && slot.modelFilter.Length > 0
                ? new HashSet<string>(slot.modelFilter, StringComparer.OrdinalIgnoreCase) : null;
            foreach (var guid in AssetDatabase.FindAssets("t:GameObject", new[] { folder }).Distinct())
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!ModelExt.Contains(Path.GetExtension(path).ToLowerInvariant())) continue;
                if (filter != null && !filter.Contains(Path.GetFileNameWithoutExtension(path))) continue;
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go != null && go.GetComponentsInChildren<Renderer>(true).Length > 0) list.Add(go);
            }
            if (list.Count == 0 && Directory.Exists(folder) &&
                Directory.GetFiles(folder, "*.gl*", SearchOption.AllDirectories).Any())
                Debug.LogWarning("[STEP13] " + folder + " contains glTF files that did not import as models " +
                                 "(check the glTFast import log / modelFilter).");
            return list.OrderBy(g => g.name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        static readonly Dictionary<Material, Material> urpCache = new Dictionary<Material, Material>();

        static Material EnsureUrp(Material m)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (m != null && m.shader != null && (m.shader.name.StartsWith("Universal Render Pipeline") || m.shader.name.StartsWith("Shader Graphs")))
                return m;
            if (m == null) return AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/ArtPass/Materials/M_Concrete_Damp.mat") ?? new Material(lit);
            if (urpCache.TryGetValue(m, out var cached) && cached != null) return cached;

            if (!AssetDatabase.IsValidFolder(MaterialDir)) AssetDatabase.CreateFolder(SewerRoot, "Materials_URP");
            string safe = string.Concat(m.name.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch));
            string path = MaterialDir + "/" + safe + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) { urpCache[m] = existing; return existing; }

            var u = new Material(lit) { name = safe };
            Texture main = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
            if (main == null && m.HasProperty("_BaseMap")) main = m.GetTexture("_BaseMap");
            if (main != null) u.SetTexture("_BaseMap", main);
            Color col = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
            u.SetColor("_BaseColor", col);
            if (m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") != null)
            {
                u.SetTexture("_BumpMap", m.GetTexture("_BumpMap"));
                u.EnableKeyword("_NORMALMAP");
            }
            if (m.HasProperty("_MetallicGlossMap") && m.GetTexture("_MetallicGlossMap") != null)
            {
                u.SetTexture("_MetallicGlossMap", m.GetTexture("_MetallicGlossMap"));
                u.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (m.HasProperty("_OcclusionMap") && m.GetTexture("_OcclusionMap") != null)
                u.SetTexture("_OcclusionMap", m.GetTexture("_OcclusionMap"));
            u.SetFloat("_Smoothness", m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : .3f);
            AssetDatabase.CreateAsset(u, path);
            urpCache[m] = u;
            return u;
        }

        static SewerEnvironmentSettings LoadOrCreateSettings()
        {
            var s = AssetDatabase.LoadAssetAtPath<SewerEnvironmentSettings>(SettingsPath);
            if (s != null)
            {
                if (s.version == SewerEnvironmentSettings.CurrentVersion) return s;
                var fresh = ScriptableObject.CreateInstance<SewerEnvironmentSettings>();
                s.slots = fresh.slots;
                s.version = SewerEnvironmentSettings.CurrentVersion;
                Object.DestroyImmediate(fresh);
                EditorUtility.SetDirty(s);
                AssetDatabase.SaveAssets();
                Debug.Log("[STEP13] Settings reset to the v" + s.version + " room layout.");
                return s;
            }
            EnsureFolders();
            s = ScriptableObject.CreateInstance<SewerEnvironmentSettings>();
            s.version = SewerEnvironmentSettings.CurrentVersion;
            AssetDatabase.CreateAsset(s, SettingsPath);
            AssetDatabase.SaveAssets();
            return s;
        }

        [InitializeOnLoadMethod]
        static void CreateFoldersOnLoad() => EditorApplication.delayCall += EnsureFolders;

        static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Game")) return;
            if (!AssetDatabase.IsValidFolder(SewerRoot)) AssetDatabase.CreateFolder("Assets/_Game", "Sewer");
            foreach (var c in new[] { "Corridor1", "Corridor2", "Corridor3" })
                if (!AssetDatabase.IsValidFolder(SewerRoot + "/" + c)) AssetDatabase.CreateFolder(SewerRoot, c);
        }

        static void WriteCredits()
        {
            const string path = SewerRoot + "/CREDITS.md";
            if (File.Exists(path)) return;
            File.WriteAllText(path,
                "# Sewer environment models (Sketchfab, CC Attribution 4.0)\n\n" +
                "- 통로1: \"MODULO_sewer_01/02/03\" by polo_art — https://sketchfab.com/3d-models/modulo-sewer-01-4eae7549ccc34d34b0bf50d548f2abcc , " +
                "https://sketchfab.com/3d-models/modulo-sewer-02-e8cef7031e3b49f296d728f375138c27 , " +
                "https://sketchfab.com/3d-models/modulo-sewer-03-2c2f9a1738a74ba6b7df017961dc8777\n" +
                "- 통로2: \"Sewer\" by bumstrum — https://sketchfab.com/3d-models/sewer-111adce13a9941eab89e83eb0f311ed4\n" +
                "- 통로3: \"The Sewer\" by windofglass — https://sketchfab.com/3d-models/the-sewer-db8fd5a464a7460eaa5f18553e466a0a\n\n" +
                "License: https://creativecommons.org/licenses/by/4.0/\n");
            AssetDatabase.ImportAsset(path);
        }

        // ---------------------------------------------------------------- scene

        static void OpenFinal()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
            var active = SceneManager.GetActiveScene();
            if (active.path == FrontendBuilder.FinalPath) return;
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save the open scene(s) first.");
            EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
        }

        static int RemoveExisting()
        {
            var markers = Object.FindObjectsByType<EnvironmentShellHidden>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var m in markers)
            {
                m.Restore();
                Object.DestroyImmediate(m.gameObject);
            }
            return markers.Length;
        }
    }
}
#endif
