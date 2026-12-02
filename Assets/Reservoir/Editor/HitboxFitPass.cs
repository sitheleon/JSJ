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
    /// Fits the monster hitboxes to its skeleton. The prototype gave every resident one upright capsule + a head sphere,
    /// which misses the long hunched limbs and registers hits in the empty space around the torso. This adds
    /// bone-aligned capsules (children of the bones, so they follow every animation, gait and hit pose for free) for
    /// spine, neck, arms and legs, all Region Body, and slims the old upright capsule so it stays inside the torso.
    /// The driver already disables every child collider on death, before the ragdoll builds its own.
    /// </summary>
    public static class HitboxFitPass
    {
        const string Prefix = "HB_";

        // bone → towards, radius in metres (world)
        static readonly (string bone, string to, float r)[] Segments =
        {
            ("spinebase_01", "belly_02", .17f), ("belly_02", "chest_03", .19f), ("chest_03", "neck_04", .19f), ("neck_04", "head_05", .09f),
            ("shoulder.L_08", "Arm.L_09", .08f), ("Arm.L_09", "Forearm.L_010", .08f), ("Forearm.L_010", "Hand.L_011", .065f), ("Hand.L_011", "middle.L_014", .06f),
            ("shoulder.R_021", "Arm.R_022", .08f), ("Arm.R_022", "Forearm.R_023", .08f), ("Forearm.R_023", "Hand.R_024", .065f), ("Hand.R_024", "middle.R_027", .06f),
            ("Hip.L_035", "leg.L_036", .1f), ("leg.L_036", "sheen.L_037", .1f), ("sheen.L_037", "foot.L_038", .075f), ("foot.L_038", "toes.L_039", .06f),
            ("Hip.R_040", "leg.R_041", .1f), ("leg.R_041", "sheen.R_042", .1f), ("sheen.R_042", "foot.R_043", .075f), ("foot.R_043", "toes.R_044", .06f),
        };

        // x1.25 measured best (ShotProbe): 88% of rays on the visible mesh register vs 38% with the old capsule+sphere.
        public static float RadiusScale = 1.25f;

        [MenuItem("Reservoir/Combat/Fit Enemy Hitboxes To Skeleton")]
        static void Menu() => Debug.Log(Apply());

        public static string Apply()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var sb = new StringBuilder(); int enemies = 0, made = 0, skipped = 0;
            foreach (var health in Object.FindObjectsByType<EnemyHealth>(FindObjectsInactive.Include))
            {
                var bones = health.GetComponentsInChildren<Transform>(true).Where(t => !t.name.StartsWith(Prefix)).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
                foreach (var old in health.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith(Prefix)).ToArray())
                    if (old != null) Object.DestroyImmediate(old.gameObject);
                if (!bones.ContainsKey("chest_03")) { skipped++; continue; }
                enemies++;
                foreach (var (boneName, toName, r) in Segments)
                {
                    if (!bones.TryGetValue(boneName, out var bone) || !bones.TryGetValue(toName, out var to)) continue;
                    var g = new GameObject(Prefix + boneName) { layer = health.gameObject.layer };
                    g.transform.SetParent(bone, false);
                    float scale = Mathf.Max(1e-5f, bone.lossyScale.x);
                    Vector3 local = bone.InverseTransformPoint(to.position);
                    int axis = Mathf.Abs(local.x) > Mathf.Abs(local.y) ? (Mathf.Abs(local.x) > Mathf.Abs(local.z) ? 0 : 2) : (Mathf.Abs(local.y) > Mathf.Abs(local.z) ? 1 : 2);
                    var c = g.AddComponent<CapsuleCollider>();
                    // capsule along the dominant local axis, rotated to the exact bone direction
                    g.transform.localRotation = Quaternion.FromToRotation(axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward, local.normalized);
                    c.direction = axis;
                    float len = local.magnitude, rad = r * RadiusScale / scale;
                    c.center = (axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward) * len * .5f;
                    c.radius = rad; c.height = len + rad * 2f;   // rounded ends overlap the joints
                    var hb = g.AddComponent<EnemyHitbox>();
                    var so = new SerializedObject(hb);
                    so.FindProperty("owner").objectReferenceValue = health;
                    so.FindProperty("region").enumValueIndex = (int)HitRegion.Body;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    made++;
                }
                // The old upright body capsule stays (driver + tests reference it) but slimmed to sit inside the torso.
                var body = health.GetComponentsInChildren<EnemyHitbox>(true).FirstOrDefault(h => h.Region == HitRegion.Body && !h.name.StartsWith(Prefix));
                if (body != null && body.TryGetComponent<CapsuleCollider>(out var cap))
                {
                    if (!AlreadySlimmed(cap)) { cap.radius = .5f * .45f; cap.height = 2f * .5f; }
                    EditorUtility.SetDirty(cap);
                }
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            sb.AppendLine($"hitboxes fitted on {enemies} enemies ({made} capsules), skipped {skipped} without the monster skeleton");
            return sb.ToString();
        }

        // primitive capsule defaults are radius .5 / height 2; only shrink from those so re-running is idempotent
        static bool AlreadySlimmed(CapsuleCollider c) => !(Mathf.Approximately(c.radius, .5f) && Mathf.Approximately(c.height, 2f));
    }
}
#endif
