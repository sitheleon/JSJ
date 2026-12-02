#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    /// <summary>
    /// STEP 08 — applies to Level_Reservoir_Final only:
    ///  · faster hydration drain (+ more ammo / water to compensate)
    ///  · two new wings off the pump control room (west filtration hall, flooded east gallery)
    ///  · Valve A / B moved to the far ends of those wings
    ///  · 14 extra enemies grouped into packs (EnemyPack) that hunt together
    /// Blockout / ArtPass scenes and their shared NavMesh asset are not touched.
    /// </summary>
    public static class FinalLevelExpansion
    {
        const string NavPath = "Assets/_Game/Navigation/ReservoirNavMesh_Final.asset";
        const string WestName = "05_FiltrationHall";
        const string EastName = "06_FloodedGallery";
        const float DoorZ = 49f, DoorWidth = 4f, WingLength = 22f, WingWidth = 13f, WingHeight = 4f, RoomHalf = 7f;

        // Tuning (Final scene only).
        const float NormalDrain = .8f;   // was .25 /s  → 100 → 0 in ~2 min
        const float FloodedDrain = 1.6f; // was .5 /s
        const int ReserveAmmo = 64;      // was 24, more enemies

        static Material floorMat, wallMat, ceilingMat, metalMat, pipeMat, waterMat, lightMat;
        static TMP_FontAsset font;

        [MenuItem("Reservoir/STEP 08/Expand Final Level (wings, packs, hydration)")]
        public static void Menu()
        {
            string result = Apply();
            Debug.Log("[STEP08] " + result);
            EditorUtility.DisplayDialog("Reservoir STEP 08", result, "OK");
        }

        public static string Apply()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save the open scene(s) first.");

            EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var geometry = GameObject.Find("LevelGeometry");
            if (geometry == null) throw new InvalidOperationException("LevelGeometry not found in Final scene.");
            if (geometry.transform.Find(WestName) != null)
                throw new InvalidOperationException("Final level is already expanded (" + WestName + " exists).");
            var control = geometry.transform.Find("03_PumpControlRoom");
            if (control == null) throw new InvalidOperationException("03_PumpControlRoom not found.");

            LoadMaterials(control);

            // 1. Doorways in the control room side walls + two new wings.
            Doorway(control, "Wall_West", -1);
            Doorway(control, "Wall_East", 1);
            var west = Wing(geometry.transform, WestName, -1, false);
            var east = Wing(geometry.transform, EastName, 1, true);
            HideArtInDoorways();
            UpdateControlSign(control);

            // 2. Spread the valves to the far ends of the wings.
            MoveValve("Valve_A", new Vector3(-(RoomHalf + WingLength) + .8f, 1.4f, DoorZ), -90f);
            MoveValve("Valve_B", new Vector3(RoomHalf + WingLength - .8f, 1.4f, DoorZ), 90f);

            // 3. Rebake NavMesh into a Final-only asset.
            var nav = geometry.GetComponent<NavMeshSurface>();
            if (nav == null) throw new InvalidOperationException("NavMeshSurface missing on LevelGeometry.");
            nav.BuildNavMesh();
            if (nav.navMeshData == null) throw new InvalidOperationException("NavMesh bake failed.");
            if (AssetDatabase.LoadAssetAtPath<Object>(NavPath) != null) AssetDatabase.DeleteAsset(NavPath);
            AssetDatabase.CreateAsset(nav.navMeshData, NavPath);
            EditorUtility.SetDirty(nav);

            // 4. Enemies in packs.
            int added = BuildPacks(out int packCount);

            // 5. Extra supplies in the wings.
            Pickup("WaterBottle", new Vector3(-26.5f, 0, 44.5f));
            Pickup("Bacchus", new Vector3(-11.5f, 0, 53.5f));
            Pickup("WaterBottle", new Vector3(11.5f, 0, 53.5f));
            Pickup("Bacchus", new Vector3(26.5f, 0, 53.5f)); // was Vita500

            // 6. Player tuning.
            var player = Object.FindAnyObjectByType<ReservoirFirstPersonController>();
            SetFloat(player.GetComponent<PlayerHydration>(), "normalDrainPerSecond", NormalDrain);
            SetFloat(player.GetComponent<PlayerHydration>(), "floodedDrainPerSecond", FloodedDrain);
            SetInt(player.GetComponent<WeaponAmmo>(), "reserve", ReserveAmmo);

            var scene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            int total = Object.FindObjectsByType<EnemyAI>().Length;
            return $"Final level expanded: wings {west.name} / {east.name}, valves moved to wing ends, " +
                   $"+{added} enemies ({total} total, {packCount} packs), hydration drain {NormalDrain}/{FloodedDrain} per s, " +
                   $"reserve ammo {ReserveAmmo}, NavMesh → {NavPath}.";
        }

        // ------------------------------------------------------------------ geometry

        static void LoadMaterials(Transform control)
        {
            Material From(string child, Material fallback = null)
            {
                var t = control.Find(child);
                var r = t != null ? t.GetComponent<Renderer>() : null;
                return r != null ? r.sharedMaterial : fallback;
            }
            Material Art(string name) => AssetDatabase.LoadAssetAtPath<Material>(ArtPassBuilder.Art + "/Materials/" + name + ".mat");

            floorMat = From("Floor");
            wallMat = From("Wall_East");
            ceilingMat = From("Ceiling", wallMat);
            metalMat = Art("M_Metal_Rusted") ?? wallMat;
            pipeMat = Art("M_Pipe_Old") ?? metalMat;
            waterMat = Art("M_Water_Dirty") ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/PollutedWater.mat");
            lightMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Fluorescent.mat") ?? metalMat;
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Reservoir/Fonts/SurvivalKoreanSDF.asset");
        }

        /// <summary>Splits a side wall (along Z) into two segments + lintel, leaving a 4 m opening.</summary>
        static void Doorway(Transform room, string wallName, int side)
        {
            var wall = room.Find(wallName);
            if (wall == null) throw new InvalidOperationException(wallName + " not found.");
            var mat = wall.GetComponent<Renderer>().sharedMaterial;
            Vector3 p = wall.localPosition, s = wall.localScale;
            float zMin = p.z - s.z * .5f, zMax = p.z + s.z * .5f, h = s.y;
            float open0 = DoorZ - DoorWidth * .5f, open1 = DoorZ + DoorWidth * .5f;
            Cube(room, wallName + "_South", new Vector3(p.x, h * .5f, (zMin + open0) * .5f), new Vector3(s.x, h, open0 - zMin), mat);
            Cube(room, wallName + "_North", new Vector3(p.x, h * .5f, (open1 + zMax) * .5f), new Vector3(s.x, h, zMax - open1), mat);
            Cube(room, wallName + "_Lintel", new Vector3(p.x, (h + 3f) * .5f, DoorZ), new Vector3(s.x, h - 3f, DoorWidth), mat);
            Cube(room, wallName + "_JambA", new Vector3(p.x, 1.5f, open0), new Vector3(.5f, 3f, .16f), metalMat);
            Cube(room, wallName + "_JambB", new Vector3(p.x, 1.5f, open1), new Vector3(.5f, 3f, .16f), metalMat);
            Object.DestroyImmediate(wall.gameObject);
        }

        static Transform Wing(Transform geometry, string name, int side, bool flooded)
        {
            var root = new GameObject(name).transform;
            root.SetParent(geometry, false);
            float x0 = RoomHalf * side, x1 = (RoomHalf + WingLength) * side, cx = (x0 + x1) * .5f;
            float z0 = DoorZ - WingWidth * .5f, z1 = DoorZ + WingWidth * .5f;

            Cube(root, "Floor", new Vector3(cx, -.2f, DoorZ), new Vector3(WingLength, .4f, WingWidth), floorMat);
            Cube(root, "Ceiling", new Vector3(cx, WingHeight + .15f, DoorZ), new Vector3(WingLength, .3f, WingWidth), ceilingMat);
            Cube(root, "Wall_North", new Vector3(cx, WingHeight * .5f, z1), new Vector3(WingLength, WingHeight, .3f), wallMat);
            Cube(root, "Wall_South", new Vector3(cx, WingHeight * .5f, z0), new Vector3(WingLength, WingHeight, .3f), wallMat);
            Cube(root, "EndWall", new Vector3(x1, WingHeight * .5f, DoorZ), new Vector3(.3f, WingHeight, WingWidth + .3f), wallMat);

            // Columns + crates for cover and to break up the horde's approach.
            foreach (float d in new[] { 7f, 15f })
                foreach (float z in new[] { z0 + 2.5f, z1 - 2.5f })
                    Cube(root, "SupportColumn", new Vector3(x0 + d * side, WingHeight * .5f, z), new Vector3(.55f, WingHeight, .55f), wallMat);
            Cube(root, "Crate", new Vector3(x0 + 4f * side, .55f, DoorZ - 2f), new Vector3(1.1f, 1.1f, 1.1f), metalMat);
            Cube(root, "Crate", new Vector3(x0 + 10f * side, .45f, DoorZ + 2.5f), new Vector3(.9f, .9f, 1.4f), metalMat);
            Cube(root, "Crate", new Vector3(x0 + 17.5f * side, .6f, DoorZ - 3f), new Vector3(1.2f, 1.2f, 1.2f), metalMat);
            Cube(root, "LowWall", new Vector3(x0 + 12f * side, .5f, DoorZ - 1f), new Vector3(.3f, 1f, 3f), wallMat);

            foreach (float z in new[] { z0 + .7f, z1 - .7f })
            {
                var pipe = Primitive(root, PrimitiveType.Cylinder, "SupplyPipe", new Vector3(cx, 3.3f, z), new Vector3(.22f, WingLength * .5f, .22f), pipeMat);
                pipe.transform.localRotation = Quaternion.Euler(0, 0, 90);
                Object.DestroyImmediate(pipe.GetComponent<Collider>());
            }

            Color tint = flooded ? new Color(.85f, .25f, .14f) : new Color(.3f, .8f, .72f);
            foreach (float d in new[] { 4f, 11f, 18f })
                Fixture(root, new Vector3(x0 + d * side, WingHeight - .45f, DoorZ), d > 15f ? new Color(.85f, .25f, .14f) : tint, 2.6f, 10f);

            if (flooded)
            {
                // Shallow contaminated water over the back two-thirds: drains hydration faster, enemies move faster.
                float fx0 = x0 + 7f * side, fx1 = x1 - .2f * side, fcx = (fx0 + fx1) * .5f, len = Mathf.Abs(fx1 - fx0);
                var surface = Primitive(root, PrimitiveType.Cube, "PollutedWaterSurface", new Vector3(fcx, .16f, DoorZ), new Vector3(len, .035f, WingWidth - .3f), waterMat);
                Object.DestroyImmediate(surface.GetComponent<Collider>());
                if (surface.GetComponent<Renderer>().sharedMaterial != null) surface.AddComponent<WaterSurfaceMotion>().surface = surface.GetComponent<Renderer>();
                var zone = new GameObject("WaterZone_EastGallery");
                zone.transform.SetParent(root, false);
                zone.transform.localPosition = new Vector3(fcx, .18f, DoorZ);
                var box = zone.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(len, .7f, WingWidth - .3f);
                var body = zone.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                zone.AddComponent<WaterZone>();
            }
            return root;
        }

        static void HideArtInDoorways()
        {
            var art = GameObject.Find("ArtPass");
            if (art == null) return;
            foreach (int side in new[] { -1, 1 })
            {
                var door = new Bounds(new Vector3(RoomHalf * side, 1.5f, DoorZ), new Vector3(1.4f, 3f, DoorWidth));
                foreach (var r in art.GetComponentsInChildren<Renderer>(true))
                    if (r.enabled && door.Intersects(r.bounds) && !r.name.EndsWith("_ID")) r.enabled = false;
            }
        }

        static void UpdateControlSign(Transform control)
        {
            var sign = control.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.name == "ControlSign");
            if (sign != null)
            {
                sign.text = "03 / 급수 제어실\n← 밸브 A  ·  밸브 B →  ·  메인 펌프";
                EditorUtility.SetDirty(sign);
            }
            Sign(control, "WestWingSign", "← 05 / 여과실\n밸브 A", new Vector3(-RoomHalf + .25f, 3.45f, DoorZ), -90f);
            Sign(control, "EastWingSign", "06 / 침수 배관실 →\n밸브 B", new Vector3(RoomHalf - .25f, 3.45f, DoorZ), 90f);
        }

        static void MoveValve(string name, Vector3 position, float yaw)
        {
            var valve = Object.FindObjectsByType<ValveController>().FirstOrDefault(v => v.name == name);
            if (valve == null) throw new InvalidOperationException(name + " not found.");
            var rotation = Quaternion.Euler(0, yaw, 0);
            valve.transform.SetPositionAndRotation(position, rotation);
            PrefabUtility.RecordPrefabInstancePropertyModifications(valve.transform);
            var label = GameObject.Find(name + "_ID");
            if (label != null)
            {
                label.transform.SetPositionAndRotation(position + Vector3.up * 1.5f + rotation * new Vector3(0, 0, -.12f), rotation);
                PrefabUtility.RecordPrefabInstancePropertyModifications(label.transform);
            }
            var lamp = new GameObject(name + "_Lamp").AddComponent<Light>();
            lamp.transform.position = position + rotation * new Vector3(0, 1.2f, -1.2f);
            lamp.type = LightType.Point;
            lamp.color = new Color(.35f, 1f, .85f);
            lamp.intensity = 2.2f;
            lamp.range = 5f;
            lamp.shadows = LightShadows.None;
            lamp.transform.SetParent(valve.transform.parent, true);
        }

        // ------------------------------------------------------------------ enemies

        static int BuildPacks(out int packCount)
        {
            var existing = Object.FindObjectsByType<EnemyAI>().ToDictionary(e => e.name);
            if (!existing.TryGetValue("Reservoir_Enemy_01", out var template))
                template = existing.Values.First();
            var enemyRoot = template.transform.parent;
            var created = new List<EnemyAI>();

            EnemyAI[] Pack(string prefix, IEnumerable<string> keep, Vector3[] spots, float yaw)
            {
                var members = keep.Where(existing.ContainsKey).Select(n => existing[n]).ToList();
                for (int i = 0; i < spots.Length; i++)
                {
                    var clone = Object.Instantiate(template.gameObject, enemyRoot);
                    clone.name = $"{prefix}_{i + 1:00}";
                    clone.transform.SetPositionAndRotation(spots[i], Quaternion.Euler(0, yaw + (i * 37 % 60) - 30, 0));
                    var id = clone.GetComponent<StableSaveId>(); if (id == null) id = clone.AddComponent<StableSaveId>();
                    SetString(id, "id", Guid.NewGuid().ToString("N"));
                    var ai = clone.GetComponent<EnemyAI>();
                    created.Add(ai);
                    members.Add(ai);
                }
                foreach (var ai in members)
                {
                    SetFloat(ai, "detectionRange", 14f);
                    SetFloat(ai, "loseRange", 26f);
                    SetFloat(ai, "forgetTargetAfter", 5f);
                }
                return members.ToArray();
            }

            var packs = new (string name, EnemyAI[] members)[]
            {
                ("Pack_Reservoir", Pack("Reservoir_Pack", new[] { "Reservoir_Enemy_01", "Reservoir_Enemy_02" },
                    new[] { new Vector3(2.5f, .05f, 32f), new Vector3(-1f, .05f, 35.5f) }, 180f)),
                ("Pack_Filtration", Pack("Filtration_Pack", Array.Empty<string>(),
                    new[] { new Vector3(-17f, .05f, 46.5f), new Vector3(-19.5f, .05f, 51.5f), new Vector3(-23f, .05f, 47.5f), new Vector3(-25.5f, .05f, 51f) }, 90f)),
                ("Pack_FloodedGallery", Pack("Gallery_Pack", Array.Empty<string>(),
                    new[] { new Vector3(16f, .05f, 47f), new Vector3(18.5f, .05f, 51.5f), new Vector3(21f, .05f, 46f), new Vector3(23.5f, .05f, 50.5f), new Vector3(26f, .05f, 47.5f) }, -90f)),
                ("Pack_Corridor", Pack("Corridor_Pack", new[] { "Corridor_Enemy_01", "Corridor_Enemy_02" },
                    new[] { new Vector3(1.2f, .05f, 70f), new Vector3(-1.2f, .05f, 75.5f), new Vector3(.8f, .05f, 81f) }, 180f)),
            };

            var packRoot = GameObject.Find("EnemyPacks") ?? new GameObject("EnemyPacks");
            foreach (var (name, members) in packs)
            {
                var pack = new GameObject(name).AddComponent<EnemyPack>();
                pack.transform.SetParent(packRoot.transform, false);
                var so = new SerializedObject(pack);
                var array = so.FindProperty("members");
                array.arraySize = members.Length;
                for (int i = 0; i < members.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = members[i];
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            packCount = packs.Length;

            var discovery = Object.FindAnyObjectByType<EnemyDiscovery>();
            if (discovery != null)
            {
                var so = new SerializedObject(discovery);
                var array = so.FindProperty("enemies");
                foreach (var ai in created)
                {
                    array.arraySize++;
                    array.GetArrayElementAtIndex(array.arraySize - 1).objectReferenceValue = ai;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            return created.Count;
        }

        static void Pickup(string type, Vector3 position)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Reservoir/Prefabs/Recovery/PF_" + type + ".prefab");
            if (asset == null) return;
            var parent = GameObject.Find("RecoveryPickups");
            var g = (GameObject)PrefabUtility.InstantiatePrefab(asset, SceneManager.GetActiveScene());
            if (parent != null) g.transform.SetParent(parent.transform, false);
            g.name = type + "_Wing_" + (parent != null ? parent.transform.childCount : 0);
            g.transform.position = position;
            var id = g.GetComponent<StableSaveId>(); if (id == null) id = g.AddComponent<StableSaveId>();
            SetString(id, "id", Guid.NewGuid().ToString("N"));
        }

        // ------------------------------------------------------------------ helpers

        static GameObject Primitive(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var g = GameObject.CreatePrimitive(type);
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            if (mat != null) g.GetComponent<Renderer>().sharedMaterial = mat;
            return g;
        }

        static GameObject Cube(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat) =>
            Primitive(parent, PrimitiveType.Cube, name, pos, scale, mat);

        static void Fixture(Transform parent, Vector3 pos, Color color, float intensity, float range)
        {
            var housing = Cube(parent, "LightHousing", pos + Vector3.up * .1f, new Vector3(1.2f, .14f, .28f), metalMat);
            Object.DestroyImmediate(housing.GetComponent<Collider>());
            var strip = Cube(parent, "LightStrip", pos, new Vector3(1f, .05f, .2f), lightMat);
            Object.DestroyImmediate(strip.GetComponent<Collider>());
            var g = new GameObject("FacilityLight");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos - Vector3.up * .2f;
            var l = g.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        static void Sign(Transform parent, string name, string content, Vector3 pos, float yaw)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            var t = g.AddComponent<TextMeshPro>();
            if (font != null) t.font = font;
            t.fontSize = 1.8f;
            t.text = content;
            t.alignment = TextAlignmentOptions.Center;
            t.color = new Color(.7f, .95f, .9f);
            t.rectTransform.sizeDelta = new Vector2(3.2f, .6f);
            t.textWrappingMode = TextWrappingModes.Normal;
        }

        static void SetFloat(Object target, string field, float value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) throw new InvalidOperationException($"{target.GetType().Name}.{field} not found.");
            p.floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }

        static void SetInt(Object target, string field, int value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) throw new InvalidOperationException($"{target.GetType().Name}.{field} not found.");
            p.intValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }

        static void SetString(Object target, string field, string value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).stringValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }
    }
}
#endif
