using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;

namespace Reservoir.Editor
{
    /// <summary>
    /// Bakes a collapsed, lying-down pose into a humanoid body: builds a temporary ragdoll on the bones, simulates it
    /// in the editor until it rests on the floor, then strips the physics and switches the Animator off so the pose stays.
    /// </summary>
    public static class CorpseBake
    {
        public static void MarkBaked(CorpsePose pose, EnemyRagdoll template)
        {
            pose.baked = true;
            if (template != null && template.head != null)
                pose.head = pose.transform.Find(AnimationUtility.CalculateTransformPath(template.head, template.transform));
            EditorUtility.SetDirty(pose);
        }

        /// <param name="template">The living enemy the body was copied from: its EnemyRagdoll names the bones (by path) and the visible Animator.</param>
        public static string Bake(GameObject body, EnemyRagdoll template, Vector3 push)
        {
            if (template == null || template.animator == null) return "corpse bake: template has no ragdoll";
            Transform Map(Transform t)
            {
                if (t == null) return null;
                var path = AnimationUtility.CalculateTransformPath(t, template.transform);
                return body.transform.Find(path);
            }
            var animTf = Map(template.animator.transform);
            var animator = animTf != null ? animTf.GetComponent<Animator>() : null;
            if (animator == null) return "corpse bake: visible animator not found";
            var bone = new Dictionary<HumanBodyBones, Transform>
            {
                [HumanBodyBones.Hips] = Map(template.pelvis), [HumanBodyBones.Chest] = Map(template.chest), [HumanBodyBones.Head] = Map(template.head),
                [HumanBodyBones.LeftUpperArm] = Map(template.upperArmL), [HumanBodyBones.LeftLowerArm] = Map(template.forearmL),
                [HumanBodyBones.RightUpperArm] = Map(template.upperArmR), [HumanBodyBones.RightLowerArm] = Map(template.forearmR),
                [HumanBodyBones.LeftUpperLeg] = Map(template.thighL), [HumanBodyBones.LeftLowerLeg] = Map(template.shinL),
                [HumanBodyBones.RightUpperLeg] = Map(template.thighR), [HumanBodyBones.RightLowerLeg] = Map(template.shinR),
            };

            // start from the first frame of its idle/loop so every bake is the same
            var clips = animator.runtimeAnimatorController != null ? animator.runtimeAnimatorController.animationClips : new AnimationClip[0];
            var idle = clips.FirstOrDefault(c => c.name.ToLower().Contains("idle")) ?? clips.FirstOrDefault();
            if (idle != null)
            {
                var g = UnityEngine.Playables.PlayableGraph.Create("corpse_idle");
                var o = UnityEngine.Animations.AnimationPlayableOutput.Create(g, "o", animator);
                var p = UnityEngine.Animations.AnimationClipPlayable.Create(g, idle); p.SetApplyFootIK(false); o.SetSourcePlayable(p);
                p.SetTime(0); g.Evaluate(0);
                var pose = animator.GetComponentsInChildren<Transform>(true).Select(t => (t, t.localPosition, t.localRotation)).ToArray();
                g.Destroy();
                foreach (var (t, lp, lr) in pose) { t.localPosition = lp; t.localRotation = lr; }
            }
            animator.enabled = false;

            Transform B(HumanBodyBones b) => bone.TryGetValue(b, out var t) ? t : null;
            var bodies = new List<Rigidbody>(); var cols = new List<Collider>(); var joints = new List<Joint>();
            Rigidbody Part(Transform bone, Rigidbody parent, float radius, float mass, float twist, float s1, float s2, Transform towards = null)
            {
                if (bone == null) return parent;
                var end = towards != null ? towards : bone.childCount > 0 ? bone.GetChild(0) : null;
                float scale = Mathf.Max(1e-5f, bone.lossyScale.x);
                Vector3 local = end != null ? bone.InverseTransformPoint(end.position) : bone.InverseTransformDirection(Vector3.up) * (radius * 2f / scale);
                if (local.magnitude < radius * .8f / scale && bone.parent != null)
                {
                    var d = bone.position - bone.parent.position; if (d.sqrMagnitude < 1e-6f) d = Vector3.up;
                    local = bone.InverseTransformDirection(d.normalized) * (radius * 1.6f / scale);
                }
                int axis = Mathf.Abs(local.x) > Mathf.Abs(local.y) ? (Mathf.Abs(local.x) > Mathf.Abs(local.z) ? 0 : 2) : (Mathf.Abs(local.y) > Mathf.Abs(local.z) ? 1 : 2);
                var col = bone.gameObject.AddComponent<CapsuleCollider>();
                col.direction = axis; col.center = local * .5f; col.radius = radius / scale; col.height = Mathf.Max(local.magnitude, col.radius * 2f);
                cols.Add(col);
                var rb = bone.gameObject.AddComponent<Rigidbody>();
                rb.mass = Mathf.Max(.5f, mass); rb.linearDamping = .05f; rb.angularDamping = 1.2f; rb.solverIterations = 12;
                bodies.Add(rb);
                if (parent != null)
                {
                    var j = bone.gameObject.AddComponent<CharacterJoint>(); joints.Add(j);
                    j.connectedBody = parent;
                    j.axis = local.sqrMagnitude > 1e-6f ? local.normalized : Vector3.up;
                    j.swingAxis = Vector3.Cross(j.axis, Mathf.Abs(Vector3.Dot(j.axis, Vector3.forward)) > .9f ? Vector3.up : Vector3.forward).normalized;
                    j.lowTwistLimit = new SoftJointLimit { limit = -twist }; j.highTwistLimit = new SoftJointLimit { limit = twist };
                    j.swing1Limit = new SoftJointLimit { limit = s1 }; j.swing2Limit = new SoftJointLimit { limit = s2 };
                    j.enableProjection = true; j.projectionDistance = .05f / scale; j.projectionAngle = 15f; j.enablePreprocessing = false;
                }
                return rb;
            }
            const float m = 70f;
            var pelvis = Part(B(HumanBodyBones.Hips), null, .17f, m * .2f, 0, 0, 0);
            var chest = Part(B(HumanBodyBones.Chest) ?? B(HumanBodyBones.Spine), pelvis, .19f, m * .2f, 20, 30, 25, B(HumanBodyBones.Head));
            Part(B(HumanBodyBones.Head), chest, .13f, m * .07f, 25, 35, 30);
            var armL = Part(B(HumanBodyBones.LeftUpperArm), chest, .07f, m * .03f, 30, 70, 45);
            Part(B(HumanBodyBones.LeftLowerArm), armL, .06f, m * .025f, 15, 75, 10);
            var armR = Part(B(HumanBodyBones.RightUpperArm), chest, .07f, m * .03f, 30, 70, 45);
            Part(B(HumanBodyBones.RightLowerArm), armR, .06f, m * .025f, 15, 75, 10);
            var thL = Part(B(HumanBodyBones.LeftUpperLeg), pelvis, .1f, m * .1f, 20, 55, 30);
            Part(B(HumanBodyBones.LeftLowerLeg), thL, .08f, m * .06f, 10, 70, 8);
            var thR = Part(B(HumanBodyBones.RightUpperLeg), pelvis, .1f, m * .1f, 20, 55, 30);
            Part(B(HumanBodyBones.RightLowerLeg), thR, .08f, m * .06f, 10, 70, 8);
            for (int i = 0; i < cols.Count; i++) for (int k = i + 1; k < cols.Count; k++) Physics.IgnoreCollision(cols[i], cols[k], true);

            // only the ragdoll may move during the editor simulation
            var frozen = Object.FindObjectsByType<Rigidbody>(FindObjectsInactive.Exclude).Where(r => !bodies.Contains(r) && !r.isKinematic).ToList();
            foreach (var r in frozen) r.isKinematic = true;
            var mode = Physics.simulationMode; Physics.simulationMode = SimulationMode.Script;
            try
            {
                Physics.SyncTransforms();
                var chestRb = chest != null ? chest : pelvis;
                chestRb.AddForce(push, ForceMode.Impulse);
                foreach (var shin in new[] { B(HumanBodyBones.LeftLowerLeg), B(HumanBodyBones.RightLowerLeg) })
                    if (shin != null && shin.TryGetComponent<Rigidbody>(out var s)) s.AddForce(-push * .15f, ForceMode.Impulse);
                for (int i = 0; i < 400; i++) Physics.Simulate(.02f);
            }
            finally
            {
                Physics.simulationMode = mode;
                foreach (var r in frozen) if (r != null) r.isKinematic = false;
            }
            var poseNow = animator.GetComponentsInChildren<Transform>(true).Select(t => (t, t.localPosition, t.localRotation)).ToArray();
            foreach (var j in joints) Object.DestroyImmediate(j);
            foreach (var r in bodies) Object.DestroyImmediate(r);
            foreach (var c in cols) Object.DestroyImmediate(c);
            foreach (var (t, lp, lr) in poseNow) { t.localPosition = lp; t.localRotation = lr; }
            // keep the body where it was placed (puddle, story zone): slide the collapsed pose back over the origin
            var hipsT = B(HumanBodyBones.Hips);
            if (hipsT != null)
            {
                var drift = hipsT.position - body.transform.position; drift.y = 0;
                animator.transform.position -= drift;
            }
            foreach (var smr in body.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { smr.updateWhenOffscreen = true; EditorUtility.SetDirty(smr); }
            EditorUtility.SetDirty(animator);
            var head = B(HumanBodyBones.Head); var hips = B(HumanBodyBones.Hips);
            return $"corpse baked lying: hips y {hips.position.y - body.transform.position.y:0.00}, head y {head.position.y - body.transform.position.y:0.00}";
        }
    }
}
