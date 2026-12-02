#if UNITY_EDITOR
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    /// <summary>
    /// STEP 16b: the main menu as recovered body camera footage being played back.
    /// Menu camera gets the bodycam volume, a chest torch and idle hand-held drift; a playback OSD
    /// (PLAYBACK, unit, evidence id, timestamp, battery, timeline + timecode, corner brackets, tape glitches) sits under the menu;
    /// the menu, settings and confirm panels lose their boxes and become OSD text with a caret on the focused entry.
    /// Re-running replaces what it made. Unpacks the PF_MainMenuUI instance in MainMenu.unity.
    /// </summary>
    public static class BodycamMenuPass
    {
        const string ProfilePath = "Assets/_Game/Bodycam/BodycamVolume.asset";
        static readonly Color Ink = new Color(.93f, .95f, .93f, .95f);
        static Color A(Color c, float a) { c.a = a; return c; }

        [MenuItem("Reservoir/STEP 16/Apply Bodycam Main Menu")]
        static void Menu() => Debug.Log(Apply());

        static void OpenMenu()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.MenuPath)
                EditorSceneManager.OpenScene(FrontendBuilder.MenuPath, OpenSceneMode.Single);
        }

        public static string Apply()
        {
            OpenMenu();
            var sb = new System.Text.StringBuilder();
            var ui = Object.FindAnyObjectByType<SessionUI>(FindObjectsInactive.Include);
            if (ui == null) return "no SessionUI in MainMenu";
            var root = PrefabUtility.GetOutermostPrefabInstanceRoot(ui.gameObject);
            if (root != null) { PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction); sb.AppendLine("unpacked " + root.name); }

            // ---------- camera + post ----------
            var cam = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
            cam.fieldOfView = 84f; cam.nearClipPlane = .03f;
            Comp<UniversalAdditionalCameraData>(cam.gameObject).renderPostProcessing = true;
            Comp<BodycamIdleCamera>(cam.gameObject);
            var oldTorch = cam.transform.Find("BodycamTorch");
            if (oldTorch != null) Object.DestroyImmediate(oldTorch.gameObject);
            var torch = new GameObject("BodycamTorch").AddComponent<Light>();
            torch.transform.SetParent(cam.transform, false);
            torch.transform.localPosition = new Vector3(.08f, -.05f, 0f);
            torch.transform.localRotation = Quaternion.Euler(2f, -1.5f, 0f);
            torch.type = LightType.Spot; torch.spotAngle = 46f; torch.innerSpotAngle = 14f; torch.range = 24f; torch.intensity = 4.5f;
            torch.color = new Color(1f, .95f, .86f); torch.shadows = LightShadows.Soft;
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null) return "missing " + ProfilePath + " (run Apply Bodycam Presentation first)";
            var vgo = GameObject.Find("BodycamVolume") ?? new GameObject("BodycamVolume");
            var vol = Comp<Volume>(vgo); vol.isGlobal = true; vol.priority = 20; vol.weight = 1; vol.sharedProfile = profile;
            sb.AppendLine("camera " + cam.name + " post on, torch, idle drift, volume");

            // ---------- playback overlay ----------
            BuildOverlay();

            // ---------- menu restyle ----------
            RestyleMain(ui);
            int buttons = 0;
            foreach (var b in ui.GetComponentsInChildren<Button>(true)) { StyleButton(b); buttons++; }
            foreach (var panel in new[] { ui.settings, ui.overwrite }) RestyleCardPanel(panel);
            foreach (var s in new[] { ui.masterSlider, ui.sfxSlider, ui.sensitivitySlider }) StyleSlider(s);
            if (ui.loading != null)
            {
                ui.loading.GetComponent<Image>().color = new Color(.01f, .012f, .012f, 1f);
                foreach (var t in ui.loading.GetComponentsInChildren<TMP_Text>(true)) { Osd(t, true, 26, A(Ink, .8f)); t.characterSpacing = 4; }
            }
            if (ui.notice != null)
            {
                ui.notice.transform.parent.GetComponent<Image>().color = new Color(0, 0, 0, .28f);
                Osd(ui.notice, true, 20, Ink);
            }
            sb.AppendLine("buttons restyled " + buttons);

            EditorUtility.SetDirty(ui);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            return sb.ToString();
        }

        // ---------- pieces ----------

        static void BuildOverlay()
        {
            foreach (var o in Object.FindObjectsByType<BodycamOverlay>(FindObjectsInactive.Include)) Object.DestroyImmediate(o.gameObject);
            var go = new GameObject("BodycamOverlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 10;
            var scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
            var group = go.GetComponent<CanvasGroup>(); group.interactable = false; group.blocksRaycasts = false;
            var o2 = go.AddComponent<BodycamOverlay>(); o2.group = group; o2.ambientGlitch = true;
            var t = go.transform;
            var white = A(Ink, .92f);

            var play = BodycamHudBuilder.Txt("Playback", t, new Vector2(0, 1), new Vector2(58, -44), new Vector2(400, 34), "▶  PLAYBACK", 30, white, TextAlignmentOptions.TopLeft, true);
            play.fontStyle = FontStyles.Bold; play.characterSpacing = 4;
            o2.recLabel = play;
            o2.unitLabel = BodycamHudBuilder.Txt("Unit", t, new Vector2(0, 1), new Vector2(58, -86), new Vector2(600, 26), o2.unit, 21, white, TextAlignmentOptions.TopLeft, false);
            BodycamHudBuilder.Txt("Evidence", t, new Vector2(0, 1), new Vector2(58, -114), new Vector2(700, 24), "EVIDENCE  #2611-0247  ·  시설관리 기록 07", 16, A(Ink, .55f), TextAlignmentOptions.TopLeft, true);
            o2.timestamp = BodycamHudBuilder.Txt("Timestamp", t, new Vector2(1, 1), new Vector2(-54, -44), new Vector2(620, 30), "2026-11-24  02:47:13  +0900", 28, white, TextAlignmentOptions.TopRight, false);
            o2.batteryLabel = BodycamHudBuilder.Txt("Battery", t, new Vector2(1, 1), new Vector2(-54, -80), new Vector2(300, 26), "BAT 87%", 21, white, TextAlignmentOptions.TopRight, false);
            BodycamHudBuilder.Txt("Codec", t, new Vector2(1, 1), new Vector2(-54, -108), new Vector2(500, 22), "1080p30  ·  IR AUTO  ·  PLAYBACK 1.0x", 16, A(Ink, .55f), TextAlignmentOptions.TopRight, false);

            // Corner brackets.
            const float m = 30f, len = 70f, th = 3f;
            foreach (var (anchor, sx, sy) in new[] { (new Vector2(0, 1), 1, -1), (new Vector2(1, 1), -1, -1), (new Vector2(0, 0), 1, 1), (new Vector2(1, 0), -1, 1) })
            {
                Img("CornerH", t, anchor, new Vector2(sx * m, sy * m), new Vector2(len, th), A(Ink, .55f));
                Img("CornerV", t, anchor, new Vector2(sx * m, sy * m), new Vector2(th, len), A(Ink, .55f));
            }

            // Timeline: track, played part, playhead, timecode.
            var track = Img("Timeline", t, new Vector2(0, 0), Vector2.zero, Vector2.zero, A(Ink, .2f)).rectTransform;
            track.anchorMin = new Vector2(0, 0); track.anchorMax = new Vector2(1, 0); track.pivot = new Vector2(.5f, 0);
            track.offsetMin = new Vector2(140, 44); track.offsetMax = new Vector2(-140, 47);
            var fill = Img("Played", track, Vector2.zero, Vector2.zero, Vector2.zero, A(Ink, .8f)).rectTransform;
            fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(.01f, 1); fill.offsetMin = fill.offsetMax = Vector2.zero;
            var head = Img("Playhead", track, new Vector2(0, .5f), Vector2.zero, new Vector2(4, 20), Ink).rectTransform;
            head.pivot = new Vector2(.5f, .5f);
            o2.playbackFill = fill; o2.playbackHead = head;
            o2.playbackTime = BodycamHudBuilder.Txt("Timecode", t, new Vector2(0, 0), new Vector2(140, 60), new Vector2(500, 24), "00:00:13  /  00:47:13", 18, white, TextAlignmentOptions.BottomLeft, false);

            var glitch = Img("Glitch", t, new Vector2(.5f, .5f), Vector2.zero, new Vector2(2200, 20), new Color(.85f, .9f, .9f, .35f));
            glitch.enabled = false; o2.glitchBar = glitch;
            EditorUtility.SetDirty(o2);
        }

        static void RestyleMain(SessionUI ui)
        {
            var main = ui.main.transform;
            ui.main.GetComponent<Image>().color = new Color(0, 0, 0, .1f);
            foreach (var old in main.GetComponentsInChildren<Transform>(true).Where(x => x.name.StartsWith("OSD_")).ToArray()) if (old != null) Object.DestroyImmediate(old.gameObject);
            var rail = main.Find("TitleRail");
            if (rail != null) rail.GetComponent<Image>().color = new Color(0, 0, 0, 0f);

            Place(main, "FacilityId", new Vector2(140, -196), new Vector2(600, 30), "LOC  B2  /  급수 관리 시설", true, 19, A(Ink, .6f));
            var kr = Place(main, "TitleKR", new Vector2(130, -226), new Vector2(700, 150), "저수조", true, 118, Ink);
            if (kr != null) { kr.fontStyle = FontStyles.Bold; kr.characterSpacing = 8; }
            var en = Place(main, "TitleEN", new Vector2(142, -374), new Vector2(600, 46), "RESERVOIR", false, 28, A(Ink, .82f));
            if (en != null) en.characterSpacing = 26;
            Place(main, "Tagline", new Vector2(142, -432), new Vector2(600, 30), "//  지하에서 멈추지 않는 물소리.", true, 19, A(Ink, .6f));
            Img("OSD_Rule", main, new Vector2(0, 1), new Vector2(142, -484), new Vector2(430, 2), A(Ink, .3f));

            var buttons = new[] { ui.newGame, ui.continueGame, ui.mainSettings, ui.quit };
            for (int i = 0; i < buttons.Length; i++)
            {
                var r = (RectTransform)buttons[i].transform;
                r.anchoredPosition = new Vector2(130, -510 - i * 60); r.sizeDelta = new Vector2(440, 52);
            }
            var footer = main.Find("Footer"); if (footer != null) footer.gameObject.SetActive(false);
            var hint = Place(main, "ControlHint", new Vector2(-140, 60), new Vector2(1200, 26), "WASD 이동   ·   MOUSE 시점   ·   E 상호작용   ·   R 재장전   ·   ESC 일시정지", true, 17, A(Ink, .55f));
            if (hint != null) hint.alignment = TextAlignmentOptions.BottomRight;
        }

        static TMP_Text Place(Transform parent, string name, Vector2 pos, Vector2 size, string text, bool korean, float fs, Color c)
        {
            var tr = parent.Find(name); if (tr == null) return null;
            var t = tr.GetComponent<TMP_Text>();
            var r = t.rectTransform; r.anchoredPosition = pos; r.sizeDelta = size;
            t.text = text; Osd(t, korean, fs, c); t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }

        static void Osd(TMP_Text t, bool korean, float fs, Color c)
        {
            BodycamHudBuilder.Style(t, korean);
            t.fontSize = fs; t.color = c; t.fontStyle = korean ? FontStyles.Normal : FontStyles.Bold; t.characterSpacing = korean ? 2f : 5f;
            EditorUtility.SetDirty(t);
        }

        static void StyleButton(Button b)
        {
            foreach (var old in b.transform.Cast<Transform>().Where(x => x.name.StartsWith("OSD_")).ToArray()) Object.DestroyImmediate(old.gameObject);
            var img = b.targetGraphic as Image;
            if (img != null) img.color = Color.white;
            var colors = b.colors;
            colors.normalColor = colors.highlightedColor = colors.selectedColor = colors.disabledColor = new Color(1, 1, 1, 0);
            colors.pressedColor = new Color(1f, .74f, .25f, .28f); colors.colorMultiplier = 1; colors.fadeDuration = .06f;
            b.colors = colors;

            var hl = Img("OSD_Highlight", b.transform, Vector2.zero, Vector2.zero, Vector2.zero, A(Color.white, 0));
            Stretch(hl.rectTransform); hl.transform.SetAsFirstSibling();
            var caret = Img("OSD_Caret", b.transform, new Vector2(0, .5f), new Vector2(12, 0), new Vector2(5, 28), Ink);
            caret.rectTransform.pivot = new Vector2(0, .5f); caret.enabled = false;

            var label = b.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault();
            if (label != null)
            {
                Osd(label, false, b.GetComponent<RectTransform>().sizeDelta.x > 500 ? 20 : 23, A(Ink, .62f)); label.textWrappingMode = TextWrappingModes.NoWrap; label.overflowMode = TextOverflowModes.Overflow;
                label.rectTransform.offsetMin = new Vector2(34, 0); label.rectTransform.offsetMax = new Vector2(-12, 0);
                label.alignment = TextAlignmentOptions.MidlineLeft;
            }
            var osd = Comp<OsdButton>(b.gameObject); osd.label = label; osd.caret = caret; osd.highlight = hl;
            EditorUtility.SetDirty(b); EditorUtility.SetDirty(osd);
        }

        static void RestyleCardPanel(GameObject panel)
        {
            if (panel == null) return;
            panel.GetComponent<Image>().color = new Color(0, 0, 0, .55f);
            foreach (var img in panel.GetComponentsInChildren<Image>(true))
            {
                if (img.name.EndsWith("Card")) img.color = new Color(.012f, .016f, .016f, .74f);
                else if (img.name == "AccentLine") img.color = A(Ink, .55f);
            }
            foreach (var t in panel.GetComponentsInChildren<TMP_Text>(true))
            {
                if (t.GetComponentInParent<Button>(true) != null) continue;
                switch (t.name)
                {
                    case "Heading": Osd(t, false, 34, Ink); t.characterSpacing = 10; break;
                    case "Subtitle": Osd(t, true, 19, A(Ink, .6f)); break;
                    default:
                        if (t.name.EndsWith("Value")) Osd(t, false, 20, Ink);
                        else if (t.name.EndsWith("Label")) Osd(t, false, 19, A(Ink, .75f));
                        else Osd(t, true, 18, A(Ink, .55f));
                        break;
                }
            }
        }

        static void StyleSlider(Slider s)
        {
            if (s == null) return;
            var bg = s.GetComponent<Image>(); if (bg != null) bg.color = A(Ink, .12f);
            var r = (RectTransform)s.transform; r.sizeDelta = new Vector2(r.sizeDelta.x, 8);
            if (s.fillRect != null) s.fillRect.GetComponent<Image>().color = A(Ink, .85f);
            if (s.handleRect != null) { s.handleRect.GetComponent<Image>().color = Ink; s.handleRect.sizeDelta = new Vector2(6, 26); }
            var cb = s.colors; cb.highlightedColor = cb.selectedColor = new Color(1f, .74f, .25f); cb.normalColor = Color.white; s.colors = cb;
            EditorUtility.SetDirty(s);
        }

        static Image Img(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color c)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false); r.anchorMin = r.anchorMax = r.pivot = anchor; r.anchoredPosition = pos; r.sizeDelta = size;
            var i = r.gameObject.AddComponent<Image>(); i.color = c; i.raycastTarget = false; return i;
        }

        static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.pivot = Vector2.one * .5f; r.offsetMin = r.offsetMax = Vector2.zero; }
        static T Comp<T>(GameObject g) where T : Component { var c = g.GetComponent<T>(); return c != null ? c : g.AddComponent<T>(); }

        // ---------- capture (play mode): camera with post + every overlay canvas composited ----------

        public static string Capture(string file)
        {
            var cam = Camera.main;
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "Bodycam"));
            Directory.CreateDirectory(dir);
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                .Where(c => c.isRootCanvas && c.isActiveAndEnabled && c.renderMode == RenderMode.ScreenSpaceOverlay && c.sortingOrder < 200)
                .OrderBy(c => c.sortingOrder).ToArray();
            var layers = new System.Collections.Generic.Dictionary<GameObject, int>();
            var uiGo = new GameObject("MenuUICam") { hideFlags = HideFlags.HideAndDontSave };
            var uiCam = uiGo.AddComponent<Camera>();
            uiCam.clearFlags = CameraClearFlags.SolidColor; uiCam.backgroundColor = new Color(0, 0, 0, 0); uiCam.cullingMask = 1 << 5; uiCam.orthographic = true; uiCam.enabled = false;
            uiGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var rtUi = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            try
            {
                foreach (var c in canvases)
                {
                    foreach (var tr in c.GetComponentsInChildren<Transform>(true)) { layers[tr.gameObject] = tr.gameObject.layer; tr.gameObject.layer = 5; }
                    c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = uiCam; c.planeDistance = 1f;
                }
                BodycamPass.Render(cam, rt);
                var img = BodycamPass.Read(rt);
                uiCam.targetTexture = rtUi; Canvas.ForceUpdateCanvases(); BodycamPass.Render(uiCam, rtUi); uiCam.targetTexture = null;
                var ui = BodycamPass.Read(rtUi);
                var a = img.GetPixels32(); var b = ui.GetPixels32();
                for (int p = 0; p < a.Length; p++) a[p] = Color32.Lerp(a[p], new Color32(b[p].r, b[p].g, b[p].b, 255), b[p].a / 255f);
                img.SetPixels32(a); img.Apply();
                File.WriteAllBytes(Path.Combine(dir, file + ".png"), img.EncodeToPNG());
                Object.DestroyImmediate(img); Object.DestroyImmediate(ui);
            }
            finally
            {
                foreach (var c in canvases) { c.renderMode = RenderMode.ScreenSpaceOverlay; c.worldCamera = null; }
                foreach (var kv in layers) if (kv.Key != null) kv.Key.layer = kv.Value;
                Object.DestroyImmediate(uiGo); rt.Release(); Object.DestroyImmediate(rt); rtUi.Release(); Object.DestroyImmediate(rtUi);
            }
            return file + ".png";
        }
    }

    /// <summary>Dev-only: opens MainMenu, plays, captures the menu, settings and new-game confirm screens, exits.</summary>
    [InitializeOnLoad]
    static class BodycamMenuShots
    {
        const string Key = "Reservoir.BodycamMenuShots";
        static double next;
        static readonly System.Text.StringBuilder log = new System.Text.StringBuilder();

        static BodycamMenuShots()
        {
            EditorApplication.update += Tick;
            Application.logMessageReceived += (msg, stack, type) =>
            {
                if (SessionState.GetInt(Key, 0) > 0 && (type == LogType.Error || type == LogType.Exception) && log.Length < 4000) log.AppendLine(type + ": " + msg);
            };
        }

        public static string Start()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.MenuPath) EditorSceneManager.OpenScene(FrontendBuilder.MenuPath, OpenSceneMode.Single);
            SessionState.SetInt(Key, 1); next = 0;
            EditorApplication.EnterPlaymode();
            return "entering play mode (menu); result → Logs/ClaudeBridge/play.txt";
        }

        static void Tick()
        {
            int stage = SessionState.GetInt(Key, 0);
            if (stage == 0 || !EditorApplication.isPlaying) return;
            double now = EditorApplication.timeSinceStartup;
            if (next == 0) { next = now + 7; return; }
            if (now < next) return;
            var ui = Object.FindAnyObjectByType<SessionUI>();
            string r = "";
            try
            {
                switch (stage)
                {
                    case 1: r = BodycamMenuPass.Capture("menu_main"); ui.OpenSettings(); break;
                    case 2: r = BodycamMenuPass.Capture("menu_settings"); ui.CloseSettings(); ui.ShowOverwrite(); break;
                    case 3: r = BodycamMenuPass.Capture("menu_confirm"); break;
                }
            }
            catch (System.Exception e) { r = "ERROR " + e; stage = 3; }
            log.AppendLine(r);
            if (stage < 3) { SessionState.SetInt(Key, stage + 1); next = now + .8; return; }
            SessionState.SetInt(Key, 0);
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "ClaudeBridge"));
            File.WriteAllText(Path.Combine(dir, "play.txt"), log + "\nDONE");
            log.Clear();
            EditorApplication.ExitPlaymode();
        }
    }
}
#endif
