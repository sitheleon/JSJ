#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    /// <summary>Builds the bodycam crosshair (dot + 4 ticks + hit marker) into the BodycamHUD canvas.</summary>
    [InitializeOnLoad]
    public static class CrosshairPass
    {
        const string Name = "Crosshair_Bodycam";

        [MenuItem("Reservoir/HUD/Build Crosshair")]
        static void Menu() => Debug.Log(Apply());

        public static string Apply()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var hud = Object.FindAnyObjectByType<BodycamHud>(FindObjectsInactive.Include);
            var player = Object.FindAnyObjectByType<ReservoirFirstPersonController>(FindObjectsInactive.Include);
            if (hud == null || player == null) return "no BodycamHud / player";
            Build(hud.transform, player);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            return "crosshair built under " + hud.name;
        }

        /// <summary>Also called by BodycamHudBuilder so a HUD rebuild keeps the crosshair.</summary>
        public static BodycamCrosshair Build(Transform hudRoot, ReservoirFirstPersonController player)
        {
            var old = hudRoot.Find(Name); if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(Name, typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            root.SetParent(hudRoot, false); root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, .5f); root.anchoredPosition = Vector2.zero; root.sizeDelta = Vector2.zero;
            var group = root.GetComponent<CanvasGroup>(); group.interactable = false; group.blocksRaycasts = false; group.alpha = 1f;
            var x = root.gameObject.AddComponent<BodycamCrosshair>();
            x.player = player; x.health = player.GetComponent<PlayerHealth>(); x.weapon = player.GetComponentInChildren<PlayerWeapon>(true) ?? Object.FindAnyObjectByType<PlayerWeapon>(FindObjectsInactive.Include);
            x.group = group;
            var ink = BodycamHud.Ink;

            Image Part(string n, Vector2 pivot, Vector2 pos, Vector2 size, Color c, float rot = 0)
            {
                var r = new GameObject(n, typeof(RectTransform)).GetComponent<RectTransform>();
                r.SetParent(root, false); r.anchorMin = r.anchorMax = new Vector2(.5f, .5f); r.pivot = pivot; r.anchoredPosition = pos; r.sizeDelta = size;
                r.localRotation = Quaternion.Euler(0, 0, rot);
                var i = r.gameObject.AddComponent<Image>(); i.color = c; i.raycastTarget = false;
                var o = r.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, .55f); o.effectDistance = new Vector2(1, -1);
                return i;
            }

            x.dot = Part("Dot", new Vector2(.5f, .5f), Vector2.zero, new Vector2(3, 3), ink);
            const float len = 9, th = 2;
            x.ticks = new[]
            {
                Part("TickUp", new Vector2(.5f, 0), new Vector2(0, x.gap), new Vector2(th, len), ink).rectTransform,
                Part("TickDown", new Vector2(.5f, 1), new Vector2(0, -x.gap), new Vector2(th, len), ink).rectTransform,
                Part("TickLeft", new Vector2(1, .5f), new Vector2(-x.gap, 0), new Vector2(len, th), ink).rectTransform,
                Part("TickRight", new Vector2(0, .5f), new Vector2(x.gap, 0), new Vector2(len, th), ink).rectTransform,
            };
            x.marker = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                float a = 45f + i * 90f; var d = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                var m = Part("Hit" + i, new Vector2(.5f, .5f), d * 13f, new Vector2(th, 10), BodycamCrosshair.Body, a - 90f);
                m.enabled = false; x.marker[i] = m;
            }
            EditorUtility.SetDirty(x);
            return x;
        }

        // ------------------------------------------------------------------ play-mode capture (normal + right after a hit)

        const string Key = "Reservoir.CrosshairShots";
        static double at; static int step;
        static CrosshairPass() { EditorApplication.update += Tick; }

        public static string Shots()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            SessionState.SetBool(Key, true); at = 0; step = 0; EditorApplication.EnterPlaymode();
            return "play → crosshair shots (play.txt)";
        }

        static void Tick()
        {
            if (!SessionState.GetBool(Key, false) || !EditorApplication.isPlaying) return;
            if (at == 0) { at = EditorApplication.timeSinceStartup + 5; return; }
            if (EditorApplication.timeSinceStartup < at) return;
            string r = "";
            var player = Object.FindAnyObjectByType<ReservoirFirstPersonController>();
            var weapon = Object.FindAnyObjectByType<PlayerWeapon>();
            try
            {
                var gsm = GameStateManager.Instance;
                if (gsm != null && gsm.IsReady && gsm.State != ReservoirGameState.Playing) gsm.SetState(ReservoirGameState.Playing);
                if (step == 0)
                {
                    player.SetCursorCaptured(true);
                    // stand 3.5 m in front of the nearest resident
                    var e = Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None).Where(h => !h.IsDead && h.isActiveAndEnabled).OrderBy(h => Vector3.Distance(h.transform.position, player.transform.position)).FirstOrDefault();
                    if (e != null)
                    {
                        var ai = e.GetComponent<EnemyAI>(); if (ai != null) ai.enabled = false;
                        var cc = player.GetComponent<CharacterController>(); cc.enabled = false;
                        var f = e.transform.forward; f.y = 0; f.Normalize();
                        player.transform.position = e.transform.position + f * 3.5f; player.transform.rotation = Quaternion.LookRotation(-f);
                        cc.enabled = true;
                    }
                    step = 1; at = EditorApplication.timeSinceStartup + 1.2; return;
                }
                var x = Object.FindAnyObjectByType<BodycamCrosshair>();
                r += "crosshair " + (x != null ? "alpha " + x.group.alpha.ToString("F2") : "MISSING") + "\n";
                // what the camera centre points at (the shot spawn view is the player's own camera)
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "Crosshair")); Directory.CreateDirectory(dir);
                r += Capture(player, Path.Combine(dir, "xhair_idle.png"));
                // aim at the nearest head and fire, then capture while the marker is up
                var head = Object.FindObjectsByType<EnemyHitbox>(FindObjectsSortMode.None).Where(h => h.Region == HitRegion.Head && h.Owner != null && !h.Owner.IsDead)
                    .OrderBy(h => Vector3.Distance(h.transform.position, player.transform.position)).FirstOrDefault();
                if (head != null)
                {
                    var cam = player.PlayerCamera; var d = head.GetComponent<Collider>().bounds.center - cam.transform.position;
                    player.transform.rotation = Quaternion.Euler(0, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0);
                    float pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
                    typeof(ReservoirFirstPersonController).GetField("pitch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(player, pitch);
                    cam.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
                    Physics.SyncTransforms();
                    bool fired = weapon.TryFire();
                    r += $"fired {fired} hit {(weapon.LastHitCollider ? weapon.LastHitCollider.name : "-")} marker {(x != null && x.marker[0].enabled)}\n";
                    r += Capture(player, Path.Combine(dir, "xhair_hit.png"));
                }
            }
            catch (System.Exception e) { r += "ERROR " + e; }
            SessionState.SetBool(Key, false);
            File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "ClaudeBridge", "play.txt")), r + "\nDONE");
            EditorApplication.ExitPlaymode();
        }

        /// <summary>Renders the player camera + overlay canvases into one PNG (same compositing as BodycamPass.Shots).</summary>
        internal static string Capture(ReservoirFirstPersonController player, string path, int maxOrder = 200)
        {
            var cam = player.PlayerCamera;
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.isRootCanvas && c.isActiveAndEnabled && c.renderMode == RenderMode.ScreenSpaceOverlay && c.sortingOrder < maxOrder).ToArray();
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var rtUi = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var uiGo = new GameObject("XhairUICam") { hideFlags = HideFlags.HideAndDontSave };
            var uiCam = uiGo.AddComponent<Camera>(); uiCam.clearFlags = CameraClearFlags.SolidColor; uiCam.backgroundColor = new Color(0, 0, 0, 0); uiCam.cullingMask = 1 << 5; uiCam.orthographic = true; uiCam.enabled = false;
            uiGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = false;
            var saved = canvases.Select(c => (c, c.renderMode, c.worldCamera, c.planeDistance)).ToArray();
            var layers = canvases.SelectMany(c => c.GetComponentsInChildren<Transform>(true)).ToDictionary(t => t.gameObject, t => t.gameObject.layer);
            try
            {
                var oldTarget = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = oldTarget;
                foreach (var kv in layers) kv.Key.layer = 5;
                foreach (var c in canvases) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = uiCam; c.planeDistance = 1; }
                uiCam.targetTexture = rtUi; Canvas.ForceUpdateCanvases(); uiCam.Render();
                Texture2D Read(RenderTexture t) { var p = RenderTexture.active; RenderTexture.active = t; var tx = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false); tx.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0); tx.Apply(); RenderTexture.active = p; return tx; }
                var a = Read(rt); var b = Read(rtUi); var pa = a.GetPixels(); var pb = b.GetPixels();
                for (int i = 0; i < pa.Length; i++) { var u = pb[i]; pa[i] = Color.Lerp(pa[i], new Color(u.r, u.g, u.b, 1), u.a); pa[i].a = 1; }
                a.SetPixels(pa); a.Apply(); File.WriteAllBytes(path, a.EncodeToPNG()); Object.DestroyImmediate(a); Object.DestroyImmediate(b);
                return "saved " + Path.GetFileName(path) + "\n";
            }
            finally
            {
                foreach (var (c, mode, wc, pd) in saved) { c.renderMode = mode; c.worldCamera = wc; c.planeDistance = pd; }
                foreach (var kv in layers) if (kv.Key != null) kv.Key.layer = kv.Value;
                Object.DestroyImmediate(uiGo); rt.Release(); rtUi.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(rtUi);
            }
        }
    }
}
#endif
