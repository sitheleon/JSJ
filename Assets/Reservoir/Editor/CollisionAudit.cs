#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    /// <summary>
    /// Finds invisible walls: walks a 0.25 m grid over the level and compares, per cell, whether the player capsule is blocked by the
    /// real colliders vs. by the visible geometry (temporary MeshColliders on every visible MeshRenderer, layer 31).
    /// Blocked-but-nothing-visible cells are invisible walls; visible-but-passable cells are walk-through walls.
    /// Writes Screenshots/Collision/collision_audit.png (red = invisible wall, blue = walk-through, white = solid, grey = free).
    /// </summary>
    public static class CollisionAudit
    {
        const int VisLayer = 31;
        const float Cell = .25f, Radius = .3f;

        public static string Path2(Transform t) { string p = t.name; for (var a = t.parent; a != null; a = a.parent) p = a.name + "/" + p; return p; }

        static bool Ignored(Collider c) =>
            c.isTrigger || c.GetComponentInParent<ReservoirFirstPersonController>() != null || c.GetComponentInParent<EnemyAI>() != null;

        public static string Run(out Dictionary<Collider, List<Vector3>> invisible)
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath)
                EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            invisible = new Dictionary<Collider, List<Vector3>>();
            var temps = new List<GameObject>();
            try
            {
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

                // Level extent from LevelGeometry floors.
                var floors = Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Where(c => c.name == "Floor" && c.enabled).ToArray();
                var area = floors[0].bounds; foreach (var f in floors) area.Encapsulate(f.bounds);
                int w = Mathf.CeilToInt(area.size.x / Cell), h = Mathf.CeilToInt(area.size.z / Cell);
                var state = new byte[w * h]; // 0 no floor, 1 free, 2 solid, 3 invisible, 4 walk-through
                int realMask = ~(1 << VisLayer), visMask = 1 << VisLayer;
                var buf = new Collider[32];
                int inv = 0, walk = 0;
                for (int j = 0; j < h; j++)
                    for (int i = 0; i < w; i++)
                    {
                        float x = area.min.x + (i + .5f) * Cell, z = area.min.z + (j + .5f) * Cell;
                        var hits = Physics.RaycastAll(new Vector3(x, area.max.y + 2.2f, z), Vector3.down, 20f, realMask, QueryTriggerInteraction.Ignore)
                                          .Where(q => !Ignored(q.collider)).OrderBy(q => q.distance).ToArray();
                        if (hits.Length == 0) continue;
                        var hit = hits[0];
                        if (hit.collider.name != "Floor" && hit.normal.y < .7f) { state[j * w + i] = 2; continue; }
                        float y = hit.point.y;
                        var a = new Vector3(x, y + .45f + Radius, z); var b = new Vector3(x, y + 1.75f - Radius, z);
                        int n = Physics.OverlapCapsuleNonAlloc(a, b, Radius, buf, realMask, QueryTriggerInteraction.Ignore);
                        Collider blocker = null;
                        for (int k = 0; k < n; k++) if (!Ignored(buf[k])) { blocker = buf[k]; break; }
                        // A visible surface up to 0.3 m behind the collision still reads as "the wall stopped me".
                        bool visible = Physics.CheckCapsule(a, b, Radius + .3f, visMask, QueryTriggerInteraction.Collide);
                        if (!visible && blocker != null)
                        {
                            // Closed visible meshes (tank, crate) do not intersect a capsule fully inside them.
                            visible = true;
                            for (int k = 0; k < n && visible; k++)
                            {
                                if (Ignored(buf[k])) continue;
                                var own = buf[k].GetComponent<Renderer>();
                                if (own == null || !own.enabled) visible = false;
                            }
                        }
                        byte s;
                        if (blocker == null) s = visible ? (byte)4 : (byte)1;
                        else if (visible) s = 2;
                        else
                        {
                            s = 3; inv++;
                            // Attribute to every real blocker in this cell.
                            for (int k = 0; k < n; k++)
                            {
                                if (Ignored(buf[k])) continue;
                                if (!invisible.TryGetValue(buf[k], out var list)) invisible[buf[k]] = list = new List<Vector3>();
                                list.Add(new Vector3(x, y, z));
                            }
                        }
                        if (s == 4) walk++;
                        state[j * w + i] = s;
                    }

                // Image.
                const int px = 3;
                var tex = new Texture2D(w * px, h * px, TextureFormat.RGB24, false);
                var cols = new[] { new Color(0, 0, 0), new Color(.35f, .35f, .35f), new Color(.9f, .9f, .9f), new Color(1, 0, 0), new Color(.2f, .4f, 1f) };
                for (int j = 0; j < h; j++) for (int i = 0; i < w; i++)
                    for (int dy = 0; dy < px; dy++) for (int dx = 0; dx < px; dx++) tex.SetPixel(i * px + dx, j * px + dy, cols[state[j * w + i]]);
                // 5 m grid lines
                for (float gx = Mathf.Ceil(area.min.x / 5) * 5; gx < area.max.x; gx += 5) { int ix = (int)((gx - area.min.x) / Cell * px); for (int y = 0; y < h * px; y++) tex.SetPixel(ix, y, new Color(0, .5f, 0)); }
                for (float gz = Mathf.Ceil(area.min.z / 5) * 5; gz < area.max.z; gz += 5) { int iz = (int)((gz - area.min.z) / Cell * px); for (int x = 0; x < w * px; x++) tex.SetPixel(x, iz, new Color(0, .5f, 0)); }
                tex.Apply();
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "Collision"));
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(Path.Combine(dir, "collision_audit.png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);

                var sb = new StringBuilder();
                sb.AppendLine("area x " + area.min.x.ToString("F1") + ".." + area.max.x.ToString("F1") + " z " + area.min.z.ToString("F1") + ".." + area.max.z.ToString("F1") +
                              " (image: bottom = min z, left = min x, green lines every 5 m)");
                sb.AppendLine("invisible-wall cells " + inv + ", walk-through cells " + walk);
                foreach (var kv in invisible.OrderByDescending(k => k.Value.Count))
                {
                    var bb = new Bounds(kv.Value[0], Vector3.zero); foreach (var p in kv.Value) bb.Encapsulate(p);
                    var rend = kv.Key.GetComponent<Renderer>();
                    sb.AppendLine("  " + kv.Value.Count.ToString().PadLeft(4) + "  " + Path2(kv.Key.transform) + " [" + kv.Key.GetType().Name +
                                  (rend == null ? ", no renderer" : rend.enabled ? ", renderer on" : ", renderer OFF") + "] cells x " +
                                  bb.min.x.ToString("F1") + ".." + bb.max.x.ToString("F1") + " z " + bb.min.z.ToString("F1") + ".." + bb.max.z.ToString("F1") +
                                  " collider " + kv.Key.bounds.min.ToString("F1") + ".." + kv.Key.bounds.max.ToString("F1"));
                }
                return sb.ToString();
            }
            finally
            {
                foreach (var g in temps) if (g != null) Object.DestroyImmediate(g);
                Physics.SyncTransforms();
            }
        }

        public static string Run() => Run(out _);
    }
}
#endif
