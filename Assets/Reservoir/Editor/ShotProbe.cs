#if UNITY_EDITOR
using System.Collections.Generic;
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
    /// Play-mode audit of the hitscan: what blocks the centre ray, how far the fired ray is from the rendered screen
    /// centre, and, per enemy, how much of the visible (skinned) mesh actually registers a hit on its hitboxes from
    /// eight directions (mesh baked into a temporary MeshCollider and compared ray by ray). Ends with a real TryFire.
    /// Result → Logs/ClaudeBridge/play.txt.
    /// </summary>
    [InitializeOnLoad]
    static class ShotProbe
    {
        const string Key = "Reservoir.ShotProbe";
        static double at; static int step; static readonly StringBuilder sb = new StringBuilder();
        static EnemyHealth target; static PlayerWeapon weapon; static ReservoirFirstPersonController player;
        static bool? confirmed; static int hpBefore; static float maxMismatch; static int mismatchFrames;

        static ShotProbe() { EditorApplication.update += Tick; }

        public static string Start()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            SessionState.SetBool(Key, true); at = 0; step = 0; sb.Clear(); EditorApplication.EnterPlaymode();
            return "play → shot probe (result in play.txt)";
        }

        static void Tick()
        {
            if (!SessionState.GetBool(Key, false) || !EditorApplication.isPlaying) return;
            if (at == 0) { at = EditorApplication.timeSinceStartup + 5; return; }
            if (EditorApplication.timeSinceStartup < at) return;
            try
            {
                // An unfocused editor pauses the game (timeScale 0, gameplay locked): force it back to Playing.
                var gsm = GameStateManager.Instance;
                if (gsm != null && gsm.IsReady && gsm.State != ReservoirGameState.Playing) gsm.SetState(ReservoirGameState.Playing);
                Debug.Log("[ShotProbe] step " + step);
                switch (step)
                {
                    case 0: Static(); Coverage(); PrepareFire(); at = EditorApplication.timeSinceStartup + .3; step = 1; return;
                    case 1:
                        // the weapon ignores the frame the cursor was (re)captured on: wait for a later frame
                        if (player.CursorCapturedFrame >= Time.frameCount || !player.InputCaptured) { if (!player.InputCaptured) player.SetCursorCaptured(true); at = EditorApplication.timeSinceStartup + .1; return; }
                        Fire(); at = EditorApplication.timeSinceStartup + .3; step = 2; return;
                    case 2: AfterFire(); break;
                    default:
                        if (WalkSample()) { at = EditorApplication.timeSinceStartup + .02; return; }
                        break;
                }
            }
            catch (System.Exception e) { sb.AppendLine("ERROR " + e); }
            Finish();
        }

        static void Finish()
        {
            SessionState.SetBool(Key, false);
            File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "ClaudeBridge", "play.txt")), sb + "\nDONE");
            EditorApplication.ExitPlaymode();
        }

        static int Mask() => new SerializedObject(weapon).FindProperty("hitMask").intValue;
        static Camera Cam() => player.PlayerCamera;

        static void Static()
        {
            weapon = Object.FindAnyObjectByType<PlayerWeapon>(); player = Object.FindAnyObjectByType<ReservoirFirstPersonController>();
            int mask = Mask();
            sb.AppendLine($"hitMask {mask} (default {Physics.DefaultRaycastLayers}) range {weapon.Range}");
            var cam = Cam();
            // colliders owned by the player / camera / view model that a centre ray could hit
            var own = player.GetComponentsInChildren<Collider>(true).Concat(cam.GetComponentsInChildren<Collider>(true)).Distinct()
                .Where(c => !(c is CharacterController)).ToList();
            sb.AppendLine("player-side colliders (non CC): " + (own.Count == 0 ? "none" : string.Join(", ", own.Select(c => $"{c.name}[{c.GetType().Name} trig={c.isTrigger} en={c.enabled} layer={LayerMask.LayerToName(c.gameObject.layer)}]"))));
            Physics.SyncTransforms();
            var hits = Physics.RaycastAll(cam.ViewportPointToRay(new Vector3(.5f, .5f)), 1.5f, mask, QueryTriggerInteraction.Ignore);
            var selfHit = hits.Where(h => h.collider.transform.IsChildOf(player.transform) || h.collider.transform.IsChildOf(cam.transform)).ToList();
            sb.AppendLine("centre ray hits own collider within 1.5 m: " + (selfHit.Count == 0 ? "no" : string.Join(", ", selfHit.Select(h => h.collider.name))));

            var enemies = Object.FindObjectsByType<EnemyHealth>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            sb.AppendLine($"enemies {enemies.Length} (active alive {enemies.Count(e => e.isActiveAndEnabled && !e.IsDead)})");
            int noHead = 0, noBody = 0, trig = 0, offMask = 0, disabled = 0; var blockers = new Dictionary<string, int>();
            foreach (var e in enemies)
            {
                var boxes = e.GetComponentsInChildren<EnemyHitbox>(true);
                if (!boxes.Any(b => b.Region == HitRegion.Head)) noHead++;
                if (!boxes.Any(b => b.Region == HitRegion.Body)) noBody++;
                foreach (var b in boxes)
                {
                    var c = b.GetComponent<Collider>();
                    if (c.isTrigger) trig++;
                    if (!c.enabled) disabled++;
                    if ((mask & (1 << c.gameObject.layer)) == 0) offMask++;
                }
                foreach (var c in e.GetComponentsInChildren<Collider>(true))
                    if (c.GetComponent<EnemyHitbox>() == null && c.enabled && !c.isTrigger && (mask & (1 << c.gameObject.layer)) != 0)
                    { string k = c.GetType().Name + ":" + c.name; blockers[k] = blockers.TryGetValue(k, out var n) ? n + 1 : 1; }
            }
            sb.AppendLine($"hitboxes: enemies without head {noHead}, without body {noBody}; trigger {trig}, disabled {disabled}, layer off mask {offMask}");
            sb.AppendLine("non-hitbox solid colliders on enemies (can swallow shots): " + (blockers.Count == 0 ? "none" : string.Join(", ", blockers.Select(kv => kv.Key + " x" + kv.Value))));
        }

        static Transform HeadBone(EnemyHealth e)
        {
            var d = e.GetComponent<EnemyAnimatorDriver>();
            if (d != null && d.genericHead != null) return d.genericHead;
            var a = e.GetComponentInChildren<Animator>(); if (a != null && a.isHuman) return a.GetBoneTransform(HumanBodyBones.Head);
            return null;
        }

        static readonly (string name, float scale)[] Configs = { ("original capsule+sphere", 0f), ("skeleton fit x0.8", .8f), ("skeleton fit (current)", 1f), ("skeleton fit x1.2", 1.2f) };
        const int CurrentConfig = 2;

        static void Coverage()
        {
            int mask = Mask(); Physics.SyncTransforms();
            var enemies = Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None).Where(e => !e.IsDead).OrderBy(e => Vector3.Distance(e.transform.position, player.transform.position)).Take(10).ToList();
            var totals = Configs.Select(_ => new int[7]).ToArray();
            foreach (var e in enemies)
            {
                var head = HeadBone(e);
                var hitboxRenderers = new HashSet<Renderer>(e.GetComponentsInChildren<EnemyHitbox>(true).SelectMany(h => h.GetComponentsInChildren<Renderer>(true)));
                var temps = new List<(GameObject go, MeshCollider mc)>();
                foreach (var r in e.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !hitboxRenderers.Contains(r)))
                {
                    Mesh m = null;
                    if (r is SkinnedMeshRenderer smr)
                    {
                        // Bake, then put the vertices in world space. Which bake/matrix combination is right depends on how
                        // the model's scale is set up, so try both and keep the one whose extent matches the skeleton.
                        var bonePts = smr.bones.Where(b => b != null).Select(b => b.position).ToArray();
                        var boneB = new Bounds(bonePts[0], Vector3.zero); foreach (var p in bonePts) boneB.Encapsulate(p);
                        Mesh best = null; float bestErr = float.MaxValue; string bestName = "";
                        foreach (bool useScale in new[] { true, false })
                            foreach (bool withScale in new[] { false, true })
                            {
                                var bm = new Mesh(); smr.BakeMesh(bm, useScale);
                                var mtx = withScale ? smr.transform.localToWorldMatrix : Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                                var v = bm.vertices; for (int i = 0; i < v.Length; i++) v[i] = mtx.MultiplyPoint3x4(v[i]);
                                bm.vertices = v; bm.RecalculateBounds();
                                float err = (bm.bounds.size - boneB.size).magnitude + (bm.bounds.center - boneB.center).magnitude;
                                if (err < bestErr) { bestErr = err; best = bm; bestName = $"useScale {useScale} matrixScale {withScale}"; }
                            }
                        m = best;
                        if (e == enemies[0]) sb.AppendLine($"  [bake] picked {bestName}: mesh c{m.bounds.center:F2} s{m.bounds.size:F2} vs bones c{boneB.center:F2} s{boneB.size:F2}");
                        var g0 = new GameObject("ShotProbeMesh") { hideFlags = HideFlags.HideAndDontSave, layer = 2 };
                        var mc0 = g0.AddComponent<MeshCollider>(); mc0.sharedMesh = m; temps.Add((g0, mc0));
                        continue;
                    }
                    else if (r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null) m = mf.sharedMesh;
                    if (m == null) continue;
                    var go = new GameObject("ShotProbeMesh") { hideFlags = HideFlags.HideAndDontSave, layer = 2 };
                    go.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                    go.transform.localScale = r.transform.lossyScale;
                    var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = m;
                    temps.Add((go, mc));
                }
                if (temps.Count == 0) { sb.AppendLine($"  {e.name}: no visible mesh"); continue; }
                Physics.SyncTransforms();
                var bounds = temps.Select(t => t.mc.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                if (e == enemies[0])
                {
                    var rb = e.GetComponentsInChildren<SkinnedMeshRenderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                    sb.AppendLine($"  [sanity] baked mesh bounds c{bounds.center:F2} s{bounds.size:F2} vs renderer bounds c{rb.center:F2} s{rb.size:F2}; hitboxes: " +
                        string.Join(", ", e.GetComponentsInChildren<EnemyHitbox>().Where(h => !h.name.StartsWith("HB_")).Select(h => $"{h.name} {h.GetComponent<Collider>().bounds.size:F2}")) +
                        $", bone hitboxes {e.GetComponentsInChildren<EnemyHitbox>().Count(h => h.name.StartsWith("HB_"))}");
                }

                // Same rays, several hitbox set-ups: the original prototype pair, and the skeleton fit at a few thicknesses.
                var boneBoxes = e.GetComponentsInChildren<CapsuleCollider>(true).Where(c => c.name.StartsWith("HB_")).ToList();
                var baseRadius = boneBoxes.ToDictionary(c => c, c => c.radius);
                var bodyCap = e.GetComponentsInChildren<EnemyHitbox>(true).FirstOrDefault(h => h.Region == HitRegion.Body && !h.name.StartsWith("HB_"))?.GetComponent<CapsuleCollider>();
                float bodyR = bodyCap ? bodyCap.radius : 0, bodyH = bodyCap ? bodyCap.height : 0;
                for (int ci = 0; ci < Configs.Length; ci++)
                {
                    float k = Configs[ci].scale; bool original = k <= 0;
                    foreach (var c in boneBoxes) { c.enabled = !original; c.radius = baseRadius[c] * Mathf.Max(k, .01f); }
                    if (bodyCap) { bodyCap.radius = original ? .5f : bodyR; bodyCap.height = original ? 2f : bodyH; }
                    Physics.SyncTransforms();
                    int vis = 0, reg = 0, phantom = 0, phantomHead = 0, ownBlock = 0, wrongHead = 0, wrongBody = 0, dirsUsed = 0;
                    for (int d = 0; d < 8; d++)
                    {
                        var dir = Quaternion.Euler(0, d * 45f, 0) * Vector3.forward;
                        var origin = new Vector3(bounds.center.x, e.transform.position.y + 1.5f, bounds.center.z) - dir * 3.5f;
                        var right = Vector3.Cross(Vector3.up, dir).normalized;
                        int occluded = 0, dVis = 0, dReg = 0, dPh = 0, dPhH = 0, dOwn = 0, dWh = 0, dWb = 0;
                        for (int iy = 0; iy < 28; iy++)
                            for (int ix = 0; ix < 20; ix++)
                            {
                                var p = bounds.center + right * ((ix + .5f) / 20f - .5f) * bounds.size.magnitude * .8f + Vector3.up * ((iy + .5f) / 28f - .5f) * bounds.size.y * 1.1f;
                                var ray = new Ray(origin, (p - origin).normalized);
                                bool game = Physics.Raycast(ray, out var gh, 10f, mask, QueryTriggerInteraction.Ignore);
                                float meshDist = float.MaxValue; Vector3 meshPoint = default;
                                foreach (var t in temps) if (t.mc.Raycast(ray, out var mh, 10f) && mh.distance < meshDist) { meshDist = mh.distance; meshPoint = mh.point; }
                                bool mesh = meshDist < float.MaxValue;
                                var box = game ? gh.collider.GetComponent<EnemyHitbox>() : null;
                                bool registered = box != null && box.Owner == e;
                                bool ownSolid = game && !registered && gh.collider.GetComponentInParent<EnemyHealth>() == e;
                                if (game && !registered && !ownSolid && gh.distance < Mathf.Min(meshDist, 10f) - .05f) { if (mesh) occluded++; continue; }
                                if (mesh)
                                {
                                    dVis++;
                                    if (registered) { dReg++; if (head != null) { if (box.Region == HitRegion.Head && meshPoint.y < head.position.y - .3f) dWh++; if (box.Region == HitRegion.Body && Vector3.Distance(meshPoint, head.position) < .12f) dWb++; } }
                                    else if (ownSolid) dOwn++;
                                }
                                else if (registered) { dPh++; if (box.Region == HitRegion.Head) dPhH++; }
                            }
                        if (occluded > dVis) continue; // mostly behind walls from this side
                        dirsUsed++; vis += dVis; reg += dReg; phantom += dPh; phantomHead += dPhH; ownBlock += dOwn; wrongHead += dWh; wrongBody += dWb;
                    }
                    if (ci == CurrentConfig) sb.AppendLine($"  {e.name} dirs {dirsUsed}: visible rays {vis}, registered {reg} ({(vis > 0 ? reg * 100f / vis : 0):0}%), phantom {phantom} (head {phantomHead}), own-solid blocks {ownBlock}, wrong region head {wrongHead} / body {wrongBody}");
                    var T = totals[ci]; T[0] += vis; T[1] += reg; T[2] += phantom; T[3] += phantomHead; T[4] += ownBlock; T[5] += wrongHead; T[6] += wrongBody;
                }
                foreach (var c in boneBoxes) { c.enabled = true; c.radius = baseRadius[c]; }
                if (bodyCap) { bodyCap.radius = bodyR; bodyCap.height = bodyH; }
                foreach (var t in temps) { Object.DestroyImmediate(t.go); }
            }
            for (int ci = 0; ci < Configs.Length; ci++)
            {
                var T = totals[ci];
                sb.AppendLine($"COVERAGE [{Configs[ci].name}]: visible {T[0]}, registered {T[1]} ({(T[0] > 0 ? T[1] * 100f / T[0] : 0):0.0}%), phantom (hit where no mesh) {T[2]} = {(T[0] > 0 ? T[2] * 100f / T[0] : 0):0.0}% of visible (head {T[3]}), own-solid blocks {T[4]}, wrong region head {T[5]} / body {T[6]}");
            }
        }

        static readonly FieldInfo PitchField = typeof(ReservoirFirstPersonController).GetField("pitch", BindingFlags.NonPublic | BindingFlags.Instance);

        static void Aim(Vector3 at)
        {
            var cam = Cam(); var d = at - cam.transform.position;
            player.transform.rotation = Quaternion.Euler(0, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0);
            float pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            PitchField.SetValue(player, pitch);
            cam.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
        }

        static void PrepareFire()
        {
            int mask = Mask();
            // first enemy + side where the eye→head line at 4 m is clear and lands on its head hitbox
            Physics.SyncTransforms();
            float eye = Cam().transform.position.y - player.transform.position.y;
            target = null; Vector3 spot = default;
            foreach (var e in Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None).Where(e => !e.IsDead && e.isActiveAndEnabled).OrderBy(e => Vector3.Distance(e.transform.position, player.transform.position)))
            {
                var headCol = e.GetComponentsInChildren<EnemyHitbox>().First(h => h.Region == HitRegion.Head).GetComponent<Collider>();
                for (int i = 0; i < 8 && target == null; i++)
                {
                    var d = Quaternion.Euler(0, i * 45f, 0) * Vector3.forward;
                    var feet = e.transform.position + d * 4f;
                    if (!Physics.Raycast(feet + Vector3.up * 1f, Vector3.down, out var ground, 2f, mask, QueryTriggerInteraction.Ignore)) continue;
                    var eyePos = ground.point + Vector3.up * eye;
                    if (Physics.CheckCapsule(ground.point + Vector3.up * .5f, ground.point + Vector3.up * 1.5f, .3f, mask, QueryTriggerInteraction.Ignore)) continue; // room to stand
                    var to = headCol.bounds.center - eyePos;
                    if (Physics.Raycast(eyePos, to, out var h, to.magnitude + .5f, mask, QueryTriggerInteraction.Ignore) && h.collider == headCol) { target = e; spot = ground.point; }
                }
                if (target != null) break;
            }
            if (target == null) { sb.AppendLine("fire test: no enemy with a clear 4 m line"); return; }
            var ai = target.GetComponent<EnemyAI>(); if (ai != null) ai.enabled = false;
            var agent = target.GetComponent<UnityEngine.AI.NavMeshAgent>(); if (agent != null && agent.enabled) agent.isStopped = true;
            var cc = player.GetComponent<CharacterController>(); cc.enabled = false;
            player.transform.position = spot;
            cc.enabled = true;
            player.SetCursorCaptured(true);
            weapon.HitConfirmed += h => confirmed = h;
        }

        static void Fire()
        {
            if (target == null) return;
            var head = target.GetComponentsInChildren<EnemyHitbox>().First(h => h.Region == HitRegion.Head).GetComponent<Collider>();
            Physics.SyncTransforms();
            Aim(head.bounds.center);
            hpBefore = target.CurrentHealth; confirmed = null;
            var aimCam = new SerializedObject(weapon).FindProperty("aimCamera").objectReferenceValue as Camera;
            sb.AppendLine($"  aimCamera {(aimCam ? aimCam.name : "null")} same as player camera {aimCam == Cam()}; player cam {Cam().transform.position:F2}, player pos {player.transform.position:F2}, head {head.bounds.center:F2}");
            bool fired = weapon.TryFire();
            if (weapon.LastHitCollider) sb.AppendLine($"  hit point {weapon.LastHitPoint:F2} dist {Vector3.Distance(Cam().transform.position, weapon.LastHitPoint):F2} collider path {HPath(weapon.LastHitCollider.transform)}");
            sb.AppendLine($"fire test vs {target.name} head @4m: TryFire {fired}, hit {(weapon.LastHitCollider ? weapon.LastHitCollider.name : "nothing")}, HitConfirmed {(confirmed.HasValue ? (confirmed.Value ? "HEAD" : "body") : "none")}, hp {hpBefore} → {target.CurrentHealth}");
        }

        static string HPath(Transform t) { var s = t.name; while (t.parent != null && s.Length < 160) { t = t.parent; s = t.name + "/" + s; } return s; }

        static void AfterFire() { if (target != null) sb.AppendLine($"  after: hp {target.CurrentHealth}, dead {target.IsDead}"); }

        // Walk forward for ~1.5 s and compare, each frame, the direction the gun would fire with the rendered view.
        static int walkFrames; static int lastFrame;
        static void WalkStart() { walkFrames = 0; maxMismatch = 0; mismatchFrames = 0; lastFrame = Time.frameCount; }
        static bool WalkSample()
        {
            if (Time.frameCount == lastFrame) return true; lastFrame = Time.frameCount;
            var cc = player.GetComponent<CharacterController>();
            cc.Move(player.transform.forward * player.WalkSpeed * Time.deltaTime);
            // The gun fires in LateUpdate along the camera as it is then; the frame is rendered after BodycamCamera.LateUpdate.
            var rendered = Cam().transform.forward;
            var pure = player.transform.rotation * Quaternion.Euler(player.Pitch, 0, 0) * Vector3.forward;
            float a = Vector3.Angle(rendered, pure); maxMismatch = Mathf.Max(maxMismatch, a); if (a > .3f) mismatchFrames++;
            if (++walkFrames < 90) return true;
            sb.AppendLine($"rendered view vs un-swayed aim over {walkFrames} frames (walking + after shot): max {maxMismatch:0.00}°, frames > 0.3° {mismatchFrames}  (≈ {Mathf.Tan(maxMismatch * Mathf.Deg2Rad) * 1000:0} cm at 10 m)");
            return false;
        }
    }
}
#endif
