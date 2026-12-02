#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using SP = Reservoir.Editor.SignagePainter;

namespace Reservoir.Editor
{
    /// <summary>
    /// Final exit: pillar code clues (red spray ①–④ on four pillars along the route), the B3 keypad, barred cage gates
    /// in the two side niches next to the exit with residents behind them, the rising flood, alarm, and the
    /// 60 s hold-out (ExitSequence). Can be applied in place (<see cref="ApplyExitSequence"/>) or as part of STEP 21.
    /// </summary>
    public static partial class FloorLayoutPass
    {
        public const string ExitCode = "7392";
        const string ExitOut = "Assets/_Game/FloorLayout/Exit";

        // order, digit, floor, pillar px/py/size — only on the B3 hall pillars (the last stage), in walking order
        static readonly (int order, char digit, string floor, float px, float py, float size)[] CodePillars =
        {
            (1, ExitCode[0], "B3", 1035, 1105, 1.6f),  // first row after the stair
            (2, ExitCode[1], "B3", 870, 880, 1.6f),
            (3, ExitCode[2], "B3", 1035, 690, 1.6f),
            (4, ExitCode[3], "B3", 870, 520, 1.6f),   // last row before the exit apse
        };

        // B3 side niches next to the exit apse: (name, opening x px, py0, py1, hall side +1 = +x, cage spots)
        static readonly (string name, float x, float y0, float y1, float hallSide, (float px, float py)[] spots)[] Cages =
        {
            ("W", 765, 370, 520, +1, new[] { (716f, 400f), (700f, 448f), (722f, 495f) }),
            ("E", 1145, 355, 500, -1, new[] { (1190f, 385f), (1205f, 430f), (1185f, 474f) }),
        };

        public static string ApplyExitSequence()
        {
            log.Clear(); mats.Clear(); quads.Clear();
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var all = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            root = all.FirstOrDefault(t => t.name == RootName);
            gameplay = all.FirstOrDefault(t => t.name == GameplayName);
            if (root == null || gameplay == null) return "STEP 21 layout not found";
            Materials(); DefineFloors();
            mission = Object.FindAnyObjectByType<MissionManager>(FindObjectsInactive.Include);
            subtitles = Object.FindAnyObjectByType<StorySubtitles>(FindObjectsInactive.Include);
            hud = Object.FindAnyObjectByType<CombatHUD>(FindObjectsInactive.Include);
            BuildExitSequence();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        static void BuildExitSequence()
        {
            if (!AssetDatabase.IsValidFolder(ExitOut)) AssetDatabase.CreateFolder("Assets/_Game/FloorLayout", "Exit");
            foreach (var n in new[] { "ExitSequence", "Story_clue_b2", "Story_clue_b3" }) { var o = gameplay.Find(n); if (o != null) Object.DestroyImmediate(o.gameObject); }
            var oldClues = root.Find("ExitClues"); if (oldClues != null) Object.DestroyImmediate(oldClues.gameObject);

            var seqGo = new GameObject("ExitSequence"); seqGo.transform.SetParent(gameplay, false);
            var apse = b3.W(B3ApseCentre.x, B3ApseCentre.y); float r = B3ApseRadiusPx * S;
            seqGo.transform.position = new Vector3(apse.x, B3Y, apse.z);
            var seq = seqGo.AddComponent<ExitSequence>();
            seq.mission = mission; seq.subtitles = subtitles;

            // ---- door: never opens by itself in this level
            var door = Object.FindAnyObjectByType<EscapeDoor>(FindObjectsInactive.Include);
            if (door != null) { var so = new SerializedObject(door); so.FindProperty("requireCode").boolValue = true; so.ApplyModifiedPropertiesWithoutUndo(); seq.door = door; }
            log.AppendLine("escape door requires code: " + (door != null));

            // ---- audio
            var clips = Clips();
            AudioSource Src(string n, Vector3 pos, float blend, float vol, float maxD)
            {
                var g = new GameObject(n); g.transform.SetParent(seqGo.transform, false); g.transform.position = pos;
                var s = g.AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = blend; s.volume = vol; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 4; s.maxDistance = maxD; return s;
            }
            seq.alarmSource = Src("Alarm", new Vector3(apse.x, B3Y + 4.5f, apse.z + r - 1f), .85f, .8f, 60);
            seq.gateSource = Src("Gates", b3.W(955, 440, 2f), .5f, 1f, 50);
            seq.floodSource = Src("Flood", b3.W(955, 700, 1f), .3f, .9f, 60);
            seq.alarmClip = clips["alarm"]; seq.gateClip = clips["grind"]; seq.gateSlamClip = clips["slam"];
            seq.floodClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/amb_pipe_flow.wav");
            seq.roarClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/enemy_alert_1.wav");

            // ---- alarm beacons (red, pulsing)
            var lights = new List<Light>();
            foreach (var (px, py) in new[] { (870f, 300f), (1040f, 300f), (955f, 640f) })
            {
                var l = new GameObject("AlarmLight").AddComponent<Light>(); l.transform.SetParent(seqGo.transform, false);
                l.transform.position = b3.W(px, py, 5.3f); l.type = LightType.Point; l.color = new Color(1f, .12f, .06f); l.intensity = 9f; l.range = 16f; l.shadows = LightShadows.None;
                var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere); bulb.name = "Beacon"; Object.DestroyImmediate(bulb.GetComponent<Collider>());
                bulb.transform.SetParent(l.transform, false); bulb.transform.localPosition = Vector3.up * .45f; bulb.transform.localScale = Vector3.one * .22f;
                bulb.GetComponent<Renderer>().sharedMaterial = emissiveRed; lights.Add(l);
            }
            seq.alarmLights = lights.ToArray();

            // ---- cage gates + caged residents
            var template = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include)
                .Where(e => e.GetComponent<EnemyAnimatorDriver>() != null && e.GetComponentsInChildren<EnemyHitbox>(true).Any(h => h.name.StartsWith("HB_")) && !e.name.StartsWith("ExitCage"))
                .OrderBy(e => e.name).FirstOrDefault();
            var gates = new List<Transform>(); var caged = new List<GameObject>();
            foreach (var cage in Cages)
            {
                float zA = b3.W(cage.x, cage.y0).z, zB = b3.W(cage.x, cage.y1).z, len = Mathf.Abs(zA - zB);
                var at = new Vector3(b3.W(cage.x, 0).x, B3Y, (zA + zB) * .5f);
                gates.Add(Gate("CageGate_" + cage.name, seqGo.transform, at, len, cage.hallSide));
                if (template == null) continue;
                for (int i = 0; i < cage.spots.Length; i++)
                {
                    var e = Object.Instantiate(template.gameObject, seqGo.transform);
                    e.name = $"ExitCage_{cage.name}_{i + 1}";
                    e.transform.SetPositionAndRotation(b3.W(cage.spots[i].px, cage.spots[i].py, .05f), Quaternion.Euler(0, cage.hallSide > 0 ? 90 : -90, 0));
                    var id = e.GetComponent<StableSaveId>(); if (id == null) id = e.AddComponent<StableSaveId>(); id.Assign($"exit_cage_{cage.name.ToLowerInvariant()}{i + 1}");
                    e.SetActive(false); caged.Add(e);
                }
            }
            seq.gates = gates.ToArray(); seq.caged = caged.ToArray();
            log.AppendLine($"cage gates {gates.Count}, caged residents {caged.Count} (template {(template ? template.name : "none")})");

            // ---- flood over the whole B3 floor (hall, niches, apse, exit passage)
            var lo = b3.W(640, 1315); var hi = b3.W(1260, -140);
            var centre = new Vector3((lo.x + hi.x) * .5f, B3Y, (lo.z + hi.z) * .5f); var size = new Vector3(Mathf.Abs(hi.x - lo.x), 0, Mathf.Abs(hi.z - lo.z));
            var surf = GameObject.CreatePrimitive(PrimitiveType.Cube); surf.name = "FloodSurface"; Object.DestroyImmediate(surf.GetComponent<Collider>());
            surf.transform.SetParent(seqGo.transform, false); surf.transform.position = centre + Vector3.up * .02f; surf.transform.localScale = new Vector3(size.x, .02f, size.z);
            surf.GetComponent<Renderer>().sharedMaterial = waterMat; surf.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var zone = new GameObject("FloodZone"); zone.transform.SetParent(seqGo.transform, false); zone.transform.position = centre + Vector3.up * .45f;
            var box = zone.AddComponent<BoxCollider>(); box.size = new Vector3(size.x, .9f, size.z); box.isTrigger = true;
            zone.AddComponent<WaterZone>();
            seq.floodSurface = surf.transform; seq.floodZone = box;

            // ---- keypad
            var signs = root.Find("Signs");
            var pad = signs != null ? signs.Find("Keypad") : null;
            if (pad != null)
            {
                var old = pad.GetComponent<ExitKeypad>(); if (old != null) Object.DestroyImmediate(old);
                var kp = pad.gameObject.AddComponent<ExitKeypad>();
                kp.code = ExitCode; kp.mission = mission; kp.sequence = seq;
                kp.worldLabel = signs.Find("Keypad_Label")?.GetComponent<TMP_Text>();
                var src = pad.GetComponent<AudioSource>(); if (src == null) src = pad.gameObject.AddComponent<AudioSource>(); src.playOnAwake = false; src.spatialBlend = .8f; src.maxDistance = 12; src.rolloffMode = AudioRolloffMode.Linear;
                kp.source = src; kp.pressClip = clips["press"]; kp.acceptClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/ui_confirm.wav"); kp.rejectClip = clips["reject"];
                EditorUtility.SetDirty(kp);
                KeypadNote(pad);
            }
            log.AppendLine("keypad: " + (pad != null ? "wired, code " + ExitCode : "MISSING"));

            // ---- clues
            CodeClues();
            Zone("clue_b2", b2, 322, 1150, new Vector3(7, 3, 4), null, "이 기둥에도 빨간 숫자가... 동그라미 3.");
            Zone("clue_b3", b3, 955, 760, new Vector3(14, 3, 2), null, "또 빨간 숫자... 동그라미 4.", "위층 기둥들에도 이런 게 있었지?");

            // ---- HUD countdown
            seq.countdownText = BuildExitCountdown();
            EditorUtility.SetDirty(seq);
        }

        static Transform Gate(string name, Transform parent, Vector3 at, float len, float hallSide)
        {
            var g = new GameObject(name).transform; g.SetParent(parent, false); g.position = at;
            const float H = 3.5f;
            var steel = mats["steel"];
            void Bar(Vector3 local, Vector3 scale)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(b.GetComponent<Collider>());
                b.transform.SetParent(g, false); b.transform.localPosition = local; b.transform.localScale = scale; b.GetComponent<Renderer>().sharedMaterial = steel;
            }
            for (float z = -len / 2 + .1f; z <= len / 2 - .05f; z += .16f) Bar(new Vector3(0, H / 2, z), new Vector3(.045f, H, .045f));
            foreach (float y in new[] { .08f, 1.2f, 2.35f, H - .06f }) Bar(new Vector3(0, y, 0), new Vector3(.08f, .1f, len));
            Bar(new Vector3(0, H / 2, -len / 2), new Vector3(.1f, H, .1f)); Bar(new Vector3(0, H / 2, len / 2), new Vector3(.1f, H, .1f));
            var col = g.gameObject.AddComponent<BoxCollider>(); col.center = new Vector3(0, H / 2, 0); col.size = new Vector3(.2f, H, len);
            // header wall above the 3.5 m gate; the gate slides up behind it
            var lintel = GameObject.CreatePrimitive(PrimitiveType.Cube); lintel.name = name + "_Header"; Object.DestroyImmediate(lintel.GetComponent<Collider>());
            lintel.transform.SetParent(parent, false);
            lintel.transform.position = at + new Vector3(hallSide * .22f, H + .05f + (B3H - H) * .5f, 0);
            lintel.transform.localScale = new Vector3(.3f, B3H - H + .1f, len + .4f);
            lintel.GetComponent<Renderer>().sharedMaterial = mats["wallB3"];
            return g;
        }

        // ------------------------------------------------------------------ clues

        static void CodeClues()
        {
            var clues = new GameObject("ExitClues").transform; clues.SetParent(root, false);
            foreach (var (order, digit, floor, px, py, size) in CodePillars)
            {
                var f = floor == "B1" ? b1 : floor == "B2" ? b2 : b3;
                var c = f.W(px, py);
                bool wide = size > 1f;
                float w = wide ? 1.1f : size * .92f, h = wide ? .52f : .72f, y = f.y + (wide ? .85f : .95f);
                var mat = SprayMaterial($"clue_{order}", w, h, order, digit);
                var pg = new GameObject($"Clue_{order}_{floor}").transform; pg.SetParent(clues, false); pg.position = new Vector3(c.x, f.y, c.z);
                int k = 0;
                foreach (var n in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                {
                    var rot = Quaternion.LookRotation(-n, Vector3.up) * Quaternion.Euler(0, 0, (k++ % 2 == 0 ? 1 : -1) * 3.5f);
                    Quad(pg, "Spray", new Vector3(c.x, y, c.z) + n * (size / 2 + .006f), rot, w, h, mat);
                }
            }
            log.AppendLine("code clues on " + CodePillars.Length + " pillars: " + ExitCode);
        }

        /// <summary>Red spray paint: circled order number + the digit, alpha from the paint, cut-out.</summary>
        static Material SprayMaterial(string id, float w, float h, int order, char digit)
        {
            int px = 512, pxH = Mathf.RoundToInt(px * h / w);
            Texture2D raw;
            using (var p = new SP(px, pxH, Color.black))
            {
                bool wide = w / h > 1.3f;
                var white = Color.white;
                if (wide)
                {
                    float rr = pxH * .3f;
                    for (float k = 1f; k > .9f; k -= .025f) p.Ring(pxH * .42f, pxH * .5f, rr * k, white);
                    p.Text(pxH * .42f - rr, pxH * .5f - rr, rr * 2, rr * 2, order.ToString(), rr * 1.3f, white, TextAlignmentOptions.Center, true, 0, 0, -6);
                    p.Text(pxH * .85f, pxH * .02f, px - pxH * .9f, pxH * .95f, digit.ToString(), pxH * .85f, white, TextAlignmentOptions.TopLeft, true, 0, 0, -8);
                    p.Box(pxH * .8f, pxH * .9f, px * .55f, pxH * .04f, white).rectTransform.localRotation = Quaternion.Euler(0, 0, 2.5f);
                }
                else
                {
                    float rr = px * .27f;
                    for (float k = 1f; k > .9f; k -= .025f) p.Ring(px * .5f, pxH * .22f, rr * k, white);
                    p.Text(px * .5f - rr, pxH * .22f - rr, rr * 2, rr * 2, order.ToString(), rr * 1.4f, white, TextAlignmentOptions.Center, true, 0, 0, -6);
                    p.Text(0, pxH * .46f, px, pxH * .52f, digit.ToString(), pxH * .42f, white, TextAlignmentOptions.Center, true, 0, 0, -7);
                }
                raw = p.BakeRaw();
            }
            // paint colour + spray speckle / overspray from the white mask
            var paint = new Color(.72f, .05f, .04f);
            var pix = raw.GetPixels(); var rnd = new System.Random(order * 31);
            int W = raw.width, Hh = raw.height;
            var outPix = new Color[pix.Length];
            for (int y = 0; y < Hh; y++)
                for (int x = 0; x < W; x++)
                {
                    float m = pix[y * W + x].r;
                    // a little overspray around the strokes
                    float halo = 0; for (int s = 0; s < 3; s++) { int ox = x + rnd.Next(-6, 7), oy = y + rnd.Next(-6, 7); if (ox >= 0 && oy >= 0 && ox < W && oy < Hh) halo = Mathf.Max(halo, pix[oy * W + ox].r * .45f); }
                    float a = Mathf.Clamp01(Mathf.Max(m, halo * (rnd.NextDouble() < .35 ? 1f : 0f)));
                    float shade = .8f + .25f * (float)rnd.NextDouble();
                    outPix[y * W + x] = new Color(paint.r * shade, paint.g * shade, paint.b * shade, a);
                }
            // drips under the heaviest strokes
            for (int d = 0; d < 6; d++)
            {
                int x0 = rnd.Next(W / 8, W - W / 8); int yTop = -1;
                for (int y = 0; y < Hh; y++) if (outPix[y * W + x0].a > .9f) { yTop = y; break; }   // texture y=0 is the bottom
                if (yTop < 0) continue;
                int len = rnd.Next(Hh / 10, Hh / 4);
                for (int y = yTop; y > Mathf.Max(0, yTop - len); y--) for (int dx = -1; dx <= 1; dx++) { int xx = x0 + dx; if (xx >= 0 && xx < W) outPix[y * W + xx] = new Color(paint.r * .85f, paint.g, paint.b, Mathf.Max(outPix[y * W + xx].a, 1f - (yTop - y) / (float)len * .6f)); }
            }
            raw.SetPixels(outPix); raw.Apply();
            {   // flattened preview on concrete grey, for checking the shape (alpha is not visible in the asset preview)
                var prev = new Texture2D(W, Hh, TextureFormat.RGB24, false); var pp = new Color[outPix.Length];
                for (int i = 0; i < pp.Length; i++) pp[i] = Color.Lerp(new Color(.6f, .6f, .58f), outPix[i], outPix[i].a > .4f ? 1f : 0f);
                prev.SetPixels(pp); prev.Apply(); var pd = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "Exit")); Directory.CreateDirectory(pd);
                File.WriteAllBytes(Path.Combine(pd, "spray_" + id + "_preview.png"), prev.EncodeToPNG()); Object.DestroyImmediate(prev);
            }
            string texPath = ExitOut + "/spray_" + id + ".png";
            File.WriteAllBytes(texPath, raw.EncodeToPNG()); Object.DestroyImmediate(raw);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(texPath); imp.alphaIsTransparency = true; imp.mipmapEnabled = true; imp.wrapMode = TextureWrapMode.Clamp; imp.SaveAndReimport();
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            string matPath = ExitOut + "/mat_spray_" + id + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, matPath); }
            mat.SetTexture("_BaseMap", tex); mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_AlphaClip", 1); mat.SetFloat("_Cutoff", .4f); mat.EnableKeyword("_ALPHATEST_ON"); mat.renderQueue = 2450;
            mat.SetFloat("_Smoothness", .25f); mat.SetFloat("_Metallic", 0);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void KeypadNote(Transform pad)
        {
            const float w = .22f, h = .29f;
            var mat = BakeSign("exit_note", w, h, 700, p =>
            {
                p.Box(0, 0, p.W, p.H, SP.Paper);
                p.Pict("tape", p.W / 2 - 90, -18, 180, 56, new Color(.9f, .88f, .75f, .75f));
                p.Hand(40, 70, p.W - 70, p.H - 120,
                    "출입구 비번\n자꾸 까먹어서\n이 홀 기둥에 적어둠!!\n\n순서대로\n1 → 2 → 3 → 4\n(동그라미 숫자)\n\n계단 쪽부터\n          - 시설기사 박", 44, -2.5f);
                p.Hand(40, p.H - 110, p.W - 70, 80, "빨간 스프레이", 34, 3f, new Color(.75f, .08f, .06f));
            }, .5f, 0, true);
            // on the wall just to the right of the keypad
            var fwd = pad.forward; var pos = pad.position + pad.right * .45f + Vector3.up * .02f;
            var rot = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(0, 0, -4f);
            Physics.SyncTransforms();
            if (Physics.Raycast(pos - fwd * .4f, fwd, out var hit, 1.5f, ~0, QueryTriggerInteraction.Ignore) && hit.collider.transform != pad)
            { pos = hit.point - fwd * .004f; rot = Quaternion.LookRotation(-hit.normal, Vector3.up) * Quaternion.Euler(0, 0, -4f); }
            var clues = root.Find("ExitClues") ?? new GameObject("ExitClues").transform;
            if (clues.parent == null) clues.SetParent(root, false);
            Quad(clues, "KeypadNote", pos, rot, w, h, mat);
        }

        // ------------------------------------------------------------------ HUD

        /// <summary>"EXIT UNLOCK 00:42" at the top centre of the bodycam HUD (hidden until the hold-out starts).</summary>
        public static TMP_Text BuildExitCountdown()
        {
            var hudRoot = Object.FindAnyObjectByType<BodycamHud>(FindObjectsInactive.Include);
            if (hudRoot == null) return null;
            var old = hudRoot.transform.Find("ExitCountdown"); if (old != null) Object.DestroyImmediate(old.gameObject);
            var t = BodycamHudBuilder.Txt("ExitCountdown", hudRoot.transform, new Vector2(.5f, 1f), new Vector2(0, -64), new Vector2(700, 56), "EXIT UNLOCK  01:00", 40, BodycamHud.Amber, TextAlignmentOptions.Top, false);
            t.characterSpacing = 4; t.gameObject.SetActive(false);
            var seq = Object.FindAnyObjectByType<ExitSequence>(FindObjectsInactive.Include);
            if (seq != null) { seq.countdownText = t; EditorUtility.SetDirty(seq); }
            return t;
        }

        // ------------------------------------------------------------------ sounds

        static Dictionary<string, AudioClip> Clips()
        {
            const string dir = "Assets/_Game/Audio";
            var d = new Dictionary<string, AudioClip>();
            AudioClip Get(string name, Func<float[]> make, bool loop = false)
            {
                var c = AssetDatabase.LoadAssetAtPath<AudioClip>(dir + "/" + name + ".wav");
                return c != null ? c : SoundSynth.Save(dir, name, make(), loop);
            }
            // two-tone facility klaxon, 2 s loop
            d["alarm"] = Get("sfx_exit_alarm", () =>
            {
                var x = SoundSynth.Buf(2f);
                for (int i = 0; i < x.Length; i++)
                {
                    float t = SoundSynth.T(i), f = (t % 1f) < .5f ? 620f : 470f, ph = t * f;
                    float sq = Mathf.Sign(Mathf.Sin(2 * Mathf.PI * ph)) * .5f + Mathf.Sin(2 * Mathf.PI * ph * 2) * .25f;
                    float gate = Mathf.Clamp01(((t % .5f) / .02f)) * Mathf.Clamp01(((.5f - t % .5f) / .03f));
                    x[i] = sq * gate * .5f;
                }
                SoundSynth.Filter(x, SoundSynth.Biquad.LP(2400)); SoundSynth.Reverb(x, 1.6f, .35f);
                return SoundSynth.Master(SoundSynth.Loop(x, .05f), .8f, .8f, false);
            }, true);
            // heavy barred gate dragged up its rails
            d["grind"] = Get("sfx_gate_grind", () =>
            {
                var x = SoundSynth.Buf(3f);
                SoundSynth.Friction(x, .05f, 2.7f, 180, 3f, .8f, 11, 45f);
                SoundSynth.Friction(x, .1f, 2.6f, 900, 6f, .35f, 12, 90f);
                for (int k = 0; k < 7; k++) SoundSynth.Modal(x, .2f + k * .37f, .25f, new[] { 410f, 1130f, 2210f }, new[] { .35f, .2f, .12f }, new[] { 1f, .6f, .3f }, 20 + k);
                SoundSynth.Reverb(x, 2.2f, .45f);
                return SoundSynth.Master(x);
            });
            d["slam"] = Get("sfx_gate_slam", () =>
            {
                var x = SoundSynth.Buf(2.2f);
                SoundSynth.Thump(x, .01f, 1f, 70, .35f);
                SoundSynth.Modal(x, .01f, .8f, new[] { 230f, 615f, 1340f, 2700f }, new[] { 1.1f, .7f, .4f, .2f }, new[] { 1f, .7f, .45f, .25f }, 7);
                SoundSynth.Reverb(x, 2.6f, .5f);
                return SoundSynth.Master(x);
            });
            d["press"] = Get("sfx_keypad_press", () => { var x = SoundSynth.Buf(.12f); SoundSynth.Tone(x, 0, .07f, 1480, .5f); return SoundSynth.Master(x); });
            d["reject"] = Get("sfx_keypad_reject", () => { var x = SoundSynth.Buf(.55f); SoundSynth.Tone(x, 0, .18f, 190, .6f); SoundSynth.Tone(x, .24f, .25f, 160, .6f); SoundSynth.Filter(x, SoundSynth.Biquad.LP(1600)); return SoundSynth.Master(x); });
            return d;
        }
    }
}
#endif
