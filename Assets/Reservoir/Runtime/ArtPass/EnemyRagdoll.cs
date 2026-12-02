using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// Physical death for a resident: at the moment of death the animator stops, eleven bones get capsules, rigidbodies and
    /// character joints built from the current pose, the killing shot pushes the struck body part, and the corpse collapses
    /// under gravity against the level. Once it has settled it is frozen in place (kinematic, colliders off) and stays.
    /// Built at death only, so the living enemy keeps its animation and hitboxes untouched.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyRagdoll : MonoBehaviour
    {
        public EnemyHealth health;
        public Animator animator;
        [Header("Bones")]
        public Transform pelvis, chest, head;
        public Transform upperArmL, forearmL, upperArmR, forearmR;
        public Transform thighL, shinL, thighR, shinR;

        [Header("Feel")]
        public float totalMass = 70f;
        [Tooltip("Impulse (N·s) given by the killing shot.")] public float shotImpulse = 55f;
        [Tooltip("Head shots pitch the head back harder.")] public float headShotMultiplier = 1.6f;
        public float settleTime = 5f;
        [Header("Sound")]
        [Tooltip("Played when the falling body hits the ground (first impact louder).")] public AudioSource impactSource;
        public AudioClip[] bodyFall;

        readonly List<Rigidbody> bodies = new List<Rigidbody>();
        readonly List<Collider> colliders = new List<Collider>();
        Vector3 lastHitPoint; HitRegion lastRegion; bool hitKnown;

        public bool Active { get; private set; }
        public bool Settled { get; private set; }
        public int Impacts { get; private set; }
        public IReadOnlyList<Rigidbody> Bodies => bodies;

        void OnEnable() { if (health != null) { health.HitReceived += OnHit; health.Died += OnDied; } }
        void OnDisable() { if (health != null) { health.HitReceived -= OnHit; health.Died -= OnDied; } }

        void OnHit(int damage, HitRegion region, Vector3 point) { lastHitPoint = point; lastRegion = region; hitKnown = true; }
        void OnDied() { if (!Active && isActiveAndEnabled) StartCoroutine(Collapse()); }

        IEnumerator Collapse()
        {
            Active = true;
            // Let the other death handlers (AI, animator driver) run first: they switch off the living colliders.
            yield return new WaitForFixedUpdate();
            if (animator != null) animator.enabled = false;
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;

            float m = totalMass;
            var rbPelvis = Part(pelvis, null, spine: true, radius: .17f, mass: m * .2f, twist: 0, swing1: 0, swing2: 0);
            var rbChest = Part(chest, rbPelvis, true, .19f, m * .2f, 20, 30, 25, head);
            Part(head, rbChest, true, .13f, m * .07f, 25, 35, 30);
            var rbArmL = Part(upperArmL, rbChest, false, .07f, m * .03f, 30, 70, 45);
            Part(forearmL, rbArmL, false, .06f, m * .025f, 15, 75, 10);
            var rbArmR = Part(upperArmR, rbChest, false, .07f, m * .03f, 30, 70, 45);
            Part(forearmR, rbArmR, false, .06f, m * .025f, 15, 75, 10);
            var rbThighL = Part(thighL, rbPelvis, false, .1f, m * .1f, 20, 55, 30);
            Part(shinL, rbThighL, false, .08f, m * .06f, 10, 70, 8);
            var rbThighR = Part(thighR, rbPelvis, false, .1f, m * .1f, 20, 55, 30);
            Part(shinR, rbThighR, false, .08f, m * .06f, 10, 70, 8);

            // Never shove the player around.
            var player = FindAnyObjectByType<PlayerHealth>();
            var cc = player != null ? player.GetComponent<CharacterController>() : null;
            if (cc != null) foreach (var c in colliders) Physics.IgnoreCollision(c, cc, true);
            for (int i = 0; i < colliders.Count; i++) for (int j = i + 1; j < colliders.Count; j++) Physics.IgnoreCollision(colliders[i], colliders[j], AdjacentOrSame(colliders[i], colliders[j]));

            // The killing shot: push the struck part along the line of fire, slightly up; a small knee buckle on every death.
            var cam = Camera.main;
            Vector3 from = cam != null ? cam.transform.position : transform.position - transform.forward;
            Vector3 at = hitKnown ? lastHitPoint : (chest != null ? chest.position : transform.position + Vector3.up);
            Vector3 dir = (at - from); dir.y = 0; dir = dir.sqrMagnitude > .001f ? dir.normalized : -transform.forward;
            Rigidbody struck = Nearest(at);
            if (struck != null)
            {
                float k = lastRegion == HitRegion.Head ? headShotMultiplier : 1f;
                struck.AddForceAtPosition((dir + Vector3.up * .15f) * shotImpulse * k, at, ForceMode.Impulse);
            }
            foreach (var shin in new[] { shinL, shinR }) if (shin != null && shin.TryGetComponent<Rigidbody>(out var s)) s.AddForce(-dir * 6f, ForceMode.Impulse);

            // Settle, then freeze where it lies.
            float t = 0; int calm = 0, impacts = 0; float prevVy = 0;
            var hips = pelvis != null ? pelvis.GetComponent<Rigidbody>() : null;
            while (t < settleTime)
            {
                yield return new WaitForFixedUpdate();
                t += Time.fixedDeltaTime;
                if (hips != null && impactSource != null && bodyFall != null && bodyFall.Length > 0 && impacts < 2)
                {
                    float vy = hips.linearVelocity.y;
                    if (prevVy < -1.1f && vy > prevVy * .35f)
                    {
                        impactSource.transform.position = hips.position;
                        impactSource.pitch = Random.Range(.9f, 1.05f);
                        impactSource.PlayOneShot(bodyFall[Random.Range(0, bodyFall.Length)], Mathf.Clamp01(-prevVy / 4f) * (impacts == 0 ? 1f : .5f));
                        impacts++; Impacts = impacts;
                    }
                    prevVy = vy;
                }
                bool moving = false; foreach (var b in bodies) if (b != null && b.linearVelocity.sqrMagnitude > .01f) { moving = true; break; }
                calm = moving ? 0 : calm + 1;
                if (t > 1.2f && calm > 25) break;
            }
            foreach (var b in bodies) if (b != null) { b.isKinematic = true; b.detectCollisions = false; }
            foreach (var c in colliders) if (c != null) c.enabled = false;
            Settled = true;
        }

        bool AdjacentOrSame(Collider a, Collider b)
        {
            var ra = a.attachedRigidbody; var rb = b.attachedRigidbody;
            if (ra == null || rb == null) return false;
            var ja = ra.GetComponent<Joint>(); var jb = rb.GetComponent<Joint>();
            return (ja != null && ja.connectedBody == rb) || (jb != null && jb.connectedBody == ra);
        }

        Rigidbody Nearest(Vector3 p)
        {
            Rigidbody best = null; float d = float.MaxValue;
            foreach (var b in bodies) { if (b == null) continue; float x = (b.worldCenterOfMass - p).sqrMagnitude; if (x < d) { d = x; best = b; } }
            return best;
        }

        /// <summary>Capsule along the bone towards its first child (or `towards`), rigidbody, and a character joint to the parent body.</summary>
        Rigidbody Part(Transform bone, Rigidbody parent, bool spine, float radius, float mass, float twist, float swing1, float swing2, Transform towards = null)
        {
            if (bone == null) return parent;
            var end = towards != null ? towards : bone.childCount > 0 ? bone.GetChild(0) : null;
            float scale = Mathf.Max(1e-5f, bone.lossyScale.x);
            Vector3 local = end != null ? bone.InverseTransformPoint(end.position) : bone.InverseTransformDirection(Vector3.up) * (radius * 2f / scale);
            if (local.magnitude < radius * .8f / scale && bone.parent != null)
            {
                // Bone with no useful child (head → jaw): extend along parent→bone.
                var d = bone.position - bone.parent.position; if (d.sqrMagnitude < 1e-6f) d = Vector3.up;
                local = bone.InverseTransformDirection(d.normalized) * (radius * 1.6f / scale);
            }
            int axis = Mathf.Abs(local.x) > Mathf.Abs(local.y) ? (Mathf.Abs(local.x) > Mathf.Abs(local.z) ? 0 : 2) : (Mathf.Abs(local.y) > Mathf.Abs(local.z) ? 1 : 2);
            float length = local.magnitude;

            var col = bone.gameObject.AddComponent<CapsuleCollider>();
            col.direction = axis; col.center = local * .5f;
            col.radius = radius / scale; col.height = Mathf.Max(length, col.radius * 2f);
            colliders.Add(col);

            var rb = bone.gameObject.AddComponent<Rigidbody>();
            rb.mass = Mathf.Max(.5f, mass); rb.linearDamping = .05f; rb.angularDamping = 1.2f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.solverIterations = 12;
            bodies.Add(rb);

            if (parent != null)
            {
                var j = bone.gameObject.AddComponent<CharacterJoint>();
                j.connectedBody = parent;
                j.axis = local.sqrMagnitude > 1e-6f ? local.normalized : Vector3.up;
                j.swingAxis = Vector3.Cross(j.axis, Mathf.Abs(Vector3.Dot(j.axis, Vector3.forward)) > .9f ? Vector3.up : Vector3.forward).normalized;
                j.lowTwistLimit = new SoftJointLimit { limit = -twist };
                j.highTwistLimit = new SoftJointLimit { limit = twist };
                j.swing1Limit = new SoftJointLimit { limit = swing1 };
                j.swing2Limit = new SoftJointLimit { limit = swing2 };
                j.enableProjection = true; j.projectionDistance = .05f / scale; j.projectionAngle = 15f;
                j.enablePreprocessing = false;
            }
            return rb;
        }
    }
}
