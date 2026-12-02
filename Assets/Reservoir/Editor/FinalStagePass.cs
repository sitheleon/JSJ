#if UNITY_EDITOR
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
    /// Final-stage pass, in place on Level_Reservoir_Final (on top of the feedback pass):
    ///  - B3 hall walls pulled in flush with the pillar columns (no gap left beside / behind the pillars),
    ///    residents, outlets, pools and ammo that lived in that gap moved;
    ///  - the 60 s exit hold-out spreads its residents over 8 waves from four niches instead of releasing them all at once,
    ///    with the next wave pulled forward as soon as the player has cleared the last one;
    ///  - water: ragged shorelines with a wet rim on the standing pools, a churned flood.
    /// Re-runnable: what it adds is named FS_*.
    /// </summary>
    public static partial class FloorLayoutPass
    {
        [MenuItem("Reservoir/Feedback/Apply Final Stage Pass")]
        static void FinalStageMenu() => Debug.Log(ApplyFinalStage());

        public static string ApplyFinalStage()
        {
            log.Clear(); mats.Clear(); quads.Clear(); boxes.Clear();
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var scene = SceneManager.GetActiveScene();
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            root = all.FirstOrDefault(t => t.name == RootName);
            gameplay = all.FirstOrDefault(t => t.name == GameplayName);
            if (root == null || gameplay == null) return "STEP 21 layout not found";
            fb = gameplay.Find(FbRoot);
            if (fb == null) return "feedback pass not applied (FB_Feedback missing)";
            Backup(scene.path);
            Materials(); DefineFloors();
            mission = Object.FindAnyObjectByType<MissionManager>(FindObjectsInactive.Include);
            subtitles = Object.FindAnyObjectByType<StorySubtitles>(FindObjectsInactive.Include);

            // 1) narrower hall: rebuild the FB walls at the new line, then everything that sat in the old gap
            { var o = root.Find(FbGeo); if (o != null) Object.DestroyImmediate(o.gameObject); }
            FbNarrowB3();
            FsMoveGapResidents();
            FsResizeHallPools();
            FsMoveAmmo();
            FbFloodSources();          // outlets on the new wall line
            Physics.SyncTransforms();

            // 2) hold-out waves
            var seq = Object.FindAnyObjectByType<ExitSequence>(FindObjectsInactive.Include);
            if (seq != null) FsHoldWaves(seq); else log.AppendLine("NO ExitSequence");
            FsHoldAmmo();
            Physics.SyncTransforms();
            FbNavBake();
            FsCheckB3Reach(seq);

            // 3) water
            FsWater();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        // ------------------------------------------------------------------ narrow hall follow-ups

        static void FsMoveGapResidents()
        {
            // the feedback-pass extras were squeezed into the old wall/pillar gap: same spots FbMoreB3Residents now uses
            var spots = new Dictionary<int, (float px, float py)[]>
            {
                { 1, new[] { (878f, 1068f), (1027f, 1062f) } }, { 2, new[] { (700f, 905f), (1205f, 930f) } },
                { 3, new[] { (720f, 850f), (1190f, 880f) } }, { 4, new[] { (878f, 652f), (1027f, 482f) } },
            };
            int moved = 0;
            var group = fb.Find("FB_B3Residents");
            if (group != null)
                foreach (var z in spots.Keys)
                {
                    var members = group.Cast<Transform>().Where(t => t.name.StartsWith($"FB_B3Pillar_{z}_")).OrderBy(t => t.name).ToList();
                    for (int i = 0; i < members.Count && i < spots[z].Length; i++)
                    {
                        var s = spots[z][i];
                        members[i].SetPositionAndRotation(b3.W(s.px, s.py, .05f), Quaternion.Euler(0, s.px < 955 ? 90 : -90, 0));
                        EditorUtility.SetDirty(members[i]); moved++;
                    }
                }
            // pillar-wave residents parked beyond the new wall line
            float wx = b3.W(NarrowW, 0).x, ex = b3.W(NarrowE, 0).x;
            foreach (var zone in Object.FindObjectsByType<ZoneEnemyWave>(FindObjectsInactive.Include).Where(z => z.name.StartsWith("B3_PillarWave_")))
                foreach (var e in zone.enemies.Where(e => e != null))
                {
                    var p = e.transform.position;
                    if (p.x > wx + .45f && p.x < ex - .45f) continue;
                    if (InNicheOrCorridor(p)) continue;
                    p.x = p.x < (wx + ex) * .5f ? wx + .75f : ex - .75f;
                    e.transform.position = p; EditorUtility.SetDirty(e.transform); moved++;
                }
            log.AppendLine($"gap residents moved: {moved}");
        }

        /// <summary>Inside one of the four side niches or the corridor that now leads to it.</summary>
        static bool InNicheOrCorridor(Vector3 w)
        {
            foreach (var (x0, x1, y0, y1) in new[] { (645f, NarrowW, 370f, 520f), (645f, NarrowW, 815f, 1000f), (NarrowE, 1255f, 355f, 500f), (NarrowE, 1255f, 840f, 1015f) })
            {
                var a = b3.W(x0, y1); var b = b3.W(x1, y0);
                if (w.x >= Mathf.Min(a.x, b.x) && w.x <= Mathf.Max(a.x, b.x) && w.z >= Mathf.Min(a.z, b.z) && w.z <= Mathf.Max(a.z, b.z)) return true;
            }
            return false;
        }

        static void FsResizeHallPools()
        {
            var pools = fb.Find("FB_Pools"); if (pools == null) return;
            foreach (var id in new[] { "B3_HallS", "B3_HallM" })
            {
                var surf = pools.Find("Water_FB_" + id + "_Surface"); var zone = pools.Find("Water_FB_" + id);
                var a = b3.W(NarrowW + 8, 0); var b = b3.W(NarrowE - 8, 0);
                float cx = (a.x + b.x) * .5f, w = Mathf.Abs(b.x - a.x);
                if (surf != null) { var p = surf.position; p.x = cx; surf.position = p; var s = surf.localScale; s.x = w; surf.localScale = s; EditorUtility.SetDirty(surf); }
                if (zone != null && zone.TryGetComponent(out BoxCollider box)) { var p = zone.position; p.x = cx; zone.position = p; var s = box.size; s.x = w; box.size = s; EditorUtility.SetDirty(box); EditorUtility.SetDirty(zone); }
            }
            log.AppendLine("B3 hall pools fitted to the new walls");
        }

        static void FsMoveAmmo()
        {
            var group = fb.Find("FB_Ammo"); if (group == null) return;
            foreach (var (id, px, py) in new[] { ("fb_ammo_b3_entry", 1040f, 1262f), ("fb_ammo_b3_mid", 1040f, 760f) })
            {
                var box = group.Find("FB_AmmoBox_" + id); if (box == null) continue;
                box.position = Ground(b3, px, py) + Vector3.up * .1f; EditorUtility.SetDirty(box);
            }
        }

        // ------------------------------------------------------------------ hold-out waves

        // fraction of the hold-out, sources (W1/E1 = the barred cages next to the exit, W2/E2 = the open niches mid-hall), line
        static readonly (float at, string[] from, string line)[] HoldPlan =
        {
            (.03f, new[] { "W1", "E1" }, null),                                   // the gates lift
            (.15f, new[] { "W1", "E1" }, null),
            (.27f, new[] { "W2", "E2" }, "옆 통로에서도 온다...!"),
            (.38f, new[] { "W1", "E2" }, null),
            (.50f, new[] { "W1", "E1", "W2" }, null),                             // with the flood
            (.62f, new[] { "E2", "W2" }, "끝이 없어... 조금만 더 버텨!"),
            (.73f, new[] { "W1", "E1", "E2" }, null),
            (.85f, new[] { "W2", "E2" }, "거의 다 열렸어!"),
        };

        // spawn points deep in each niche (sketch px): out of sight of the hall now that the walls come in to the pillars
        static readonly Dictionary<string, (float px, float py)[]> HoldSpots = new Dictionary<string, (float, float)[]>
        {
            { "W2", new[] { (672f, 850f), (690f, 905f), (675f, 960f), (700f, 935f) } },
            { "E2", new[] { (1225f, 870f), (1220f, 925f), (1228f, 980f), (1205f, 955f) } },
        };

        static void FsHoldWaves(ExitSequence seq)
        {
            foreach (var c in seq.transform.Cast<Transform>().Where(c => c.name.StartsWith("FS_Hold")).ToList()) Object.DestroyImmediate(c.gameObject);
            var template = EnemyTemplate();
            // the cage residents that are already there, by side
            var cage = new Dictionary<string, Queue<GameObject>>
            {
                { "W1", new Queue<GameObject>(seq.caged.Where(c => c != null && c.name.Contains("_W_")).OrderBy(c => c.name.StartsWith("FB_")).ThenBy(c => c.name)) },
                { "E1", new Queue<GameObject>(seq.caged.Where(c => c != null && c.name.Contains("_E_")).OrderBy(c => c.name.StartsWith("FB_")).ThenBy(c => c.name)) },
                { "W2", new Queue<GameObject>() }, { "E2", new Queue<GameObject>() },
            };
            int need(string k) => HoldPlan.Sum(w => w.from.Count(f => f == k));
            int made = 0;
            foreach (var k in new[] { "W2", "E2" })
                for (int i = 0; i < need(k) && template != null; i++)
                {
                    var s = HoldSpots[k][i % HoldSpots[k].Length];
                    var e = Clone(template, seq.transform, $"FS_Hold_{k}_{i + 1}", b3.W(s.px, s.py, .05f), k[0] == 'W' ? 90 : -90, $"fs_hold_{k.ToLowerInvariant()}_{i + 1}");
                    cage[k].Enqueue(e); made++;
                }
            var waves = new List<ExitSequence.HoldWave>(); int total = 0;
            foreach (var (at, from, line) in HoldPlan)
            {
                var list = new List<GameObject>();
                foreach (var f in from) if (cage[f].Count > 0) list.Add(cage[f].Dequeue());
                waves.Add(new ExitSequence.HoldWave { at = at, enemies = list.ToArray(), line = line });
                total += list.Count;
            }
            // any cage resident the plan did not use still comes, in the last wave
            var left = cage.Values.SelectMany(q => q).ToList();
            if (left.Count > 0) { var last = waves[waves.Count - 1]; last.enemies = last.enemies.Concat(left).ToArray(); total += left.Count; }
            seq.waves = waves.ToArray(); seq.minWaveGap = 4.5f; seq.pullForwardAtAlive = 1; seq.hideWait = 2.5f; seq.maxLead = 5f;
            // reserve: one at a time after the last wave whenever the field is clear (only a fast player ever sees them)
            var reserve = new List<GameObject>();
            foreach (var (k, px, py) in new[] { ("W1", 705f, 430f), ("E1", 1195f, 400f), ("W2", 685f, 880f), ("E2", 1215f, 945f), ("W1", 715f, 480f), ("E1", 1200f, 455f) })
                if (template != null)
                    reserve.Add(Clone(template, seq.transform, $"FS_HoldReserve_{reserve.Count + 1}", b3.W(px, py, .05f), k[0] == 'W' ? 90 : -90, $"fs_hold_reserve_{reserve.Count + 1}"));
            seq.reserve = reserve.ToArray();
            EditorUtility.SetDirty(seq);
            log.AppendLine($"hold-out: {waves.Count} waves, {total} residents ({made} new in the mid-hall niches) + {reserve.Count} reserve: " +
                string.Join(" ", waves.Select(w => $"{w.at * seq.duration:0}s×{w.enemies.Length}")));
        }

        static void FsHoldAmmo()
        {
            var old = fb.Find("FS_HoldAmmo"); if (old != null) Object.DestroyImmediate(old.gameObject);
            var group = new GameObject("FS_HoldAmmo").transform; group.SetParent(fb, false);
            var src = fb.Find("FB_Ammo")?.GetComponentsInChildren<AmmoPickup>(true).FirstOrDefault();
            if (src == null) { log.AppendLine("hold ammo: no template box"); return; }
            // two crates either side of the exit apse: 18 residents need more than the player walks in with
            foreach (var (px, py, id) in new[] { (885f, 262f, "fs_ammo_apse_w"), (1025f, 262f, "fs_ammo_apse_e") })
            {
                var box = Object.Instantiate(src.gameObject, group); box.name = "FS_AmmoBox_" + id;
                box.transform.SetPositionAndRotation(Ground(b3, px, py) + Vector3.up * .1f, Quaternion.Euler(0, px < 955 ? 23 : -31, 0));
                box.GetComponent<AmmoPickup>().rounds = 24;
                box.GetComponent<StableSaveId>().Assign(id);
            }
            log.AppendLine("hold ammo: 2 crates (+24 each) at the apse");
        }

        static void FsCheckB3Reach(ExitSequence seq)
        {
            var from = Ground(b3, 955, 1280);
            if (!NavMesh.SamplePosition(from, out var start, 2f, NavMesh.AllAreas)) { log.AppendLine("reach: no mesh at the B3 start"); return; }
            var path = new NavMeshPath(); var bad = new List<string>();
            foreach (var e in Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include))
            {
                if (e.transform.position.y > B3Y + 2f || e.transform.position.y < B3Y - 2f) continue;
                if (!NavMesh.SamplePosition(e.transform.position, out var hit, 1f, NavMesh.AllAreas)) { bad.Add(e.name + " (off mesh)"); continue; }
                NavMesh.CalculatePath(start.position, hit.position, NavMesh.AllAreas, path);
                if (path.status != NavMeshPathStatus.PathComplete) bad.Add(e.name + " (" + path.status + ")");
            }
            log.AppendLine("B3 residents unreachable: " + (bad.Count == 0 ? "none" : string.Join(", ", bad)));
            var pad = Object.FindAnyObjectByType<ExitKeypad>(FindObjectsInactive.Include);
            if (pad != null && NavMesh.SamplePosition(pad.transform.position + pad.transform.forward * -.8f + Vector3.down * 1.4f, out var kp, 2f, NavMesh.AllAreas))
            {
                NavMesh.CalculatePath(start.position, kp.position, NavMesh.AllAreas, path);
                float len = 0; for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                log.AppendLine($"B3 start → keypad: {path.status}, {len:0.0} m");
            }
        }

        // ------------------------------------------------------------------ water

        static void FsWater()
        {
            var pools = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Water/M_Water_Realistic.mat");
            var flood = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Water/M_Water_Flood.mat");
            if (pools != null)
            {
                // puddles on a concrete slab: ragged edge, wet dark rim, a scum line, softer contact edge
                pools.SetFloat("_ShoreWidth", .55f); pools.SetFloat("_WetRim", .5f); pools.SetFloat("_EdgeSoftness", .06f);
                pools.SetFloat("_FoamAmount", .45f);
                EditorUtility.SetDirty(pools);
            }
            if (flood != null)
            {
                // the flood fills the hall wall to wall: no shoreline, but it moves
                flood.SetFloat("_ShoreWidth", 0f); flood.SetFloat("_WetRim", 0f);
                flood.SetFloat("_WaveStrength", .38f); flood.SetFloat("_FoamAmount", .55f); flood.SetFloat("_FlowSpeed", .14f);
                EditorUtility.SetDirty(flood);
            }
            // pools that are really wall-to-wall water (pillar pool, B3 niches) keep their full rectangle
            var full = new HashSet<string> { "Water_B2_PillarPool_Surface", "Water_B3_NW1_Surface", "Water_B3_NW2_Surface", "Water_B3_NE1_Surface", "Water_B3_NE2_Surface" };
            Material wallToWall = null;
            if (pools != null)
            {
                const string p = "Assets/_Game/Water/M_Water_Basin.mat";
                wallToWall = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (wallToWall == null) { wallToWall = new Material(pools); AssetDatabase.CreateAsset(wallToWall, p); }
                wallToWall.CopyPropertiesFromMaterial(pools); wallToWall.shader = pools.shader;
                wallToWall.SetFloat("_ShoreWidth", 0f); wallToWall.SetFloat("_WetRim", 0f); wallToWall.SetFloat("_EdgeSoftness", .035f);
                EditorUtility.SetDirty(wallToWall);
            }
            int swapped = 0;
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
                if (full.Contains(r.name) && wallToWall != null && r.sharedMaterial == pools) { r.sharedMaterial = wallToWall; EditorUtility.SetDirty(r); swapped++; }
            log.AppendLine($"water: pools get ragged shorelines + wet rims; {swapped} wall-to-wall basins keep a full surface; flood churns while the outlets run");
        }
    }
}
#endif
