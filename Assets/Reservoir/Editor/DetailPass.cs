#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    /// <summary>
    /// Detail pass on Level_Reservoir_Final (photoreal push). Reads the room-facing faces straight off the built wall meshes
    /// (Mesh_B*_wall), then dresses every exposed run:
    ///  - a 12 cm concrete skirting curb;
    ///  - rising-damp decals at the wall base (dark wet band, pale salt tide line) and rust/water leak streaks under the ceiling;
    ///  - conduit runs on a strut channel under the ceiling (1–3 pipes; they run into corners or turn up into the slab at openings),
    ///    with now and then a drop to a painted steel junction box;
    ///  - floor stains;
    ///  - every bare "Strip" ceiling lamp gets the CC0 mounted fluorescent fitting (the strip is hidden, its Light stays).
    /// Re-runnable: everything it adds is under LevelGeometry/DT_Detail or named DT_*; generated meshes/textures/materials go to Assets/_Game/Detail.
    /// No colliders are added, so NavMesh and gameplay are untouched.
    /// </summary>
    public static class DetailPass
    {
        const string Out = "Assets/_Game/Detail";
        const string RootName = "DT_Detail";
        const string FixtureName = "DT_Fluorescent";
        static readonly int[] FixtureVariants = { 1, 3, 5 };   // b, d, f
        const string FluoModel ="Assets/_Game/Realistic/Models/mounted_fluorescent_lights/mounted_fluorescent_lights_1k.fbx";

        static readonly StringBuilder log = new StringBuilder();
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static Material damp, leak, stain;

        [MenuItem("Reservoir/Detail/Apply Detail Pass")]
        static void Menu() => Debug.Log(Apply());

        // ------------------------------------------------------------------ entry

        public static string Apply()
        {
            log.Clear(); mats.Clear();
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var scene = SceneManager.GetActiveScene();
            Backup(scene.path);
            Folder(Out); Folder(Out + "/Meshes"); Folder(Out + "/Textures"); Folder(Out + "/Materials");

            EnsureDecalFeature();
            Textures();
            Materials();

            var geometry = GameObject.Find("LevelGeometry");
            var old = geometry.transform.Find(RootName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(RootName).transform;
            root.SetParent(geometry.transform, false);
            Physics.SyncTransforms();

            var walls = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude)
                .Where(r => r.name.StartsWith("Mesh_B") && r.name.EndsWith("_wall") && !(r.transform.parent != null && r.transform.parent.name.StartsWith("Stair_")))
                .ToList();
            var segs = new List<Seg>();
            foreach (var w in walls) segs.AddRange(Segments(w));
            log.AppendLine($"walls {walls.Count}, exposed runs {segs.Count}, length {segs.Sum(s => s.len):0} m");

            foreach (var g in segs.GroupBy(s => FloorName(s.floor)))
            {
                var fr = new GameObject("DT_" + g.Key).transform; fr.SetParent(root, false);
                var mb = new MeshBatch();
                var decals = new GameObject("Decals").transform; decals.SetParent(fr, false);
                int pipes = 0, boxes = 0, d = 0;
                foreach (var s in g)
                {
                    var rnd = new System.Random(Hash(s.a) ^ Hash(s.b) * 31);
                    Skirting(mb, s);
                    d += DampDecals(decals, s, rnd);
                    d += LeakDecals(decals, s, rnd);
                    var (p, b) = Conduit(mb, s, rnd);
                    pipes += p; boxes += b;
                }
                mb.Flush(fr, "DT_" + g.Key);
                log.AppendLine($"{g.Key}: {g.Count()} runs, {pipes} conduit runs, {boxes} junction boxes, {d} wall decals");
            }
            log.AppendLine($"floor stains {FloorStains(root)}");
            log.AppendLine($"fluorescent fittings {Fixtures()}");
            log.AppendLine(PumpPanel());

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        static string FloorName(float y) => y > -3f ? "B1" : y > -10f ? "B2" : "B3";

        // ------------------------------------------------------------------ wall faces → exposed runs

        struct Seg
        {
            public Vector3 n, u;       // into the room; along the run
            public Vector3 a, b;       // run ends on the wall surface at floor height
            public float floor, ceil, len;
            public bool openA, openB;  // nothing continues past that end (doorway / free edge)
        }

        static IEnumerable<Seg> Segments(MeshRenderer r)
        {
            var mesh = r.GetComponent<MeshFilter>().sharedMesh;
            var v = mesh.vertices; var t = mesh.triangles; var m = r.transform.localToWorldMatrix;
            var faces = new Dictionary<(int, int, int, int), List<(float u0, float u1, float y0, float y1)>>();
            var normals = new Dictionary<(int, int, int, int), Vector3>();
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 p0 = m.MultiplyPoint3x4(v[t[i]]), p1 = m.MultiplyPoint3x4(v[t[i + 1]]), p2 = m.MultiplyPoint3x4(v[t[i + 2]]);
                var n = Vector3.Cross(p1 - p0, p2 - p0);
                if (n.sqrMagnitude < 1e-6f) continue;
                n.Normalize();
                if (Mathf.Abs(n.y) > .2f) continue;
                n.y = 0; n.Normalize();
                var u = Vector3.Cross(Vector3.up, n);
                var key = (Mathf.RoundToInt(n.x * 20), Mathf.RoundToInt(n.z * 20), Mathf.RoundToInt(Vector3.Dot(n, p0) * 50), 0);
                normals[key] = n;
                float a0 = Vector3.Dot(u, p0), a1 = Vector3.Dot(u, p1), a2 = Vector3.Dot(u, p2);
                if (!faces.TryGetValue(key, out var list)) faces[key] = list = new List<(float, float, float, float)>();
                list.Add((Mathf.Min(a0, Mathf.Min(a1, a2)), Mathf.Max(a0, Mathf.Max(a1, a2)), Mathf.Min(p0.y, Mathf.Min(p1.y, p2.y)), Mathf.Max(p0.y, Mathf.Max(p1.y, p2.y))));
            }
            foreach (var kv in faces)
            {
                var n = normals[kv.Key]; var u = Vector3.Cross(Vector3.up, n);
                float d = kv.Key.Item3 / 50f;
                // merge triangle spans into continuous faces
                var spans = kv.Value.OrderBy(s => s.u0).ToList();
                var merged = new List<(float u0, float u1, float y0, float y1)>();
                foreach (var s in spans)
                {
                    if (merged.Count > 0 && s.u0 <= merged[^1].u1 + .01f && s.y0 < merged[^1].y1 && s.y1 > merged[^1].y0)
                    { var l = merged[^1]; merged[^1] = (l.u0, Mathf.Max(l.u1, s.u1), Mathf.Min(l.y0, s.y0), Mathf.Max(l.y1, s.y1)); }
                    else merged.Add(s);
                }
                foreach (var f in merged)
                {
                    if (f.u1 - f.u0 < .6f || f.y1 - f.y0 < 2f) continue;
                    foreach (var s in Exposed(n, u, d, f)) yield return s;
                }
            }
        }

        static IEnumerable<Seg> Exposed(Vector3 n, Vector3 u, float d, (float u0, float u1, float y0, float y1) f)
        {
            const float step = .25f;
            int count = Mathf.FloorToInt((f.u1 - f.u0 - .2f) / step) + 1;
            float runStart = 0, lastU = 0, fl = 0, ce = 0; bool inRun = false;
            for (int i = 0; i <= count; i++)
            {
                float uu = f.u0 + .1f + i * step;
                float pf = 0, pc = 0;
                bool ok = i < count && Probe(n * d + u * uu, n, f.y0, f.y1, out pf, out pc);
                bool stepBreak = false;
                if (ok && inRun && (Mathf.Abs(pf - fl) > .06f || Mathf.Abs(pc - ce) > .15f)) { ok = false; stepBreak = true; }   // floor/ceiling step: close the run, restart from here
                if (ok && !inRun) { inRun = true; runStart = uu; fl = pf; ce = pc; }
                if (ok) lastU = uu;
                if ((!ok || i == count) && inRun)
                {
                    inRun = false;
                    float ua = runStart - (runStart - f.u0 < .2f ? .1f : step * .5f), ub = lastU + (f.u1 - lastU < .2f ? .1f : step * .5f);
                    if (stepBreak) i--;
                    if (ub - ua < .5f) continue;
                    var s = new Seg { n = n, u = u, floor = fl, ceil = ce, len = ub - ua };
                    s.a = n * d + u * ua; s.a.y = fl;
                    s.b = n * d + u * ub; s.b.y = fl;
                    s.openA = !Blocked(s.a + n * .15f + Vector3.up * 1.2f, -u);
                    s.openB = !Blocked(s.b + n * .15f + Vector3.up * 1.2f, u);
                    yield return s;
                }
            }
        }

        static bool Blocked(Vector3 from, Vector3 dir) => Physics.RaycastAll(from, dir, .35f, ~0, QueryTriggerInteraction.Ignore).Any(h => !IsWater(h.collider));

        /// <summary>Room in front of the wall at this point: floor below, ceiling above, free air, all within this face's height.</summary>
        static bool Probe(Vector3 onPlane, Vector3 n, float y0, float y1, out float floor, out float ceil)
        {
            floor = ceil = 0;
            var front = onPlane + n * .3f;
            float mid = Mathf.Min(y1 - .4f, y0 + 2.2f);
            front.y = mid;
            var down = Physics.RaycastAll(front, Vector3.down, mid - y0 + .5f, ~0, QueryTriggerInteraction.Ignore).Where(h => !IsWater(h.collider)).OrderBy(h => h.distance).ToList();
            if (down.Count == 0 || down[0].normal.y < .8f) return false;
            floor = down[0].point.y;
            if (floor < y0 - .05f || mid - floor < 1.4f) return false;
            var up = Physics.RaycastAll(new Vector3(front.x, floor + .3f, front.z), Vector3.up, 8f, ~0, QueryTriggerInteraction.Ignore).Where(h => !IsWater(h.collider)).OrderBy(h => h.distance).ToList();
            ceil = up.Count > 0 ? up[0].point.y : Mathf.Min(y1, floor + 4f);
            if (ceil - floor < 2.1f) return false;
            ceil = Mathf.Min(ceil, y1);
            if (Physics.CheckSphere(new Vector3(front.x, floor + 1f, front.z), .12f, ~0, QueryTriggerInteraction.Ignore)) return false;
            return true;
        }

        static bool IsWater(Collider c) => c != null && (c.name.StartsWith("Water_") || c.GetComponentInParent<WaterZone>() != null);

        // ------------------------------------------------------------------ dressing

        static void Skirting(MeshBatch mb, Seg s)
        {
            const float h = .12f, depth = .03f;
            var c = (s.a + s.b) * .5f + s.n * (depth * .5f) + Vector3.up * (h * .5f - .005f);
            mb.Box("skirting", c, Quaternion.LookRotation(s.n), new Vector3(s.len, h, depth));
        }

        static int DampDecals(Transform parent, Seg s, System.Random rnd)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(s.len / 4.5f));
            float w = s.len / n;
            for (int i = 0; i < n; i++)
            {
                float h = Lerp(rnd, .75f, 1.25f);
                var at = s.a + s.u * (w * (i + .5f)) + s.n * .12f + Vector3.up * (h * .5f - .05f);
                var dp = Decal(parent, "DT_Damp", damp, at, Quaternion.LookRotation(-s.n, Vector3.up), new Vector3(w + .02f, h, .34f));
                dp.uvScale = new Vector2(w / 4f, 1f);
                dp.uvBias = new Vector2((float)rnd.NextDouble(), 0f);
            }
            return n;
        }

        static int LeakDecals(Transform parent, Seg s, System.Random rnd)
        {
            int n = Mathf.FloorToInt(s.len / 5f + (float)rnd.NextDouble() * .9f);
            for (int i = 0; i < n; i++)
            {
                float w = Lerp(rnd, .35f, .95f), h = Lerp(rnd, 1f, Mathf.Min(2.6f, s.ceil - s.floor - .4f));
                float along = Lerp(rnd, w * .5f + .1f, s.len - w * .5f - .1f);
                var at = s.a + s.u * along + s.n * .12f; at.y = s.ceil - h * .5f + .02f;
                var dp = Decal(parent, "DT_Leak", leak, at, Quaternion.LookRotation(-s.n, Vector3.up), new Vector3(w, h, .34f));
                dp.fadeFactor = Lerp(rnd, .55f, 1f);
            }
            return n;
        }

        /// <summary>1–3 conduits on a strut channel under the ceiling; returns (runs, junction boxes).</summary>
        static (int, int) Conduit(MeshBatch mb, Seg s, System.Random rnd)
        {
            if (s.len < 2.5f || rnd.NextDouble() > .6) return (0, 0);
            int count = 1 + rnd.Next(3);
            float[] radii = Enumerable.Range(0, count).Select(_ => new[] { .016f, .021f, .027f, .034f }[rnd.Next(4)]).ToArray();
            float top = s.ceil - Lerp(rnd, .16f, .26f);
            var rot = Quaternion.LookRotation(s.n);
            float[] ys = new float[count]; float y = top;
            for (int i = 0; i < count; i++) { ys[i] = y - radii[i]; y -= radii[i] * 2 + .045f; }
            float bottom = y + .045f;

            // ends: into the abutting wall, or turned up into the slab with a staggered riser where the run is open
            float startA = .04f, endB = s.len - .04f;
            for (int i = 0; i < count; i++)
            {
                float off = .036f + radii[i];
                float ua = s.openA ? .12f + (count - 1 - i) * .1f : startA;
                float ub = s.openB ? s.len - .12f - (count - 1 - i) * .1f : endB;
                if (ub - ua < .5f) continue;
                var pa = s.a + s.u * ua + s.n * off; pa.y = ys[i];
                var pb = s.a + s.u * ub + s.n * off; pb.y = ys[i];
                mb.Cylinder("conduit", pa, pb, radii[i]);
                foreach (var (end, open) in new[] { (pa, s.openA), (pb, s.openB) })
                {
                    if (!open) continue;
                    mb.Sphere("conduit", end, radii[i] * 1.02f);
                    mb.Cylinder("conduit", end, new Vector3(end.x, s.ceil + .02f, end.z), radii[i]);
                    mb.Box("strut", new Vector3(end.x, s.ceil - .006f, end.z), rot, new Vector3(radii[i] * 3.2f, .012f, radii[i] * 3.2f));   // ceiling escutcheon
                }
                // couplings every 3 m
                for (float c = ua + 3f; c < ub - .3f; c += 3f)
                {
                    var p = s.a + s.u * c + s.n * off; p.y = ys[i];
                    mb.Cylinder("conduit", p - s.u * .035f, p + s.u * .035f, radii[i] * 1.18f);
                }
            }
            // strut channels with a clamp strap over each pipe
            float pitch = Lerp(rnd, 1.1f, 1.45f);
            for (float c = .35f; c < s.len - .25f; c += pitch)
            {
                var p = s.a + s.u * c;
                mb.Box("strut", new Vector3(p.x, (top + bottom) * .5f, p.z) + s.n * .0175f, rot, new Vector3(.041f, top - bottom + .05f, .035f));
                for (int i = 0; i < count; i++)
                {
                    var q = p + s.n * (.036f + radii[i]); q.y = ys[i];
                    mb.Box("clamp", q + s.n * .002f, rot, new Vector3(.022f, radii[i] * 2 + .012f, radii[i] * 2 + .006f));
                }
            }
            // a drop to a junction box now and then, on long runs
            int boxes = 0;
            for (float c = Lerp(rnd, 2f, 5f); c < s.len - 1.2f; c += Lerp(rnd, 9f, 15f))
            {
                if (rnd.NextDouble() < .35) continue;
                JunctionBox(mb, s, c, ys[count - 1] - radii[count - 1], radii[count - 1], rnd);
                boxes++;
            }
            return (1, boxes);
        }

        static void JunctionBox(MeshBatch mb, Seg s, float along, float fromY, float r, System.Random rnd)
        {
            var rot = Quaternion.LookRotation(s.n);
            bool big = rnd.NextDouble() < .4;
            var size = big ? new Vector3(.42f, .56f, .18f) : new Vector3(.24f, .3f, .11f);
            float cy = s.floor + Lerp(rnd, 1.35f, 1.6f) + size.y * .5f;
            var p = s.a + s.u * along; p.y = cy;
            var body = p + s.n * (size.z * .5f);
            mb.Box("box", body, rot, size);
            // door: a slightly proud panel with a dark seam round it, hinges on the left, a latch on the right
            mb.Box("seam", body + s.n * (size.z * .5f + .0015f), rot, new Vector3(size.x - .012f, size.y - .012f, .003f));
            mb.Box("box", body + s.n * (size.z * .5f + .004f), rot, new Vector3(size.x - .022f, size.y - .022f, .005f));
            for (int k = -1; k <= 1; k += 2)
            {
                var h = body + s.n * (size.z * .5f + .004f) - s.u * (size.x * .5f - .006f) + Vector3.up * (k * size.y * .32f);
                mb.Cylinder("strut", h - Vector3.up * .025f, h + Vector3.up * .025f, .006f);
            }
            var latch = body + s.n * (size.z * .5f + .012f) + s.u * (size.x * .5f - .035f);
            mb.Box("strut", latch, rot, new Vector3(.018f, big ? .07f : .045f, .012f));
            var plate = body + s.n * (size.z * .5f + .0075f) + Vector3.up * (size.y * .3f);
            mb.Box("label", plate, rot, new Vector3(size.x * .5f, size.y * .12f, .002f));
            // conduit down from the run into the box top, through a gland
            var top = p + s.n * (.036f + r); top.y = cy + size.y * .5f;
            var c0 = new Vector3(top.x, fromY + r, top.z);
            if (c0.y - top.y > .05f) mb.Cylinder("conduit", top, c0, r);
            mb.Cylinder("strut", top - Vector3.up * .005f, top + Vector3.up * .02f, r * 1.4f);
        }

        static int FloorStains(Transform root)
        {
            int n = 0;
            var parent = new GameObject("DT_FloorStains").transform; parent.SetParent(root, false);
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude).Where(r => r.name.StartsWith("Mesh_B") && r.name.EndsWith("_floor")))
            {
                var b = r.bounds;
                var rnd = new System.Random(Hash(b.center));
                int tries = Mathf.RoundToInt(b.size.x * b.size.z / 9f);
                for (int i = 0; i < tries; i++)
                {
                    var p = new Vector3(Lerp(rnd, b.min.x, b.max.x), b.max.y + 1.5f, Lerp(rnd, b.min.z, b.max.z));
                    var hits = Physics.RaycastAll(p, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore).Where(h => !IsWater(h.collider)).OrderBy(h => h.distance).ToList();
                    if (hits.Count == 0 || hits[0].normal.y < .9f || Mathf.Abs(hits[0].point.y - b.max.y) > .1f) continue;
                    if (Physics.CheckSphere(hits[0].point + Vector3.up * .9f, .3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    float s = Lerp(rnd, .9f, 2.8f);
                    var dp = Decal(parent, "DT_Stain", stain, hits[0].point + Vector3.up * .1f, Quaternion.LookRotation(Vector3.down, Quaternion.Euler(0, Lerp(rnd, 0, 360), 0) * Vector3.forward), new Vector3(s, s * Lerp(rnd, .6f, 1f), .3f));
                    dp.fadeFactor = Lerp(rnd, .5f, .95f);
                    n++;
                }
            }
            return n;
        }

        static int Fixtures()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(FluoModel);
            if (model == null) { log.AppendLine("NO fluorescent model"); return 0; }
            int count = 0;
            foreach (var strip in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include).Where(r => r.name == "Strip" && r.transform.parent != null && r.transform.parent.name.StartsWith("Lamp_")).ToList())
            {
                var lampRoot = strip.transform.parent;
                var old = lampRoot.Find(FixtureName); if (old != null) Object.DestroyImmediate(old.gameObject);
                bool red = strip.sharedMaterial != null && strip.sharedMaterial.name.Contains("Red");
                if (red) continue;   // red alarm strips stay as they are
                var lamp = (GameObject)PrefabUtility.InstantiatePrefab(model);
                lamp.name = FixtureName;
                // the model is a row of seven different fittings (a–g): keep one, the same one per room-ish area
                PrefabUtility.UnpackPrefabInstance(lamp, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                var variants = lamp.transform.Cast<Transform>().OrderBy(t => t.name).ToList();
                var keep = variants[FixtureVariants[Mathf.Abs(Hash(strip.transform.position * .05f)) % FixtureVariants.Length] % variants.Count];
                foreach (var v in variants) if (v != keep) Object.DestroyImmediate(v.gameObject);
                keep.localPosition = Vector3.zero;
                lamp.transform.SetParent(lampRoot, false);
                lamp.transform.SetPositionAndRotation(strip.transform.position, strip.transform.rotation);
                var rs = lamp.GetComponentsInChildren<MeshRenderer>(true);
                var b = Bounds(rs);
                // fittings are long along the strip: match its long axis and length (1.25 m), top flush with the ceiling
                bool stripAlongX = strip.bounds.size.x >= strip.bounds.size.z;
                bool lampAlongX = b.size.x >= b.size.z;
                if (stripAlongX != lampAlongX) lamp.transform.rotation *= Quaternion.Euler(0, 90, 0);
                b = Bounds(rs);
                lamp.transform.localScale *= 1.25f / Mathf.Max(.01f, Mathf.Max(b.size.x, b.size.z));
                b = Bounds(rs);
                float ceiling = strip.bounds.max.y;
                if (Physics.Raycast(strip.bounds.center, Vector3.up, out var hit, 1.5f, ~0, QueryTriggerInteraction.Ignore)) ceiling = hit.point.y;
                lamp.transform.position += Vector3.up * (ceiling - b.max.y) + (strip.bounds.center - b.center).WithY(0);
                foreach (var r in rs) r.shadowCastingMode = ShadowCastingMode.Off;
                strip.enabled = false;
                count++;
            }
            return count;
        }

        // ------------------------------------------------------------------ main pump control cabinet

        /// <summary>
        /// Restyles the B2 pump cabinet without touching what MainPumpController drives (switch rotation, ON/OFF lamps' active state, status text):
        /// the green slab becomes a mimic board, the lamps round pilot lights, the red bar a cam-switch handle; doors, hinges, louvres,
        /// two pressure gauges, an E-stop and conduits to the ceiling are added under DT_PanelDetail.
        /// </summary>
        static string PumpPanel()
        {
            var pump = Object.FindObjectsByType<MainPumpController>(FindObjectsInactive.Include).FirstOrDefault();
            if (pump == null) return "no MainPump";
            var t = pump.transform;
            if (t.Find(PumpRealPass.RootName) != null) return "pump panel: realistic model in place (PumpRealPass), skipped";
            var old = t.Find("DT_PanelDetail"); if (old != null) Object.DestroyImmediate(old.gameObject);
            var cab = t.Find("ControlCabinet"); var green = t.Find("GreenPanel"); var sw = t.Find("PumpSwitch");
            var on = t.Find("Supply_ON"); var off = t.Find("Supply_OFF");
            if (cab == null || green == null || sw == null || on == null || off == null) return "pump panel parts missing";

            Texture2D tex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Out}/Textures/{name}.png");
            Material Lit(string name, Color c, float smooth, float metal = 0f, Texture2D baseMap = null, Color? emission = null)
            {
                string path = $"{Out}/Materials/{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
                m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
                m.SetTexture("_BaseMap", baseMap);
                if (emission.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission.Value); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; }
                else m.DisableKeyword("_EMISSION");
                EditorUtility.SetDirty(m);
                return m;
            }

            // the existing parts
            cab.GetComponent<MeshRenderer>().sharedMaterial = mats["box"];
            var mimic = Lit("M_DT_Mimic", Color.white, .55f, 0f, tex("T_DT_Mimic"));
            mimic.SetTextureScale("_BaseMap", new Vector2(-1f, 1f)); mimic.SetTextureOffset("_BaseMap", new Vector2(1f, 0f));   // the cube's front face reads mirrored
            green.GetComponent<MeshRenderer>().sharedMaterial = mimic;
            var lensOn = Lit("M_DT_LampGreen", new Color(.2f, .9f, .35f), .9f, 0f, null, new Color(.04f, .42f, .1f));
            var lensOff = Lit("M_DT_LampRed", new Color(.95f, .15f, .1f), .9f, 0f, null, new Color(.5f, .04f, .02f));
            var cyl = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            foreach (var (lamp, m) in new[] { (on, lensOn), (off, lensOff) })
            {
                lamp.GetComponent<MeshFilter>().sharedMesh = cyl;
                lamp.GetComponent<MeshRenderer>().sharedMaterial = m;
                lamp.localRotation = Quaternion.Euler(90, 0, 0);
                lamp.localScale = new Vector3(.075f, .02f, .075f);
                var p = lamp.localPosition; p.z = -.025f; lamp.localPosition = p;
                var bc = lamp.GetComponent<BoxCollider>(); if (bc != null) bc.size = new Vector3(2f, 2f, 2f);
            }
            sw.localScale = new Vector3(.05f, .24f, .07f);
            var sp = sw.localPosition; sp.z = -.07f; sw.localPosition = sp;
            sw.GetComponent<MeshRenderer>().sharedMaterial = Lit("M_DT_HandleRed", new Color(.62f, .06f, .04f), .62f);

            // added detail, in the cabinet's frame (front face at local z = 0, cabinet spans x ±1.4, y 0–2.4, z 0–.7)
            var mb = new MeshBatch();
            var detail = new GameObject("DT_PanelDetail").transform; detail.SetParent(t, false);
            var rot = t.rotation * Quaternion.LookRotation(Vector3.back);   // boxes are built facing -z (out of the front)
            Vector3 W(float x, float y, float z) => t.TransformPoint(new Vector3(x, y, z));
            var fwd = -t.forward;
            // two doors with a centre seam, frame seam, hinges, latches
            mb.Box("seam", W(0, 1.2f, -.0015f), rot, new Vector3(2.78f, 2.38f, .003f));
            foreach (float dx in new[] { -.7f, .7f })
            {
                mb.Box("box", W(dx, 1.2f, -.006f), rot, new Vector3(1.37f, 2.32f, .008f));
                float hx = dx < 0 ? -1.385f : 1.385f;
                for (int k = 0; k < 3; k++) mb.Cylinder("strut", W(hx, .35f + k * .85f - .05f, -.012f), W(hx, .35f + k * .85f + .05f, -.012f), .009f);
                float lx = dx < 0 ? -.06f : .06f;
                mb.Box("strut", W(lx, 1.15f, -.02f), rot, new Vector3(.022f, .12f, .018f));
            }
            // louvres low on both doors
            foreach (float dx in new[] { -.7f, .7f })
                for (int k = 0; k < 6; k++)
                    mb.Box("seam", W(dx, .22f + k * .045f, -.011f), rot * Quaternion.Euler(-25, 0, 0), new Vector3(.5f, .012f, .012f));
            // the mimic board sits in a bezel
            mb.Box("strut", W(0, 1.8f, -.02f), rot, new Vector3(2.36f, .86f, .012f));
            // round bezels behind the pilot lamps, a cam-switch escutcheon with ON/OFF plates
            foreach (var lamp in new[] { on, off })
                mb.Cylinder("strut", lamp.position + fwd * .005f, lamp.position - fwd * .02f, .055f, 20);
            mb.Cylinder("strut", sw.position - fwd * .02f, sw.position + fwd * .02f, .11f, 24);
            mb.Box("label", W(-.2f, 1.25f, -.016f), rot, new Vector3(.16f, .045f, .003f));
            mb.Box("label", W(.2f, 1.25f, -.016f), rot, new Vector3(.16f, .045f, .003f));
            mb.Box("label", W(-.75f, 1.14f, -.016f), rot, new Vector3(.2f, .045f, .003f));
            mb.Box("label", W(.75f, 1.14f, -.016f), rot, new Vector3(.2f, .045f, .003f));
            // E-stop: yellow plate, red mushroom
            mb.Box("estopPlate", W(1.1f, 1.0f, -.016f), rot, new Vector3(.16f, .16f, .006f));
            mb.Cylinder("strut", W(1.1f, 1.0f, -.02f), W(1.1f, 1.0f, -.05f), .028f, 16);
            mb.Cylinder("estop", W(1.1f, 1.0f, -.05f), W(1.1f, 1.0f, -.075f), .045f, 20);
            // two pressure gauges
            foreach (var (gx, gy) in new[] { (-1.12f, 1.05f), (-1.12f, .78f) })
            {
                mb.Cylinder("strut", W(gx, gy, -.01f), W(gx, gy, -.05f), .075f, 24);
                mb.Disc("gauge", W(gx, gy, -.0505f), fwd, .066f);
                mb.Disc("glass", W(gx, gy, -.056f), fwd, .068f);
            }
            // conduits from the cabinet top into the ceiling
            float ceiling = t.position.y + 4f;
            if (Physics.Raycast(W(0, 2.45f, .35f), Vector3.up, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore)) ceiling = hit.point.y;
            foreach (var (cx, r) in new[] { (-.9f, .03f), (-.6f, .022f), (.5f, .034f), (.95f, .022f) })
            {
                mb.Cylinder("conduit", W(cx, 2.4f, .3f), W(cx, ceiling - t.position.y + .02f, .3f), r);
                mb.Cylinder("strut", W(cx, 2.4f, .3f), W(cx, 2.44f, .3f), r * 1.5f);
            }
            mb.Box("strut", W(0, .05f, .35f), rot, new Vector3(2.86f, .1f, .74f));   // plinth
            mats["estop"] = Lit("M_DT_EStop", new Color(.75f, .05f, .03f), .7f);
            mats["estopPlate"] = Lit("M_DT_EStopPlate", new Color(.95f, .72f, .05f), .5f);
            mats["gauge"] = Lit("M_DT_GaugeFace", Color.white, .3f, 0f, tex("T_DT_Gauge"));
            var glass = Lit("M_DT_Glass", new Color(.8f, .85f, .9f, .12f), .97f);
            glass.SetFloat("_Surface", 1); glass.SetFloat("_Blend", 0);
            glass.SetOverrideTag("RenderType", "Transparent"); glass.renderQueue = 3000;
            glass.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); glass.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); glass.SetFloat("_ZWrite", 0);
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mats["glass"] = glass;
            mb.Flush(detail, "DT_PumpPanel");
            // the gauge face's UV is the cap's disc mapping; rotate the gauge caps so 12 o'clock is up — done by texture centring
            return "pump panel restyled";
        }

        // ------------------------------------------------------------------ decals

        static DecalProjector Decal(Transform parent, string name, Material m, Vector3 at, Quaternion rot, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, rot);
            var dp = go.AddComponent<DecalProjector>();
            dp.material = m;
            dp.size = size;
            dp.pivot = Vector3.zero;
            dp.drawDistance = 32f;
            dp.startAngleFade = 60f; dp.endAngleFade = 85f;   // no smearing over faces that turn away (skirting top, pipes)
            return dp;
        }

        static void EnsureDecalFeature()
        {
            var rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var list = (ScriptableRendererData[])typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(rp);
            foreach (var rd in list.Where(x => x != null))
            {
                if (rd.rendererFeatures.Any(f => f is DecalRendererFeature)) { log.AppendLine("decal feature present on " + rd.name); continue; }
                var feat = ScriptableObject.CreateInstance<DecalRendererFeature>();
                feat.name = "Decal";
                AssetDatabase.AddObjectToAsset(feat, rd);
                rd.rendererFeatures.Add(feat);
                var mapField = typeof(ScriptableRendererData).GetField("m_RendererFeatureMap", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (mapField != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feat, out string _, out long id))
                    ((List<long>)mapField.GetValue(rd)).Add(id);
                rd.SetDirty();
                EditorUtility.SetDirty(rd);
                log.AppendLine("decal feature added to " + rd.name);
            }
        }

        // ------------------------------------------------------------------ textures (procedural, tileable where they repeat)

        static void Textures()
        {
            Tex("T_DT_Damp", 1024, 256, true, (x, y, W, H) =>
            {
                float u = x / (float)W, v = y / (float)H;
                float tide = .42f + .3f * Tile(u, 0f, 6f, 3) - .05f;
                float wob = .03f * Tile(u, 5f, 40f, 2);
                float t = tide + wob;
                float grain = Tile(u, 11f + v * 3f, 28f, 4);
                if (v > t + .02f) return new Color(0, 0, 0, 0);
                if (v > t - .05f)   // salt bloom along the tide line: faint, broken into patches, feathered upward
                {
                    float k = Mathf.Clamp01(1f - Mathf.Abs(v - (t - .012f)) / .04f);
                    float patch = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.42f, .66f, Tile(u, 23f + v * 9f, 34f, 3)));
                    float below = Mathf.Clamp01((t - v) / .05f);
                    var salt = new Color(.5f, .48f, .44f, k * patch * .16f);
                    var wet = new Color(.1f, .095f, .08f, (.3f + .2f * grain) * below);
                    return salt.a > wet.a ? salt : wet;
                }
                float depth = 1f - v / t;
                float a = .4f + .22f * grain + .25f * depth * depth;
                if (v < .1f) a += .25f * (1f - v / .1f) * (.7f + .5f * grain);   // splash-line grime at the foot
                return new Color(.1f, .095f, .08f, Mathf.Clamp01(a));
            });
            Tex("T_DT_Leak", 256, 512, false, (x, y, W, H) =>
            {
                float u = x / (float)W, v = y / (float)H;   // v = 1 at the ceiling
                float edge = Mathf.SmoothStep(0f, 1f, Mathf.Min(u, 1f - u) / .25f);
                float streak = Mathf.Pow(Mathf.Clamp01(Mathf.PerlinNoise(u * 22f, 3.3f) * 1.4f - .35f), 1.6f);
                streak = Mathf.Max(streak, Mathf.Pow(Mathf.Clamp01(Mathf.PerlinNoise(u * 55f, 9.1f) * 1.5f - .6f), 1.2f));
                float len = .35f + .65f * Mathf.PerlinNoise(u * 9f, 17f);
                float fall = Mathf.Clamp01(1f - (1f - v) / len);
                float pool = Mathf.Clamp01((v - .82f) / .18f) * (.5f + .5f * Mathf.PerlinNoise(u * 7f, v * 7f));
                float a = (streak * fall * .85f + pool * .5f) * edge;
                float rust = Mathf.PerlinNoise(u * 5f, v * 3f);
                var c = Color.Lerp(new Color(.09f, .08f, .07f), new Color(.3f, .17f, .08f), rust * .8f);
                c.a = Mathf.Clamp01(a);
                return c;
            });
            Tex("T_DT_Stain", 512, 512, false, (x, y, W, H) =>
            {
                float u = x / (float)W - .5f, v = y / (float)H - .5f;
                float r = Mathf.Sqrt(u * u + v * v) * 2f;
                float n = Fbm(u * 4f + 7f, v * 4f + 3f, 5);
                float shape = Mathf.Clamp01((1f - r) * 1.6f + (n - .5f) * 1.8f);
                float a = Mathf.SmoothStep(0f, 1f, shape) * (.45f + .35f * Fbm(u * 18f, v * 18f, 3));
                float rim = Mathf.Clamp01(1f - Mathf.Abs(shape - .2f) / .08f) * .25f;   // dried tide ring
                return new Color(.07f, .065f, .055f, Mathf.Clamp01(a + rim));
            });
            // pump mimic board: enamelled slate green, white process lines (reservoir → pump → valves → supply), indicator ports, label plates, grime
            Tex("T_DT_Mimic", 1024, 356, false, (x, y, W, H) =>
            {
                float u = x / (float)W, v = y / (float)H;
                var bg = new Color(.17f, .27f, .24f);
                float grime = Fbm(u * 9f, v * 3f, 4);
                var c = bg * (.82f + .3f * grime);
                bool Line(float x0, float y0, float x1, float y1, float w) =>
                    x >= Mathf.Min(x0, x1) * W - w && x <= Mathf.Max(x0, x1) * W + w && y >= Mathf.Min(y0, y1) * H - w && y <= Mathf.Max(y0, y1) * H + w;
                bool Ring(float cx, float cy, float r, float w) { float d = Mathf.Sqrt((x - cx * W) * (x - cx * W) + (y - cy * H) * (y - cy * H)); return Mathf.Abs(d - r) < w; }
                bool Disk(float cx, float cy, float r) => (x - cx * W) * (x - cx * W) + (y - cy * H) * (y - cy * H) < r * r;
                bool Rect(float x0, float y0, float x1, float y1) => u >= x0 && u <= x1 && v >= y0 && v <= y1;
                var white = new Color(.86f, .87f, .82f);
                var blue = new Color(.45f, .7f, .9f);
                if (x < 8 || y < 8 || x > W - 9 || y > H - 9) return bg * .5f;
                if (x < 14 || y < 14 || x > W - 15 || y > H - 15) return white * .8f;
                // tank
                if (Rect(.05f, .22f, .2f, .78f) && !Rect(.056f, .238f, .194f, .762f)) return white;
                if (Rect(.056f, .238f, .194f, .45f)) return blue * (.8f + .2f * grime);
                // process lines
                if (Line(.2f, .5f, .38f, .5f, 4) || Line(.46f, .5f, .62f, .5f, 4) || Line(.62f, .5f, .62f, .78f, 4) || Line(.62f, .78f, .95f, .78f, 4)
                    || Line(.62f, .5f, .62f, .22f, 4) || Line(.62f, .22f, .95f, .22f, 4) || Line(.62f, .5f, .95f, .5f, 4)) return blue;
                // pump symbol
                if (Ring(.42f, .5f, 34, 4)) return white;
                { float px = x - .42f * W, py = y - .5f * H; if (px > -22 && px < 24 && Mathf.Abs(py) < (24 - px) * .55f && Mathf.Abs(py) > (24 - px) * .55f - 5) return white; }   // impeller triangle
                // valves (bow ties) on each branch
                foreach (var (vx, vy) in new[] { (.75f, .78f), (.75f, .5f), (.75f, .22f) })
                {
                    float dx = Mathf.Abs(x - vx * W), dy = Mathf.Abs(y - vy * H);
                    if (dx < 22 && dy < 16 && dy <= dx * .75f + 2) return white;
                }
                // indicator ports (black) with chrome rings
                foreach (var (ix, iy) in new[] { (.42f, .82f), (.75f, .9f), (.75f, .62f), (.75f, .34f), (.12f, .88f) })
                {
                    if (Disk(ix, iy, 11)) return new Color(.03f, .03f, .03f);
                    if (Ring(ix, iy, 13, 2.5f)) return new Color(.7f, .7f, .68f);
                }
                // label plates (text stand-ins: light plates with dark dash rows)
                foreach (var (lx, ly, lw) in new[] { (.05f, .08f, .15f), (.36f, .3f, .12f), (.84f, .84f, .12f), (.84f, .56f, .12f), (.84f, .28f, .12f) })
                    if (Rect(lx, ly, lx + lw, ly + .08f))
                    {
                        bool dash = (v - ly) > .025f && (v - ly) < .055f && Mathf.PerlinNoise(u * 120f, ly * 10f) > .42f;
                        return dash ? new Color(.12f, .12f, .12f) : new Color(.82f, .82f, .76f) * (.9f + .1f * grime);
                    }
                return c;
            });
            // pressure gauge: off-white dial, 270° scale with major/minor ticks, red zone, black needle at ~40%
            Tex("T_DT_Gauge", 256, 256, false, (x, y, W, H) =>
            {
                float cx = x - 127.5f, cy = y - 127.5f; float r = Mathf.Sqrt(cx * cx + cy * cy) / 128f;
                if (r > 1f) return new Color(.1f, .1f, .1f);
                if (r > .95f) return new Color(.15f, .15f, .15f);
                var face = new Color(.9f, .89f, .84f) * (.94f + .06f * Fbm(x * .05f, y * .05f, 2));
                float ang = Mathf.Atan2(cy, cx) * Mathf.Rad2Deg;          // 0 = right, 90 = up
                float sweep = Mathf.Repeat(225f - ang, 360f);            // 0 at the 7:30 start, clockwise to 270
                if (sweep <= 270f)
                {
                    if (r > .74f && r < .86f && sweep > 215f) return new Color(.78f, .1f, .08f);
                    float minor = Mathf.Repeat(sweep, 13.5f), major = Mathf.Repeat(sweep, 67.5f);
                    if (r > .72f && r < .9f && (major < 1.6f || major > 65.9f)) return new Color(.05f, .05f, .05f);
                    if (r > .8f && r < .9f && (minor < 1f || minor > 12.5f)) return new Color(.08f, .08f, .08f);
                    if (r > .885f && r < .9f) return new Color(.08f, .08f, .08f);
                }
                // needle at sweep 108° (40%)
                float na = (225f - 108f) * Mathf.Deg2Rad; var nd = new Vector2(Mathf.Cos(na), Mathf.Sin(na));
                var pnt = new Vector2(cx, cy) / 128f; float along = Vector2.Dot(pnt, nd); float off = Mathf.Abs(pnt.x * nd.y - pnt.y * nd.x);
                if (along > -.15f && along < .78f && off < .018f + .012f * (1f - along)) return new Color(.04f, .04f, .04f);
                if (r < .07f) return new Color(.05f, .05f, .05f);
                // a small unit block under the hub
                if (cy < -40 && cy > -58 && Mathf.Abs(cx) < 22 && Mathf.PerlinNoise(x * .4f, y * .4f) > .45f) return new Color(.15f, .15f, .15f);
                return face;
            });
            AssetDatabase.Refresh();
            foreach (var name in new[] { "T_DT_Mimic", "T_DT_Gauge" })
            {
                var imp = (TextureImporter)AssetImporter.GetAtPath($"{Out}/Textures/{name}.png");
                imp.sRGBTexture = true; imp.mipmapEnabled = true; imp.wrapMode = TextureWrapMode.Clamp; imp.anisoLevel = 8;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
            foreach (var name in new[] { "T_DT_Damp", "T_DT_Leak", "T_DT_Stain" })
            {
                var path = $"{Out}/Textures/{name}.png";
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.alphaIsTransparency = true; imp.sRGBTexture = true; imp.mipmapEnabled = true;
                imp.wrapModeU = name == "T_DT_Damp" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                imp.wrapModeV = TextureWrapMode.Clamp;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
        }

        static void Tex(string name, int w, int h, bool tileX, System.Func<int, int, int, int, Color> f)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = f(x, y, w, h);
            tex.SetPixels(px); tex.Apply();
            File.WriteAllBytes($"{Out}/Textures/{name}.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        static float Fbm(float x, float y, int oct)
        {
            float s = 0, a = .5f, norm = 0;
            for (int i = 0; i < oct; i++) { s += a * Mathf.PerlinNoise(x, y); norm += a; x *= 2.03f; y *= 2.03f; a *= .5f; }
            return s / norm;
        }

        /// <summary>fbm that wraps in u (cross-faded), for textures that repeat sideways.</summary>
        static float Tile(float u, float v, float freq, int oct) => Fbm(u * freq + 50f, v, oct) * (1f - u) + Fbm((u - 1f) * freq + 50f, v, oct) * u;

        // ------------------------------------------------------------------ materials

        static void Materials()
        {
            Material From(string src, string name, Color tint, float smooth, float? metal = null)
            {
                var srcM = AssetDatabase.FindAssets(src + " t:Material").Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<Material>).FirstOrDefault(x => x != null && x.name == src);
                string path = $"{Out}/Materials/{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = srcM != null ? new Material(srcM) : new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
                else if (srcM != null) m.CopyPropertiesFromMaterial(srcM);
                m.SetColor("_BaseColor", tint);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
                if (metal.HasValue && m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal.Value);
                m.SetTextureScale("_BaseMap", Vector2.one);
                m.enableInstancing = true;
                if (srcM == null) log.AppendLine("material source missing: " + src);
                EditorUtility.SetDirty(m);
                return m;
            }
            mats["skirting"] = From("M_Concrete_Damp", "M_DT_Skirting", new Color(.42f, .41f, .39f), .3f);
            // small hardware: plain PBR values (the tread-plate texture read as a pattern on pipes and bezels)
            Material Plain(string name, Color c, float smooth, float metal)
            {
                string path = $"{Out}/Materials/{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
                else { var fresh = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.shader = fresh.shader; m.CopyPropertiesFromMaterial(fresh); Object.DestroyImmediate(fresh); }
                foreach (var kw in m.shaderKeywords) m.DisableKeyword(kw);
                m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
                m.enableInstancing = true;
                EditorUtility.SetDirty(m);
                return m;
            }
            mats["conduit"] = Plain("M_DT_Conduit", new Color(.6f, .61f, .62f), .42f, .55f);    // galvanised EMT
            mats["strut"] = Plain("M_DT_Strut", new Color(.42f, .43f, .43f), .32f, .5f);
            mats["clamp"] = Plain("M_DT_Clamp", new Color(.66f, .66f, .64f), .5f, .6f);
            mats["box"] = From("M_Metal_Painted", "M_DT_Box", new Color(.62f, .64f, .6f), .35f);
            mats["seam"] = Plain("M_DT_Seam", new Color(.03f, .03f, .03f), .2f, 0f);
            mats["label"] = Plain("M_DT_Label", new Color(.78f, .77f, .7f), .35f, 0f);

            Material DecalMat(string name, string tex)
            {
                string path = $"{Out}/Materials/{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(Shader.Find("Shader Graphs/Decal")); AssetDatabase.CreateAsset(m, path); }
                m.SetTexture("Base_Map", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Out}/Textures/{tex}.png"));
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Out}/Textures/{tex}.png"));
                if (m.HasProperty("Normal_Blend")) m.SetFloat("Normal_Blend", 0f);   // no normal map: an empty slot tilts the normals and picks up stray ambient colour
                m.enableInstancing = true;
                EditorUtility.SetDirty(m);
                return m;
            }
            damp = DecalMat("M_DT_Damp", "T_DT_Damp");
            leak = DecalMat("M_DT_Leak", "T_DT_Leak");
            stain = DecalMat("M_DT_Stain", "T_DT_Stain");
        }

        // ------------------------------------------------------------------ mesh building (world-projected UVs, one mesh per material per floor)

        sealed class MeshBatch
        {
            readonly Dictionary<string, (List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t)> parts = new Dictionary<string, (List<Vector3>, List<Vector3>, List<Vector2>, List<int>)>();

            (List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t) P(string key)
            {
                if (!parts.TryGetValue(key, out var p)) parts[key] = p = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>(), new List<int>());
                return p;
            }

            public void Box(string key, Vector3 c, Quaternion r, Vector3 s)
            {
                var p = P(key);
                Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
                for (int a = 0; a < 3; a++)
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        var n = axes[a] * sign;
                        var t1 = axes[(a + 1) % 3]; var t2 = axes[(a + 2) % 3];
                        if (sign < 0) (t1, t2) = (t2, t1);
                        int b = p.v.Count;
                        var wn = r * n;
                        for (int k = 0; k < 4; k++)
                        {
                            float i = k == 0 || k == 3 ? -.5f : .5f, j = k < 2 ? -.5f : .5f;
                            var local = Vector3.Scale(n * .5f + t1 * i + t2 * j, s);
                            var w = c + r * local;
                            p.v.Add(w); p.n.Add(wn);
                            // world projection on the face's plane: 1 m = 1 UV unit
                            var ax = Mathf.Abs(wn.x) > Mathf.Abs(wn.z) ? (Mathf.Abs(wn.x) > Mathf.Abs(wn.y) ? 0 : 1) : (Mathf.Abs(wn.z) > Mathf.Abs(wn.y) ? 2 : 1);
                            p.uv.Add(ax == 0 ? new Vector2(w.z, w.y) : ax == 1 ? new Vector2(w.x, w.z) : new Vector2(w.x, w.y));
                        }
                        p.t.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
                    }
            }

            public void Cylinder(string key, Vector3 a, Vector3 b, float r, int sides = 12)
            {
                var p = P(key);
                var axis = b - a; float len = axis.magnitude; if (len < 1e-4f) return;
                var dir = axis / len;
                var side = Vector3.Cross(dir, Mathf.Abs(dir.y) > .9f ? Vector3.right : Vector3.up).normalized;
                var side2 = Vector3.Cross(dir, side);
                int b0 = p.v.Count;
                float circ = 2 * Mathf.PI * r;
                for (int i = 0; i <= sides; i++)
                {
                    float ang = i / (float)sides * Mathf.PI * 2;
                    var n = side * Mathf.Cos(ang) + side2 * Mathf.Sin(ang);
                    p.v.Add(a + n * r); p.n.Add(n); p.uv.Add(new Vector2(i / (float)sides * circ * 4f, 0));
                    p.v.Add(b + n * r); p.n.Add(n); p.uv.Add(new Vector2(i / (float)sides * circ * 4f, len));
                }
                for (int i = 0; i < sides; i++)
                {
                    int k = b0 + i * 2;
                    p.t.AddRange(new[] { k, k + 1, k + 3, k, k + 3, k + 2 });
                }
                // caps
                foreach (var (c, nn) in new[] { (a, -dir), (b, dir) })
                {
                    int cb = p.v.Count;
                    p.v.Add(c); p.n.Add(nn); p.uv.Add(Vector2.zero);
                    for (int i = 0; i <= sides; i++)
                    {
                        float ang = i / (float)sides * Mathf.PI * 2;
                        var n = side * Mathf.Cos(ang) + side2 * Mathf.Sin(ang);
                        p.v.Add(c + n * r); p.n.Add(nn); p.uv.Add(new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r);
                    }
                    for (int i = 0; i < sides; i++)
                        if (nn == dir) p.t.AddRange(new[] { cb, cb + 1 + i, cb + 2 + i });
                        else p.t.AddRange(new[] { cb, cb + 2 + i, cb + 1 + i });
                }
            }

            /// <summary>Flat disc facing <paramref name="n"/>, UV 0–1 across it with v up (world up), both sides.</summary>
            public void Disc(string key, Vector3 c, Vector3 n, float r, int sides = 32)
            {
                var p = P(key);
                var right = Vector3.Cross(Vector3.up, -n).normalized; var up = Vector3.Cross(-n, right);
                int b0 = p.v.Count;
                p.v.Add(c); p.n.Add(n); p.uv.Add(new Vector2(.5f, .5f));
                for (int i = 0; i <= sides; i++)
                {
                    float a = i / (float)sides * Mathf.PI * 2;
                    p.v.Add(c + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * r); p.n.Add(n);
                    p.uv.Add(new Vector2(.5f + .5f * Mathf.Cos(a), .5f + .5f * Mathf.Sin(a)));
                }
                for (int i = 0; i < sides; i++) p.t.AddRange(new[] { b0, b0 + 1 + i, b0 + 2 + i, b0, b0 + 2 + i, b0 + 1 + i });
            }

            public void Sphere(string key, Vector3 c, float r, int seg = 10)
            {
                var p = P(key);
                int b0 = p.v.Count;
                for (int y = 0; y <= seg; y++)
                    for (int x = 0; x <= seg; x++)
                    {
                        float th = y / (float)seg * Mathf.PI, ph = x / (float)seg * Mathf.PI * 2;
                        var n = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                        p.v.Add(c + n * r); p.n.Add(n); p.uv.Add(new Vector2(x / (float)seg, y / (float)seg) * r * 4f);
                    }
                for (int y = 0; y < seg; y++)
                    for (int x = 0; x < seg; x++)
                    {
                        int k = b0 + y * (seg + 1) + x;
                        p.t.AddRange(new[] { k, k + 1, k + seg + 1, k + 1, k + seg + 2, k + seg + 1 });
                    }
            }

            public void Flush(Transform parent, string prefix)
            {
                foreach (var kv in parts)
                {
                    var mesh = new Mesh { name = prefix + "_" + kv.Key, indexFormat = IndexFormat.UInt32 };
                    mesh.SetVertices(kv.Value.v); mesh.SetNormals(kv.Value.n); mesh.SetUVs(0, kv.Value.uv); mesh.SetTriangles(kv.Value.t, 0);
                    mesh.RecalculateBounds(); mesh.RecalculateTangents();
                    string path = $"{Out}/Meshes/{mesh.name}.asset";
                    var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if (existing != null) { existing.Clear(); EditorUtility.CopySerialized(mesh, existing); mesh = existing; }
                    else AssetDatabase.CreateAsset(mesh, path);
                    var go = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
                    go.transform.SetParent(parent, false);
                    go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);   // vertices are in world space
                    go.GetComponent<MeshFilter>().sharedMesh = mesh;
                    var mr = go.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = mats[kv.Key];
                    mr.shadowCastingMode = kv.Key == "label" || kv.Key == "seam" ? ShadowCastingMode.Off : ShadowCastingMode.On;
                    GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
                }
            }
        }

        // ------------------------------------------------------------------ util

        static Bounds Bounds(MeshRenderer[] rs) { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b; }
        static float Lerp(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);
        static int Hash(Vector3 p) => Mathf.RoundToInt(p.x * 73.1f) * 73856093 ^ Mathf.RoundToInt(p.y * 19.7f) * 19349663 ^ Mathf.RoundToInt(p.z * 51.3f) * 83492791;

        static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            Folder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static void Backup(string scenePath)
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Backups", "Detail"));
            Directory.CreateDirectory(dir);
            File.Copy(Path.GetFullPath(scenePath), Path.Combine(dir, Path.GetFileNameWithoutExtension(scenePath) + "_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity"), true);
        }

        static Vector3 WithY(this Vector3 v, float y) => new Vector3(v.x, y, v.z);
    }
}
#endif
