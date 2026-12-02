#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    /// <summary>
    /// Removes invisible walls in Level_Reservoir_Final (run after STEP 13 / STEP 15; both call it automatically):
    ///  · hidden blockout walls (STEP 13) whose model is open behind them → wall renderer shown again (collision = what you see)
    ///  · STEP 15 debris piles: one big box per row → one box (+ carving obstacle) per visible prop
    ///  · solid CC0 props whose box is much larger than the visible mesh → one box per visible part
    ///  · hidden "Crate" cover cubes → collider fitted to the visible crate model over it, or switched off if nothing is visible
    /// Re-runnable. Check with CollisionAudit (bridge command "colaudit").
    /// </summary>
    public static class CollisionFixPass
    {
        public const string FitPrefix = "FitCol_";
        const int VisLayer = 31;

        [MenuItem("Reservoir/Collision/Fit Colliders To Visuals")]
        public static void Menu()
        {
            string result;
            try
            {
                result = Apply();
                EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            }
            catch (Exception e) { result = e.Message; Debug.LogException(e); }
            Debug.Log("[Collision] " + result);
            EditorUtility.DisplayDialog("Reservoir Collision", result, "OK");
        }

        /// <summary>Applies all fixes to the open Final scene (marks it dirty; the caller saves).</summary>
        public static string Apply()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath)
                EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var sb = new StringBuilder();
            sb.AppendLine("walls shown: " + RevealOpenWalls());
            sb.AppendLine("debris piles split: " + SplitPiles());
            sb.AppendLine("props fitted: " + FitOversizedProps());
            sb.AppendLine("cover crates: " + FitCoverCrates());
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Physics.SyncTransforms();
            return sb.ToString().TrimEnd();
        }

        // ------------------------------------------------------------------ walls

        /// <summary>Temporary MeshColliders (layer 31) on every visible MeshRenderer, for "is something visible here" queries.</summary>
        public static List<GameObject> BuildVisibleColliders()
        {
            var temps = new List<GameObject>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (r.GetComponentInParent<ReservoirFirstPersonController>() != null || r.GetComponentInParent<EnemyAI>() != null) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var g = new GameObject("__vis") { hideFlags = HideFlags.HideAndDontSave, layer = VisLayer };
                g.transform.SetParent(r.transform, false);
                g.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                temps.Add(g);
            }
            Physics.SyncTransforms();
            return temps;
        }

        public static void DestroyTemps(List<GameObject> temps)
        {
            foreach (var g in temps) if (g != null) Object.DestroyImmediate(g);
            Physics.SyncTransforms();
        }

        /// <summary>
        /// Hidden blockout walls with a solid collider: sample the room side of the wall and look outward. If the visible model is
        /// not within 0.45 m behind the wall face on more than 20 % of the samples, the player would bump into nothing → show the wall.
        /// </summary>
        static int RevealOpenWalls()
        {
            var markers = Object.FindObjectsByType<EnvironmentShellHidden>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (markers.Length == 0) return 0;
            var temps = BuildVisibleColliders();
            int shown = 0;
            try
            {
                foreach (var m in markers)
                {
                    var keep = new List<Renderer>();
                    foreach (var r in m.hiddenRenderers)
                    {
                        if (r == null) continue;
                        var col = r.GetComponent<Collider>();
                        var b = r.bounds;
                        bool wall = col != null && col.enabled && !col.isTrigger && b.size.y > 1.5f && Mathf.Min(b.size.x, b.size.z) < .8f &&
                                    Mathf.Max(b.size.x, b.size.z) > 1f;
                        if (!wall || !IsOpen(r)) { keep.Add(r); continue; }
                        r.enabled = true; shown++;
                    }
                    m.hiddenRenderers = keep.ToArray();
                    EditorUtility.SetDirty(m);
                }
            }
            finally { DestroyTemps(temps); }
            return shown;
        }

        static bool IsOpen(Renderer wall)
        {
            var b = wall.bounds;
            var room = wall.transform.parent;
            var floor = room != null ? room.Find("Floor")?.GetComponent<Renderer>() : null;
            if (floor == null) return false;
            var fb = floor.bounds;
            bool alongZ = b.size.z >= b.size.x;                // wall runs along z → faces ±x
            Vector3 inward = alongZ ? new Vector3(Mathf.Sign(fb.center.x - b.center.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(fb.center.z - b.center.z));
            float face = alongZ ? (inward.x > 0 ? b.max.x : b.min.x) : (inward.z > 0 ? b.max.z : b.min.z);
            float a0 = (alongZ ? b.min.z : b.min.x) + .3f, a1 = (alongZ ? b.max.z : b.max.x) - .3f;
            float floorTop = fb.max.y;
            int samples = 0, open = 0;
            const float back = .6f, behind = .45f;
            for (float a = a0; a <= a1; a += .5f)
                foreach (float y in new[] { 1f, 1.7f })
                {
                    if (floorTop + y > b.max.y) continue;
                    var facePoint = alongZ ? new Vector3(face, floorTop + y, a) : new Vector3(a, floorTop + y, face);
                    var origin = facePoint + inward * back;
                    samples++;
                    if (!Physics.Raycast(origin, -inward, back + behind, 1 << VisLayer, QueryTriggerInteraction.Collide)) open++;
                }
            return samples > 0 && open > samples * .2f;
        }

        // ------------------------------------------------------------------ colliders → visible parts

        /// <summary>Replaces the colliders on root (and its NavMeshObstacle) with one box per visible mesh part.</summary>
        public static int FitToParts(GameObject root, float minPart = .1f)
        {
            var old = root.transform.Cast<Transform>().Where(c => c.name.StartsWith(FitPrefix)).ToList();
            bool carve = root.GetComponent<NavMeshObstacle>() != null || old.Any(c => c.GetComponent<NavMeshObstacle>() != null);
            foreach (var c in old) Object.DestroyImmediate(c.gameObject);
            var parts = root.GetComponentsInChildren<MeshRenderer>(true)
                            .Where(r => r.enabled && r.gameObject.activeInHierarchy && r.GetComponent<MeshFilter>() != null)
                            .Select(r => r.bounds).Where(bb => Mathf.Max(bb.size.x, bb.size.z) >= minPart && bb.size.y >= .05f).ToList();
            // Merge parts that overlap a lot (a crate + its lid) so we do not stack dozens of tiny boxes.
            var merged = new List<Bounds>();
            foreach (var p in parts.OrderByDescending(p => p.size.sqrMagnitude))
            {
                int hit = merged.FindIndex(m => Overlap(m, p) > .6f * Mathf.Min(Vol2(m), Vol2(p)));
                if (hit >= 0) { var m = merged[hit]; m.Encapsulate(p); merged[hit] = m; } else merged.Add(p);
            }
            foreach (var c in root.GetComponents<Collider>()) if (!c.isTrigger) Object.DestroyImmediate(c);
            foreach (var o in root.GetComponents<NavMeshObstacle>()) Object.DestroyImmediate(o);
            float s = Mathf.Max(Mathf.Abs(root.transform.lossyScale.x), 1e-4f);
            int n = 0;
            foreach (var bb in merged)
            {
                var g = new GameObject(FitPrefix + n++);
                g.transform.SetParent(root.transform, false);
                g.transform.SetPositionAndRotation(bb.center, Quaternion.identity);
                g.isStatic = root.isStatic;
                var box = g.AddComponent<BoxCollider>();
                box.size = bb.size / s;
                if (carve)
                {
                    var o = g.AddComponent<NavMeshObstacle>();
                    o.shape = NavMeshObstacleShape.Box; o.size = bb.size / s; o.carving = true; o.carveOnlyStationary = true;
                }
            }
            return n;
        }

        static float Vol2(Bounds b) => b.size.x * b.size.z;
        static float Overlap(Bounds a, Bounds b)
        {
            float x = Mathf.Min(a.max.x, b.max.x) - Mathf.Max(a.min.x, b.min.x), z = Mathf.Min(a.max.z, b.max.z) - Mathf.Max(a.min.z, b.min.z);
            return x > 0 && z > 0 ? x * z : 0f;
        }

        /// <summary>STEP 15 debris piles: their single row box becomes one box per visible prop (gaps you can see are gaps you can use).</summary>
        public static int SplitPiles()
        {
            var root = GameObject.Find("STEP15_Claustrophobia");
            if (root == null) return 0;
            int n = 0;
            foreach (Transform pile in root.transform)
                if (pile.name.StartsWith("Baffle_")) { FitToParts(pile.gameObject, .05f); n++; }
            return n;
        }

        /// <summary>Solid CC0 props (box on the prop root, no renderer of its own) whose box covers much more than the visible mesh.</summary>
        static int FitOversizedProps()
        {
            int n = 0;
            foreach (var rootName in new[] { "RealisticProps", "RealisticProps2" })
            {
                var root = GameObject.Find(rootName);
                if (root == null) continue;
                foreach (Transform prop in root.transform)
                {
                    var box = prop.GetComponent<BoxCollider>();
                    if (box == null || box.isTrigger || !box.enabled || prop.GetComponent<Renderer>() != null) continue;
                    var parts = prop.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled).Select(r => r.bounds).ToList();
                    if (parts.Count == 0) { box.enabled = false; n++; continue; }
                    // Share of the box footprint actually under a visible part (10 cm samples).
                    var cb = box.bounds; int all = 0, hit = 0;
                    for (float x = cb.min.x + .05f; x < cb.max.x; x += .1f)
                        for (float z = cb.min.z + .05f; z < cb.max.z; z += .1f)
                        { all++; if (parts.Any(p => x >= p.min.x && x <= p.max.x && z >= p.min.z && z <= p.max.z)) hit++; }
                    if (all == 0 || hit >= .75f * all) continue; // already a good fit
                    FitToParts(prop.gameObject, .12f); n++;
                }
            }
            return n;
        }

        /// <summary>Cover cubes whose renderer was swapped for a CC0 crate: fit to the crate actually visible there.</summary>
        static int FitCoverCrates()
        {
            int n = 0;
            foreach (var cube in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(r => r.name == "Crate" && !r.enabled))
            {
                var box = cube.GetComponent<BoxCollider>();
                if (box == null || !box.enabled) continue;
                var cb = cube.bounds;
                var shrunk = new Bounds(cb.center, cb.size * .8f);
                var visible = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                                    .Where(r => r != cube && r.enabled && r.gameObject.activeInHierarchy && r.bounds.Intersects(shrunk) &&
                                                r.transform.parent != null && r.GetComponentsInParent<Transform>().Any(t => t.name.StartsWith("CC0_")))
                                    .Select(r => r.bounds).ToList();
                if (visible.Count == 0) { box.enabled = false; n++; continue; }
                var u = visible[0]; foreach (var v in visible) u.Encapsulate(v);
                // Box size is in the cube's local space (cube scale = its size).
                var ls = cube.transform.lossyScale;
                box.center = cube.transform.InverseTransformPoint(u.center);
                box.size = new Vector3(u.size.x / Mathf.Abs(ls.x), u.size.y / Mathf.Abs(ls.y), u.size.z / Mathf.Abs(ls.z));
                n++;
            }
            return n;
        }
    }
}
#endif
