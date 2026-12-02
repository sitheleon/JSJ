using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using Unity.AI.Navigation;

namespace Reservoir.Editor
{
    public static class EnvironmentPrototypeBuilder
    {
        private const string ScenePath = "Assets/Scenes/Prototype_FPS.unity";
        private const string PlayerPrefabPath = "Assets/Reservoir/Prefabs/FirstPersonPlayer.prefab";
        private const string HudPrefabPath = "Assets/Reservoir/Prefabs/CombatHUD.prefab";
        private const string TargetPrefabPath = "Assets/Reservoir/Prefabs/CombatTarget.prefab";
        private const string EnemyPrefabPath = "Assets/Reservoir/Prefabs/FloodedPursuer.prefab";

        [MenuItem("Reservoir/Install Stage 3 Environment")]
        public static void Install()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode before building.");
            if (SceneManager.GetActiveScene().path != ScenePath)
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            UpdatePlayerPrefab();
            UpdateHudPrefab();
            GameObject playerObject = GameObject.Find("FirstPersonPlayer");
            if (playerObject == null) throw new InvalidOperationException("FirstPersonPlayer missing from scene.");
            var player = playerObject.GetComponent<ReservoirFirstPersonController>();
            var playerHealth = playerObject.GetComponent<PlayerHealth>();
            if (playerHealth == null) playerHealth = Undo.AddComponent<PlayerHealth>(playerObject);

            var hud = GameObject.Find("CombatHUD").GetComponent<CombatHUD>();
            SetObject(hud, "playerHealth", playerHealth);
            SetObject(hud, "weapon", playerObject.GetComponent<PlayerWeapon>());
            EditorUtility.SetDirty(hud);

            var env = GameObject.Find("Stage3Environment");
            if (env == null) env = new GameObject("Stage3Environment");
            else DestroyChildren(env.transform);

            var waterMaterial = EnsureWaterMaterial();
            var surface = CreateWater(env.transform, waterMaterial);
            CreateZone(env.transform, "WaterZone_West", new Vector3(5f, 0f, 6f), new Vector3(6.8f, 2.5f, 14f));
            CreateZone(env.transform, "WaterZone_East", new Vector3(9.5f, 0f, 6f), new Vector3(6.8f, 2.5f, 14f));

            var navigationObject = GameObject.Find("Navigation");
            if (navigationObject != null) UnityEngine.Object.DestroyImmediate(navigationObject);
            navigationObject = new GameObject("Navigation");
            Undo.RegisterCreatedObjectUndo(navigationObject, "Create Navigation Surface");
            var navSurface = navigationObject.AddComponent<NavMeshSurface>();
            navSurface.collectObjects = CollectObjects.All;
            navSurface.useGeometry = NavMeshCollectGeometry.RenderMeshes;
            navSurface.layerMask = ~(1 << 2);
            navSurface.BuildNavMesh();
            if (navSurface.navMeshData == null || NavMesh.CalculateTriangulation().vertices.Length == 0)
                throw new InvalidOperationException("NavMeshSurface produced no navigable geometry.");

            CreateEnemyPrefab();
            var enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
            var enemies = GameObject.Find("Stage3Enemies");
            if (enemies != null) UnityEngine.Object.DestroyImmediate(enemies);
            enemies = new GameObject("Stage3Enemies");
            Undo.RegisterCreatedObjectUndo(enemies, "Create Stage 3 Enemies");
            SpawnEnemy(enemyPrefab, enemies.transform, new Vector3(-7f, 0f, 10f), "FloodedPursuer_Land", player, playerHealth);
            SpawnEnemy(enemyPrefab, enemies.transform, new Vector3(8.5f, 0f, 10f), "FloodedPursuer_Water", player, playerHealth);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            Debug.Log($"[Stage3] Installed: NavMesh vertices={NavMesh.CalculateTriangulation().vertices.Length}, WaterZones=2, enemies=2, playerHealth=100.");
        }

        private static void UpdatePlayerPrefab()
        {
            var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                var health = root.GetComponent<PlayerHealth>() ?? root.AddComponent<PlayerHealth>();
                SetObject(health, "movement", root.GetComponent<ReservoirFirstPersonController>());
                SetObject(health, "weapon", root.GetComponent<PlayerWeapon>());
                SetObject(root.GetComponent<PlayerWeapon>(), "playerHealth", health);
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void UpdateHudPrefab()
        {
            var root = PrefabUtility.LoadPrefabContents(HudPrefabPath);
            try
            {
                var hud = root.GetComponent<CombatHUD>();
                TMP_FontAsset font = TMP_Settings.defaultFontAsset;
                if (font == null) throw new InvalidOperationException("TMP default font asset is missing.");
                var flash = Find(root.transform, "DamageFlash");
                if (flash == null)
                {
                    flash = new GameObject("DamageFlash", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    flash.transform.SetParent(root.transform, false);
                    flash.transform.SetAsFirstSibling();
                }
                var flashRect = (RectTransform)flash.transform;
                Stretch(flashRect);
                var flashImage = flash.GetComponent<Image>();
                flashImage.color = new Color(.55f, .015f, .02f, 0f);
                flashImage.raycastTarget = false;

                var healthPanel = Find(root.transform, "HealthPanel");
                if (healthPanel == null) healthPanel = MakePanel(root.transform, "HealthPanel", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(22f, 24f), new Vector2(260f, 86f), new Color(.035f, .055f, .052f, .88f));
                MakeText(healthPanel.transform, "HealthLabel", "CONDITION", font, 14, new Vector2(0f, .52f), new Vector2(1f, 1f), new Vector2(18f, -6f), new Vector2(-24f, -8f), TextAlignmentOptions.Left);
                var healthText = MakeText(healthPanel.transform, "HealthValue", "HP 100 / 100", font, 27, new Vector2(0f, 0f), new Vector2(1f, .68f), new Vector2(18f, 6f), new Vector2(-24f, -4f), TextAlignmentOptions.Left);

                var deathPanel = Find(root.transform, "DeathPanel");
                if (deathPanel == null) deathPanel = MakePanel(root.transform, "DeathPanel", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(.015f, .008f, .01f, .88f));
                var deathText = Find(deathPanel.transform, "DeathText")?.GetComponent<TMP_Text>();
                if (deathText == null) deathText = MakeText(deathPanel.transform, "DeathText", "YOU ARE DEAD", font, 42, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAlignmentOptions.Center);
                deathPanel.SetActive(false);

                SetObject(hud, "healthText", healthText);
                SetObject(hud, "deathPanel", deathPanel);
                SetObject(hud, "deathText", deathText);
                SetObject(hud, "damageFlash", flashImage);
                PrefabUtility.SaveAsPrefabAsset(root, HudPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static Material EnsureWaterMaterial()
        {
            const string folder = "Assets/Reservoir/Materials";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Reservoir", "Materials");
            const string path = folder + "/FloodedWater.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", new Color(.08f, .42f, .48f, .42f));
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_ZWrite", 0f);
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            EditorUtility.SetDirty(material);
            return material;
        }

        private static GameObject CreateWater(Transform parent, Material material)
        {
            var water = GameObject.CreatePrimitive(PrimitiveType.Cube);
            water.name = "FloodedWaterSurface";
            water.layer = 2;
            water.transform.SetParent(parent, false);
            water.transform.position = new Vector3(7.25f, .27f, 6f);
            water.transform.localScale = new Vector3(10.5f, .05f, 14f);
            UnityEngine.Object.DestroyImmediate(water.GetComponent<Collider>());
            var renderer = water.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return water;
        }

        private static void CreateZone(Transform parent, string name, Vector3 position, Vector3 size)
        {
            var zone = new GameObject(name);
            zone.transform.SetParent(parent, false);
            zone.transform.position = position;
            var box = zone.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 1.25f, 0f);
            box.size = size;
            zone.AddComponent<WaterZone>();
        }

        private static void CreateEnemyPrefab()
        {
            var root = PrefabUtility.LoadPrefabContents(TargetPrefabPath);
            try
            {
                root.name = "FloodedPursuer";
                var health = root.GetComponent<EnemyHealth>();
                SetBool(health, "disableOnDeath", false);
                var agent = root.GetComponent<NavMeshAgent>();
                if (agent == null) agent = root.AddComponent<NavMeshAgent>();
                agent.speed = 1.5f;
                agent.angularSpeed = 180f;
                agent.acceleration = 6f;
                agent.radius = .3f;
                agent.height = 2f;
                agent.stoppingDistance = 1.6f;
                agent.autoBraking = true;
                var trigger = root.GetComponent<CapsuleCollider>();
                if (trigger == null) trigger = root.AddComponent<CapsuleCollider>();
                trigger.isTrigger = true;
                trigger.radius = .28f;
                trigger.height = 1.9f;
                trigger.center = new Vector3(0f, .95f, 0f);
                var body = root.GetComponent<Rigidbody>();
                if (body == null) body = root.AddComponent<Rigidbody>();
                if (body == null) throw new InvalidOperationException("Could not add Rigidbody to enemy prefab root.");
                body.isKinematic = true;
                body.useGravity = false;
                var ai = root.GetComponent<EnemyAI>() ?? root.AddComponent<EnemyAI>();
                SetObject(ai, "agent", agent);
                SetObject(ai, "health", health);
                PrefabUtility.SaveAsPrefabAsset(root, EnemyPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void SpawnEnemy(GameObject prefab, Transform parent, Vector3 position, string name, ReservoirFirstPersonController player, PlayerHealth health)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, SceneManager.GetActiveScene());
            instance.name = name;
            instance.transform.SetParent(parent, true);
            instance.transform.position = position;
            var ai = instance.GetComponent<EnemyAI>();
            SetObject(ai, "player", player.transform);
            SetObject(ai, "playerHealth", health);
        }

        private static GameObject MakePanel(Transform parent, string name, Vector2 min, Vector2 max, Vector2 anchored, Vector2 size, Color color)
        {
            var panel = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            panel.transform.SetParent(parent, false);
            var rect = (RectTransform)panel.transform;
            rect.anchorMin = min; rect.anchorMax = max; rect.pivot = min;
            rect.anchoredPosition = anchored; rect.sizeDelta = size;
            var image = panel.GetComponent<Image>();
            image.color = color; image.raycastTarget = false;
            return panel;
        }

        private static TMP_Text MakeText(Transform parent, string name, string value, TMP_FontAsset font, float size, Vector2 min, Vector2 max, Vector2 anchored, Vector2 delta, TextAlignmentOptions alignment)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = min; rect.anchorMax = max; rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = anchored; rect.sizeDelta = delta;
            var text = go.GetComponent<TextMeshProUGUI>();
            text.font = font; text.fontSize = size; text.text = value; text.color = new Color(.82f, .9f, .84f);
            text.alignment = alignment; text.raycastTarget = false;
            return text;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
        }

        private static GameObject Find(Transform root, string name)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == name) return child.gameObject;
            return null;
        }

        private static void SetObject(UnityEngine.Object target, string field, UnityEngine.Object value)
        {
            if (target == null) return;
            var serialized = new SerializedObject(target);
            var property = serialized.FindProperty(field);
            if (property != null) property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetBool(UnityEngine.Object target, string field, bool value)
        {
            var serialized = new SerializedObject(target);
            var property = serialized.FindProperty(field);
            if (property != null) property.boolValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void DestroyChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; --i)
                UnityEngine.Object.DestroyImmediate(parent.GetChild(i).gameObject);
        }
    }
}