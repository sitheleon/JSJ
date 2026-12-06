using System.Collections;
using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// Incident 2: the flashlight hangs on the wall, lit — the one safe-looking spot. The moment the player takes it
    /// (the light is theirs, the relief beat), something bursts out from beside them. With <see cref="enemies"/> set, the
    /// real residents waiting behind the wall come out of the doorway next to the torch and hunt the player (they are held
    /// back until then). Without them, a phantom appears off to one side, sprints in and vanishes with a shriek.
    /// One shot, remembered with the subtitle ids so a loaded game does not replay it.
    /// </summary>
    public sealed class TorchAmbush : MonoBehaviour
    {
        public string id = "torch_ambush";
        public FlashlightPickup pickup;
        public GameObject phantom;
        public AudioSource source;
        public AudioClip warn, sting, payoff;
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("Seconds of calm after taking the flashlight.")] public float reliefDelay = 1.1f;
        [Tooltip("How far beside the player it appears (m).")] public float spawnDistance = 3.6f;
        [Tooltip("Run speed (m/s).")] public float runSpeed = 5.5f;
        [Tooltip("It stands there this long, facing the player, before it comes.")] public float standTime = .35f;
        [Tooltip("After the relief beat, up to this long waiting for the player to turn from the wall (so it appears in view).")] public float maxWaitForTurn = 2.5f;
        [Tooltip("Lights within this radius stutter while it runs.")] public float lightRadius = 10f;

        [Header("Doorway beside the torch (optional)")]
        [Tooltip("Hidden waiting spot behind the wall.")] public Transform emergeFrom;
        [Tooltip("Point in the doorway it comes out through.")] public Transform emergeVia;
        [Tooltip("It comes once the doorway is within this angle of the view (or maxWaitForTurn runs out).")] public float doorViewAngle = 45f;

        [Header("Residents (optional)")]
        [Tooltip("Real enemies kept out of the level until the torch is taken; they come out instead of the phantom.")] public EnemyAI[] enemies = new EnemyAI[0];
        [Tooltip("Seconds between each resident coming out.")] public float followDelay = .7f;

        public bool Fired { get; private set; }
        public bool Released { get; private set; }
        public bool FromDoor { get; private set; }
        public Vector3 SpawnPoint { get; private set; }
        public float SpawnAngle { get; private set; }

        static readonly int SpeedId = Animator.StringToHash("Speed");
        Light[] lights; float[] baseIntensity;

        void Awake()
        {
            if (phantom != null) phantom.SetActive(false);
            if (enemies != null) foreach (var e in enemies) if (e != null) e.gameObject.SetActive(false);
        }
        void OnEnable() { if (pickup != null) pickup.Consumed += OnTaken; }
        void OnDisable() { if (pickup != null) pickup.Consumed -= OnTaken; }

        void OnTaken()
        {
            var subs = FindAnyObjectByType<StorySubtitles>();
            if (Fired || (subs != null && subs.HasSpoken("scare_" + id))) return;
            Fired = true;
            subs?.MarkSpoken("scare_" + id);
            StartCoroutine(Run());
        }

        /// <summary>Runs the scare now (tests / previews).</summary>
        public void Preview() { Fired = true; StartCoroutine(Run()); }

        IEnumerator Run()
        {
            var player = FindAnyObjectByType<ReservoirFirstPersonController>();
            if (player == null || phantom == null) yield break;
            var view = player.PlayerCamera != null ? player.PlayerCamera : Camera.main;
            CollectLights();

            yield return new WaitForSeconds(reliefDelay);

            Vector3 spawn; float angle;
            float waitUntil = Time.time + maxWaitForTurn;
            bool fromDoor = emergeFrom != null && emergeVia != null && UseDoor(player);
            if (fromDoor)
            {
                // Hidden behind the wall beside the torch: wait (briefly) until the doorway is in view, then it bursts out of it.
                while (Time.time < waitUntil && DoorAngle(player, view) > doorViewAngle) yield return null;
                spawn = emergeFrom.position; angle = DoorAngle(player, view);
            }
            else
            {
                // No doorway: just off the edge of the view on whichever side has room.
                while (!PickSpawn(player, view, out spawn, out angle) || (angle > 62f && Time.time < waitUntil)) yield return null;
            }
            SpawnPoint = spawn; SpawnAngle = angle; FromDoor = fromDoor;
            if (LivingEnemies() > 0) { yield return ReleaseEnemies(player, view, spawn, fromDoor); yield break; }

            Play(warn, (fromDoor ? emergeVia.position : spawn) + Vector3.up * .3f, .8f);
            yield return new WaitForSeconds(.18f);
            phantom.transform.position = spawn;
            SetSpeed(fromDoor ? 6f : 0f);
            phantom.SetActive(true);
            Play(sting, (fromDoor ? emergeVia.position : spawn) + Vector3.up * 1.4f, 1f);
            var pos = spawn;
            if (fromDoor)
            {
                // out through the doorway first, then straight at the player
                var via = emergeVia.position; via.y = spawn.y;
                while ((via - pos).magnitude > .05f)
                {
                    var step = via - pos; Face(step);
                    pos += step.normalized * Mathf.Min(step.magnitude, runSpeed * 1.2f * Time.deltaTime);
                    phantom.transform.position = pos;
                    yield return null;
                }
                // a beat in the doorway, staring
                SetSpeed(0f);
                for (float s = 0f; s < standTime; s += Time.deltaTime) { Face(player.transform.position - pos); yield return null; }
            }
            else
            {
                for (float s = 0f; s < standTime; s += Time.deltaTime) { Face(player.transform.position - spawn); yield return null; }
            }
            SetSpeed(6f);

            float start = Time.time;
            while (Time.time - start < 2.5f)
            {
                var target = player.transform.position;
                var to = target - pos; to.y = 0f;
                if (to.magnitude < 1.25f) break;
                pos += to.normalized * Mathf.Min(to.magnitude, runSpeed * Time.deltaTime);
                pos.y = spawn.y;
                phantom.transform.position = pos;
                Face(to);
                SetLights(Mathf.PerlinNoise(Time.time * 24f, 3.1f) > .45f ? .85f : .08f);
                yield return null;
            }

            Play(payoff, view.transform.position + view.transform.forward * .7f, 1f);
            var cam = player.GetComponent<BodycamCamera>();
            if (cam != null) cam.Kick(new Vector3(0f, -.03f, -.07f), new Vector3(-7f, Random.Range(-5f, 5f), Random.Range(-6f, 6f)));
            yield return new WaitForSeconds(.08f);
            phantom.SetActive(false);
            SetSpeed(0f);
            for (int f = 0; f < 6; f++) { SetLights(f % 2 == 0 ? .1f : .7f); yield return new WaitForSeconds(Random.Range(.05f, .12f)); }
            SetLights(1f);
        }

        int LivingEnemies()
        {
            if (enemies == null) return 0;
            var session = FinalSession.Instance; int n = 0;
            foreach (var e in enemies)
            {
                if (e == null) continue;
                var sid = e.GetComponent<StableSaveId>();
                if (session != null && sid != null && session.IsEnemyDead(sid.Id)) continue;
                n++;
            }
            return n;
        }

        /// <summary>The real residents come out (through the doorway when possible) and hunt the player.</summary>
        IEnumerator ReleaseEnemies(ReservoirFirstPersonController player, Camera view, Vector3 spawn, bool fromDoor)
        {
            var at = fromDoor ? emergeVia.position : spawn;
            Play(warn, at + Vector3.up * .3f, .8f);
            yield return new WaitForSeconds(.18f);
            Play(sting, at + Vector3.up * 1.4f, 1f);
            Play(payoff, at + Vector3.up * 1.5f, .75f);
            StartCoroutine(Stutter(1.1f));
            var cam = player.GetComponent<BodycamCamera>();
            if (cam != null) cam.Kick(new Vector3(0f, -.015f, -.03f), new Vector3(-3f, Random.Range(-2f, 2f), Random.Range(-2.5f, 2.5f)));
            var side = Vector3.Cross(Vector3.up, (player.transform.position - spawn).normalized);
            int i = 0;
            foreach (var e in enemies)
            {
                if (e == null) continue;
                var sid = e.GetComponent<StableSaveId>(); var session = FinalSession.Instance;
                if (session != null && sid != null && session.IsEnemyDead(sid.Id)) continue;
                if (i > 0) yield return new WaitForSeconds(followDelay);
                Wake(e.gameObject, spawn - (player.transform.position - spawn).normalized * (.9f * i) + side * (i % 2 == 0 ? 0f : .5f));
                i++;
            }
            Released = true;
        }

        void Wake(GameObject e, Vector3 at)
        {
            if (at != Vector3.zero) e.transform.position = at;
            e.SetActive(true);
            var gsm = GameStateManager.Instance;
            if (e.TryGetComponent(out EnemyAI ai))
            {
                if (gsm != null && !gsm.mainMenu) ai.enabled = gsm.State == ReservoirGameState.Playing;
                StartCoroutine(AlertSoon(ai));
            }
        }

        IEnumerator AlertSoon(EnemyAI ai) { yield return null; yield return null; if (ai != null) ai.Alert(Time.time); }   // after EnemyAI.Start puts the agent on the NavMesh

        IEnumerator Stutter(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime) { SetLights(Mathf.PerlinNoise(Time.time * 24f, 3.1f) > .45f ? .85f : .08f); yield return null; }
            for (int f = 0; f < 6; f++) { SetLights(f % 2 == 0 ? .1f : .7f); yield return new WaitForSeconds(Random.Range(.05f, .12f)); }
            SetLights(1f);
        }

        void Update()
        {
            // Loaded after the scare: the residents it let out are simply back in the level (living ones), once the player is near.
            if (Released || Fired || enemies == null || enemies.Length == 0) return;
            var subs = FindAnyObjectByType<StorySubtitles>();
            if (subs == null || !subs.HasSpoken("scare_" + id)) return;
            var p = FindAnyObjectByType<ReservoirFirstPersonController>();
            if (p == null || Vector3.Distance(p.transform.position, transform.position) > 14f) return;
            Fired = Released = true;
            var session = FinalSession.Instance;
            foreach (var e in enemies)
            {
                if (e == null) continue;
                var sid = e.GetComponent<StableSaveId>();
                if (session != null && sid != null && session.IsEnemyDead(sid.Id)) continue;
                Wake(e.gameObject, Vector3.zero);
            }
        }

        /// <summary>The doorway route only makes sense while the player is still on the torch side of it.</summary>
        bool UseDoor(ReservoirFirstPersonController player)
        {
            var p = player.transform.position; p.y = 0f;
            var via = emergeVia.position; via.y = 0f; var from = emergeFrom.position; from.y = 0f;
            float toVia = Vector3.Distance(p, via);
            return toVia > 1.3f && toVia < 9f && Vector3.Distance(p, from) > Vector3.Distance(p, via);
        }

        float DoorAngle(ReservoirFirstPersonController player, Camera view)
        {
            Vector3 f = view.transform.forward, d = emergeVia.position - player.transform.position; f.y = d.y = 0f;
            return Vector3.Angle(f, d);
        }

        /// <summary>
        /// Side spot with the most free room (capped at spawnDistance, at least 1.6 m), preferring angles near the edge of the view.
        /// Always yields a point (behind the player as a last resort, then returns true).
        /// </summary>
        bool PickSpawn(ReservoirFirstPersonController player, Camera view, out Vector3 spawn, out float angle)
        {
            Vector3 fwd = view.transform.forward; fwd.y = 0f; fwd.Normalize();
            Vector3 feet = player.transform.position;
            spawn = feet - fwd * 2f; angle = 180f; float best = -1f;
            for (float a = 48f; a <= 132f; a += 12f)
                foreach (float sign in new[] { 1f, -1f })
                {
                    var dir = Quaternion.Euler(0f, a * sign, 0f) * fwd;
                    float free = Physics.SphereCast(feet + Vector3.up, .35f, dir, out var h, spawnDistance + .45f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                        ? h.distance - .45f : spawnDistance;
                    if (free < 1.6f) continue;
                    float score = Mathf.Min(free, spawnDistance) - (a - 48f) * .012f + Random.value * .05f;
                    if (score > best) { best = score; spawn = feet + dir * Mathf.Min(free, spawnDistance); angle = a; }
                }
            return true;
        }

        void Play(AudioClip clip, Vector3 at, float vol)
        {
            if (source == null || clip == null) return;
            source.transform.position = at;
            source.PlayOneShot(clip, vol * volume * GameSettings.Sfx);
        }

        void Face(Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude > .001f) phantom.transform.rotation = Quaternion.LookRotation(dir);
        }

        void SetSpeed(float s)
        {
            var an = phantom.GetComponentInChildren<Animator>();
            if (an != null) { an.SetFloat(SpeedId, s); an.speed = s > 2f ? 1.6f : 1f; }
        }

        void CollectLights()
        {
            var found = new System.Collections.Generic.List<Light>();
            foreach (var l in FindObjectsByType<Light>())
                if (l.type != LightType.Directional && l.GetComponentInParent<ReservoirFirstPersonController>() == null
                    && Vector3.Distance(l.transform.position, transform.position) <= lightRadius) found.Add(l);
            lights = found.ToArray();
            baseIntensity = new float[lights.Length];
            for (int i = 0; i < lights.Length; i++) baseIntensity[i] = lights[i].intensity;
        }

        void SetLights(float k)
        {
            if (lights == null) return;
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] == null) continue;
                var fl = lights[i].GetComponent<LightFlicker>();
                if (fl != null && fl.enabled) fl.Override = k >= .99f ? -1f : k;
                else lights[i].intensity = baseIntensity[i] * k;
            }
        }
    }
}
