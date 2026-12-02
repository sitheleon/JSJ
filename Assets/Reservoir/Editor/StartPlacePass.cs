#if UNITY_EDITOR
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
    /// Start place (01 basement, x ±4, z 0..18) → "old factory" model from Assets/_Game/StartPlace.
    /// The model itself is placed by the STEP 13 slot "01 시작 장소" (SewerEnvironmentPass); this class holds its numbers,
    /// moves the player start / entrance checkpoint clear of the factory's mezzanine, and renders review shots.
    /// </summary>
    public static class StartPlacePass
    {
        public const string Folder = "Assets/_Game/StartPlace";
        public const string Room = "01_ApartmentBasement";
        public const float Scale = .93f;
        const float RoomEnd = 18f, RoomCentre = 9f, ModelOpenEnd = 7.8f;
        /// <summary>Model point (Unity axes, native metres) put at the room centre: the open end lands on the portal at z 18.</summary>
        public static readonly Vector3 RegionCenter = new Vector3(0f, 0f, ModelOpenEnd - (RoomEnd - RoomCentre) / Scale);
        // Mezzanine front (model z -7.5) → room z ≈ 3.75, so the start moves from z 3 to 5.4.
        static readonly Vector3 FactorySpawn = new Vector3(0, .08f, 5.4f), OriginalSpawn = new Vector3(0, .08f, 3f);
        static readonly Vector3 FactoryCheckpoint = new Vector3(0, .05f, 5.4f), OriginalCheckpoint = new Vector3(0, .05f, 2f);
        const float FactoryCheckpointTriggerZ = 7.2f, OriginalCheckpointTriggerZ = 5f;
        static readonly Bounds RoomBox = new Bounds(new Vector3(0, 2.5f, 9), new Vector3(8.6f, 5.5f, 18.6f));

        /// <summary>Player start + Checkpoint_Entrance for the factory (true) or the original basement (false).</summary>
        public static string UpdateSpawn(bool factory)
        {
            var sb = new StringBuilder("start place: ");
            var player = Object.FindAnyObjectByType<ReservoirFirstPersonController>(FindObjectsInactive.Include);
            if (player != null)
            {
                player.transform.position = factory ? FactorySpawn : OriginalSpawn;
                if (PrefabUtility.IsPartOfPrefabInstance(player.transform)) PrefabUtility.RecordPrefabInstancePropertyModifications(player.transform);
                EditorUtility.SetDirty(player.transform);
                sb.Append("player start " + player.transform.position.ToString("F2"));
            }
            else sb.Append("player not found");
            var entrance = Object.FindObjectsByType<FinalCheckpoint>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(c => c.name == "Checkpoint_Entrance");
            if (entrance != null)
            {
                entrance.spawn = factory ? FactoryCheckpoint : OriginalCheckpoint;
                var p = entrance.transform.position; p.z = factory ? FactoryCheckpointTriggerZ : OriginalCheckpointTriggerZ;
                entrance.transform.position = p;
                EditorUtility.SetDirty(entrance); EditorUtility.SetDirty(entrance.transform);
                sb.Append(", Checkpoint_Entrance spawn " + entrance.spawn.ToString("F2") + " trigger z " + p.z);
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            return sb.ToString();
        }

        /// <summary>Review shots of the start place (Screenshots/StartPlace/start_*).</summary>
        public static string Shots()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath)
                EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "StartPlace"));
            Directory.CreateDirectory(dir);
            var eye = FactorySpawn + Vector3.up * 1.57f;
            var shots = new (string, Vector3, Vector3)[]
            {
                ("start_01_spawn_forward", eye, eye + Vector3.forward * 10f - Vector3.up * .3f),
                ("start_02_spawn_back", eye, new Vector3(0, 1.2f, 0)),
                ("start_03_mid_left", new Vector3(1.5f, 1.65f, 9f), new Vector3(-3.5f, 1.2f, 13f)),
                ("start_04_mid_right", new Vector3(-1.5f, 1.65f, 9f), new Vector3(3.5f, 1.2f, 4f)),
                ("start_05_portal_back", new Vector3(0, 1.65f, 17f), new Vector3(0, 1.3f, 2f)),
                ("start_06_reservoir_to_start", new Vector3(0, 1.65f, 21f), new Vector3(0, 1.4f, 10f)),
            };
            foreach (var (n, e, t) in shots) ReviewCamera.Shot(e, t, Path.Combine(dir, n + ".png"));
            return "start shots: " + shots.Length + " → Screenshots/StartPlace";
        }

        /// <summary>Walks a capsule from the spawn to the portal and reports what blocks it (sanity check for the mesh colliders).</summary>
        public static string Probe()
        {
            var sb = new StringBuilder();
            Physics.SyncTransforms();
            var buf = new Collider[16];
            for (float z = FactorySpawn.z; z <= 17.5f; z += .5f)
                foreach (float x in new[] { -2.5f, -1.25f, 0f, 1.25f, 2.5f })
                {
                    int n = Physics.OverlapCapsuleNonAlloc(new Vector3(x, .65f, z), new Vector3(x, 1.55f, z), .32f, buf, ~0, QueryTriggerInteraction.Ignore);
                    for (int k = 0; k < n; k++)
                        if (buf[k].GetComponentInParent<ReservoirFirstPersonController>() == null)
                            sb.AppendLine("  blocked x " + x + " z " + z + " by " + Path2(buf[k].transform));
                }
            string with = Reachability();
            // Same without the factory's mesh colliders, for comparison with the pre-existing STEP 15 layout.
            var env = GameObject.Find("LevelGeometry/SewerEnv_" + Room);
            var cols = env != null ? env.GetComponentsInChildren<MeshCollider>().Where(c => c.enabled).ToArray() : new MeshCollider[0];
            foreach (var c in cols) c.enabled = false;
            Physics.SyncTransforms();
            string without;
            try { without = Reachability(); }
            finally { foreach (var c in cols) c.enabled = true; Physics.SyncTransforms(); }
            return (sb.Length == 0 ? "probe: spawn → portal lane clear" : "probe:\n" + sb) + "\nwith factory colliders: " + with + "\nwithout: " + without;
        }

        /// <summary>0.2 m grid flood fill (player capsule r 0.32) from the spawn: can the player reach the portal at z 18?</summary>
        static string Reachability()
        {
            const float cell = .2f, x0 = -3.9f, z0 = 3.6f, x1 = 3.9f, z1 = 18.6f;
            int w = Mathf.CeilToInt((x1 - x0) / cell), h = Mathf.CeilToInt((z1 - z0) / cell);
            var free = new bool[w * h]; var buf = new Collider[16];
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    float x = x0 + (i + .5f) * cell, z = z0 + (j + .5f) * cell;
                    int n = Physics.OverlapCapsuleNonAlloc(new Vector3(x, .62f, z), new Vector3(x, 1.55f, z), .32f, buf, ~0, QueryTriggerInteraction.Ignore);
                    bool blocked = false;
                    for (int k = 0; k < n; k++) if (buf[k].GetComponentInParent<ReservoirFirstPersonController>() == null) { blocked = true; break; }
                    free[j * w + i] = !blocked;
                }
            int Idx(float x, float z) => Mathf.FloorToInt((z - z0) / cell) * w + Mathf.FloorToInt((x - x0) / cell);
            int start = Idx(FactorySpawn.x, FactorySpawn.z);
            if (!free[start]) return "reach: SPAWN BLOCKED";
            var seen = new bool[w * h]; var q = new System.Collections.Generic.Queue<int>(); seen[start] = true; q.Enqueue(start); int count = 0;
            while (q.Count > 0)
            {
                int c = q.Dequeue(); count++; int ci = c % w, cj = c / w;
                foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int ni = ci + di, nj = cj + dj; if (ni < 0 || nj < 0 || ni >= w || nj >= h) continue;
                    int nIdx = nj * w + ni; if (seen[nIdx] || !free[nIdx]) continue; seen[nIdx] = true; q.Enqueue(nIdx);
                }
            }
            bool portal = seen[Idx(0, 18.3f)];
            // Narrowest point: smallest number of reachable cells in any row between spawn and portal.
            int narrowRow = -1, narrow = int.MaxValue;
            for (int j = Mathf.FloorToInt((FactorySpawn.z - z0) / cell); j < h; j++)
            { int r = 0; for (int i = 0; i < w; i++) if (seen[j * w + i]) r++; if (r < narrow) { narrow = r; narrowRow = j; } }
            return "reach: portal " + (portal ? "REACHABLE" : "NOT reachable") + ", " + count + " cells; narrowest row z " +
                   (z0 + (narrowRow + .5f) * cell).ToString("F1") + " = " + (narrow * cell).ToString("F1") + " m of free centre positions";
        }

        static string Path2(Transform t) { string p = t.name; for (var a = t.parent; a != null; a = a.parent) p = a.name + "/" + p; return p; }

        /// <summary>Debug: raw model node bounds (Unity axes) + everything currently inside the basement.</summary>
        public static string Dump()
        {
            var sb = new StringBuilder();
            var model = AssetDatabase.FindAssets("t:GameObject", new[] { Folder }).Select(g => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g))).FirstOrDefault(g => g != null);
            if (model == null) return "no model in " + Folder;
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath)
                EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var inst = Object.Instantiate(model);
            try
            {
                sb.AppendLine("model " + model.name + " rootRot " + model.transform.localRotation.eulerAngles + " rootScale " + model.transform.localScale);
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                    sb.AppendLine("  " + r.name + " " + r.bounds.min.ToString("F2") + " .. " + r.bounds.max.ToString("F2") + " mats " + string.Join("/", r.sharedMaterials.Select(m => m == null ? "null" : m.name + ":" + m.shader.name)));
            }
            finally { Object.DestroyImmediate(inst); }

            sb.AppendLine("-- basement contents");
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!RoomBox.Contains(r.bounds.center)) continue;
                sb.AppendLine((r.enabled && r.gameObject.activeInHierarchy ? "  " : "  [off] ") + Path2(r.transform) + " " + r.bounds.min.ToString("F2") + ".." + r.bounds.max.ToString("F2") +
                              (r.GetComponent<Collider>() != null ? " COL" : "") + (r.GetComponentsInParent<MonoBehaviour>().Length > 0 ? " SCRIPT" : ""));
            }
            foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!RoomBox.Contains(c.bounds.center) || c.GetComponent<Renderer>() != null) continue;
                sb.AppendLine("  colOnly " + Path2(c.transform) + " trig=" + c.isTrigger + " " + c.bounds.min.ToString("F2") + ".." + c.bounds.max.ToString("F2"));
            }
            var player = Object.FindAnyObjectByType<ReservoirFirstPersonController>();
            sb.AppendLine("player " + (player != null ? player.transform.position.ToString("F2") + " yaw " + player.transform.eulerAngles.y : "none"));
            foreach (var cp in Object.FindObjectsByType<FinalCheckpoint>(FindObjectsSortMode.None))
                sb.AppendLine("checkpoint " + cp.name + " at " + cp.transform.position + " spawn " + cp.spawn + " yaw " + cp.yaw);
            return sb.ToString();
        }

        /// <summary>Renders the raw model, isolated far below the level, from a few spots (Screenshots/StartPlace/raw_*).</summary>
        public static string RawShots()
        {
            var model = AssetDatabase.FindAssets("t:GameObject", new[] { Folder }).Select(g => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g))).FirstOrDefault(g => g != null);
            if (model == null) return "no model";
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath)
                EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var o = new Vector3(0, -3000, 0);
            var inst = Object.Instantiate(model, o, model.transform.localRotation);
            var lightGo = new GameObject("raw_light"); var l = lightGo.AddComponent<Light>(); l.type = LightType.Point; l.range = 40; l.intensity = 30;
            try
            {
                var shots = new (string, Vector3, Vector3)[]
                {
                    ("raw_a_pz_to_nz", new Vector3(0, 1.65f, 7f), new Vector3(0, 1.2f, -10f)),
                    ("raw_b_nz_to_pz", new Vector3(0, 1.65f, -6f), new Vector3(0, 1.2f, 8f)),
                    ("raw_c_mid_back", new Vector3(0, 1.65f, -14.5f), new Vector3(0, 1.2f, -23f)),
                    ("raw_d_side", new Vector3(3.5f, 2.5f, 0f), new Vector3(-3f, 1f, -12f)),
                    ("raw_e_outside_top", new Vector3(0, 25f, -8f), new Vector3(0, 0f, -8f)),
                };
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "StartPlace"));
                Directory.CreateDirectory(dir);
                foreach (var (n, e, t) in shots)
                {
                    lightGo.transform.position = o + e + Vector3.up;
                    ReviewCamera.Shot(o + e, o + t, Path.Combine(dir, n + ".png"), false);
                }
                return "raw shots → Screenshots/StartPlace";
            }
            finally { Object.DestroyImmediate(inst); Object.DestroyImmediate(lightGo); }
        }
    }

    static class ReviewCamera
    {
        public static void Shot(Vector3 eye, Vector3 look, string path, bool post = true, float fov = 75f)
        {
            var go = new GameObject("StartPlaceReviewCamera") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = fov; cam.nearClipPlane = .05f; cam.farClipPlane = 150f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.09f, .14f, .15f);
            var data = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            data.renderPostProcessing = post; data.volumeLayerMask = ~0; data.renderShadows = true;
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            try
            {
                go.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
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
            finally { Object.DestroyImmediate(go); rt.Release(); Object.DestroyImmediate(rt); }
        }
    }
}
#endif
