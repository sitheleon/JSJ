using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// Final escape run through the B3 pillar hall, started by the right keypad code at the hall door
    /// (the code is in the last incident note at the bottom of the stair):
    ///  0 s   alarm ("1분 내로 탈출하십시오"), the hall door lifts, the exit shutter at the far end opens and daylight-white
    ///        light pours in; the residents behind the first pillars come straight at the player
    ///  then  the side niches empty in waves — each when its time comes or when the player gets that far up the hall
    ///        (<see cref="HoldWave.atZ"/>); the north niches' barred gates lift for theirs; late ones come from behind
    ///  0 %   the hall floods from the start (floodAt): water rises, everyone in it is faster (water speed) and the residents are empowered
    ///  100 % not out yet: the exit shutter slams down, the light dies — the run is lost (the player dies → retry).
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
        [Range(0f, .9f), Tooltip("When the hall floods, as a fraction of the run (0 = right away).")] public float floodAt = 0f;
        public float gateDelay = 2f, gateTime = 2.6f, gateLift = 3.6f;

        [Header("Cages")]
        public Transform[] gates = new Transform[0];
        [Tooltip("Legacy: all released at once when the gates lift. Ignored when waves are set.")]
        public GameObject[] caged = new GameObject[0];

        [System.Serializable]
        public sealed class HoldWave
        {
            [Range(0f, 1f), Tooltip("When it comes at the latest, as a fraction of the run.")] public float at;
            [Tooltip("Comes earlier once the player is this far up the hall (world z; 0 = time only).")] public float atZ;
            [Tooltip("Lift the barred niche gates for this wave (they stand behind the bars until then).")] public bool opensGates;
            public GameObject[] enemies = new GameObject[0];
            public string line;
        }

        [Header("Escape run")]
        [Tooltip("Shutter in the wall between the stair corridor and the hall; lifts on the code.")] public Transform innerDoor;
        public Collider innerBlocker;
        public UnityEngine.AI.NavMeshObstacle innerObstacle;
        public float innerLift = 3.6f, innerTime = 2.2f;
        public AudioSource innerSource; public AudioClip innerClip;
        [Tooltip("Exit shutter opening time once the code is in.")] [Min(.2f)] public float exitOpenTime = 2.4f;
        [Tooltip("The bright light behind the exit (off until the run starts).")] public Light[] exitLights = new Light[0];
        public GameObject[] exitGlow = new GameObject[0];
        public string announce = "비상 개방  —  1분 내로 탈출하십시오";
        [Min(0f)] public float announceTime = 3.5f, failDelay = 1.6f;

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
        public float floodDepth = .6f, floodTime = 30f;   // slow rise: the water is there from the start, deep enough to speed the residents up only ~15 s in
        [Tooltip("Gushing outlets that start before the level rises.")] public ParticleSystem[] floodSources = new ParticleSystem[0];
        [Min(0f)] public float sourceLead = 3f, startBelow = .12f;
        public AudioSource burstSource; public AudioClip burstClip;
        public float speedMul = 1.15f, damageMul = 1.25f, attackIntervalMul = .85f;
        [Tooltip("Residents in the flood move at most this fast in water (m/s, 0 = no cap). A sprinting player wades at 7 x 0.6 = 4.2 m/s.")]
        [Min(0f)] public float floodWaterSpeedCap = 0f;
        public int extraHealth = 3;

        [Header("Alarm / audio")]
        public Light[] alarmLights = new Light[0];
        public AudioSource alarmSource, gateSource, floodSource;
        public AudioClip alarmClip, gateClip, gateSlamClip, floodClip, roarClip;

        public bool Started { get; private set; }
        public bool Failed { get; private set; }
        public bool Escaped => mission != null && mission.Stage == MissionStage.Complete;
        public bool InnerOpen { get; private set; }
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
            exitBase = new float[exitLights.Length];
            for (int i = 0; i < exitLights.Length; i++) if (exitLights[i] != null) { exitBase[i] = exitLights[i].intensity; exitLights[i].enabled = false; }
            foreach (var g in exitGlow) if (g != null) g.SetActive(false);
        }
        float[] exitBase;
        float exitK;
        bool silenced;

        void OnEnable() { if (mission != null) mission.StageChanged += OnStage; }
        void OnDisable() { if (mission != null) mission.StageChanged -= OnStage; }
        void Start() { if (mission != null) OnStage(mission.Stage); }

        void OnStage(MissionStage stage)
        {
            if (stage == MissionStage.Escape && !Started && door != null && door.RequiresCode)
            {
                mission.SetObjectiveOverride("지하 3층 비상 출입구 — 비밀번호를 입력하십시오.");
                subtitles?.PlayOnce("exit_locked", "출입구는 비밀번호로 잠겨 있을 거야.");
            }
        }

        /// <summary>Called by the keypad on the right code.</summary>
        public void Begin()
        {
            if (Started || door == null) return;
            if (!door.BeginTimedOpen(exitOpenTime, 0f)) return;
            Started = true;
            StartCoroutine(Run());
        }

        Transform PlayerT => mission != null && mission.Player != null ? mission.Player.transform : null;

        IEnumerator Run()
        {
            mission?.SetObjectiveOverride("1분 내로 비상 출입구까지 탈출하십시오!");
            subtitles?.PlayOnce("exit_open", "문이 열렸다... 1분 안에 나가야 해!");
            if (alarmSource != null && alarmClip != null) { alarmSource.clip = alarmClip; alarmSource.loop = true; alarmSource.Play(); }
            foreach (var l in alarmLights) if (l != null) l.enabled = true;
            if (countdownText != null) countdownText.gameObject.SetActive(true);
            foreach (var g in exitGlow) if (g != null) g.SetActive(true);
            for (int i = 0; i < exitLights.Length; i++) if (exitLights[i] != null) exitLights[i].enabled = true;
            StartCoroutine(OpenInner());
            if (UseWaves) StartCoroutine(Waves());
            NewsFootage.Begin(gameObject);   // frames of the run for the news ending

            while (Elapsed < duration * floodAt) { if (Escaped || Failed) yield break; yield return null; }
            yield return Flood();
        }

        IEnumerator OpenInner()
        {
            if (innerDoor == null) { InnerOpen = true; yield break; }
            if (innerSource != null && innerClip != null) innerSource.PlayOneShot(innerClip);
            var start = innerDoor.position;
            for (float t = 0; t < innerTime; t += Time.deltaTime)
            {
                innerDoor.position = start + Vector3.up * (innerLift * Mathf.SmoothStep(0, 1, t / innerTime));
                // passable (and the residents can come through) once it is over head height
                if (!InnerOpen && t / innerTime > .55f) SetInnerPassable();
                yield return null;
            }
            innerDoor.position = start + Vector3.up * innerLift;
            SetInnerPassable();
        }

        void SetInnerPassable()
        {
            InnerOpen = true;
            if (innerBlocker != null) innerBlocker.enabled = false;
            if (innerObstacle != null) innerObstacle.enabled = false;
        }

        /// <summary>Time is up before the player got out: the exit shutter slams down, the light dies, the run is lost.</summary>
        IEnumerator Fail()
        {
            Failed = true;
            if (door != null) door.SlamShut();
            if (gateSource != null && gateSlamClip != null) gateSource.PlayOneShot(gateSlamClip);
            foreach (var l in exitLights) if (l != null) l.enabled = false;
            foreach (var g in exitGlow) if (g != null) g.SetActive(false);
            mission?.SetObjectiveOverride("출입구가 잠겼다 — 탈출 실패");
            var hud = FindAnyObjectByType<CombatHUD>();
            if (hud != null) hud.ShowItemMessage("출입구가 다시 잠겼습니다. 탈출 실패.", false);
            yield return new WaitForSeconds(failDelay);
            if (Escaped) yield break;
            var hp = mission != null ? mission.Player : FindAnyObjectByType<PlayerHealth>();
            if (hp != null && !hp.IsDead) hp.TakeDamage(Mathf.Max(1, hp.CurrentHealth));
        }

        IEnumerator OpenGates()
        {
            if (gateSource != null && gateClip != null) gateSource.PlayOneShot(gateClip);
            // they are already standing there in the dark as the bars start to rise
            if (!UseWaves) foreach (var c in caged) if (!DeadInSave(c)) c.SetActive(true);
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
            for (int i = 0; i < waves.Length; i++)
            {
                while (true)
                {
                    if (Escaped || Failed) yield break;
                    float at = waves[i].at * duration;
                    bool due = Elapsed >= at;
                    var p = PlayerT;
                    bool reached = waves[i].atZ != 0f && p != null && p.position.z >= waves[i].atZ;
                    bool cleared = waves[i].atZ == 0f && Elapsed >= at - maxLead && Time.time - lastReleaseAt >= minWaveGap && AliveReleased <= pullForwardAtAlive;
                    if (due || reached || (i > 0 && cleared)) break;
                    yield return null;
                }
                if (waves[i].opensGates && !GatesOpen) { Release(i, false); StartCoroutine(OpenGates()); }
                else Release(i, true);
            }
            foreach (var e in reserve)
            {
                if (DeadInSave(e) || e.activeSelf) continue;
                while (true)
                {
                    if (Escaped || Failed) yield break;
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
            mission?.SetObjectiveOverride("물이 차오른다 — 1분 내로 비상 출입구로 탈출하십시오!");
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
                ai.Empower(speedMul, damageMul, attackIntervalMul, floodWaterSpeedCap);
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
            if (!Escaped && !Failed) Elapsed += Time.deltaTime;
            if (!Escaped && !Failed && Elapsed >= duration) StartCoroutine(Fail());
            // out: the alarm and the water fall silent (the ending plays over a quiet scene)
            if (Escaped && !silenced) { silenced = true; foreach (var s in new[] { alarmSource, floodSource, burstSource, innerSource }) if (s != null) s.Stop(); }
            // the exit light swells in as the shutter opens, then breathes a little
            exitK = Mathf.MoveTowards(exitK, Failed ? 0f : door != null ? Mathf.Clamp01(door.Progress * 1.4f) : 1f, Time.deltaTime * 1.5f);
            for (int i = 0; i < exitLights.Length; i++) if (exitLights[i] != null) exitLights[i].intensity = exitBase[i] * exitK * (1f + .04f * Mathf.Sin(Time.time * 1.3f + i));
            FloodSurfaceFx();
            if (Flooded && Time.time >= sweepAt) { sweepAt = Time.time + .5f; EmpowerInFlood(); } // late arrivals too
            // red rotating-beacon pulse
            float pulse = .5f + .5f * Mathf.Sin(Time.time * 7f);
            for (int i = 0; i < alarmLights.Length; i++) if (alarmLights[i] != null) alarmLights[i].intensity = alarmBase[i] * pulse;
            if (countdownText != null)
            {
                if (Escaped) countdownText.gameObject.SetActive(false);
                else if (Failed) { countdownText.text = "출입구 잠김"; countdownText.color = new Color(1f, .25f, .2f, .95f); }
                else if (Elapsed < announceTime && !string.IsNullOrEmpty(announce)) { countdownText.text = announce; countdownText.color = new Color(1f, .3f, .22f, (Time.time * 2.5f) % 1f < .6f ? .98f : .55f); }
                else
                {
                    int s = Mathf.CeilToInt(Remaining);
                    countdownText.text = $"탈출 제한시간  {s / 60:00}:{s % 60:00}";
                    bool hurry = Remaining <= 15f;
                    countdownText.color = hurry ? new Color(1f, .3f, .22f) : new Color(1f, .85f, .6f);
                    countdownText.alpha = (hurry || Flooded) && (Time.time * 2f) % 1f < .5f ? .55f : .95f;
                }
            }
        }
    }
}
