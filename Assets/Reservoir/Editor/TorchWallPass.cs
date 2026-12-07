#if UNITY_EDITOR
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    /// <summary>
    /// Playtest round 2 (2026-12-04):
    /// 1) Incident 2 flashlight hangs lit on the right-hand wall (walking +X: the -Z wall) instead of on a crate in the path;
    ///    taking it triggers TorchAmbush (a figure bursts in from the side).
    /// 2) Story subtitles are no longer shown (StorySubtitles.showLines off) — the incident log carries the story.
    /// 3) VitalsVignette on the player: green edges for thirst, red for health.
    /// Re-runnable. FeedbackPass.FbFlashlight calls <see cref="MountTorch"/> so re-running the feedback pass keeps the wall mount.
    /// </summary>
    public static class TorchWallPass
    {
        const string Hint = "벽에 걸린 손전등이 켜져 있다 — 가까이 가서 [E] 줍기, [F] 켜기/끄기";

        [MenuItem("Reservoir/Feedback/Apply Playtest Round 2 (torch wall, no subtitles, vitals vignette)")]
        static void Menu() => Debug.Log(Apply());

        public static string Apply()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var sb = new StringBuilder();
            sb.AppendLine(MountTorch());
            sb.AppendLine(Ambush());

            var subs = Object.FindAnyObjectByType<StorySubtitles>(FindObjectsInactive.Include);
            if (subs != null) { var so = new SerializedObject(subs); so.FindProperty("showLines").boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); sb.AppendLine("subtitles hidden"); }

            var player = Object.FindAnyObjectByType<PlayerHealth>(FindObjectsInactive.Include);
            var vv = player.GetComponent<VitalsVignette>() ?? player.gameObject.AddComponent<VitalsVignette>();
            vv.health = player; vv.hydration = player.GetComponent<PlayerHydration>(); vv.maxAlpha = .7f; EditorUtility.SetDirty(vv);
            sb.AppendLine("vitals vignette on " + player.name);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            return sb.ToString();
        }

        /// <summary>Moves the lit flashlight onto the right-hand wall of incident 2, beam down along the path; drops the crate.</summary>
        public static string MountTorch()
        {
            var fp = Object.FindAnyObjectByType<FlashlightPickup>(FindObjectsInactive.Include);
            if (fp == null) return "flashlight pickup missing";
            var t = fp.transform;
            var gameplay = t.parent;
            var crate = gameplay.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "FB_FlashlightCrate");
            Vector3 basePos = crate != null ? crate.position : t.position;
            var steel = crate != null ? crate.GetComponent<Renderer>().sharedMaterial : null;
            var oldBracket = gameplay.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "FB_TorchBracket");
            if (steel == null && oldBracket != null) steel = oldBracket.GetComponentInChildren<Renderer>().sharedMaterial;
            if (crate != null) Object.DestroyImmediate(crate.gameObject);

            // Walking east (+X) through incident 2 the right-hand wall is to the south (-Z).
            var probe = new Vector3(basePos.x, 1.45f, basePos.z);
            if (!Physics.Raycast(probe, Vector3.back, out var hit, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return "no right-hand wall found from " + probe.ToString("F1");
            var normal = hit.normal; normal.y = 0f; normal.Normalize();
            var mount = hit.point + normal * .075f;

            // beam: down the path (+X), dipping to the floor and slightly out into the room → a light pool ahead of the player
            var dir = (Vector3.right + Vector3.down * .5f + normal * .3f).normalized;
            t.SetPositionAndRotation(mount, Quaternion.FromToRotation(Vector3.up, dir));
            var beam = t.Find("FB_Beam"); if (beam != null) beam.rotation = Quaternion.LookRotation(dir, Vector3.up);
            var cone = t.Find("FB_BeamCone"); if (cone != null) { cone.position = beam != null ? beam.position : t.position; cone.rotation = Quaternion.LookRotation(dir, Vector3.up); }
            var glow = t.Find("FB_Glow"); if (glow != null) glow.position = mount + normal * .2f;
            EditorUtility.SetDirty(t);

            // wall bracket the torch hangs in (stays after it is taken)
            var fb = gameplay.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "FB_Feedback") ?? gameplay;
            var old = fb.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "FB_TorchBracket"); if (old != null) Object.DestroyImmediate(old.gameObject);
            var bracket = new GameObject("FB_TorchBracket").transform; bracket.SetParent(fb, false);
            bracket.SetPositionAndRotation(hit.point, Quaternion.LookRotation(normal, Vector3.up));

            void Part(string n, Vector3 lp, Vector3 ls)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cube); c.name = n; Object.DestroyImmediate(c.GetComponent<Collider>());
                c.transform.SetParent(bracket, false); c.transform.localPosition = lp; c.transform.localScale = ls;
                if (steel != null) c.GetComponent<Renderer>().sharedMaterial = steel;
            }
            Part("Plate", new Vector3(0, 0f, .01f), new Vector3(.09f, .26f, .02f));
            Part("ClipLow", new Vector3(0, -.07f, .055f), new Vector3(.1f, .025f, .09f));
            Part("ClipHigh", new Vector3(0, .07f, .055f), new Vector3(.1f, .025f, .09f));

            var inc2 = gameplay.GetComponentsInChildren<StoryZone>(true).FirstOrDefault(z => z.name == "Story_incident2" || z.id == "incident2");
            if (inc2 != null) { inc2.hint = Hint; EditorUtility.SetDirty(inc2); }
            return $"torch on wall {hit.collider.name} at {mount:F2}, beam {dir:F2}; crate removed; hint '{Hint}'";
        }

        static string Ambush()
        {
            var fp = Object.FindAnyObjectByType<FlashlightPickup>(FindObjectsInactive.Include);
            var gameplay = fp.transform.parent;
            var scares = gameplay.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "SC_Scares") ?? gameplay;
            var old = scares.GetComponentsInChildren<TorchAmbush>(true).Select(a => a.gameObject).ToArray();
            foreach (var o in old) Object.DestroyImmediate(o);
            var charge = Object.FindObjectsByType<ScareEvent>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(s => s.kind == ScareEvent.Kind.Charge && s.phantom != null);
            var peek = Object.FindObjectsByType<ScareEvent>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(s => s.kind == ScareEvent.Kind.Peek);
            if (charge == null) return "no Charge scare to borrow the figure from";

            var root = new GameObject("SC_TorchAmbush"); root.transform.SetParent(scares, false);
            root.transform.position = fp.transform.position;
            var amb = root.AddComponent<TorchAmbush>();
            var ph = Object.Instantiate(charge.phantom, root.transform); ph.name = "SC_Phantom_torch"; ph.SetActive(false);
            var src = Object.Instantiate(charge.source.gameObject, root.transform); src.name = "Audio";
            var a = src.GetComponent<AudioSource>(); a.Stop(); a.playOnAwake = false;
            amb.pickup = fp; amb.phantom = ph; amb.source = a;
            amb.sting = charge.sting; amb.payoff = charge.payoff; amb.warn = peek != null ? peek.payoff : null;

            // The east wall of incident 2 has a 2 m doorway (x 15.0-15.4, z 30-32) right beside the torch: the figure waits in the
            // corridor behind it (out of sight from the torch) and comes out through it.
            Transform Point(string n, float x, float z)
            {
                var g = new GameObject(n).transform; g.SetParent(root.transform, false);
                float y = Physics.Raycast(new Vector3(x, 2.5f, z), Vector3.down, out var fh, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? fh.point.y : 0f;
                g.position = new Vector3(x, y, z);
                return g;
            }
            amb.emergeFrom = Point("EmergeFrom", 17.0f, 31.0f);
            amb.emergeVia = Point("EmergeVia", 14.6f, 31.0f);
            // The two residents in the corridor behind that wall come out instead of the phantom; AmbushDirector no longer
            // releases them by proximity (it would let them out before the player even reaches the torch).
            var residents = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(e => e.name == "Corridor_Enemy_01" || e.name == "Corridor_Enemy_02").OrderBy(e => e.name).ToArray();
            amb.enemies = residents;
            int unhooked = 0;
            var director = Object.FindAnyObjectByType<AmbushDirector>(FindObjectsInactive.Include);
            if (director != null)
            {
                var keep = director.ambushes.Where(a => a.enemy == null || !residents.Any(r => r.gameObject == a.enemy)).ToArray();
                unhooked = director.ambushes.Length - keep.Length;
                director.ambushes = keep; EditorUtility.SetDirty(director);
            }
            bool blocked = new[] { amb.emergeFrom, amb.emergeVia }.Any(p => Physics.OverlapSphere(p.position + Vector3.up, .3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).Any(c => c.GetComponent<StoryZone>() == null));
            EditorUtility.SetDirty(amb);
            return $"ambush: residents [{string.Join(",", residents.Select(r => r.name))}] (unhooked {unhooked} from AmbushDirector); doorway {amb.emergeFrom.position:F2} → {amb.emergeVia.position:F2}{(blocked ? " (BLOCKED!)" : "")}; figure from {charge.id}, sounds {(amb.warn ? amb.warn.name : "-")} / {(amb.sting ? amb.sting.name : "-")} / {(amb.payoff ? amb.payoff.name : "-")}";
        }
    }
}
#endif
