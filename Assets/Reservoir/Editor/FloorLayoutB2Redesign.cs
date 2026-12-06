#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    /// <summary>
    /// B2 redesign (sketch "B2 New.png", 2026-12-04). Rebuilds only STEP21_FloorLayout/B2 and re-places everything on B2;
    /// B1, B3 and both stairs keep their world positions.
    ///  - Sketch px → old B2 px: q = (975,665) + (p - (1095,315)) * .75 (0.03 m per sketch px). The B3 corridor's stair start
    ///    (1095,315) lands on the old B2→B3 stair, the entry foot (1184,1335) on the old B1→B2 stair foot.
    ///  - Route: entry → 급수제어실 → hub (sign: ← 밸브 1 | 밸브 2 →) → west maze to valve 1 / east maze to valve 2 → back → pump → B3.
    ///  - All valve routes are flooded (water slows the player, speeds the residents); entry, control room, hub and the B3 corridor stay dry.
    ///  - Valve 1: a resident comes out from behind the pillar when it is shut (ValveAmbush).
    ///  - Valves closed: 3 residents cut off the way back (Wave A). Pump stopped: 5 converge on the hub (Wave B).
    ///  - Control room → B3: two sound-only scares (SoundScareSequence) once the pump is stopped.
    /// Re-runnable (rebuilds B2 from scratch each time; backup in Backups/FloorLayout).
    /// </summary>
    public static partial class FloorLayoutPass
    {
        // ----------------------------------------------------------------- sketch → old px

        static readonly Vector2 V2From = new Vector2(1095, 315), V2To = new Vector2(975, 665);
        const float V2K = .75f;
        static Vector2 N(float x, float y) => V2To + (new Vector2(x, y) - V2From) * V2K;
        static Vector3 B2W(float x, float y, float up = 0) { var q = N(x, y); return b2.W(q.x, q.y, up); }

        /// <summary>Walkable floor of the new sketch (px of "B2 New.png" at 2212x1658, x0,x1,y0,y1; y down = south).</summary>
        static readonly (string name, float x0, float x1, float y0, float y1)[] B2V2Rects =
        {
            ("Entry", 1120, 1240, 1155, 1340),       // B1→B2 stair foot at y 1335
            ("ControlRoom", 975, 1240, 940, 1155),   // 급수제어실
            ("NorthCorr", 1055, 1150, 745, 940),
            ("Hub", 1035, 1155, 315, 745),           // 표지판 at y 640; north end = stair down to B3
            ("WestUpperE", 620, 1035, 470, 555),
            ("WestUpper", 370, 850, 370, 475),
            ("WestColumn", 370, 480, 475, 550),
            ("Valve1Room", 240, 570, 550, 745),      // 밸브1 on the west wall, pillar
            ("Valve1South", 388, 480, 745, 820),
            ("WestLower", 388, 785, 820, 920),
            ("WestRise", 655, 785, 745, 820),
            ("WestArm", 655, 1035, 640, 745),
            ("EastUpperW", 1155, 1270, 320, 405),
            ("EastUpper", 1270, 1440, 320, 485),
            ("EastNorthCol", 1440, 1540, 175, 485),
            ("EastNorth", 1540, 1760, 175, 255),     // 괴물 갑툭튀 곳 (1580, 210)
            ("Valve2Neck", 1670, 1760, 255, 290),
            ("Valve2Room", 1585, 1835, 290, 435),    // 밸브2 on the east wall
            ("Valve2Down", 1660, 1750, 435, 560),
            ("EastHall", 1570, 1850, 560, 745),
            ("EastRow", 1155, 1570, 650, 745),
            ("PillarRoom", 1335, 1570, 745, 895),    // two pillars
        };
        static readonly HashSet<string> DryRooms = new HashSet<string> { "Entry", "ControlRoom", "NorthCorr", "Hub" };
        static readonly (float x, float y, float size)[] B2V2Pillars = { (405, 657, 1.4f), (1405, 800, .9f), (1505, 800, .9f) };

        static (string, float, float, float, float)[] B2V2OldPx() => B2V2Rects.Select(r =>
        {
            var a = N(r.x0, r.y0); var b = N(r.x1, r.y1);
            return (r.name, a.x, b.x, a.y, b.y);
        }).ToArray();

        [MenuItem("Reservoir/STEP 21/Rebuild B2 (new sketch)")]
        static void B2RedesignMenu() => Debug.Log(B2Redesign());

        public static string B2Redesign()
        {
            boxes.Clear(); log.Clear(); mats.Clear(); named.Clear(); b2Lights.Clear();
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var scene = SceneManager.GetActiveScene();
            var geometry = GameObject.Find("LevelGeometry");
            root = geometry.transform.Find(RootName);
            gameplay = scene.GetRootGameObjects().First(g => g.name == GameplayName).transform;
            if (root == null) return "STEP 21 not applied";
            Backup(scene.path);
            mission = Object.FindAnyObjectByType<MissionManager>(FindObjectsInactive.Include);
            subtitles = Object.FindAnyObjectByType<StorySubtitles>(FindObjectsInactive.Include);
            hud = Object.FindAnyObjectByType<CombatHUD>(FindObjectsInactive.Include);
            font = Object.FindObjectsByType<TextMeshPro>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(t => t.font).FirstOrDefault(f => f != null);
            Materials();
            DefineFloors();
            b2.rects = B2V2OldPx();

            // things placed relative to their anchor (kept through the move)
            var valves = Object.FindObjectsByType<ValveController>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(v => v.name).ToArray();
            var pump = Object.FindAnyObjectByType<MainPumpController>(FindObjectsInactive.Include);
            Physics.SyncTransforms();
            // origin → back of the pipe mount (local +z): that face sits flush on the wall
            var wallGap = valves.ToDictionary(v => v, v =>
            {
                float maxZ = 0f; var t = v.transform;
                foreach (var r in v.GetComponentsInChildren<Renderer>().Where(r => r.enabled))
                {
                    var b = r.bounds;
                    for (int i = 0; i < 8; i++) maxZ = Mathf.Max(maxZ, t.InverseTransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))).z);
                }
                return maxZ + .01f;
            });
            var followers = new List<(Transform t, Transform anchor, Vector3 lp, Quaternion lr)>();
            foreach (var s in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name.StartsWith("Sign_status_")))
            {
                var anchor = s.name.EndsWith("_va") ? valves[0].transform : s.name.EndsWith("_vb") ? valves[1].transform : pump != null ? pump.transform : null;
                if (anchor != null) followers.Add((s, anchor, anchor.InverseTransformPoint(s.position), Quaternion.Inverse(anchor.rotation) * s.rotation));
            }

            // ------------------------------------------------------------- geometry
            var old = root.Find("B2"); int sibling = old != null ? old.GetSiblingIndex() : 0;
            if (old != null) Object.DestroyImmediate(old.gameObject);
            BuildFloor(b2);
            b2.root.SetSiblingIndex(sibling);
            foreach (var (x, y, size) in B2V2Pillars)
            {
                var p = B2W(x, y);
                Add(b2.root, "Pillar", new Vector3(p.x, b2.y + b2.h * .5f, p.z), new Vector3(size, b2.h, size), "B2_pillar");
            }
            FlushMeshes();
            Physics.SyncTransforms();

            B2Lamps();
            B2Gameplay(valves, wallGap, pump);
            foreach (var (t, anchor, lp, lr) in followers) { t.SetPositionAndRotation(anchor.TransformPoint(lp), anchor.rotation * lr); EditorUtility.SetDirty(t); }
            log.AppendLine("status signs followed: " + followers.Count);
            B2Water();
            B2Enemies(valves);
            B2Scares(valves);
            B2Signs();
            PillarMarks();
            B2Audio();

            var nav = geometry.GetComponent<NavMeshSurface>();
            BakeNavIgnoringDoors(nav);
            if (nav.navMeshData == null) throw new InvalidOperationException("NavMesh bake failed.");
            if (AssetDatabase.LoadAssetAtPath<Object>(NavPath) != null) AssetDatabase.DeleteAsset(NavPath);
            AssetDatabase.CreateAsset(nav.navMeshData, NavPath);
            EditorUtility.SetDirty(nav);
            log.AppendLine(B2Reachability());

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        // ----------------------------------------------------------------- lights

        static void B2Lamps()
        {
            var cool = new Color(.62f, .76f, 1f); var warm = new Color(1f, .78f, .55f); var teal = new Color(.35f, .85f, .8f); var red = new Color(1f, .3f, .2f);
            Light L(string id, float x, float y, Color c, float i, float r, bool flicker = false, bool shadows = false, Material strip = null)
            { var q = N(x, y); return Lamp(b2, id, q.x, q.y, c, i, r, flicker, shadows, strip); }
            L("B2_Start1", 1180, 1290, teal, 1.4f, 7); L("B2_Start2", 1180, 1185, teal, 1.4f, 7, true);
            L("B2_Ctrl1", 1040, 1050, warm, 2.6f, 10, false, true); L("B2_Ctrl2", 1175, 1020, warm, 2.6f, 10);
            L("B2_North", 1102, 840, teal, 1.1f, 6);
            L("B2_Hub", 1095, 690, cool, 1.6f, 7); L("B2_HubN", 1095, 500, teal, 1.0f, 6, true);
            L("B2_Stair", 1095, 360, cool, 1.2f, 7);
            // west
            L("B2_W1", 930, 512, teal, 1.0f, 6, true); L("B2_W2", 640, 420, teal, .9f, 6); L("B2_W3", 425, 430, teal, .8f, 5, true);
            L("B2_V1", 330, 610, red, 1.8f, 8, true, true, emissiveRed);
            L("B2_WL1", 434, 870, teal, .9f, 6, true); L("B2_WL2", 640, 870, teal, .9f, 6);
            L("B2_WArm", 840, 692, teal, 1.0f, 6, true);
            // east
            L("B2_E1", 1300, 380, teal, 1.0f, 6); L("B2_E2", 1490, 300, teal, .9f, 6, true);
            L("B2_ENorth", 1660, 215, teal, .6f, 5, true);
            L("B2_V2", 1730, 360, red, 1.8f, 8, true, true, emissiveRed);
            L("B2_EDown", 1705, 500, teal, .9f, 5); L("B2_EHall", 1720, 650, teal, 1.0f, 7, true);
            L("B2_ERow", 1360, 698, teal, 1.0f, 7, true);
            L("B2_Pool", 1455, 830, teal, 1.4f, 8, true, true);
            log.AppendLine("B2 lamps " + b2Lights.Count);
        }

        // ----------------------------------------------------------------- gameplay

        static Vector3 WallHit(Vector3 from, Vector3 dir, out Vector3 normal)
        {
            // static level geometry only (not the valve/pump/enemies standing in the way)
            var hits = Physics.RaycastAll(from, dir, 12f, ~0, QueryTriggerInteraction.Ignore).Where(h => h.collider.GetComponentInParent<ValveController>() == null
                && h.collider.GetComponentInParent<MainPumpController>() == null && h.collider.GetComponentInParent<EnemyAI>() == null && h.collider.GetComponentInParent<PlayerHealth>() == null)
                .OrderBy(h => h.distance).ToArray();
            if (hits.Length > 0) { normal = hits[0].normal; return hits[0].point; }
            normal = -dir; return from + dir * 3f;
        }

        static void B2Gameplay(ValveController[] valves, Dictionary<ValveController, float> wallGap, MainPumpController pump)
        {
            // valves: 밸브1 west wall of its room (sketch 285,595), 밸브2 east wall of its room (1795,395); +z faces the wall
            if (valves.Length == 2)
            {
                (ValveController v, Vector3 from, Vector3 dir)[] put = { (valves[0], B2W(320, 595, 1.4f), Vector3.left), (valves[1], B2W(1760, 395, 1.4f), Vector3.right) };
                foreach (var (v, from, dir) in put)
                {
                    var hit = WallHit(from, dir, out var n);
                    v.transform.SetPositionAndRotation(hit + n * wallGap[v], Quaternion.LookRotation(-n));
                    EditorUtility.SetDirty(v.transform);
                    log.AppendLine($"{v.name} → {v.transform.position:F2} (gap {wallGap[v]:F2})");
                }
            }
            // pump: against the control room's west wall, facing into the room (its front is local -z)
            if (pump != null)
            {
                var wall = WallHit(B2W(1100, 1060, 1f), Vector3.left, out _);
                pump.transform.SetPositionAndRotation(new Vector3(wall.x + 2f, B2Y, wall.z), Quaternion.Euler(0, -90, 0));
                var rs = pump.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
                if (rs.Length > 0)
                {
                    var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
                    pump.transform.position += Vector3.right * (wall.x + .3f - bb.min.x);
                    bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
                    log.AppendLine("pump bounds " + bb.min.ToString("F2") + " – " + bb.max.ToString("F2"));
                }
                var so = new SerializedObject(pump);
                var lights = so.FindProperty("controlLights"); lights.arraySize = 2;
                lights.GetArrayElementAtIndex(0).objectReferenceValue = named["B2_Ctrl1"];
                lights.GetArrayElementAtIndex(1).objectReferenceValue = named["B2_Ctrl2"];
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(pump.transform);
            }
            foreach (var h in Object.FindObjectsByType<HorrorEventTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(h => h.name == "Horror_D_PumpStop"))
            { h.lights = new[] { named["B2_Ctrl1"], named["B2_Ctrl2"] }; EditorUtility.SetDirty(h); }

            // checkpoints
            foreach (var c in Object.FindObjectsByType<FinalCheckpoint>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Vector3 p; float yaw;
                if (c.name == "Checkpoint_ControlRoom") { p = B2W(1180, 1105, .05f); yaw = 0; }
                else if (c.name == "Checkpoint_ExitApproach") { p = B2W(1102, 860, .05f); yaw = 0; }
                else continue;
                c.transform.position = p + Vector3.up * 1.25f; c.spawn = p; c.yaw = yaw;
                c.GetComponent<BoxCollider>().size = new Vector3(3, 2.5f, 1.5f);
                EditorUtility.SetDirty(c);
            }
            // mission zones
            foreach (var z in Object.FindObjectsByType<MissionZoneTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var stage = (MissionStage)new SerializedObject(z).FindProperty("requiredStage").enumValueIndex;
                var box = z.GetComponent<BoxCollider>();
                if (stage == MissionStage.CrossReservoir) { z.transform.position = B2W(1180, 1300, 1.5f); box.size = new Vector3(4, 3, 1.5f); }
                else if (stage == MissionStage.FindControlRoom) { z.transform.position = B2W(1107, 1047, 1.5f); box.size = new Vector3(7, 3, 5.5f); }
                else continue;
                box.center = Vector3.zero; EditorUtility.SetDirty(z);
            }
            var story = gameplay.Find("Story_b2_arrive");
            if (story != null) { story.position = B2W(1180, 1250, 1.5f); EditorUtility.SetDirty(story); }

            // pickups (by name) + ammo
            var spots = new Dictionary<string, Vector2>
            {
                ["WaterBottle_4"] = new Vector2(1000, 1130), ["Chemlight_3"] = new Vector2(1215, 965),           // control room
                ["WaterBottle_Wing_11"] = new Vector2(300, 720), ["Bacchus_FormerVita_0"] = new Vector2(262, 715), // valve 1 room
                ["Chemlight_1"] = new Vector2(395, 395), ["Chemlight_4"] = new Vector2(415, 895),                 // west routes
                ["Chemlight_2"] = new Vector2(1465, 200), ["Bacchus_FormerVita_1"] = new Vector2(1415, 465),      // east north
                ["WaterBottle_7"] = new Vector2(1810, 310),                                                        // valve 2 room
                ["Bacchus_FormerVita_2"] = new Vector2(1830, 580), ["Chemlight_7"] = new Vector2(1550, 880),      // east hall, pillar room
            };
            foreach (var p in Object.FindObjectsByType<RecoveryPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (spots.TryGetValue(p.name, out var s)) { p.transform.position = B2W(s.x, s.y) - Vector3.up * .0f; EditorUtility.SetDirty(p.transform); }
            var ammo = gameplay.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "FB_AmmoBox_fb_ammo_b2_ctrl");
            if (ammo != null) { ammo.position = B2W(1005, 965, .1f); EditorUtility.SetDirty(ammo); }
        }

        // ----------------------------------------------------------------- water: every route to a valve

        static void B2Water()
        {
            // drop the old B2 pools
            int dropped = 0;
            foreach (var t in gameplay.GetComponentsInChildren<Transform>(true).Where(t => t != null && (t.name.StartsWith("Water_FB_B2_") || t.name.StartsWith("Water_B2_"))).ToArray())
                if (t != null) { Object.DestroyImmediate(t.gameObject); dropped++; }
            var tmplSurface = gameplay.GetComponentsInChildren<WaterSurface>(true).FirstOrDefault(w => w.name.StartsWith("Water_FB_"));
            var tmplZone = gameplay.GetComponentsInChildren<WaterZone>(true).FirstOrDefault(w => w.name.StartsWith("Water_FB_"));
            var oldFlood = gameplay.Find("B2_Flood"); if (oldFlood != null) Object.DestroyImmediate(oldFlood.gameObject);
            var flood = new GameObject("B2_Flood").transform; flood.SetParent(gameplay, false);

            // cell grid over the wet rooms (cells of the built floor only), merged into non-overlapping rectangles
            var wet = B2V2Rects.Where(r => !DryRooms.Contains(r.name)).Select(r =>
            {
                var a = B2W(r.x0, r.y1); var b = B2W(r.x1, r.y0);
                return Rect.MinMaxRect(a.x, a.z, b.x, b.z);
            }).ToList();
            var dry = B2V2Rects.Where(r => DryRooms.Contains(r.name)).Select(r =>
            {
                var a = B2W(r.x0, r.y1); var b = B2W(r.x1, r.y0);
                return Rect.MinMaxRect(a.x, a.z, b.x, b.z);
            }).ToList();
            float minX = Mathf.Floor(wet.Min(q => q.xMin) / Cell) * Cell, minZ = Mathf.Floor(wet.Min(q => q.yMin) / Cell) * Cell;
            int nx = Mathf.CeilToInt((wet.Max(q => q.xMax) - minX) / Cell) + 1, nz = Mathf.CeilToInt((wet.Max(q => q.yMax) - minZ) / Cell) + 1;
            var g = new bool[nx, nz];
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    var c = new Vector2(minX + (i + .5f) * Cell, minZ + (j + .5f) * Cell);
                    g[i, j] = wet.Any(r => r.Contains(c)) && !dry.Any(r => r.Contains(c)) && !b2.open.Any(o => o.Contains(c));
                }
            // the realistic water draws a ragged shoreline inside each box: wall-to-wall flood made of many boxes wants filled rectangles
            Material floodMat = null;
            var baseMat = tmplSurface != null ? tmplSurface.GetComponent<Renderer>().sharedMaterial : waterMat;
            if (baseMat != null)
            {
                const string floodPath = "Assets/_Game/Water/M_Water_Flood.mat";
                floodMat = AssetDatabase.LoadAssetAtPath<Material>(floodPath);
                if (floodMat == null) { floodMat = new Material(baseMat) { name = "M_Water_Flood" }; AssetDatabase.CreateAsset(floodMat, floodPath); }
                else { floodMat.shader = baseMat.shader; floodMat.CopyPropertiesFromMaterial(baseMat); }
                if (floodMat.HasProperty("_ShoreWidth")) floodMat.SetFloat("_ShoreWidth", 0f);
                if (floodMat.HasProperty("_WetRim")) floodMat.SetFloat("_WetRim", 0f);
                EditorUtility.SetDirty(floodMat);
            }
            var used = new bool[nx, nz]; int n = 0; float area = 0;
            const float depth = .12f;
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    if (!g[i, j] || used[i, j]) continue;
                    int w = 1; while (i + w < nx && g[i + w, j] && !used[i + w, j]) w++;
                    int h = 1;
                    while (j + h < nz) { bool ok = true; for (int k = 0; k < w && ok; k++) ok = g[i + k, j + h] && !used[i + k, j + h]; if (!ok) break; h++; }
                    for (int a = 0; a < w; a++) for (int b = 0; b < h; b++) used[i + a, j + b] = true;
                    var centre = new Vector3(minX + (i + w * .5f) * Cell, B2Y, minZ + (j + h * .5f) * Cell);
                    var size = new Vector3(w * Cell, 0, h * Cell);
                    n++; area += size.x * size.z;
                    GameObject surf;
                    if (tmplSurface != null) { surf = Object.Instantiate(tmplSurface.gameObject, flood); }
                    else { surf = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(surf.GetComponent<Collider>()); surf.transform.SetParent(flood, false); surf.GetComponent<Renderer>().sharedMaterial = waterMat; surf.AddComponent<WaterSurface>(); }
                    surf.name = $"Water_B2_Flood_{n:00}_Surface";
                    if (floodMat != null) surf.GetComponent<Renderer>().sharedMaterial = floodMat;
                    surf.transform.SetPositionAndRotation(centre + Vector3.up * depth, Quaternion.identity); surf.transform.localScale = new Vector3(size.x, .02f, size.z);
                    GameObject zone;
                    if (tmplZone != null) { zone = Object.Instantiate(tmplZone.gameObject, flood); }
                    else { zone = new GameObject(); zone.transform.SetParent(flood, false); zone.AddComponent<BoxCollider>().isTrigger = true; zone.AddComponent<WaterZone>(); }
                    zone.name = $"Water_B2_Flood_{n:00}";
                    zone.transform.SetPositionAndRotation(centre + Vector3.up * .35f, Quaternion.identity); zone.transform.localScale = Vector3.one;
                    var bc = zone.GetComponent<BoxCollider>(); bc.center = Vector3.zero; bc.size = new Vector3(size.x, .7f, size.z);
                }
            log.AppendLine($"water: dropped {dropped} old B2 pool objects; flooded {n} rects, {area:0} m² (depth {depth} m)");
        }

        // ----------------------------------------------------------------- enemies

        static void B2Enemies(ValveController[] valves)
        {
            var all = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include, FindObjectsSortMode.None).ToDictionary(e => e.name);
            void Put(string name, float x, float y, float yaw)
            {
                if (!all.TryGetValue(name, out var e)) { log.AppendLine("missing enemy " + name); return; }
                e.transform.SetPositionAndRotation(B2W(x, y, .05f), Quaternion.Euler(0, yaw, 0));
                EditorUtility.SetDirty(e.transform);
            }
            // residents (AmbushDirector releases them by proximity)
            Put("Filtration_Pack_01", 610, 420, 90);     // west upper corridor
            Put("Filtration_Pack_02", 600, 872, 90);     // west lower corridor
            Put("Corridor_Pack_02", 1385, 440, 270);     // east upper
            Put("Gallery_Pack_01", 1735, 272, 180);      // valve 2 neck, around the 갑툭튀 corner
            Put("Corridor_Pack_03", 1460, 862, 0);       // pillar room, behind the pillars
            Put("Filtration_Pack_03", 1800, 690, 270);   // east hall

            var waves = Object.FindObjectsByType<EnemyWave>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var waveA = waves.FirstOrDefault(w => w.name == "Wave_A_ValvesClosed");
            var waveB = waves.FirstOrDefault(w => w.name == "Wave_B_PumpStopped");
            // Wave A (both valves shut): three cut off the way back — in the hub and the corridor down to the control room
            if (waveA != null)
            {
                var keep = new[] { "Filtration_Pack_04", "Gallery_Pack_04", "Reservoir_Enemy_02" };
                waveA.enemies = keep.Where(all.ContainsKey).Select(k => all[k].gameObject).ToArray();
                waveA.GetComponent<EnemyPack>()?.SetMembers(waveA.enemies.Select(e => e.GetComponent<EnemyAI>()).ToArray());
                EditorUtility.SetDirty(waveA); if (waveA.GetComponent<EnemyPack>() != null) EditorUtility.SetDirty(waveA.GetComponent<EnemyPack>());
                // every way back from either valve runs through the hub → north corridor (alerts only reach 22 m, so they wait there)
                Put("Filtration_Pack_04", 1080, 455, 180); Put("Gallery_Pack_04", 1112, 600, 200); Put("Reservoir_Enemy_02", 1102, 790, 0);
            }
            // Wave B (pump stopped): five come at the hub from every branch
            Put("Gallery_Pack_05", 760, 692, 90); Put("Wave_Enemy_01", 930, 512, 90); Put("Wave_Enemy_02", 1195, 365, 270);
            Put("Wave_Enemy_03", 1380, 700, 270); Put("Wave_Enemy_04", 1250, 700, 270);
            if (waveB != null) log.AppendLine("wave B: " + string.Join(", ", waveB.enemies.Where(e => e != null).Select(e => e.name)));

            // packs: one sighting alerts the right neighbours
            var packs = Object.FindObjectsByType<EnemyPack>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(p => p.GetComponent<EnemyWave>() == null).ToDictionary(p => p.name);
            void Pack(string pack, params string[] members)
            {
                if (!packs.TryGetValue(pack, out var p)) { log.AppendLine("missing pack " + pack); return; }
                p.SetMembers(members.Where(all.ContainsKey).Select(m => all[m]).ToArray()); EditorUtility.SetDirty(p);
            }
            Pack("Pack_FloodedGallery", "Filtration_Pack_01", "Filtration_Pack_02");
            Pack("Pack_Filtration", "Corridor_Pack_02", "Gallery_Pack_01");
            Pack("Pack_Reservoir", "Corridor_Pack_03", "Filtration_Pack_03");
            log.AppendLine("wave A: " + (waveA != null ? string.Join(", ", waveA.enemies.Select(e => e.name)) : "-"));
        }

        // ----------------------------------------------------------------- scares

        static AudioClip Clip(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>(path.Contains("/") ? path : "Assets/_Game/Audio/" + path + ".wav");

        static void B2Scares(ValveController[] valves)
        {
            var scares = gameplay.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "SC_Scares") ?? gameplay;
            var all = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include, FindObjectsSortMode.None).ToDictionary(e => e.name);
            void MoveRoot(Transform t, Vector3 to) { foreach (Transform c in t) c.position += to - t.position; t.position = to; }

            // 괴물 갑툭튀 곳: top-right corridor, it comes down the corridor at you
            var charge = Object.FindObjectsByType<ScareEvent>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(s => s.id == "b2_charge");
            if (charge != null)
            {
                float up = charge.transform.position.y - B2Y;
                MoveRoot(charge.transform, B2W(1585, 215, up));
                charge.figureFrom = B2W(1745, 215, 0); charge.figureTo = B2W(1455, 215, 0);
                charge.lights = new Light[0];
                if (charge.TryGetComponent(out BoxCollider bc)) { bc.size = new Vector3(1.2f, 3f, 2.4f); bc.center = Vector3.zero; }
                EditorUtility.SetDirty(charge); log.AppendLine("b2_charge → " + charge.transform.position.ToString("F1"));
            }
            // heavy splash in the pillar room
            var pool = scares.GetComponentsInChildren<JumpScare>(true).FirstOrDefault(j => j.name == "SC_Scare_b2_pool");
            if (pool != null)
            {
                float up = pool.transform.position.y - B2Y;
                MoveRoot(pool.transform, B2W(1452, 752, up));
                if (pool.TryGetComponent(out BoxCollider bc)) { bc.size = new Vector3(3.4f, 3f, 1.2f); bc.center = Vector3.zero; }
                var audio = pool.transform.Find("Audio"); if (audio != null) audio.position = B2W(1455, 860, .6f);
                var splash = pool.transform.Find("Splash"); if (splash != null) splash.position = B2W(1455, 860, .2f);
                pool.lights = new Light[0]; EditorUtility.SetDirty(pool);
            }
            // pipe burst: west arm (the southern way to valve 1)
            var burst = gameplay.GetComponentsInChildren<JumpScare>(true).FirstOrDefault(j => j.name == "FB_Scare_b2_stair");
            if (burst != null)
            {
                float up = burst.transform.position.y - B2Y;
                MoveRoot(burst.transform, B2W(880, 692, up));
                if (burst.TryGetComponent(out BoxCollider bc)) { bc.size = new Vector3(1.2f, 3f, 3.0f); bc.center = Vector3.zero; }
                var spray = burst.transform.Find("Spray"); if (spray != null) { spray.position = B2W(850, 672, 3.3f); spray.rotation = Quaternion.LookRotation(Vector3.down + Vector3.back * .3f); }
                burst.lights = new Light[0]; EditorUtility.SetDirty(burst);
            }

            // valve 1: one more resident comes out from behind the pillar when the valve is shut
            foreach (var o in scares.GetComponentsInChildren<ValveAmbush>(true).Select(a => a.gameObject).ToArray()) Object.DestroyImmediate(o);
            foreach (var o in scares.GetComponentsInChildren<SoundScareSequence>(true).Select(a => a.gameObject).ToArray()) Object.DestroyImmediate(o);
            var pillar = B2W(B2V2Pillars[0].x, B2V2Pillars[0].y);
            var amb = new GameObject("SC_Valve1Pillar").AddComponent<ValveAmbush>(); amb.transform.SetParent(scares, false);
            amb.transform.position = pillar;
            amb.valve = valves[0];
            var away = pillar - valves[0].transform.position; away.y = 0; away.Normalize();
            var hide = new GameObject("HideSpot").transform; hide.SetParent(amb.transform, false);
            hide.position = new Vector3(pillar.x, B2Y, pillar.z) + away * (B2V2Pillars[0].size * .5f + .55f);
            amb.hideSpot = hide;
            if (all.TryGetValue("Reservoir_Pack_02", out var lurker))
            {
                amb.enemy = lurker;
                lurker.transform.SetPositionAndRotation(hide.position, Quaternion.LookRotation(-away));
                EditorUtility.SetDirty(lurker.transform);
                var director = Object.FindAnyObjectByType<AmbushDirector>(FindObjectsInactive.Include);
                if (director != null) { director.ambushes = director.ambushes.Where(a => a.enemy != lurker.gameObject).ToArray(); EditorUtility.SetDirty(director); }
            }
            if (charge != null && charge.source != null)
            {
                var src = Object.Instantiate(charge.source.gameObject, amb.transform); src.name = "Audio";
                var a = src.GetComponent<AudioSource>(); a.Stop(); a.playOnAwake = false; amb.source = a;
                amb.sting = charge.sting;
            }
            amb.creak = Clip("sfx_pipe_groan");
            amb.shriek = Clip("Assets/_Game/Sound/괴물 등장 소리 후보 1(비명 소리).mp3");
            EditorUtility.SetDirty(amb);
            log.AppendLine($"valve 1 ambush: {(amb.enemy ? amb.enemy.name : "-")} behind pillar at {hide.position:F1}");

            // 급수 제어실 → 지하 3층: sound-only scares once the pump is stopped
            var template = burst != null ? burst.source : null;
            SoundScareSequence Seq(string name, Vector3 pos, Vector3 size, Light[] lights, params SoundScareSequence.Cue[] cues)
            {
                var go = new GameObject(name); go.transform.SetParent(scares, false); go.transform.position = pos;
                go.AddComponent<BoxCollider>().size = size;
                var s = go.AddComponent<SoundScareSequence>();
                s.id = name.Replace("SC_", "").ToLowerInvariant(); s.mission = mission; s.requiredStage = MissionStage.Escape;
                s.template = template; s.lights = lights.Where(l => l != null).ToArray(); s.cues = cues;
                EditorUtility.SetDirty(s);
                return s;
            }
            SoundScareSequence.Cue C(string clip, float t, Vector3 off, float vol, float pitch = 1f, float flicker = 0f) =>
                new SoundScareSequence.Cue { clip = Clip(clip), delay = t, offset = off, volume = vol, pitch = pitch, flicker = flicker };
            Light Lt(string id) => named.TryGetValue(id, out var l) ? l : null;
            var scream = "Assets/_Game/Sound/괴물 등장 소리 후보 1(비명 소리).mp3";
            Seq("SC_Sound_EscapeNorth", B2W(1102, 905, 1.5f), new Vector3(3.2f, 3f, 1.5f), new[] { Lt("B2_North"), Lt("B2_Hub") },
                C("sfx_pipe_impact", 0f, new Vector3(0, 2.5f, 9), 1f, 1f, .9f),
                C("step_water_0", 1.3f, new Vector3(-.4f, 0, -5), .85f), C("step_water_2", 1.6f, new Vector3(.3f, 0, -4.4f), .9f),
                C("step_water_4", 1.88f, new Vector3(-.2f, 0, -3.8f), .95f), C("step_water_1", 2.14f, new Vector3(.2f, 0, -3.3f), 1f),
                C("enemy_alert_1", 2.5f, new Vector3(-2.5f, 1.6f, -4.5f), .9f, .9f),
                C(scream, 4.6f, new Vector3(-14, 1, 7), .85f, .92f));
            Seq("SC_Sound_StairTop", B2W(1095, 430, 1.5f), new Vector3(3.6f, 3f, 1.5f), new[] { Lt("B2_HubN"), Lt("B2_Stair") },
                C("sfx_gate_slam", 0f, new Vector3(0, 1, -13), 1f, .9f, 1.1f),
                C("enemy_idle_2", 1.3f, new Vector3(.45f, 1.6f, -1.2f), .6f, .82f),
                C("sfx_lights_zap", 2.7f, new Vector3(0, 3, 1.5f), .8f, 1f, .7f),
                C("enemy_attack_0", 3.4f, new Vector3(.5f, -2.5f, 9), .7f, .85f));
            log.AppendLine("sound scares: escape north, stair top");
        }

        // ----------------------------------------------------------------- signs

        static void B2Signs()
        {
            var signs = root.Find("Signs");
            void Hang(string name, Vector3 pos, float yaw)
            {
                var t = signs != null ? signs.Find(name) : null;
                if (t == null) { log.AppendLine("missing sign " + name); return; }
                t.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
                foreach (var r in t.GetComponentsInChildren<Transform>(true).Where(c => c.name == "Hanger").ToArray()) Object.DestroyImmediate(r.gameObject);
                float top = pos.y + .25f, ceil = B2Y + B2H;
                if (ceil - top > .05f)
                    foreach (float dx in new[] { -.5f, .5f })
                    {
                        var rod = GameObject.CreatePrimitive(PrimitiveType.Cube); rod.name = "Hanger"; Object.DestroyImmediate(rod.GetComponent<Collider>());
                        rod.transform.SetParent(t, false);
                        rod.transform.position = t.TransformPoint(new Vector3(dx, 0, .0f)) + Vector3.up * ((top + ceil) * .5f - pos.y);
                        rod.transform.rotation = t.rotation; rod.transform.localScale = new Vector3(.02f, (ceil - top) / t.lossyScale.y, .02f);
                        rod.GetComponent<Renderer>().sharedMaterial = mats["steel"];
                    }
                EditorUtility.SetDirty(t);
            }
            // 표지판 (sketch 1050–1145 × 620–660): the existing 밸브 1 ← / → 밸브 2 boards, side by side, hung over the hub, read coming up from the control room
            Hang("Sign_V1", B2W(1095, 640, 2.55f) + Vector3.left * .76f, 0);
            Hang("Sign_V2", B2W(1095, 640, 2.55f) + Vector3.right * .76f, 0);
            Hang("Sign_ToB3", B2W(1095, 330, 2.6f), 0);
            Hang("Sign_Control", B2W(1180, 1160, 2.9f), 0);
            log.AppendLine("signs hung: V1/V2 at hub, ToB3 at the stair, Control at the entry");
        }

        // ----------------------------------------------------------------- audio

        static void B2Audio()
        {
            void Move(string name, Vector3 p) { var t = gameplay.Find("Amb_" + name); if (t != null) { t.position = p; EditorUtility.SetDirty(t); } else log.AppendLine("missing Amb_" + name); }
            var pump = Object.FindAnyObjectByType<MainPumpController>(FindObjectsInactive.Include);
            if (pump != null) Move("B2_Pump", pump.transform.position + Vector3.up * 1.2f);
            Move("B2_Hum", B2W(1107, 1047, 3f));
            Move("B2_Pipes", B2W(1095, 580, 3f));
            Move("B2_Pool", B2W(1455, 830, 1f));
            foreach (var n in new[] { "Amb_B2_WestWater", "Amb_B2_EastWater", "Amb_B2_Valve1Drips" }) { var o = gameplay.Find(n); if (o != null) Object.DestroyImmediate(o.gameObject); }
            Loop("B2_WestWater", B2W(560, 700, .6f), "amb_corridor_drops", .6f, 14);
            Loop("B2_EastWater", B2W(1600, 520, .6f), "amb_corridor_drops", .6f, 14);
            Loop("B2_Valve1Drips", B2W(330, 620, 2.8f), "amb_water_drops", .7f, 10);
            var reverb = Object.FindAnyObjectByType<AudioReverbZone>(FindObjectsInactive.Include);
            if (reverb != null) { reverb.transform.position = B2W(1100, 640, 0); EditorUtility.SetDirty(reverb); }
        }

        // ----------------------------------------------------------------- checks / shots

        static string B2Reachability()
        {
            var sb = new StringBuilder("reachability:");
            var start = B2W(1180, 1320, .05f);
            var targets = new (string, Vector3)[]
            {
                ("control", B2W(1107, 1047)), ("hub", B2W(1095, 640)), ("valve1", B2W(300, 600)), ("valve1 via south", B2W(600, 870)),
                ("valve2", B2W(1760, 395)), ("valve2 via hall", B2W(1705, 500)), ("charge spot", B2W(1600, 215)), ("pillar room", B2W(1450, 860)),
                ("B3 start", Ground(b3, 955, 1280)),
            };
            if (!NavMesh.SamplePosition(start, out var s, 1.5f, NavMesh.AllAreas)) return "reachability: start off navmesh";
            foreach (var (n, p) in targets)
            {
                bool onMesh = NavMesh.SamplePosition(p, out var h, 1.5f, NavMesh.AllAreas);
                var path = new NavMeshPath();
                bool ok = onMesh && NavMesh.CalculatePath(s.position, h.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
                float len = 0; for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                sb.Append($" {n}={(ok ? "ok " + len.ToString("F0") + "m" : onMesh ? "PARTIAL/" + path.status : "OFFMESH")}");
            }
            return sb.ToString();
        }

        /// <summary>Plan view of B2 + eye-level views of the new layout → Screenshots/B2.</summary>
        public static string B2Shots()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            DefineFloorsForShots();
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "B2"));
            Directory.CreateDirectory(dir);
            var detail = GameObject.Find("LevelGeometry/DT_Detail");
            var ceilings = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(r => r.name.Contains("_ceil") || r.name.Contains("StairCeiling") || r.name == "Strip" || (detail != null && r.transform.IsChildOf(detail.transform))).ToList();
            var hidden = ceilings.Where(r => r.enabled).ToList(); foreach (var r in hidden) r.enabled = false;
            var a = B2W(240, 175); var b = B2W(1850, 1340);
            var mid = new Vector3((a.x + b.x) * .5f, B2Y + B2H + .1f, (a.z + b.z) * .5f);
            try { PlanShot(mid, Mathf.Max(Mathf.Abs(b.x - a.x) * 9f / 16f, Mathf.Abs(b.z - a.z)) * .5f + 1f, Path.Combine(dir, "plan_B2.png")); }
            finally { foreach (var r in hidden) r.enabled = true; }
            (string n, Vector3 eye, Vector3 look)[] views =
            {
                ("01_entry", B2W(1180, 1330, 1.6f), B2W(1150, 1000, 1.3f)),
                ("02_control", B2W(1200, 1140, 1.6f), B2W(1000, 1050, 1.0f)),
                ("03_hub_sign", B2W(1102, 900, 1.6f), B2W(1095, 640, 2.3f)),
                ("04_hub_stair", B2W(1095, 700, 1.6f), B2W(1095, 300, .5f)),
                ("05_west_upper", B2W(1000, 512, 1.6f), B2W(620, 420, 1.0f)),
                ("06_valve1_room", B2W(430, 480, 1.6f), B2W(290, 640, 1.0f)),
                ("07_valve1_from_valve", B2W(300, 600, 1.6f), B2W(470, 680, 1.0f)),
                ("08_west_lower", B2W(420, 860, 1.6f), B2W(785, 870, 1.0f)),
                ("09_east_upper", B2W(1180, 360, 1.6f), B2W(1500, 420, 1.0f)),
                ("10_charge_corner", B2W(1490, 400, 1.6f), B2W(1500, 190, 1.4f)),
                ("11_charge_corridor", B2W(1470, 215, 1.6f), B2W(1760, 215, 1.2f)),
                ("12_valve2_room", B2W(1620, 360, 1.6f), B2W(1835, 395, 1.2f)),
                ("13_east_hall", B2W(1705, 470, 1.6f), B2W(1700, 745, 1.0f)),
                ("14_pillar_room", B2W(1180, 698, 1.6f), B2W(1500, 820, .8f)),
            };
            var sb = new StringBuilder();
            foreach (var v in views) { ReviewCamera.Shot(v.eye, v.look, Path.Combine(dir, v.n + ".png"), true, 80f); sb.Append(v.n + " "); }
            return sb.ToString();
        }
    }
}
#endif
