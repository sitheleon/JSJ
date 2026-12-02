using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// Drives a humanoid (Mixamo) enemy body from EnemyAI / EnemyHealth and keeps the
    /// head/body hitboxes on the animated bones.
    /// Animator parameters: Speed (float), Attack (trigger), Hit (trigger), Dead (bool).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyAnimatorDriver : MonoBehaviour
    {
        public Animator animator;
        public EnemyAI ai;
        public EnemyHealth health;
        public Transform headHitbox, bodyHitbox;
        public ArtAudioCue attackCue, hitCue;
        [Min(0f)] public float speedDamping = .12f;
        [Header("Generic rigs (non-humanoid)")]
        [Tooltip("Bones used for hitbox tracking when the Animator has no humanoid avatar.")]
        public Transform genericHead, genericHips, genericChest;
        [Tooltip("No death clip: freeze the pose and topple the body procedurally.")]
        public bool proceduralDeath;
        [Min(.05f)] public float toppleDuration = .55f;

        [Header("Procedural gait (generic rigs without a walk clip)")]
        [Tooltip("Thigh / shin / upper-arm bones. When set, the legs step in sync with the distance actually travelled, so the body never slides.")]
        public Transform thighL, thighR, shinL, shinR, armL, armR;
        [Range(0f, 60f)] public float thighSwing = 30f;
        [Range(0f, 90f)] public float kneeBend = 55f;
        [Range(0f, 45f)] public float armSwing = 18f;
        [Min(0f)] public float bodyBob = .07f;
        [Tooltip("Speed (m/s) at which the gait reaches full amplitude.")]
        [Min(.1f)] public float fullGaitSpeed = 1.1f;

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int AttackId = Animator.StringToHash("Attack");
        static readonly int HitId = Animator.StringToHash("Hit");
        static readonly int DeadId = Animator.StringToHash("Dead");

        Transform headBone, hipsBone, chestBone;
        bool dead;
        float deathTime;
        Quaternion toppleFrom, toppleTo;
        Vector3 toppleStart;
        float gaitPhase, gaitWeight, strideLength = 1.8f;
        Vector3 bodyRestPosition, lastPosition;
        bool gaitReady;

        public bool IsDead => dead;

        void Awake()
        {
            if (ai == null) ai = GetComponent<EnemyAI>();
            if (health == null) health = GetComponent<EnemyHealth>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            FindBones();
        }

        void FindBones()
        {
            if (animator != null && animator.isHuman && hipsBone == null)
            {
                headBone = animator.GetBoneTransform(HumanBodyBones.Head);
                hipsBone = animator.GetBoneTransform(HumanBodyBones.Hips);
                chestBone = animator.GetBoneTransform(HumanBodyBones.Chest);
                if (chestBone == null) chestBone = animator.GetBoneTransform(HumanBodyBones.Spine);
                animator.applyRootMotion = false;
            }
            else if (hipsBone == null && genericHips != null)
            {
                headBone = genericHead; hipsBone = genericHips; chestBone = genericChest;
            }
        }

        void OnEnable()
        {
            if (ai != null) ai.AttackPerformed += OnAttack;
            if (health != null) { health.HitReceived += OnHit; health.Died += OnDied; }
        }

        void OnDisable()
        {
            if (ai != null) ai.AttackPerformed -= OnAttack;
            if (health != null) { health.HitReceived -= OnHit; health.Died -= OnDied; }
        }

        void Start() => InitGait();

        void InitGait()
        {
            if (gaitReady || animator == null || thighL == null || thighR == null) return;
            bodyRestPosition = animator.transform.localPosition;
            lastPosition = transform.position;
            // Distance per full cycle = two steps; one step ≈ 2 · legLength · sin(swing).
            var foot = shinL != null && shinL.childCount > 0 ? shinL.GetChild(0) : shinL;
            float leg = foot != null ? Vector3.Distance(thighL.position, foot.position) : .9f;
            strideLength = Mathf.Max(.4f, 4f * leg * Mathf.Sin(thighSwing * Mathf.Deg2Rad));
            gaitReady = true;
        }

        void Update()
        {
            if (animator == null || dead) return;
            float speed = ai != null && ai.Agent != null && ai.Agent.enabled ? ai.Agent.velocity.magnitude : 0f;
            animator.SetFloat(SpeedId, speed, speedDamping, Time.deltaTime);
        }

        void LateUpdate()
        {
            if (!dead) ApplyGait();
            if (dead)
            {
                if (proceduralDeath && animator != null)
                {
                    float k = Mathf.Clamp01((Time.time - deathTime) / toppleDuration);
                    float e = k * k * (3f - 2f * k);
                    var body = animator.transform;
                    body.localRotation = Quaternion.Slerp(toppleFrom, toppleTo, e);
                    body.localPosition = toppleStart + Vector3.down * (.15f * e);
                }
                return;
            }
            if (hipsBone == null) FindBones();
            // Hitboxes follow the animated skeleton so headshots land on the visible head.
            if (headHitbox != null && headBone != null) headHitbox.position = headBone.position + Vector3.up * .06f;
            if (bodyHitbox != null && hipsBone != null)
                bodyHitbox.position = chestBone != null ? Vector3.Lerp(hipsBone.position, chestBone.position, .5f) : hipsBone.position;
        }

        /// <summary>Additive leg / arm swing driven by real displacement, applied after the Animator pose.</summary>
        void ApplyGait()
        {
            if (!gaitReady) { InitGait(); if (!gaitReady) return; }
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 delta = transform.position - lastPosition; delta.y = 0f;
            lastPosition = transform.position;
            float travelled = delta.magnitude;
            float speed = travelled / dt;
            gaitWeight = Mathf.MoveTowards(gaitWeight, Mathf.Clamp01(speed / fullGaitSpeed), dt * 4f);
            gaitPhase = Mathf.Repeat(gaitPhase + travelled / strideLength * Mathf.PI * 2f, Mathf.PI * 2f);
            if (gaitWeight < .001f) { animator.transform.localPosition = bodyRestPosition; return; }

            Vector3 axis = transform.right; // positive angle swings the limb backwards
            float s = Mathf.Sin(gaitPhase), c = Mathf.Cos(gaitPhase);
            void Swing(Transform bone, float degrees)
            {
                if (bone != null) bone.rotation = Quaternion.AngleAxis(degrees * gaitWeight, axis) * bone.rotation;
            }
            Swing(thighL, s * thighSwing);
            Swing(thighR, -s * thighSwing);
            // Knee bends while the foot travels forward (lifted), straight while planted.
            Swing(shinL, Mathf.Max(0f, c) * kneeBend);
            Swing(shinR, Mathf.Max(0f, -c) * kneeBend);
            Swing(armL, -s * armSwing);
            Swing(armR, s * armSwing);
            // Lowest at heel strike, highest mid-stance: twice per cycle.
            animator.transform.localPosition = bodyRestPosition + Vector3.up * (Mathf.Abs(s) - .5f) * bodyBob * gaitWeight;
        }

        void OnAttack()
        {
            if (animator != null && !dead) animator.SetTrigger(AttackId);
            attackCue?.Play();
        }

        void OnHit(int damage, HitRegion region, Vector3 point)
        {
            if (animator != null && !dead && health != null && !health.IsDead) animator.SetTrigger(HitId);
            hitCue?.Play();
        }

        void OnDied()
        {
            if (dead) return;
            dead = true;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            if (animator != null)
            {
                animator.SetFloat(SpeedId, 0f);
                animator.SetBool(DeadId, true);
                if (proceduralDeath)
                {
                    // Freeze the current pose and fall backwards (no death clip on this rig).
                    animator.speed = 0f;
                    var body = animator.transform;
                    deathTime = Time.time;
                    toppleFrom = body.localRotation;
                    toppleTo = Quaternion.Euler(-82f, 0f, 0f) * body.localRotation;
                    toppleStart = body.localPosition;
                }
            }
        }
    }
}
