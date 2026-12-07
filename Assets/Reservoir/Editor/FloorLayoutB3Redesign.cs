#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using SP = Reservoir.Editor.SignagePainter;

namespace Reservoir.Editor
{
    /// <summary>
    /// B3 redesign (sketch "B3 New.jpg", 2026-12-04). Works on top of the built B3:
    ///  · the south end of the pillar hall becomes a narrow entry corridor off the stair, closed by a steel shutter
    ///    between the first two pillars; the keypad sits on the corridor side, right of the shutter
    ///  · the last incident note (code 7392) + 2 recovery items in the corridor; the pillar spray clues are gone
    ///  · the code starts the escape run (ExitSequence): shutter + exit open at once, 60 s, the side niches empty
    ///    in waves as the player goes up the hall, residents step out from behind the 4 pillar rows; out of time =
    ///    the exit locks
    ///  · bright light pours in through the exit once it opens
    /// Re-runnable: everything it builds lives under B3/B3V2 or is re-placed from fixed numbers.
    /// </summary>
    static partial class FloorLayoutPass
    {
        const string B3V2Name = "B3V2";
        // world numbers (B3 floor y = -13.6); hall narrowed to x 23.8 … 32.0, first pillar row at z 116.8
        const float HallW = 23.8f, HallE = 32.0f, CorrS = 108.5f, WallS = 116.0f, WallN = 117.6f;
        const float DoorW = 26.3f, DoorE = 29.5f, DoorH = 3.5f, FloorY = -13.6f, CeilH = 6f;
        static float DoorX => (DoorW + DoorE) * .5f;

        [MenuItem("Reservoir/STEP 21/Rebuild B3 (new sketch)")]
        static void B3RedesignMenu() => Debug.Log(B3Redesign());

        public static string B3Redesign()
        {
            boxes.Clear(); log.Clear(); mats.Clear(); named.Clear();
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
            Materials();
            DefineFloors();
            var seq = Object.FindAnyObjectByType<ExitSequence>(FindObjectsInactive.Include);
            if (seq == null) return "no ExitSequence";

            var b3Root = root.Find("B3");
            var old = b3Root.Find(B3V2Name); if (old != null) Object.DestroyImmediate(old.gameObject);
            var v2 = new GameObject(B3V2Name).transform; v2.SetParent(b3Root, false);

            B3Cleanup();
            var shutter = B3Corridor(v2);
            B3Keypad();
            B3Note(v2);
            B3Items();
            B3ExitLight(v2, seq);
            B3Enemies(seq, shutter);
            B3Story();

            var nav = geometry.GetComponent<NavMeshSurface>();
            BakeNavIgnoringDoors(nav);
            if (nav.navMeshData == null) throw new InvalidOperationException("NavMesh bake failed.");
            if (AssetDatabase.LoadAssetAtPath<Object>(NavPath) != null) AssetDatabase.DeleteAsset(NavPath);
            AssetDatabase.CreateAsset(nav.navMeshData, NavPath);
            EditorUtility.SetDirty(nav);
            log.AppendLine(B3Reachability());

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        static Vector3 B3P(float x, float z, float up = 0f) => new Vector3(x, FloorY + up, z);

        /// <summary>
        /// Bakes with the moving doors left out: NavMeshModifier.ignoreFromBuild does not drop physics-collider sources
        /// here (even a disabled collider is still collected), so the door objects are deactivated for the bake;
        /// their NavMeshObstacles carve them while shut.
        /// </summary>
        internal static void BakeNavIgnoringDoors(NavMeshSurface nav)
        {
            var off = Object.FindObjectsByType<NavMeshModifier>(FindObjectsSortMode.None).Where(m => m.ignoreFromBuild).Select(m => m.gameObject).Distinct().ToList();
            foreach (var g in off) g.SetActive(false);
            try { nav.BuildNavMesh(); }
            finally { foreach (var g in off) g.SetActive(true); }
        }

        static Transform FindAny(string name) =>
            Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.name == name);

        static void Kill(string name)
        {
            Transform t; int n = 0;
            while ((t = FindAny(name)) != null && n++ < 20) Object.DestroyImmediate(t.gameObject);
        }

        // ------------------------------------------------------------------ cleanup

        static void B3Cleanup()
        {
            // the pillar spray code hunt is gone: the code is in the last incident note now
            foreach (var n in new[] { "ExitClues", "Story_clue_b2", "Story_clue_b3", "Water_FB_B3_HallS", "Water_FB_B3_HallS_Surface", "Water_FB_B3_HallM", "Water_FB_B3_HallM_Surface", "Checkpoint_B3Corridor", "B3_NoteLight" }) Kill(n);
            log.AppendLine("cleanup: clues, corridor pool");
        }

        // ------------------------------------------------------------------ corridor + shutter

        static Transform B3Corridor(Transform v2)
        {
            float h = CeilH, cy = FloorY + h * .5f;
            // corridor side walls: fill from the hall walls in to the first pillars' faces (x 25.4 / 30.4)
            Add(v2, "CorrWall_W", new Vector3((HallW + 25.4f) * .5f, cy, (CorrS + WallS) * .5f), new Vector3(25.4f - HallW, h, WallS - CorrS), "wallB3");
            Add(v2, "CorrWall_E", new Vector3((30.4f + HallE) * .5f, cy, (CorrS + WallS) * .5f), new Vector3(HallE - 30.4f, h, WallS - CorrS), "wallB3");
            // partition between the first two pillars: jambs + header over the shutter opening
            float pz = (WallS + WallN) * .5f, pd = WallN - WallS - .2f;
            Add(v2, "Jamb_W", new Vector3((25.4f + DoorW) * .5f, cy, pz), new Vector3(DoorW - 25.4f, h, pd), "wallB3");
            Add(v2, "Jamb_E", new Vector3((DoorE + 30.4f) * .5f, cy, pz), new Vector3(30.4f - DoorE, h, pd), "wallB3");
            Add(v2, "Header", new Vector3(DoorX, FloorY + DoorH + (h - DoorH) * .5f, pz), new Vector3(DoorE - DoorW, h - DoorH, pd), "wallB3");
            // steel frame around the opening, corridor side and hall side
            foreach (float fz in new[] { WallS + .05f, WallN - .05f })
            {
                Add(v2, "Frame_L", new Vector3(DoorW + .06f, FloorY + DoorH * .5f, fz), new Vector3(.16f, DoorH, .14f), "steel", false);
                Add(v2, "Frame_R", new Vector3(DoorE - .06f, FloorY + DoorH * .5f, fz), new Vector3(.16f, DoorH, .14f), "steel", false);
                Add(v2, "Frame_T", new Vector3(DoorX, FloorY + DoorH + .08f, fz), new Vector3(DoorE - DoorW + .2f, .16f, .14f), "steel", false);
            }
            FlushMeshes();

            // the shutter itself: a separate moving slab (left out of the bake, carves while shut)
            var painted = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/ArtPass/Materials/M_Metal_Painted.mat");
            var shutter = new GameObject("HallShutter"); shutter.transform.SetParent(v2, false);
            shutter.transform.position = new Vector3(DoorX, FloorY + DoorH * .5f, pz);
            var slabSize = new Vector3(DoorE - DoorW - .04f, DoorH - .02f, .14f);
            var slab = GameObject.CreatePrimitive(PrimitiveType.Cube); slab.name = "Slab";
            Object.DestroyImmediate(slab.GetComponent<Collider>());
            slab.transform.SetParent(shutter.transform, false); slab.transform.localScale = slabSize;
            slab.GetComponent<Renderer>().sharedMaterial = painted;
            shutter.AddComponent<BoxCollider>().size = slabSize;
            var mod = shutter.AddComponent<NavMeshModifier>(); mod.ignoreFromBuild = true;
            var obs = shutter.AddComponent<NavMeshObstacle>(); obs.carving = true; obs.shape = NavMeshObstacleShape.Box; obs.size = slabSize + new Vector3(0, 0, .3f);
            // hazard stripes along the bottom edge, both faces
            var stripe = BakeSign("b3_shutter_stripe", 3.1f, .3f, 620, p => p.Stripes(0, 0, p.W, p.H, SP.Hex("E0A21B"), SP.Hex("1E1E1E")), .55f, 0);
            foreach (int s in new[] { -1, 1 })
                Quad(shutter.transform, "Stripe", new Vector3(DoorX, FloorY + .3f, pz + s * .076f), Quaternion.LookRotation(new Vector3(0, 0, -s)), 3.1f, .3f, stripe);
            // status lamp over the shutter (corridor side)
            var lampGo = new GameObject("ShutterLamp"); lampGo.transform.SetParent(v2, false);
            lampGo.transform.position = new Vector3(DoorX, FloorY + DoorH + .45f, WallS - .25f);
            var l = lampGo.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, .25f, .15f); l.intensity = 1.4f; l.range = 4.5f; l.shadows = LightShadows.None;
            log.AppendLine($"corridor: x 25.4-30.4, z {CorrS}-{WallS}; shutter {DoorE - DoorW:F1} m wide");
            return shutter.transform;
        }

        // ------------------------------------------------------------------ keypad

        static void B3Keypad()
        {
            var pad = Object.FindAnyObjectByType<ExitKeypad>(FindObjectsInactive.Include);
            var t = pad.transform; var label = pad.worldLabel != null ? pad.worldLabel.transform : null;
            Physics.SyncTransforms();
            // how far its origin stands off the wall it is mounted on (keep that)
            float gap = .03f;
            var ignore = t.GetComponentsInChildren<Collider>();
            foreach (var hit in Physics.RaycastAll(t.position - t.forward * .3f, t.forward, 2f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                if (!ignore.Contains(hit.collider)) { gap = hit.distance - .3f; break; }
            var labelLocal = label != null ? (Matrix4x4.TRS(t.position, t.rotation, Vector3.one).inverse * Matrix4x4.TRS(label.position, label.rotation, Vector3.one)) : Matrix4x4.identity;
            // right of the shutter on the corridor face of the east jamb, a little off centre toward the door
            var face = WallS + .1f;
            t.SetPositionAndRotation(new Vector3(DoorE + .42f, FloorY + 1.45f, face - gap), Quaternion.LookRotation(Vector3.forward));
            if (label != null)
            {
                var m = Matrix4x4.TRS(t.position, t.rotation, Vector3.one) * labelLocal;
                label.SetPositionAndRotation(m.GetColumn(3), m.rotation);
            }
            EditorUtility.SetDirty(t); if (label != null) EditorUtility.SetDirty(label);
            log.AppendLine($"keypad → {t.position:F2} (gap {gap:F2})");
        }

        // ------------------------------------------------------------------ the last incident note

        static Vector3 NotePos => new Vector3(25.4f + .006f, FloorY + 1.55f, 111.6f);

        static void B3Note(Transform v2)
        {
            // pinned on the west corridor wall, facing the corridor (+x): same 현장 메모 page as the other case notes (CaseNotePass.cs)
            BuildCaseNote(v2, "LastIncidentNote", NotePos, Quaternion.LookRotation(Vector3.left) * Quaternion.Euler(0, 0, 3f), .50f, .62f, LastNoteSpec, "마지막 사건노트");
            // a weak work light on it so it reads from the stair
            var lg = new GameObject("B3_NoteLight"); lg.transform.SetParent(v2, false);
            lg.transform.position = NotePos + new Vector3(.9f, .7f, 0f);
            var l = lg.AddComponent<Light>(); l.type = LightType.Spot; l.spotAngle = 55f; l.color = new Color(1f, .9f, .7f); l.intensity = .9f; l.range = 4f; l.shadows = LightShadows.None;
            lg.transform.rotation = Quaternion.LookRotation(NotePos - lg.transform.position);
        }

        // ------------------------------------------------------------------ items

        static void B3Items()
        {
            void Move(string n, Vector3 p)
            {
                var t = FindAny(n); if (t == null) { log.AppendLine("missing " + n); return; }
                t.position = p; EditorUtility.SetDirty(t);
            }
            // two recovery items under the note (they used to sit in the side niches nobody visits in a 60 s run)
            Move("Bacchus_Wing_10", B3P(26.0f, 111.1f, .05f));
            Move("WaterBottle_Wing_9", B3P(26.0f, 112.1f, .05f));
            Move("FB_AmmoBox_fb_ammo_b3_entry", B3P(29.7f, 110.0f, .3f));
        }

        // ------------------------------------------------------------------ exit light

        static Material ShaftMaterial()
        {
            const string path = "Assets/_Game/FloorLayout/M_B3_ExitShaft.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(m, path); }
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f);   // transparent, additive
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetColor("_BaseColor", new Color(1f, .96f, .88f, 1f));
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material GlowMaterial()
        {
            const string path = "Assets/_Game/FloorLayout/M_B3_ExitGlow.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", new Color(6f, 5.7f, 5.1f, 1f));   // HDR: blooms
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Soft glare card: a grid whose vertex alpha falls off from the centre (additive, no texture needed).</summary>
        static Mesh HazeMesh(float w, float h, float a0)
        {
            const int N = 12;
            var v = new List<Vector3>(); var c = new List<Color>(); var tri = new List<int>();
            for (int j = 0; j <= N; j++)
                for (int i = 0; i <= N; i++)
                {
                    float u = i / (float)N * 2f - 1f, t = j / (float)N * 2f - 1f;
                    v.Add(new Vector3(u * w * .5f, (t + 1f) * h * .5f, 0f));
                    // elliptical falloff, a little heavier toward the floor (light spilling down and in)
                    float r = Mathf.Sqrt(u * u + Mathf.Pow(t * (t > 0 ? 1.15f : .9f), 2f));
                    float k = Mathf.Clamp01(1f - r); k = k * k * (3f - 2f * k);
                    c.Add(new Color(1f, 1f, 1f, a0 * k));
                }
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    int a = j * (N + 1) + i, b = a + 1, d = a + N + 1, e = d + 1;
                    tri.AddRange(new[] { a, d, b, b, d, e });
                }
            var m = new Mesh { name = "B3_ExitHaze" };
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
            const string path = "Assets/_Game/FloorLayout/Meshes/B3_ExitHaze.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static void B3ExitLight(Transform v2, ExitSequence seq)
        {
            var exitDoor = FindAny("EmergencyDoor");
            float doorZ = exitDoor != null ? exitDoor.position.z : 159.7f;
            // end wall of the exit corridor behind the door
            Physics.SyncTransforms();
            float endZ = doorZ + 6.5f;
            foreach (var hit in Physics.RaycastAll(new Vector3(28f, FloorY + 1.5f, doorZ + .6f), Vector3.forward, 20f, ~0, QueryTriggerInteraction.Ignore).OrderBy(x => x.distance))
                if (hit.collider.GetComponentInParent<EnemyAI>() == null && hit.collider.transform.parent?.name != "ExitAssembly") { endZ = hit.point.z; break; }
            var lights = new List<Light>(); var glow = new List<GameObject>();
            Light L(string n, LightType type, Vector3 p, Vector3 look, float intensity, float range, float angle, bool shadows)
            {
                var g = new GameObject(n); g.transform.SetParent(v2, false); g.transform.position = p;
                g.transform.rotation = Quaternion.LookRotation(look - p);
                var l = g.AddComponent<Light>(); l.type = type; l.color = new Color(1f, .97f, .9f); l.intensity = intensity; l.range = range;
                if (type == LightType.Spot) { l.spotAngle = angle; l.innerSpotAngle = angle * .45f; }
                l.shadows = shadows ? LightShadows.Soft : LightShadows.None; l.shadowStrength = .85f;
                lights.Add(l); return l;
            }
            // daylight pouring in through the opening, down the hall
            L("ExitDaylight_Key", LightType.Spot, new Vector3(DoorX + .1f, FloorY + 4.0f, endZ - .4f), new Vector3(28f, FloorY, doorZ - 14f), 110f, 48f, 60f, true);
            L("ExitDaylight_Fill", LightType.Spot, new Vector3(28f, FloorY + 2.0f, endZ - .5f), new Vector3(28f, FloorY + 1f, doorZ - 22f), 40f, 40f, 80f, false);
            L("ExitDaylight_Bounce", LightType.Point, new Vector3(28f, FloorY + 2f, doorZ - 1.4f), new Vector3(28f, FloorY, doorZ - 5f), 9f, 13f, 0f, false);

            // the bright outside itself: the exit corridor's back wall glows white…
            var back = GameObject.CreatePrimitive(PrimitiveType.Quad); back.name = "ExitGlow_Outside";
            Object.DestroyImmediate(back.GetComponent<Collider>());
            back.transform.SetParent(v2, false);
            back.transform.position = new Vector3(28f, FloorY + 3f, endZ - .03f);
            back.transform.rotation = Quaternion.LookRotation(Vector3.forward);   // quad faces -z (toward the hall)
            back.transform.localScale = new Vector3(7f, 6f, 1f);
            back.GetComponent<Renderer>().sharedMaterial = GlowMaterial();
            back.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            glow.Add(back);
            // …and glare spills through the doorway into the hall
            var haze = HazeMesh(7.5f, 5.2f, .22f);
            foreach (var (n, z, s) in new[] { ("ExitGlow_Haze", doorZ - .35f, 1f), ("ExitGlow_HazeFar", doorZ - 2.4f, 1.45f) })
            {
                var g = new GameObject(n); g.transform.SetParent(v2, false);
                g.transform.position = new Vector3(28f, FloorY - .3f, z); g.transform.localScale = new Vector3(s, s * .8f, 1f);
                g.AddComponent<MeshFilter>().sharedMesh = haze;
                var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = ShaftMaterial();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                glow.Add(g);
            }

            foreach (var l in lights) l.enabled = false;   // ExitSequence switches them on with the run
            foreach (var g in glow) g.SetActive(false);
            seq.exitLights = lights.ToArray();
            seq.exitGlow = glow.ToArray();
            EditorUtility.SetDirty(seq);
            log.AppendLine($"exit light: {lights.Count} lights, glow at z {endZ:F1}, door z {doorZ:F1}");
        }

        // ------------------------------------------------------------------ residents

        static void B3Enemies(ExitSequence seq, Transform shutter)
        {
            var all = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(e => e.transform.position.y < -10f).ToDictionary(e => e.name, e => e.gameObject);
            GameObject E(string n, float x, float z, float yaw)
            {
                if (!all.TryGetValue(n, out var g)) { log.AppendLine("missing enemy " + n); return null; }
                g.transform.SetPositionAndRotation(B3P(x, z), Quaternion.Euler(0, yaw, 0)); EditorUtility.SetDirty(g.transform);
                return g;
            }
            var used = new HashSet<string>();
            GameObject U(string n, float x, float z, float yaw) { used.Add(n); return E(n, x, z, yaw); }

            // behind the four pillar rows (north side, out of sight from the shutter): they step out as the player passes
            var rows = new (float z, float zone, (string n, float x)[] who)[]
            {
                (125.8f, 119.3f, new[] { ("Gallery_Pack_02", 24.7f) }),
                (133.4f, 126.9f, new[] { ("Reservoir_Enemy_01", 31.1f) }),
                (140.2f, 133.7f, new[] { ("Reservoir_Pack_01", 24.7f) }),
                (147.2f, 140.7f, new[] { ("Wave_Enemy_06", 24.7f) }),
            };
            var zones = Object.FindObjectsByType<ZoneEnemyWave>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(z => z.transform.position.y < -10f).OrderBy(z => z.name).ToArray();
            for (int i = 0; i < rows.Length && i < zones.Length; i++)
            {
                var z = zones[i];
                z.transform.position = B3P(28f, rows[i].zone, 1.5f);
                z.GetComponent<BoxCollider>().size = new Vector3(8.6f, 3f, 1.6f);
                z.enemies = rows[i].who.Select(w => U(w.n, w.x, rows[i].z + 1.35f, 180f)).Where(g => g != null).ToArray();
                EditorUtility.SetDirty(z);
            }

            // the side niches: south pair (x 15.6–20.4 / 35.6–40, z 121–128), north pair behind the barred gates (z 140–147)
            seq.duration = 60f; seq.floodAt = .5f; seq.exitOpenTime = 2.4f;
            seq.minWaveGap = 3f; seq.hideWait = 1.2f; seq.pullForwardAtAlive = 1; seq.maxLead = 6f;
            ExitSequence.HoldWave W(float at, float atZ, bool gates, string line, params GameObject[] e) =>
                new ExitSequence.HoldWave { at = at, atZ = atZ, opensGates = gates, line = line, enemies = e.Where(g => g != null).ToArray() };
            seq.waves = new[]
            {
                // the moment the shutter lifts: the near niches spill out
                W(0f, 0f, false, null, U("FS_Hold_W2_1", 18.6f, 124.0f, 90f), U("FS_Hold_E2_1", 37.4f, 123.6f, -90f)),
                // half way up the hall the barred gates lift: the north niches empty ahead of the player (seen coming from ~12 m)
                W(.25f, 129.0f, true, "철창이 열린다... 우르르 몰려와!", U("ExitCage_W_1", 18.4f, 145.0f, 90f), U("ExitCage_E_1", 37.4f, 145.6f, -90f), U("ExitCage_W_2", 17.8f, 143.1f, 90f), U("ExitCage_E_2", 38.0f, 143.8f, -90f)),
                W(.42f, 0f, false, null, U("ExitCage_W_3", 18.7f, 141.6f, 90f), U("ExitCage_E_3", 37.2f, 142.0f, -90f)),
                // too slow: they come up from behind
                W(.50f, 0f, false, "뒤에서도 온다... 서둘러!", U("FS_Hold_W2_2", 17.6f, 126.4f, 90f), U("FS_Hold_E2_2", 38.4f, 126.0f, -90f)),
                W(.62f, 0f, false, null, U("FS_Hold_W2_3", 17.0f, 122.6f, 90f), U("FS_Hold_E2_3", 38.6f, 122.4f, -90f)),
            };
            seq.reserve = new[] { U("Wave_Enemy_07", 17.2f, 125.8f, 90f), U("Wave_Enemy_08", 38.4f, 124.6f, -90f), U("Gallery_Pack_03", 18.0f, 143.8f, 90f), U("Wave_Enemy_05", 37.8f, 144.6f, -90f) }.Where(g => g != null).ToArray();
            seq.caged = seq.waves[1].enemies.Concat(seq.waves[2].enemies).ToArray();

            // the shutter
            seq.innerDoor = shutter;
            seq.innerBlocker = shutter.GetComponent<Collider>();
            seq.innerObstacle = shutter.GetComponent<NavMeshObstacle>();
            seq.innerLift = DoorH + .1f; seq.innerTime = 2.2f;
            var src = shutter.GetComponent<AudioSource>(); if (src == null) src = shutter.gameObject.AddComponent<AudioSource>();
            if (seq.gateSource != null)
            {
                src.outputAudioMixerGroup = seq.gateSource.outputAudioMixerGroup; src.rolloffMode = seq.gateSource.rolloffMode;
                src.minDistance = seq.gateSource.minDistance; src.maxDistance = seq.gateSource.maxDistance;
            }
            src.playOnAwake = false; src.spatialBlend = 1f;
            seq.innerSource = src; seq.innerClip = seq.gateClip;
            EditorUtility.SetDirty(seq);

            // everything else that stood on B3 goes (the old hold-out had ~40)
            int removed = 0;
            foreach (var kv in all)
            {
                if (used.Contains(kv.Key) || kv.Value == null) continue;
                Object.DestroyImmediate(kv.Value); removed++;
            }
            var res = FindAny("FB_B3Residents"); if (res != null && res.childCount == 0) Object.DestroyImmediate(res.gameObject);
            int waveCount = seq.waves.Sum(w => w.enemies.Length);
            log.AppendLine($"enemies: pillars {rows.Sum(r => r.who.Length)}, waves {waveCount} ({string.Join("/", seq.waves.Select(w => w.enemies.Length))}), reserve {seq.reserve.Length}, removed {removed}");
        }

        // ------------------------------------------------------------------ story

        static void B3Story()
        {
            var arrive = FindAny("Story_b3_arrive");
            if (arrive != null)
            {
                arrive.position = new Vector3(27.9f, FloorY + 1.5f, 111.6f);
                arrive.GetComponent<BoxCollider>().size = new Vector3(5f, 3f, 3f);
                var z = arrive.GetComponent<StoryZone>();
                z.lines = new[] { "벽에 메모가 붙어 있다... 마지막 기록.", "비밀번호 7392. 1분 안에 나가야 한다." };
                z.hint = "마지막 사건노트: 비밀번호 7392  —  [J] 사건일지";
                EditorUtility.SetDirty(z); EditorUtility.SetDirty(arrive);
            }
            var pad = FindAny("Story_b3_keypad");
            if (pad != null)
            {
                pad.position = new Vector3(27.9f, FloorY + 1.5f, WallS - 1.6f);
                pad.GetComponent<BoxCollider>().size = new Vector3(5f, 3f, 2f);
                var z = pad.GetComponent<StoryZone>();
                z.lines = new[] { "비밀번호 입력기... 문이 열리면 끝까지 달려야 한다." };
                z.hint = "비밀번호 입력기 [E] — 입력하는 순간 1분 탈출이 시작됩니다";
                EditorUtility.SetDirty(z); EditorUtility.SetDirty(pad);
            }
            // a checkpoint at the foot of the stair: a failed run restarts here, not up on B2
            var src = FindAny("Checkpoint_ExitApproach");
            if (src != null)
            {
                var cpSrc = src.GetComponent<FinalCheckpoint>();
                var go = Object.Instantiate(src.gameObject, src.parent); go.name = "Checkpoint_B3Corridor";
                var off = cpSrc.spawn - src.position;
                go.transform.position = new Vector3(27.9f, FloorY + 1.5f, 109.6f);
                var cp = go.GetComponent<FinalCheckpoint>();
                cp.spawn = new Vector3(27.9f, go.transform.position.y, 109.6f) + new Vector3(0, off.y, 0);
                cp.yaw = 0f; cp.minimumStage = MissionStage.Escape;
                go.GetComponent<StableSaveId>().Assign("checkpoint_b3_corridor");
                EditorUtility.SetDirty(cp);
                // the session only honours checkpoints it lists, in order (this one is the last)
                var session = Object.FindAnyObjectByType<FinalSession>(FindObjectsInactive.Include);
                if (session != null)
                {
                    session.checkpoints = session.checkpoints.Where(c => c != null && c.name != go.name).Append(cp).ToArray();
                    EditorUtility.SetDirty(session);
                    log.AppendLine("session checkpoints: " + string.Join(", ", session.checkpoints.Select(c => c.name)));
                }
                log.AppendLine($"checkpoint: spawn {cp.spawn:F2} (src offset {off:F2})");
            }
        }

        static string B3Reachability()
        {
            var sb = new StringBuilder("reachability:");
            var start = B3P(27.9f, 110f, .05f);
            var targets = new (string, Vector3)[]
            {
                ("keypad", B3P(29.8f, 115.2f)), ("hall row1", B3P(27.9f, 125f)), ("hall row4", B3P(27.9f, 148f)), ("exit", B3P(28f, 158.2f)),
                ("NW2", B3P(18.2f, 124.5f)), ("NE2", B3P(37.8f, 124f)), ("NW1", B3P(18.4f, 143.5f)), ("NE1", B3P(37.6f, 144f)),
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

        /// <summary>Plan view of B3 + eye-level views → Screenshots/B3.</summary>
        public static string B3Shots(bool lit)
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var dir = "Screenshots/B3"; Directory.CreateDirectory(dir);
            var seq = Object.FindAnyObjectByType<ExitSequence>(FindObjectsInactive.Include);
            // "lit": the run has started (exit light on, shutters up) — preview only, restored afterwards
            var shutter = FindAny("HallShutter"); var exitDoor = FindAny("EmergencyDoor");
            Vector3 sPos = shutter != null ? shutter.position : default, dPos = exitDoor != null ? exitDoor.position : default;
            var glowWas = seq.exitGlow.Select(g => g != null && g.activeSelf).ToArray();
            if (lit)
            {
                foreach (var g in seq.exitGlow) if (g != null) g.SetActive(true);
                foreach (var l in seq.exitLights) if (l != null) l.enabled = true;
                if (shutter != null) shutter.position = sPos + Vector3.up * 3.6f;
                if (exitDoor != null) exitDoor.position = dPos + Vector3.up * 3.4f;
            }
            var shots = new (string n, Vector3 p, Vector3 look)[]
            {
                ("01_stair_foot", B3P(27.9f, 108.9f, 1.6f), B3P(27.9f, 116f, 1.4f)),
                ("02_note", B3P(27.6f, 111.4f, 1.6f), NotePos),
                ("03_keypad", B3P(28.6f, 113.8f, 1.6f), B3P(30f, 116f, 1.4f)),
                ("04_through_door", B3P(27.9f, 115.0f, 1.6f), B3P(27.9f, 140f, 1.4f)),
                ("05_hall_mid", B3P(27.9f, 129f, 1.6f), B3P(27.9f, 158f, 1.6f)),
                ("06_niche_west", B3P(26f, 124f, 1.6f), B3P(17f, 124.5f, 1.2f)),
                ("07_exit_close", B3P(27.9f, 150f, 1.6f), B3P(28f, 162f, 1.8f)),
                ("08_back_to_door", B3P(27.9f, 140f, 1.6f), B3P(27.9f, 115f, 1.4f)),
            };
            foreach (var (n, p, look) in shots) ReviewCamera.Shot(p, look, Path.Combine(dir, (lit ? "lit_" : "dark_") + n + ".png"), true, 75f);
            if (lit)
            {
                for (int i = 0; i < seq.exitGlow.Length; i++) if (seq.exitGlow[i] != null) seq.exitGlow[i].SetActive(glowWas[i]);
                foreach (var l in seq.exitLights) if (l != null) l.enabled = false;
                if (shutter != null) shutter.position = sPos;
                if (exitDoor != null) exitDoor.position = dPos;
            }
            return "shots → " + dir;
        }
    }
}
#endif
