#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    /// <summary>
    /// 2026-12-01 "점프스케어 추가": four more scares in the quiet stretches the feedback round left empty
    /// (B3 is wave after wave, so nothing there):
    /// B1 Incident1 → a figure at the top of the north passage steps out of sight the moment you look at it (ScareEvent.Peek),
    /// B2 arch corridor → lights die and it sprints at you from whichever end you look down (ScareEvent.Charge),
    /// B1→B2 stair → the flashlight dies and something breathes behind your head (ScareEvent.TorchDeath),
    /// B2 east corridor → something heavy drops into the pillar pool in the dark (JumpScare, sound + spray only).
    /// Re-runnable: everything is under Gameplay/SC_Scares and replaced on the next run.
    /// </summary>
    public static partial class FloorLayoutPass
    {
        const string ScRoot = "SC_Scares";

        [MenuItem("Reservoir/Feedback/Apply Scare Pass")]
        static void ScareMenu() => Debug.Log(ApplyScares());

        public static string ApplyScares()
        {
            log.Clear();
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var scene = SceneManager.GetActiveScene();
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            root = all.FirstOrDefault(t => t.name == RootName);
            gameplay = all.FirstOrDefault(t => t.name == GameplayName);
            if (root == null || gameplay == null) return "STEP 21 layout not found";
            Backup(scene.path);
            mats.Clear(); Materials(); DefineFloors();
            { var o = gameplay.Find(ScRoot); if (o != null) Object.DestroyImmediate(o.gameObject); }
            var group = new GameObject(ScRoot).transform; group.SetParent(gameplay, false);
            var template = EnemyTemplate();
            var stings = FeedbackSounds.Stings();
            var shrieks = FeedbackSounds.Shrieks();
            var scuffs = FeedbackSounds.Scuffs();

            Vector3 Ground(Vector3 p)
            {
                var hits = Physics.RaycastAll(p + Vector3.up * 1.2f, Vector3.down, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    .Where(h => !h.collider.name.StartsWith("Water_") && h.collider.GetComponentInParent<WaterZone>() == null).OrderBy(h => h.distance).ToArray();
                return hits.Length > 0 ? hits[0].point : p;
            }
            Vector3 Surface(Vector3 p) => Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out var hit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.point : p;
            GameObject Phantom(string id)
            {
                if (template == null) return null;
                var body = Object.Instantiate(template.gameObject, group); body.name = "SC_Phantom_" + id; body.SetActive(true);
                for (int pass = 0; pass < 3; pass++)
                    foreach (var c in body.GetComponentsInChildren<Component>(true).Reverse())
                    {
                        if (c == null || c is Transform || c is Animator || c is Renderer || c is MeshFilter) continue;
                        bool behaviour = c is MonoBehaviour;
                        if (pass == 0 && !behaviour) continue;
                        if (behaviour || c is AudioLowPassFilter || c is AudioHighPassFilter || c is AudioReverbFilter || c is AudioDistortionFilter || c is AudioEchoFilter || c is AudioChorusFilter) { Object.DestroyImmediate(c); continue; }
                        if (pass > 0 && (c is NavMeshAgent || c is Collider || c is Rigidbody || c is AudioSource || c is CharacterJoint || c is NavMeshObstacle)) Object.DestroyImmediate(c);
                    }
                body.SetActive(false);
                return body;
            }
            ScareEvent Event(string id, ScareEvent.Kind kind, Vector3 at, Vector3 size, AudioClip sting, AudioClip payoff, bool lights, float lightRadius)
            {
                var g = Child(group, "SC_Scare_" + id, Ground(at) + Vector3.up * 1.5f);
                g.AddComponent<BoxCollider>().size = size;
                var s = g.AddComponent<ScareEvent>(); s.id = id; s.kind = kind; s.sting = sting; s.payoff = payoff; s.killLights = lights; s.lightRadius = lightRadius;
                s.source = Src(Child(g.transform, "Audio", g.transform.position), 1f, 1f, 1.5f, 30);
                return s;
            }

            // 1) B1: you reach incident 1; at the top of the north passage something stands at the corner — look at it and it steps away east
            var peek = Event("b1_peek", ScareEvent.Kind.Peek, b1.W(505, 880), new Vector3(6f, 3f, 6.4f), stings[1], scuffs[0], false, 0);
            peek.phantom = Phantom("peek"); peek.figureFrom = Ground(b1.W(516, 702)); peek.figureTo = Ground(b1.W(585, 706));
            peek.figureParam = .18f; peek.viewDistance = 14f; peek.volume = .8f;

            // 2) B2 arch corridor (14 m straight): it comes down whichever end you look at
            var charge = Event("b2_charge", ScareEvent.Kind.Charge, b2.W(1515, 550), new Vector3(1.2f, 3f, 2.6f), stings[2], shrieks[1], true, 12);
            charge.phantom = Phantom("charge"); charge.figureFrom = Ground(b2.W(1675, 550)); charge.figureTo = Ground(b2.W(1360, 550));
            charge.figureParam = 9.5f; charge.viewDistance = 18f;

            // 3) halfway down the B1→B2 stair: the flashlight dies and it breathes behind (above) you
            var torch = Event("stair_torch", ScareEvent.Kind.TorchDeath, new Vector3(StairB1.center.x, -2.6f, StairB1.center.y + 1f), new Vector3(StairB1.width, 3f, 1.2f), stings[0], FeedbackSounds.CloseBreath(), true, 9);

            // 4) B2 east corridor above the pillar pool: something heavy drops into the water in the dark
            var pool = Surface(b2.W(1440, 1270));
            var drop = Child(group, "SC_Scare_b2_pool", Ground(b2.W(1300, 1130)) + Vector3.up * 1.5f);
            drop.AddComponent<BoxCollider>().size = new Vector3(1.2f, 3f, 4f);
            var js = drop.AddComponent<JumpScare>(); js.id = "b2_pool"; js.killLights = false; js.sting = FeedbackSounds.HeavySplash(); js.late = shrieks[0]; js.lateDelay = 2.6f; js.volume = 1f;
            js.source = Src(Child(drop.transform, "Audio", pool + Vector3.up * .5f), 1f, 1f, 4, 40);
            var sprayGo = Child(drop.transform, "Splash", pool + Vector3.up * .1f); sprayGo.transform.rotation = Quaternion.LookRotation(Vector3.up);
            var ps = sprayGo.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.playOnAwake = false; main.loop = false; main.duration = .25f; main.startLifetime = new ParticleSystem.MinMaxCurve(.6f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 5.5f); main.startSize = new ParticleSystem.MinMaxCurve(.03f, .09f); main.gravityModifier = 1;
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.startColor = new Color(.62f, .68f, .62f, .85f);
            var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 260) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 28; sh.radius = .35f;
            var pr = sprayGo.GetComponent<ParticleSystemRenderer>(); pr.renderMode = ParticleSystemRenderMode.Stretch; pr.velocityScale = .06f;
            pr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Water/M_Water_Splash.mat");
            js.burst = ps;

            // report: where, how quiet, and whether the figure spots are on the floor and open
            var enemies = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include).Where(e => !e.name.StartsWith("FB_Phantom") && !e.name.StartsWith("SC_")).ToArray();
            void Report(string id, Vector3 p, params Vector3[] figure)
            {
                float near = enemies.Where(e => Mathf.Abs(e.transform.position.y - p.y) < 3f).Select(e => Vector3.Distance(e.transform.position, p)).DefaultIfEmpty(999).Min();
                var s = $"scare {id} at {p:F1}, nearest resident {near:0.0} m, nav {(NavMesh.SamplePosition(p, out _, 1.5f, NavMesh.AllAreas) ? "ok" : "NONE")}";
                foreach (var f in figure) s += $" | figure {f:F1} floor {(Physics.Raycast(f + Vector3.up, Vector3.down, 1.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? "ok" : "NONE")} clear {(!Physics.CheckCapsule(f + Vector3.up * .4f, f + Vector3.up * 1.7f, .3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? "ok" : "BLOCKED")}";
                log.AppendLine(s);
            }
            Report("b1_peek", peek.transform.position, peek.figureFrom, peek.figureTo);
            Report("b2_charge", charge.transform.position, charge.figureFrom, charge.figureTo);
            Report("stair_torch", torch.transform.position);
            Report("b2_pool", drop.transform.position, pool);
            foreach (var c in group.GetComponentsInChildren<MonoBehaviour>(true)) EditorUtility.SetDirty(c);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return log.ToString();
        }
    }
}
#endif
