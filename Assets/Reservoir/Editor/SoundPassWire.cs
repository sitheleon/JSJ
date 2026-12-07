#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    public static partial class SoundPass
    {
        static AudioClip S(string name, float[] data, bool loop = false) => SoundSynth.Save(Folder, name, data, loop);

        /// <summary>Rewrites only amb_ventilation (the fan used to tick ~12×/s, heard as a machine-gun rattle).</summary>
        public static string RegenerateVentilation() { var c = S("amb_ventilation", Vent(), true); return c != null ? "amb_ventilation " + c.length.ToString("F1") + " s" : "failed"; }

        public static string Apply()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Game", "Audio");
            var sb = new StringBuilder();

            // ---------- assets ----------
            var magRelease = S("reload_mag_release", MagRelease()); var magDrop = S("reload_mag_drop", MagDrop());
            var magInsert = S("reload_mag_insert", MagInsert()); var slidePull = S("reload_slide_pull", SlidePullBack()); var slideSlam = S("reload_slide_release", SlideSlam());
            var stepsC = Enumerable.Range(0, 4).Select(i => S("step_concrete_" + i, Step(500 + i * 17, false))).ToArray();
            var stepsM = Enumerable.Range(0, 4).Select(i => S("step_metal_" + i, Step(600 + i * 19, true))).ToArray();
            var stepsW = Enumerable.Range(0, 6).Select(i => S("step_water_" + i, Splash(700 + i * 23))).ToArray();
            var wade = S("player_wade_loop", WadeLoop(), true);
            var land = S("player_land", Land()); var hurt = S("player_hurt", Hurt());
            var breath = S("player_breath_loop", BreathLoop(), true); var heart = S("player_heart_loop", HeartLoop(), true);
            var beep = S("bodycam_rec_beep", RecBeep());
            var pBottle = S("pickup_bottle", PickupBottle()); var pGlass = S("pickup_glass", PickupGlass());
            var dWater = S("use_water", DrinkWater()); var dBacchus = S("use_bacchus", DrinkBacchus());
            var click = S("flashlight_click", FlashClick()); var uiHover = S("ui_hover", UiHover()); var uiConfirm = S("ui_confirm", UiConfirm());
            var vent = S("amb_ventilation", Vent(), true); var hum = S("amb_electrical_hum", Hum(), true);
            var drips = S("amb_water_drops", Drips(210, .5f, 2.2f, 1.6f, .1f), true); var drips2 = S("amb_corridor_drops", Drips(220, .35f, 1.6f, 2.2f, .35f), true);
            var flow = S("amb_pipe_flow", PipeFlow(), true); var pumpHum = S("amb_pump_hum", PumpHum(), true);
            var room = S("amb_room_tone", RoomTone(), true); var drone = S("amb_menu_drone", MenuDrone(), true);
            var valve = S("sfx_valve_turn", ValveTurn()); var pSwitch = S("sfx_pump_switch", PumpSwitch()); var pStop = S("sfx_pump_stop", PumpStop());
            var pipe = S("sfx_pipe_impact", PipeImpact()); var flicker = S("sfx_flicker_buzz", FlickerBuzz()); var sting = S("sfx_discovery_stinger", Stinger());
            var groan = S("sfx_pipe_groan", Groan()); var zap = S("sfx_lights_zap", Zap());
            var eIdle = Enumerable.Range(0, 3).Select(i => S("enemy_idle_" + i, EnemyIdle(800 + i * 7))).ToArray();
            var eAlert = Enumerable.Range(0, 2).Select(i => S("enemy_alert_" + i, EnemyAlert(830 + i * 7))).ToArray();
            var eAttack = Enumerable.Range(0, 2).Select(i => S("enemy_attack_" + i, EnemyAttack(850 + i * 7))).ToArray();
            var eHit = Enumerable.Range(0, 2).Select(i => S("enemy_hit_" + i, EnemyHit(870 + i * 7))).ToArray();
            var eDeath = S("enemy_death", EnemyDeath());
            var eFall = Enumerable.Range(0, 2).Select(i => S("enemy_body_fall_" + i, BodyFall(950 + i * 7))).ToArray();
            var eSteps = Enumerable.Range(0, 3).Select(i => S("enemy_step_" + i, EnemyStep(890 + i * 7))).ToArray();
            AssetDatabase.SaveAssets();
            sb.AppendLine("generated " + AssetDatabase.FindAssets("t:AudioClip", new[] { Folder }).Length + " clips in " + Folder);

            // ---------- final level ----------
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var rnd = new System.Random(1);
            var map = new Dictionary<string, (AudioClip clip, float vol, float min, float max)>
            {
                { "Ventilation", (vent, .32f, 3, 15) }, { "ElectricalHum", (hum, .22f, 2, 9) }, { "WaterDrops", (drips, .45f, 4, 16) },
                { "CorridorDrops", (drips2, .45f, 3, 14) }, { "PipeFlow", (flow, .4f, 4, 18) }, { "PumpHum", (pumpHum, .55f, 5, 24) },
                { "PumpStop", (pStop, .95f, 4, 34) }, { "PumpSwitch", (pSwitch, .85f, 2, 22) }, { "ValveTurn", (valve, .85f, 2, 20) },
                { "MetalPipeImpact", (pipe, 1f, 6, 45) },
            };
            int filled = 0;
            foreach (var cue in Object.FindObjectsByType<ArtAudioCue>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string key = cue.name.Replace("_Audio", "");
                if (map.TryGetValue(key, out var m)) { cue.clip = m.clip; Tune(cue.source, m.vol, m.min, m.max); }
                else if (key == "ResidentAttack") { cue.clip = eAttack[rnd.Next(eAttack.Length)]; Tune(cue.source, .85f, 1.5f, 18); }
                else if (key == "ResidentHit") { cue.clip = eHit[rnd.Next(eHit.Length)]; Tune(cue.source, .8f, 1.5f, 16); }
                else continue;
                filled++; EditorUtility.SetDirty(cue); EditorUtility.SetDirty(cue.source);
            }
            sb.AppendLine("cues filled " + filled);

            // Horror events without a sound get one.
            foreach (var h in Object.FindObjectsByType<HorrorEventTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (h.cue != null && h.cue.clip != null) continue;
                AudioClip clip = h.kind switch { HorrorEventKind.Approach => flicker, HorrorEventKind.EnemyDiscovery => sting, HorrorEventKind.PumpStop => groan, HorrorEventKind.CorridorEntry => zap, _ => pipe };
                var old = h.transform.Find("HorrorSting_Audio"); if (old != null) Object.DestroyImmediate(old.gameObject);
                var g = new GameObject("HorrorSting_Audio"); g.transform.SetParent(h.transform, false);
                if (h.lights != null && h.lights.Length > 0 && h.lights[0] != null) g.transform.position = h.lights[0].transform.position;
                var src = g.AddComponent<AudioSource>(); src.playOnAwake = false;
                bool twoD = h.kind == HorrorEventKind.EnemyDiscovery;
                Tune(src, twoD ? .8f : .9f, 3, 30); src.spatialBlend = twoD ? 0 : 1;
                var cue = g.AddComponent<ArtAudioCue>(); cue.source = src; cue.clip = clip;
                h.cue = cue; EditorUtility.SetDirty(h);
                sb.AppendLine("horror " + h.name + " ← " + clip.name);
            }

            // Enemies: voice + feet.
            int enemies = 0;
            foreach (var hp in Object.FindObjectsByType<EnemyHealth>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var ai = hp.GetComponentInParent<EnemyAI>(true); if (ai == null) continue;
                var root = ai.transform;
                foreach (var n in new[] { "Voice_Audio", "Feet_Audio" }) { var o = root.Find(n); if (o != null) Object.DestroyImmediate(o.gameObject); }
                var voice = Src(root, "Voice_Audio", new Vector3(0, 1.5f, 0), .9f, 2f, 22f);
                var feet = Src(root, "Feet_Audio", new Vector3(0, .1f, 0), .7f, 1f, 12f);
                var ev = Comp<EnemyVoice>(ai.gameObject);
                ev.ai = ai; ev.health = hp; ev.voice = voice; ev.feet = feet; ev.idle = eIdle; ev.alert = eAlert; ev.steps = eSteps; ev.death = eDeath;
                var rag = ai.GetComponent<EnemyRagdoll>(); if (rag != null) { rag.impactSource = feet; rag.bodyFall = eFall; EditorUtility.SetDirty(rag); }
                EditorUtility.SetDirty(ev); enemies++;
            }
            sb.AppendLine("enemy voices " + enemies);

            // Player.
            var weapon = Object.FindAnyObjectByType<PlayerWeapon>();
            var player = weapon.gameObject; var cam = weapon.GetComponentInChildren<Camera>(true);
            foreach (var n in new[] { "Foley_Audio", "Breath_Audio", "Heart_Audio", "Wade_Audio", "RoomTone_Audio", "FlashlightClick_Audio" }) { var o = cam.transform.Find(n); if (o != null) Object.DestroyImmediate(o.gameObject); }
            var foleySrc = Src2D(cam.transform, "Foley_Audio", 1f);
            var breathSrc = Src2D(cam.transform, "Breath_Audio", 1f); breathSrc.clip = breath; breathSrc.loop = true;
            var heartSrc = Src2D(cam.transform, "Heart_Audio", 1f); heartSrc.clip = heart; heartSrc.loop = true;
            var wadeSrc = Src2D(cam.transform, "Wade_Audio", 1f); wadeSrc.clip = wade; wadeSrc.loop = true; wadeSrc.reverbZoneMix = .4f;
            var roomSrc = Src2D(cam.transform, "RoomTone_Audio", .16f); roomSrc.clip = room; roomSrc.loop = true; roomSrc.playOnAwake = true;
            var foley = Comp<PlayerFoley>(player);
            foley.body = player.GetComponent<CharacterController>(); foley.controller = player.GetComponent<ReservoirFirstPersonController>();
            foley.health = player.GetComponent<PlayerHealth>(); foley.hydration = player.GetComponent<PlayerHydration>(); foley.inventory = player.GetComponent<PlayerInventory>();
            foley.hud = Object.FindAnyObjectByType<BodycamHud>(FindObjectsInactive.Include);
            foley.oneShots = foleySrc; foley.breathLoop = breathSrc; foley.heartLoop = heartSrc; foley.wadeLoop = wadeSrc;
            foley.stepsConcrete = stepsC; foley.stepsMetal = stepsM; foley.stepsWater = stepsW; foley.land = land; foley.hurt = hurt; foley.recBeep = beep;
            foley.pickupBottle = pBottle; foley.pickupGlass = pGlass; foley.drinkWater = dWater; foley.drinkBacchus = dBacchus;
            EditorUtility.SetDirty(foley);

            var flash = player.GetComponent<PlayerFlashlight>();
            if (flash != null) { var c = Src2D(cam.transform, "FlashlightClick_Audio", .6f); c.clip = click; flash.clickSource = c; EditorUtility.SetDirty(flash); }

            // Pistol foley, keyed to the baked clip (slide lock, mag out, mag seat, slide slam; empty reload drops the mag).
            var driver = Object.FindAnyObjectByType<PistolViewModel>();
            if (driver != null)
            {
                var reloadTake = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/new/Gun Reload Sound Effect-(HD).wav");
                if (reloadTake != null)
                {
                    // One complete recording per reload; rack-only foley remains on its own animation.
                    driver.eventTimes = new[] { driver.reload.start + .001f, driver.emptyReload.start + .001f, 6.62f, 7.09f };
                    driver.eventClips = new[] { reloadTake, reloadTake, slidePull, slideSlam };
                }
                else
                {
                    driver.eventTimes = new[] { .62f, .75f, 1.69f, 2.09f, 3.55f, 3.93f, 4.22f, 5.09f, 6.62f, 7.09f };
                    driver.eventClips = new[] { slidePull, magRelease, magInsert, slideSlam, magRelease, magDrop, magInsert, slideSlam, slidePull, slideSlam };
                }
                driver.eventVolume = 1f;
                if (driver.eventSource != null) driver.eventSource.reverbZoneMix = .35f;
                EditorUtility.SetDirty(driver);
            }

            // Level-wide concrete reverb for every 3D source.
            var oldZone = GameObject.Find("LevelReverb"); if (oldZone != null) Object.DestroyImmediate(oldZone);
            var geo = GameObject.Find("LevelGeometry");
            var b = new Bounds(player.transform.position, Vector3.one);
            if (geo != null) foreach (var r in geo.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            var zone = new GameObject("LevelReverb").AddComponent<AudioReverbZone>();
            zone.transform.position = b.center; zone.reverbPreset = AudioReverbPreset.StoneCorridor;
            zone.minDistance = b.extents.magnitude; zone.maxDistance = b.extents.magnitude + 20;
            foreach (var s in new[] { foleySrc, breathSrc, heartSrc, roomSrc }) s.reverbZoneMix = s == foleySrc ? .45f : 0f;
            sb.AppendLine($"reverb zone r {zone.minDistance:F0}");

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());

            // ---------- main menu ----------
            EditorSceneManager.OpenScene(FrontendBuilder.MenuPath, OpenSceneMode.Single);
            foreach (var cue in Object.FindObjectsByType<ArtAudioCue>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (cue.name.StartsWith("MenuAmbience")) { cue.clip = drone; cue.loop = true; cue.source.spatialBlend = 0; cue.source.volume = .4f; EditorUtility.SetDirty(cue); EditorUtility.SetDirty(cue.source); sb.AppendLine("menu drone set"); }
            var session = Object.FindAnyObjectByType<GameStateManager>();
            var uiGo = session.transform.Find("UiSounds")?.gameObject ?? new GameObject("UiSounds");
            uiGo.transform.SetParent(session.transform, false);
            var uiSrc = Comp<AudioSource>(uiGo); uiSrc.playOnAwake = false; uiSrc.spatialBlend = 0; uiSrc.volume = .8f;
            var ui = Comp<UiSounds>(uiGo); ui.source = uiSrc; ui.hover = uiHover; ui.confirm = uiConfirm;
            EditorUtility.SetDirty(ui);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
            return sb.ToString();
        }

        static T Comp<T>(GameObject g) where T : Component { var c = g.GetComponent<T>(); return c != null ? c : g.AddComponent<T>(); }

        static void Tune(AudioSource s, float vol, float min, float max)
        {
            if (s == null) return;
            s.volume = vol; s.minDistance = min; s.maxDistance = max; s.rolloffMode = AudioRolloffMode.Logarithmic; s.dopplerLevel = 0; s.spatialBlend = 1; s.spread = 40;
        }

        static AudioSource Src(Transform parent, string name, Vector3 local, float vol, float min, float max)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localPosition = local;
            var s = g.AddComponent<AudioSource>(); s.playOnAwake = false; Tune(s, vol, min, max); return s;
        }

        static AudioSource Src2D(Transform parent, string name, float vol)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false);
            var s = g.AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = 0; s.volume = vol; s.dopplerLevel = 0; return s;
        }
    }
}
#endif
