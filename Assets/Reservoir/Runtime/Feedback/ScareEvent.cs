using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// Scares that need the player's gaze, body or flashlight (the trigger-volume kind lives in <see cref="JumpScare"/>):
    /// <list type="bullet">
    /// <item>Peek — once the player is in the trigger a figure stands at the far end; the moment it is looked at it steps out of sight.</item>
    /// <item>Charge — the lights die and a figure sprints at the player through the strobe, gone with a shriek a stride away.</item>
    /// <item>TorchDeath — the flashlight stutters out, something breathes right behind the player's head, then the light comes back on nothing.</item>
    /// </list>
    /// One shot; remembered with the subtitles so a loaded game does not replay it.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class ScareEvent : MonoBehaviour
    {
        public enum Kind { Peek, Charge, TorchDeath }

        public string id;
        public Kind kind;
        public AudioSource source;
        public AudioClip sting, payoff;
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("Lights that black out. Empty: every light within lightRadius at start.")] public Light[] lights = new Light[0];
        [Min(0f)] public float lightRadius = 12f;
        public bool killLights = true;

        [Header("Figure (Peek / Charge)")]
        public GameObject phantom;
        public Vector3 figureFrom, figureTo;
        [Tooltip("Peek: seconds of looking before it moves. Charge: run speed (m/s).")] public float figureParam = .2f;
        [Min(1f)] public float viewDistance = 20f;

        public bool Fired { get; private set; }
        public bool Armed { get; private set; }

        static readonly int SpeedId = Animator.StringToHash("Speed");
        float[] baseIntensity;
        PlayerHealth player;
        Camera view;

        void Awake()
        {
            GetComponent<BoxCollider>().isTrigger = true;
            if (phantom != null) phantom.SetActive(false);
        }

        void Start()
        {
            if (!killLights) lights = new Light[0];
            else if (lights == null || lights.Length == 0)
            {
                var found = new List<Light>();
                foreach (var l in FindObjectsByType<Light>())
                    if (l.type != LightType.Directional && l.GetComponentInParent<PlayerFlashlight>() == null && l.GetComponentInParent<ReservoirFirstPersonController>() == null
                        && Vector3.Distance(l.transform.position, transform.position) <= lightRadius) found.Add(l);
                lights = found.ToArray();
            }
            baseIntensity = new float[lights.Length];
            for (int i = 0; i < lights.Length; i++) if (lights[i] != null) baseIntensity[i] = lights[i].intensity;
        }

        void OnTriggerEnter(Collider other)
        {
            if (Fired || Armed) return;
            var hp = other.GetComponentInParent<PlayerHealth>();
            if (hp == null) return;
            var subs = FindAnyObjectByType<StorySubtitles>();
            if (subs != null && !string.IsNullOrEmpty(id) && subs.HasSpoken("scare_" + id)) { Fired = true; return; }
            player = hp;
            var fp = hp.GetComponentInParent<ReservoirFirstPersonController>();
            view = fp != null ? fp.PlayerCamera : Camera.main;
            Armed = true;
            switch (kind)
            {
                case Kind.Peek: StartCoroutine(Peek()); break;
                case Kind.Charge: StartCoroutine(Charge()); break;
                case Kind.TorchDeath: Fire(); StartCoroutine(TorchDeath()); break;
            }
        }

        void Fire()
        {
            Fired = true;
            FindAnyObjectByType<StorySubtitles>()?.MarkSpoken("scare_" + id);
        }

        void Play(AudioClip clip, Vector3 at, float vol)
        {
            if (source == null || clip == null) return;
            source.transform.position = at;
            source.PlayOneShot(clip, vol * volume * GameSettings.Sfx);
        }

        Vector3 Eye => view != null ? view.transform.position : player.transform.position + Vector3.up * 1.6f;

        bool Sees(Vector3 point, float maxDistance, float margin)
        {
            if (view == null) return false;
            var v = view.WorldToViewportPoint(point);
            if (v.z <= 0f || v.z > maxDistance || v.x < margin || v.x > 1f - margin || v.y < margin * .5f || v.y > 1f - margin * .5f) return false;
            var d = point - Eye;
            return !Physics.Raycast(Eye, d.normalized, d.magnitude - .3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        void Face(Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude > .001f) phantom.transform.rotation = Quaternion.LookRotation(dir);
        }

        void SetSpeed(float s)
        {
            var an = phantom != null ? phantom.GetComponentInChildren<Animator>() : null;
            if (an != null) { an.SetFloat(SpeedId, s); an.speed = s > 2f ? 1.6f : 1f; }
        }

        // ------------------------------------------------------------------ peek

        IEnumerator Peek()
        {
            if (phantom == null) { Fire(); yield break; }
            phantom.transform.position = figureFrom;
            Face(Eye - figureFrom);
            SetSpeed(0f);
            phantom.SetActive(true);
            var head = figureFrom + Vector3.up * 1.5f;
            float seen = 0f, armedAt = Time.time;
            while (true)
            {
                if (player == null) break;
                float dist = Vector3.Distance(Eye, head);
                if (Sees(head, viewDistance, .12f)) seen += Time.deltaTime; else seen = Mathf.Max(0f, seen - Time.deltaTime * .5f);
                if (seen >= figureParam || dist < 5f) break;                    // looked at — or walked right up to it unseen
                if (Time.time - armedAt > 90f) { phantom.SetActive(false); Fire(); yield break; }
                Face(Eye - phantom.transform.position);
                yield return null;
            }
            Fire();
            // it notices you noticing: a beat, then it steps away out of the light
            yield return new WaitForSeconds(.12f);
            Play(sting, figureFrom + Vector3.up * 1.2f, .95f);
            Play(payoff, figureFrom + Vector3.up * .2f, .9f);
            Face(figureTo - figureFrom);
            SetSpeed(5f);
            const float t0 = .42f;
            for (float t = 0; t < t0; t += Time.deltaTime)
            {
                float k = t / t0;
                phantom.transform.position = Vector3.Lerp(figureFrom, figureTo, k * k);
                yield return null;
            }
            phantom.SetActive(false);
        }

        // ------------------------------------------------------------------ charge

        IEnumerator Charge()
        {
            // figureFrom / figureTo are the two ends of the corridor: wait until the player looks down one of them, it comes from there
            Vector3 from = figureFrom, end = figureTo;
            for (float waited = 0f; waited < 5f && view != null; waited += Time.deltaTime)
            {
                Vector3 f = view.transform.forward; f.y = 0f; f.Normalize();
                Vector3 a = figureFrom - Eye, b = figureTo - Eye; a.y = b.y = 0f;
                float da = Vector3.Dot(f, a.normalized), db = Vector3.Dot(f, b.normalized);
                if (Mathf.Max(da, db) > .85f) { if (db > da) { from = figureTo; end = figureFrom; } break; }
                yield return null;
            }
            Fire();
            Play(sting, Eye + Vector3.up * .3f, 1f);
            SetLights(0f);
            yield return new WaitForSeconds(.35f);
            if (phantom != null)
            {
                var pos = from;
                phantom.transform.position = pos;
                phantom.SetActive(true);
                SetSpeed(6f);
                float speed = Mathf.Max(4f, figureParam), start = Time.time;
                while (Time.time - start < 3f)
                {
                    var target = player != null ? player.transform.position : end;
                    var to = target - pos; to.y = 0f;
                    if (to.magnitude < 1f) break;
                    pos += to.normalized * Mathf.Min(to.magnitude, speed * Time.deltaTime);
                    pos.y = from.y;
                    phantom.transform.position = pos;
                    Face(to);
                    SetLights(Mathf.PerlinNoise(Time.time * 26f, 7.3f) > .5f ? .9f : .04f);
                    yield return null;
                }
                // the face is right there — then it is not
                Play(payoff, Eye + (view != null ? view.transform.forward : Vector3.forward) * .8f, 1f);
                var cam = player != null ? player.GetComponentInParent<BodycamCamera>() : null;
                if (cam != null) cam.Kick(new Vector3(0f, -.04f, -.09f), new Vector3(-9f, Random.Range(-6f, 6f), Random.Range(-8f, 8f)));
                FindAnyObjectByType<BodycamOverlay>()?.Glitch(.35f);
                SetLights(.9f);
                yield return new WaitForSeconds(.07f);
                phantom.SetActive(false);
                SetSpeed(0f);
            }
            SetLights(0f);
            yield return new WaitForSeconds(1.3f);
            yield return Restore();
        }

        // ------------------------------------------------------------------ torch death

        IEnumerator TorchDeath()
        {
            var torch = player != null ? player.GetComponentInParent<PlayerFlashlight>() : null;
            var beam = torch != null && torch.Owned ? torch.torch : null;
            float beamIntensity = beam != null ? beam.intensity : 0f;
            // the bulb fails: brown-out stutter, then dark
            for (int f = 0; f < 7; f++)
            {
                if (beam != null) { beam.enabled = true; beam.intensity = beamIntensity * (f % 2 == 0 ? Random.Range(.05f, .3f) : Random.Range(.5f, .9f)); }
                SetLights(f % 2 == 0 ? .15f : .5f);
                yield return new WaitForSeconds(Random.Range(.05f, .14f));
            }
            if (beam != null) beam.enabled = false;
            SetLights(0f);
            yield return new WaitForSeconds(1.1f);

            // right behind your head
            float start = Time.time, len = payoff != null ? payoff.length : 3f;
            Vector3 Behind() => Eye - (view != null ? view.transform.forward : Vector3.forward) * .7f + Vector3.up * .08f;
            Play(payoff, Behind(), 1f);
            var toward = Behind() - Eye;
            while (Time.time - start < len)
            {
                if (beam != null) beam.enabled = false;        // F does nothing: the bulb is dead
                if (source != null) source.transform.position = Eye + toward.normalized * .7f;
                // turning to face it ends it
                if (view != null && Vector3.Dot(view.transform.forward, (source.transform.position - Eye).normalized) > .45f && Time.time - start > .6f) break;
                yield return null;
            }
            if (source != null) source.Stop();
            Play(sting, Eye, .6f);
            if (beam != null)
            {
                for (int f = 0; f < 5; f++) { beam.enabled = f % 2 == 0; beam.intensity = beamIntensity * Random.Range(.4f, 1f); yield return new WaitForSeconds(Random.Range(.04f, .1f)); }
                beam.intensity = beamIntensity; beam.enabled = true;   // back on even if it was off: you need to see there is nothing
            }
            yield return Restore();
        }

        IEnumerator Restore()
        {
            for (int f = 0; f < 6; f++) { SetLights(f % 2 == 0 ? .7f : .1f); yield return new WaitForSeconds(Random.Range(.04f, .12f)); }
            SetLights(1f);
        }

        void SetLights(float k)
        {
            if (baseIntensity == null) return;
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
