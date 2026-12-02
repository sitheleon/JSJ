using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using UnityEngine.TextCore.LowLevel;

namespace Reservoir.Editor
{
    public static class SurvivalPrototypeBuilder
    {
        private const string ScenePath = "Assets/Scenes/Prototype_FPS.unity";
        private const string PlayerPrefabPath = "Assets/Reservoir/Prefabs/FirstPersonPlayer.prefab";
        private const string HudPrefabPath = "Assets/Reservoir/Prefabs/CombatHUD.prefab";
        private const string ItemFolder = "Assets/Reservoir/Prefabs/Recovery";
        private const string MaterialFolder = "Assets/Reservoir/Materials";

        [MenuItem("Reservoir/Install Step 04 Survival System")]
        public static void Install()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode before installing Step 04.");
            if (SceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath);
            EnsureFolder("Assets/Reservoir", "Prefabs");
            EnsureFolder("Assets/Reservoir/Prefabs", "Recovery");
            EnsureFolder("Assets/Reservoir", "Materials");
            EnsureFolder("Assets/Reservoir", "Fonts");

            UpdatePlayerPrefab();
            UpdateHudPrefab();
            var playerObject = GameObject.Find("FirstPersonPlayer");
            if (playerObject == null) throw new InvalidOperationException("FirstPersonPlayer is missing.");
            var movement = playerObject.GetComponent<ReservoirFirstPersonController>();
            var health = playerObject.GetComponent<PlayerHealth>();
            if (health == null) health = playerObject.AddComponent<PlayerHealth>();
            var hydration = playerObject.GetComponent<PlayerHydration>();
            if (hydration == null) hydration = playerObject.AddComponent<PlayerHydration>();
            var interactor = playerObject.GetComponent<PlayerInteractor>();
            if (interactor == null) interactor = playerObject.AddComponent<PlayerInteractor>();
            SetObject(movement, "hydration", hydration);
            SetObject(hydration, "health", health);

            var hudObject = GameObject.Find("CombatHUD");
            var hud = hudObject.GetComponent<CombatHUD>();
            SetObject(hud, "ammo", playerObject.GetComponent<WeaponAmmo>());
            SetObject(hud, "weapon", playerObject.GetComponent<PlayerWeapon>());
            SetObject(hud, "playerHealth", health);
            SetObject(hud, "hydration", hydration);
            SetHudReferences(hud, hudObject.transform);
            SetObject(interactor, "movement", movement);
            SetObject(interactor, "health", health);
            SetObject(interactor, "hydration", hydration);
            SetObject(interactor, "hud", hud);

            CreateItemPrefabs();
            SpawnItems();
            PrefabUtility.RecordPrefabInstancePropertyModifications(hud);
            PrefabUtility.RecordPrefabInstancePropertyModifications(interactor);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            Debug.Log("[Step04] Survival system installed; player, hydration, interaction HUD and seven recovery pickups wired.");
        }

        private static void UpdatePlayerPrefab()
        {
            var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                var movement = root.GetComponent<ReservoirFirstPersonController>();
                var health = root.GetComponent<PlayerHealth>();
                if (health == null) health = root.AddComponent<PlayerHealth>();
                var hydration = root.GetComponent<PlayerHydration>();
                if (hydration == null) hydration = root.AddComponent<PlayerHydration>();
                var interactor = root.GetComponent<PlayerInteractor>();
                if (interactor == null) interactor = root.AddComponent<PlayerInteractor>();
                SetObject(movement, "hydration", hydration);
                SetObject(health, "movement", movement);
                SetObject(health, "weapon", root.GetComponent<PlayerWeapon>());
                SetObject(hydration, "health", health);
                SetObject(interactor, "movement", movement);
                SetObject(interactor, "health", health);
                SetObject(interactor, "hydration", hydration);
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
                var font = TMP_Settings.defaultFontAsset;
                if (font == null) throw new InvalidOperationException("TMP default font is unavailable.");
                var koreanFont = EnsureKoreanFont();

                var damage = EnsureImage(root.transform, "DamageFlash", new Color(.55f, .015f, .02f, 0f));
                Stretch((RectTransform)damage.transform);
                damage.transform.SetAsFirstSibling();

                var healthPanel = EnsurePanel(root.transform, "HealthPanel", new Vector2(0, 0), new Vector2(22, 24), new Vector2(260, 86), new Color(.035f, .055f, .052f, .88f));
                var healthLabel = EnsureText(healthPanel.transform, "HealthLabel", "CONDITION", font, 14);
                SetRect(healthLabel.rectTransform, new Vector2(0, .52f), new Vector2(1, 1), new Vector2(18, -6), new Vector2(-24, -8), new Vector2(0, .5f));
                healthLabel.alignment = TextAlignmentOptions.Left;
                var healthText = EnsureText(healthPanel.transform, "HealthValue", "HP: 100 / 100", font, 25);
                SetRect(healthText.rectTransform, new Vector2(0, 0), new Vector2(1, .68f), new Vector2(18, 6), new Vector2(-24, -4), new Vector2(0, .5f));
                healthText.alignment = TextAlignmentOptions.Left;

                var hydrationPanel = EnsurePanel(root.transform, "HydrationPanel", new Vector2(0, 0), new Vector2(22, 120), new Vector2(286, 94), new Color(.035f, .055f, .052f, .88f));
                var hydrationText = EnsureText(hydrationPanel.transform, "HydrationValue", "HYDRATION: 100 / 100", font, 18);
                SetRect(hydrationText.rectTransform, new Vector2(0, .48f), new Vector2(1, 1), new Vector2(14, -7), new Vector2(-28, -8), new Vector2(0, .5f));
                hydrationText.alignment = TextAlignmentOptions.Left;
                var barBack = EnsureImage(hydrationPanel.transform, "HydrationBarBack", new Color(.08f, .12f, .14f, .95f));
                SetRect((RectTransform)barBack.transform, new Vector2(0, 0), new Vector2(1, .42f), new Vector2(14, 12), new Vector2(-28, -12), new Vector2(0, .5f));
                var hydrationFill = EnsureImage(hydrationPanel.transform, "HydrationBarFill", new Color(.1f, .65f, .95f, 1f));
                SetRect((RectTransform)hydrationFill.transform, new Vector2(0, 0), new Vector2(1, .42f), new Vector2(14, 12), new Vector2(-28, -12), new Vector2(0, .5f));
                hydrationFill.type = Image.Type.Filled;
                hydrationFill.fillMethod = Image.FillMethod.Horizontal;
                hydrationFill.fillOrigin = (int)Image.OriginHorizontal.Left;
                hydrationFill.fillAmount = 1f;
                var low = EnsureText(hydrationPanel.transform, "LowHydrationWarning", "LOW HYDRATION", font, 14);
                SetRect(low.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 111), new Vector2(260, 24), new Vector2(.5f, 0));
                low.alignment = TextAlignmentOptions.Center;
                low.color = new Color(1f, .28f, .18f);
                low.gameObject.SetActive(false);

                var vignette = new Image[4];
                vignette[0] = EnsureImage(root.transform, "HydrationEdgeTop", new Color(.65f, .03f, .02f, .06f));
                SetRect((RectTransform)vignette[0].transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 0), new Vector2(0, 16), new Vector2(.5f, 1));
                vignette[1] = EnsureImage(root.transform, "HydrationEdgeBottom", new Color(.65f, .03f, .02f, .06f));
                SetRect((RectTransform)vignette[1].transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 16), new Vector2(.5f, 0));
                vignette[2] = EnsureImage(root.transform, "HydrationEdgeLeft", new Color(.65f, .03f, .02f, .06f));
                SetRect((RectTransform)vignette[2].transform, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0), new Vector2(16, 0), new Vector2(0, .5f));
                vignette[3] = EnsureImage(root.transform, "HydrationEdgeRight", new Color(.65f, .03f, .02f, .06f));
                SetRect((RectTransform)vignette[3].transform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 0), new Vector2(16, 0), new Vector2(1, .5f));
                foreach (var image in vignette) image.gameObject.SetActive(false);

                var prompt = EnsureText(root.transform, "InteractionPrompt", "", font, 22);
                SetRect(prompt.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 90), new Vector2(520, 38), new Vector2(.5f, 0));
                prompt.font = koreanFont;
                prompt.alignment = TextAlignmentOptions.Center;
                prompt.color = new Color(.92f, .96f, .91f);
                prompt.gameObject.SetActive(false);

                var message = EnsureText(root.transform, "ItemMessage", "", font, 20);
                SetRect(message.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 142), new Vector2(600, 36), new Vector2(.5f, 0));
                message.font = koreanFont;
                message.alignment = TextAlignmentOptions.Center;
                message.gameObject.SetActive(false);

                var deathPanel = Find(root.transform, "DeathPanel");
                var deathText = deathPanel != null ? EnsureText(deathPanel.transform, "DeathText", "YOU ARE DEAD", font, 42) : null;
                if (deathText != null)
                {
                    SetRect(deathText.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(.5f, .5f));
                    deathText.alignment = TextAlignmentOptions.Center;
                }

                SetObject(hud, "healthText", healthText);
                SetObject(hud, "hydrationText", hydrationText);
                SetObject(hud, "hydrationFill", hydrationFill);
                SetObject(hud, "lowHydrationText", low);
                SetArray(hud, "hydrationVignette", vignette);
                SetObject(hud, "interactionText", prompt);
                SetObject(hud, "itemMessageText", message);
                SetObject(hud, "damageFlash", damage);
                SetObject(hud, "deathPanel", deathPanel);
                SetObject(hud, "deathText", deathText);
                PrefabUtility.SaveAsPrefabAsset(root, HudPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static TMP_FontAsset EnsureKoreanFont()
        {
            const string path = "Assets/Reservoir/Fonts/SurvivalKoreanSDF.asset";
            var fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (fontAsset != null) return fontAsset;

            var sourceFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Reservoir/Fonts/MalgunGothic.ttf");
            if (sourceFont == null) throw new InvalidOperationException("Malgun Gothic font asset is missing.");
            fontAsset = TMP_FontAsset.CreateFontAsset(sourceFont, 40, 9, GlyphRenderMode.SDFAA,
                2048, 2048, AtlasPopulationMode.Dynamic, true);
            if (fontAsset == null) throw new InvalidOperationException("Could not generate TMP Korean font asset.");
            fontAsset.name = "SurvivalKoreanSDF";
            AssetDatabase.CreateAsset(fontAsset, path);
            if (fontAsset.material != null && !AssetDatabase.Contains(fontAsset.material))
                AssetDatabase.AddObjectToAsset(fontAsset.material, path);
            foreach (var atlas in fontAsset.atlasTextures)
                if (atlas != null && !AssetDatabase.Contains(atlas))
                    AssetDatabase.AddObjectToAsset(atlas, path);

            const string koreanGlyphs = "물병획득수분량이가득차있습니다체력이회복할수없습니다사용할수없는아이템입니다박카스비타";
            if (!fontAsset.TryAddCharacters(koreanGlyphs, out string missing, true) && !string.IsNullOrEmpty(missing))
                Debug.LogWarning("Some Korean HUD characters are absent from Malgun Gothic: " + missing);
            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            return fontAsset;
        }

        private static void CreateItemPrefabs()
        {
            CreatePickup(RecoveryItemType.WaterBottle, "PF_WaterBottle", new Color(.12f, .55f, .95f, .48f), new Color(.28f, .8f, 1f), true);
            CreatePickup(RecoveryItemType.Bacchus, "PF_Bacchus", new Color(.23f, .075f, .025f), new Color(1f, .78f, .12f), false);
            CreatePickup(RecoveryItemType.Vita500, "PF_Vita500", new Color(1f, .3f, .035f), new Color(1f, .88f, .45f), false);
        }

        private static void CreatePickup(RecoveryItemType type, string prefabName, Color bodyColor, Color accentColor, bool transparent)
        {
            string prefabPath = ItemFolder + "/" + prefabName + ".prefab";
            var root = new GameObject(prefabName);
            try
            {
                var pickupCollider = root.AddComponent<BoxCollider>();
                pickupCollider.center = new Vector3(0f, .82f, 0f);
                pickupCollider.size = new Vector3(.58f, 1.8f, .58f);
                var pickup = root.AddComponent<RecoveryPickup>();
                var pickupData = new SerializedObject(pickup);
                pickupData.FindProperty("itemType").enumValueIndex = (int)type;
                pickupData.FindProperty("recoveryAmount").floatValue = type == RecoveryItemType.Vita500 ? 25f : 35f;
                pickupData.ApplyModifiedPropertiesWithoutUndo();
                root.AddComponent<PickupVisual>();

                var bodyMat = MakeMaterial(prefabName + "_Body", bodyColor, transparent);
                var accentMat = MakeMaterial(prefabName + "_Accent", accentColor, false);
                var labelMat = MakeMaterial(prefabName + "_Label", accentColor, false);

                if (type == RecoveryItemType.WaterBottle)
                {
                    AddPrimitive(root.transform, PrimitiveType.Cylinder, "BottleBody", new Vector3(0, .56f, 0), new Vector3(.19f, .38f, .19f), bodyMat);
                    AddPrimitive(root.transform, PrimitiveType.Cylinder, "BottleNeck", new Vector3(0, .98f, 0), new Vector3(.095f, .09f, .095f), bodyMat);
                    AddPrimitive(root.transform, PrimitiveType.Cylinder, "BlueCap", new Vector3(0, 1.09f, 0), new Vector3(.11f, .07f, .11f), accentMat);
                    AddPrimitive(root.transform, PrimitiveType.Cylinder, "BottleLabel", new Vector3(0, .53f, 0), new Vector3(.196f, .12f, .196f), labelMat);
                }
                else if (type == RecoveryItemType.Bacchus)
                {
                    AddPrimitive(root.transform, PrimitiveType.Cylinder, "AmberBottle", new Vector3(0, .52f, 0), new Vector3(.16f, .34f, .16f), bodyMat);
                    AddPrimitive(root.transform, PrimitiveType.Sphere, "BottleShoulder", new Vector3(0, .84f, 0), new Vector3(.16f, .14f, .16f), bodyMat);
                    AddPrimitive(root.transform, PrimitiveType.Cylinder, "BottleNeck", new Vector3(0, .99f, 0), new Vector3(.075f, .1f, .075f), bodyMat);
                    AddPrimitive(root.transform, PrimitiveType.Cylinder, "YellowLabel", new Vector3(0, .52f, 0), new Vector3(.165f, .15f, .165f), labelMat);
                    AddPrimitive(root.transform, PrimitiveType.Cylinder, "GoldCap", new Vector3(0, 1.1f, 0), new Vector3(.085f, .045f, .085f), accentMat);
                }
                else
                {
                    AddPrimitive(root.transform, PrimitiveType.Cylinder, "OrangeBottle", new Vector3(0, .55f, 0), new Vector3(.17f, .38f, .17f), bodyMat);
                    AddPrimitive(root.transform, PrimitiveType.Sphere, "BottleShoulder", new Vector3(0, .91f, 0), new Vector3(.17f, .12f, .17f), bodyMat);
                    AddPrimitive(root.transform, PrimitiveType.Cylinder, "WhiteLabel", new Vector3(0, .52f, 0), new Vector3(.176f, .17f, .176f), labelMat);
                    AddPrimitive(root.transform, PrimitiveType.Cylinder, "OrangeCap", new Vector3(0, 1.08f, 0), new Vector3(.09f, .06f, .09f), accentMat);
                }

                var lightGo = new GameObject("PickupGlow");
                lightGo.transform.SetParent(root.transform, false);
                lightGo.transform.localPosition = new Vector3(0, 1.3f, 0);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = accentColor;
                light.range = 1.6f;
                light.intensity = .65f;
                var visual = root.GetComponent<PickupVisual>();
                SetObject(visual, "highlight", light);

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static Material MakeMaterial(string name, Color color, bool transparent)
        {
            const string shaderName = "Universal Render Pipeline/Lit";
            var shader = Shader.Find(shaderName) ?? Shader.Find("Standard");
            string path = MaterialFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.SetColor("_BaseColor", color);
            material.SetColor("_Color", color);
            if (transparent)
            {
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_ZWrite", 0f);
                material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            else
            {
                material.SetFloat("_Surface", 0f);
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
                material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void SpawnItems()
        {
            var existing = GameObject.Find("RecoveryPickups");
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);
            var container = new GameObject("RecoveryPickups");
            var entries = new[]
            {
                (RecoveryItemType.WaterBottle, "PF_WaterBottle", new Vector3(-1.3f, 0f, -8.7f)),
                (RecoveryItemType.WaterBottle, "PF_WaterBottle", new Vector3(0f, 0f, -8.7f)),
                (RecoveryItemType.WaterBottle, "PF_WaterBottle", new Vector3(1.3f, 0f, -8.7f)),
                (RecoveryItemType.Bacchus, "PF_Bacchus", new Vector3(-6f, 0f, 7f)),
                (RecoveryItemType.Bacchus, "PF_Bacchus", new Vector3(-9f, 0f, 5f)),
                (RecoveryItemType.Vita500, "PF_Vita500", new Vector3(8.5f, 0f, 3f)),
                (RecoveryItemType.Vita500, "PF_Vita500", new Vector3(10f, 0f, 10f))
            };
            foreach (var entry in entries)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ItemFolder + "/" + entry.Item2 + ".prefab");
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, SceneManager.GetActiveScene());
                instance.name = entry.Item2.Replace("PF_", "") + "_" + (container.transform.childCount + 1).ToString("00");
                instance.transform.SetParent(container.transform, true);
                instance.transform.position = entry.Item3;
            }
        }

        private static void AddPrimitive(Transform parent, PrimitiveType type, string name, Vector3 position, Vector3 scale, Material material)
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
            part.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static GameObject EnsurePanel(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            var go = EnsureImage(parent, name, color).gameObject;
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return go;
        }

        private static Image EnsureImage(Transform parent, string name, Color color)
        {
            var go = FindDirect(parent, name);
            if (go == null) go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>() ?? go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text EnsureText(Transform parent, string name, string value, TMP_FontAsset font, float fontSize)
        {
            var go = FindDirect(parent, name);
            if (go == null) go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<TMP_Text>() ?? go.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = fontSize;
            text.color = new Color(.82f, .9f, .84f);
            text.text = value;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            return text;
        }

        private static GameObject FindDirect(Transform parent, string name)
        {
            GameObject found = null;
            for (int i = parent.childCount - 1; i >= 0; --i)
            {
                var child = parent.GetChild(i);
                if (child.name != name) continue;
                if (found == null) found = child.gameObject;
                else UnityEngine.Object.DestroyImmediate(child.gameObject);
            }
            return found;
        }

        private static GameObject Find(Transform root, string name)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == name) return child.gameObject;
            return null;
        }

        private static void SetRect(RectTransform rect, Vector2 min, Vector2 max, Vector2 anchored, Vector2 size, Vector2 pivot)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.pivot = pivot;
            rect.anchoredPosition = anchored;
            rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
        }

        private static void SetHudReferences(CombatHUD hud, Transform root)
        {
            SetObject(hud, "ammoText", Find(root, "Ammo")?.GetComponent<TMP_Text>());
            SetObject(hud, "reloadText", Find(root, "Reload")?.GetComponent<TMP_Text>());
            SetObject(hud, "healthText", Find(root, "HealthValue")?.GetComponent<TMP_Text>());
            SetObject(hud, "hydrationText", Find(root, "HydrationValue")?.GetComponent<TMP_Text>());
            SetObject(hud, "hydrationFill", Find(root, "HydrationBarFill")?.GetComponent<Image>());
            SetObject(hud, "lowHydrationText", Find(root, "LowHydrationWarning")?.GetComponent<TMP_Text>());
            SetObject(hud, "interactionText", Find(root, "InteractionPrompt")?.GetComponent<TMP_Text>());
            SetObject(hud, "itemMessageText", Find(root, "ItemMessage")?.GetComponent<TMP_Text>());
            SetObject(hud, "deathPanel", Find(root, "DeathPanel"));
            SetObject(hud, "deathText", Find(root, "DeathText")?.GetComponent<TMP_Text>());
            SetObject(hud, "damageFlash", Find(root, "DamageFlash")?.GetComponent<Image>());
            var vignette = new UnityEngine.Object[4];
            vignette[0] = Find(root, "HydrationEdgeTop")?.GetComponent<Image>();
            vignette[1] = Find(root, "HydrationEdgeBottom")?.GetComponent<Image>();
            vignette[2] = Find(root, "HydrationEdgeLeft")?.GetComponent<Image>();
            vignette[3] = Find(root, "HydrationEdgeRight")?.GetComponent<Image>();
            SetArray(hud, "hydrationVignette", vignette);
            SetArray(hud, "crosshair", new UnityEngine.Object[] {
                Find(root, "Crosshair0")?.GetComponent<Image>(),
                Find(root, "Crosshair1")?.GetComponent<Image>(),
                Find(root, "Crosshair2")?.GetComponent<Image>(),
                Find(root, "Crosshair3")?.GetComponent<Image>()
            });
        }

        private static void SetObject(UnityEngine.Object target, string field, UnityEngine.Object value)
        {
            if (target == null) return;
            var serialized = new SerializedObject(target);
            var property = serialized.FindProperty(field);
            if (property != null) property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(UnityEngine.Object target, string field, UnityEngine.Object[] values)
        {
            var serialized = new SerializedObject(target);
            var property = serialized.FindProperty(field);
            if (property == null) return;
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureFolder(string parent, string child)
        {
            string path = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder(parent, child);
        }
    }
}