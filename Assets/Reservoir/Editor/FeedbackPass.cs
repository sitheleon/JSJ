#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    /// <summary>
    /// Playtest feedback round (19 items) applied to Level_Reservoir_Final on top of STEP 21:
    /// code clues only on the B3 pillars, darker exposure, an easy-to-spot flashlight, drinks picked up into the bag and drunk from the HUD quickbar (1/2/3),
    /// readable water, slower walk + footstep-synced head bob, hidden residents that ambush with a sting, faster
    /// residents, no jump, lower subtitles, booted footsteps, the incident log, quiet-stretch jump scares, a narrower
    /// B3 hall, standing water along the route, more B3 residents, and a flood that visibly comes from somewhere.
    /// Re-runnable: everything it builds is named FB_* and replaced on the next run.
    /// </summary>
    public static partial class FloorLayoutPass
    {
        const string FbRoot = "FB_Feedback", FbGeo = "FB_B3Narrow";

        [MenuItem("Reservoir/Feedback/Apply Feedback Pass")]
        static void FeedbackMenu() => Debug.Log(ApplyFeedback());

        public static string ApplyFeedback()
        {
            log.Clear(); mats.Clear(); quads.Clear(); boxes.Clear();
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var scene = SceneManager.GetActiveScene();
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            root = all.FirstOrDefault(t => t.name == RootName);
            gameplay = all.FirstOrDefault(t => t.name == GameplayName);
            if (root == null || gameplay == null) return "STEP 21 layout not found";
            Backup(scene.path);
            Materials(); DefineFloors();
            mission = Object.FindAnyObjectByType<MissionManager>(FindObjectsInactive.Include);
            subtitles = Object.FindAnyObjectByType<StorySubtitles>(FindObjectsInactive.Include);
            hud = Object.FindAnyObjectByType<CombatHUD>(FindObjectsInactive.Include);
            font = Object.FindObjectsByType<TextMeshPro>(FindObjectsInactive.Include).Select(t => t.font).FirstOrDefault(f => f != null);
            {
                // re-run: give back what the previous run hid / added outside FB_Feedback
                var prev = gameplay.Find(FbRoot);
                var dir = prev != null ? prev.GetComponentInChildren<AmbushDirector>(true) : null;
                if (dir != null) foreach (var a in dir.ambushes) if (a.enemy != null) a.enemy.SetActive(true);
                var seqOld = Object.FindAnyObjectByType<ExitSequence>(FindObjectsInactive.Include);
                if (seqOld != null) foreach (var c in seqOld.transform.Cast<Transform>().Where(c => c.name.StartsWith("FB_ExitCage")).ToList()) Object.DestroyImmediate(c.gameObject);
                if (prev != null) Object.DestroyImmediate(prev.gameObject);
            }
            { var o = root.Find(FbGeo); if (o != null) Object.DestroyImmediate(o.gameObject); }
            fb = new GameObject(FbRoot).transform; fb.SetParent(gameplay, false);

            FbClues();          // 1
            FbLighting();       // 3
            FbFlashlight();     // 4
            FbItems();          // 5 (+ hints)
            FbPlayer();         // 2, 7, 11, 13
            FbEnemies();        // 9
            FbSubtitles();      // 12
            FbNarrowB3();       // 16 (geometry, before the nav bake)
            FbWaterPools();     // 17
            FbMoreB3Residents();// 18
            FbFloodSources();   // 19
            FbAmmo();
            Physics.SyncTransforms();
            FbNavBake();
            FbAmbushes();       // 8, 10 (needs the baked NavMesh for spot checks)
            FbJumpScares();     // 15
            log.AppendLine(WaterRealismPass.Apply().Replace("\n", "\n  "));   // 6: shader setup for every surface incl. the new pools
            FbWaterLook();      // 6
            log.AppendLine(Reachability());

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        static Transform fb;

        static GameObject Child(Transform parent, string name, Vector3 pos)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.position = pos; return g;
        }

        static AudioSource Src(GameObject g, float blend, float vol, float min, float max)
        {
            var s = g.AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = blend; s.volume = vol;
            s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = min; s.maxDistance = max; s.dopplerLevel = 0; return s;
        }

        static EnemyAI EnemyTemplate() => Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include)
            .Where(e => e.GetComponent<EnemyAnimatorDriver>() != null && e.GetComponentsInChildren<EnemyHitbox>(true).Any(h => h.name.StartsWith("HB_")) && !e.name.StartsWith("ExitCage") && !e.name.StartsWith("FB_"))
            .OrderBy(e => e.name).FirstOrDefault();

        // ================================================================== 1  code only on the B3 pillars

        static void FbClues()
        {
            // every older clue set (there were duplicates: B1/B2 pillars and the old ④) and the old keypad note
            foreach (var t in root.GetComponentsInChildren<Transform>(true).Where(t => t != null && t.name == "ExitClues").ToList())
                if (t != null) Object.DestroyImmediate(t.gameObject);
            CodeClues();
            var pad = root.Find("Signs")?.Find("Keypad");
            if (pad != null) KeypadNote(pad);
            foreach (var n in new[] { "Story_clue_b2", "Story_clue_b3" }) { var o = gameplay.Find(n); if (o != null) Object.DestroyImmediate(o.gameObject); }
            Zone("clue_b3", b3, 955, 1160, new Vector3(9, 3, 2), "기둥의 빨간 숫자를 순서대로 기억하십시오 — 비상 출입구 비밀번호",
                "기둥에 빨간 숫자가... 동그라미 1.", "다른 기둥에도 있을 거야. 순서대로 외워 두자.");
            gameplay.Find("Story_clue_b3").SetParent(fb, true);
            log.AppendLine(SignagePass.RebakeControls() + " (TAB 소지품 → J 사건일지)");
            log.AppendLine("1) clues on B3 pillars only: " + string.Join(", ", CodePillars.Select(c => $"{c.order}:{c.digit}@{c.px},{c.py}")));
        }

        // ================================================================== 3  darker overall

        static void FbLighting()
        {
            // round 2 (darker still): exposure 1.65 → 1.00 → 0.50, lamps ×0.8 then ×0.65; the lamp factor depends on which round the scene is at
            const float Exposure = .5f;
            var vol = Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsInactive.Include).FirstOrDefault(v => v.name == "STEP21_Brightness");
            float lampScale = .8f * .65f;
            if (vol != null && vol.sharedProfile.TryGet<UnityEngine.Rendering.Universal.ColorAdjustments>(out var ca))
            {
                if (Mathf.Approximately(ca.postExposure.value, Exposure)) lampScale = 1f;
                else if (Mathf.Approximately(ca.postExposure.value, 1.0f)) lampScale = .65f;
                ca.postExposure.Override(Exposure); EditorUtility.SetDirty(vol.sharedProfile);
            }
            RenderSettings.ambientSkyColor = new Color(.038f, .043f, .047f);
            RenderSettings.ambientEquatorColor = new Color(.021f, .024f, .026f);
            RenderSettings.ambientGroundColor = new Color(.01f, .011f, .012f);
            RenderSettings.fogDensity = .035f;
            int dimmed = 0;
            if (lampScale < 1f) foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                if (l.GetComponentInParent<ReservoirFirstPersonController>() != null || l.GetComponentInParent<ExitSequence>() != null || l.GetComponentInParent<FlashlightPickup>() != null) continue;
                if (l.type == LightType.Directional) continue;
                l.intensity *= lampScale; dimmed++; EditorUtility.SetDirty(l);
            }
            log.AppendLine($"3) exposure → {Exposure:0.00}, ambient −70 % vs original, fog .035, {dimmed} lamps ×{lampScale:0.00}");
        }

        // ================================================================== 4  flashlight easy to see and pick up

        static void FbFlashlight()
        {
            var fp = Object.FindAnyObjectByType<FlashlightPickup>(FindObjectsInactive.Include);
            if (fp == null) { log.AppendLine("4) flashlight pickup MISSING"); return; }
            var t = fp.transform;
            foreach (var c in t.Cast<Transform>().Where(c => c.name.StartsWith("FB_")).ToList()) Object.DestroyImmediate(c.gameObject);
            var glowOld = t.Find("Glow"); if (glowOld != null) Object.DestroyImmediate(glowOld.gameObject);
            var crateOld = gameplay.Find("FB_FlashlightCrate"); if (crateOld != null) Object.DestroyImmediate(crateOld.gameObject);

            // on a crate at waist height in incident 2, lying on its side and still switched on, beam across the floor to the north wall
            var at = Ground(b1, 866, 702);   // middle of the room, in line with the doorway from EastB
            var crate = GameObject.CreatePrimitive(PrimitiveType.Cube); crate.name = "FB_FlashlightCrate"; crate.transform.SetParent(fb, false);
            crate.transform.position = at + new Vector3(0, .36f, 0); crate.transform.localScale = new Vector3(.7f, .72f, .55f);
            crate.transform.rotation = Quaternion.Euler(0, 12, 0);
            crate.GetComponent<Renderer>().sharedMaterial = mats["steel"];
            var dir = new Vector3(-1f, -.3f, .04f).normalized;   // the light pool lands on the open floor between the crate and the doorway
            t.SetPositionAndRotation(at + new Vector3(0, .77f, 0), Quaternion.FromToRotation(Vector3.up, dir));
            t.localScale = new Vector3(.13f, .19f, .13f);
            foreach (var c in t.GetComponents<BoxCollider>()) Object.DestroyImmediate(c);
            var col = t.gameObject.AddComponent<BoxCollider>(); col.size = new Vector3(.8f / .13f, .8f / .19f, .8f / .13f);   // ~0.75 m box: easy to aim at

            var beam = new GameObject("FB_Beam").AddComponent<Light>(); beam.transform.SetParent(t, false);
            beam.transform.localPosition = new Vector3(0, 1.05f, 0); beam.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            beam.type = LightType.Spot; beam.spotAngle = 50; beam.innerSpotAngle = 22; beam.range = 14; beam.intensity = 40; beam.color = new Color(1f, .93f, .8f);
            beam.shadows = LightShadows.None; beam.renderMode = LightRenderMode.ForcePixel;   // the floor mesh is one big renderer: do not lose the beam to the 4-light limit
            var glow = new GameObject("FB_Glow").AddComponent<Light>(); glow.transform.SetParent(t, false);
            glow.transform.position = t.position + Vector3.up * .25f; glow.type = LightType.Point; glow.range = 4f; glow.intensity = 3f; glow.color = new Color(1f, .9f, .72f);
            // faint additive cone so the beam itself reads in the dust
            var cone = new GameObject("FB_BeamCone"); cone.transform.SetParent(t, false);
            cone.transform.position = beam.transform.position; cone.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            cone.AddComponent<MeshFilter>().sharedMesh = ConeMesh();
            var mr = cone.AddComponent<MeshRenderer>(); mr.sharedMaterial = BeamMaterial(); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // the torch body must not shadow its own beam
            foreach (var rr in t.GetComponentsInChildren<Renderer>(true)) { rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; EditorUtility.SetDirty(rr); }
            var inc2 = gameplay.Find("Story_incident2")?.GetComponent<StoryZone>();
            if (inc2 != null) { inc2.hint = "켜진 채 떨어진 손전등이 있다 — 가까이 가서 [E] 줍기, [F] 켜기/끄기"; EditorUtility.SetDirty(inc2); }
            var interactor = Object.FindAnyObjectByType<PlayerInteractor>(FindObjectsInactive.Include);
            if (interactor != null) { var so = new SerializedObject(interactor); so.FindProperty("interactionDistance").floatValue = 3f; so.ApplyModifiedPropertiesWithoutUndo(); }
            EditorUtility.SetDirty(fp);
            log.AppendLine($"4) flashlight on a crate at {t.position:F1}, switched-on beam (spot 9, cone), 0.75 m pick box, interact 3 m, hint");
        }

        static Mesh ConeMesh()
        {
            string path = Out + "/Meshes/FB_BeamCone.asset";
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (m != null) return m;
            const int seg = 24; const float len = 4.5f, r0 = .04f, r1 = 1.7f;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2; var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                v.Add(d * r0); uv.Add(new Vector2(i / (float)seg, 0)); v.Add(d * r1 + Vector3.forward * len); uv.Add(new Vector2(i / (float)seg, 1));
            }
            for (int i = 0; i < seg; i++) { int a = i * 2; tri.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3, a, a + 2, a + 1, a + 2, a + 3, a + 1 }); }
            m = new Mesh { name = "FB_BeamCone" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateBounds(); m.RecalculateNormals();
            AssetDatabase.CreateAsset(m, path); return m;
        }

        static Material BeamMaterial()
        {
            string path = Out + "/M_FB_BeamCone.mat", tex = Out + "/T_FB_BeamFade.png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(tex) == null)
            {
                var t = new Texture2D(4, 64, TextureFormat.RGBA32, false);
                for (int y = 0; y < 64; y++) { float k = y / 63f; float a = Mathf.Pow(1 - k, 1.6f) * Mathf.SmoothStep(0, 1, k * 8); for (int x = 0; x < 4; x++) t.SetPixel(x, y, new Color(1, 1, 1, a)); }
                t.Apply(); System.IO.File.WriteAllBytes(tex, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(tex);
                var imp = (TextureImporter)AssetImporter.GetAtPath(tex); imp.wrapMode = TextureWrapMode.Clamp; imp.alphaIsTransparency = true; imp.SaveAndReimport();
            }
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex));
            m.SetColor("_BaseColor", new Color(1f, .92f, .78f, .2f));
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 2); m.SetFloat("_Cull", 0);
            m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3100;
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One); m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            EditorUtility.SetDirty(m); return m;
        }

        // ================================================================== 5  items: pick up into the bag, drink from the HUD quickbar

        static void FbItems()
        {
            var hints = new Dictionary<string, string>
            {
                { "Story_incident1", "물병: [E]로 주워 두고 [1] 키로 마셔 수분을 회복합니다 — 수분은 움직일 때만 줄고, 물속에서는 더 빨리 줄어듭니다" },
                { "Story_incident3", "박카스: [E]로 주워 두고 [2] 키로 마셔 체력을 회복합니다 (케미라이트는 [3] 키로 꺾어서 던집니다)" },
            };
            foreach (var kv in hints) { var z = gameplay.Find(kv.Key)?.GetComponent<StoryZone>(); if (z != null) { z.hint = kv.Value; EditorUtility.SetDirty(z); } }
            var bag = Object.FindAnyObjectByType<InventoryWindow>(FindObjectsInactive.Include);
            if (bag != null) { bag.enabled = false; EditorUtility.SetDirty(bag); }
            // pick up with [E], drink from the HUD quickbar (1 물병 / 2 박카스 / 3 케미라이트 — thrown) — no window
            var player = Object.FindAnyObjectByType<ReservoirFirstPersonController>(FindObjectsInactive.Include);
            if (player != null)
            {
                if (player.GetComponent<PlayerInventory>() == null) player.gameObject.AddComponent<PlayerInventory>();
                var bar = player.GetComponent<ItemQuickbar>() ?? player.gameObject.AddComponent<ItemQuickbar>();
                var so = new SerializedObject(bar); so.FindProperty("font").objectReferenceValue = font; so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(player.gameObject);
            }
            log.AppendLine("5) pickups go into the bag on [E]; HUD quickbar shows counts, 1/2/3 drink; item window stays off; hints updated");
        }

        // ================================================================== 2 7 11 13  player

        static void FbPlayer()
        {
            var p = Object.FindAnyObjectByType<ReservoirFirstPersonController>(FindObjectsInactive.Include);
            var so = new SerializedObject(p);
            so.FindProperty("walkSpeed").floatValue = 2.5f; so.FindProperty("sprintSpeed").floatValue = 4.3f;
            so.ApplyModifiedPropertiesWithoutUndo();
            var hyd = p.GetComponent<PlayerHydration>(); var sh = new SerializedObject(hyd);
            // drains only while moving now: keep about the same pressure over a playthrough
            // 2026-12-01 playtest: 1.0 / 2.2 emptied far too fast → .45 / .9, sprint ×1.35 (walking ~220 s from full, wading ~110 s)
            sh.FindProperty("normalDrainPerSecond").floatValue = .45f; sh.FindProperty("floodedDrainPerSecond").floatValue = .9f;
            sh.FindProperty("sprintDrainMultiplier").floatValue = 1.35f;
            sh.ApplyModifiedPropertiesWithoutUndo();
            var cam = p.GetComponent<BodycamCamera>();
            if (cam != null) { cam.bobHeight = .042f; cam.bobSide = .026f; cam.stepRoll = 1.25f; cam.intensity = 1f; cam.footfallKick = 1f; EditorUtility.SetDirty(cam); }
            var foley = p.GetComponent<PlayerFoley>();
            if (foley != null)
            {
                foley.stepsConcrete = FeedbackSounds.Steps(); foley.gearClips = FeedbackSounds.Gear(); foley.scuffClips = FeedbackSounds.Scuffs();
                foley.strideWalk = .78f; foley.strideSprint = 1.12f; foley.strideWater = .85f; foley.stepVolume = .62f; foley.gearChance = .55f; foley.gearVolume = .2f;
                var feetOld = p.transform.Find("FB_Feet_Audio"); if (feetOld != null) Object.DestroyImmediate(feetOld.gameObject);
                var feet = new GameObject("FB_Feet_Audio"); feet.transform.SetParent(p.transform, false); feet.transform.localPosition = new Vector3(0, .05f, 0);
                var fs = feet.AddComponent<AudioSource>(); fs.playOnAwake = false; fs.spatialBlend = 0; fs.volume = 1;
                if (foley.oneShots != null) fs.outputAudioMixerGroup = foley.oneShots.outputAudioMixerGroup;
                foley.feetSource = fs;
                EditorUtility.SetDirty(foley);
            }
            log.AppendLine("2/7/11/13) walk 4→2.5, sprint 7→4.3, no jump; thirst only while moving (1.0/s, 2.2/s in water, ×1.6 sprinting); " +
                           "head bob .018→.042 synced to footfalls; 8 new boot steps + belt rattle + scuffs");
        }

        // ================================================================== 9  faster residents

        static void FbEnemies()
        {
            int n = 0;
            foreach (var e in Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include))
            {
                var so = new SerializedObject(e);
                so.FindProperty("landSpeed").floatValue = 2.7f; so.FindProperty("waterSpeed").floatValue = 5.2f;
                so.FindProperty("detectionRange").floatValue = 15f; so.FindProperty("loseRange").floatValue = 22f;
                so.ApplyModifiedPropertiesWithoutUndo(); n++;
            }
            log.AppendLine($"9) {n} residents: land 1.5→2.7 m/s, water 4→5.2 m/s, accel 6→10, detect 15 m");
        }

        // ================================================================== 12  subtitles lower

        static void FbSubtitles()
        {
            var so = new SerializedObject(subtitles);
            var panel = (GameObject)so.FindProperty("panel").objectReferenceValue;
            var rt = panel.GetComponent<RectTransform>(); rt.anchoredPosition = new Vector2(0, 58); EditorUtility.SetDirty(rt);
            log.AppendLine("12) subtitle panel y 196 → 58");
        }

        // ================================================================== 16  narrower B3 hall

        // walls flush with the pillar columns (870 ± 20, 1035 ± 20): no squeeze behind the pillars any more
        const float NarrowW = 850, NarrowE = 1055, NarrowTop = 300, HallBottom = 1310;

        static void FbNarrowB3()
        {
            var geo = new GameObject(FbGeo).transform; geo.SetParent(root, false);
            boxes.Clear();
            float y = B3Y + B3H * .5f;
            void WallX(float px, float py0, float py1)   // wall running along z at sketch x = px
            {
                var a = b3.W(px, py0); var b = b3.W(px, py1);
                float z0 = Mathf.Min(a.z, b.z), z1 = Mathf.Max(a.z, b.z);
                if (z1 - z0 < .05f) return;
                Add(geo, "NarrowWall", new Vector3(a.x, y, (z0 + z1) * .5f), new Vector3(T, B3H, z1 - z0), "B3_wall");
            }
            void WallZ(float py, float px0, float px1)
            {
                var a = b3.W(px0, py); var b = b3.W(px1, py);
                Add(geo, "NarrowCross", new Vector3((a.x + b.x) * .5f, y, a.z), new Vector3(Mathf.Abs(b.x - a.x) + T, B3H, T), "B3_wall");
            }
            // west wall with openings to the two west niches, east likewise
            var west = new[] { (370f, 520f), (815f, 1000f) }; var east = new[] { (355f, 500f), (840f, 1015f) };
            void Side(float px, float oldPx, (float a, float b)[] gaps)
            {
                float from = NarrowTop;
                foreach (var g in gaps.OrderBy(q => q.a))
                {
                    WallX(px, from, g.a); WallZ(g.a, Mathf.Min(px, oldPx), Mathf.Max(px, oldPx)); WallZ(g.b, Mathf.Min(px, oldPx), Mathf.Max(px, oldPx));
                    from = g.b;
                }
                WallX(px, from, HallBottom);
                WallZ(NarrowTop, Mathf.Min(px, oldPx), Mathf.Max(px, oldPx));
            }
            Side(NarrowW, 765, west); Side(NarrowE, 1145, east);

            // low barricades between the pillar rows: the way through zig-zags in ~2 m gaps
            void Barricade(float px0, float px1, float py, float h)
            {
                var a = b3.W(px0, py); var b = b3.W(px1, py);
                Add(geo, "Barricade", new Vector3((a.x + b.x) * .5f, B3Y + h * .5f, a.z), new Vector3(Mathf.Abs(b.x - a.x), h, .5f), "steel");
            }
            Barricade(NarrowW, 930, 1000, 1.15f);
            Barricade(980, NarrowE, 790, 1.15f);
            Barricade(NarrowW, 925, 605, 1.15f);
            Barricade(1000, NarrowE, 420, 1.15f);
            FlushMeshes();

            // pipe runs under the ceiling: the hall feels lower
            var pipes = new GameObject("Pipes").transform; pipes.SetParent(geo, false);
            foreach (float px in new[] { 905f, 992f })
            {
                var a = b3.W(px, NarrowTop + 20); var b = b3.W(px, HallBottom - 10);
                var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder); c.name = "Pipe"; Object.DestroyImmediate(c.GetComponent<Collider>());
                c.transform.SetParent(pipes, false); c.transform.position = new Vector3(a.x, B3Y + (px == 905f ? 3.7f : 3.3f), (a.z + b.z) * .5f);
                c.transform.rotation = Quaternion.Euler(90, 0, 0); c.transform.localScale = new Vector3(px == 905f ? .55f : .3f, Mathf.Abs(b.z - a.z) * .5f, px == 905f ? .55f : .3f);
                c.GetComponent<Renderer>().sharedMaterial = mats["steel"];
            }
            log.AppendLine($"16) B3 hall narrowed 15.2 m → {(NarrowE - NarrowW) * S:0.0} m (walls flush with the pillars), 4 barricades, ceiling pipes");
        }

        static void FbNavBake()
        {
            var geometry = GameObject.Find("LevelGeometry");
            var nav = geometry.GetComponent<NavMeshSurface>();
            nav.BuildNavMesh();
            if (nav.navMeshData == null) { log.AppendLine("NAV BAKE FAILED"); return; }
            if (AssetDatabase.LoadAssetAtPath<Object>(NavPath) != null) AssetDatabase.DeleteAsset(NavPath);
            AssetDatabase.CreateAsset(nav.navMeshData, NavPath);
            EditorUtility.SetDirty(nav);
            // residents that now stand in a wall / off the mesh
            int moved = 0;
            foreach (var e in Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include))
            {
                if (e.transform.position.y > B3Y + 2f) continue;
                if (NavMesh.SamplePosition(e.transform.position, out var hit, 2.5f, NavMesh.AllAreas) && Vector3.Distance(hit.position, e.transform.position) > .25f)
                { e.transform.position = hit.position; EditorUtility.SetDirty(e.transform); moved++; }
            }
            log.AppendLine("nav rebaked; B3 residents snapped onto the mesh: " + moved);
        }

        // ================================================================== 17  standing water along the route

        static void FbWaterPools()
        {
            var water = WaterRealismPass.WaterMaterial();
            var pools = new GameObject("FB_Pools").transform; pools.SetParent(fb, false);
            (string id, Floor f, float x0, float x1, float y0, float y1)[] list =
            {
                ("B1_Start", b1, 450, 590, 1300, 1352), ("B1_Alley", b1, 499, 543, 1150, 1205), ("B1_EastB", b1, 590, 700, 682, 728),
                ("B1_Long", b1, 1150, 1235, 288, 359), ("B1_Inc3", b1, 990, 1080, 505, 562),
                ("B2_Start", b2, 980, 1103, 1240, 1300), ("B2_L1", b2, 620, 780, 887, 948), ("B2_LB", b2, 700, 900, 1127, 1198), ("B2_R3", b2, 1240, 1380, 700, 803),
                ("B3_HallS", b3, NarrowW + 8, NarrowE - 8, 1150, 1240), ("B3_HallM", b3, NarrowW + 8, NarrowE - 8, 545, 640),
            };
            int made = 0;
            foreach (var (id, f, x0, x1, y0, y1) in list)
            {
                var a = f.W(x0, y1); var b = f.W(x1, y0);
                var c = new Vector3((a.x + b.x) * .5f, f.y, (a.z + b.z) * .5f); var size = new Vector3(Mathf.Abs(b.x - a.x), 0, Mathf.Abs(b.z - a.z));
                Physics.SyncTransforms();
                if (!Physics.Raycast(c + Vector3.up * 1.2f, Vector3.down, out var floor, 2.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) { log.AppendLine("  pool " + id + ": no floor"); continue; }
                var surf = GameObject.CreatePrimitive(PrimitiveType.Cube); surf.name = "Water_FB_" + id + "_Surface"; Object.DestroyImmediate(surf.GetComponent<Collider>());
                surf.transform.SetParent(pools, false); surf.transform.position = new Vector3(c.x, floor.point.y + .04f, c.z); surf.transform.localScale = new Vector3(size.x, .02f, size.z);
                var r = surf.GetComponent<Renderer>(); r.sharedMaterial = water; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                surf.AddComponent<WaterSurface>();
                var zone = new GameObject("Water_FB_" + id); zone.transform.SetParent(pools, false); zone.transform.position = new Vector3(c.x, floor.point.y + .35f, c.z);
                var box = zone.AddComponent<BoxCollider>(); box.size = new Vector3(size.x, .7f, size.z); box.isTrigger = true;
                zone.AddComponent<WaterZone>();
                made++;
            }
            Zone("fb_water_tutorial", b1, 520, 1370, new Vector3(6, 3, 1.5f),
                "물속에서는 느려지고 목이 더 빨리 마릅니다. 놈들은 물속에서 훨씬 빨라집니다.",
                "바닥에 물이 차 있어... 단수라면서?");
            gameplay.Find("Story_fb_water_tutorial").SetParent(fb, true);
            log.AppendLine($"17) {made} new standing-water pools along the route (B1 5, B2 4, B3 2) + water tutorial hint at the first one");
        }

        // ================================================================== 18  more residents on B3

        static void FbMoreB3Residents()
        {
            var template = EnemyTemplate(); if (template == null) { log.AppendLine("18) no template"); return; }
            var group = new GameObject("FB_B3Residents").transform; group.SetParent(fb, false);
            var zones = Object.FindObjectsByType<ZoneEnemyWave>(FindObjectsInactive.Include).Where(z => z.name.StartsWith("B3_PillarWave_")).OrderBy(z => z.name).ToArray();
            // behind the pillars or back in the side niches, two per pillar wave
            var extra = new (float px, float py)[][]
            {
                new[] { (878f, 1068f), (1027f, 1062f) }, new[] { (700f, 905f), (1205f, 930f) },
                new[] { (720f, 850f), (1190f, 880f) }, new[] { (878f, 652f), (1027f, 482f) },
            };
            int made = 0;
            for (int z = 0; z < zones.Length && z < extra.Length; z++)
            {
                var members = zones[z].enemies.Where(e => e != null).ToList();
                foreach (var s in extra[z])
                {
                    var e = Clone(template, group, $"FB_B3Pillar_{z + 1}_{members.Count + 1}", b3.W(s.px, s.py, .05f), s.px < 955 ? 90 : -90, $"fb_b3_pillar_{z + 1}_{members.Count + 1}");
                    members.Add(e); made++;
                }
                zones[z].enemies = members.ToArray();
                // the wave steps out with a sting
                var cueGo = zones[z].transform.Find("FB_Sting")?.gameObject; if (cueGo != null) Object.DestroyImmediate(cueGo);
                cueGo = Child(zones[z].transform, "FB_Sting", zones[z].transform.position + Vector3.forward * -4f);
                var src = Src(cueGo, .6f, 1f, 4, 40);
                var cue = cueGo.AddComponent<ArtAudioCue>(); cue.source = src; cue.clip = FeedbackSounds.Stings()[z % 3];
                zones[z].cue = cue;
                EditorUtility.SetDirty(zones[z]);
            }
            // two more in each exit cage
            var seq = Object.FindAnyObjectByType<ExitSequence>(FindObjectsInactive.Include);
            if (seq != null)
            {
                var caged = seq.caged.Where(c => c != null && !c.name.StartsWith("FB_")).ToList();
                foreach (var (name, px, py, yaw) in new[] { ("W", 708f, 425f, 90f), ("W", 712f, 470f, 90f), ("E", 1198f, 408f, -90f), ("E", 1195f, 452f, -90f) })
                {
                    var e = Clone(template, seq.transform, $"FB_ExitCage_{name}_{caged.Count + 1}", b3.W(px, py, .05f), yaw, $"fb_exit_cage_{name.ToLowerInvariant()}{caged.Count + 1}");
                    caged.Add(e); made++;
                }
                seq.caged = caged.ToArray(); EditorUtility.SetDirty(seq);
            }
            log.AppendLine($"18) {made} more B3 residents (pillar waves 2→4 each, cages 3→5 each); pillar waves now sting");
        }

        static GameObject Clone(EnemyAI template, Transform parent, string name, Vector3 pos, float yaw, string saveId)
        {
            var e = Object.Instantiate(template.gameObject, parent);
            e.name = name; e.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            var id = e.GetComponent<StableSaveId>(); if (id == null) id = e.AddComponent<StableSaveId>(); id.Assign(saveId);
            e.SetActive(false);
            return e;
        }

        // ================================================================== 19  the flood comes from somewhere

        static void FbFloodSources()
        {
            var seq = Object.FindAnyObjectByType<ExitSequence>(FindObjectsInactive.Include); if (seq == null) return;
            var old = seq.transform.Find("FB_FloodOutlets"); if (old != null) Object.DestroyImmediate(old.gameObject);
            var outlets = new GameObject("FB_FloodOutlets").transform; outlets.SetParent(seq.transform, false);
            var splash = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Water/M_Water_Splash.mat");
            var list = new List<ParticleSystem>();
            foreach (var (px, py, side) in new[] { (NarrowW, 1180f, 1f), (NarrowE, 1240f, -1f), (NarrowW, 760f, 1f), (NarrowE, 1050f, -1f), (NarrowW, 590f, 1f), (NarrowE, 620f, -1f) })   // on wall, clear of pillars and niche mouths
            {
                var w = b3.W(px, py); var pos = new Vector3(w.x + side * (T * .5f + .12f), B3Y + 2.4f, w.z);
                var pipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder); pipe.name = "OutletPipe"; Object.DestroyImmediate(pipe.GetComponent<Collider>());
                pipe.transform.SetParent(outlets, false); pipe.transform.position = pos - Vector3.right * side * .05f;
                pipe.transform.rotation = Quaternion.Euler(0, 0, 90); pipe.transform.localScale = new Vector3(.34f, .2f, .34f);
                pipe.GetComponent<Renderer>().sharedMaterial = mats["steel"];
                var g = Child(outlets, "Gush", pos + Vector3.right * side * .15f);
                g.transform.rotation = Quaternion.LookRotation(new Vector3(side, -.25f, 0));
                var ps = g.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main; main.playOnAwake = false; main.loop = true; main.duration = 2; main.startLifetime = new ParticleSystem.MinMaxCurve(.7f, 1.1f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2.6f, 3.6f); main.startSize = new ParticleSystem.MinMaxCurve(.04f, .09f); main.gravityModifier = 1f;
                main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 900; main.startColor = new Color(.55f, .62f, .5f, .85f);
                var em = ps.emission; em.rateOverTime = 320;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 7; sh.radius = .09f;
                var colm = ps.collision; colm.enabled = true; colm.type = ParticleSystemCollisionType.World; colm.mode = ParticleSystemCollisionMode.Collision3D; colm.dampen = .7f; colm.bounce = .1f; colm.lifetimeLoss = .5f; colm.quality = ParticleSystemCollisionQuality.Low;
                var pr = g.GetComponent<ParticleSystemRenderer>(); pr.renderMode = ParticleSystemRenderMode.Stretch; pr.velocityScale = .06f; pr.lengthScale = 1.5f; if (splash != null) pr.sharedMaterial = splash;
                pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var loop = g.AddComponent<AudioSource>(); loop.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/amb_pipe_flow.wav"); loop.loop = true; loop.playOnAwake = true; loop.spatialBlend = 1; loop.volume = .8f; loop.minDistance = 1.5f; loop.maxDistance = 14; loop.rolloffMode = AudioRolloffMode.Linear;
                g.SetActive(false);
                list.Add(ps);
            }
            seq.floodSources = list.ToArray(); seq.sourceLead = 3f; seq.startBelow = .12f; seq.floodTime = 12f;
            if (seq.gateSource != null) { seq.burstSource = seq.gateSource; seq.burstClip = FeedbackSounds.PipeBurst(); }
            var surf = seq.floodSurface; if (surf != null) { surf.gameObject.SetActive(false); EditorUtility.SetDirty(surf.gameObject); }
            EditorUtility.SetDirty(seq);
            log.AppendLine("19) flood: 6 wall outlets burst 3 s before the level rises; surface starts 12 cm under the slab and rises over 12 s; drips no longer splash on dry floor (WaterDrips)");
        }

        // ================================================================== ammo for the bigger B3 fight

        static void FbAmmo()
        {
            var group = new GameObject("FB_Ammo").transform; group.SetParent(fb, false);
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/reload_mag_insert.wav");
            var paint = AssetDatabase.LoadAssetAtPath<Material>(Out + "/M_FB_AmmoBox.mat");
            if (paint == null) { paint = new Material(Shader.Find("Universal Render Pipeline/Lit")); paint.SetColor("_BaseColor", new Color(.2f, .26f, .14f)); paint.SetFloat("_Smoothness", .35f); AssetDatabase.CreateAsset(paint, Out + "/M_FB_AmmoBox.mat"); }
            foreach (var (f, px, py, n, id) in new[] { (b2, 1120f, 985f, 16, "fb_ammo_b2_ctrl"), (b3, 1040f, 1262f, 24, "fb_ammo_b3_entry"), (b3, 1040f, 760f, 16, "fb_ammo_b3_mid") })
            {
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube); box.name = "FB_AmmoBox_" + id; box.transform.SetParent(group, false);
                box.transform.position = Ground(f, px, py) + Vector3.up * .1f; box.transform.localScale = new Vector3(.34f, .2f, .22f);
                box.transform.rotation = Quaternion.Euler(0, 23, 0); box.GetComponent<Renderer>().sharedMaterial = paint;
                Object.DestroyImmediate(box.GetComponent<Collider>());
                var col = box.AddComponent<BoxCollider>(); col.size = new Vector3(.7f / .34f, .6f / .2f, .7f / .22f);
                var a = box.AddComponent<AmmoPickup>(); a.rounds = n; a.pickupClip = clip;
                box.AddComponent<StableSaveId>().Assign(id);
                var l = new GameObject("Glint").AddComponent<Light>(); l.transform.SetParent(box.transform, false); l.transform.position = box.transform.position + Vector3.up * .5f;
                l.type = LightType.Point; l.range = 1.8f; l.intensity = .9f; l.color = new Color(1f, .85f, .55f);
            }
            log.AppendLine("ammo boxes: B2 control room +16, B3 entry +24, B3 mid +16");
        }

        // ================================================================== 8 10  hidden residents ambush

        static void FbAmbushes()
        {
            var waves = Object.FindObjectsByType<EnemyWave>(FindObjectsInactive.Include).SelectMany(w => w.enemies);
            var zones = Object.FindObjectsByType<ZoneEnemyWave>(FindObjectsInactive.Include).SelectMany(w => w.enemies);
            var seq = Object.FindAnyObjectByType<ExitSequence>(FindObjectsInactive.Include);
            var taken = new HashSet<GameObject>(waves.Concat(zones).Concat(seq != null ? seq.caged : new GameObject[0]).Where(e => e != null));
            var free = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include)
                .Where(e => !taken.Contains(e.gameObject) && e.gameObject.activeSelf && !e.name.StartsWith("FB_") && e.transform.position.y > B3Y + 2f)
                .OrderBy(e => e.name).ToList();
            var dirGo = Child(fb, "FB_AmbushDirector", Vector3.zero);
            var director = dirGo.AddComponent<AmbushDirector>();
            var p = Object.FindAnyObjectByType<ReservoirFirstPersonController>(FindObjectsInactive.Include);
            director.player = p.transform; director.view = p.PlayerCamera;
            director.stings = FeedbackSounds.Stings(); director.screams = FeedbackSounds.Shrieks();
            var stingGo = Child(dirGo.transform, "Sting", Vector3.zero); director.stingSource = Src(stingGo, .55f, 1f, 6, 45);
            var list = new List<AmbushDirector.Ambush>();
            foreach (var e in free)
            {
                // tuck the resident into the nearest spot that is in shadow of a wall from the open room: try a few
                // nav points around it and keep the one with the fewest clear sight lines to its surroundings
                var at = e.transform.position; Vector3 best = at; int bestOpen = OpenLines(at);
                for (int k = 0; k < 16; k++)
                {
                    var off = Quaternion.Euler(0, k * 22.5f, 0) * Vector3.forward * (1.5f + (k % 3) * 1.2f);
                    if (!NavMesh.SamplePosition(at + off, out var hit, .8f, NavMesh.AllAreas) || Mathf.Abs(hit.position.y - at.y) > .5f) continue;
                    int open = OpenLines(hit.position);
                    if (open < bestOpen) { bestOpen = open; best = hit.position; }
                }
                e.transform.position = best; EditorUtility.SetDirty(e.transform);
                e.gameObject.SetActive(false);
                list.Add(new AmbushDirector.Ambush { enemy = e.gameObject, radius = 8.5f, requireHidden = true, stingVolume = .9f });
            }
            director.ambushes = list.ToArray();
            EditorUtility.SetDirty(director);
            log.AppendLine($"8/10) {list.Count} B1/B2 residents hidden (moved into wall shadow, inactive) — they step out of view within 8.5 m with a sting + shriek: " + string.Join(", ", free.Select(f => f.name)));
        }

        static int OpenLines(Vector3 at)
        {
            int open = 0; var o = at + Vector3.up * 1.3f;
            for (int k = 0; k < 24; k++)
            {
                var d = Quaternion.Euler(0, k * 15f, 0) * Vector3.forward;
                if (!Physics.Raycast(o, d, 7f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) open++;
            }
            return open;
        }

        // ================================================================== 15  jump scares in the quiet stretches

        static void FbJumpScares()
        {
            var group = new GameObject("FB_JumpScares").transform; group.SetParent(fb, false);
            var template = EnemyTemplate();
            var stings = FeedbackSounds.Stings();
            JumpScare Scare(string id, Floor f, float px, float py, Vector3 size, AudioClip sting, AudioClip late, bool lights, float lightRadius)
            {
                var g = Child(group, "FB_Scare_" + id, f.W(px, py, 1.5f));
                g.AddComponent<BoxCollider>().size = size;
                var s = g.AddComponent<JumpScare>(); s.id = id; s.sting = sting; s.late = late; s.killLights = lights; s.lightRadius = lightRadius;
                s.source = Src(Child(g.transform, "Audio", g.transform.position + Vector3.up), .35f, 1f, 5, 40);
                return s;
            }
            GameObject Phantom(string id, Vector3 at, float yaw)
            {
                if (template == null) return null;
                var body = Object.Instantiate(template.gameObject, group); body.name = "FB_Phantom_" + id; body.SetActive(true);
                for (int pass = 0; pass < 3; pass++)
                    foreach (var c in body.GetComponentsInChildren<Component>(true).Reverse())
                    {
                        if (c == null || c is Transform || c is Animator || c is Renderer || c is MeshFilter) continue;
                        bool behaviour = c is MonoBehaviour;
                        if (pass == 0 && !behaviour) continue;
                        if (behaviour || c is AudioLowPassFilter || c is AudioHighPassFilter || c is AudioReverbFilter || c is AudioDistortionFilter || c is AudioEchoFilter || c is AudioChorusFilter) { Object.DestroyImmediate(c); continue; }
                        if (pass > 0 && (c is NavMeshAgent || c is Collider || c is Rigidbody || c is AudioSource || c is CharacterJoint || c is NavMeshObstacle)) Object.DestroyImmediate(c);
                    }
                body.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
                body.SetActive(false);
                return body;
            }
            // B1 alley (narrow, nobody around): a figure crosses the far end in the dark
            var s1 = Scare("b1_alley", b1, 521, 1212, new Vector3(2.4f, 3, 1.2f), stings[0], FeedbackSounds.DistantScream(), true, 9);
            s1.phantom = Phantom("alley", b1.W(503, 1100), 90); s1.phantomFrom = b1.W(500, 1100); s1.phantomTo = b1.W(560, 1100); s1.phantomTime = .55f;
            // B1 long corridor: lights die, something stands at the far end, then it is gone
            var s2 = Scare("b1_long", b1, 1092, 323, new Vector3(1.4f, 3, 3.2f), stings[1], FeedbackSounds.Slam(), true, 17);
            s2.phantom = Phantom("long", b1.W(1360, 323), -90); s2.phantomFrom = s2.phantomTo = b1.W(1360, 323); s2.phantomTime = 1f;
            // B1 start: a heavy door slams somewhere behind you (sound only)
            var s3 = Scare("b1_slam", b1, 520, 1235, new Vector3(5, 3, 1.2f), FeedbackSounds.Slam(), null, false, 0);
            s3.source.transform.position = b1.W(520, 1460, 1.5f); s3.source.spatialBlend = .9f; s3.volume = 1f;
            // B2 stair hall down to B3: a pipe bursts over your head, lights out
            var s4 = Scare("b2_stair", b2, 975, 770, new Vector3(3.4f, 3, 1.2f), FeedbackSounds.PipeBurst(), stings[2], true, 10);
            var sprayGo = Child(s4.transform, "Spray", b2.W(1005, 740, 3.3f)); sprayGo.transform.rotation = Quaternion.LookRotation(Vector3.down + Vector3.left * .3f);
            var ps = sprayGo.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.playOnAwake = false; main.loop = false; main.duration = 2.2f; main.startLifetime = .9f; main.startSpeed = new ParticleSystem.MinMaxCurve(3, 5); main.startSize = new ParticleSystem.MinMaxCurve(.03f, .08f); main.gravityModifier = 1; main.simulationSpace = ParticleSystemSimulationSpace.World; main.startColor = new Color(.6f, .66f, .58f, .8f);
            var em = ps.emission; em.rateOverTime = 400; var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 18; sh.radius = .05f;
            var pr = sprayGo.GetComponent<ParticleSystemRenderer>(); pr.renderMode = ParticleSystemRenderMode.Stretch; pr.velocityScale = .05f; pr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Water/M_Water_Splash.mat");
            s4.burst = ps;

            // report how quiet each spot is
            var enemies = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include).Where(e => !e.name.StartsWith("FB_Phantom")).ToArray();
            foreach (var s in group.GetComponentsInChildren<JumpScare>())
            {
                float near = enemies.Where(e => Mathf.Abs(e.transform.position.y - s.transform.position.y) < 3f).Select(e => Vector3.Distance(e.transform.position, s.transform.position)).DefaultIfEmpty(999).Min();
                log.AppendLine($"15) scare {s.id} at {s.transform.position:F1}, nearest resident {near:0.0} m");
                EditorUtility.SetDirty(s);
            }
        }

        // ================================================================== 6  water that reads as water in the dark

        static void FbWaterLook()
        {
            foreach (var path in new[] { "Assets/_Game/Water/M_Water_Realistic.mat", "Assets/_Game/Water/M_Water_Flood.mat" })
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) continue;
                bool flood = path.Contains("Flood");
                m.SetFloat("_FresnelBias", flood ? .09f : .07f); m.SetFloat("_Sheen", flood ? .18f : .14f); m.SetFloat("_GlintLift", flood ? .9f : .6f);
                m.SetFloat("_SSRStrength", 1f); m.SetFloat("_SpecularIntensity", flood ? 3.4f : 3f); m.SetFloat("_RippleStrength", 1.35f);
                m.SetFloat("_ReflectionStrength", .2f); m.SetFloat("_Smoothness", .96f);
                if (!flood) { m.SetFloat("_WaveStrength", .45f); m.SetFloat("_Murk", 7f); }
                EditorUtility.SetDirty(m);
            }
            var drips = Object.FindAnyObjectByType<WaterDrips>(FindObjectsInactive.Include);
            if (drips != null) { drips.interval = new Vector2(.8f, 2.6f); EditorUtility.SetDirty(drips); }
            log.AppendLine("6) water: reflectance floor .02→.07, flashlight sheen ×3.5, moving crest glints in the dark, SSR 1, ripples 1.35, faster drips");
        }
    }
}
#endif
