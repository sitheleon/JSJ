using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Reservoir.Editor
{
    public static class CombatPrototypeBuilder
    {
        private const string Root = "Assets/Reservoir";
        private const string PlayerPath = Root + "/Prefabs/FirstPersonPlayer.prefab";

        [MenuItem("Reservoir/Install Combat Prototype")]
        public static void Install()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Use Edit Mode.");
            var scene = SceneManager.GetActiveScene();
            if (scene.path != FpsPrototypeBuilder.ScenePath)
                throw new InvalidOperationException("Open Prototype_FPS first.");
            var player = UnityEngine.Object.FindAnyObjectByType<ReservoirFirstPersonController>();
            if (player == null || player.PlayerCamera == null)
                throw new InvalidOperationException("The existing FPS player and camera are required.");
            if (TMPro.TMP_Settings.defaultFontAsset == null)
                throw new InvalidOperationException("Import TMP Essentials before building the HUD.");

            var steel = MakeMaterial("Pistol Steel", new Color(.12f, .15f, .17f), .65f);
            var grip = MakeMaterial("Pistol Grip", new Color(.055f, .065f, .07f), .05f);
            var brass = MakeMaterial("Combat Accent", new Color(.7f, .42f, .11f), .4f);
            var body = MakeMaterial("Target Body", new Color(.47f, .22f, .14f), .1f);
            var head = MakeMaterial("Target Head", new Color(.72f, .73f, .63f), .1f);
            var flash = MakeMaterial("Muzzle Glow", new Color(1f, .7f, .17f), 0f, true);
            var pistol = MakePistol(steel, grip, brass, flash);
            var target = MakeTarget(body, head);

            // Edit the existing prefab through Unity's prefab API; retain all FPS components.
            var contents = PrefabUtility.LoadPrefabContents(PlayerPath);
            try
            {
                var fps = contents.GetComponent<ReservoirFirstPersonController>();
                var camera = contents.GetComponentInChildren<Camera>();
                var ammo = contents.GetComponent<WeaponAmmo>() ?? contents.AddComponent<WeaponAmmo>();
                var weapon = contents.GetComponent<PlayerWeapon>() ?? contents.AddComponent<PlayerWeapon>();
                // Sound is optional. Reuse an authored AudioSource without forcing one on the prefab.
                var audio = contents.GetComponent<AudioSource>();
                if (audio != null)
                {
                    audio.playOnAwake = false;
                    audio.spatialBlend = 0f;
                    audio.volume = .35f;
                }
                var model = camera.transform.Find("PrototypePistol");
                if (model == null)
                {
                    model = ((GameObject)PrefabUtility.InstantiatePrefab(pistol, camera.transform)).transform;
                    model.name = "PrototypePistol";
                    model.localPosition = new Vector3(.24f, -.25f, .38f);
                    model.localRotation = Quaternion.Euler(0f, -3f, 0f);
                }
                Ref(weapon, "player", fps);
                Ref(weapon, "ammo", ammo);
                Ref(weapon, "aimCamera", camera);
                Ref(weapon, "viewModel", model);
                Ref(weapon, "muzzleFlash", model.Find("MuzzleFlash").gameObject);
                Ref(weapon, "audioSource", audio);
                PrefabUtility.SaveAsPrefabAsset(contents, PlayerPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }

            var hudAsset = MakeHUD();
            var hud = UnityEngine.Object.FindAnyObjectByType<CombatHUD>();
            if (hud == null) hud = ((GameObject)PrefabUtility.InstantiatePrefab(hudAsset, scene)).GetComponent<CombatHUD>();
            Ref(hud, "ammo", player.GetComponent<WeaponAmmo>());
            Ref(hud, "weapon", player.GetComponent<PlayerWeapon>());

            var targets = GameObject.Find("CombatTargets")?.transform ?? new GameObject("CombatTargets").transform;
            var positions = new[] { new Vector3(-3f, 0f, 4f), new Vector3(0f, 0f, 7f), new Vector3(3f, 0f, 5f) };
            for (int i = 0; i < positions.Length; i++)
            {
                string name = "Target_" + (i + 1).ToString("00");
                if (targets.Find(name) != null) continue;
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(target, targets);
                instance.name = name;
                instance.transform.localPosition = positions[i];
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Scene save failed.");
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = player.gameObject;
        }

        private static GameObject MakePistol(Material steel, Material grip, Material accent, Material flash)
        {
            string path = Root + "/Prefabs/PrototypePistol.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;
            var root = new GameObject("PrototypePistol");
            try
            {
                root.layer = 2; // Ignore Raycast; all view-model colliders are also removed.
                Part(root.transform, "Slide", PrimitiveType.Cube, new Vector3(0, 0, .1f), new Vector3(.115f, .105f, .4f), steel, false);
                var handle = Part(root.transform, "Grip", PrimitiveType.Cube, new Vector3(0, -.13f, -.025f), new Vector3(.1f, .22f, .13f), grip, false);
                handle.transform.localRotation = Quaternion.Euler(-12, 0, 0);
                Part(root.transform, "Frame", PrimitiveType.Cube, new Vector3(0, -.065f, .12f), new Vector3(.105f, .04f, .28f), steel, false);
                Part(root.transform, "GuardBottom", PrimitiveType.Cube, new Vector3(0, -.15f, .12f), new Vector3(.04f, .018f, .14f), steel, false);
                Part(root.transform, "GuardFront", PrimitiveType.Cube, new Vector3(0, -.11f, .19f), new Vector3(.04f, .09f, .018f), steel, false);
                Part(root.transform, "RearSight", PrimitiveType.Cube, new Vector3(0, .064f, -.06f), new Vector3(.08f, .025f, .03f), accent, false);
                Part(root.transform, "FrontSight", PrimitiveType.Cube, new Vector3(0, .064f, .25f), new Vector3(.025f, .025f, .025f), accent, false);
                var barrel = Part(root.transform, "Barrel", PrimitiveType.Cylinder, new Vector3(0, 0, .3f), new Vector3(.055f, .07f, .055f), grip, false);
                barrel.transform.localRotation = Quaternion.Euler(90, 0, 0);
                var muzzle = Part(root.transform, "MuzzleFlash", PrimitiveType.Sphere, new Vector3(0, 0, .43f), new Vector3(.12f, .12f, .2f), flash, false);
                var light = muzzle.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, .65f, .22f);
                light.range = 2.5f;
                light.intensity = 2f;
                light.shadows = LightShadows.None;
                muzzle.SetActive(false);
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static GameObject MakeTarget(Material bodyMaterial, Material headMaterial)
        {
            string path = Root + "/Prefabs/CombatTarget.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;
            var root = new GameObject("CombatTarget");
            try
            {
                var health = root.AddComponent<EnemyHealth>();
                // Capsule top = 1.40m. Sphere bottom = 1.49m: no body overlap at head height.
                var body = Part(root.transform, "Body", PrimitiveType.Capsule, new Vector3(0, .72f, 0), new Vector3(.65f, .68f, .4f), bodyMaterial, true);
                var head = Part(root.transform, "Head", PrimitiveType.Sphere, new Vector3(0, 1.75f, 0), Vector3.one * .52f, headMaterial, true);
                var bodyHitbox = body.AddComponent<EnemyHitbox>();
                var headHitbox = head.AddComponent<EnemyHitbox>();
                Ref(bodyHitbox, "owner", health);
                Ref(headHitbox, "owner", health);
                var serialized = new SerializedObject(headHitbox);
                serialized.FindProperty("region").enumValueIndex = (int)HitRegion.Head;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static GameObject MakeHUD()
        {
            string path = Root + "/Prefabs/CombatHUD.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;
            var root = new GameObject("CombatHUD", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            try
            {
                root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                root.GetComponent<Canvas>().sortingOrder = 20;
                var scaler = root.GetComponent<UnityEngine.UI.CanvasScaler>();
                scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = .5f;
                var hud = root.AddComponent<CombatHUD>();
                var arms = new UnityEngine.UI.Image[4];
                Vector2[] offsets = { new Vector2(-6,0), new Vector2(6,0), new Vector2(0,-6), new Vector2(0,6) };
                for (int i = 0; i < 4; i++)
                {
                    var arm = UI("Crosshair" + i, root.transform, new Vector2(.5f,.5f), offsets[i], i < 2 ? new Vector2(6,2) : new Vector2(2,6));
                    arms[i] = arm.gameObject.AddComponent<UnityEngine.UI.Image>();
                    arms[i].color = new Color(.86f, .92f, .88f);
                    arms[i].raycastTarget = false;
                }
                var panel = UI("AmmoPanel", root.transform, new Vector2(1,0), new Vector2(-36,36), new Vector2(250,128));
                var background = panel.gameObject.AddComponent<UnityEngine.UI.Image>();
                background.color = new Color(.025f,.045f,.048f,.92f);
                background.raycastTarget = false;
                var line = UI("Accent", panel, new Vector2(0,1), Vector2.zero, new Vector2(250,2)).gameObject.AddComponent<UnityEngine.UI.Image>();
                line.color = new Color(.75f,.56f,.25f);
                line.raycastTarget = false;
                Text("WeaponLabel", panel, new Vector2(1,0), new Vector2(-18,94), new Vector2(214,20), "PISTOL / 01     [R] RELOAD", 14, new Color(.63f,.72f,.69f));
                var ammo = Text("Ammo", panel, new Vector2(1,0), new Vector2(-18,35), new Vector2(214,54), "8 / 24", 44, new Color(.91f,.94f,.9f));
                var reload = Text("Reload", panel, new Vector2(1,0), new Vector2(-18,12), new Vector2(214,20), "", 17, new Color(.95f,.68f,.3f));
                Ref(hud, "ammoText", ammo);
                Ref(hud, "reloadText", reload);
                var serialized = new SerializedObject(hud);
                var array = serialized.FindProperty("crosshair");
                array.arraySize = arms.Length;
                for (int i = 0; i < arms.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = arms[i];
                serialized.ApplyModifiedPropertiesWithoutUndo();
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static RectTransform UI(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static TMPro.TextMeshProUGUI Text(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, string text, float fontSize, Color color)
        {
            var label = UI(name, parent, anchor, position, size).gameObject.AddComponent<TMPro.TextMeshProUGUI>();
            label.font = TMPro.TMP_Settings.defaultFontAsset;
            label.text = text;
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = TMPro.TextAlignmentOptions.MidlineRight;
            label.raycastTarget = false;
            label.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            return label;
        }

        private static GameObject Part(Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 scale, Material material, bool collider)
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider)
            {
                UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
                part.layer = 2;
                part.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return part;
        }

        private static Material MakeMaterial(string name, Color color, float metallic, bool glow = false)
        {
            string path = Root + "/Materials/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var material = new Material(Shader.Find(glow ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit"));
            material.name = name;
            material.SetColor("_BaseColor", color);
            if (!glow)
            {
                material.SetFloat("_Metallic", metallic);
                material.SetFloat("_Smoothness", .35f);
            }
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void Ref(UnityEngine.Object target, string name, UnityEngine.Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(name).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
