#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    /// <summary>
    /// STEP 15 — horror tightening for Level_Reservoir_Final (run after STEP 13):
    ///  · visibility: dense dark ExponentialSquared fog (≈10–12 m sight), dimmer / shorter room lights, shorter camera far plane
    ///    → enemies are heard first and take shape only when close
    ///  · tight movement: the open sewer channels in 03 / 05 / 06 become WaterZones (slow + faster hydration drain),
    ///    so the walkways are the real paths; debris piles pinch the 04 corridor and the 05 / 06 walkways to ≈1.3 m
    ///    (BoxCollider + carving NavMeshObstacle, so enemies path around them without a NavMesh rebake)
    /// Re-runnable: the previous STEP15 root is restored and removed first.
    /// </summary>
    public static class ClaustrophobiaPass
    {
        const string RootName = "STEP15_Claustrophobia";
        const string Models = "Assets/_Game/Realistic/Models";

        // Visibility
        const float FogDensity = .105f;          // exp² : 50 % at ~8 m, 18 % at 12 m, ~6 % at 15 m
        static readonly Color FogColor = new Color(.008f, .011f, .012f);
        static readonly Color Ambient = new Color(.028f, .034f, .035f);
        const float LightRange = .7f, LightIntensity = .8f, CameraFar = 38f;

        // Kit channel half width (2.0 native × 1.067 / × 1.167 / × 1.333).
        const float WingChannelHalf = 2.13f;

        [MenuItem("Reservoir/STEP 15/Apply Claustrophobia (fog, tight paths)")]
        public static void Menu()
        {
            string result;
            try { result = Apply(); }
            catch (Exception e) { result = e.Message; Debug.LogError("[STEP15] " + e); }
            Debug.Log("[STEP15] " + result);
            EditorUtility.DisplayDialog("Reservoir STEP 15", result, "OK");
        }

        [MenuItem("Reservoir/STEP 15/Remove Claustrophobia")]
        public static void RemoveMenu()
        {
            OpenFinal();
            int n = Remove();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            EditorUtility.DisplayDialog("Reservoir STEP 15", n > 0 ? "Removed." : "Nothing to remove.", "OK");
        }

        public static string Apply()
        {
            OpenFinal();
            Remove();
            var geometry = GameObject.Find("LevelGeometry");
            if (geometry == null) throw new InvalidOperationException("LevelGeometry not found.");
            var root = new GameObject(RootName);
            var record = root.AddComponent<AtmosphereRecord>();

            // 1. Visibility -------------------------------------------------------------------------------------------
            record.fog = RenderSettings.fog; record.fogMode = RenderSettings.fogMode; record.fogColor = RenderSettings.fogColor;
            record.fogDensity = RenderSettings.fogDensity; record.ambientLight = RenderSettings.ambientLight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogDensity = FogDensity;
            RenderSettings.ambientLight = Ambient;

            var player = Object.FindAnyObjectByType<ReservoirFirstPersonController>();
            if (player != null && player.PlayerCamera != null)
            {
                record.playerCamera = player.PlayerCamera;
                record.cameraFar = player.PlayerCamera.farClipPlane;
                player.PlayerCamera.farClipPlane = CameraFar;
                Record(player.PlayerCamera);
            }

            // Room lights outside the start basement (the flashlight is left alone).
            var lights = new List<Light>();
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional || l.GetComponentInParent<ReservoirFirstPersonController>() != null) continue;
                if (l.GetComponentInParent<PlayerFlashlight>() != null) continue;
                if (l.GetComponentInParent<RecoveryPickup>() != null) continue; // pickup glows stay readable
                if (l.transform.position.z < 17.5f && Mathf.Abs(l.transform.position.x) < 5f) continue; // 01 basement
                lights.Add(l);
            }
            record.lights = lights.ToArray();
            record.ranges = lights.Select(l => l.range).ToArray();
            record.intensities = lights.Select(l => l.intensity).ToArray();
            foreach (var l in lights) { l.range *= LightRange; l.intensity *= LightIntensity; Record(l); }

            // 2. Channels become water -------------------------------------------------------------------------------
            int zones = 0;
            foreach (int side in new[] { -1, 1 })
            {
                // 05 / 06: channel along x, centred on the doorway line z = 49.
                Water(root, side < 0 ? "Water_05_Channel" : "Water_06_Channel",
                      new Vector3(side * 18f, .18f, 49f), new Vector3(22f, .7f, WingChannelHalf * 2f)); zones++;
            }
            // 03 cross (x 1.167, z 1.333): channel along z (x = 0) and along x (z = 50).
            Water(root, "Water_03_ChannelNS", new Vector3(0f, .18f, 50f), new Vector3(2f * 2f * 1.167f, .7f, 16f)); zones++;
            Water(root, "Water_03_ChannelEW", new Vector3(0f, .18f, 50f), new Vector3(14f, .7f, 2f * 2f * 1.333f)); zones++;

            // 3. Serpentine baffles in every room, each one validated against reachability.
            string baffleReport = PlaceBaffles(root, geometry.transform, out int piles);
            // Row boxes → one box per visible prop (no invisible walls between the props).
            baffleReport += "\n" + CollisionFixPass.Apply();

            var scene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return $"fog exp² {FogDensity} (≈10–12 m sight), {lights.Count} lights dimmed, camera far {CameraFar} m, " +
                   $"{zones} channel water zones, {piles} debris baffles (gap {Gap} m).\n{baffleReport}";
        }

        // ------------------------------------------------------------------ baffles

        const float Gap = 1.4f, BaffleDepth = 1.1f, BaffleHeight = 1.4f, Spacing = 5.5f, EndClear = 2.6f;
        static readonly string[] Rooms = { "01_ApartmentBasement", "02_ReservoirRoom", "03_PumpControlRoom", "04_PipeCorridor", "05_FiltrationHall", "06_FloodedGallery" };

        /// <summary>
        /// Walkability grid (0.25 m) built from player-capsule overlap tests; used to make sure every objective stays reachable
        /// from the player spawn after each baffle is added.
        /// </summary>
        sealed class Grid
        {
            public const float Cell = .25f;
            public readonly float x0, z0; public readonly int w, h;
            public readonly bool[] free;
            public Grid(Bounds area)
            {
                x0 = area.min.x; z0 = area.min.z;
                w = Mathf.CeilToInt(area.size.x / Cell); h = Mathf.CeilToInt(area.size.z / Cell);
                free = new bool[w * h];
                var buf = new Collider[16];
                for (int j = 0; j < h; j++)
                    for (int i = 0; i < w; i++)
                    {
                        var p = Centre(i, j);
                        // Needs a floor under it…
                        if (!Physics.Raycast(new Vector3(p.x, 1.2f, p.z), Vector3.down, out var hit, 2.4f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        float y = hit.point.y;
                        // …and room for the player's capsule (low steps / ramps are ignored by starting at knee height).
                        int n = Physics.OverlapCapsuleNonAlloc(new Vector3(p.x, y + .62f, p.z), new Vector3(p.x, y + 1.55f, p.z), .3f, buf, ~0, QueryTriggerInteraction.Ignore);
                        bool blocked = false;
                        for (int k = 0; k < n; k++)
                            if (buf[k].GetComponentInParent<EnemyAI>() == null && buf[k].GetComponentInParent<ReservoirFirstPersonController>() == null) { blocked = true; break; }
                        free[j * w + i] = !blocked;
                    }
            }
            public Vector3 Centre(int i, int j) => new Vector3(x0 + (i + .5f) * Cell, 0, z0 + (j + .5f) * Cell);
            public bool Index(Vector3 p, out int i, out int j)
            {
                i = Mathf.FloorToInt((p.x - x0) / Cell); j = Mathf.FloorToInt((p.z - z0) / Cell);
                return i >= 0 && j >= 0 && i < w && j < h;
            }
            public bool[] Reach(Vector3 start, Func<int, bool> blockedExtra)
            {
                var seen = new bool[w * h];
                if (!Index(start, out int si, out int sj)) return seen;
                var q = new Queue<int>(); int s0 = sj * w + si;
                if (!free[s0]) { // spawn can sit on an edge cell: start from the nearest free cell
                    float best = float.MaxValue;
                    for (int k = 0; k < free.Length; k++)
                        if (free[k]) { var c = Centre(k % w, k / w); float d = (c.x - start.x) * (c.x - start.x) + (c.z - start.z) * (c.z - start.z); if (d < best) { best = d; s0 = k; } }
                }
                seen[s0] = true; q.Enqueue(s0);
                while (q.Count > 0)
                {
                    int c = q.Dequeue(), ci = c % w, cj = c / w;
                    for (int d = 0; d < 4; d++)
                    {
                        int ni = ci + (d == 0 ? 1 : d == 1 ? -1 : 0), nj = cj + (d == 2 ? 1 : d == 3 ? -1 : 0);
                        if (ni < 0 || nj < 0 || ni >= w || nj >= h) continue;
                        int n = nj * w + ni;
                        if (seen[n] || !free[n] || blockedExtra(n)) continue;
                        seen[n] = true; q.Enqueue(n);
                    }
                }
                return seen;
            }
            /// <summary>Any reached cell within radius of the target (interaction range).</summary>
            public bool Near(bool[] seen, Vector3 target, float radius)
            {
                int r = Mathf.CeilToInt(radius / Cell);
                if (!Index(target, out int ti, out int tj)) return false;
                for (int j = Mathf.Max(0, tj - r); j <= Mathf.Min(h - 1, tj + r); j++)
                    for (int i = Mathf.Max(0, ti - r); i <= Mathf.Min(w - 1, ti + r); i++)
                    {
                        if (!seen[j * w + i]) continue;
                        var c = Centre(i, j);
                        if ((c.x - target.x) * (c.x - target.x) + (c.z - target.z) * (c.z - target.z) <= radius * radius) return true;
                    }
                return false;
            }
        }

        static string PlaceBaffles(GameObject root, Transform geometry, out int placed)
        {
            placed = 0;
            Physics.SyncTransforms();
            var player = Object.FindAnyObjectByType<ReservoirFirstPersonController>();
            Vector3 start = player != null ? player.transform.position : new Vector3(0, 0, 3);

            // Objectives (must stay reachable) and keep-out points (never covered by a baffle).
            var targets = new List<(string name, Vector3 pos, float radius)>();
            foreach (var v in Object.FindObjectsByType<ValveController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) targets.Add((v.name, v.transform.position, 2.2f));
            foreach (var v in Object.FindObjectsByType<MainPumpController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) targets.Add((v.name, v.transform.position, 2.2f));
            foreach (var v in Object.FindObjectsByType<EscapeDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None)) targets.Add((v.name, v.transform.position, 2.0f));
            foreach (var v in Object.FindObjectsByType<RecoveryPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None)) targets.Add((v.name, v.transform.position, 2.0f));
            var keepOut = new List<(Vector3 p, float r)> { (start, 1.6f) };
            foreach (var t in targets) keepOut.Add((t.pos, 1.3f));
            foreach (var e in Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include, FindObjectsSortMode.None)) keepOut.Add((e.transform.position, 1.1f));

            var rooms = Rooms.Select(n => geometry.Find(n)).Where(r => r != null).ToList();
            var floors = rooms.Select(r => r.Find("Floor")?.GetComponent<Renderer>()).Where(f => f != null).ToList();
            var area = floors[0].bounds; foreach (var f in floors) area.Encapsulate(f.bounds);
            area.Expand(new Vector3(2, 0, 2));
            var grid = new Grid(area);
            var baseline = grid.Reach(start, _ => false);
            var required = targets.Where(t => grid.Near(baseline, t.pos, t.radius)).ToList();
            var report = new System.Text.StringBuilder();
            var unreachable = targets.Except(required).Select(t => t.name).ToList();
            report.AppendLine($"objectives reachable before: {required.Count}/{targets.Count}" + (unreachable.Count > 0 ? " (already unreachable: " + string.Join(", ", unreachable) + ")" : ""));

            var blocked = new HashSet<int>();
            foreach (var room in rooms)
            {
                var fb = room.Find("Floor").GetComponent<Renderer>().bounds;
                bool runZ = fb.size.z >= fb.size.x;
                float runMin = runZ ? fb.min.z : fb.min.x, runMax = runZ ? fb.max.z : fb.max.x;
                float latMin = (runZ ? fb.min.x : fb.min.z) + .15f, latMax = (runZ ? fb.max.x : fb.max.z) - .15f;
                int made = 0, skipped = 0, k = 0;
                for (float run = runMin + EndClear + 1f; run <= runMax - EndClear; run += Spacing, k++)
                {
                    float width = latMax - latMin;
                    // Gap candidates: alternate sides first, then sweep the width.
                    var gaps = new List<float> { k % 2 == 0 ? latMin + Gap * .5f + .05f : latMax - Gap * .5f - .05f, k % 2 == 0 ? latMax - Gap * .5f - .05f : latMin + Gap * .5f + .05f };
                    for (float g = latMin + Gap; g < latMax - Gap; g += .9f) gaps.Add(g);
                    bool ok = false;
                    foreach (float gapCentre in gaps)
                    {
                        var cells = BaffleCells(run, latMin, latMax, gapCentre, runZ, keepOut);
                        if (cells.Count == 0) break;
                        var cand = new HashSet<int>();
                        foreach (var c in cells) Mark(grid, c, cand);
                        var reach = grid.Reach(start, n => blocked.Contains(n) || cand.Contains(n));
                        if (required.Any(t => !grid.Near(reach, t.pos, t.radius))) continue;
                        foreach (var n in cand) blocked.Add(n);
                        foreach (var c in cells) { Pile(root, $"Baffle_{room.name.Substring(0, 2)}_{k}_{placed}", c.center - Vector3.up * c.extents.y, c.size, placed); placed++; }
                        made++; ok = true; break;
                    }
                    if (!ok) skipped++;
                }
                report.AppendLine($"  {room.name}: {made} baffle(s)" + (skipped > 0 ? $", {skipped} skipped (would cut off an objective)" : ""));
            }
            return report.ToString().TrimEnd();
        }

        /// <summary>Segments of one baffle line (world-space boxes), leaving the gap and any keep-out circles open.</summary>
        static List<Bounds> BaffleCells(float run, float latMin, float latMax, float gapCentre, bool runZ, List<(Vector3 p, float r)> keepOut)
        {
            var spans = new List<(float a, float b)> { (latMin, gapCentre - Gap * .5f), (gapCentre + Gap * .5f, latMax) };
            // Cut keep-out circles out of the spans.
            foreach (var (p, r) in keepOut)
            {
                float pr = runZ ? p.z : p.x, pl = runZ ? p.x : p.z;
                float dr = Mathf.Abs(pr - run) - BaffleDepth * .5f;
                if (dr >= r) continue;
                float half = Mathf.Sqrt(Mathf.Max(0, r * r - Mathf.Max(0, dr) * Mathf.Max(0, dr)));
                spans = spans.SelectMany(sp => Cut(sp, pl - half, pl + half)).ToList();
            }
            var boxes = new List<Bounds>();
            foreach (var (a, b) in spans)
            {
                if (b - a < .5f) continue;
                float lc = (a + b) * .5f, lw = b - a;
                var centre = runZ ? new Vector3(lc, BaffleHeight * .5f, run) : new Vector3(run, BaffleHeight * .5f, lc);
                var size = runZ ? new Vector3(lw, BaffleHeight, BaffleDepth) : new Vector3(BaffleDepth, BaffleHeight, lw);
                boxes.Add(new Bounds(centre, size));
            }
            return boxes;
        }

        static IEnumerable<(float a, float b)> Cut((float a, float b) sp, float c0, float c1)
        {
            if (c1 <= sp.a || c0 >= sp.b) { yield return sp; yield break; }
            if (c0 > sp.a) yield return (sp.a, c0);
            if (c1 < sp.b) yield return (c1, sp.b);
        }

        /// <summary>Grid cells the player capsule (r 0.3) can no longer occupy because of this box.</summary>
        static void Mark(Grid grid, Bounds box, HashSet<int> into)
        {
            var b = box; b.Expand(new Vector3(.6f, 0, .6f));
            grid.Index(b.min, out int i0, out int j0); grid.Index(b.max, out int i1, out int j1);
            for (int j = Mathf.Max(0, j0); j <= Mathf.Min(grid.h - 1, j1); j++)
                for (int i = Mathf.Max(0, i0); i <= Mathf.Min(grid.w - 1, i1); i++)
                {
                    var c = grid.Centre(i, j);
                    if (c.x >= b.min.x && c.x <= b.max.x && c.z >= b.min.z && c.z <= b.max.z) into.Add(j * grid.w + i);
                }
        }

        static void Water(GameObject root, string name, Vector3 centre, Vector3 size)
        {
            var g = new GameObject(name);
            g.transform.SetParent(root.transform, false);
            g.transform.position = centre;
            var box = g.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            var body = g.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            g.AddComponent<WaterZone>();
        }

        static readonly string[] PileModels = { "wooden_crate_01", "old_military_crate", "barrel_03", "wooden_crate_02", "plastic_crate_01", "metal_trash_can" };

        /// <summary>Debris pile: one collider + carving obstacle; visuals are props fitted into ~1 m cells.</summary>
        static void Pile(GameObject root, string name, Vector3 foot, Vector3 size, int seed)
        {
            var g = new GameObject(name);
            g.transform.SetParent(root.transform, false);
            g.transform.position = foot;
            g.isStatic = true;
            var box = g.AddComponent<BoxCollider>();
            box.center = new Vector3(0, size.y * .5f, 0);
            box.size = size;
            var obstacle = g.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = box.center;
            obstacle.size = size;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;

            int nx = Mathf.Max(1, Mathf.RoundToInt(size.x / 1.05f)), nz = Mathf.Max(1, Mathf.RoundToInt(size.z / 1.05f));
            var rng = new System.Random(seed * 7919 + 17);
            for (int i = 0; i < nx; i++)
                for (int k = 0; k < nz; k++)
                {
                    string id = PileModels[rng.Next(PileModels.Length)];
                    var asset = LoadModel(id);
                    if (asset == null) continue;
                    var cellSize = new Vector3(size.x / nx, 0, size.z / nz);
                    float h = id.Contains("barrel") || id.Contains("trash") ? size.y * .95f : size.y * (.55f + (float)rng.NextDouble() * .4f);
                    var cell = new Bounds(foot + new Vector3(-size.x * .5f + cellSize.x * (i + .5f), h * .5f, -size.z * .5f + cellSize.z * (k + .5f)),
                                          new Vector3(cellSize.x * .92f, h, cellSize.z * .92f));
                    // Skip cells that intersect existing geometry (tank, catwalk, columns…): the collider already blocks there.
                    var probe = new Bounds(cell.center + Vector3.up * .1f, cell.size * .8f);
                    if (Physics.OverlapBox(probe.center, probe.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                               .Any(c => c.transform != g.transform && !c.transform.IsChildOf(g.transform) && c.GetComponentInParent<EnemyAI>() == null))
                        continue;
                    var m = (GameObject)PrefabUtility.InstantiatePrefab(asset, g.scene);
                    m.transform.SetParent(g.transform, true);
                    m.transform.rotation = Quaternion.Euler(0, rng.Next(4) * 90f + (float)rng.NextDouble() * 14f - 7f, 0);
                    FitUniform(m.transform, cell);
                    foreach (var c in m.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                    m.isStatic = true;
                    // Second, smaller crate on top now and then.
                    if (!id.Contains("barrel") && !id.Contains("trash") && rng.NextDouble() < .45)
                    {
                        var top = (GameObject)PrefabUtility.InstantiatePrefab(LoadModel("cardboard_box_01") ?? asset, g.scene);
                        top.transform.SetParent(g.transform, true);
                        top.transform.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0);
                        var tb = new Bounds(cell.center + Vector3.up * (h * .5f + .22f), new Vector3(cellSize.x * .6f, .44f, cellSize.z * .6f));
                        FitUniform(top.transform, tb);
                        foreach (var c in top.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                    }
                }
        }

        static GameObject LoadModel(string id)
        {
            var guid = AssetDatabase.FindAssets("t:Model", new[] { Models + "/" + id }).FirstOrDefault();
            return guid == null ? null : AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
        }

        /// <summary>Uniform scale so the model fits inside the cell, resting on its floor.</summary>
        static void FitUniform(Transform t, Bounds cell)
        {
            var rs = t.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return;
            Bounds B() => rs.Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
            var b0 = B();
            float s = Mathf.Min(cell.size.x / Mathf.Max(b0.size.x, .01f), cell.size.y / Mathf.Max(b0.size.y, .01f), cell.size.z / Mathf.Max(b0.size.z, .01f));
            t.localScale *= s;
            var b1 = B();
            t.position += new Vector3(cell.center.x - b1.center.x, cell.min.y - b1.min.y, cell.center.z - b1.center.z);
        }

        static int Remove()
        {
            var root = GameObject.Find(RootName);
            if (root == null) return 0;
            var record = root.GetComponent<AtmosphereRecord>();
            if (record != null)
            {
                record.Restore();
                foreach (var l in record.lights) if (l != null) Record(l);
                if (record.playerCamera != null) Record(record.playerCamera);
            }
            Object.DestroyImmediate(root);
            return 1;
        }

        static void OpenFinal()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
            if (SceneManager.GetActiveScene().path == FrontendBuilder.FinalPath) return;
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save the open scene(s) first.");
            EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
        }

        static void Record(Object o)
        {
            EditorUtility.SetDirty(o);
            if (PrefabUtility.IsPartOfPrefabInstance(o)) PrefabUtility.RecordPrefabInstancePropertyModifications(o);
        }
    }
}
#endif
