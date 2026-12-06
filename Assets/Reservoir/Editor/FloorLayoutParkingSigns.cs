#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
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
    /// STEP 21 signage, restyled like a Korean apartment complex's underground parking garage (아파트 지하주차장):
    /// charcoal backlit boards with a floor-coloured level badge (B1 green / B2 orange / B3 blue), white arrows in circles,
    /// a floor-colour stripe along the bottom, plus painted zone codes and yellow-black guard bands on every pillar.
    /// </summary>
    public static partial class FloorLayoutPass
    {
        const string SignOut = "Assets/_Game/FloorLayout/Signs";
        static readonly Color Charcoal = SP.Hex("2B2F34"), CharcoalLine = SP.Hex("4A5058"), SubGrey = SP.Hex("AEB4BB");
        static readonly Color FloorB1 = SP.Hex("2FA04F"), FloorB2 = SP.Hex("EE7F12"), FloorB3 = SP.Hex("2A6FD0");
        static int signSeed = 101;

        static Color FloorColour(string code) => code == "B1" ? FloorB1 : code == "B2" ? FloorB2 : FloorB3;

        enum Dir { None, Left, Right, Up, Down }

        // ================================================================== designs

        static void ArrowDisc(SP p, float cx, float cy, float r, Dir d, Color disc, Color arrow)
        {
            p.Circle(cx, cy, r, disc);
            float s = r * 1.25f;
            var a = p.Pict(d == Dir.Left || d == Dir.Right ? "arrowR" : "arrowU", cx - s / 2, cy - s / 2, s, s, arrow);
            a.rectTransform.pivot = new Vector2(.5f, .5f); a.rectTransform.anchoredPosition = new Vector2(cx, -cy);
            a.rectTransform.localRotation = Quaternion.Euler(0, 0, d == Dir.Left || d == Dir.Down ? 180 : 0);
        }

        /// <summary>The classic parking-garage direction board: [B2] 급수 제어실 (WATER SUPPLY CONTROL) ( → )</summary>
        static void ParkingBoard(SP p, string floor, string main, string sub, Dir dir, string tag = null)
        {
            var fc = FloorColour(floor);
            p.Box(0, 0, p.W, p.H, Charcoal);
            p.Frame(10, 10, p.W - 20, p.H - 20, 3, CharcoalLine);
            float stripe = Mathf.Max(16, p.H * .055f);
            p.Box(0, p.H - stripe, p.W, stripe, fc);
            float pad = p.H * .09f, badge = p.H - stripe - pad * 2;
            p.Box(pad, pad, badge, badge, fc);
            p.Text(pad, pad + badge * .14f, badge, badge * .6f, floor, badge * .52f, SP.White, TextAlignmentOptions.Top, true);
            p.Text(pad, pad + badge * .72f, badge, badge * .2f, floor == "B1" ? "지하 1층" : floor == "B2" ? "지하 2층" : "지하 3층", badge * .13f, SP.White, TextAlignmentOptions.Top, true);
            float x = pad * 2 + badge + p.H * .04f;
            float right = dir == Dir.None ? p.W - pad : p.W - p.H * .62f - pad;
            // centre the tag / main / sub block in the area above the stripe
            float mainSize = p.H * .27f, subSize = p.H * .085f, tagSize = p.H * .075f;
            float block = (tag != null ? tagSize * 1.5f : 0) + mainSize * 1.1f + subSize * 1.3f;
            float y = (p.H - stripe - block) / 2;
            if (tag != null) { p.Text(x, y, right - x, tagSize * 1.4f, tag, tagSize, SubGrey, TextAlignmentOptions.TopLeft, true, 2); y += tagSize * 1.5f; }
            var t = p.Text(x, y, right - x, mainSize * 1.25f, main, mainSize, SP.White, TextAlignmentOptions.TopLeft, true, 4);
            t.enableAutoSizing = true; t.fontSizeMax = mainSize; t.fontSizeMin = mainSize * .5f; t.textWrappingMode = TextWrappingModes.NoWrap;
            p.Text(x + 4, y + mainSize * 1.1f, right - x, subSize * 1.4f, sub, subSize, SubGrey, TextAlignmentOptions.TopLeft, false, 6);
            if (dir != Dir.None) { float r = p.H * .27f; ArrowDisc(p, p.W - pad - r - p.H * .03f, (p.H - stripe) / 2, r, dir, SP.White, Charcoal); }
        }

        /// <summary>Start-area board: B1 level badge, dong list, then the way to the water facility.</summary>
        static void StartBoard(SP p)
        {
            ParkingBoard(p, "B1", "급수시설 · 저수조실", "WATER SUPPLY FACILITY", Dir.Right, "101동 · 102동 · 103동  지하주차장");
        }

        /// <summary>관리사무소 notice in the same family: white board, charcoal header, numbered items.</summary>
        static void OfficeBoard(SP p)
        {
            p.Box(0, 0, p.W, p.H, SP.White);
            float head = p.H * .3f;
            p.Box(0, 0, p.W, head, Charcoal);
            p.Box(0, head, p.W, 10, FloorB1);
            p.Text(40, head * .2f, p.W - 80, head * .7f, "관리사무소", head * .5f, SP.White, TextAlignmentOptions.TopLeft, true, 6);
            p.Text(40, head * .3f, p.W - 80, head * .5f, "MANAGEMENT OFFICE  ·  ☎ 내선 200", head * .24f, SubGrey, TextAlignmentOptions.TopRight, false, 3);
            string[] items = { "단수 신고 접수", "실종 신고 접수" };
            for (int i = 0; i < items.Length; i++)
            {
                float y = head + 40 + i * p.H * .24f, r = p.H * .075f;
                p.Circle(70, y + r + 4, r, Charcoal);
                p.Text(70 - r, y + 4 + r * .25f, r * 2, r * 1.6f, (i + 1).ToString(), r * 1.2f, SP.White, TextAlignmentOptions.Top, true);
                p.Text(70 + r + 30, y, p.W - 300, p.H * .2f, items[i], p.H * .14f, SP.Ink, TextAlignmentOptions.TopLeft, true, 2);
            }
            p.Text(40, p.H - p.H * .13f, p.W - 80, p.H * .1f, "평일 09:00 ~ 18:00   ·   야간 · 휴일은 경비실 (내선 100)", p.H * .065f, SP.Grey, TextAlignmentOptions.TopLeft);
        }

        /// <summary>Restricted-area board: charcoal top like the direction boards, hazard band below.</summary>
        static void ReservoirBoard(SP p)
        {
            p.Box(0, 0, p.W, p.H, Charcoal);
            p.Frame(10, 10, p.W - 20, p.H - 20, 3, CharcoalLine);
            float band = p.H * .3f;
            p.Text(50, p.H * .08f, p.W - 100, p.H * .3f, "임시 저류실", p.H * .25f, SP.White, TextAlignmentOptions.TopLeft, true, 6);
            p.Text(54, p.H * .4f, p.W - 100, p.H * .1f, "저수조실 No.2  ·  TEMPORARY STORAGE  ·  관계자 외 출입금지", p.H * .07f, SubGrey, TextAlignmentOptions.TopLeft, false, 3);
            p.Stripes(0, p.H - band, p.W, band, SP.Yellow, SP.Black);
            p.Box(p.W * .12f, p.H - band + band * .14f, p.W * .76f, band * .72f, SP.Yellow);
            float s = band * .62f, tx = p.W * .12f + 30;
            p.Pict("triangle", tx, p.H - band + band * .19f, s, s, SP.Black); p.Pict("triangleInner", tx, p.H - band + band * .19f, s, s, SP.Yellow); p.Pict("excl", tx, p.H - band + band * .19f, s, s, SP.Black);
            p.Text(tx + s + 20, p.H - band + band * .22f, p.W * .76f - s - 80, band * .6f, "오염수 주의  —  접근 · 접촉 금지", band * .42f, SP.Black, TextAlignmentOptions.TopLeft, true);
        }

        /// <summary>Painted pillar code: floor-colour block with the level, white block with the zone (B3 / C-05).</summary>
        static void PillarCode(SP p, string floor, string zone)
        {
            var fc = FloorColour(floor);
            float split = p.H * .42f;
            p.Box(0, 0, p.W, split, fc);
            p.Box(0, split, p.W, p.H - split, SP.White);
            p.Text(0, split * .1f, p.W, split * .9f, floor, split * .72f, SP.White, TextAlignmentOptions.Top, true, 4);
            var t = p.Text(0, split + (p.H - split) * .12f, p.W, (p.H - split) * .8f, zone, (p.H - split) * .55f, SP.Black, TextAlignmentOptions.Top, true, 2);
            t.enableAutoSizing = true; t.fontSizeMax = (p.H - split) * .55f; t.fontSizeMin = 10; t.textWrappingMode = TextWrappingModes.NoWrap;
        }

        // ================================================================== build

        static readonly Dictionary<string, Mesh> quads = new Dictionary<string, Mesh>();

        static Mesh SignQuad(float w, float h)
        {
            string key = w.ToString("0.###") + "x" + h.ToString("0.###");
            if (quads.TryGetValue(key, out var q) && q != null) return q;
            if (!AssetDatabase.IsValidFolder(SignOut)) AssetDatabase.CreateFolder("Assets/_Game/FloorLayout", "Signs");
            string path = SignOut + "/quad_" + key.Replace('.', '_') + ".asset";
            q = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (q == null)
            {
                q = new Mesh { name = "SignQuad_" + key };
                q.vertices = new[] { new Vector3(-w / 2, -h / 2, 0), new Vector3(w / 2, -h / 2, 0), new Vector3(-w / 2, h / 2, 0), new Vector3(w / 2, h / 2, 0) };
                q.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
                q.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
                q.tangents = Enumerable.Repeat(new Vector4(1, 0, 0, -1), 4).ToArray();
                q.triangles = new[] { 0, 2, 1, 2, 3, 1 };
                q.RecalculateBounds();
                AssetDatabase.CreateAsset(q, path);
            }
            quads[key] = q; return q;
        }

        /// <summary>Bakes a design into Signs/sign_{id}.png and a URP/Lit material (optionally backlit).</summary>
        static Material BakeSign(string id, float w, float h, int px, Action<SP> draw, float grime, float glow, bool painted = false)
        {
            if (!AssetDatabase.IsValidFolder(SignOut)) AssetDatabase.CreateFolder("Assets/_Game/FloorLayout", "Signs");
            int pxH = Mathf.RoundToInt(px * h / w);
            Texture2D tex;
            using (var p = new SP(px, pxH, Color.white)) { draw(p); tex = p.Bake(grime, signSeed++, painted, false); }
            string texPath = SignOut + "/sign_" + id + ".png";
            File.WriteAllBytes(texPath, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(texPath); imp.mipmapEnabled = true; imp.anisoLevel = 4; imp.wrapMode = TextureWrapMode.Clamp; imp.maxTextureSize = 2048; imp.SaveAndReimport();
            var map = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            string matPath = SignOut + "/mat_" + id + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, matPath); }
            m.SetTexture("_BaseMap", map); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", painted ? .12f : .5f); m.SetFloat("_Metallic", 0);
            if (glow > 0)
            {
                m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", map); m.SetColor("_EmissionColor", Color.white * glow);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else { m.DisableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black); }
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>A board: thin steel/aluminium box with the baked face on its readable (-z) side.</summary>
        static void Board(Transform parent, string name, Vector3 pos, float yaw, float w, float h, Action<SP> draw, float glow)
        {
            var rot = Quaternion.Euler(0, yaw, 0);
            // Walls are T thick around their grid line, so a sign placed on the line can end up inside the wall:
            // if a wall face lies in front of the sign, sit the sign on that face instead.
            Vector3 read = rot * Vector3.back;
            Physics.SyncTransforms();
            if (Physics.Raycast(pos + read * 1.2f, -read, out var hit, 1.2f, ~0, QueryTriggerInteraction.Ignore) && Vector3.Dot(hit.normal, read) > .7f)
            { log.AppendLine($"{name}: pushed out of wall by {Vector3.Distance(pos, hit.point):0.00} m"); pos = hit.point + read * .03f; }
            var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.SetPositionAndRotation(pos, rot);
            var back = GameObject.CreatePrimitive(PrimitiveType.Cube); back.name = "Housing"; Object.DestroyImmediate(back.GetComponent<Collider>());
            back.transform.SetParent(g.transform, false); back.transform.localScale = new Vector3(w + .03f, h + .03f, .05f);
            back.GetComponent<Renderer>().sharedMaterial = mats.TryGetValue("steel", out var st) ? st : null;
            var face = new GameObject("Face", typeof(MeshFilter), typeof(MeshRenderer));
            face.transform.SetParent(g.transform, false); face.transform.localPosition = new Vector3(0, 0, -.0265f);
            face.GetComponent<MeshFilter>().sharedMesh = SignQuad(w, h);
            face.GetComponent<MeshRenderer>().sharedMaterial = BakeSign(name.ToLowerInvariant(), w, h, 1600, draw, .45f, glow);
        }

        static void ParkingSigns(Transform signs)
        {
            const float lit = .55f; // backlit lightbox, like the real thing
            Board(signs, "Sign_B1", b1.W(520, 1233, 2.4f) + Vector3.back * .03f, 0, 2.0f, .6f, StartBoard, lit);
            Board(signs, "Sign_Report", b1.W(597, 1350, 1.8f) + Vector3.left * .03f, 90, 1.8f, .5f, OfficeBoard, 0);
            Board(signs, "Sign_ToB2", b1.W(1285, 360, 2.9f), 180, 2.4f, .45f, p => ParkingBoard(p, "B2", "급수 제어실  계단", "STAIRS TO B2  ·  WATER SUPPLY CONTROL", Dir.Down), lit);
            Board(signs, "Sign_Reservoir", b1.W(1515, 230, 2.2f) + Vector3.left * .03f, -90, 1.8f, .55f, ReservoirBoard, .2f);
            Board(signs, "Sign_Control", b2.W(1005, 1000, 2.9f) + Vector3.forward * .05f, 180, 3f, .6f, p => ParkingBoard(p, "B2", "급수 제어실", "WATER SUPPLY CONTROL  ·  가압펌프실", Dir.None), lit);
            Board(signs, "Sign_ToB3", b2.W(975, 670, 2.6f), 0, 1.4f, .45f, p => ParkingBoard(p, "B3", "계단", "STAIRS TO B3", Dir.Down), lit);
            Board(signs, "Sign_V1", b2.W(870, 917, 2.4f) + Vector3.right * .03f, -90, 1.4f, .4f, p => ParkingBoard(p, "B2", "밸브 1", "VALVE 1", Dir.Left), lit);
            Board(signs, "Sign_V2", b2.W(1140, 912, 2.4f) + Vector3.left * .03f, 90, 1.4f, .4f, p => ParkingBoard(p, "B2", "밸브 2", "VALVE 2", Dir.Right), lit);
        }

        static readonly (string floor, string zone, float px, float py, float size)[] PillarList =
        {
            ("B1", "A-1", 715, 1065, .6f), ("B1", "A-2", 790, 668, .5f), ("B1", "A-3", 852, 740, .5f),
            ("B2", "B-1", 457.5f, 921.5f, 1.4f), ("B2", "B-2", 1207.5f, 1028.75f, .9f), ("B2", "B-3", 1282.5f, 1028.75f, .9f),   // B2 redesign (FloorLayoutB2Redesign.cs)
            ("B3", "C-01", 870, 345, 1.6f), ("B3", "C-02", 1035, 345, 1.6f), ("B3", "C-03", 870, 520, 1.6f), ("B3", "C-04", 1035, 520, 1.6f),
            ("B3", "C-05", 870, 690, 1.6f), ("B3", "C-06", 1035, 690, 1.6f), ("B3", "C-07", 870, 880, 1.6f), ("B3", "C-08", 1035, 880, 1.6f),
            ("B3", "C-09", 870, 1105, 1.6f), ("B3", "C-10", 1035, 1105, 1.6f),
        };

        /// <summary>Zone codes painted on all four faces of every pillar + yellow/black guard band at the foot.</summary>
        static void PillarMarks()
        {
            var old = root.Find("PillarMarks"); if (old != null) Object.DestroyImmediate(old.gameObject);
            var marks = new GameObject("PillarMarks").transform; marks.SetParent(root, false);
            var guardMats = new Dictionary<float, Material>();
            foreach (var (floor, zone, px, py, size) in PillarList)
            {
                var f = floor == "B1" ? b1 : floor == "B2" ? b2 : b3;
                var c = f.W(px, py);
                float codeH = size > 1f ? 1.15f : .75f, codeW = size * (size > 1f ? .8f : .92f), codeY = f.y + 1.75f;
                float guardH = .5f;
                var codeMat = BakeSign("pillar_" + floor.ToLowerInvariant() + "_" + zone.ToLowerInvariant().Replace("-", ""), codeW, codeH, 600, p => PillarCode(p, floor, zone), .7f, 0, true);
                if (!guardMats.TryGetValue(size, out var guardMat))
                    guardMats[size] = guardMat = BakeSign("pillar_guard_" + Mathf.RoundToInt(size * 100), size, guardH, 600, p => p.Stripes(0, 0, p.W, p.H, SP.Yellow, SP.Black), .9f, 0, true);
                var pg = new GameObject("Pillar_" + floor + "_" + zone).transform; pg.SetParent(marks, false); pg.position = new Vector3(c.x, f.y, c.z);
                foreach (var n in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                {
                    var rot = Quaternion.LookRotation(-n, Vector3.up);
                    Quad(pg, "Code", new Vector3(c.x, codeY, c.z) + n * (size / 2 + .004f), rot, codeW, codeH, codeMat);
                    Quad(pg, "Guard", new Vector3(c.x, f.y + guardH / 2 + .02f, c.z) + n * (size / 2 + .004f), rot, size, guardH, guardMat);
                }
            }
            log.AppendLine("pillar marks: " + PillarList.Length);
        }

        static void Quad(Transform parent, string name, Vector3 pos, Quaternion rot, float w, float h, Material m)
        {
            var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(parent, false); g.transform.SetPositionAndRotation(pos, rot);
            g.GetComponent<MeshFilter>().sharedMesh = SignQuad(w, h);
            var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ================================================================== in-place update + shots

        /// <summary>Rebuilds only the STEP 21 signs and pillar marks in the current level (no layout / navmesh rebuild).</summary>
        public static string ApplyParkingSigns()
        {
            log.Clear(); mats.Clear(); quads.Clear(); signSeed = 101;
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var r = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == RootName);
            if (r == null) return "no " + RootName + " — run STEP 21 first";
            root = r;
            Materials(); DefineFloors();
            var signs = root.Find("Signs");
            if (signs == null) { signs = new GameObject("Signs").transform; signs.SetParent(root, false); }
            int removed = 0;
            foreach (Transform c in signs.Cast<Transform>().ToArray())
                if (c.name.StartsWith("Sign_")) { Object.DestroyImmediate(c.gameObject); removed++; }
            ParkingSigns(signs);
            PillarMarks();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            return $"old sign objects removed {removed}, boards {signs.Cast<Transform>().Count(t => t.name.StartsWith("Sign_"))}\n" + log;
        }

        /// <summary>Lit close-ups of every board and a few pillars → Screenshots/ParkingSigns.</summary>
        public static string ParkingSignShots()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var r = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == RootName);
            if (r == null) return "no layout";
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "ParkingSigns")); Directory.CreateDirectory(dir);
            var go = new GameObject("PSCam") { hideFlags = HideFlags.HideAndDontSave }; var cam = go.AddComponent<Camera>(); cam.enabled = false; cam.fieldOfView = 60; cam.nearClipPlane = .02f;
            var l = new GameObject("PSLight") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Light>(); l.type = LightType.Spot; l.range = 10; l.spotAngle = 70; l.intensity = 3f; l.color = new Color(1f, .96f, .9f); l.transform.SetParent(go.transform, false);
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var sb = new StringBuilder();
            try
            {
                void Shot(string file, Vector3 at, Vector3 from)
                {
                    go.transform.position = from; go.transform.LookAt(at);
                    BodycamPass.Render(cam, rt); var tex = BodycamPass.Read(rt);
                    File.WriteAllBytes(Path.Combine(dir, file + ".png"), tex.EncodeToPNG()); Object.DestroyImmediate(tex); sb.Append(file + " ");
                }
                foreach (Transform s in r.Find("Signs"))
                    if (s.name.StartsWith("Sign_")) Shot(s.name, s.position, s.position - s.forward * 2.4f + Vector3.down * .5f + s.right * .3f);
                var marks = r.Find("PillarMarks");
                if (marks != null)
                    foreach (var name in new[] { "Pillar_B1_A-1", "Pillar_B2_B-2", "Pillar_B3_C-05" })
                    {
                        var p = marks.Find(name); if (p == null) continue;
                        // shoot from the open side: the face direction with the most clear space in front of it
                        var eye = p.position + Vector3.up * 1.6f; Vector3 best = Vector3.back; float bestD = 0;
                        foreach (var n in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                        {
                            float d0 = Physics.Raycast(eye + n * 1f, n, out var h, 8f, ~0, QueryTriggerInteraction.Ignore) ? h.distance : 8f;
                            if (d0 > bestD) { bestD = d0; best = n; }
                        }
                        Shot(name, p.position + Vector3.up * 1.3f, eye + best * Mathf.Min(bestD + .5f, name.Contains("B3") ? 5.5f : 3.2f) + Vector3.Cross(best, Vector3.up) * .4f);
                    }
            }
            finally { Object.DestroyImmediate(l.gameObject); Object.DestroyImmediate(go); rt.Release(); Object.DestroyImmediate(rt); }
            return sb.ToString();
        }
    }
}
#endif
