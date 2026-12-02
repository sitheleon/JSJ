#if UNITY_EDITOR
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    /// <summary>
    /// STEP 16 HUD: replaces the boxed objective / health / hydration / ammo panels of the final level with a body camera OSD
    /// (BodycamHud). The old HUD components stay (their labels still update for tests and saves); only their panels are hidden.
    /// </summary>
    static class BodycamHudBuilder
    {
        const string Folder = "Assets/_Game/Bodycam";
        const string KoreanFontPath = "Assets/Reservoir/Fonts/SurvivalKoreanSDF.asset";
        const string HudName = "BodycamHUD", StressName = "BodycamStressVolume";

        public static TMP_FontAsset Latin => TMP_Settings.defaultFontAsset;
        public static TMP_FontAsset Korean => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(KoreanFontPath) ?? Latin;

        /// <summary>Font material with a soft dark underlay so OSD text reads over bright and dark footage alike.</summary>
        public static Material OsdMaterial(TMP_FontAsset font)
        {
            string path = Folder + "/OSD_" + font.name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(font.material) { name = "OSD_" + font.name };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = font.material.shader;
            mat.SetTexture("_MainTex", font.material.GetTexture("_MainTex"));
            mat.EnableKeyword("UNDERLAY_ON");
            mat.SetColor("_UnderlayColor", new Color(0, 0, 0, .75f));
            mat.SetFloat("_UnderlayOffsetX", .35f);
            mat.SetFloat("_UnderlayOffsetY", -.35f);
            mat.SetFloat("_UnderlayDilate", .25f);
            mat.SetFloat("_UnderlaySoftness", .55f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static void Style(TMP_Text t, bool korean)
        {
            var font = korean ? Korean : Latin;
            t.font = font; t.fontSharedMaterial = OsdMaterial(font);
        }

        public static string Build(ReservoirFirstPersonController player)
        {
            var sb = new System.Text.StringBuilder();
            var health = player.GetComponent<PlayerHealth>();
            var hydration = player.GetComponent<PlayerHydration>();
            var ammo = player.GetComponent<WeaponAmmo>(); if (ammo == null) ammo = Object.FindAnyObjectByType<WeaponAmmo>();
            var mission = Object.FindAnyObjectByType<MissionManager>();

            foreach (var old in Object.FindObjectsByType<BodycamHud>(FindObjectsInactive.Include)) Object.DestroyImmediate(old.gameObject);
            var wrapper = GameObject.Find("FinalHUDPresentation");
            var root = new GameObject(HudName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            if (wrapper != null) root.transform.SetParent(wrapper.transform, false);
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 15;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
            var hud = root.AddComponent<BodycamHud>();
            hud.health = health; hud.hydration = hydration; hud.ammo = ammo; hud.mission = mission; hud.movement = player;
            hud.stressVolume = StressVolume();
            var t = root.transform;
            var ink = BodycamHud.Ink;

            // Objective, under the REC / unit block.
            var tl = new Vector2(0, 1);
            hud.objectiveBar = Img("ObjectiveBar", t, tl, new Vector2(54, -124), new Vector2(3, 78), ink);
            hud.objectiveTag = Txt("ObjectiveTag", t, tl, new Vector2(70, -122), new Vector2(700, 24), "DISPATCH  ·  현재 목표", 18, ink, TextAlignmentOptions.TopLeft, true);
            hud.objectiveText = Txt("Objective", t, tl, new Vector2(70, -148), new Vector2(760, 70), "", 28, ink, TextAlignmentOptions.TopLeft, true);
            hud.objectiveText.textWrappingMode = TextWrappingModes.Normal; hud.objectiveText.characterSpacing = 1f;
            hud.valveText = Txt("Valves", t, tl, new Vector2(70, -214), new Vector2(500, 26), "VALVES  □□  0/2", 19, ink, TextAlignmentOptions.TopLeft, true);

            // Biometrics, bottom left.
            var bl = new Vector2(0, 0);
            hud.vitalLabel = Txt("VitalLabel", t, bl, new Vector2(54, 120), new Vector2(90, 28), "VITALS", 20, ink, TextAlignmentOptions.BottomLeft, false);
            hud.vitalSegments = Segments("Vital", t, new Vector2(148, 125), 10);
            hud.vitalValue = Txt("VitalValue", t, bl, new Vector2(352, 120), new Vector2(360, 28), "100", 20, ink, TextAlignmentOptions.BottomLeft, false);
            hud.waterLabel = Txt("WaterLabel", t, bl, new Vector2(54, 86), new Vector2(90, 28), "H2O", 20, ink, TextAlignmentOptions.BottomLeft, false);
            hud.waterSegments = Segments("Water", t, new Vector2(148, 91), 10);
            hud.waterValue = Txt("WaterValue", t, bl, new Vector2(352, 86), new Vector2(360, 28), "100", 20, ink, TextAlignmentOptions.BottomLeft, false);
            var dot = Img("HeartDot", t, bl, new Vector2(56, 57), new Vector2(13, 13), ink);
            dot.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            hud.heartDot = dot;
            hud.heartText = Txt("Heart", t, bl, new Vector2(78, 52), new Vector2(260, 26), "HR  072 bpm", 19, ink, TextAlignmentOptions.BottomLeft, false);

            // Weapon, bottom right.
            var br = new Vector2(1, 0);
            hud.reloadText = Txt("Reload", t, br, new Vector2(-54, 160), new Vector2(300, 24), "RELOADING", 19, BodycamHud.Amber, TextAlignmentOptions.BottomRight, false);
            hud.reloadText.gameObject.SetActive(false);
            hud.weaponLabel = Txt("Weapon", t, br, new Vector2(-54, 128), new Vector2(300, 24), "9MM  PISTOL", 18, ink * new Color(1, 1, 1, .75f), TextAlignmentOptions.BottomRight, false);
            hud.ammoText = Txt("Ammo", t, br, new Vector2(-54, 80), new Vector2(340, 46), "08 | 064", 40, ink, TextAlignmentOptions.BottomRight, false);
            int cap = ammo != null ? ammo.MagazineCapacity : 8;
            hud.roundPips = new Image[cap];
            for (int i = 0; i < cap; i++)
                hud.roundPips[i] = Img("Round" + i, t, br, new Vector2(-54 - (cap - 1 - i) * 10, 52), new Vector2(6, 18), ink);
            CrosshairPass.Build(t, player);
            FloorLayoutPass.BuildExitCountdown();
            EditorUtility.SetDirty(hud);
            sb.AppendLine("bodycam HUD built (objective, vitals/H2O/HR, weapon), stress volume " + (hud.stressVolume != null));

            sb.AppendLine(HideOldPanels());
            return sb.ToString();
        }

        static Image[] Segments(string name, Transform parent, Vector2 pos, int n)
        {
            var list = new Image[n];
            for (int i = 0; i < n; i++)
                list[i] = Img(name + "Seg" + i, parent, Vector2.zero, pos + new Vector2(i * 19, 0), new Vector2(15, 15), BodycamHud.Ink);
            return list;
        }

        static string HideOldPanels()
        {
            int hidden = 0;
            void Hide(GameObject g)
            {
                if (g == null) return;
                var cg = g.GetComponent<CanvasGroup>(); if (cg == null) cg = g.AddComponent<CanvasGroup>();
                cg.alpha = 0; cg.interactable = false; cg.blocksRaycasts = false; EditorUtility.SetDirty(cg); hidden++;
            }
            foreach (var combat in Object.FindObjectsByType<CombatHUD>(FindObjectsInactive.Include))
            {
                foreach (var tr in combat.GetComponentsInChildren<Transform>(true))
                    if (tr.name == "HealthPanel" || tr.name == "HydrationPanel" || tr.name == "AmmoPanel") Hide(tr.gameObject);
                var so = new SerializedObject(combat);
                so.FindProperty("enableHydrationEffects").boolValue = false;   // red edge strips → stress volume instead
                foreach (var prop in new[] { "interactionText", "itemMessageText" })
                    if (so.FindProperty(prop).objectReferenceValue is TMP_Text label) { Style(label, true); label.fontSize = Mathf.Min(label.fontSize, 22); label.characterSpacing = 2f; EditorUtility.SetDirty(label); }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach (var mh in Object.FindObjectsByType<MissionHUD>(FindObjectsInactive.Include))
            {
                var so = new SerializedObject(mh);
                if (so.FindProperty("objectivePanel").objectReferenceValue is RectTransform panel) Hide(panel.gameObject);
                if (so.FindProperty("valveCount").objectReferenceValue is TMP_Text valves) Hide(valves.gameObject);
            }
            // Session notice ("checkpoint saved"): drop the solid box, keep it as OSD text.
            var notice = Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include).FirstOrDefault(r => r.name == "StatusNotice");
            if (notice != null)
            {
                if (notice.GetComponent<Image>() is Image back) { back.color = new Color(0, 0, 0, .28f); EditorUtility.SetDirty(back); }
                foreach (var label in notice.GetComponentsInChildren<TMP_Text>(true)) { Style(label, true); label.color = BodycamHud.Ink; label.characterSpacing = 2f; label.fontSize = 21; EditorUtility.SetDirty(label); }
                notice.sizeDelta = new Vector2(notice.sizeDelta.x, 46);
            }
            return "old HUD panels hidden " + hidden + (notice != null ? ", notice restyled" : "");
        }

        static Volume StressVolume()
        {
            string path = Folder + "/BodycamStress.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, path); }
            T Get<T>() where T : VolumeComponent
            {
                if (!profile.TryGet<T>(out var c)) { c = profile.Add<T>(true); AssetDatabase.AddObjectToAsset(c, profile); }
                c.active = true; return c;
            }
            var vig = Get<Vignette>(); vig.color.Override(new Color(.12f, 0f, 0f)); vig.intensity.Override(.62f); vig.smoothness.Override(.45f);
            var ca = Get<ChromaticAberration>(); ca.intensity.Override(1f);
            var grain = Get<FilmGrain>(); grain.type.Override(FilmGrainLookup.Large02); grain.intensity.Override(.85f); grain.response.Override(.4f);
            var color = Get<ColorAdjustments>(); color.saturation.Override(-85f); color.contrast.Override(38f); color.postExposure.Override(.6f);
            var lens = Get<LensDistortion>(); lens.intensity.Override(.55f); lens.scale.Override(1.2f);
            EditorUtility.SetDirty(profile);

            var go = GameObject.Find(StressName);
            if (go == null) go = new GameObject(StressName);
            var v = go.GetComponent<Volume>(); if (v == null) v = go.AddComponent<Volume>();
            v.isGlobal = true; v.priority = 21; v.weight = 0; v.sharedProfile = profile;
            EditorUtility.SetDirty(v);
            return v;
        }

        static Image Img(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color c)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false); r.anchorMin = r.anchorMax = r.pivot = anchor; r.anchoredPosition = pos; r.sizeDelta = size;
            var i = r.gameObject.AddComponent<Image>(); i.color = c; i.raycastTarget = false; return i;
        }

        public static TMP_Text Txt(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string text, float fs, Color c, TextAlignmentOptions align, bool korean)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false); r.anchorMin = r.anchorMax = r.pivot = anchor; r.anchoredPosition = pos; r.sizeDelta = size;
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            Style(t, korean);
            t.text = text; t.fontSize = fs; t.color = c; t.alignment = align;
            t.fontStyle = korean ? FontStyles.Normal : FontStyles.Bold; t.characterSpacing = korean ? 2f : 4f; t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }
    }
}
#endif
