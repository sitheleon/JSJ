using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Reservoir.Editor
{
    public static partial class PumpRealPass
    {
        public const string RootName = "PR_Real";
        const float CabScale = 1.6f;      // utility_box_02 is .92 × 1.12 × .43 m → 1.47 × 1.79 × .69 m
        const float PipeScale = 1.5f;     // kit pipes are ~.2 m → ~.3 m main lines

        [MenuItem("Reservoir/Pump/Apply Realistic Main Pump")]
        public static void Menu() => Debug.Log("[PumpReal] " + Apply());

        /// <summary>
        /// Rebuilds the visuals of the B2 main pump station (re-runnable). MainPumpController and the parts it drives keep working:
        /// the old cube cabinet / mimic slab / DT_PanelDetail are hidden or removed, the cabinet collider is refit to the new model,
        /// lamps + cam switch move onto the left door, the live status display (SignagePass housing + PumpStatus text) above it.
        /// </summary>
        public static string Apply()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var log = new List<string> { Import() };
            var pump = Object.FindObjectsByType<MainPumpController>(FindObjectsInactive.Include).FirstOrDefault();
            if (pump == null) return "no MainPump";
            var t = pump.transform;
            var old = t.Find(RootName); if (old != null) Object.DestroyImmediate(old.gameObject);
            var dt = t.Find("DT_PanelDetail"); if (dt != null) { Object.DestroyImmediate(dt.gameObject); log.Add("removed DT_PanelDetail"); }
            var root = new GameObject(RootName).transform; root.SetParent(t, false);
            var cabinetCol = t.Find("ControlCabinet");
            var flags = cabinetCol != null ? GameObjectUtility.GetStaticEditorFlags(cabinetCol.gameObject) : 0;

            // room in the pump frame: back wall, ceiling, left wall
            float Ray(Vector3 o, Vector3 d, float fallback) => Physics.Raycast(t.TransformPoint(o), t.TransformDirection(d), out var h, 12f, ~0, QueryTriggerInteraction.Ignore) && !h.collider.transform.IsChildOf(t) ? h.distance : fallback;
            float wallZ = .3f + Ray(new Vector3(0, 1.2f, .3f), Vector3.forward, .72f);
            float ceilY = 1.2f + Ray(new Vector3(1.2f, 1.2f, 0), Vector3.up, 2.4f);
            float leftX = -Ray(new Vector3(0, 1.2f, -.5f), Vector3.left, 2.75f);
            log.Add($"room wall z {wallZ:F2} ceil {ceilY:F2} left {leftX:F2}");

            // ---- cabinet (front faces -z, pivot at the bottom centre)
            var cabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(CabinetFbx);
            var cab = (GameObject)PrefabUtility.InstantiatePrefab(cabAsset); cab.name = "PR_Cabinet";
            cab.transform.SetParent(root, false); cab.transform.localScale = cabAsset.transform.localScale * CabScale;
            var cb = LocalBounds(t, cab);
            const float cabX = -.55f;
            cab.transform.localPosition = new Vector3(cabX - cb.center.x, -cb.min.y, (wallZ - .03f) - cb.max.z);
            cb = LocalBounds(t, cab);
            float frontZ = cb.min.z;
            log.Add($"cabinet {cb.size:F2} front z {frontZ:F2}");

            // old placeholder parts: hide, refit the interaction collider to the model
            foreach (var n in new[] { "ControlCabinet", "GreenPanel", "PumpStatus_Backing" })
            {
                var p = t.Find(n); if (p == null) continue;
                if (p.TryGetComponent<MeshRenderer>(out var r)) { r.enabled = false; EditorUtility.SetDirty(r); }
                if (n != "ControlCabinet" && p.TryGetComponent<Collider>(out var c)) { c.enabled = false; EditorUtility.SetDirty(c); }
            }
            if (cabinetCol != null)
            {
                Undo.RecordObject(cabinetCol, "pump");
                cabinetCol.localPosition = cb.center; cabinetCol.localRotation = Quaternion.identity; cabinetCol.localScale = cb.size;
            }

            // ---- left door: status display on top, ON / OFF pilot lamps and the cam switch mounted through the door below it
            float doorX = cabX - cb.size.x * .25f;
            float faceZ = frontZ - .004f;
            void Move(string n, Vector3 p) { var c = t.Find(n); if (c == null) return; Undo.RecordObject(c, "pump"); c.localPosition = p; EditorUtility.SetDirty(c); }
            Move("Supply_ON", new Vector3(doorX - .14f, 1.13f, faceZ - .01f));
            Move("Supply_OFF", new Vector3(doorX + .14f, 1.13f, faceZ - .01f));
            Move("PumpSwitch", new Vector3(doorX, .99f, faceZ - .02f));
            // real-size pilot lamps (~30 mm lens) and cam-switch handle
            void Scale(string n, Vector3 s) { var c = t.Find(n); if (c == null) return; Undo.RecordObject(c, "pump"); c.localScale = s; EditorUtility.SetDirty(c); }
            Scale("Supply_ON", new Vector3(.038f, .012f, .038f)); Scale("Supply_OFF", new Vector3(.038f, .012f, .038f));
            Scale("PumpSwitch", new Vector3(.028f, .13f, .03f));

            // status display: SignagePass's housing (ApartmentSignage/Sign_status_p01) + the live PumpStatus text riding on it
            var status = t.Find("PumpStatus");
            var housing = GameObject.Find("ApartmentSignage/Sign_status_p01");
            if (housing != null && status != null)
            {
                Undo.RecordObject(housing.transform, "pump"); Undo.RecordObject(status, "pump");
                var rel = Quaternion.Inverse(housing.transform.rotation) * (status.position - housing.transform.position);
                housing.transform.SetPositionAndRotation(t.TransformPoint(new Vector3(doorX, 1.47f, frontZ - .004f)), t.rotation);
                status.SetPositionAndRotation(housing.transform.position + housing.transform.rotation * rel, housing.transform.rotation);
                EditorUtility.SetDirty(housing.transform); EditorUtility.SetDirty(status);
                log.Add("status display on door");
            }
            else log.Add("status housing missing");

            // ---- pipework: riser A (floor flange, straight, red-wheel gate valve with gauge, straight, elbow → header over the cabinet into the left wall)
            var kit = AssetDatabase.LoadAssetAtPath<GameObject>(PipesFbx);
            GameObject Piece(string id) => kit.transform.Find("modular_industrial_pipes_01_" + id).gameObject;
            var pipes = new GameObject("PR_Pipes").transform; pipes.SetParent(root, false);
            float zA = wallZ - .26f;
            var a = new Vector3(.62f, 0, zA);
            a = Stack(t, pipes, Piece("pipe01"), Quaternion.identity, Vector3.down, Vector3.up, a);
            a = Stack(t, pipes, Piece("pipe08"), Quaternion.identity, Vector3.down, Vector3.up, a);
            a = Stack(t, pipes, Piece("pipe01"), Quaternion.identity, Vector3.down, Vector3.up, a);
            float headerY = ceilY - .45f;
            // elbow: kit pose = one end up, one end -x; flip it so it comes in from below and leaves along -x
            var elbowRot = Quaternion.Euler(180, 0, 0);
            float elbowRise = EndSpan(Piece("pipe04"), elbowRot, Vector3.down, Vector3.left).y;
            float gap = headerY - elbowRise - a.y;
            if (gap > .05f) a = Stack(t, pipes, Piece("pipe01"), Quaternion.identity, Vector3.down, Vector3.up, a, gap);
            a = Stack(t, pipes, Piece("pipe04"), elbowRot, Vector3.down, Vector3.left, a);
            var lr = Quaternion.Euler(0, 0, 90);   // straight pieces laid along x
            float full = EndSpan(Piece("pipe02"), lr, Vector3.right, Vector3.left).magnitude;
            while (a.x - (leftX - .15f) > full * 1.3f) a = Stack(t, pipes, Piece("pipe02"), lr, Vector3.right, Vector3.left, a);
            a = Stack(t, pipes, Piece("pipe02"), lr, Vector3.right, Vector3.left, a, a.x - (leftX - .15f));   // last run ends inside the wall
            // riser B: plain straight run from the floor up into the ceiling, with a tee branching toward the side wall
            var b = new Vector3(1.42f, 0, zA);
            b = Stack(t, pipes, Piece("pipe02"), Quaternion.identity, Vector3.down, Vector3.up, b);
            b = Stack(t, pipes, Piece("pipe06"), Quaternion.identity, Vector3.down, Vector3.up, b);
            if (ceilY + .15f - b.y > .1f) b = Stack(t, pipes, Piece("pipe01"), Quaternion.identity, Vector3.down, Vector3.up, b, ceilY + .15f - b.y);   // into the ceiling slab
            // colliders so the player can't walk through the risers
            foreach (var (x, top) in new[] { (.62f, headerY), (1.42f, ceilY) })
            {
                var cc = new GameObject("PR_RiserCollider"); cc.transform.SetParent(pipes, false);
                var cap = cc.AddComponent<CapsuleCollider>(); cap.direction = 1; cap.radius = .2f; cap.height = top;
                cc.transform.localPosition = new Vector3(x, top * .5f, zA);
            }

            foreach (var tr in root.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(tr.gameObject, flags);
            EditorSceneManager.MarkSceneDirty(t.gameObject.scene);
            log.Add($"pipes {pipes.childCount}");
            return string.Join(" | ", log);
        }

        static Bounds LocalBounds(Transform frame, GameObject go)
        {
            var pts = new List<Vector3>();
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                var m = mf.sharedMesh; if (m == null) continue;
                var bb = m.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = bb.center + Vector3.Scale(bb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    pts.Add(frame.InverseTransformPoint(mf.transform.TransformPoint(c)));
                }
            }
            var b = new Bounds(pts[0], Vector3.zero); foreach (var p in pts) b.Encapsulate(p); return b;
        }

        /// <summary>Centre of the open end of a piece facing <paramref name="dir"/> (frame space): the mean of the flange-face vertices.</summary>
        static Vector3 EndCenter(Transform frame, GameObject piece, Vector3 dir)
        {
            var pts = new List<Vector3>();
            foreach (var mf in piece.GetComponentsInChildren<MeshFilter>())
                foreach (var v in mf.sharedMesh.vertices) pts.Add(frame.InverseTransformPoint(mf.transform.TransformPoint(v)));
            float max = pts.Max(p => Vector3.Dot(p, dir));
            var face = pts.Where(p => Vector3.Dot(p, dir) > max - .012f).ToList();
            var c = face.Aggregate(Vector3.zero, (s, p) => s + p) / face.Count;
            return c;
        }

        /// <summary>Offset from a piece's <paramref name="inDir"/> end to its <paramref name="outDir"/> end, for a pose, at PipeScale.</summary>
        static Vector3 EndSpan(GameObject src, Quaternion rot, Vector3 inDir, Vector3 outDir)
        {
            var holder = new GameObject("tmp").transform; holder.localRotation = rot; holder.localScale = Vector3.one * PipeScale;
            var p = Object.Instantiate(src, holder); p.transform.localPosition = Vector3.zero;
            var frame = new GameObject("frame").transform;
            var span = EndCenter(frame, p, outDir) - EndCenter(frame, p, inDir);
            Object.DestroyImmediate(holder.gameObject); Object.DestroyImmediate(frame.gameObject);
            return span;
        }

        /// <summary>
        /// Places a kit piece in <paramref name="rot"/> so its <paramref name="inDir"/> end sits on <paramref name="at"/> (frame space)
        /// and returns its <paramref name="outDir"/> end. A straight piece given <paramref name="length"/> is stretched along its axis to that length.
        /// </summary>
        static Vector3 Stack(Transform frame, Transform parent, GameObject src, Quaternion rot, Vector3 inDir, Vector3 outDir, Vector3 at, float length = 0)
        {
            var holder = new GameObject("PR_" + src.name.Replace("modular_industrial_pipes_01_", "")).transform;
            holder.SetParent(parent, false); holder.localRotation = rot; holder.localScale = Vector3.one * PipeScale;
            var p = Object.Instantiate(src, holder); p.name = src.name; p.transform.localPosition = Vector3.zero;
            if (length > 0)
            {
                float natural = Vector3.Distance(EndCenter(frame, p, inDir), EndCenter(frame, p, outDir));
                var axisLocal = holder.InverseTransformDirection(frame.TransformDirection(outDir)).normalized;
                var s = Vector3.one * PipeScale; float k = length / natural;
                holder.localScale = new Vector3(Mathf.Abs(axisLocal.x) > .9f ? s.x * k : s.x, Mathf.Abs(axisLocal.y) > .9f ? s.y * k : s.y, Mathf.Abs(axisLocal.z) > .9f ? s.z * k : s.z);
            }
            holder.localPosition += at - EndCenter(frame, p, inDir);
            return EndCenter(frame, p, outDir);
        }
    }
}
