using UnityEngine;
using UnityEngine.AI;

namespace Reservoir
{
    // append only: Lured = walking to / lingering at a thrown chemlight
    public enum EnemyState { Idle, Chase, Attack, Dead, Lured }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(NavMeshAgent), typeof(EnemyHealth))]
    public sealed class EnemyAI : MonoBehaviour
    {
        [SerializeField] private NavMeshAgent agent;
        [SerializeField] private EnemyHealth health;
        [SerializeField] private Transform player;
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField, Min(.1f)] private float detectionRange = 12f;
        [SerializeField, Min(.2f)] private float loseRange = 18f;
        [SerializeField, Min(.2f)] private float attackRange = 1.6f;
        [SerializeField, Min(0f)] private float attackDamage = 10f;
        [SerializeField, Min(.1f)] private float attackInterval = 1.2f;
        [SerializeField, Min(.1f)] private float landSpeed = 1.5f;
        [SerializeField, Min(.1f)] private float waterSpeed = 4f;
        [SerializeField, Min(.1f)] private float forgetTargetAfter = 3f;
        [SerializeField, Min(.1f)] private float repathInterval = .2f;
        [SerializeField, Min(0f), Tooltip("Seconds before the dead enemy is removed; 0 keeps the corpse.")] private float deathCleanupDelay = 1f;
        [SerializeField] private LayerMask lineOfSightMask = Physics.DefaultRaycastLayers;
        [Header("Lunge")]
        [SerializeField, Min(0f), Tooltip("Chasing with the player in sight and closer than this: it rushes the last metres (0 = off).")] private float lungeRange = 5.5f;
        [SerializeField, Min(1f)] private float lungeSpeedMul = 1.55f;
        [Header("Chemlight lure")]
        [SerializeField, Min(0f), Tooltip("Idle enemies within this range of a landed chemlight (in sight of it, or within lureHearRange) walk to it.")] private float lureRange = 14f;
        [SerializeField, Min(0f), Tooltip("Within this range the stick draws the enemy even without line of sight (it heard it land).")] private float lureHearRange = 6f;
        [SerializeField, Min(0f), Tooltip("A chasing enemy only turns to a chemlight once it has not seen the player for this long.")] private float lureAfterLostSight = 1f;
        private static readonly RaycastHit[] losHits = new RaycastHit[16];
        private static readonly System.Collections.Generic.List<EnemyAI> live = new System.Collections.Generic.List<EnemyAI>();

        private Vector3 homePosition;
        private Quaternion homeRotation;
        private EnemyState state;
        private float nextSenseAt;
        private float nextAttackAt;
        private float nextRepathAt;
        private float lastSeenAt;
        private int waterZoneCount;
        private bool returningHome;
        private bool deathScheduled;
        private bool hunter;
        private ThrownChemlight lure, lastLure;
        private Vector3 lurePoint;
        private float nextLingerAt;

        public event System.Action AttackPerformed;
        public EnemyState State => state;
        public NavMeshAgent Agent => agent;
        public Transform Player => player;
        public float LandSpeed => landSpeed;
        public float WaterSpeed => waterSpeed;
        public float CurrentSpeed => agent != null ? agent.speed : 0f;
        public float DetectionRange => detectionRange;
        public float AttackRange => attackRange;
        public bool IsInWater => waterZoneCount > 0;
        /// <summary>Rushing the player over the last metres of a chase.</summary>
        public bool Lunging { get; private set; }
        public float LastSeenAt => lastSeenAt;
        public bool IsHunting => state == EnemyState.Chase || state == EnemyState.Attack;
        public bool Empowered { get; private set; }
        public float AttackDamage => attackDamage;
        /// <summary>The chemlight this enemy is drawn to (null unless <see cref="EnemyState.Lured"/>).</summary>
        public ThrownChemlight Lure => state == EnemyState.Lured ? lure : null;
        public float LureRange => lureRange;

        /// <summary>Exit hold-out, flood phase: hits harder, attacks faster, moves faster (on land and in water). Once.</summary>
        /// <param name="maxWaterSpeed">When &gt; 0, the water speed after the multiplier is capped here (so a wading player can still outrun them).</param>
        public void Empower(float speedMul, float damageMul, float attackIntervalMul, float maxWaterSpeed = 0f)
        {
            if (Empowered || state == EnemyState.Dead) return;
            Empowered = true;
            landSpeed *= speedMul; waterSpeed *= speedMul;
            if (maxWaterSpeed > 0f) waterSpeed = Mathf.Min(waterSpeed, maxWaterSpeed);
            attackDamage *= damageMul; attackInterval *= attackIntervalMul;
            detectionRange = Mathf.Max(detectionRange, 40f); loseRange = Mathf.Max(loseRange, 60f);
            if (agent != null && agent.enabled) { agent.speed = waterZoneCount > 0 ? waterSpeed : landSpeed; agent.acceleration *= speedMul; }
        }

        /// <summary>Hold-out wave: knows where the player is and never gives up the chase.</summary>
        public void Hunt()
        {
            hunter = true;   // hold-out waves are never distracted by chemlights
            detectionRange = Mathf.Max(detectionRange, 80f); loseRange = Mathf.Max(loseRange, 150f);
            forgetTargetAfter = Mathf.Max(forgetTargetAfter, 600f);
            Alert(Time.time);
        }

        /// <summary>Shared sighting from a pack member: start or keep chasing the player.</summary>
        public void Alert(float seenAt)
        {
            if (state == EnemyState.Dead || health == null || health.IsDead || player == null ||
                playerHealth == null || playerHealth.IsDead || agent == null || !agent.enabled || !agent.isOnNavMesh)
                return;
            // Beyond lose range the chase would end immediately; don't flip-flop.
            if ((player.position - transform.position).sqrMagnitude > loseRange * loseRange) return;
            if (seenAt > lastSeenAt) lastSeenAt = seenAt;
            if (state != EnemyState.Idle && state != EnemyState.Lured) return;
            returningHome = false;
            agent.isStopped = false;
            ChangeState(EnemyState.Chase);
            SetPlayerDestination(true);
        }

        /// <summary>Offers every live enemy a landed chemlight (called by the stick while its lure lasts).</summary>
        public static int OfferLure(ThrownChemlight stick)
        {
            int n = 0;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var e = live[i];
                if (e == null) { live.RemoveAt(i); continue; }
                if (e.TryLure(stick)) n++;
            }
            return n;
        }

        /// <summary>
        /// Walks to the chemlight and lingers there until its lure runs out, unless the player is seen first.
        /// Idle enemies take it; a chasing enemy only once it has lost sight of the player; hold-out hunters never.
        /// A stick already followed once (or the one being followed) is ignored.
        /// </summary>
        public bool TryLure(ThrownChemlight stick)
        {
            if (stick == null || !stick.Luring || hunter || !isActiveAndEnabled || state == EnemyState.Dead || health == null || health.IsDead
                || agent == null || !agent.enabled || !agent.isOnNavMesh) return false;
            if (stick == lastLure) return false;
            if (state == EnemyState.Attack) return false;
            if (state == EnemyState.Chase && Time.time - lastSeenAt < lureAfterLostSight) return false;

            Vector3 at = stick.transform.position;
            float d = Vector3.Distance(transform.position, at);
            if (d > lureRange) return false;
            if (d > lureHearRange && !CanSee(at + Vector3.up * .15f, stick.transform)) return false;
            if (!NavMesh.SamplePosition(at, out NavMeshHit hit, 2f, NavMesh.AllAreas)) return false;
            var path = new NavMeshPath();
            if (!agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete) return false;

            lure = lastLure = stick;
            lurePoint = hit.position;
            returningHome = false;
            agent.isStopped = false;
            nextLingerAt = 0f;
            ChangeState(EnemyState.Lured);
            SetDestination(lurePoint);
            return true;
        }

        private void Awake()
        {
            if (agent == null) agent = GetComponent<NavMeshAgent>();
            if (health == null) health = GetComponent<EnemyHealth>();
            if (playerHealth == null) playerHealth = FindAnyObjectByType<PlayerHealth>();
            if (player == null && playerHealth != null) player = playerHealth.transform;
            if (playerHealth == null && player != null) playerHealth = player.GetComponent<PlayerHealth>();

            homePosition = transform.position;
            homeRotation = transform.rotation;
            state = EnemyState.Idle;
            if (agent != null)
            {
                agent.speed = landSpeed;
                agent.stoppingDistance = attackRange;
                agent.autoBraking = true;
                agent.updateRotation = true;
                agent.acceleration = 10f;
            }
            if (health != null) health.Died += OnDeath;
        }

        private void Start()
        {
            if (agent == null || agent.isOnNavMesh) return;
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                agent.Warp(hit.position);
            if (!agent.isOnNavMesh)
                Debug.LogWarning($"[{name}] has no nearby NavMesh; agent movement is disabled.", this);
        }

        private void Update()
        {
            if (state == EnemyState.Dead || health == null || health.IsDead || agent == null ||
                !agent.enabled || !agent.isOnNavMesh) return;

            if (Time.time >= nextSenseAt)
            {
                nextSenseAt = Time.time + .15f;
                SensePlayer();
            }

            if (state == EnemyState.Chase) UpdateChase();
            else if (state == EnemyState.Attack) UpdateAttack();
            else if (state == EnemyState.Lured) UpdateLured();
            else UpdateReturnHome();
        }

        private void SensePlayer()
        {
            bool canSee = player != null && playerHealth != null && !playerHealth.IsDead
                && (player.position - transform.position).sqrMagnitude <= detectionRange * detectionRange
                && HasLineOfSight();

            if (canSee)
            {
                lastSeenAt = Time.time;
                returningHome = false;
                if (state == EnemyState.Lured) { lure = null; agent.isStopped = false; ChangeState(EnemyState.Chase); SetPlayerDestination(true); }
                else if (state == EnemyState.Idle) ChangeState(EnemyState.Chase);
            }
        }

        private bool HasLineOfSight() => player != null && CanSee(player.position + Vector3.up * 1.25f, player);

        /// <summary>Clear ray from the eyes to <paramref name="destination"/>: nothing but <paramref name="target"/> (or this enemy) in between.</summary>
        private bool CanSee(Vector3 destination, Transform target)
        {
            Vector3 origin = transform.position + Vector3.up * 1.05f;
            Vector3 delta = destination - origin;
            // Nearest hit that is not part of this enemy (its own limb hitboxes must not block its view).
            int count = Physics.RaycastNonAlloc(origin, delta.normalized, losHits, delta.magnitude,
                lineOfSightMask, QueryTriggerInteraction.Ignore);
            Transform first = null; float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var t = losHits[i].transform;
                if (t == null || t.IsChildOf(transform) || losHits[i].distance >= nearest) continue;
                nearest = losHits[i].distance; first = t;
            }
            return first == null || first == target || first.IsChildOf(target);
        }

        private void UpdateLured()
        {
            // the lure ran out (or the stick is gone): go home
            if (lure == null || !lure.Luring)
            {
                lure = null;
                returningHome = true;
                agent.isStopped = false;
                SetDestination(homePosition);
                ChangeState(EnemyState.Idle);
                return;
            }
            // the stick rolled or was kicked: follow it
            if ((lure.transform.position - lurePoint).sqrMagnitude > 1f
                && NavMesh.SamplePosition(lure.transform.position, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            {
                lurePoint = hit.position;
                nextLingerAt = 0f;
                SetDestination(lurePoint);
            }
            agent.isStopped = false;
            if (agent.pathPending) return;
            float near = Mathf.Max(attackRange, 1.2f) + .4f;
            if ((transform.position - lurePoint).sqrMagnitude > near * near) return;
            // at the light: shuffle around it, now and then
            if (Time.time < nextLingerAt) return;
            nextLingerAt = Time.time + Random.Range(2.2f, 4f);
            Vector2 r = Random.insideUnitCircle.normalized * Random.Range(.8f, 1.6f);
            if (NavMesh.SamplePosition(lurePoint + new Vector3(r.x, 0f, r.y), out NavMeshHit around, 1f, NavMesh.AllAreas))
                SetDestination(around.position);
        }

        private void UpdateChase()
        {
            float distance = Vector3.Distance(transform.position, player.position);
            if (distance > loseRange || Time.time - lastSeenAt > forgetTargetAfter)
            {
                returningHome = true;
                agent.isStopped = false;
                SetDestination(homePosition);
                ChangeState(EnemyState.Idle);
                return;
            }

            // A wall blocks close-range attacks. Resume chasing and attack only with a clear ray.
            if (distance <= attackRange && HasLineOfSight())
            {
                agent.isStopped = true;
                if (agent.hasPath) agent.ResetPath();
                nextAttackAt = Time.time;
                ChangeState(EnemyState.Attack);
                return;
            }

            bool lunge = lungeRange > 0f && distance < lungeRange && Time.time - lastSeenAt < .3f;
            if (lunge != Lunging) { Lunging = lunge; agent.speed = (waterZoneCount > 0 ? waterSpeed : landSpeed) * (lunge ? lungeSpeedMul : 1f); }

            agent.isStopped = false;
            SetPlayerDestination();
        }

        private void UpdateAttack()
        {
            if (player == null || playerHealth == null || playerHealth.IsDead)
            {
                returningHome = true;
                agent.isStopped = false;
                ChangeState(EnemyState.Idle);
                return;
            }

            float distance = Vector3.Distance(transform.position, player.position);
            if (distance > attackRange * 1.18f || !HasLineOfSight())
            {
                ChangeState(EnemyState.Chase);
                agent.isStopped = false;
                SetPlayerDestination(true);
                return;
            }

            Vector3 direction = player.position - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > .01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(direction), agent.angularSpeed * Time.deltaTime);

            if (Time.time >= nextAttackAt)
            {
                nextAttackAt = Time.time + attackInterval;
                if (playerHealth.TakeDamage(Mathf.RoundToInt(attackDamage))) AttackPerformed?.Invoke();
            }
        }

        private void UpdateReturnHome()
        {
            if (player != null && playerHealth != null && !playerHealth.IsDead
                && (player.position - transform.position).sqrMagnitude <= detectionRange * detectionRange
                && HasLineOfSight())
            {
                lastSeenAt = Time.time;
                returningHome = false;
                ChangeState(EnemyState.Chase);
                SetPlayerDestination(true);
                return;
            }

            if (!returningHome) return;
            agent.isStopped = false;
            if (agent.pathPending || agent.remainingDistance > Mathf.Max(.15f, agent.stoppingDistance)) return;
            agent.isStopped = true;
            if (agent.hasPath) agent.ResetPath();
            returningHome = false;
            transform.rotation = homeRotation;
        }

        private void SetPlayerDestination(bool force = false)
        {
            if (player == null || agent.isStopped) return;
            if (!force && Time.time < nextRepathAt
                && (agent.destination - player.position).sqrMagnitude < .35f * .35f) return;
            SetDestination(player.position);
        }

        private void SetDestination(Vector3 destination)
        {
            nextRepathAt = Time.time + repathInterval;
            if (agent.isOnNavMesh) agent.SetDestination(destination);
        }

        private void ChangeState(EnemyState next)
        {
            if (state == next) return;
            if (Lunging && next != EnemyState.Chase) { Lunging = false; if (agent != null && agent.enabled) agent.speed = waterZoneCount > 0 ? waterSpeed : landSpeed; }
            state = next;
            Debug.Log($"[{name}] State: {state}", this);
        }

        public void SetWaterOccupancy(WaterZone zone, bool inside)
        {
            if (zone == null || state == EnemyState.Dead) return;
            waterZoneCount = Mathf.Max(0, waterZoneCount + (inside ? 1 : -1));
            if (agent != null && agent.enabled) agent.speed = (waterZoneCount > 0 ? waterSpeed : landSpeed) * (Lunging ? lungeSpeedMul : 1f);
        }

        private void OnDeath()
        {
            if (deathScheduled) return;
            deathScheduled = true;
            returningHome = false;
            lure = null;
            ChangeState(EnemyState.Dead);
            if (agent != null && agent.enabled)
            {
                if (agent.isOnNavMesh)
                {
                    agent.isStopped = true;
                    if (agent.hasPath) agent.ResetPath();
                }
                agent.enabled = false;
            }
            if (deathCleanupDelay > 0f) Destroy(gameObject, deathCleanupDelay); // 0 = keep the corpse (ragdoll)
        }

        private void OnEnable() { if(health!=null){health.Died-=OnDeath;health.Died+=OnDeath;} if (!live.Contains(this)) live.Add(this); }
        private void OnDisable()
        {
            if (health != null) health.Died -= OnDeath;
            live.Remove(this);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, detectionRange);
            Gizmos.color = new Color(1f, .2f, .15f);
            Gizmos.DrawWireSphere(transform.position, attackRange);
        }
    }
}

