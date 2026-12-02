using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// Final hold-out at the B3 emergency exit, started by the right keypad code:
    ///  0 s   alarm, the exit shutter starts grinding open (takes <see cref="duration"/>)
    ///  ~2 s  the barred gates of the side niches lift and the first residents come out; the rest follow in waves
    ///        through the whole hold-out (sooner when the player has cleared the last one)
    ///  50 %  the hall floods: water rises, everyone in it is faster (water speed) and the residents are empowered
    ///  100 % the shutter is open — run.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ExitSequence : MonoBehaviour
    {
        [Header("Links")]
        public MissionManager mission;
        public EscapeDoor door;
        public StorySubtitles subtitles;
        public TMP_Text countdownText;

        [Header("Timing")]
        [Min(5f)] public float duration = 60f;
        [Range(.1f, .9f)] public float floodAt = .5f;
        public float gateDelay = 2f, gateTime = 2.6f, gateLift = 3.6f;

        [Header("Cages")]
        public Transform[] gates = new Transform[0];
        [Tooltip("Legacy: all released at once when the gates lift. Ignored when waves are set.")]
        public GameObject[] caged = new GameObject[0];

        [System.Serializable]
        public sealed class HoldWave
        {
            [Range(0f, 1f), Tooltip("When it comes, as a fraction of the hold-out.")] public float at;
            public GameObject[] enemies = new GameObject[0];
            public string line;
        }

        [Header("Waves (spread over the hold-out)")]
        [Tooltip("Wave 0 steps out when the gates lift; the rest follow on schedule, or sooner once the player has cleared the field.")]
        public HoldWave[] waves = new HoldWave[0];
        [Min(1f)] public float minWaveGap = 4.5f;
        [Tooltip("Pull the next wave forward when this few released residents are still up.")] public int pullForwardAtAlive = 1;
        [Tooltip("Don't pop a resident in where the player is looking; wait up to this long for them to look away.")] public float hideWait = 2.5f;
        [Tooltip("A wave pulled forward still comes at most this many seconds before its time.")] public float maxLead = 5f;
        [Tooltip("After the last wave: one at a time, whenever nothing is left standing.")] public GameObject[] reserve = new GameObject[0];

        [Header("Flood")]
        public Transform floodSurface;
        public BoxCollider floodZone;
        public float floodDepth = .6f, floodTime = 12f;
        [Tooltip("Gushing outlets that start before the level rises.")] public ParticleSystem[] floodSources = new ParticleSystem[0];
        [Min(0f)] public float sourceLead = 3f, startBelow = .12f;
        public AudioSource burstSource; public AudioClip burstClip;
        public float speedMul = 1.3f, damageMul = 1.5f, attackIntervalMul = .7f;
        public int extraHealth = 3;

        [Header("Alarm / audio")]
        public Light[] alarmLights = new Light[0];
        public AudioSource alarmSource, gateSource, floodSource;
        public AudioClip alarmClip, gateClip, gateSlamClip, floodClip, roarClip;

        public bool Started { get; private set; }
        public bool GatesOpen { get; private set; }
        public bool Flooded { get; private set; }
        public float Elapsed { get; private set; }
        public float Remaining => Started ? Mathf.Max(0f, duration - Elapsed) : duration;

        public int WavesReleased { get; private set; }
        public int WaveCount => waves != null ? waves.Length : 0;
        public int ReserveReleased { get; private set; }
        public int AliveReleased { get { int n = 0; foreach (var e in released) if (e != null && e.isActiveAndEnabled && e.State != EnemyState.Dead) n++; return n; } }

        readonly HashSet<EnemyAI> empowered = new HashSet<EnemyAI>();
        readonly List<EnemyAI> released = new List<EnemyAI>();
        float[] alarmBase;
        float lastReleaseAt;

        bool UseWaves => waves != null && waves.Length > 0;

        void Awake()
        {
            foreach (var c in caged) if (c != null) c.SetActive(false);
            if (waves != null) foreach (var w in waves) if (w?.enemies != null) foreach (var e in w.enemies) if (e != null) e.SetActive(false);
            foreach (var e in reserve) if (e != null) e.SetActive(false);
            if (floodZone != null) floodZone.enabled = false;
            if (floodSurface != null) floodSurface.gameObject.SetActive(false);
            foreach (var s in floodSources) if (s != null) { s.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); s.gameObject.SetActive(false); }
            alarmBase = new float[alarmLights.Length];
            for (int i = 0; i < alarmLights.Length; i++) if (alarmLights[i] != null) { alarmBase[i] = alarmLights[i].intensity; alarmLights[i].enabled = false; }
            if (countdownText != null) countdownText.gameObject.SetActive(false);
        }

        void OnEnable() { if (mission != null) mission.StageChanged += OnStage; }
        void OnDisable() { if (mission != null) mission.StageChanged -= OnStage; }
        void Start() { if (mission != null) OnStage(mission.Stage); }

        void OnStage(MissionStage stage)
        {
            if (stage == MissionStage.Escape && !Started && door != null && door.RequiresCode)
            {
                mission.SetObjectiveOverride("비상 출입구 잠금을 해제하십시오.");
                subtitles?.PlayOnce("exit_locked", "출입구는 비밀번호로 잠겨 있을 거야... 기둥에 적힌 숫자들이 떠오른다.");
            }
        }

        /// <summary>Called by the keypad on the right code.</summary>
        public void Begin()
        {
            if (Started || door == null) return;
            if (!door.BeginTimedOpen(duration)) return;
            Started = true;
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            mission?.SetObjectiveOverride("출입구가 열릴 때까지 버티십시오.");
            subtitles?.PlayOnce("exit_open", "열린다... 근데 너무 느려. 버텨야 해!");
            if (alarmSource != null && alarmClip != null) { alarmSource.clip = alarmClip; alarmSource.loop = true; alarmSource.Play(); }
            foreach (var l in alarmLights) if (l != null) l.enabled = true;
            if (countdownText != null) countdownText.gameObject.SetActive(true);

            yield return new WaitForSeconds(gateDelay);
            yield return OpenGates();
            subtitles?.PlayOnce("exit_cages", "양쪽 철창이... 안에 놈들이 있었어!");
            if (UseWaves) StartCoroutine(Waves());

            while (Elapsed < duration * floodAt) yield return null;
            yield return Flood();

            while (door != null && !door.IsOpen) yield return null;
            mission?.SetObjectiveOverride("비상 출입구로 탈출하십시오!");
            subtitles?.PlayOnce("exit_go", "열렸다! 지금이야, 나가!");
        }

        IEnumerator OpenGates()
        {
            if (gateSource != null && gateClip != null) gateSource.PlayOneShot(gateClip);
            // they are already standing there in the dark as the bars start to rise
            if (UseWaves) Release(0, false);
            else foreach (var c in caged) if (!DeadInSave(c)) c.SetActive(true);
            var start = new Vector3[gates.Length];
            for (int i = 0; i < gates.Length; i++) if (gates[i] != null) start[i] = gates[i].position;
            for (float t = 0; t < gateTime; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / gateTime);
                for (int i = 0; i < gates.Length; i++) if (gates[i] != null) gates[i].position = start[i] + Vector3.up * (gateLift * k);
                yield return null;
            }
            for (int i = 0; i < gates.Length; i++)
                if (gates[i] != null)
                {
                    gates[i].position = start[i] + Vector3.up * gateLift;
                    foreach (var c in gates[i].GetComponentsInChildren<Collider>()) c.enabled = false;
                    foreach (var o in gates[i].GetComponentsInChildren<UnityEngine.AI.NavMeshObstacle>()) o.enabled = false;
                }
            if (gateSource != null && gateSlamClip != null) gateSource.PlayOneShot(gateSlamClip);
            GatesOpen = true;
            if (UseWaves) { foreach (var ai in released) if (ai != null && ai.isActiveAndEnabled) ai.Hunt(); }
            else foreach (var c in caged)
                if (c != null && c.activeInHierarchy && c.TryGetComponent(out EnemyAI ai)) ai.Alert(Time.time);
        }

        static bool DeadInSave(GameObject g)
        {
            var session = FinalSession.Instance;
            return g == null || (session != null && g.TryGetComponent(out StableSaveId sid) && session.IsEnemyDead(sid.Id));
        }

        /// <summary>
        /// The rest of the hold-out: each wave comes at its time, or earlier once the player has dealt with the last
        /// one (never closer than <see cref="minWaveGap"/>, never more than <see cref="maxLead"/> ahead of schedule).
        /// After the last wave the reserve steps out one at a time whenever the field is clear, so a quick player is
        /// never left standing around before the shutter is up.
        /// </summary>
        IEnumerator Waves()
        {
            for (int i = 1; i < waves.Length; i++)
            {
                while (true)
                {
                    if (door != null && door.IsOpen) yield break;
                    float at = waves[i].at * duration;
                    bool due = Elapsed >= at;
                    bool cleared = Elapsed >= at - maxLead && Time.time - lastReleaseAt >= minWaveGap && AliveReleased <= pullForwardAtAlive;
                    if (due || cleared) break;
                    yield return null;
                }
                Release(i, true);
            }
            foreach (var e in reserve)
            {
                if (DeadInSave(e) || e.activeSelf) continue;
                while (true)
                {
                    if (door != null && door.IsOpen) yield break;
                    if (Time.time - lastReleaseAt >= minWaveGap && AliveReleased == 0) break;
                    yield return null;
                }
                lastReleaseAt = Time.time; ReserveReleased++;
                StartCoroutine(StepOut(e));
            }
        }

        void Release(int index, bool hunt)
        {
            var w = waves[index];
            WavesReleased = Mathf.Max(WavesReleased, index + 1);
            lastReleaseAt = Time.time;
            if (index > 0 && !string.IsNullOrEmpty(w.line)) subtitles?.PlayOnce("exit_wave_" + index, w.line);
            bool any = false;
            foreach (var e in w.enemies)
            {
                if (DeadInSave(e) || e.activeSelf) continue;
                if (hunt) StartCoroutine(StepOut(e)); else Activate(e, false);
                any = true;
            }
            if (any && index > 0 && gateSource != null && roarClip != null) gateSource.PlayOneShot(roarClip, .55f);
        }

        IEnumerator StepOut(GameObject e)
        {
            // never pop into existence in plain sight: wait (briefly) for the player to look away
            for (float t = 0; t < hideWait && InView(e.transform.position); t += .2f) yield return new WaitForSeconds(.2f);
            Activate(e, true);
        }

        void Activate(GameObject e, bool hunt)
        {
            e.SetActive(true);
            if (!e.TryGetComponent(out EnemyAI ai)) return;
            if (!released.Contains(ai)) released.Add(ai);
            if (hunt) StartCoroutine(HuntSoon(ai));
        }

        IEnumerator HuntSoon(EnemyAI ai)
        {
            // the agent snaps onto the NavMesh in Start; keep nudging until the chase is on
            for (int k = 0; k < 10 && ai != null && ai.State == EnemyState.Idle; k++) { yield return null; if (ai != null && ai.isActiveAndEnabled) ai.Hunt(); }
            if (ai != null && Flooded) sweepAt = 0f;
        }

        static bool InView(Vector3 at)
        {
            var cam = Camera.main; if (cam == null) return false;
            var head = at + Vector3.up * 1.2f;
            var vp = cam.WorldToViewportPoint(head);
            if (vp.z <= 0 || vp.z > 30f || vp.x < -.05f || vp.x > 1.05f || vp.y < -.05f || vp.y > 1.05f) return false;
            return !Physics.Linecast(cam.transform.position, head, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        IEnumerator Flood()
        {
            mission?.SetObjectiveOverride("물이 차오른다 — 출입구가 열릴 때까지 버티십시오.");
            subtitles?.PlayOnce("exit_flood", "물이 차오른다... 놈들이 더 빨라졌어!");
            if (floodSource != null && floodClip != null) { floodSource.clip = floodClip; floodSource.loop = true; floodSource.volume = 0f; floodSource.Play(); }
            if (roarClip != null && gateSource != null) gateSource.PlayOneShot(roarClip);
            // The water has to come from somewhere: the outlets burst first, then the level creeps up from below the floor
            // (the slab hides the surface until it is really there, so nothing pops into existence).
            foreach (var s in floodSources) if (s != null) { s.gameObject.SetActive(true); s.Play(true); }
            if (burstSource != null && burstClip != null) burstSource.PlayOneShot(burstClip);
            for (float t = 0; t < sourceLead; t += Time.deltaTime)
            {
                if (floodSource != null) floodSource.volume = Mathf.Lerp(0f, .45f, t / Mathf.Max(.01f, sourceLead));
                yield return null;
            }
            Vector3 low = floodSurface != null ? floodSurface.position : Vector3.zero;
            Vector3 start = low + Vector3.down * startBelow;
            if (floodSurface != null) { floodSurface.position = start; floodSurface.gameObject.SetActive(true); }
            for (float t = 0; t < floodTime; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / floodTime);
                float height = Mathf.Lerp(-startBelow, floodDepth, k);
                if (floodSurface != null) floodSurface.position = low + Vector3.up * height;
                if (floodSource != null) floodSource.volume = Mathf.Lerp(.45f, .9f, k);
                if (!Flooded && height > .12f)
                {
                    Flooded = true;
                    if (floodZone != null) floodZone.enabled = true;   // WaterZone: water speed for enemies, wading + thirst for the player
                    EmpowerInFlood();
                }
                yield return null;
            }
            if (floodSurface != null) floodSurface.position = low + Vector3.up * floodDepth;
            floodFull = true;
            // the outlets keep running, a little calmer
            foreach (var s in floodSources) if (s != null) { var em = s.emission; em.rateOverTimeMultiplier *= .6f; }
        }

        void EmpowerInFlood()
        {
            if (floodZone == null) return;
            var b = floodZone.bounds; b.Expand(new Vector3(0f, 4f, 0f));
            foreach (var ai in FindObjectsByType<EnemyAI>())
            {
                if (ai == null || empowered.Contains(ai) || ai.State == EnemyState.Dead || !b.Contains(ai.transform.position)) continue;
                empowered.Add(ai);
                ai.Empower(speedMul, damageMul, attackIntervalMul);
                if (ai.TryGetComponent(out EnemyHealth h)) h.Empower(extraHealth);
                ai.Alert(Time.time);
            }
        }

        static readonly int AgitationId = Shader.PropertyToID("_WaterAgitation");
        float sweepAt, rippleAt, agitation; int rippleNext; bool floodFull;
        void OnDestroy() => Shader.SetGlobalFloat(AgitationId, 0f);

        /// <summary>The gushing outlets churn the rising water: rings where each jet lands, and a choppier surface overall.</summary>
        void FloodSurfaceFx()
        {
            bool rising = floodSurface != null && floodSurface.gameObject.activeInHierarchy;
            float target = !rising ? 0f : floodFull ? .45f : 1f;
            agitation = Mathf.MoveTowards(agitation, target, Time.deltaTime * .25f);
            Shader.SetGlobalFloat(AgitationId, agitation);
            if (!rising || floodSources.Length == 0 || Time.time < rippleAt) return;
            rippleAt = Time.time + .16f;
            var s = floodSources[rippleNext++ % floodSources.Length];
            if (s == null || !s.isPlaying) return;
            // where the jet meets the water: ballistic drop from the outlet
            float level = floodSurface.position.y + floodSurface.lossyScale.y * .5f;
            var v = s.transform.forward * 3.1f; float h = s.transform.position.y - level;
            if (h <= 0f) return;
            float t = (v.y + Mathf.Sqrt(v.y * v.y + 2f * 9.81f * h)) / 9.81f;
            var hit = s.transform.position + new Vector3(v.x, 0, v.z) * t; hit.y = level;
            hit += new Vector3(Random.Range(-.2f, .2f), 0, Random.Range(-.2f, .2f));
            WaterRipples.Emit(hit, Random.Range(.9f, 1.4f));
        }

        void Update()
        {
            if (!Started) return;
            Elapsed += Time.deltaTime;
            FloodSurfaceFx();
            if (Flooded && Time.time >= sweepAt) { sweepAt = Time.time + .5f; EmpowerInFlood(); } // late arrivals too
            // red rotating-beacon pulse
            float pulse = .5f + .5f * Mathf.Sin(Time.time * 7f);
            for (int i = 0; i < alarmLights.Length; i++) if (alarmLights[i] != null) alarmLights[i].intensity = alarmBase[i] * (door != null && door.IsOpen ? .6f : pulse);
            if (countdownText != null)
            {
                if (door != null && door.IsOpen) { countdownText.text = "EXIT OPEN"; countdownText.color = new Color(.5f, 1f, .6f, .95f); }
                else
                {
                    int s = Mathf.CeilToInt(Remaining);
                    countdownText.text = $"EXIT UNLOCK  {s / 60:00}:{s % 60:00}";
                    countdownText.alpha = Flooded && (Time.time * 2f) % 1f < .5f ? .55f : .95f;
                }
            }
        }
    }
}
