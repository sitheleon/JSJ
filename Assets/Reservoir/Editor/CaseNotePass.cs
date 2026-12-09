#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using SP = Reservoir.Editor.SignagePainter;

namespace Reservoir.Editor
{
    /// <summary>
    /// 사건노트 pickups: a page torn from the officer's spiral field notebook (현장 메모), pinned on a wall at each incident
    /// site. [E] takes it and unlocks the matching 사건일지 entry (Runtime/Missions/CaseNote.cs).
    /// The page: torn top edge with ripped spiral holes (alpha cut-out), ruled lines + red margin, printed 일시/장소 fields
    /// filled in by hand, handwriting on the lines, red-pen emphasis, a red 확인 stamp, a water stain, a curled corner
    /// (bent mesh) and a red push pin. Built under STEP21_Gameplay/CN_CaseNotes, re-runnable; the B3 note keeps its name
    /// LastIncidentNote (FloorLayoutB3Redesign builds it with the same <see cref="BuildCaseNote"/>).
    /// </summary>
    public static partial class FloorLayoutPass
    {
        const string CaseNoteRoot = "CN_CaseNotes";
        const float NoteW = .40f, NoteH = .50f;

        /// <summary>
        /// One page. Body lines: "" = skip a ruled line, "!text" = red pen + underline, "#text" = big red (the door code).
        /// </summary>
        sealed class NoteSpec
        {
            public string id, no, time, place; public string[] lines; public int seed; public Vector2 stain;
            /// <summary>A finished page drawn by the user (Assets/_Game/FloorLayout/Notes); used as-is instead of the baked notebook page.</summary>
            public string image;
        }

        const string NoteImages = "Assets/_Game/FloorLayout/Notes/";

        // 2026-12-06: the user's four aged-paper pages replace the notebook pages, in order (incident 4 and the B2 note are gone)
        static readonly NoteSpec[] NoteSpecs =
        {
            new NoteSpec { id = "incident1", seed = 11, image = NoteImages + "case_paper_1.png" },
            new NoteSpec { id = "incident2", seed = 23, image = NoteImages + "case_paper_2.png" },
            new NoteSpec { id = "incident3", seed = 37, image = NoteImages + "case_paper_3.png" },
        };

        static readonly NoteSpec LastNoteSpec = new NoteSpec { id = "b3_arrive", seed = 67, image = NoteImages + "case_paper_4.png" };

        [MenuItem("Reservoir/Feedback/Apply Case Notes (사건노트 수집)")]
        public static void CaseNotesMenu() => EditorUtility.DisplayDialog("사건노트", ApplyCaseNotes(), "OK");

        public static string ApplyCaseNotes()
        {
            log.Clear(); quads.Clear();
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath)
                EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var all = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            var gp = all.FirstOrDefault(t => t.name == GameplayName && t.parent == null);
            if (gp == null) return "no " + GameplayName;
            var old = gp.Find(CaseNoteRoot); if (old != null) Object.DestroyImmediate(old.gameObject);
            var notes = new GameObject(CaseNoteRoot).transform; notes.SetParent(gp, false);
            Physics.SyncTransforms();

            // 2026-12-09: the pages lie on the floor of each incident site (dry floor the player walks over, never under
            // water or under a prop), lit from above and marked by CaseNoteBeacon so the player notices them.
            foreach (var spec in NoteSpecs)
            {
                var zone = all.FirstOrDefault(t => t != null && t.name == "Story_" + spec.id);
                if (zone == null) { log.AppendLine("missing Story_" + spec.id); continue; }
                if (!FloorSpot(zone.position, out var pos, out string why)) { log.AppendLine(spec.id + ": no dry floor (" + why + ")"); continue; }
                var note = BuildFloorNote(notes, "CaseNote_" + spec.id, pos, NoteW, NoteH, spec, "사건노트");
                log.AppendLine($"{spec.id}: zone {zone.position:F1} → floor {pos:F2} ({Vector3.ProjectOnPlane(pos - zone.position, Vector3.up).magnitude:0.0} m) {why}");
            }

            // B3: the last note, on the corridor floor in front of the wall it used to hang on
            var last = all.FirstOrDefault(t => t != null && t.name == "LastIncidentNote");
            var v2 = all.FirstOrDefault(t => t != null && t.name == B3V2Name);
            {
                // always from the same origin (in front of the wall spot FloorLayoutB3Redesign pins it to, corridor side +x),
                // with the current page switched off meanwhile so it does not push its own replacement away
                Vector3 near = NotePos + Vector3.right * .9f;
                bool restored = last == null;
                var parent = last != null ? last.parent : v2;
                if (last != null) { last.gameObject.SetActive(false); Physics.SyncTransforms(); }
                if (parent == null) log.AppendLine("missing LastIncidentNote and " + B3V2Name);
                else if (!FloorSpot(near, out var pos, out string why)) { log.AppendLine("b3_arrive: no dry floor (" + why + "), note left as it was"); if (last != null) last.gameObject.SetActive(true); }
                else
                {
                    int sibling = last != null ? last.GetSiblingIndex() : parent.childCount;
                    if (last != null) Object.DestroyImmediate(last.gameObject);
                    var n = BuildFloorNote(parent, "LastIncidentNote", pos, .50f, .62f, LastNoteSpec, "마지막 사건노트");
                    n.transform.SetSiblingIndex(Mathf.Min(sibling, parent.childCount - 1));
                    var wallLight = all.FirstOrDefault(t => t != null && t.name == "B3_NoteLight");
                    if (wallLight != null) wallLight.gameObject.SetActive(false);   // it lit the wall the page hung on
                    log.AppendLine($"b3_arrive: LastIncidentNote{(restored ? " (restored)" : "")} → floor {pos:F2} {why}");
                }
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            return log.ToString();
        }

        // ================================================================== on the floor

        /// <summary>Standing water: a water box (Water_*) or a WaterZone, except the B3 flood that only rises during the escape (off at start).</summary>
        static bool IsWater(Collider c) => c != null && c.GetComponentInParent<ExitSequence>() == null
            && (c.name.StartsWith("Water_") || c.GetComponentInParent<WaterZone>() != null);

        /// <summary>
        /// Volumes do not block a page: triggers, and colliders whose script handles OnTriggerEnter (StoryZone, ScareEvent,
        /// JumpScare, MissionZoneTrigger … set isTrigger only in Awake, so in the editor they still look solid).
        /// </summary>
        static bool IsVolume(Collider c) => c.isTrigger || c.GetComponents<MonoBehaviour>().Any(m => m != null && !(m is IInteractable)
            && m.GetType().GetMethod("OnTriggerEnter", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic) != null);

        /// <summary>
        /// The nearest spot to <paramref name="near"/> (rings out to 3.5 m) where a page can lie: level floor at the same
        /// height, no water (box or zone), nothing standing on it, head room for the light, on the NavMesh, clear of
        /// other pickups.
        /// </summary>
        static bool FloorSpot(Vector3 near, out Vector3 spot, out string why)
        {
            spot = default; why = ""; rejects.Clear();
            float? floorY = null;
            foreach (var h in Physics.RaycastAll(near + Vector3.up, Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                if (!IsWater(h.collider) && !IsVolume(h.collider) && h.normal.y > .8f) { floorY = h.point.y; break; }
            if (floorY == null) { why = "no floor under " + near.ToString("F1"); return false; }

            int rejected = 0;
            for (float r = 0f; r <= 3.51f; r += .35f)
            {
                int steps = r < .01f ? 1 : 14;
                Vector3 best = default; float bestD = float.MaxValue; bool found = false;
                for (int k = 0; k < steps; k++)
                {
                    float a = (k + r * 1.3f) / steps * Mathf.PI * 2f;
                    var p = new Vector3(near.x + Mathf.Cos(a) * r, floorY.Value, near.z + Mathf.Sin(a) * r);
                    if (!GoodFloor(p, floorY.Value, out var at)) { rejected++; continue; }
                    float d = (at - near).sqrMagnitude; if (d < bestD) { bestD = d; best = at; found = true; }
                }
                if (found) { spot = best; why = $"(r {r:0.0} m, {rejected} spots rejected)"; return true; }
            }
            why = $"{rejected} spots rejected: " + string.Join(", ", rejects.OrderByDescending(k => k.Value).Take(6).Select(k => k.Key + " x" + k.Value)); return false;
        }

        static readonly System.Collections.Generic.Dictionary<string, int> rejects = new System.Collections.Generic.Dictionary<string, int>();
        static bool Reject(string why) { rejects[why] = rejects.TryGetValue(why, out int n) ? n + 1 : 1; return false; }

        static bool GoodFloor(Vector3 p, float floorY, out Vector3 at)
        {
            at = p;
            var hits = Physics.RaycastAll(p + Vector3.up * 1.2f, Vector3.down, 2.4f, ~0, QueryTriggerInteraction.Ignore).Where(h => !IsVolume(h.collider)).OrderBy(h => h.distance).ToArray();
            if (hits.Length == 0) return Reject("no floor");
            var hit = hits[0];
            if (IsWater(hit.collider)) return Reject("water box " + hit.collider.name);
            if (hit.normal.y < .95f || Mathf.Abs(hit.point.y - floorY) > .2f) return Reject("not level floor: " + hit.collider.name);
            at = hit.point;
            foreach (var c in Physics.OverlapSphere(at + Vector3.up * .25f, .45f, ~0, QueryTriggerInteraction.Collide))
            {
                if (IsWater(c)) return Reject("water zone " + c.name);
                if (c.GetComponentInParent<IInteractable>() != null) return Reject("pickup " + c.name);
            }
            var block = Physics.OverlapBox(at + Vector3.up * .4f, new Vector3(.4f, .33f, .4f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            var solid = block.FirstOrDefault(c => !IsVolume(c));
            if (solid != null) return Reject("blocked by " + solid.name);
            if (Physics.RaycastAll(at + Vector3.up * .1f, Vector3.up, 1.9f, ~0, QueryTriggerInteraction.Ignore).Any(h => !IsVolume(h.collider))) return Reject("low ceiling");
            return UnityEngine.AI.NavMesh.SamplePosition(at, out _, .35f, UnityEngine.AI.NavMesh.AllAreas) || Reject("off navmesh");
        }

        /// <summary>A page lying face up at <paramref name="pos"/> with a breathing light above it and a <see cref="CaseNoteBeacon"/>.</summary>
        static GameObject BuildFloorNote(Transform parent, string name, Vector3 pos, float w, float h, NoteSpec spec, string title)
        {
            float yaw = (spec.seed * 47) % 360;
            var rot = Quaternion.LookRotation(Vector3.down, Quaternion.Euler(0, yaw, 0) * Vector3.forward);   // readable side (-forward) up
            var go = BuildCaseNote(parent, name, pos + Vector3.up * .004f, rot, w, h, spec, title, pinned: false);
            var col = go.GetComponent<BoxCollider>();   // generous, so a glance down at the page is enough
            var size = go.GetComponent<MeshFilter>().sharedMesh.bounds.size;
            col.size = new Vector3(size.x + .2f, size.y + .2f, .14f); col.center = new Vector3(0, 0, -.06f);

            var lg = new GameObject("Light"); lg.transform.SetParent(go.transform, false);
            lg.transform.position = pos + Vector3.up * 1.8f; lg.transform.rotation = Quaternion.LookRotation(Vector3.down);
            var l = lg.AddComponent<Light>(); l.type = LightType.Spot; l.spotAngle = 52f; l.innerSpotAngle = 20f;
            l.color = new Color(1f, .88f, .66f); l.intensity = 1.6f; l.range = 3.2f; l.shadows = LightShadows.None;

            var beacon = go.AddComponent<CaseNoteBeacon>(); beacon.glow = l; beacon.page = go.GetComponent<MeshRenderer>(); beacon.glowIntensity = 1.6f;
            EditorUtility.SetDirty(go);
            return go;
        }

        // ================================================================== the page

        /// <summary>A pinned notebook page at pos (readable side = -forward, like the sign quads) that [E] picks up.</summary>
        static GameObject BuildCaseNote(Transform parent, string name, Vector3 pos, Quaternion rot, float w, float h, NoteSpec spec, string title = "사건노트", bool pinned = true)
        {
            if (spec.image != null && AssetImporter.GetAtPath(spec.image) is TextureImporter si) { si.GetSourceTextureWidthAndHeight(out int iw, out int ih); if (iw > 0) h = w * ih / iw; }   // keep the page's own proportions
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(parent, false); go.transform.SetPositionAndRotation(pos, rot);
            go.GetComponent<MeshFilter>().sharedMesh = CurledPage(w, h, spec.seed);
            var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterial = BakeNote(spec, w, h); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (!pinned) { MakeCaseNote(go, spec.id, title, w, h); return go; }

            // push pin through the top centre
            var pin = new GameObject("Pin").transform; pin.SetParent(go.transform, false); pin.localPosition = new Vector3(w * .02f, h * .5f - h * .06f, 0);
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere); head.name = "Head"; Object.DestroyImmediate(head.GetComponent<Collider>());
            head.transform.SetParent(pin, false); head.transform.localPosition = new Vector3(0, 0, -.012f); head.transform.localScale = new Vector3(.016f, .016f, .011f);
            head.GetComponent<Renderer>().sharedMaterial = PinMaterial("case_pin_red", new Color(.72f, .07f, .06f), .75f, 0f);
            var neck = GameObject.CreatePrimitive(PrimitiveType.Cylinder); neck.name = "Neck"; Object.DestroyImmediate(neck.GetComponent<Collider>());
            neck.transform.SetParent(pin, false); neck.transform.localPosition = new Vector3(0, 0, -.005f); neck.transform.localRotation = Quaternion.Euler(90, 0, 0); neck.transform.localScale = new Vector3(.005f, .004f, .005f);
            neck.GetComponent<Renderer>().sharedMaterial = PinMaterial("case_pin_steel", new Color(.75f, .75f, .72f), .8f, 1f);

            MakeCaseNote(go, spec.id, title, w, h);
            return go;
        }

        static Material PinMaterial(string id, Color c, float smooth, float metal)
        {
            string path = SignOut + "/mat_" + id + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal); EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Page mesh: flat where it is pinned, bottom corners lifting off the wall (toward -z), a slight belly.</summary>
        static Mesh CurledPage(float w, float h, int seed)
        {
            string path = SignOut + $"/case_page_{Mathf.RoundToInt(w * 100)}x{Mathf.RoundToInt(h * 100)}_{seed}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool create = mesh == null; if (create) mesh = new Mesh();
            mesh.Clear(); mesh.name = "CasePage_" + seed;
            const int nx = 12, ny = 16;
            var rnd = new System.Random(seed);
            float curlR = .03f + (float)rnd.NextDouble() * .02f, curlL = .006f + (float)rnd.NextDouble() * .01f;
            var v = new Vector3[(nx + 1) * (ny + 1)]; var uv = new Vector2[v.Length];
            for (int y = 0; y <= ny; y++)
                for (int x = 0; x <= nx; x++)
                {
                    float u = x / (float)nx, t = y / (float)ny;   // t: 0 bottom, 1 top
                    float down = 1 - t;                               // 0 at the pin row
                    float belly = .003f * Mathf.Sin(Mathf.PI * u) * down;
                    float cr = Mathf.Pow(Mathf.Clamp01((down - .55f) / .45f), 2) * Mathf.Pow(Mathf.Clamp01((u - .45f) / .55f), 1.5f) * curlR;
                    float cl = Mathf.Pow(Mathf.Clamp01((down - .7f) / .3f), 2) * Mathf.Pow(Mathf.Clamp01((.4f - u) / .4f), 1.5f) * curlL;
                    v[y * (nx + 1) + x] = new Vector3((u - .5f) * w, (t - .5f) * h, -(belly + cr + cl));
                    uv[y * (nx + 1) + x] = new Vector2(u, t);
                }
            var tris = new System.Collections.Generic.List<int>();
            for (int y = 0; y < ny; y++)
                for (int x = 0; x < nx; x++)
                {
                    int bl = y * (nx + 1) + x, br = bl + 1, tl = bl + nx + 1, tr = tl + 1;
                    tris.AddRange(new[] { bl, tl, br, tl, tr, br });
                }
            mesh.vertices = v; mesh.uv = uv; mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            if (create) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>The user's page as an opaque, double-sided paper material (texture imported sharp enough to read up close).</summary>
        static Material ImageNote(NoteSpec s)
        {
            if (AssetImporter.GetAtPath(s.image) is TextureImporter ti)
            {
                ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.mipmapEnabled = true; ti.anisoLevel = 8;
                ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = 2048; ti.alphaSource = TextureImporterAlphaSource.None; ti.npotScale = TextureImporterNPOTScale.None;
                ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.SaveAndReimport();
            }
            var map = AssetDatabase.LoadAssetAtPath<Texture2D>(s.image);
            string matPath = SignOut + "/mat_case_note_" + s.id + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, matPath); }
            m.SetTexture("_BaseMap", map); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", .12f); m.SetFloat("_Metallic", 0);
            m.SetFloat("_AlphaClip", 0); m.DisableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 0);   // the curled corner shows its back
            m.renderQueue = -1;
            // emission map = the page, colour black: CaseNoteBeacon breathes it up through a property block so the page reads in the dark
            m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", map); m.SetColor("_EmissionColor", Color.black);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material BakeNote(NoteSpec s, float w, float h)
        {
            if (!AssetDatabase.IsValidFolder(SignOut)) AssetDatabase.CreateFolder("Assets/_Game/FloorLayout", "Signs");
            if (s.image != null) return ImageNote(s);
            const int W = 1000; int H = Mathf.RoundToInt(W * h / w);
            Color ruled = new Color(.45f, .62f, .82f, .55f), margin = new Color(.85f, .25f, .25f, .7f), red = new Color(.78f, .1f, .08f), print = new Color(.25f, .25f, .27f);
            Texture2D baked;
            using (var p = new SP(W, H, Color.white))
            {
                p.Box(0, 0, W, H, SP.Hex("EEEADB"));
                // printed header of the 현장 메모 pad
                p.Text(70, 96, 520, 70, "현장메모", 50, print, TMPro.TextAlignmentOptions.Left, true, 28);
                p.Text(W - 330, 104, 260, 60, "No. " + s.no, 38, print, TMPro.TextAlignmentOptions.Right, false);
                p.HLine(60, 170, W - 120, 4, print); p.HLine(60, 180, W - 120, 1.5f, print);
                p.Text(70, 200, 100, 50, "일시", 30, print); p.HLine(150, 244, 300, 2, print);
                p.Text(490, 200, 100, 50, "장소", 30, print); p.HLine(570, 244, W - 640, 2, print);
                p.Hand(160, 192, 300, 60, "12.06  " + s.time, 40, -1.5f);
                p.Hand(580, 192, W - 650, 60, s.place, 38, -1f);

                // ruled lines + red margin
                const float top = 320, step = 78;
                for (float y = top; y < H - 70; y += step) p.HLine(40, y, W - 80, 2, ruled);
                p.VLine(130, 270, H - 300, 3, margin);

                // handwriting sits on the lines
                float ly = top;
                foreach (var raw in s.lines)
                {
                    if (raw.Length == 0) { ly += step; continue; }
                    if (raw[0] == '#')
                    {
                        p.Hand(160, ly + step * .05f, W - 200, step * 1.6f, raw.Substring(1), 92, -2.5f, red);
                        p.HLine(160, ly + step * 1.75f, 560, 5, red); p.HLine(175, ly + step * 1.75f + 12, 520, 3, red);
                        ly += step * 2; continue;
                    }
                    bool hot = raw[0] == '!'; string text = hot ? raw.Substring(1) : raw;
                    p.Hand(160, ly + step - 60, W - 200, step, text, 48, -1f, hot ? red : (Color?)null);
                    if (hot) p.HLine(158, ly + step + 3, Mathf.Min(W - 220, 34 * text.Length + 40), 4, red);
                    ly += step;
                }

                // red 확인 stamp, bottom right
                float sx = W - 250, sy = H - 290;
                p.Ring(sx + 95, sy + 95, 95, new Color(.8f, .12f, .1f, .8f));
                p.Ring(sx + 95, sy + 95, 80, new Color(.8f, .12f, .1f, .55f));
                p.Text(sx, sy + 38, 190, 120, "현장\n확인", 44, new Color(.8f, .12f, .1f, .85f), TMPro.TextAlignmentOptions.Center, true, 0, -18);
                baked = p.Bake(.35f, 900 + s.seed, true, false);
            }

            // water stain + torn top edge with ripped spiral holes (alpha)
            var px = baked.GetPixels(); int tw = baked.width, th = baked.height;
            var rnd = new System.Random(s.seed); float ox = (float)rnd.NextDouble() * 50, oy = (float)rnd.NextDouble() * 50;
            Vector2 sc = new Vector2(s.stain.x * tw, (1 - s.stain.y) * th); float sr = tw * .17f;
            float holeStep = tw / 15f, holeR = tw * .021f, tearY = th - th * .03f;
            var outTex = new Texture2D(tw, th, TextureFormat.RGBA32, true);
            for (int y = 0; y < th; y++)
                for (int x = 0; x < tw; x++)
                {
                    var c = px[y * tw + x];
                    // stain: darker tide mark ring + light wash inside, warped by noise
                    float n = Mathf.PerlinNoise(x * .012f + ox, y * .012f + oy);
                    float d = (new Vector2(x, y) - sc).magnitude / (sr * (.8f + .4f * n));
                    if (d < 1.05f)
                    {
                        float wash = Mathf.Clamp01(1 - d) * .1f, ring = Mathf.Exp(-Mathf.Pow((d - .97f) / .03f, 2)) * .32f;
                        c = Color.Lerp(c, c * new Color(.72f, .64f, .48f), wash + ring);
                    }
                    // torn top: jagged line, spiral holes ripped open toward the edge
                    float jag = (Mathf.PerlinNoise(x * .05f + ox, 3.1f) - .5f) * th * .012f + (Mathf.PerlinNoise(x * .4f, 7.7f) - .5f) * th * .004f;
                    float a = y > tearY + jag ? 0 : 1;
                    float hx = Mathf.Repeat(x - holeStep * .5f, holeStep) - holeStep * .5f;
                    float hy = y - (tearY - holeR * 1.6f);
                    if (hx * hx + hy * hy < holeR * holeR || (Mathf.Abs(hx) < holeR * .55f && hy > 0)) a = 0;
                    // fibrous lighter rim just under the tear
                    if (a > 0 && y > tearY + jag - 5) c = Color.Lerp(c, new Color(.97f, .95f, .9f), .6f);
                    c.a = a; px[y * tw + x] = c;
                }
            outTex.SetPixels(px); outTex.Apply(); Object.DestroyImmediate(baked);

            string texPath = SignOut + "/case_note_" + s.id + ".png";
            File.WriteAllBytes(texPath, outTex.EncodeToPNG()); Object.DestroyImmediate(outTex);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(texPath);
            imp.mipmapEnabled = true; imp.anisoLevel = 8; imp.wrapMode = TextureWrapMode.Clamp; imp.maxTextureSize = 2048;
            imp.alphaIsTransparency = true; imp.mipMapsPreserveCoverage = true; imp.alphaTestReferenceValue = .5f; imp.SaveAndReimport();
            var map = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

            string matPath = SignOut + "/mat_case_note_" + s.id + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, matPath); }
            m.SetTexture("_BaseMap", map); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", .18f); m.SetFloat("_Metallic", 0);
            m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", .5f); m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 0);   // the curled corner shows its back
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            m.DisableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Turns a pinned note into an [E] pickup (thin collider in front of the wall for the interaction ray).</summary>
        static void MakeCaseNote(GameObject go, string id, string title, float w, float h)
        {
            if (!go.TryGetComponent(out BoxCollider col)) col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(w + .06f, h + .06f, .04f); col.center = new Vector3(0, 0, -.02f);
            if (!go.TryGetComponent(out CaseNote note)) note = go.AddComponent<CaseNote>();
            note.noteId = id; note.title = title;
            EditorUtility.SetDirty(go);
        }
    }
}
#endif
