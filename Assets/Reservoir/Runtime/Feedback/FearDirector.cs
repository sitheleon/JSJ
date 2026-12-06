using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// 2026-12-05 "존나 무섭게": a director on the player that keeps the dread up between the authored scares.
    /// <list type="bullet">
    /// <item>Fear (0..1) from the nearest awake residents: the flashlight starts to stutter, heartbeat and breathing come up,
    /// the bodycam HR climbs and the stress grade creeps in, the recording glitches.</item>
    /// <item>Haunts in the quiet stretches (no resident near, nothing hunting), one every 35–70 s, never the same twice in a row:
    /// footsteps walking up behind you (they stop the moment you turn), a breath right behind your head,
    /// the flashlight dying with something standing in front of you when it stutters back,
    /// a figure standing in the dark at the edge of your view that is gone when you look at it,
    /// a far-off scream or bang somewhere in the building.</item>
    /// </list>
    /// Built by Editor/FearPass.cs (menu Reservoir/Feedback/Apply Fear Pass).
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(140)]   // after PlayerFlashlight (130): owns the beam's intensity
    public sealed class FearDirector : MonoBehaviour
    {
        public enum Haunt { Footsteps, Breath, TorchDeath, Apparition, Distant }

        /// <summary>Current fear of the player in the level (0 when there is none).</summary>
        public static float Fear { get; private set; }

        public PlayerHealth health;
        public PlayerFlashlight flashlight;
        public BodycamCamera bodycam;
        public BodycamOverlay overlay;
        public Camera view;
        [Tooltip("Inactive copy of a resident with only its body left (no AI, colliders or audio).")] public GameObject phantom;
        public AudioSource source;
        public AudioClip[] steps, breaths, growls, distant, stings;

        [Header("Fear from residents")]
        [Min(1f)] public float fearRange = 14f;
        [Min(.5f)] public float fearClose = 3f;
        [Range(0f, 1f)] public float flickerFrom = .3f;

        [Header("Haunts")]
        public bool haunts = true;
        public Vector2 hauntGap = new Vector2(35f, 70f);
        [Min(0f)] public float firstHauntAfter = 45f;
        [Min(1f)] public float quietRadius = 16f;

        public int HauntsPlayed { get; private set; }
        public Haunt LastHaunt { get; private set; }
        public bool Busy => running != null;

        readonly List<EnemyAI> residents = new List<EnemyAI>();
        float nextPoll, fearTarget, nextHaunt, nextGlitch, torchOverride = -1f, flickerPhase;
        Coroutine running;
        Haunt? previous;
        static readonly int SpeedId = Animator.StringToHash("Speed");

        Vector3 Eye => view != null ? view.transform.position : transform.position + Vector3.up * 1.6f;
        Vector3 Forward { get { var f = view != null ? view.transform.forward : transform.forward; return f; } }
        Light Beam => flashlight != null && flashlight.Owned ? flashlight.torch : null;

        void Awake()
        {
            if (health == null) health = GetComponent<PlayerHealth>();
            if (flashlight == null) flashlight = GetComponent<PlayerFlashlight>();
            if (bodycam == null) bodycam = GetComponent<BodycamCamera>();
            if (view == null) { var fp = GetComponent<ReservoirFirstPersonController>(); view = fp != null ? fp.PlayerCamera : GetComponentInChildren<Camera>(); }
            if (overlay == null) overlay = FindAnyObjectByType<BodycamOverlay>();
            if (phantom != null) phantom.SetActive(false);
        }

        void Start()
        {
            residents.AddRange(FindObjectsByType<EnemyAI>(FindObjectsInactive.Include));
            nextHaunt = Time.time + firstHauntAfter;
        }

        void OnDisable() { Fear = 0f; if (phantom != null) phantom.SetActive(false); }

        void Update()
        {
            bool dead = health != null && health.IsDead;
            if (Time.timeScale <= 0f) return;
            if (dead) { Fear = Mathf.MoveTowards(Fear, 0f, Time.deltaTime); StopHaunt(); return; }

            float nearest = 999f; bool hunted = false;
            if (Time.time >= nextPoll)
            {
                nextPoll = Time.time + .15f;
                fearTarget = 0f;
                for (int i = residents.Count - 1; i >= 0; i--)
                {
                    var e = residents[i];
                    if (e == null) { residents.RemoveAt(i); continue; }
                    if (!e.gameObject.activeInHierarchy || e.State == EnemyState.Dead) continue;
                    float d = Vector3.Distance(transform.position, e.transform.position);
                    if (Mathf.Abs(e.transform.position.y - transform.position.y) > 4f) continue;   // another floor
                    nearest = Mathf.Min(nearest, d);
                    if (e.IsHunting && d < fearRange * 1.6f) hunted = true;
                    float k = Mathf.InverseLerp(fearRange, fearClose, d);
                    fearTarget = Mathf.Max(fearTarget, k * (e.IsHunting ? 1f : .7f));
                }
                if (hunted) fearTarget = Mathf.Max(fearTarget, .45f);
                QuietCheck(nearest, hunted);
            }
            Fear = Mathf.MoveTowards(Fear, fearTarget, Time.deltaTime * (fearTarget > Fear ? .9f : .12f));

            // the recording cracks up when it is close
            if (overlay != null && Fear > .55f && Time.unscaledTime > nextGlitch)
            {
                overlay.Glitch(Random.Range(.06f, .16f));
                nextGlitch = Time.unscaledTime + Mathf.Lerp(3.5f, .7f, Fear) * Random.Range(.6f, 1.4f);
            }
        }

        void LateUpdate()
        {
            var beam = Beam;
            if (beam == null) return;
            float k = 1f;
            if (torchOverride >= 0f) k = torchOverride;
            else if (Fear > flickerFrom)
            {
                // brown-out stutter that gets worse the closer it is
                float f = Mathf.InverseLerp(flickerFrom, 1f, Fear);
                flickerPhase += Time.deltaTime * Mathf.Lerp(6f, 24f, f);
                float n = Mathf.PerlinNoise(flickerPhase, 4.2f);
                float cut = Mathf.Lerp(.22f, .5f, f);
                k = n < cut ? Mathf.Lerp(.55f, .02f, f) * (n / cut) : Mathf.Lerp(1f, .8f, f * n);
            }
            beam.intensity = flashlight.intensity * k;
        }

        // ------------------------------------------------------------------ haunts

        void QuietCheck(float nearest, bool hunted)
        {
            if (!haunts || running != null) return;
            if (hunted || nearest < quietRadius || Fear > .15f) { nextHaunt = Mathf.Max(nextHaunt, Time.time + 12f); return; }
            if (Time.time < nextHaunt) return;
            nextHaunt = Time.time + Random.Range(hauntGap.x, hauntGap.y);
            var pick = new List<Haunt> { Haunt.Footsteps, Haunt.Breath, Haunt.Distant };
            if (Beam != null && Beam.enabled) pick.Add(Haunt.TorchDeath);
            if (phantom != null) { pick.Add(Haunt.Apparition); pick.Add(Haunt.Apparition); }
            if (previous.HasValue && pick.Count > 1) pick.RemoveAll(h => h == previous.Value);
            Play(pick[Random.Range(0, pick.Count)]);
        }

        /// <summary>Plays one haunt now (probes; also the director itself).</summary>
        public bool Play(Haunt haunt)
        {
            if (running != null) return false;
            IEnumerator r = null;
            switch (haunt)
            {
                case Haunt.Footsteps: r = Footsteps(); break;
                case Haunt.Breath: r = Breath(); break;
                case Haunt.TorchDeath: r = TorchDeath(); break;
                case Haunt.Apparition: r = Apparition(); break;
                case Haunt.Distant: r = Distant(); break;
            }
            previous = LastHaunt = haunt; HauntsPlayed++;
            running = StartCoroutine(Wrap(r));
            return true;
        }

        IEnumerator Wrap(IEnumerator r) { yield return r; running = null; torchOverride = -1f; }

        void StopHaunt()
        {
            if (running == null) return;
            StopCoroutine(running); running = null; torchOverride = -1f;
            if (phantom != null) phantom.SetActive(false);
            if (source != null) source.Stop();
        }

        void Say(AudioClip[] set, Vector3 at, float vol, float pitch = 1f)
        {
            if (source == null || set == null || set.Length == 0) return;
            var c = set[Random.Range(0, set.Length)];
            if (c == null) return;
            source.transform.position = at;
            source.pitch = pitch;
            source.PlayOneShot(c, vol * GameSettings.Sfx);
        }

        bool Blocked(Vector3 from, Vector3 to) => Physics.Linecast(from, to, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        /// <summary>A point <paramref name="dist"/> m from the player in a flat direction, pulled in before any wall.</summary>
        Vector3 Toward(Vector3 dir, float dist)
        {
            dir.y = 0f; dir.Normalize();
            var from = Eye - Vector3.up * .3f;
            if (Physics.SphereCast(from, .25f, dir, out var hit, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                dist = Mathf.Max(.6f, hit.distance - .3f);
            return from + dir * dist;
        }

        float Facing(Vector3 point) { var d = point - Eye; d.y = 0f; var f = Forward; f.y = 0f; return Vector3.Dot(f.normalized, d.normalized); }

        // something walks up behind you, and stops the moment you turn round
        IEnumerator Footsteps()
        {
            var back = -Forward; back.y = 0f;
            back = Quaternion.Euler(0f, Random.Range(-25f, 25f), 0f) * back;
            float dist = 7f;
            int n = Random.Range(5, 8);
            for (int i = 0; i < n; i++)
            {
                var at = Toward(back, dist) - Vector3.up * 1.1f;
                if (Facing(at) > .2f) yield break;                       // you turned: nothing, just silence
                Say(steps, at, Mathf.Lerp(.55f, 1f, i / (float)n), Random.Range(.78f, .9f));
                dist = Mathf.Max(1.8f, dist - 1f);
                yield return new WaitForSeconds(Random.Range(.5f, .62f) * Mathf.Lerp(1f, .85f, i / (float)n));
            }
            // it stopped right there. a breath, if you still have not turned
            yield return new WaitForSeconds(.7f);
            var close = Toward(back, 1.4f);
            if (Facing(close) < .2f) Say(breaths, close, .9f, .85f);
            if (bodycam != null) bodycam.Kick(Vector3.zero, new Vector3(-.6f, 0f, .4f));
        }

        IEnumerator Breath()
        {
            var side = Quaternion.Euler(0f, Random.value < .5f ? 140f : -140f, 0f) * Forward;
            var at = Toward(side, .9f) + Vector3.up * .25f;
            Say(breaths != null && breaths.Length > 0 ? breaths : growls, at, .85f, Random.Range(.8f, .92f));
            for (float t = 0; t < 3.5f; t += Time.deltaTime)
            {
                if (Facing(at) > .4f) { if (source != null) source.Stop(); break; }
                yield return null;
            }
        }

        IEnumerator Distant()
        {
            var dir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
            var at = Eye + dir * Random.Range(18f, 30f);
            Say(distant, at, 1f, Random.Range(.85f, 1f));
            yield return new WaitForSeconds(2.5f);
        }

        // the bulb dies; when it stutters back there is something standing right in front of you
        IEnumerator TorchDeath()
        {
            var beam = Beam;
            if (beam == null) yield break;
            for (int f = 0; f < 8; f++) { torchOverride = f % 2 == 0 ? Random.Range(.02f, .25f) : Random.Range(.5f, .95f); yield return new WaitForSeconds(Random.Range(.05f, .15f)); }
            torchOverride = 0f;
            yield return new WaitForSeconds(Random.Range(1.4f, 2.2f));
            Vector3 at = Vector3.zero; bool figure = false;
            if (phantom != null)
            {
                var spot = Toward(Forward, Random.Range(3.2f, 4.5f));
                figure = Ground(spot, out at) && Vector3.Distance(Flat(at), Flat(Eye)) > 2.2f && !Blocked(Eye, at + Vector3.up * 1.5f);
                if (figure) Show(at, 0f);
            }
            Say(growls, figure ? at + Vector3.up * 1.6f : Eye + Forward, .7f, .8f);
            yield return new WaitForSeconds(.9f);
            // stutter back: it is in the first two flashes, then gone
            for (int f = 0; f < 6; f++)
            {
                torchOverride = f % 2 == 0 ? Random.Range(.6f, 1f) : .02f;
                if (f == 2 && figure)
                {
                    phantom.SetActive(false);
                    Say(stings, Eye + Forward * .5f, .9f);
                    if (bodycam != null) bodycam.Kick(new Vector3(0f, -.02f, -.05f), new Vector3(-5f, Random.Range(-3f, 3f), Random.Range(-4f, 4f)));
                    if (overlay != null) overlay.Glitch(.25f);
                }
                yield return new WaitForSeconds(f < 2 ? .16f : Random.Range(.05f, .12f));
            }
            if (phantom != null) phantom.SetActive(false);
            torchOverride = -1f;
        }

        // it stands in the dark at the edge of your view; look at it and it is gone
        IEnumerator Apparition()
        {
            if (phantom == null || view == null) yield break;
            Vector3 at = Vector3.zero; bool found = false;
            for (int attempt = 0; attempt < 30 && !found; attempt++)
            {
                float yaw = (Random.value < .5f ? -1f : 1f) * Random.Range(attempt < 15 ? 20f : 6f, 40f);   // the edge of view first, then further in
                var dir = Quaternion.Euler(0f, yaw, 0f) * Forward;
                float dist = Random.Range(8f, 17f);
                var spot = Toward(dir, dist);
                if (Vector3.Distance(Flat(spot), Flat(Eye)) < 5.5f || !Ground(spot, out at)) continue;
                var vp = view.WorldToViewportPoint(at + Vector3.up * 1.5f);
                if (vp.z <= 0f || vp.x < .06f || vp.x > .94f) continue;
                found = !Blocked(Eye, at + Vector3.up * 1.5f) && !Blocked(Eye, at + Vector3.up * .5f);
            }
            if (!found) { HauntsPlayed--; nextHaunt = Time.time + 8f; yield break; }
            Show(at, 0f);
            var head = at + Vector3.up * 1.55f;
            float shown = Time.time, looked = 0f;
            while (Time.time - shown < 9f)
            {
                Face(Eye - at);
                var vp = view.WorldToViewportPoint(head);
                bool centred = vp.z > 0f && Mathf.Abs(vp.x - .5f) < .14f && Mathf.Abs(vp.y - .5f) < .3f;
                if (centred) looked += Time.deltaTime;
                if (looked > .25f || Vector3.Distance(Flat(Eye), Flat(at)) < 5f) break;
                yield return null;
            }
            bool seen = looked > .25f;
            if (seen)
            {
                // a frame of it, then nothing — the camera loses signal for an instant
                if (overlay != null) overlay.Glitch(.2f);
                Say(stings, head, .45f, .75f);
                yield return new WaitForSeconds(.06f);
            }
            phantom.SetActive(false);
            if (seen) { yield return new WaitForSeconds(1.2f); Say(growls, at + Vector3.up, .5f, .78f); }
        }

        void Show(Vector3 at, float speed)
        {
            phantom.transform.position = at;
            Face(Eye - at);
            phantom.SetActive(true);
            var an = phantom.GetComponentInChildren<Animator>();
            if (an != null) { an.SetFloat(SpeedId, speed); an.speed = .35f; }   // barely breathing
        }

        void Face(Vector3 dir) { dir.y = 0f; if (dir.sqrMagnitude > .001f) phantom.transform.rotation = Quaternion.LookRotation(dir); }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        bool Ground(Vector3 p, out Vector3 at)
        {
            at = p;
            if (!Physics.Raycast(p + Vector3.up * .5f, Vector3.down, out var hit, 3.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            if (Mathf.Abs(hit.point.y - (transform.position.y)) > 1.2f) return false;
            at = hit.point;
            return !Physics.CheckCapsule(at + Vector3.up * .45f, at + Vector3.up * 1.7f, .28f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }
    }
}
