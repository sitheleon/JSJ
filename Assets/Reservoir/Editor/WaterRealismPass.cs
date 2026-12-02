#if UNITY_EDITOR
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    /// <summary>
    /// Realistic water for the final level: every water surface gets the Reservoir/Water shader (murk, refraction,
    /// Fresnel, light glints, oily film, froth, ring ripples) and a WaterSurface; the player and residents get WaterWader
    /// (ripples + spray while wading); gunshots splash (WaterShotFx); ceiling drips ripple the pools (WaterDrips).
    /// </summary>
    [InitializeOnLoad]
    public static class WaterRealismPass
    {
        const string Dir = "Assets/_Game/Water";
        const string MatPath = Dir + "/M_Water_Realistic.mat";

        [MenuItem("Reservoir/Water/Apply Realistic Water")]
        static void Menu() => Debug.Log(Apply());

        public static Material WaterMaterial()
        {
            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/_Game", "Water");
            var m = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            var shader = Shader.Find("Reservoir/Water");
            if (shader == null) return null;
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, MatPath); }
            m.shader = shader; m.renderQueue = -1;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material SplashMaterial()
        {
            string texPath = Dir + "/T_Droplet.png", matPath = Dir + "/M_Water_Splash.mat";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(texPath) == null)
            {
                const int N = 64; var t = new Texture2D(N, N, TextureFormat.RGBA32, false);
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float d = new Vector2(x - N / 2 + .5f, y - N / 2 + .5f).magnitude / (N / 2f);
                    float a = Mathf.Clamp01(1 - d); a = a * a * (3 - 2 * a);
                    float rim = Mathf.Clamp01(1 - Mathf.Abs(d - .55f) * 6) * .35f;   // brighter rim reads as a wet droplet
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(a + rim)));
                }
                t.Apply(); File.WriteAllBytes(texPath, t.EncodeToPNG()); Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(texPath);
                var imp = (TextureImporter)AssetImporter.GetAtPath(texPath); imp.alphaIsTransparency = true; imp.wrapMode = TextureWrapMode.Clamp; imp.SaveAndReimport();
            }
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(m, matPath); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            m.SetColor("_BaseColor", new Color(.55f, .62f, .5f, .75f));
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0);
            m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000;
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            EditorUtility.SetDirty(m);
            return m;
        }

        public static string Apply()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var sb = new StringBuilder();
            var water = WaterMaterial();
            if (water == null) return "shader Reservoir/Water not found (compile error?)";
            var oldWater = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/ArtPass/Materials/M_Water_Dirty.mat");
            var all = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(true)).ToList();

            // ---- surfaces
            int surfaces = 0;
            foreach (var r in all)
            {
                bool isWater = (oldWater != null && r.sharedMaterial == oldWater) || r.sharedMaterial == water ||
                               r.name == "FloodSurface" || (r.name.StartsWith("Water_") && r.name.EndsWith("_Surface")) || (r.name == "Puddle" && r.transform.parent != null && r.transform.parent.name.StartsWith("STEP21"));
                if (!isWater || r is ParticleSystemRenderer) continue;
                r.sharedMaterial = water;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = true;
                if (r.GetComponent<WaterSurface>() == null) r.gameObject.AddComponent<WaterSurface>();
                EditorUtility.SetDirty(r); surfaces++;
            }
            sb.AppendLine("water surfaces converted: " + surfaces);

            // ---- pools are water standing on a flat floor: a 5 cm layer, so there is no floating slab edge
            Physics.SyncTransforms();
            foreach (var r in all.Where(r => r.sharedMaterial == water && r.name.StartsWith("Water_") && r.name.EndsWith("_Surface")))
            {
                var b = r.bounds;
                if (!Physics.Raycast(new Vector3(b.center.x, b.max.y + .3f, b.center.z), Vector3.down, out var floor, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                float half = r.transform.lossyScale.y * .5f;
                var p0 = r.transform.position; r.transform.position = new Vector3(p0.x, floor.point.y + .05f - half, p0.z);
                sb.AppendLine($"  {r.name}: depth {b.max.y - floor.point.y:0.00} → 0.05 m");
            }

            // ---- the exit flood is moving water: rougher, faster, lighter murk, more froth
            var flood = all.FirstOrDefault(r => r.name == "FloodSurface");
            if (flood != null)
            {
                const string floodPath = Dir + "/M_Water_Flood.mat";
                var fm = AssetDatabase.LoadAssetAtPath<Material>(floodPath);
                if (fm == null) { fm = new Material(water); AssetDatabase.CreateAsset(fm, floodPath); }
                fm.shader = water.shader;
                fm.SetFloat("_WaveStrength", .75f); fm.SetFloat("_FlowSpeed", .35f); fm.SetFloat("_WaveScale", 1.6f);
                fm.SetFloat("_Murk", 6f); fm.SetFloat("_FoamAmount", .8f); fm.SetFloat("_FilmAmount", .2f);
                EditorUtility.SetDirty(fm); flood.sharedMaterial = fm;
            }

            // ---- FX root
            var gameplay = SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == "STEP21_Gameplay");
            var parent = gameplay != null ? gameplay.transform : null;
            var old = parent != null ? parent.Find("WaterFx") : GameObject.Find("WaterFx")?.transform;
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var fx = new GameObject("WaterFx"); if (parent != null) fx.transform.SetParent(parent, false);
            var ripples = fx.AddComponent<WaterRipples>();
            ripples.splashClips = Enumerable.Range(0, 6).Select(i => AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/_Game/Audio/step_water_{i}.wav")).Where(c => c != null).ToArray();

            var psGo = new GameObject("Splash"); psGo.transform.SetParent(fx.transform, false);
            var ps = psGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.playOnAwake = false; main.loop = false; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 600;
            main.gravityModifier = 1f; main.startLifetime = .55f; main.startSpeed = 0; main.startSize = .025f; main.startColor = new Color(.6f, .66f, .55f, .8f);
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.8f, .6f), new GradientAlphaKey(0, 1) }); col.color = g;
            var collision = ps.collision; collision.enabled = true; collision.type = ParticleSystemCollisionType.World; collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.dampen = .6f; collision.bounce = .05f; collision.lifetimeLoss = .7f; collision.quality = ParticleSystemCollisionQuality.Low;
            var pr = psGo.GetComponent<ParticleSystemRenderer>(); pr.sharedMaterial = SplashMaterial(); pr.renderMode = ParticleSystemRenderMode.Stretch; pr.velocityScale = .04f; pr.lengthScale = 1.2f;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ripples.splash = ps;

            var shot = fx.AddComponent<WaterShotFx>(); shot.weapon = Object.FindAnyObjectByType<PlayerWeapon>(FindObjectsInactive.Include);

            // ---- drips: a few points over each pool (+ the B3 hall for the flood)
            var drips = fx.AddComponent<WaterDrips>();
            var rnd = new System.Random(17); var pts = new System.Collections.Generic.List<Vector3>();
            foreach (var s in Object.FindObjectsByType<WaterSurface>(FindObjectsInactive.Include))
            {
                var r = s.GetComponent<Renderer>(); if (r == null) continue;
                var b = r.bounds;
                if (s.name == "FloodSurface")
                {
                    for (int i = 0; i < 6; i++) pts.Add(new Vector3(b.center.x + (float)(rnd.NextDouble() - .5) * 6f, b.min.y + .02f, b.min.z + (float)rnd.NextDouble() * b.size.z * .7f));
                    continue;
                }
                if (!r.gameObject.activeInHierarchy || b.size.x < .8f || b.size.z < .8f) continue;
                int n = Mathf.Clamp(Mathf.RoundToInt(b.size.x * b.size.z / 12f), 1, 3);
                for (int i = 0; i < n; i++) pts.Add(new Vector3(Mathf.Lerp(b.min.x + .3f, b.max.x - .3f, (float)rnd.NextDouble()), b.max.y, Mathf.Lerp(b.min.z + .3f, b.max.z - .3f, (float)rnd.NextDouble())));
            }
            drips.points = pts.ToArray();
            sb.AppendLine("drip points: " + pts.Count);

            // ---- waders
            int waders = 0;
            var player = Object.FindAnyObjectByType<ReservoirFirstPersonController>(FindObjectsInactive.Include);
            if (player != null) { var w = player.GetComponent<WaterWader>(); if (w == null) w = player.gameObject.AddComponent<WaterWader>(); w.stride = .6f; w.strength = 1f; w.droplets = 5; EditorUtility.SetDirty(w); waders++; }
            foreach (var ai in Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include))
            {
                var w = ai.GetComponent<WaterWader>(); if (w == null) w = ai.gameObject.AddComponent<WaterWader>();
                w.stride = .5f; w.strength = .85f; w.droplets = 3; EditorUtility.SetDirty(w); waders++;
            }
            sb.AppendLine("waders: " + waders);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            return sb.ToString();
        }

        // ================================================================== play-mode capture

        const string Key = "Reservoir.WaterProbe";
        static double at; static int step; static readonly StringBuilder log = new StringBuilder();
        static ReservoirFirstPersonController p; static string shots;
        static readonly FieldInfo PitchField = typeof(ReservoirFirstPersonController).GetField("pitch", BindingFlags.NonPublic | BindingFlags.Instance);
        static Vector3 walkFrom, walkDir; static int walkTicks;

        static WaterRealismPass() { EditorApplication.update += Tick; }

        public static string Shots()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            SessionState.SetBool(Key, true); at = 0; step = 0; log.Clear(); EditorApplication.EnterPlaymode();
            return "play → water shots (play.txt)";
        }

        static void Place(Vector3 feet, Vector3 look)
        {
            var cc = p.GetComponent<CharacterController>(); cc.enabled = false; p.transform.position = feet;
            var d = look - p.PlayerCamera.transform.position; d = look - (feet + Vector3.up * 1.45f);
            p.transform.rotation = Quaternion.Euler(0, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0);
            float pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            PitchField.SetValue(p, pitch); p.PlayerCamera.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            cc.enabled = true; Physics.SyncTransforms();
        }
        static void Shot(string n) => log.Append("  " + CrosshairPass.Capture(p, Path.Combine(shots, n + ".png")));

        static WaterSurface Surf(string name) => WaterSurface.All.FirstOrDefault(s => s.name == name);

        static void Tick()
        {
            if (!SessionState.GetBool(Key, false) || !EditorApplication.isPlaying) return;
            if (at == 0) { at = EditorApplication.timeSinceStartup + 5; return; }
            if (EditorApplication.timeSinceStartup < at) return;
            at = EditorApplication.timeSinceStartup + .05;
            try
            {
                var gsm = GameStateManager.Instance;
                if (gsm != null && gsm.IsReady && gsm.State != ReservoirGameState.Playing) gsm.SetState(ReservoirGameState.Playing);
                if (p != null) { var h = p.GetComponent<PlayerHealth>(); h.Invulnerable = true; }
                switch (step)
                {
                    case 0:
                    {
                        p = Object.FindAnyObjectByType<ReservoirFirstPersonController>();
                        shots = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "Water")); Directory.CreateDirectory(shots);
                        foreach (var e in Object.FindObjectsByType<EnemyAI>()) e.enabled = false;   // keep them out of the way
                        var f = p.GetComponentInChildren<PlayerFlashlight>(true); if (f == null) f = Object.FindAnyObjectByType<PlayerFlashlight>(); f?.Grant(true);
                        log.AppendLine($"surfaces registered {WaterSurface.All.Count}: " + string.Join(", ", WaterSurface.All.Select(s => s.name)));
                        log.AppendLine($"ripples manager {WaterRipples.Instance != null}, shader {Shader.Find("Reservoir/Water") != null}, material on pool {Surf("Water_B2_PillarPool_Surface")?.GetComponent<Renderer>().sharedMaterial.shader.name}");
                        var pool = Surf("Water_B2_PillarPool_Surface").GetComponent<Renderer>().bounds;
                        // stand at the pool's south-west corner on dry floor, looking across it
                        // stand in the shallow corner and look across the pool at a low angle (reflections show at grazing angles)
                        var stand = new Vector3(pool.min.x + .6f, pool.min.y - .04f, pool.min.z + .5f);
                        Place(stand, new Vector3(pool.max.x, pool.max.y + .25f, pool.max.z));
                        p.SetCursorCaptured(true);
                        step = 1; at = EditorApplication.timeSinceStartup + 2.0; return;
                    }
                    case 1:
                        Shot("1_pool_still");
                        { var pool = Surf("Water_B2_PillarPool_Surface").GetComponent<Renderer>().bounds;
                          walkFrom = new Vector3(pool.min.x + .8f, pool.min.y - .04f, pool.min.z + .6f); walkDir = new Vector3(1, 0, .35f).normalized;
                          Place(walkFrom, walkFrom + walkDir * 4f + Vector3.down * .3f); walkTicks = 0; }
                        step = 2; return;
                    case 2:
                        // wade forward ~2.5 m, then turn around to look at the wake
                        if (walkTicks++ < 40) { p.GetComponent<CharacterController>().Move(walkDir * .065f + Vector3.down * .05f); return; }
                        var here = p.transform.position;
                        Place(here + walkDir * .6f, here - walkDir * 2.2f + Vector3.down * .1f);
                        log.AppendLine($"wading: player wader in water {p.GetComponent<WaterWader>().InWater}, ripples emitted {WaterRipples.Instance.Emitted}");
                        step = 3; at = EditorApplication.timeSinceStartup + .25; return;
                    case 3:
                        Shot("2_pool_wake");
                        step = 4; at = EditorApplication.timeSinceStartup + .3; return;
                    case 4:
                    {
                        if (p.CursorCapturedFrame >= Time.frameCount) return;
                        // shoot the water 3 m ahead
                        var pos = p.transform.position + p.transform.forward * 3f; pos.y = p.transform.position.y + .12f;
                        Place(p.transform.position, pos);
                        var w = Object.FindAnyObjectByType<PlayerWeapon>();
                        int before = Object.FindAnyObjectByType<WaterShotFx>().Splashes;
                        bool fired = w.TryFire();
                        log.AppendLine($"shot into water: fired {fired}, splashes {before} → {Object.FindAnyObjectByType<WaterShotFx>().Splashes}");
                        step = 5; at = EditorApplication.timeSinceStartup + .12; return;
                    }
                    case 5:
                        Shot("3_pool_gunshot");
                        step = 6; return;
                    case 6:
                    {
                        // flood the B3 hall (as the exit hold-out does) and look up the hall
                        var seq = Object.FindAnyObjectByType<ExitSequence>();
                        if (seq != null && seq.floodSurface != null)
                        {
                            seq.floodSurface.gameObject.SetActive(true);
                            seq.floodSurface.position = new Vector3(seq.floodSurface.position.x, FloorLayoutPass.B3Y + .6f, seq.floodSurface.position.z);
                            seq.floodZone.enabled = true;
                        }
                        var keypad = Object.FindAnyObjectByType<ExitKeypad>();
                        var from = keypad.transform.position + new Vector3(-3.5f, -1.45f, -9f);
                        Place(from, from + new Vector3(0, .8f, 10f));
                        walkFrom = from; walkDir = new Vector3(0, 0, 1);
                        foreach (var e in Object.FindObjectsByType<EnemyAI>()) { if (Vector3.Distance(e.transform.position, from) < 25f) { e.enabled = true; e.Alert(Time.time); } }
                        walkTicks = 0; step = 7; at = EditorApplication.timeSinceStartup + 1.5; return;
                    }
                    case 7:
                        if (walkTicks++ < 25) { p.GetComponent<CharacterController>().Move(walkDir * .05f + Vector3.down * .05f); return; }
                        log.AppendLine($"flood: surfaces registered {WaterSurface.All.Count}, player in water {p.GetComponent<WaterWader>().InWater}, ripples {WaterRipples.Instance.Emitted}");
                        Shot("4_flood_hall");
                        step = 8; return;
                    default: break;
                }
            }
            catch (System.Exception e) { log.AppendLine("ERROR " + e); }
            SessionState.SetBool(Key, false);
            File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "ClaudeBridge", "play.txt")), log + "\nDONE");
            EditorApplication.ExitPlaymode();
        }
    }
}
#endif
