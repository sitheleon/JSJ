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
    /// STEP 16: body camera presentation for the final level. Adds BodycamCamera (chest mount, gait roll, turn lag, jolts, 88° FOV)
    /// to the player, a high-priority global volume (fisheye lens distortion, chromatic aberration, heavy grain, vignette,
    /// desaturated contrasty grade, blooming highlights, camera motion blur), a burned-in REC / timestamp overlay, and hides
    /// the crosshair. Re-running replaces what it made.
    /// </summary>
    public static class BodycamPass
    {
        const string Folder = "Assets/_Game/Bodycam";
        const string ProfilePath = Folder + "/BodycamVolume.asset";
        const string VolumeName = "BodycamVolume", OverlayName = "BodycamOverlay";

        [MenuItem("Reservoir/STEP 16/Apply Bodycam Presentation")]
        static void Menu() => Debug.Log(Apply());

        [MenuItem("Reservoir/STEP 16/Capture Bodycam Shots")]
        static void MenuShots() => Debug.Log(Shots());

        static void OpenFinal()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath)
                EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
        }

        public static string Apply()
        {
            OpenFinal();
            var player = Object.FindAnyObjectByType<ReservoirFirstPersonController>();
            if (player == null) return "no player";
            var sb = new System.Text.StringBuilder();

            // Camera rig.
            var oldRig = player.GetComponent<BodycamCamera>();
            if (oldRig != null) Object.DestroyImmediate(oldRig);
            var rig = player.gameObject.AddComponent<BodycamCamera>();
            var cam = player.GetComponentInChildren<Camera>(true);
            cam.fieldOfView = rig.fieldOfView;
            cam.nearClipPlane = .03f;
            var data = Comp<UniversalAdditionalCameraData>(cam.gameObject);
            data.renderPostProcessing = true;
            EditorUtility.SetDirty(cam); EditorUtility.SetDirty(data); EditorUtility.SetDirty(rig);
            sb.AppendLine("camera " + cam.name + " fov " + cam.fieldOfView);

            // Post.
            BuildVolume();
            sb.AppendLine("volume " + ProfilePath);

            // Overlay + crosshair.
            var health = player.GetComponent<PlayerHealth>();
            BuildOverlay(health);
            int hidden = 0;
            foreach (var hud in Object.FindObjectsByType<CombatHUD>(FindObjectsInactive.Include))
                foreach (var t in hud.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Crosshair")))
                { t.gameObject.SetActive(false); EditorUtility.SetDirty(t.gameObject); hidden++; }
            sb.AppendLine("overlay built, crosshair parts hidden " + hidden);
            sb.Append(BodycamHudBuilder.Build(player));

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            return sb.ToString();
        }

        static void BuildVolume()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Game", "Bodycam");
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }
            T Get<T>() where T : VolumeComponent
            {
                if (!profile.TryGet<T>(out var c)) { c = profile.Add<T>(true); AssetDatabase.AddObjectToAsset(c, profile); }
                c.active = true; return c;
            }
            var lens = Get<LensDistortion>(); lens.intensity.Override(.42f); lens.scale.Override(1.12f); lens.xMultiplier.Override(1f); lens.yMultiplier.Override(.85f);
            var ca = Get<ChromaticAberration>(); ca.intensity.Override(.55f);
            var grain = Get<FilmGrain>(); grain.type.Override(FilmGrainLookup.Medium3); grain.intensity.Override(.5f); grain.response.Override(.55f);
            var vig = Get<Vignette>(); vig.color.Override(Color.black); vig.intensity.Override(.36f); vig.smoothness.Override(.38f); vig.rounded.Override(false);
            var color = Get<ColorAdjustments>(); color.postExposure.Override(.85f); color.contrast.Override(20f); color.saturation.Override(-38f);
            var wb = Get<WhiteBalance>(); wb.temperature.Override(-10f); wb.tint.Override(-6f);
            var bloom = Get<Bloom>(); bloom.threshold.Override(.85f); bloom.intensity.Override(1.1f); bloom.scatter.Override(.8f);
            var blur = Get<MotionBlur>(); blur.mode.Override(MotionBlurMode.CameraOnly); blur.quality.Override(MotionBlurQuality.Medium); blur.intensity.Override(.35f); blur.clamp.Override(.06f);
            EditorUtility.SetDirty(profile);

            var go = GameObject.Find(VolumeName) is GameObject found ? found : new GameObject(VolumeName);
            var v = Comp<Volume>(go);
            v.isGlobal = true; v.priority = 20; v.weight = 1; v.sharedProfile = profile;
            EditorUtility.SetDirty(v);
        }

        static void BuildOverlay(PlayerHealth health)
        {
            var old = Object.FindObjectsByType<BodycamOverlay>(FindObjectsInactive.Include);
            foreach (var o in old) Object.DestroyImmediate(o.gameObject);

            var root = new GameObject(OverlayName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 10;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
            var group = root.GetComponent<CanvasGroup>(); group.interactable = false; group.blocksRaycasts = false;
            var overlay = root.AddComponent<BodycamOverlay>();
            overlay.group = group; overlay.health = health;

            var white = new Color(.93f, .95f, .93f, .92f);
            var knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            var dot = Img("RecDot", root.transform, new Vector2(0, 1), new Vector2(64, -58), new Vector2(22, 22), new Color(.95f, .08f, .06f));
            dot.sprite = knob;
            overlay.recDot = dot;
            overlay.recLabel = Txt("Rec", root.transform, new Vector2(0, 1), new Vector2(94, -44), new Vector2(200, 30), "REC", 30, white, TextAlignmentOptions.TopLeft);
            overlay.unitLabel = Txt("Unit", root.transform, new Vector2(0, 1), new Vector2(54, -84), new Vector2(600, 26), overlay.unit, 21, white, TextAlignmentOptions.TopLeft);
            overlay.timestamp = Txt("Timestamp", root.transform, new Vector2(1, 1), new Vector2(-54, -44), new Vector2(620, 30), "2026-11-24  02:47:13  +0900", 28, white, TextAlignmentOptions.TopRight);
            overlay.batteryLabel = Txt("Battery", root.transform, new Vector2(1, 1), new Vector2(-54, -80), new Vector2(300, 26), "BAT 87%", 21, white, TextAlignmentOptions.TopRight);
            Txt("Codec", root.transform, new Vector2(1, 1), new Vector2(-54, -108), new Vector2(500, 22), "1080p30  ·  IR AUTO", 16, new Color(.9f, .92f, .9f, .55f), TextAlignmentOptions.TopRight);

            // Corner brackets.
            var bracket = new Color(.93f, .95f, .93f, .55f);
            const float m = 30f, len = 70f, th = 3f;
            foreach (var (anchor, sx, sy) in new[] { (new Vector2(0, 1), 1, -1), (new Vector2(1, 1), -1, -1), (new Vector2(0, 0), 1, 1), (new Vector2(1, 0), -1, 1) })
            {
                Img("CornerH", root.transform, anchor, new Vector2(sx * m, sy * m), new Vector2(len, th), bracket);
                Img("CornerV", root.transform, anchor, new Vector2(sx * m, sy * m), new Vector2(th, len), bracket);
            }

            var glitch = Img("Glitch", root.transform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(2200, 20), new Color(.85f, .9f, .9f, .35f));
            glitch.enabled = false;
            overlay.glitchBar = glitch;
            EditorUtility.SetDirty(overlay);
        }

        static RectTransform RectOf(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = anchor;
            r.anchoredPosition = pos; r.sizeDelta = size;
            return r;
        }

        static Image Img(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color c)
        {
            var i = RectOf(name, parent, anchor, pos, size).gameObject.AddComponent<Image>();
            i.color = c; i.raycastTarget = false; return i;
        }

        static TMP_Text Txt(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string text, float fs, Color c, TextAlignmentOptions align)
        {
            var t = RectOf(name, parent, anchor, pos, size).gameObject.AddComponent<TextMeshProUGUI>();
            BodycamHudBuilder.Style(t, false); t.text = text; t.fontSize = fs; t.color = c; t.alignment = align;
            t.fontStyle = FontStyles.Bold; t.characterSpacing = 4f; t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        // ---------- review shots (edit mode): player camera with post, then the overlay composited on top ----------

        public static string Shots(string prefix = "")
        {
            if (!Application.isPlaying) OpenFinal();
            var player = Object.FindAnyObjectByType<ReservoirFirstPersonController>();
            var cam = player.GetComponentInChildren<Camera>(true);
            var rig = player.GetComponent<BodycamCamera>();
            var overlay = Object.FindAnyObjectByType<BodycamOverlay>();
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "Bodycam"));
            Directory.CreateDirectory(dir);

            var views = new System.Collections.Generic.List<(string, Vector3, float, float)>();
            views.Add((prefix + "b0_spawn", player.transform.position, player.transform.eulerAngles.y, 4f));
            int i = 1;
            foreach (var cp in Object.FindObjectsByType<FinalCheckpoint>(FindObjectsSortMode.None).OrderBy(c => c.name))
                views.Add((prefix + "b" + i++ + "_" + cp.name, cp.spawn, cp.yaw, 6f));

            var savedPos = cam.transform.position; var savedRot = cam.transform.rotation;
            var savedParent = cam.transform.parent;
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                .Where(c => c.isRootCanvas && c.isActiveAndEnabled && c.renderMode == RenderMode.ScreenSpaceOverlay && c.sortingOrder < 200
                            && (Application.isPlaying || c.GetComponent<BodycamOverlay>() != null)).ToArray();
            bool anyUi = canvases.Length > 0;
            var layers = new System.Collections.Generic.Dictionary<GameObject, int>();
            var shotGo = new GameObject("BodycamShotCam") { hideFlags = HideFlags.HideAndDontSave };
            var shotCam = shotGo.AddComponent<Camera>(); shotCam.CopyFrom(cam); shotCam.targetTexture = null; shotCam.enabled = false;
            var shotData = shotGo.AddComponent<UniversalAdditionalCameraData>(); shotData.renderPostProcessing = true; shotData.volumeLayerMask = ~0; shotData.renderShadows = true;
            var uiGo = new GameObject("BodycamUICam") { hideFlags = HideFlags.HideAndDontSave };
            var uiCam = uiGo.AddComponent<Camera>();
            uiCam.clearFlags = CameraClearFlags.SolidColor; uiCam.backgroundColor = new Color(0, 0, 0, 0); uiCam.cullingMask = 1 << 5; uiCam.orthographic = true;
            var uiData = uiGo.AddComponent<UniversalAdditionalCameraData>(); uiData.renderPostProcessing = false;
            var flash = player.GetComponent<PlayerFlashlight>(); var torch = flash != null ? flash.torch : null;
            Transform torchParent = torch != null ? torch.transform.parent : null;
            Vector3 torchPos = torch != null ? torch.transform.localPosition : Vector3.zero; Quaternion torchRot = torch != null ? torch.transform.localRotation : Quaternion.identity;
            if (torch != null) torch.transform.SetParent(shotGo.transform, false);
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var rtUi = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            try
            {
                foreach (var c in canvases)
                {
                    foreach (var t in c.GetComponentsInChildren<Transform>(true)) { layers[t.gameObject] = t.gameObject.layer; t.gameObject.layer = 5; }
                    c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = uiCam; c.planeDistance = 1f;
                }
                foreach (var (name, feet, yaw, pitch) in views)
                {
                    Vector3 off = rig != null ? rig.mountOffset : Vector3.zero;
                    var rot = Quaternion.Euler(0, yaw, 0);
                    shotCam.transform.SetPositionAndRotation(feet + Vector3.up * player.EyeHeight + rot * off, rot * Quaternion.Euler(pitch, 0, 0));
                    Render(shotCam, rt);
                    Texture2D ui = null;
                    if (anyUi) { uiCam.targetTexture = rtUi; Canvas.ForceUpdateCanvases(); Render(uiCam, rtUi); uiCam.targetTexture = null; ui = Read(rtUi); }
                    var img = Read(rt);
                    if (ui != null)
                    {
                        var a = img.GetPixels32(); var b = ui.GetPixels32();
                        for (int p = 0; p < a.Length; p++) a[p] = Color32.Lerp(a[p], new Color32(b[p].r, b[p].g, b[p].b, 255), b[p].a / 255f);
                        img.SetPixels32(a); img.Apply(); Object.DestroyImmediate(ui);
                    }
                    File.WriteAllBytes(Path.Combine(dir, name + ".png"), img.EncodeToPNG());
                    Object.DestroyImmediate(img);
                }
            }
            finally
            {
                if (torch != null) { torch.transform.SetParent(torchParent, false); torch.transform.localPosition = torchPos; torch.transform.localRotation = torchRot; }
                foreach (var c in canvases) { c.renderMode = RenderMode.ScreenSpaceOverlay; c.worldCamera = null; }
                foreach (var kv in layers) if (kv.Key != null) kv.Key.layer = kv.Value;
                cam.transform.SetParent(savedParent, true);
                cam.transform.SetPositionAndRotation(savedPos, savedRot);
                Object.DestroyImmediate(uiGo); Object.DestroyImmediate(shotGo); rt.Release(); Object.DestroyImmediate(rt); rtUi.Release(); Object.DestroyImmediate(rtUi);
            }
            return views.Count + " shots → Screenshots/Bodycam";
        }

        static T Comp<T>(GameObject g) where T : Component { var c = g.GetComponent<T>(); return c != null ? c : g.AddComponent<T>(); }

        static void SetLayer(Transform t, int layer) { foreach (var c in t.GetComponentsInChildren<Transform>(true)) c.gameObject.layer = layer; }

        internal static void Render(Camera cam, RenderTexture rt)
        {
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
            else { var prev = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = prev; }
        }

        internal static Texture2D Read(RenderTexture rt)
        {
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            return tex;
        }
    }
}
#endif
#if UNITY_EDITOR
namespace Reservoir.Editor
{
    /// <summary>Dev-only: enters Play mode, waits for the level to settle, captures the bodycam shots with live post, exits.</summary>
    [UnityEditor.InitializeOnLoad]
    static class BodycamPlayShots
    {
        const string Key = "Reservoir.BodycamPlayShots";
        static double captureAt;

        static readonly System.Text.StringBuilder errors = new System.Text.StringBuilder();
        static BodycamPlayShots()
        {
            UnityEditor.EditorApplication.update += Tick;
            UnityEngine.Application.logMessageReceived += (msg, stack, type) =>
            {
                if (UnityEditor.SessionState.GetBool(Key, false) && (type == UnityEngine.LogType.Error || type == UnityEngine.LogType.Exception) && errors.Length < 4000)
                    errors.AppendLine(type + ": " + msg);
            };
        }

        public static string Start(bool low = false)
        {
            UnityEditor.SessionState.SetBool(Key + ".low", low);
            UnityEditor.SessionState.SetBool(Key + ".lowshot", low);
            UnityEditor.SessionState.SetBool(Key, true);
            captureAt = 0;
            UnityEditor.EditorApplication.EnterPlaymode();
            return "entering play mode; result → Logs/ClaudeBridge/play.txt";
        }

        static void Tick()
        {
            if (!UnityEditor.SessionState.GetBool(Key, false) || !UnityEditor.EditorApplication.isPlaying) return;
            if (captureAt == 0) { captureAt = UnityEditor.EditorApplication.timeSinceStartup + 5; return; }
            if (UnityEditor.SessionState.GetBool(Key + ".low", false) && UnityEditor.EditorApplication.timeSinceStartup > captureAt - 2.5)
            {
                UnityEditor.SessionState.SetBool(Key + ".low", false);
                var h = UnityEngine.Object.FindAnyObjectByType<PlayerHealth>(); if (h != null) h.TakeDamage(h.CurrentHealth - 18);
                var w = UnityEngine.Object.FindAnyObjectByType<PlayerHydration>(); if (w != null) w.SetHydration(12);
            }
            if (UnityEditor.EditorApplication.timeSinceStartup < captureAt) return;
            UnityEditor.SessionState.SetBool(Key, false);
            bool lowShot = UnityEditor.SessionState.GetBool(Key + ".lowshot", false);
            string r;
            try
            {
                var rig = UnityEngine.Object.FindAnyObjectByType<BodycamCamera>();
                r = (rig != null ? "rig offset " + rig.CurrentOffset.ToString("F3") + " cam local " + rig.GetComponentInChildren<UnityEngine.Camera>().transform.localPosition.ToString("F3") + " fov " + rig.GetComponentInChildren<UnityEngine.Camera>().fieldOfView : "no rig") + "\n";
                r += "errors during play:\n" + errors + "\n";
                var hud = UnityEngine.Object.FindAnyObjectByType<BodycamHud>();
                if (hud != null) r += "hud stress " + hud.Stress.ToString("F2") + " hr " + hud.HeartRate.ToString("F0") + "\n";
                r += BodycamPass.Shots(lowShot ? "low_" : "play_");
            } catch (System.Exception e) { r = "ERROR " + e; }
            string dir = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, "..", "Logs", "ClaudeBridge"));
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "play.txt"), r + "\nDONE");
            UnityEditor.EditorApplication.ExitPlaymode();
        }
    }
}
#endif
