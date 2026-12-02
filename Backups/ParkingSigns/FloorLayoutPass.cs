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
    /// STEP 21 — rebuilds Level_Reservoir_Final as three stacked floors traced from the designer's sketches
    /// (지하1층.png / 지하2층.png / 지하3층.png): B1 apartment basement with incident sites 1–4, B2 water-supply
    /// control room with the valve 1 / valve 2 mazes, B3 pillar hall with the keypad exit.
    /// Sketch pixels map to metres at <see cref="S"/>; rooms are axis-aligned rectangles in sketch pixels,
    /// rasterised to a 0.5 m grid, walls generated on the grid boundary.
    /// Old rooms / dressing are deactivated (not deleted) and the scene file is backed up first.
    /// Gameplay objects (player, valves, pump, exit door, triggers, checkpoints, pickups, enemies, horror events)
    /// are kept — same save IDs — and moved.
    /// </summary>
    public static class FloorLayoutPass
    {
        const float S = .04f;          // metres per sketch pixel
        const float Cell = .5f;        // grid
        const float T = .4f;           // wall thickness
        const float Slab = .4f;
        const float Rise = .2f, Run = .45f;
        const string RootName = "STEP21_FloorLayout", GameplayName = "STEP21_Gameplay";
        const string Out = "Assets/_Game/FloorLayout";
        const string NavPath = "Assets/_Game/Navigation/ReservoirNavMesh_Final.asset";
        public const float B1Y = 0f, B2Y = -6f, B3Y = -13.6f;
        const float B1H = 3.4f, B2H = 3.6f, B3H = 6f;

        // ----------------------------------------------------------------- sketch data (pixel rects x0,x1,y0,y1)

        static readonly (string name, float x0, float x1, float y0, float y1)[] B1Rects =
        {
            ("Start", 443, 597, 1228, 1470),          // 시작 — 아파트 지하, 단수 신고 & 실종 신고
            ("Alley", 497, 545, 1130, 1228),          // 골목 정도의 좁음
            ("PillarWest", 497, 780, 1075, 1130),
            ("PillarRoom", 645, 780, 1012, 1130),     // 기둥, 물 떨어지는 소리 천장
            ("NorthA", 687, 740, 860, 1012),
            ("WestA", 580, 740, 860, 912),
            ("Incident1", 423, 580, 785, 950),        // 사건 1 — 물 소리, 목마름 안내
            ("NorthB", 490, 542, 680, 785),
            ("EastB", 490, 735, 680, 730),            // 천장 공포 요소
            ("Incident2", 735, 895, 625, 785),        // 사건 2 — 손전등
            ("EastC", 895, 1005, 668, 718),
            ("NorthC", 955, 1005, 565, 668),          // 괴물 두 마리 대기
            ("Incident3", 955, 1162, 425, 565),       // 사건 3 — 박카스 안내
            ("Link", 1030, 1085, 362, 425),
            ("LongCorridor", 1030, 1515, 285, 362),   // 지하 2층 가는 길 (1245–1325)
            ("Reservoir", 1515, 1765, 108, 362),      // 임시 저류실 — 사건 4
        };
        static readonly (string name, float x0, float x1, float y0, float y1)[] B2Rects =
        {
            ("Start", 978, 1105, 1100, 1430),         // B2 시작 — 괴물 약 배치
            ("Connector", 985, 1085, 1000, 1100),
            ("ControlRoom", 870, 1140, 830, 1000),    // 급수 제어실
            ("StairHall", 930, 1020, 665, 830),       // B3 계단
            ("L1", 565, 870, 885, 950), ("L2", 420, 565, 880, 950), ("L3", 420, 470, 950, 1078),
            ("L4", 265, 470, 1030, 1078), ("L5", 265, 330, 1078, 1140),
            ("Valve1Room", 220, 400, 1140, 1255),     // 밸브 1
            ("L6", 400, 560, 1165, 1225), ("L7", 515, 560, 1095, 1225), ("LC", 515, 630, 1095, 1145),
            ("Nook", 630, 820, 1045, 1125), ("LB", 630, 978, 1125, 1200),
            ("R1", 1140, 1300, 880, 945), ("R2", 1225, 1290, 670, 945), ("R3", 1225, 1460, 665, 805),
            ("ArchWest", 1340, 1435, 520, 665), ("ArchTop", 1340, 1690, 520, 580), ("ArchEast", 1610, 1700, 520, 615),
            ("Valve2Room", 1565, 1785, 610, 800),     // 밸브 2
            ("R4Down", 1665, 1735, 800, 935), ("R5", 1600, 1810, 935, 1140), ("R6", 1465, 1600, 1005, 1140),
            ("RB", 1095, 1465, 1080, 1180),
            ("PillarPool", 1280, 1545, 1180, 1325),   // 바닥이 물, 기둥
        };
        static readonly (string name, float x0, float x1, float y0, float y1)[] B3Rects =
        {
            ("Hall", 765, 1145, 230, 1310),           // 큰 통로 — 기둥 10개
            ("NicheWest1", 668, 765, 370, 520), ("NicheWest2", 645, 765, 815, 1000),
            ("NicheEast1", 1145, 1235, 355, 500), ("NicheEast2", 1145, 1255, 840, 1015),
            ("Exit", 893, 1017, -135, 52),            // 비상 출입구 뒤 통로
        };
        static readonly Vector2 B3ApseCentre = new Vector2(955, 230);
        const float B3ApseRadiusPx = 190;

        // ----------------------------------------------------------------- state

        sealed class Floor
        {
            public string name; public float y, h; public Vector2 anchor; public Vector3 origin;
            public (string name, float x0, float x1, float y0, float y1)[] rects;
            public Func<Vector3, bool> extra;     // extra floor cells (apse)
            public Func<Vector3, bool> noWall;    // suppress grid walls (apse)
            public readonly List<Rect> open = new List<Rect>(); // stair footprints (world xz)
            public Transform root;
            public Material wall, floor, ceiling;
            public Vector3 W(float px, float py, float up = 0) => new Vector3(origin.x + (px - anchor.x) * S, y + up, origin.z + (anchor.y - py) * S);
            public Vector3 Centre(string room, float up = 0)
            {
                var r = rects.First(q => q.name == room);
                return W((r.x0 + r.x1) * .5f, (r.y0 + r.y1) * .5f, up);
            }
        }
        struct Box { public Vector3 c, s; public Quaternion r; public string mat; public bool collide; public Transform parent; public string name; }

        static readonly List<Box> boxes = new List<Box>();
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static readonly StringBuilder log = new StringBuilder();
        static Floor b1, b2, b3;
        static Transform root, gameplay;
        static TMP_FontAsset font;
        static Material emissiveWhite, emissiveRed, emissiveGreen, waterMat, particleWater;
        static MissionManager mission; static StorySubtitles subtitles; static CombatHUD hud;

        [MenuItem("Reservoir/STEP 21/Apply Floor Layout (B1-B3)")]
        public static void Menu() => EditorUtility.DisplayDialog("Reservoir STEP 21", Apply(), "OK");

        [MenuItem("Reservoir/STEP 21/Capture Layout Shots")]
        public static void ShotsMenu() => EditorUtility.DisplayDialog("Reservoir STEP 21", Shots(), "OK");

        public static string Apply()
        {
            boxes.Clear(); log.Clear(); mats.Clear();
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath)
                EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var scene = SceneManager.GetActiveScene();
            if (scene.GetRootGameObjects().Any(g => g.name == GameplayName) || GameObject.Find(RootName) != null)
                return "STEP 21 already applied (" + RootName + " exists). Restore the backup in Backups/FloorLayout to re-run.";
            Backup(scene.path);
            Folder(Out); Folder(Out + "/Meshes");

            mission = Object.FindAnyObjectByType<MissionManager>();
            subtitles = Object.FindAnyObjectByType<StorySubtitles>(FindObjectsInactive.Include);
            hud = Object.FindAnyObjectByType<CombatHUD>(FindObjectsInactive.Include);
            font = Object.FindObjectsByType<TextMeshPro>(FindObjectsInactive.Include).Select(t => t.font).FirstOrDefault(f => f != null);
            Materials();

            var geometry = GameObject.Find("LevelGeometry");
            root = new GameObject(RootName).transform; root.SetParent(geometry.transform, false);
            gameplay = new GameObject(GameplayName).transform;

            DefineFloors();
            foreach (var f in new[] { b1, b2, b3 }) BuildFloor(f);
            BuildApse();
            BuildStair("Stair_B1_B2", b1, b2, StairB1, B1Y, B2Y, b1.wall);
            BuildStair("Stair_B2_B3", b2, b3, StairB2, B2Y, B3Y, b3.wall);
            BuildPillars();
            FlushMeshes();

            HideOldLevel(geometry.transform);
            Lighting(); Atmosphere();
            Gameplay();
            Story();
            Audio();
            Signs();

            // NavMesh
            var nav = geometry.GetComponent<NavMeshSurface>();
            nav.BuildNavMesh();
            if (nav.navMeshData == null) throw new InvalidOperationException("NavMesh bake failed.");
            if (AssetDatabase.LoadAssetAtPath<Object>(NavPath) != null) AssetDatabase.DeleteAsset(NavPath);
            AssetDatabase.CreateAsset(nav.navMeshData, NavPath);
            EditorUtility.SetDirty(nav);
            log.AppendLine(Reachability());

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        // ----------------------------------------------------------------- floors

        static Rect StairB1, StairB2;

        static void DefineFloors()
        {
            b1 = new Floor { name = "B1", y = B1Y, h = B1H, anchor = new Vector2(520, 1470), origin = Vector3.zero, rects = B1Rects };
            b1.wall = M("wallB1"); b1.floor = M("floorB1"); b1.ceiling = M("ceil");
            // B1 → B2 stair: opening in the long corridor's north wall, px 1245–1325 at py 285, heading north.
            var a = b1.W(1245, 285); var c = b1.W(1325, 285);
            float sx0 = Snap(a.x), sx1 = Snap(c.x), sz0 = Snap(a.z);
            int steps1 = Mathf.RoundToInt((B1Y - B2Y) / Rise);
            StairB1 = Rect.MinMaxRect(sx0, sz0, sx1, sz0 + steps1 * Run);
            b1.open.Add(StairB1);

            // B2: start corridor's south edge (px 1041, 1430) meets the stair foot.
            b2 = new Floor { name = "B2", y = B2Y, h = B2H, anchor = new Vector2(1041.5f, 1430), rects = B2Rects };
            b2.origin = new Vector3(Snap(StairB1.center.x), 0, StairB1.yMax);
            b2.wall = M("wallB2"); b2.floor = M("floorB2"); b2.ceiling = M("ceil");
            b2.open.Add(StairB1);
            var d = b2.W(930, 665); var e = b2.W(1020, 665);
            int steps2 = Mathf.RoundToInt((B2Y - B3Y) / Rise);
            StairB2 = Rect.MinMaxRect(Snap(d.x), Snap(d.z), Snap(e.x), Snap(d.z) + steps2 * Run);
            b2.open.Add(StairB2);

            b3 = new Floor { name = "B3", y = B3Y, h = B3H, anchor = new Vector2(955, 1310), rects = B3Rects };
            b3.origin = new Vector3(Snap(StairB2.center.x), 0, StairB2.yMax);
            b3.wall = M("wallB3"); b3.floor = M("floorB3"); b3.ceiling = M("ceil");
            b3.open.Add(StairB2);
            var apse = b3.W(B3ApseCentre.x, B3ApseCentre.y); float r = B3ApseRadiusPx * S;
            b3.extra = p => p.z > apse.z && new Vector2(p.x - apse.x, p.z - apse.z).magnitude <= r + .26f;
            b3.noWall = p => p.z > apse.z + .01f && p.z < apse.z + r + 1f && Mathf.Abs(p.x - apse.x) > 2.3f;
            log.AppendLine($"B1→B2 stair {StairB1}  B2→B3 stair {StairB2}");
        }

        static float Snap(float v) => Mathf.Round(v / Cell) * Cell;

        static void BuildFloor(Floor f)
        {
            f.root = new GameObject(f.name).transform; f.root.SetParent(root, false);
            var worldRects = f.rects.Select(q =>
            {
                var a = f.W(q.x0, q.y1); var b = f.W(q.x1, q.y0);
                return Rect.MinMaxRect(a.x, a.z, b.x, b.z);
            }).ToList();
            var all = worldRects.Concat(f.open).ToList();
            if (f == b3) { var ap = f.W(B3ApseCentre.x, B3ApseCentre.y); float r = B3ApseRadiusPx * S; all.Add(Rect.MinMaxRect(ap.x - r, ap.z, ap.x + r, ap.z + r)); }
            float minX = Mathf.Floor(all.Min(q => q.xMin) / Cell) * Cell - Cell * 2, minZ = Mathf.Floor(all.Min(q => q.yMin) / Cell) * Cell - Cell * 2;
            int nx = Mathf.CeilToInt((all.Max(q => q.xMax) - minX) / Cell) + 4, nz = Mathf.CeilToInt((all.Max(q => q.yMax) - minZ) / Cell) + 4;
            var g = new int[nx, nz]; // 0 solid, 1 floor, 2 open (stair)
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    var p = new Vector3(minX + (i + .5f) * Cell, f.y, minZ + (j + .5f) * Cell);
                    var xz = new Vector2(p.x, p.z);
                    if (f.open.Any(o => o.Contains(xz))) g[i, j] = 2;
                    else if (worldRects.Any(o => o.Contains(xz)) || (f.extra != null && f.extra(p))) g[i, j] = 1;
                }
            bool F(int i, int j) => i >= 0 && j >= 0 && i < nx && j < nz && g[i, j] == 1;
            bool E(int i, int j) => i < 0 || j < 0 || i >= nx || j >= nz || g[i, j] == 0;
            float X(int i) => minX + i * Cell; float Z(int j) => minZ + j * Cell;
            float wy0 = f.y - Slab, wy1 = f.y + f.h + .3f;
            int walls = 0;
            // north/south edges (runs along x)
            for (int dir = -1; dir <= 1; dir += 2)
                for (int j = 0; j < nz; j++)
                {
                    int start = -1;
                    for (int i = 0; i <= nx; i++)
                    {
                        bool e = i < nx && F(i, j) && E(i, j + dir) && !(f.noWall != null && f.noWall(new Vector3(X(i) + Cell * .5f, f.y, Z(j) + Cell * .5f)));
                        if (e && start < 0) start = i;
                        if (!e && start >= 0)
                        {
                            int end = i - 1;
                            float x0 = X(start), x1 = X(end + 1);
                            if (!F(start - 1, j) && !F(start - 1, j + dir)) x0 -= T;
                            if (!F(end + 1, j) && !F(end + 1, j + dir)) x1 += T;
                            float z = dir > 0 ? Z(j + 1) + T * .5f : Z(j) - T * .5f;
                            Add(f.root, "Wall", new Vector3((x0 + x1) * .5f, (wy0 + wy1) * .5f, z), new Vector3(x1 - x0, wy1 - wy0, T), f.name + "_wall");
                            walls++; start = -1;
                        }
                    }
                }
            // east/west edges (runs along z)
            for (int dir = -1; dir <= 1; dir += 2)
                for (int i = 0; i < nx; i++)
                {
                    int start = -1;
                    for (int j = 0; j <= nz; j++)
                    {
                        bool e = j < nz && F(i, j) && E(i + dir, j) && !(f.noWall != null && f.noWall(new Vector3(X(i) + Cell * .5f, f.y, Z(j) + Cell * .5f)));
                        if (e && start < 0) start = j;
                        if (!e && start >= 0)
                        {
                            int end = j - 1;
                            float z0 = Z(start), z1 = Z(end + 1);
                            if (!F(i, start - 1) && !F(i + dir, start - 1)) z0 -= T;
                            if (!F(i, end + 1) && !F(i + dir, end + 1)) z1 += T;
                            float x = dir > 0 ? X(i + 1) + T * .5f : X(i) - T * .5f;
                            Add(f.root, "Wall", new Vector3(x, (wy0 + wy1) * .5f, (z0 + z1) * .5f), new Vector3(T, wy1 - wy0, z1 - z0), f.name + "_wall");
                            walls++; start = -1;
                        }
                    }
                }
            // floor + ceiling slabs: greedy rectangles over floor cells
            var used = new bool[nx, nz]; int slabs = 0;
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    if (!F(i, j) || used[i, j]) continue;
                    int w = 1; while (F(i + w, j) && !used[i + w, j]) w++;
                    int h = 1;
                    while (true)
                    {
                        bool ok = true;
                        for (int k = 0; k < w && ok; k++) ok = F(i + k, j + h) && !used[i + k, j + h];
                        if (!ok) break; h++;
                    }
                    for (int a = 0; a < w; a++) for (int b = 0; b < h; b++) used[i + a, j + b] = true;
                    float cx = X(i) + w * Cell * .5f, cz = Z(j) + h * Cell * .5f;
                    Add(f.root, "Floor", new Vector3(cx, f.y - Slab * .5f, cz), new Vector3(w * Cell, Slab, h * Cell), f.name + "_floor");
                    Add(f.root, "Ceiling", new Vector3(cx, f.y + f.h + .15f, cz), new Vector3(w * Cell, .3f, h * Cell), f.name + "_ceil");
                    slabs++;
                }
            log.AppendLine($"{f.name}: grid {nx}x{nz}, floor cells {g.Cast<int>().Count(v => v == 1)}, walls {walls}, slabs {slabs}, y {f.y}");
        }

        static void BuildApse()
        {
            var c = b3.W(B3ApseCentre.x, B3ApseCentre.y); float r = B3ApseRadiusPx * S + T * .5f;
            int n = 24; float wy0 = b3.y - Slab, wy1 = b3.y + b3.h + .3f;
            for (int k = 0; k < n; k++)
            {
                float a0 = Mathf.PI * k / n, a1 = Mathf.PI * (k + 1) / n, am = (a0 + a1) * .5f;
                var p = new Vector3(c.x + Mathf.Cos(am) * r, (wy0 + wy1) * .5f, c.z + Mathf.Sin(am) * r);
                if (Mathf.Abs(p.x - c.x) < 2.6f) continue; // exit door opening
                float len = 2 * r * Mathf.Sin((a1 - a0) * .5f) + .12f;
                var rot = Quaternion.Euler(0, -am * Mathf.Rad2Deg + 90, 0);
                AddRot(b3.root, "ApseWall", p, new Vector3(len, wy1 - wy0, T), rot, "B3_wall");
            }
            // short walls closing the apse onto the 5 m exit opening
            foreach (float side in new[] { -1f, 1f })
            {
                float zIn = c.z + Mathf.Sqrt(r * r - 2.6f * 2.6f) - .6f;
                Add(b3.root, "ExitReturn", new Vector3(c.x + side * (2.5f + T * .5f), (wy0 + wy1) * .5f, (zIn + c.z + r) * .5f), new Vector3(T, wy1 - wy0, c.z + r - zIn + .4f), "B3_wall");
            }
        }

        static void BuildStair(string name, Floor top, Floor bottom, Rect fp, float yTop, float yBottom, Material wall)
        {
            var t = new GameObject(name).transform; t.SetParent(root, false);
            int steps = Mathf.RoundToInt((yTop - yBottom) / Rise);
            for (int i = 0; i < steps; i++)
            {
                float z0 = fp.yMin + i * Run, z1 = z0 + Run, topY = yTop - (i + 1) * Rise, baseY = yBottom - Slab;
                Add(t, "Step", new Vector3(fp.center.x, (topY + baseY) * .5f, (z0 + z1) * .5f), new Vector3(fp.width, topY - baseY, Run), "stair");
                Add(t, "StairCeiling", new Vector3(fp.center.x, topY + 3.25f + .15f, (z0 + z1) * .5f), new Vector3(fp.width, .3f, Run + .02f), "ceil");
            }
            float wy0 = yBottom - Slab, wy1 = yTop + top.h + .3f;
            foreach (float side in new[] { -1f, 1f })
                Add(t, "StairWall", new Vector3(side < 0 ? fp.xMin - T * .5f : fp.xMax + T * .5f, (wy0 + wy1) * .5f, fp.center.y), new Vector3(T, wy1 - wy0, fp.height + T * 2), name.Contains("B3") ? "B3_wall" : "B2_wall");
            // handrails (visual)
            foreach (float side in new[] { -1f, 1f })
            {
                var a = new Vector3(fp.center.x + side * (fp.width * .5f - .08f), yTop + .9f, fp.yMin);
                var b = new Vector3(a.x, yBottom + .9f, fp.yMax);
                var mid = (a + b) * .5f; var len = Vector3.Distance(a, b);
                AddRot(t, "Handrail", mid, new Vector3(.06f, .06f, len), Quaternion.LookRotation(b - a), "steel", false);
            }
        }

        static void BuildPillars()
        {
            // B1 pillar room + incident 2 room
            Pillar(b1, 715, 1065, .6f); Pillar(b1, 790, 668, .5f); Pillar(b1, 852, 740, .5f);
            // B2 valve 1 room, pillar pool
            Pillar(b2, 322, 1195, .6f); Pillar(b2, 1355, 1250, .8f); Pillar(b2, 1468, 1250, .8f);
            // B3 hall: 5 rows x 2
            foreach (float py in new[] { 345f, 520f, 690f, 880f, 1105f })
                foreach (float px in new[] { 870f, 1035f })
                    Pillar(b3, px, py, 1.6f);
        }

        static void Pillar(Floor f, float px, float py, float size)
        {
            var p = f.W(px, py);
            Add(f.root, "Pillar", new Vector3(p.x, f.y + f.h * .5f, p.z), new Vector3(size, f.h, size), f.name + "_pillar");
        }

        // ----------------------------------------------------------------- mesh building

        static void Add(Transform parent, string name, Vector3 c, Vector3 s, string mat, bool collide = true) =>
            boxes.Add(new Box { parent = parent, name = name, c = c, s = s, r = Quaternion.identity, mat = mat, collide = collide });
        static void AddRot(Transform parent, string name, Vector3 c, Vector3 s, Quaternion r, string mat, bool collide = true) =>
            boxes.Add(new Box { parent = parent, name = name, c = c, s = s, r = r, mat = mat, collide = collide });

        static void FlushMeshes()
        {
            int meshes = 0, colliders = 0;
            foreach (var group in boxes.GroupBy(b => (b.parent, b.mat)))
            {
                var parent = group.Key.parent;
                var go = new GameObject("Mesh_" + group.Key.mat); go.transform.SetParent(parent, false);
                var mesh = BuildMesh(group.ToList());
                mesh.name = parent.name + "_" + group.Key.mat;
                string path = $"{Out}/Meshes/{parent.name}_{group.Key.mat}.asset";
                if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(mesh, path);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = MatFor(group.Key.mat);
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
                meshes++;
                var cols = new GameObject("Colliders_" + group.Key.mat).transform; cols.SetParent(parent, false);
                foreach (var b in group.Where(b => b.collide))
                {
                    var c = new GameObject(b.name).transform; c.SetParent(cols, false);
                    c.SetPositionAndRotation(b.c, b.r);
                    c.gameObject.AddComponent<BoxCollider>().size = b.s;
                    c.gameObject.isStatic = true;
                    colliders++;
                }
            }
            log.AppendLine($"meshes {meshes}, colliders {colliders}");
        }

        static Mesh BuildMesh(List<Box> list)
        {
            const float tile = 2.5f;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tg = new List<Vector4>(); var tri = new List<int>();
            foreach (var b in list)
            {
                void Face(Vector3 normal, Vector3 u, Vector3 w)
                {
                    int i0 = v.Count;
                    var wn = b.r * normal; var wu = b.r * Vector3.Scale(u, b.s); var ww = b.r * Vector3.Scale(w, b.s);
                    var c = b.c + b.r * Vector3.Scale(normal * .5f, b.s);
                    Vector3[] cs = { c - wu * .5f - ww * .5f, c + wu * .5f - ww * .5f, c + wu * .5f + ww * .5f, c - wu * .5f + ww * .5f };
                    var an = new Vector3(Mathf.Abs(wn.x), Mathf.Abs(wn.y), Mathf.Abs(wn.z));
                    foreach (var p in cs)
                    {
                        v.Add(p); n.Add(wn);
                        Vector2 q = an.y >= an.x && an.y >= an.z ? new Vector2(p.x, p.z) : an.x >= an.z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
                        uv.Add(q / tile);
                        var tu = wu.normalized; tg.Add(new Vector4(tu.x, tu.y, tu.z, 1));
                    }
                    tri.AddRange(new[] { i0, i0 + 1, i0 + 2, i0, i0 + 2, i0 + 3 });
                }
                Face(Vector3.right, Vector3.back, Vector3.up);
                Face(Vector3.left, Vector3.forward, Vector3.up);
                Face(Vector3.up, Vector3.right, Vector3.back);
                Face(Vector3.down, Vector3.right, Vector3.forward);
                Face(Vector3.forward, Vector3.right, Vector3.up);
                Face(Vector3.back, Vector3.left, Vector3.up);
            }
            var mesh = new Mesh { indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTangents(tg); mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            Unwrapping.GenerateSecondaryUVSet(mesh);
            return mesh;
        }

        // ----------------------------------------------------------------- materials

        static Material M(string key) => MatFor(key);

        static void Materials()
        {
            Material L(string p) => AssetDatabase.LoadAssetAtPath<Material>(p);
            var basement = L("Assets/_Game/Realistic/Materials/M_Room_BasementWall.mat") ?? L("Assets/_Game/ArtPass/Materials/M_Concrete_Dirty.mat");
            var control = L("Assets/_Game/Realistic/Materials/M_Room_ControlWall.mat") ?? basement;
            var damp = L("Assets/_Game/ArtPass/Materials/M_Concrete_Damp.mat") ?? basement;
            var wet = L("Assets/_Game/Realistic/Materials/M_Room_ReservoirFloor.mat") ?? L("Assets/_Game/ArtPass/Materials/M_Floor_Wet.mat");
            var dirty = L("Assets/_Game/ArtPass/Materials/M_Concrete_Dirty.mat") ?? basement;
            var steel = L("Assets/_Game/Realistic/Materials/M_Room_SteelPlate.mat") ?? L("Assets/_Game/ArtPass/Materials/M_Metal_Painted.mat");
            mats["wallB1"] = basement; mats["floorB1"] = dirty; mats["ceil"] = dirty;
            mats["wallB2"] = control; mats["floorB2"] = wet;
            mats["wallB3"] = damp; mats["floorB3"] = wet;
            mats["stair"] = steel; mats["steel"] = steel;
            mats["pillar"] = damp;
            waterMat = L("Assets/_Game/ArtPass/Materials/M_Water_Dirty.mat") ?? L("Assets/_Game/Materials/PollutedWater.mat");
            emissiveWhite = Emissive("M_FL_LampWhite", new Color(.85f, .92f, 1f), 2.2f);
            emissiveRed = Emissive("M_FL_LampRed", new Color(1f, .18f, .1f), 3f);
            emissiveGreen = Emissive("M_FL_Screen", new Color(.25f, 1f, .45f), 1.6f);
            var ps = AssetDatabase.LoadAssetAtPath<Material>(Out + "/M_FL_WaterDrops.mat");
            if (ps == null)
            {
                ps = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "M_FL_WaterDrops" };
                ps.SetColor("_BaseColor", new Color(.42f, .5f, .38f, .8f));
                AssetDatabase.CreateAsset(ps, Out + "/M_FL_WaterDrops.mat");
            }
            particleWater = ps;
        }

        static Material MatFor(string key)
        {
            if (mats.TryGetValue(key, out var m)) return m;
            if (key.EndsWith("_wall")) return mats["wall" + key.Substring(0, 2)];
            if (key.EndsWith("_floor")) return mats["floor" + key.Substring(0, 2)];
            if (key.EndsWith("_ceil")) return mats["ceil"];
            if (key.EndsWith("_pillar")) return mats["pillar"];
            return mats["wallB1"];
        }

        static Material Emissive(string name, Color c, float power)
        {
            string p = Out + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            m.SetColor("_BaseColor", c * .6f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * power);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            AssetDatabase.CreateAsset(m, p);
            return m;
        }

        // ----------------------------------------------------------------- hide old level

        static void HideOldLevel(Transform geometry)
        {
            int hidden = 0;
            var keepNames = new HashSet<string> { RootName };
            // pull gameplay objects out before their rooms are switched off
            foreach (var v in Object.FindObjectsByType<ValveController>(FindObjectsInactive.Include)) v.transform.SetParent(gameplay, true);
            foreach (var p in Object.FindObjectsByType<MainPumpController>(FindObjectsInactive.Include)) p.transform.SetParent(gameplay, true);
            foreach (var z in Object.FindObjectsByType<MissionZoneTrigger>(FindObjectsInactive.Include)) z.transform.SetParent(gameplay, true);
            var door = Object.FindAnyObjectByType<EscapeDoor>(FindObjectsInactive.Include);
            if (door != null)
            {
                var exit = new GameObject("ExitAssembly").transform; exit.SetParent(gameplay, false);
                var corridor = door.transform.parent;
                foreach (Transform c in corridor.Cast<Transform>().ToArray())
                    if (c.position.z > 80f && (c.name.StartsWith("Steel") || c.name.StartsWith("Emergency") || c.name.StartsWith("Exit") || c.name.StartsWith("Escape")))
                        c.SetParent(exit, true);
            }
            foreach (Transform c in geometry.Cast<Transform>().ToArray())
                if (!keepNames.Contains(c.name) && c.gameObject.activeSelf) { c.gameObject.SetActive(false); hidden++; }
            string[] roots = { "RealisticProps", "RealisticProps2", "STEP15_Claustrophobia", "ApartmentSignage", "KoreanFacilityDressing", "ReflectionProbes" };
            foreach (var g in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                bool off = roots.Contains(g.name) || g.name.StartsWith("poppy_playtime") || g.name.StartsWith("UW_") || g.name.StartsWith("pressure_gauge");
                if (off && g.activeSelf) { g.SetActive(false); hidden++; }
            }
            var art = GameObject.Find("ArtPass");
            if (art != null)
                foreach (Transform c in art.transform)
                    if (c.name.EndsWith("_Art") && c.gameObject.activeSelf) { c.gameObject.SetActive(false); hidden++; }
            log.AppendLine("hidden old roots: " + hidden);
        }

        // ----------------------------------------------------------------- lights

        static readonly List<Light> b1Lights = new List<Light>(), b2Lights = new List<Light>(), b3Lights = new List<Light>(), stairLights = new List<Light>();
        static readonly Dictionary<string, Light> named = new Dictionary<string, Light>();

        static Light Lamp(Floor f, string id, float px, float py, Color color, float intensity, float range, bool flicker = false, bool shadows = false, Material strip = null)
        {
            var p = f.W(px, py, f.h - .12f);
            var t = new GameObject("Lamp_" + id).transform; t.SetParent(f.root, false); t.position = p;
            var housing = GameObject.CreatePrimitive(PrimitiveType.Cube); housing.name = "Strip";
            Object.DestroyImmediate(housing.GetComponent<Collider>());
            housing.transform.SetParent(t, false); housing.transform.localScale = new Vector3(1.1f, .06f, .18f);
            housing.GetComponent<MeshRenderer>().sharedMaterial = strip ?? emissiveWhite;
            var lg = new GameObject("Light"); lg.transform.SetParent(t, false); lg.transform.localPosition = Vector3.down * .25f;
            var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = color; l.intensity = intensity * 3.4f; l.range = range * 1.6f;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            if (flicker) { var fl = lg.AddComponent<LightFlicker>(); fl.emissive = new[] { housing.GetComponent<Renderer>() }; }
            (f == b1 ? b1Lights : f == b2 ? b2Lights : b3Lights).Add(l);
            named[id] = l;
            return l;
        }

        // Overall brightness: lift the near-black ambient and thin the fog so rooms read without the flashlight.
        const float ExposureLift = .8f;
        static void Atmosphere()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.13f, .145f, .155f);
            RenderSettings.ambientEquatorColor = new Color(.075f, .085f, .09f);
            RenderSettings.ambientGroundColor = new Color(.035f, .038f, .04f);
            RenderSettings.fogDensity = .024f;

            // Exposure: one global volume above every other, +ExposureLift stops over the brightest existing setting.
            var volumes = Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(v => v.isGlobal && v.sharedProfile != null).ToArray();
            float baseExp = 0, prio = 0;
            foreach (var v in volumes)
            {
                prio = Mathf.Max(prio, v.priority);
                if (v.sharedProfile.TryGet<UnityEngine.Rendering.Universal.ColorAdjustments>(out var ca) && ca.postExposure.overrideState)
                    baseExp = Mathf.Max(baseExp, ca.postExposure.value);
            }
            string path = Out + "/STEP21_Brightness.asset";
            if (AssetDatabase.LoadAssetAtPath<Object>(path) != null) AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var adj = profile.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(false);
            adj.postExposure.Override(baseExp + ExposureLift);
            adj.name = "ColorAdjustments"; AssetDatabase.AddObjectToAsset(adj, profile);
            var go = new GameObject("STEP21_Brightness"); go.transform.SetParent(gameplay, false);
            var vol = go.AddComponent<UnityEngine.Rendering.Volume>(); vol.isGlobal = true; vol.priority = prio + 10; vol.sharedProfile = profile;
            log.AppendLine($"atmosphere: ambient trilight raised, fog .024, exposure {baseExp:0.00} → {baseExp + ExposureLift:0.00} (priority {vol.priority})");
        }

        static void Lighting()
        {
            var cool = new Color(.62f, .76f, 1f); var warm = new Color(1f, .78f, .55f); var teal = new Color(.35f, .85f, .8f); var sick = new Color(.6f, .85f, .55f);
            // B1 — sparse, cool, flickering
            Lamp(b1, "B1_Start1", 520, 1420, warm, 4.2f, 10, false, true); Lamp(b1, "B1_Start2", 520, 1290, cool, 3.2f, 9, true);
            Lamp(b1, "B1_Alley", 521, 1170, cool, 1.8f, 6, true);
            Lamp(b1, "B1_Pillar", 712, 1100, cool, 3f, 9);
            Lamp(b1, "B1_NorthA", 713, 940, cool, 1.6f, 6, true);
            Lamp(b1, "B1_Inc1", 500, 870, cool, 3.2f, 9, false, true);
            Lamp(b1, "B1_NorthB", 516, 740, cool, 1.4f, 5.5f, true);
            Lamp(b1, "B1_EastB1", 580, 705, cool, 1.8f, 6); Lamp(b1, "B1_EastB2", 680, 705, cool, 1.8f, 6, true);
            Lamp(b1, "B1_Inc2", 815, 700, warm, 2.6f, 8, true, true);
            Lamp(b1, "B1_EastC", 950, 693, cool, .7f, 5);
            Lamp(b1, "B1_NorthC", 980, 610, new Color(1f, .3f, .2f), .9f, 5, true, false, emissiveRed);
            Lamp(b1, "B1_Inc3", 1060, 495, cool, 1.7f, 8, true, true);
            Lamp(b1, "B1_Long1", 1150, 323, cool, 1.0f, 6, true); Lamp(b1, "B1_Long2", 1285, 323, cool, 1.2f, 6); Lamp(b1, "B1_Long3", 1420, 323, cool, .8f, 6, true);
            Lamp(b1, "B1_Res1", 1580, 200, sick, 1.6f, 9, true, true); Lamp(b1, "B1_Res2", 1700, 300, sick, 1.2f, 8, true);
            // B2 — teal facility light, red near valves
            Lamp(b2, "B2_Start1", 1041, 1380, teal, 1.4f, 7); Lamp(b2, "B2_Start2", 1041, 1180, teal, 1.4f, 7, true);
            Lamp(b2, "B2_Ctrl1", 940, 900, warm, 2.6f, 10, false, true); Lamp(b2, "B2_Ctrl2", 1080, 900, warm, 2.6f, 10);
            Lamp(b2, "B2_Stair", 975, 720, cool, 1.2f, 7);
            Lamp(b2, "B2_L1", 720, 917, teal, 1.0f, 6, true); Lamp(b2, "B2_L2", 470, 915, teal, 1.0f, 6);
            Lamp(b2, "B2_L4", 340, 1054, teal, .8f, 5, true);
            Lamp(b2, "B2_V1", 300, 1200, new Color(1f, .3f, .2f), 1.8f, 8, true, true, emissiveRed);
            Lamp(b2, "B2_LB", 800, 1162, teal, 1.0f, 6, true); Lamp(b2, "B2_Nook", 700, 1085, teal, .7f, 5);
            Lamp(b2, "B2_R1", 1220, 912, teal, 1.0f, 6); Lamp(b2, "B2_R3", 1340, 735, teal, 1.0f, 7, true);
            Lamp(b2, "B2_Arch", 1520, 550, teal, .8f, 6, true);
            Lamp(b2, "B2_V2", 1700, 700, new Color(1f, .3f, .2f), 1.8f, 8, true, true, emissiveRed);
            Lamp(b2, "B2_R5", 1700, 1040, teal, 1.0f, 7); Lamp(b2, "B2_RB", 1280, 1130, teal, 1.0f, 7, true);
            Lamp(b2, "B2_Pool", 1410, 1250, teal, 1.4f, 8, true, true);
            // B3 — tall hall, few strong down-lights, red at the apse
            foreach (float py in new[] { 1220f, 990f, 790f, 600f, 430f })
                Lamp(b3, "B3_Hall_" + py, 955, py, sick, 3.2f, 13, py == 790f || py == 430f, py == 990f || py == 600f);
            Lamp(b3, "B3_NW1", 720, 445, sick, .9f, 6, true); Lamp(b3, "B3_NW2", 705, 905, sick, .9f, 6);
            Lamp(b3, "B3_NE1", 1190, 430, sick, .9f, 6); Lamp(b3, "B3_NE2", 1200, 925, sick, .9f, 6, true);
            Lamp(b3, "B3_Apse", 955, 150, new Color(1f, .25f, .18f), 2.6f, 11, true, true, emissiveRed);
            Lamp(b3, "B3_Exit", 955, -60, cool, 1.6f, 8);
            // stair lights
            foreach (var (fp, yTop, yBot, id) in new[] { (StairB1, B1Y, B2Y, "S1"), (StairB2, B2Y, B3Y, "S2") })
                for (int k = 0; k < 2; k++)
                {
                    float frac = .3f + .45f * k;
                    var p = new Vector3(fp.center.x, Mathf.Lerp(yTop, yBot, frac) + 3f, Mathf.Lerp(fp.yMin, fp.yMax, frac));
                    var lg = new GameObject("StairLight_" + id + k); lg.transform.SetParent(root, false); lg.transform.position = p;
                    var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = cool; l.intensity = 3.8f; l.range = 11f;
                    if (k == 1) lg.AddComponent<LightFlicker>();
                    stairLights.Add(l);
                }
            log.AppendLine($"lights B1 {b1Lights.Count}, B2 {b2Lights.Count}, B3 {b3Lights.Count}, stairs {stairLights.Count}");
        }

        // ----------------------------------------------------------------- gameplay

        static Vector3 Ground(Floor f, float px, float py) => f.W(px, py, .05f);

        static void Gameplay()
        {
            // player + checkpoints
            var player = Object.FindAnyObjectByType<PlayerHealth>().transform;
            var spawn = Ground(b1, 520, 1420);
            var cc = player.GetComponent<CharacterController>(); cc.enabled = false;
            player.SetPositionAndRotation(spawn + Vector3.up * .03f, Quaternion.identity); cc.enabled = true;
            var torch = player.GetComponent<PlayerFlashlight>();
            if (torch != null)
            {
                torch.owned = false;
                torch.intensity = 12f; torch.range = 30f; torch.beamAngle = 70f; torch.hotSpotAngle = 34f;
                EditorUtility.SetDirty(torch);
            }
            var points = Object.FindObjectsByType<FinalCheckpoint>(FindObjectsInactive.Include).ToDictionary(c => c.name);
            void Checkpoint(string name, Floor f, float px, float py, float yaw)
            {
                if (!points.TryGetValue(name, out var c)) { log.AppendLine("missing checkpoint " + name); return; }
                var p = Ground(b1 == f ? b1 : f, px, py);
                c.transform.position = p + Vector3.up * 1.25f; c.spawn = p; c.yaw = yaw;
                c.GetComponent<BoxCollider>().size = new Vector3(3, 2.5f, 1.5f);
                EditorUtility.SetDirty(c);
            }
            Checkpoint("Checkpoint_Entrance", b1, 520, 1420, 0);
            Checkpoint("Checkpoint_ControlRoom", b2, 1005, 975, 0);
            Checkpoint("Checkpoint_ExitApproach", b2, 975, 790, 0);

            // mission zones (all on the forced path)
            foreach (var z in Object.FindObjectsByType<MissionZoneTrigger>(FindObjectsInactive.Include))
            {
                var so = new SerializedObject(z); var stage = (MissionStage)so.FindProperty("requiredStage").enumValueIndex;
                var box = z.GetComponent<BoxCollider>();
                switch (stage)
                {
                    case MissionStage.Investigate: z.transform.position = b1.Centre("Incident3", 1.5f); box.size = new Vector3(7, 3, 4.5f); break;
                    case MissionStage.CrossReservoir: z.transform.position = b2.W(1041, 1390, 1.5f); box.size = new Vector3(5, 3, 1.5f); break;
                    case MissionStage.FindControlRoom: z.transform.position = b2.Centre("ControlRoom", 1.5f); box.size = new Vector3(10, 3, 5.5f); break;
                }
                box.center = Vector3.zero;
                EditorUtility.SetDirty(z);
            }

            // valves: west wall of valve-1 room, east wall of valve-2 room (+z of the valve faces the wall)
            var valves = Object.FindObjectsByType<ValveController>(FindObjectsInactive.Include).OrderBy(v => v.name).ToArray();
            if (valves.Length == 2)
            {
                var w = b2.W(220, 1180); valves[0].transform.SetPositionAndRotation(new Vector3(Snap(w.x) + .8f, B2Y + 1.4f, w.z), Quaternion.Euler(0, -90, 0));
                var e = b2.W(1785, 740); valves[1].transform.SetPositionAndRotation(new Vector3(Snap(e.x) - .8f, B2Y + 1.4f, e.z), Quaternion.Euler(0, 90, 0));
                foreach (var v in valves) EditorUtility.SetDirty(v.transform);
                log.AppendLine($"valves {valves[0].name} {valves[0].transform.position:F1}, {valves[1].name} {valves[1].transform.position:F1}");
            }
            // pump in the control room (east half, facing the entrance)
            var pump = Object.FindAnyObjectByType<MainPumpController>(FindObjectsInactive.Include);
            if (pump != null)
            {
                pump.transform.SetPositionAndRotation(b2.W(1085, 865, 0), Quaternion.identity);
                var so = new SerializedObject(pump);
                var lights = so.FindProperty("controlLights"); lights.arraySize = 2;
                lights.GetArrayElementAtIndex(0).objectReferenceValue = named["B2_Ctrl1"];
                lights.GetArrayElementAtIndex(1).objectReferenceValue = named["B2_Ctrl2"];
                so.ApplyModifiedPropertiesWithoutUndo();
                var rs = pump.GetComponentsInChildren<Renderer>(); if (rs.Length > 0) { var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds); log.AppendLine("pump bounds " + bb); }
            }

            // exit door: old door plane at z=84 (x=0) → apse top of B3
            var exit = GameObject.Find(GameplayName + "/ExitAssembly");
            if (exit != null)
            {
                var c = b3.W(B3ApseCentre.x, B3ApseCentre.y); float r = B3ApseRadiusPx * S;
                var target = new Vector3(c.x, B3Y, c.z + r + .3f);
                var delta = target - new Vector3(0, 0, 84f);
                foreach (Transform t in exit.transform) t.position += delta;
                // lintel above the 3 m door up to the 6 m ceiling (door slides up behind it)
                var lintel = GameObject.CreatePrimitive(PrimitiveType.Cube); lintel.name = "ExitLintel";
                lintel.transform.SetParent(b3.root, false);
                lintel.transform.position = new Vector3(c.x, B3Y + 3.2f + (B3H - 3.2f) * .5f + .15f, target.z - .45f);
                lintel.transform.localScale = new Vector3(5.2f, B3H - 3.2f + .3f, .3f);
                lintel.GetComponent<Renderer>().sharedMaterial = mats["steel"];
                // end wall behind escape trigger is the B3 Exit rect's north wall.
                log.AppendLine("exit door → " + target.ToString("F1"));
            }

            Pickups();
            Enemies();
            Corpse();
            Water();
            HorrorEvents();
        }

        static void Pickups()
        {
            var items = Object.FindObjectsByType<RecoveryPickup>(FindObjectsInactive.Include).OrderBy(p => p.name).ToList();
            var bottles = items.Where(p => p.ItemType == RecoveryItemType.WaterBottle).ToList();
            var bacchus = items.Where(p => p.ItemType != RecoveryItemType.WaterBottle).ToList();
            (Floor f, float x, float y)[] waterSpots = { (b1, 455, 820), (b1, 560, 1300), (b2, 900, 975), (b2, 1600, 640), (b2, 700, 1180), (b3, 700, 450), (b3, 850, 160) };
            (Floor f, float x, float y)[] bksSpots = { (b1, 1130, 450), (b1, 1540, 135), (b2, 370, 1240), (b2, 1520, 1300), (b2, 1780, 1110), (b3, 1215, 900) };
            int i = 0; foreach (var p in bottles) { var s = waterSpots[Math.Min(i++, waterSpots.Length - 1)]; p.transform.position = Ground(s.f, s.x, s.y) - Vector3.up * .05f; EditorUtility.SetDirty(p.transform); }
            i = 0; foreach (var p in bacchus) { var s = bksSpots[Math.Min(i++, bksSpots.Length - 1)]; p.transform.position = Ground(s.f, s.x, s.y) - Vector3.up * .05f; EditorUtility.SetDirty(p.transform); }
            log.AppendLine($"pickups water {bottles.Count}, bacchus {bacchus.Count}");

            // flashlight (incident 2)
            var torch = GameObject.CreatePrimitive(PrimitiveType.Cylinder); torch.name = "FlashlightPickup";
            torch.transform.SetParent(gameplay, false);
            torch.transform.position = Ground(b1, 848, 765) + Vector3.up * .06f;
            torch.transform.rotation = Quaternion.Euler(90, 35, 0); torch.transform.localScale = new Vector3(.07f, .13f, .07f);
            torch.GetComponent<Renderer>().sharedMaterial = mats["steel"];
            var lens = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.DestroyImmediate(lens.GetComponent<Collider>());
            lens.transform.SetParent(torch.transform, false); lens.transform.localPosition = new Vector3(0, 1f, 0); lens.transform.localScale = new Vector3(1.35f, .08f, 1.35f);
            lens.GetComponent<Renderer>().sharedMaterial = emissiveWhite;
            Object.DestroyImmediate(torch.GetComponent<Collider>());
            var col = torch.AddComponent<BoxCollider>(); col.size = new Vector3(4, 4, 4);
            torch.AddComponent<FlashlightPickup>();
            var id = torch.AddComponent<StableSaveId>(); id.Assign("step21_flashlight");
            var glow = new GameObject("Glow").AddComponent<Light>(); glow.transform.SetParent(torch.transform, false);
            glow.transform.position = torch.transform.position + Vector3.up * .3f; glow.type = LightType.Point; glow.range = 2.2f; glow.intensity = 1.2f; glow.color = new Color(1f, .9f, .7f);
        }

        static void Enemies()
        {
            var all = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include).OrderBy(e => e.name).ToList();
            var waves = Object.FindObjectsByType<EnemyWave>(FindObjectsInactive.Include).OrderBy(w => w.name).ToArray();
            var waveA = waves.FirstOrDefault(w => w.requiredStage <= MissionStage.StopPump);
            var waveB = waves.FirstOrDefault(w => w.requiredStage >= MissionStage.Escape);
            var inWave = new HashSet<GameObject>(waves.SelectMany(w => w.enemies).Where(e => e != null));
            var free = all.Where(e => !inWave.Contains(e.gameObject)).Select(e => e.gameObject).ToList();
            var aMembers = waveA != null ? waveA.enemies.Where(e => e != null).ToList() : new List<GameObject>();
            var bMembers = waveB != null ? waveB.enemies.Where(e => e != null).ToList() : new List<GameObject>();
            log.AppendLine($"enemies {all.Count}: free {free.Count}, waveA {aMembers.Count}, waveB {bMembers.Count}");

            void Put(GameObject e, Floor f, float px, float py, float yaw)
            {
                e.transform.SetPositionAndRotation(f.W(px, py, .05f), Quaternion.Euler(0, yaw, 0));
                EditorUtility.SetDirty(e.transform);
            }
            // free residents: B1 3, B2 6, rest to B3 pillar zones
            (Floor f, float x, float y, float yaw)[] freeSpots =
            {
                (b1, 968, 600, 180), (b1, 990, 640, 200),          // 괴물 두 마리 대기
                (b1, 1730, 160, 225),                               // 저류실, 시체 옆
                (b2, 1010, 1160, 180), (b2, 1075, 1230, 160),       // B2 시작 — 괴물 약 배치
                (b2, 300, 1052, 90), (b2, 470, 1195, 270),          // 밸브 1 쪽
                (b2, 1400, 720, 270), (b2, 1720, 1020, 0),          // 밸브 2 쪽
            };
            var b3Zone = new List<GameObject>();
            for (int i = 0; i < free.Count; i++)
            {
                if (i < freeSpots.Length) { var s = freeSpots[i]; Put(free[i], s.f, s.x, s.y, s.yaw); free[i].SetActive(true); }
                else b3Zone.Add(free[i]);
            }
            // Wave A (valves closed): around the control room
            (float x, float y)[] aSpots = { (700, 915), (1220, 912), (1035, 1050), (800, 1165) };
            for (int i = 0; i < aMembers.Count; i++) { var s = aSpots[i % aSpots.Length]; Put(aMembers[i], b2, s.x + (i / aSpots.Length) * 30, s.y, 0); }
            // Wave B (pump stopped): first five chase in B2, the rest step out from the B3 pillars
            (float x, float y)[] bSpots = { (1041, 1300), (660, 1165), (1400, 1130), (470, 915), (1300, 730) };
            for (int i = 0; i < bMembers.Count; i++)
            {
                if (i < bSpots.Length) Put(bMembers[i], b2, bSpots[i].x, bSpots[i].y, 0);
                else b3Zone.Add(bMembers[i]);
            }
            if (waveB != null)
            {
                waveB.enemies = bMembers.Take(bSpots.Length).ToArray();
                waveB.GetComponent<EnemyPack>()?.SetMembers(waveB.enemies.Select(e => e.GetComponent<EnemyAI>()).ToArray());
                EditorUtility.SetDirty(waveB); if (waveB.GetComponent<EnemyPack>() != null) EditorUtility.SetDirty(waveB.GetComponent<EnemyPack>());
            }
            // B3: "기둥들 괴물 약 순으로 계속 나타남" — behind each pillar row, released as the player walks up the hall
            (float x, float y)[] pillarHides = { (1035, 1060), (870, 840), (1035, 840), (870, 650), (1035, 480), (870, 480), (870, 300), (1035, 300) };
            float[] zoneRows = { 1230, 1000, 800, 620 };
            var zones = new List<ZoneEnemyWave>();
            for (int z = 0; z < zoneRows.Length; z++)
            {
                var go = new GameObject("B3_PillarWave_" + (z + 1)); go.transform.SetParent(gameplay, false);
                go.transform.position = b3.W(955, zoneRows[z], 1.5f);
                var box = go.AddComponent<BoxCollider>(); box.size = new Vector3(15, 3, 2);
                zones.Add(go.AddComponent<ZoneEnemyWave>());
            }
            var members = new List<GameObject>[zones.Count]; for (int z = 0; z < zones.Count; z++) members[z] = new List<GameObject>();
            for (int i = 0; i < b3Zone.Count; i++)
            {
                var s = pillarHides[i % pillarHides.Length];
                Put(b3Zone[i], b3, s.x + (i / pillarHides.Length) * 40, s.y - 40, 180);
                int z = Mathf.Min(zones.Count - 1, i * zones.Count / Mathf.Max(1, b3Zone.Count));
                members[z].Add(b3Zone[i]);
            }
            for (int z = 0; z < zones.Count; z++) { zones[z].enemies = members[z].ToArray(); EditorUtility.SetDirty(zones[z]); }
            log.AppendLine("B3 pillar waves: " + string.Join(", ", members.Select(m => m.Count)));

            // packs: regroup by floor/area so one sighting alerts the right neighbours
            var packs = Object.FindObjectsByType<EnemyPack>(FindObjectsInactive.Include).Where(p => p.GetComponent<EnemyWave>() == null).OrderBy(p => p.name).ToArray();
            AI[] Group(params int[] idx) => idx.Where(i => i < free.Count && i < freeSpots.Length).Select(i => new AI(free[i])).ToArray();
            var groups = new[] { Group(0, 1, 2), Group(3, 4), Group(5, 6), Group(7, 8) };
            for (int p = 0; p < packs.Length; p++)
            {
                var g = p < groups.Length ? groups[p] : new AI[0];
                packs[p].SetMembers(g.Select(a => a.ai).ToArray()); EditorUtility.SetDirty(packs[p]);
            }
        }
        readonly struct AI { public readonly EnemyAI ai; public AI(GameObject g) { ai = g.GetComponent<EnemyAI>(); } }

        static void Corpse()
        {
            var template = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include).OrderBy(e => e.name).FirstOrDefault();
            if (template == null) return;
            var body = Object.Instantiate(template.gameObject, gameplay);
            body.name = "Incident4_Corpse"; body.SetActive(true);
            for (int pass = 0; pass < 3; pass++)
                foreach (var c in body.GetComponentsInChildren<Component>(true).Reverse())
                {
                    if (c == null || c is Transform || c is Animator || c is Renderer || c is MeshFilter) continue;
                    bool behaviour = c is MonoBehaviour;
                    if (pass == 0 && !behaviour) continue;
                    if (behaviour || c is NavMeshAgent || c is Collider || c is Rigidbody || c is AudioSource || c is CharacterJoint || c is NavMeshObstacle) Object.DestroyImmediate(c);
                }
            body.transform.SetPositionAndRotation(b1.W(1712, 318, .02f), Quaternion.Euler(0, 200, 0));
            var pose = body.AddComponent<CorpsePose>();
            var ps = new GameObject("MouthWater").AddComponent<ParticleSystem>(); ps.transform.SetParent(body.transform, false);
            ps.transform.localPosition = new Vector3(0, .25f, .6f);
            var main = ps.main; main.startLifetime = .7f; main.startSpeed = .6f; main.startSize = .035f; main.gravityModifier = 1f; main.playOnAwake = false;
            main.startColor = new Color(.42f, .5f, .38f, .85f); main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 28;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 8; sh.radius = .02f;
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = particleWater;
            pose.mouthWater = ps;
            // puddle around the body
            var pud = GameObject.CreatePrimitive(PrimitiveType.Cylinder); pud.name = "Puddle"; Object.DestroyImmediate(pud.GetComponent<Collider>());
            pud.transform.SetParent(gameplay, false); pud.transform.position = b1.W(1712, 318, .012f); pud.transform.localScale = new Vector3(2.6f, .004f, 2.0f);
            pud.GetComponent<Renderer>().sharedMaterial = waterMat;
        }

        static void Water()
        {
            void Pool(string name, Floor f, float x0, float x1, float y0, float y1, float depth)
            {
                var a = f.W(x0, y1); var b = f.W(x1, y0);
                var c = new Vector3((a.x + b.x) * .5f, f.y, (a.z + b.z) * .5f); var size = new Vector3(Mathf.Abs(b.x - a.x), 0, Mathf.Abs(b.z - a.z));
                var surf = GameObject.CreatePrimitive(PrimitiveType.Cube); surf.name = name + "_Surface"; Object.DestroyImmediate(surf.GetComponent<Collider>());
                surf.transform.SetParent(gameplay, false); surf.transform.position = c + Vector3.up * depth; surf.transform.localScale = new Vector3(size.x, .02f, size.z);
                surf.GetComponent<Renderer>().sharedMaterial = waterMat;
                var zone = new GameObject(name); zone.transform.SetParent(gameplay, false); zone.transform.position = c + Vector3.up * .35f;
                zone.AddComponent<BoxCollider>().size = new Vector3(size.x, .7f, size.z);
                zone.AddComponent<WaterZone>();
            }
            // B2: "바닥이 물로, 기둥" — the pillar pool and the corridor to it
            Pool("Water_B2_PillarPool", b2, 1280, 1545, 1180, 1325, .16f);
            Pool("Water_B2_RB", b2, 1300, 1465, 1080, 1180, .12f);
            // B3 hatched niches
            Pool("Water_B3_NW1", b3, 668, 765, 370, 520, .12f); Pool("Water_B3_NW2", b3, 645, 765, 815, 1000, .12f);
            Pool("Water_B3_NE1", b3, 1145, 1235, 355, 500, .12f); Pool("Water_B3_NE2", b3, 1145, 1255, 840, 1015, .12f);
            // B1: water at incident 1 (sketch "물")
            Pool("Water_B1_Incident1", b1, 423, 500, 820, 935, .06f);
        }

        static void HorrorEvents()
        {
            foreach (var h in Object.FindObjectsByType<HorrorEventTrigger>(FindObjectsInactive.Include))
            {
                switch (h.name)
                {
                    case "Horror_A_BasementFlicker": // 천장에서 물이나 뭔가 떨어지거나 쿵 하는 큰 소리
                        h.transform.position = b1.W(632, 705, 1.5f);
                        if (h.TryGetComponent(out BoxCollider a)) { a.size = new Vector3(1.5f, 3, 2.2f); a.center = Vector3.zero; }
                        h.lights = new[] { named["B1_EastB1"], named["B1_EastB2"], named["B1_NorthB"] };
                        break;
                    case "Horror_B_PipeImpact": // fires when incident 3 is reached (stage → CrossReservoir)
                        h.transform.position = b1.W(1180, 300, 2.6f);
                        h.lights = new[] { named["B1_Long1"], named["B1_Inc3"] };
                        break;
                    case "Horror_E_CorridorLights": // 지하 2층 가는 길 — 공포 요소 + 사운드
                        h.transform.position = b1.W(1285, 300, 1.5f);
                        if (h.TryGetComponent(out BoxCollider e)) { e.size = new Vector3(3.2f, 3, 1.5f); e.center = Vector3.zero; }
                        h.lights = new[] { named["B1_Long2"], named["B1_Long3"] }.Concat(stairLights.Take(2)).ToArray();
                        break;
                    case "Horror_D_PumpStop":
                        h.lights = b2Lights.Where(l => l.name == "Light" && l.transform.parent.name.Contains("Ctrl")).ToArray();
                        break;
                }
                if (h.cue != null && h.cue.transform != h.transform && !h.cue.transform.IsChildOf(h.transform)) { h.cue.transform.SetParent(h.transform, false); h.cue.transform.localPosition = Vector3.zero; }
                EditorUtility.SetDirty(h);
            }
        }

        // ----------------------------------------------------------------- story

        static void Zone(string id, Floor f, float px, float py, Vector3 size, string hint, params string[] lines)
        {
            var go = new GameObject("Story_" + id); go.transform.SetParent(gameplay, false);
            go.transform.position = f.W(px, py, 1.5f);
            go.AddComponent<BoxCollider>().size = size;
            var z = go.AddComponent<StoryZone>(); z.id = id; z.subtitles = subtitles; z.hud = hud; z.lines = lines; z.hint = hint;
        }

        static void Story()
        {
            Zone("b1_start", b1, 520, 1260, new Vector3(5, 3, 2), null,
                "단수 신고에... 같은 동에서 실종 신고까지.", "관리실 말로는 지하 급수시설부터 보라고 했지.");
            Zone("b1_drip", b1, 712, 1090, new Vector3(5, 3, 3), null, "...천장에서 물 떨어지는 소리.");
            Zone("incident1", b1, 500, 870, new Vector3(5.5f, 3, 5), "목마름 게이지가 떨어지면 물병으로 보충하십시오 — [Tab] 아이템창",
                "여기저기 물 소리가 들리는데...", "왜 단수 문제로 신고가 된 거지?");
            Zone("incident2", b1, 815, 705, new Vector3(5.5f, 3, 5.5f), null,
                "물 위를 지나다니는 걸 봤다는 신고... 사람 같았다고 했지.", "실종된 사람들일까?", "근데 물 위에서 걷는 소리가 너무 빨랐다고... 사람 맞나?");
            Zone("incident3", b1, 1060, 495, new Vector3(7, 3, 4.5f), "박카스: 체력을 회복합니다 — [Tab] 아이템창",
                "뭔가 이상하다. 단수 문제는 이미 해결됐다.", "다만, 물 색이 오염된 것처럼 좋지 않다.", "사람들은 이걸 마신 건가?", "주민들은 왜 실종된 거지?");
            Zone("incident4", b1, 1640, 260, new Vector3(9, 3, 6), null,
                "사람인지 괴물인지 모르겠다.", "여긴 위험하다.", "시체 입에서 계속 물이 나온다...", "아무래도 물이 원인인 것 같다.");
            Zone("b2_arrive", b2, 1041, 1350, new Vector3(5, 3, 2), null, "지하 2층... 급수 제어실이 이 근처일 거야.");
            Zone("b3_arrive", b3, 955, 1250, new Vector3(14, 3, 2), null, "기둥 뒤에... 뭔가 있다.", "끝에 비상 출입구가 있을 거야.");
            Zone("b3_keypad", b3, 955, 120, new Vector3(9, 3, 3), null, "비밀번호 입력기... 출입구가 잠겨 있다.");
        }

        // ----------------------------------------------------------------- audio

        static void Loop(string name, Vector3 pos, string clip, float volume, float maxDistance, bool stopWithPump = false)
        {
            var c = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/" + clip + ".wav");
            if (c == null) { log.AppendLine("missing clip " + clip); return; }
            var go = new GameObject("Amb_" + name); go.transform.SetParent(gameplay, false); go.transform.position = pos;
            var src = go.AddComponent<AudioSource>(); src.spatialBlend = 1; src.loop = true; src.playOnAwake = false; src.volume = volume;
            src.rolloffMode = AudioRolloffMode.Linear; src.minDistance = 1.5f; src.maxDistance = maxDistance; src.dopplerLevel = 0;
            var cue = go.AddComponent<ArtAudioCue>(); cue.source = src; cue.clip = c; cue.loop = true; cue.stopWithPump = stopWithPump;
        }

        static void Audio()
        {
            Loop("B1_CeilingDrip", b1.W(780, 1067, 2.6f), "amb_water_drops", .9f, 10);
            Loop("B1_Incident1Water", b1.W(450, 880, .5f), "amb_corridor_drops", .7f, 12);
            Loop("B1_RoomTone", b1.W(1285, 323, 2.5f), "amb_ventilation", .35f, 18);
            Loop("B1_Reservoir", b1.W(1640, 240, 1f), "amb_pipe_flow", .55f, 14);
            Loop("B2_Pump", b2.W(1085, 865, 1.2f), "amb_pump_hum", .7f, 18, true);
            Loop("B2_Pipes", b2.W(1041, 1250, 3f), "amb_pipe_flow", .4f, 16);
            Loop("B2_Pool", b2.W(1410, 1250, 1f), "amb_water_drops", .6f, 12);
            Loop("B2_Hum", b2.W(1005, 915, 3f), "amb_electrical_hum", .35f, 10);
            foreach (var (px, py) in new[] { (700f, 445f), (705f, 905f), (1190f, 430f), (1200f, 925f) })
                Loop("B3_Niche", b3.W(px, py, 4f), "amb_water_drops", .7f, 11);
            Loop("B3_Hall", b3.W(955, 700, 4f), "amb_room_tone", .4f, 30);
            var reverb = Object.FindAnyObjectByType<AudioReverbZone>();
            if (reverb != null) { reverb.transform.position = b2.W(1041, 900, 0); reverb.minDistance = 60; reverb.maxDistance = 90; EditorUtility.SetDirty(reverb); }
        }

        // ----------------------------------------------------------------- signs

        static TextMeshPro Text(Transform parent, string name, string text, Vector3 pos, Quaternion rot, float size, Color color)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.SetPositionAndRotation(pos, rot);
            var t = go.AddComponent<TextMeshPro>(); t.text = text; t.fontSize = size; t.color = color; t.alignment = TextAlignmentOptions.Center;
            if (font != null) t.font = font;
            t.rectTransform.sizeDelta = new Vector2(4, 1.2f);
            return t;
        }

        static void Plate(Transform parent, string name, string text, Vector3 pos, float yaw, float w = 2.2f, float h = .55f, Material back = null)
        {
            var rot = Quaternion.Euler(0, yaw, 0);
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube); b.name = name + "_Plate"; Object.DestroyImmediate(b.GetComponent<Collider>());
            b.transform.SetParent(parent, false); b.transform.SetPositionAndRotation(pos, rot); b.transform.localScale = new Vector3(w, h, .04f);
            b.GetComponent<Renderer>().sharedMaterial = back ?? mats["steel"];
            var t = Text(parent, name, text, pos + rot * Vector3.back * .03f, rot, 2.2f, new Color(.92f, .94f, .9f));
            t.rectTransform.sizeDelta = new Vector2(w - .1f, h - .05f); t.enableAutoSizing = true; t.fontSizeMin = .5f; t.fontSizeMax = 3f;
        }

        static void Signs()
        {
            var signs = new GameObject("Signs").transform; signs.SetParent(root, false);
            // wall signs face the approaching player (yaw 0 plate faces -z → readable from the south)
            Plate(signs, "Sign_B1", "B1  지하 1층\n급수시설 →", b1.W(520, 1233, 2.4f) + Vector3.back * .03f, 0, 2.0f, .6f);
            Plate(signs, "Sign_Report", "단수 신고 접수 · 실종 신고 접수\n관리사무소", b1.W(597, 1350, 1.8f) + Vector3.left * .03f, 90, 1.8f, .5f);
            Plate(signs, "Sign_ToB2", "▼ B2  급수 제어실", b1.W(1285, 360, 2.9f), 180, 2.4f, .45f);
            Plate(signs, "Sign_Reservoir", "임시 저류실\n오염수 주의", b1.W(1515, 230, 2.2f) + Vector3.left * .03f, -90, 1.8f, .55f);
            Plate(signs, "Sign_Control", "급수 제어실\nWATER SUPPLY CONTROL", b2.W(1005, 1000, 2.9f) + Vector3.forward * .05f, 180, 3f, .6f);
            Plate(signs, "Sign_ToB3", "▼ B3", b2.W(975, 670, 2.6f), 0, 1.4f, .45f);
            Plate(signs, "Sign_V1", "← 밸브 1", b2.W(870, 917, 2.4f) + Vector3.right * .03f, -90, 1.4f, .4f);
            Plate(signs, "Sign_V2", "밸브 2 →", b2.W(1140, 912, 2.4f) + Vector3.left * .03f, 90, 1.4f, .4f);
            // B3 keypad beside the exit door (sketch: 비번입력)
            var c = b3.W(B3ApseCentre.x, B3ApseCentre.y); float r = B3ApseRadiusPx * S;
            var pad = GameObject.CreatePrimitive(PrimitiveType.Cube); pad.name = "Keypad"; pad.transform.SetParent(signs, false);
            pad.transform.position = new Vector3(c.x + 3.2f, B3Y + 1.45f, c.z + r - .9f); pad.transform.rotation = Quaternion.Euler(0, 20, 0);
            pad.transform.localScale = new Vector3(.36f, .5f, .08f); pad.GetComponent<Renderer>().sharedMaterial = mats["steel"];
            var screen = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(screen.GetComponent<Collider>());
            screen.transform.SetParent(pad.transform, false); screen.transform.localPosition = new Vector3(0, .25f, -.6f); screen.transform.localScale = new Vector3(.8f, .3f, .2f);
            screen.GetComponent<Renderer>().sharedMaterial = emissiveGreen;
            var t = Text(signs, "Keypad_Label", "비밀번호 입력\n_ _ _ _", pad.transform.position + pad.transform.rotation * new Vector3(0, .38f, -.06f), pad.transform.rotation, 1f, new Color(.4f, 1f, .5f));
            t.rectTransform.sizeDelta = new Vector2(.8f, .3f); t.enableAutoSizing = true; t.fontSizeMin = .2f; t.fontSizeMax = 1f;
        }

        // ----------------------------------------------------------------- checks / shots

        static string Reachability()
        {
            var sb = new StringBuilder("reachability:");
            var start = Ground(b1, 520, 1420);
            var targets = new (string, Vector3)[]
            {
                ("incident1", Ground(b1, 500, 870)), ("incident2", Ground(b1, 815, 705)), ("incident3", Ground(b1, 1060, 495)),
                ("incident4", Ground(b1, 1640, 240)), ("B2 start", Ground(b2, 1041, 1380)), ("control", Ground(b2, 1005, 915)),
                ("valve1", Ground(b2, 250, 1180)), ("valve2", Ground(b2, 1750, 740)), ("pillarPool", Ground(b2, 1410, 1300)),
                ("B3 start", Ground(b3, 955, 1280)), ("apse", Ground(b3, 955, 200)), ("exit", Ground(b3, 955, -40)),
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

        public static string Shots()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath)
                EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            DefineFloorsForShots();
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "FloorLayout"));
            Directory.CreateDirectory(dir);
            var sb = new StringBuilder();
            // plan views (ceilings hidden)
            var ceilings = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude).Where(r => r.name.Contains("_ceil") || r.name == "Mesh_ceil" || r.name.Contains("StairCeiling")).ToList();
            foreach (var r in ceilings) r.enabled = false;
            foreach (var f in new[] { b1, b2, b3 })
            {
                var pts = f.rects.SelectMany(q => new[] { f.W(q.x0, q.y0), f.W(q.x1, q.y1) }).ToList();
                var mid = new Vector3((pts.Min(p => p.x) + pts.Max(p => p.x)) * .5f, f.y, (pts.Min(p => p.z) + pts.Max(p => p.z)) * .5f);
                float span = Mathf.Max(pts.Max(p => p.x) - pts.Min(p => p.x), pts.Max(p => p.z) - pts.Min(p => p.z));
                PlanShot(new Vector3(mid.x, f.y + f.h + .1f, mid.z), span * .5f + 2f, Path.Combine(dir, "plan_" + f.name + ".png"));
                sb.AppendLine("plan " + f.name);
            }
            foreach (var r in ceilings) r.enabled = true;
            (string n, Vector3 eye, Vector3 look)[] views =
            {
                ("b1_start", Ground(b1, 520, 1460) + Vector3.up * 1.6f, Ground(b1, 520, 1200) + Vector3.up * 1.4f),
                ("b1_pillar", Ground(b1, 520, 1100) + Vector3.up * 1.6f, Ground(b1, 760, 1060) + Vector3.up * 1.4f),
                ("b1_incident1", Ground(b1, 560, 886) + Vector3.up * 1.6f, Ground(b1, 440, 850) + Vector3.up * 1.0f),
                ("b1_incident2", Ground(b1, 745, 705) + Vector3.up * 1.6f, Ground(b1, 860, 740) + Vector3.up * 1.0f),
                ("b1_incident3", Ground(b1, 980, 560) + Vector3.up * 1.6f, Ground(b1, 1100, 450) + Vector3.up * 1.2f),
                ("b1_stairs", Ground(b1, 1200, 330) + Vector3.up * 1.6f, Ground(b1, 1285, 200) + Vector3.down * 2f),
                ("b1_reservoir", Ground(b1, 1530, 340) + Vector3.up * 1.6f, Ground(b1, 1712, 318) + Vector3.up * .3f),
                ("b2_start", Ground(b2, 1041, 1420) + Vector3.up * 1.6f, Ground(b2, 1041, 1000) + Vector3.up * 1.4f),
                ("b2_control", Ground(b2, 1000, 995) + Vector3.up * 1.6f, Ground(b2, 1085, 865) + Vector3.up * 1.0f),
                ("b2_valve1", Ground(b2, 380, 1200) + Vector3.up * 1.6f, Ground(b2, 222, 1180) + Vector3.up * 1.4f),
                ("b2_valve2", Ground(b2, 1600, 760) + Vector3.up * 1.6f, Ground(b2, 1785, 740) + Vector3.up * 1.4f),
                ("b2_pool", Ground(b2, 1290, 1190) + Vector3.up * 1.6f, Ground(b2, 1500, 1300) + Vector3.up * .8f),
                ("b3_hall", Ground(b3, 955, 1300) + Vector3.up * 1.6f, Ground(b3, 955, 300) + Vector3.up * 2f),
                ("b3_apse", Ground(b3, 955, 400) + Vector3.up * 1.6f, Ground(b3, 1000, 100) + Vector3.up * 1.5f),
            };
            foreach (var v in views) { ReviewCamera.Shot(v.eye, v.look, Path.Combine(dir, v.n + ".png"), true, 80f); sb.Append(v.n + " "); }
            return sb.ToString();
        }

        static void PlanShot(Vector3 eye, float size, string path)
        {
            var go = new GameObject("PlanCamera") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = size; cam.nearClipPlane = .05f; cam.farClipPlane = 12f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            var data = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); data.renderPostProcessing = false;
            var amb = RenderSettings.ambientLight; var mode = RenderSettings.ambientMode;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(.55f, .55f, .55f);
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            try
            {
                go.transform.SetPositionAndRotation(eye, Quaternion.Euler(90, 0, 0));
                cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                var prev = RenderTexture.active; RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply(); RenderTexture.active = prev;
                File.WriteAllBytes(path, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
            }
            finally { RenderSettings.ambientLight = amb; RenderSettings.ambientMode = mode; Object.DestroyImmediate(go); rt.Release(); Object.DestroyImmediate(rt); }
        }

        /// <summary>Restores the scene + NavMesh saved by the newest Apply backup.</summary>
        public static string Revert()
        {
            string baseDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Backups", "FloorLayout"));
            var dir = Directory.Exists(baseDir) ? Directory.GetDirectories(baseDir).OrderBy(d => d).LastOrDefault() : null;
            if (dir == null) return "no backup";
            EditorSceneManager.OpenScene(FrontendBuilder.MenuPath, OpenSceneMode.Single);
            string proj = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            File.Copy(Path.Combine(dir, Path.GetFileName(FrontendBuilder.FinalPath)), Path.Combine(proj, FrontendBuilder.FinalPath), true);
            var navBak = Path.Combine(dir, Path.GetFileName(NavPath));
            if (File.Exists(navBak)) File.Copy(navBak, Path.Combine(proj, NavPath), true);
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            return "reverted from " + dir;
        }

        /// <summary>Active renderers inside a floor's footprint that are not part of STEP 21 or moved gameplay.</summary>
        public static string Strays()
        {
            DefineFloorsForShots();
            var sb = new StringBuilder();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
            {
                var t = r.transform; string path = t.name; for (var a = t.parent; a != null; a = a.parent) path = a.name + "/" + path;
                if (path.Contains(RootName) || path.StartsWith(GameplayName) || path.StartsWith("Enemies/") || path.StartsWith("RecoveryPickups/") || path.StartsWith("FirstPersonPlayer")) continue;
                if (r is ParticleSystemRenderer || r.GetComponentInParent<Canvas>() != null) continue;
                sb.AppendLine(path + " " + r.bounds.center.ToString("F1"));
            }
            return sb.ToString();
        }

        /// <summary>Runs inside play mode (PlayModeRunner): player-camera shots per area + runtime sanity.</summary>
        public static string PlayShots()
        {
            DefineFloorsForShots();
            var sb = new StringBuilder();
            var player = Object.FindAnyObjectByType<PlayerHealth>();
            var move = player.GetComponent<ReservoirFirstPersonController>();
            var cam = move.PlayerCamera;
            var torch = player.GetComponent<PlayerFlashlight>();
            sb.AppendLine($"flashlight owned at start: {torch.Owned}, torch on {torch.torch != null && torch.torch.enabled}, torch {(torch.torch ? torch.torch.intensity + "/" + torch.torch.range + "/" + torch.torch.spotAngle + " fwd " + torch.torch.transform.forward.ToString("F2") + " cam " + cam.transform.forward.ToString("F2") + " cull " + torch.torch.cullingMask + " rl " + torch.torch.renderingLayerMask + " lights " + Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Count(l => l.isActiveAndEnabled) + " offset " + cam.transform.InverseTransformPoint(torch.torch.transform.position).ToString("F2") + " parent " + torch.torch.transform.parent?.name + " shadowCasters " + string.Join(",", Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.bounds.SqrDistance(cam.transform.position) < 1f).Where(r => r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off).Select(r => r.name)) : "null")}");
            var enemies = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include);
            int active = enemies.Count(e => e.gameObject.activeInHierarchy), onMesh = enemies.Count(e => e.gameObject.activeInHierarchy && e.GetComponent<NavMeshAgent>().isOnNavMesh);
            sb.AppendLine($"enemies active {active}/{enemies.Length}, on navmesh {onMesh}");
            foreach (var e in enemies.Where(e => e.gameObject.activeInHierarchy && !e.GetComponent<NavMeshAgent>().isOnNavMesh)) sb.AppendLine("  OFF MESH " + e.name + " " + e.transform.position.ToString("F1"));
            var corpse = GameObject.Find(GameplayName + "/Incident4_Corpse");
            sb.AppendLine("corpse animator posed: " + (corpse != null && corpse.GetComponentInChildren<Animator>() != null && !corpse.GetComponentInChildren<Animator>().enabled));
            sb.AppendLine("mission stage " + mission?.Stage + " / " + Object.FindAnyObjectByType<MissionManager>().Objective);
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "FloorLayout"));
            (string n, Floor f, float x, float y, float tx, float ty, bool light)[] views =
            {
                ("play_b1_start", b1, 520, 1440, 520, 1200, false), ("play_b1_alley", b1, 521, 1225, 700, 1090, false),
                ("play_b1_incident1", b1, 560, 886, 440, 850, false), ("play_b1_horror", b1, 520, 705, 735, 705, false),
                ("play_b1_incident2", b1, 745, 705, 850, 760, true), ("play_b1_waiting", b1, 940, 700, 980, 600, true),
                ("play_b1_incident3", b1, 980, 555, 1120, 450, true), ("play_b1_stairs", b1, 1220, 325, 1285, 250, true),
                ("play_b1_corpse", b1, 1560, 300, 1712, 318, true),
                ("play_b2_start", b2, 1041, 1420, 1041, 1100, true), ("play_b2_control", b2, 990, 990, 1085, 860, true),
                ("play_b2_valve1", b2, 380, 1200, 222, 1180, true), ("play_b2_valve2", b2, 1610, 740, 1785, 740, true),
                ("play_b2_pool", b2, 1300, 1190, 1500, 1300, true),
                ("play_b3_hall", b3, 955, 1295, 955, 400, true), ("play_b3_apse", b3, 955, 330, 1010, 60, true),
            };
            var cc = player.GetComponent<CharacterController>();
            foreach (var v in views)
            {
                if (v.light && !torch.Owned) torch.Grant(true);
                var p = Ground(v.f, v.x, v.y); var t = Ground(v.f, v.tx, v.ty);
                cc.enabled = false;
                player.transform.SetPositionAndRotation(p, Quaternion.LookRotation(new Vector3(t.x - p.x, 0, t.z - p.z)));
                cc.enabled = true; Physics.SyncTransforms();
                cam.transform.localRotation = Quaternion.identity;
                if (torch.torch != null) torch.torch.transform.rotation = cam.transform.rotation;
                var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                var prevTarget = cam.targetTexture;
                cam.targetTexture = rt; cam.Render(); cam.targetTexture = prevTarget;
                var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                var prev = RenderTexture.active; RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(dir, v.n + ".png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
                sb.Append(v.n + " ");
            }
            if (File.Exists("Logs/ClaudeBridge/torchonly"))
            {
                var others = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l != torch.torch).ToList();
                foreach (var l in others) l.enabled = false;
                var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
                var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(dir, "debug_torchonly.png"), tex.EncodeToPNG());
                foreach (var l in others) l.enabled = true;
                sb.Append(" torchonly(" + others.Count + " off, torch enabled " + torch.torch.enabled + " active " + torch.torch.isActiveAndEnabled + " owned " + torch.Owned + ")");
            }
            return sb.ToString();
        }

        static void DefineFloorsForShots()
        {
            mats.Clear(); log.Clear(); Materials();
            var geometry = GameObject.Find("LevelGeometry");
            root = geometry.transform.Find(RootName);
            DefineFloors();
        }

        // ----------------------------------------------------------------- util

        static void Backup(string scenePath)
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Backups", "FloorLayout", DateTime.Now.ToString("yyyyMMdd_HHmmss")));
            Directory.CreateDirectory(dir);
            string src = Path.GetFullPath(Path.Combine(Application.dataPath, "..", scenePath));
            File.Copy(src, Path.Combine(dir, Path.GetFileName(src)));
            string nav = Path.GetFullPath(Path.Combine(Application.dataPath, "..", NavPath));
            if (File.Exists(nav)) File.Copy(nav, Path.Combine(dir, Path.GetFileName(nav)));
            log.AppendLine("backup → " + dir);
        }

        static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            Folder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
#endif
