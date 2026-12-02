#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    /// <summary>
    /// STEP 12 — full dressing + lighting pass for Level_Reservoir_Final (run after STEP 09).
    ///  · per-room PBR surfaces (painted basement walls, painted control room, damaged reservoir floor, steel catwalk)
    ///  · ~45 CC0 props placed against walls / on floors / on desks, with colliders + NavMesh carving
    ///  · lighting: fixtures → shadowed down-spots + bounce fill, practical lamps, work floodlight,
    ///    darker ambient + fog, reflection probes, player flashlight (F), flickering tubes
    ///  · post: ACES, bloom, grain, white balance, stronger SSAO; URP shadow atlas 4096, MSAA 4x
    ///  · finally renders review screenshots to Screenshots/Review
    /// Re-runnable: props / probes / practical lights are rebuilt, converted lights are skipped.
    /// </summary>
    public static partial class RealisticAssetPass
    {
        const string Props2 = "RealisticProps2";
        const string ProbesRoot = "ReflectionProbes";
        const string ReviewDir = "Screenshots/Review";

        enum Mode { Floor, FloorAgainstWall, Wall, OnTop }

        struct Prop
        {
            public string id, key, on; public Vector3 pos; public float yaw; public Mode mode; public bool solid; public Color? lamp;
        }

        static Prop P(string id, Vector3 pos, float yaw = 0, Mode mode = Mode.Floor, bool solid = false, Color? lamp = null, string key = null, string on = null) =>
            new Prop { id = id, pos = pos, yaw = yaw, mode = mode, solid = solid, lamp = lamp, key = key, on = on };

        static readonly Color Warm = new Color(1f, .78f, .52f), Cool = new Color(.75f, .9f, 1f), Alarm = new Color(1f, .22f, .12f);

        static Prop[] Layout() => new[]
        {
            // 01 basement (walls ±3.85, pilasters at z 4/9/14)
            P("worn_metal_rack", new Vector3(3.85f, 0, 11.3f), -90, Mode.FloorAgainstWall, true),
            P("trashbag", new Vector3(-3.3f, 0, 1.4f), 10),
            P("trashbag", new Vector3(-2.75f, 0, 2.1f), 70),
            P("multi_cleaner_bottle", new Vector3(-3.5f, 0, 5.7f), 30),
            P("bleach_bottle", new Vector3(-3.45f, 0, 6.05f), -20),
            P("plastic_jerrycan", new Vector3(-3.35f, 0, 16.9f), 95, Mode.Floor, true),
            P("garden_hose_wall_mounted_01", new Vector3(-3.85f, 1.25f, 6.3f), 90, Mode.Wall),
            P("fire_alarm", new Vector3(3.85f, 1.55f, 2.6f), -90, Mode.Wall),
            P("industrial_wall_lamp", new Vector3(-3.85f, 2.7f, 11.6f), 90, Mode.Wall, false, Warm),

            // 02 reservoir (walls ±9.85, north wall z 41.85)
            P("flood_lights", new Vector3(3.3f, 0, 20.3f), 20, Mode.Floor, true, key: "flood"),
            P("metal_jerrycan_green", new Vector3(8.9f, 0, 19.3f), -30, Mode.Floor, true),
            P("small_lpg_tank", new Vector3(-9.3f, 0, 41.2f), 0, Mode.Floor, true),
            P("plastic_crate_02", new Vector3(6.2f, 0, 41.3f), 5, Mode.Floor, true),
            P("wooden_crate_02", new Vector3(7.5f, 0, 41.3f), 8, Mode.Floor, true),
            P("security_light", new Vector3(-9.85f, 3.4f, 30f), 90, Mode.Wall, false, Cool),
            P("security_light", new Vector3(9.85f, 3.4f, 24f), -90, Mode.Wall, false, Cool),

            // 03 control room (walls ±6.85, south 42.15, north 57.85)
            P("metal_office_desk", new Vector3(-3.5f, 0, 42.15f), 0, Mode.FloorAgainstWall, true, key: "desk"),
            P("metal_stool_01", new Vector3(-3.3f, 0, 43.7f), 200),
            P("retro_multimeter", new Vector3(-.35f, 0, 0), 10, Mode.OnTop, on: "desk"),
            P("clipboard", new Vector3(.35f, 0, .05f), 15, Mode.OnTop, on: "desk"),
            P("binder_notebook", new Vector3(.05f, 0, -.1f), -10, Mode.OnTop, on: "desk"),
            P("drawer_cabinet", new Vector3(3.4f, 0, 42.15f), 0, Mode.FloorAgainstWall, true),
            P("tool_cart", new Vector3(-6.85f, 0, 45.2f), 90, Mode.FloorAgainstWall, true),
            P("portable_searchlight", new Vector3(6.1f, 0, 57.1f), -140, Mode.Floor, true),
            P("fire_alarm", new Vector3(-6.85f, 1.6f, 57.2f), 90, Mode.Wall),
            P("pipe_wrench", new Vector3(2.4f, 0, 53.9f), 70),

            // 04 pipe corridor (walls ±2.35)
            P("trashbag", new Vector3(2.0f, 0, 60.6f), 140),
            P("rusted_wheel_rim_01", new Vector3(-2.1f, 0, 70.5f), 80),
            P("medical_box", new Vector3(2.35f, 1.4f, 76f), -90, Mode.Wall),
            P("industrial_wall_lamp", new Vector3(-2.35f, 2.65f, 62f), 90, Mode.Wall, false, Warm),
            P("industrial_wall_lamp", new Vector3(2.35f, 2.65f, 79f), -90, Mode.Wall, false, Alarm),

            // 05 filtration hall (south 42.65, north 55.35, end -28.85)
            P("worn_metal_rack", new Vector3(-24f, 0, 42.65f), 0, Mode.FloorAgainstWall, true),
            P("plastic_crate_03", new Vector3(-18f, 0, 43.15f), 20, Mode.Floor, true),
            P("propane_tank", new Vector3(-9.2f, 0, 43.2f), 0, Mode.Floor, true),
            P("trashbag", new Vector3(-10.5f, 0, 54.9f), 30),
            P("security_light", new Vector3(-28.85f, 3.2f, 52.5f), 90, Mode.Wall, false, Cool),

            // 06 flooded gallery
            P("industrial_storage_cart", new Vector3(10.5f, 0, 55.35f), 180, Mode.FloorAgainstWall, true),
            P("plastic_bottle_gallon", new Vector3(24f, .05f, 45.6f), 30),
            P("security_light", new Vector3(28.85f, 3.2f, 45.5f), -90, Mode.Wall, false, Alarm),
        };

        [MenuItem("Reservoir/STEP 12/Dress + Relight Final Level (realistic)")]
        public static void DressMenu()
        {
            string result;
            try { result = DressAndRelight(); }
            catch (Exception e) { result = e.Message; Debug.LogError("[STEP12] " + e); }
            Debug.Log("[STEP12] " + result);
            EditorUtility.DisplayDialog("Reservoir STEP 12", result, "OK");
        }

        [MenuItem("Reservoir/STEP 12/Capture Review Shots")]
        public static void CaptureMenu()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath)
            {
                if (SceneManager.GetActiveScene().isDirty) throw new InvalidOperationException("Save the open scene first.");
                EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            }
            string r = CaptureReviewShots();
            Debug.Log("[STEP12] " + r);
            EditorUtility.DisplayDialog("Reservoir STEP 12", r, "OK");
        }

        public static string DressAndRelight()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save the open scene(s) first.");
            Folder(MatDir);
            meshCache.Clear();
            models.Clear();
            ConfigureTextures();
            ImportModels();

            EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            int surfaces = RoomSurfaces();
            int props = PlaceProps2(out int practicals);
            int converted = RelightFixtures(out int flickers);
            int probes = BuildProbes();
            AmbientAndFog();
            AddFlashlight();
            int post = UpgradePost();
            UpgradeUrpAsset();

            var scene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            string shots = CaptureReviewShots();
            return $"surfaces={surfaces}, props={props}, practical lights={practicals}, fixtures relit={converted}, " +
                   $"flicker={flickers}, probes={probes}, post overrides={post}. {shots}";
        }

        // ------------------------------------------------------------------ surfaces

        static int RoomSurfaces()
        {
            Material Make(string name, string texture, Color tint, float smooth)
            {
                string path = $"{MatDir}/{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
                var set = TextureSet(Root + "/Textures/" + texture, texture);
                if (set.diff == null) throw new InvalidOperationException("Texture missing: " + texture);
                ApplyPbr(m, set, tint, smooth, Vector2.one);
                return m;
            }
            var basementWall = Make("M_Room_BasementWall", "peeling_painted_wall", new Color(.78f, .8f, .76f), .9f);
            var controlWall = Make("M_Room_ControlWall", "painted_concrete", new Color(.72f, .78f, .76f), .9f);
            var reservoirFloor = Make("M_Room_ReservoirFloor", "damaged_concrete_floor", new Color(.6f, .64f, .62f), 1.6f);
            var plate = Make("M_Room_SteelPlate", "metal_plate", new Color(.75f, .75f, .72f), 1.2f);

            var geo = GameObject.Find("LevelGeometry");
            if (geo == null) return 0;
            int n = 0;
            void Assign(string room, Func<string, bool> match, Material m)
            {
                var t = geo.transform.Find(room);
                if (t == null) return;
                foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!match(r.name)) continue;
                    EnsureWorldUV(r);
                    r.sharedMaterial = m;
                    Record(r);
                    n++;
                }
            }
            bool IsWall(string s) => s.StartsWith("Wall_") || s == "RearWall" || s.StartsWith("PortalWall") || s == "PortalLintel" || s == "EndWall";
            Assign("01_ApartmentBasement", IsWall, basementWall);
            Assign("03_PumpControlRoom", s => IsWall(s) || s.EndsWith("_Lintel") || s.Contains("Wall_West_") || s.Contains("Wall_East_"), controlWall);
            Assign("02_ReservoirRoom", s => s == "Floor", reservoirFloor);
            Assign("02_ReservoirRoom", s => s == "MetalCatwalk" || s.EndsWith("Ramp"), plate);
            return n;
        }

        static void EnsureWorldUV(MeshRenderer r)
        {
            var f = r.GetComponent<MeshFilter>();
            if (f == null || f.sharedMesh == null) return;
            Vector3 s = f.transform.lossyScale; s = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            if (f.sharedMesh.name == "Cube") { f.sharedMesh = BoxMesh(s); Record(f); }
        }

        // ------------------------------------------------------------------ props

        static int PlaceProps2(out int practicals)
        {
            practicals = 0;
            var old = GameObject.Find(Props2);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(Props2).transform;
            var placed = new Dictionary<string, GameObject>();
            int count = 0;
            foreach (var p in Layout())
            {
                var g = Spawn(p.id, root);
                if (g == null) { Debug.LogWarning("[STEP12] model missing: " + p.id); continue; }
                g.name = "CC0_" + p.id;
                var rot = Quaternion.Euler(0, p.yaw, 0);
                g.transform.SetPositionAndRotation(p.pos, rot);
                var rs = g.GetComponentsInChildren<MeshRenderer>(true);
                if (rs.Length == 0) continue;
                Bounds W() => g.GetComponentsInChildren<MeshRenderer>(true).Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });

                if (p.mode == Mode.OnTop && p.on != null && placed.TryGetValue(p.on, out var baseObj))
                {
                    var bb = baseObj.GetComponentsInChildren<MeshRenderer>(true).Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                    g.transform.position = bb.center + baseObj.transform.rotation * p.pos;
                    g.transform.rotation = baseObj.transform.rotation * rot;
                    var wb = W();
                    g.transform.position += Vector3.up * (bb.max.y - wb.min.y);
                }
                else
                {
                    if (p.mode == Mode.Floor || p.mode == Mode.FloorAgainstWall)
                    {
                        var wb = W();
                        g.transform.position += Vector3.up * (p.pos.y - wb.min.y);
                    }
                    if (p.mode == Mode.Wall || p.mode == Mode.FloorAgainstWall)
                    {
                        // Slide the model back along -forward until its back touches the wall plane at p.pos.
                        Vector3 dir = -(rot * Vector3.forward);
                        var wb = W();
                        float extreme = float.NegativeInfinity;
                        for (int i = 0; i < 8; i++)
                        {
                            var c = wb.center + Vector3.Scale(wb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                            extreme = Mathf.Max(extreme, Vector3.Dot(c, dir));
                        }
                        float target = Vector3.Dot(p.pos, dir) - .01f;
                        g.transform.position += dir * (target - extreme);
                    }
                }
                if (p.solid) AddSolid(g);
                if (p.lamp.HasValue) { Practical(g, p.lamp.Value, rot); practicals++; }
                if (p.key == "flood") { Floodlight(g); practicals++; }
                if (p.key != null) placed[p.key] = g;
                count++;
            }
            return count;
        }

        static void AddSolid(GameObject g)
        {
            var lb = LocalBounds(g.transform, g.GetComponentsInChildren<MeshRenderer>(true));
            var box = g.AddComponent<BoxCollider>();
            box.center = lb.center; box.size = lb.size;
            var o = g.AddComponent<NavMeshObstacle>();
            o.shape = NavMeshObstacleShape.Box; o.center = lb.center; o.size = lb.size;
            o.carving = true; o.carveOnlyStationary = true;
        }

        static void Practical(GameObject g, Color color, Quaternion rot)
        {
            var wb = g.GetComponentsInChildren<MeshRenderer>(true).Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
            var lg = new GameObject("PracticalLight");
            lg.transform.SetParent(g.transform, true);
            lg.transform.position = wb.center + rot * Vector3.forward * (wb.extents.magnitude * .6f);
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = color == Alarm ? 2.2f : 1.6f;
            l.range = 5.5f;
            l.shadows = LightShadows.None;
            foreach (var r in g.GetComponentsInChildren<MeshRenderer>(true)) MakeGlow(r, color);
        }

        static void Floodlight(GameObject g)
        {
            var wb = g.GetComponentsInChildren<MeshRenderer>(true).Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
            var lg = new GameObject("WorkFloodlight");
            lg.transform.SetParent(g.transform, true);
            lg.transform.position = new Vector3(wb.center.x, wb.max.y - .15f, wb.center.z);
            lg.transform.rotation = Quaternion.LookRotation(new Vector3(5f, .6f, 29.5f) - lg.transform.position);
            var l = lg.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = new Color(1f, .93f, .82f);
            l.intensity = 9f;
            l.range = 18f;
            l.spotAngle = 75f;
            l.innerSpotAngle = 35f;
            l.shadows = LightShadows.Soft;
            l.shadowStrength = .95f;
            l.shadowNearPlane = .2f;
        }

        static void MakeGlow(Renderer r, Color c)
        {
            // Only glass/lens materials glow; bodies stay matte.
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (m == null || !m.name.ToLowerInvariant().Contains("glass")) continue;
                string path = $"{MatDir}/{m.name}_Glow_{ColorUtility.ToHtmlStringRGB(c)}.mat";
                var glow = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (glow == null)
                {
                    glow = new Material(m);
                    glow.EnableKeyword("_EMISSION");
                    glow.SetColor("_EmissionColor", c * 2.2f);
                    glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    AssetDatabase.CreateAsset(glow, path);
                }
                mats[i] = glow;
            }
            r.sharedMaterials = mats;
        }

        // ------------------------------------------------------------------ lighting

        static int RelightFixtures(out int flickers)
        {
            flickers = 0;
            int n = 0;
            var horrorLights = new HashSet<Light>(Object.FindObjectsByType<HorrorEventTrigger>(FindObjectsInactive.Include)
                .Where(h => h.lights != null).SelectMany(h => h.lights).Where(l => l != null));
            var corridorCandidates = new List<Light>();
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                if (l.name != "FacilityLight" || l.transform.Find("Fill") != null) continue;
                bool alarm = l.color.r > l.color.g * 1.6f;
                if (!alarm) l.color = Color.Lerp(l.color, new Color(.86f, .93f, .95f), .45f);
                float baseIntensity = l.intensity;
                float range = l.range;
                l.type = LightType.Spot;
                l.transform.rotation = Quaternion.Euler(90, 0, 0);
                l.spotAngle = 150f;
                l.innerSpotAngle = 70f;
                l.range = Mathf.Max(range, 9f);
                l.intensity = baseIntensity * 1.5f;
                l.shadows = LightShadows.Soft;
                l.shadowStrength = .85f;
                l.shadowNearPlane = .1f;
                Record(l); Record(l.transform);

                var fill = new GameObject("Fill");
                fill.transform.SetParent(l.transform, false);
                fill.transform.localPosition = Vector3.forward * .2f; // just below the tube (local +z points down)
                var fl = fill.AddComponent<Light>();
                fl.type = LightType.Point;
                fl.color = l.color;
                fl.range = range * 1.1f;
                fl.intensity = l.intensity * .3f;
                fl.shadows = LightShadows.None;
                var follow = fill.AddComponent<LightFollower>();
                follow.master = l;
                follow.ratio = .3f;
                n++;

                if (!horrorLights.Contains(l) && l.transform.position.z > 58f) corridorCandidates.Add(l);
            }
            // A couple of failing tubes in the corridor (not ones the horror events pulse).
            foreach (var l in corridorCandidates.Take(2))
            {
                if (l.GetComponent<LightFlicker>() != null) continue;
                var f = l.gameObject.AddComponent<LightFlicker>();
                f.emissive = l.transform.parent == null ? null : l.transform.parent.GetComponentsInChildren<MeshRenderer>()
                    .Where(r => r.enabled && (r.bounds.center - l.transform.position).sqrMagnitude < 1.5f).ToArray();
                flickers++;
            }
            return n;
        }

        static int BuildProbes()
        {
            var old = GameObject.Find(ProbesRoot);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(ProbesRoot).transform;
            var rooms = new (string name, Vector3 center, Vector3 size)[]
            {
                ("Basement", new Vector3(0, 2, 9), new Vector3(8, 4, 18)),
                ("Reservoir", new Vector3(0, 2.5f, 30), new Vector3(20, 5, 24)),
                ("Control", new Vector3(0, 2, 50), new Vector3(14, 4, 16)),
                ("Corridor", new Vector3(0, 2, 74), new Vector3(5, 4, 32)),
                ("Filtration", new Vector3(-18, 2, 49), new Vector3(22, 4, 13)),
                ("Gallery", new Vector3(18, 2, 49), new Vector3(22, 4, 13)),
            };
            foreach (var (name, center, size) in rooms)
            {
                var g = new GameObject("Probe_" + name);
                g.transform.SetParent(root, false);
                g.transform.position = new Vector3(center.x, 1.6f, center.z);
                var p = g.AddComponent<ReflectionProbe>();
                p.mode = ReflectionProbeMode.Realtime;
                p.refreshMode = ReflectionProbeRefreshMode.OnAwake;
                p.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
                p.resolution = 128;
                p.boxProjection = true;
                p.size = size;
                p.center = center - g.transform.position;
                p.blendDistance = .6f;
                p.hdr = true;
                p.clearFlags = ReflectionProbeClearFlags.SolidColor;
                p.backgroundColor = Color.black;
            }
            return rooms.Length;
        }

        static void AmbientAndFog()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.045f, .055f, .056f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(.018f, .025f, .026f);
            RenderSettings.fogDensity = .028f;
            RenderSettings.reflectionIntensity = 1f;
        }

        static void AddFlashlight()
        {
            var player = Object.FindAnyObjectByType<ReservoirFirstPersonController>();
            if (player == null || player.GetComponent<PlayerFlashlight>() != null) return;
            player.gameObject.AddComponent<PlayerFlashlight>();
            Record(player.gameObject);
        }

        static int UpgradePost()
        {
            var volume = Object.FindObjectsByType<Volume>(FindObjectsInactive.Include).FirstOrDefault(v => v.isGlobal && v.sharedProfile != null);
            if (volume == null) return 0;
            var profile = volume.sharedProfile;
            int n = 0;
            T Get<T>() where T : VolumeComponent
            {
                if (!profile.TryGet<T>(out var c))
                {
                    c = profile.Add<T>(true);
                    AssetDatabase.AddObjectToAsset(c, profile);
                }
                c.active = true;
                n++;
                return c;
            }
            var tone = Get<Tonemapping>(); tone.mode.Override(TonemappingMode.ACES);
            var bloom = Get<Bloom>(); bloom.threshold.Override(1f); bloom.intensity.Override(.55f); bloom.scatter.Override(.72f);
            var grain = Get<FilmGrain>(); grain.type.Override(FilmGrainLookup.Thin2); grain.intensity.Override(.22f); grain.response.Override(.8f);
            var ca = Get<ChromaticAberration>(); ca.intensity.Override(.06f);
            var wb = Get<WhiteBalance>(); wb.temperature.Override(-6f); wb.tint.Override(3f);
            var color = Get<ColorAdjustments>(); color.postExposure.Override(.55f); color.contrast.Override(18f); color.saturation.Override(-16f);
            var vig = Get<Vignette>(); vig.intensity.Override(.3f); vig.smoothness.Override(.45f);
            var smh = Get<ShadowsMidtonesHighlights>(); smh.shadows.Override(new Vector4(.96f, 1f, 1.04f, 0f));
            EditorUtility.SetDirty(profile);
            return n;
        }

        static void UpgradeUrpAsset()
        {
            var asset = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            var qualityAsset = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            foreach (var urp in new[] { asset, qualityAsset }.Where(a => a != null).Distinct())
            {
                var so = new SerializedObject(urp);
                void SetInt(string p, int v) { var prop = so.FindProperty(p); if (prop != null) prop.intValue = v; }
                void SetBool(string p, bool v) { var prop = so.FindProperty(p); if (prop != null) prop.boolValue = v; }
                SetInt("m_MSAA", 4);
                SetInt("m_AdditionalLightsShadowmapResolution", 4096);
                SetInt("m_AdditionalLightsShadowResolutionTierLow", 256);
                SetInt("m_AdditionalLightsShadowResolutionTierMedium", 512);
                SetInt("m_AdditionalLightsShadowResolutionTierHigh", 1024);
                SetBool("m_AdditionalLightShadowsSupported", true);
                SetBool("m_SoftShadowsSupported", true);
                SetBool("m_ReflectionProbeBlending", true);
                SetBool("m_ReflectionProbeBoxProjection", true);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(urp);

                // Stronger, tighter SSAO on the renderer that has it.
                var rendererList = so.FindProperty("m_RendererDataList");
                if (rendererList == null) continue;
                for (int i = 0; i < rendererList.arraySize; i++)
                {
                    var data = rendererList.GetArrayElementAtIndex(i).objectReferenceValue as ScriptableRendererData;
                    if (data == null) continue;
                    foreach (var feature in data.rendererFeatures.Where(f => f != null && f.GetType().Name == "ScreenSpaceAmbientOcclusion"))
                    {
                        var fso = new SerializedObject(feature);
                        void F(string p, float v) { var prop = fso.FindProperty("m_Settings." + p); if (prop != null) prop.floatValue = v; }
                        F("Intensity", 1.6f); F("Radius", .45f); F("DirectLightingStrength", .45f); F("Falloff", 60f);
                        fso.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(feature);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ review shots

        internal static string CaptureReviewShots()
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ReviewDir));
            Directory.CreateDirectory(dir);
            foreach (var probe in Object.FindObjectsByType<ReflectionProbe>()) probe.RenderProbe();

            var shots = new (string name, Vector3 eye, Vector3 look)[]
            {
                ("01_basement_start", new Vector3(0, 1.65f, 1f), new Vector3(0, 1.3f, 17f)),
                ("02_basement_mid", new Vector3(-1.5f, 1.65f, 7f), new Vector3(3.5f, 1f, 14f)),
                ("03_reservoir_catwalk", new Vector3(-7f, 2.4f, 21f), new Vector3(2f, .5f, 33f)),
                ("04_reservoir_east", new Vector3(8f, 1.65f, 40.5f), new Vector3(0f, 1f, 24f)),
                ("05_control_room", new Vector3(0f, 1.65f, 43f), new Vector3(0f, 1.2f, 57f)),
                ("06_control_desk", new Vector3(1.5f, 1.65f, 47f), new Vector3(-4f, .8f, 42.5f)),
                ("07_west_wing", new Vector3(-8f, 1.65f, 49f), new Vector3(-28f, 1f, 49f)),
                ("08_east_wing", new Vector3(8f, 1.65f, 49f), new Vector3(28f, 1f, 49f)),
                ("09_corridor", new Vector3(0f, 1.65f, 59.5f), new Vector3(0f, 1.5f, 84f)),
                ("10_valve_A", new Vector3(-25.5f, 1.65f, 49f), new Vector3(-28.5f, 1.4f, 49f)),
            };
            var go = new GameObject("ReviewCamera");
            go.hideFlags = HideFlags.HideAndDontSave;
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 72f; cam.nearClipPlane = .05f; cam.farClipPlane = 150f; cam.allowHDR = true; cam.allowMSAA = true;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.volumeLayerMask = ~0;
            data.renderShadows = true;
            var player = Object.FindAnyObjectByType<ReservoirFirstPersonController>();
            if (player != null && player.PlayerCamera != null) cam.cullingMask = player.PlayerCamera.cullingMask;
            const int w = 1600, h = 900;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 1 };
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            int saved = 0;
            try
            {
                foreach (var (name, eye, look) in shots)
                {
                    go.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
                    var request = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
                    if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
                    else { cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; }
                    var prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    tex.Apply();
                    RenderTexture.active = prev;
                    File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
                    saved++;
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                rt.Release();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
            }
            return $"review shots: {saved} → {ReviewDir}";
        }

        static void Record(Object o)
        {
            EditorUtility.SetDirty(o);
            if (PrefabUtility.IsPartOfPrefabInstance(o)) PrefabUtility.RecordPrefabInstancePropertyModifications(o);
        }
    }
}
#endif
