using System.Collections;
using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// One-shot scare for a quiet stretch with no residents. Walking into the trigger kills the nearby lights.
    /// With a figure (<see cref="rush"/>): a beat of silence in the dark, the lights strobe, the figure stands dead ahead
    /// in the player's view and sprints straight into the camera; the instant it reaches the face a scream + sting hit
    /// together at full volume with a hard camera jolt and a bodycam glitch, and it is gone. Without rush the old
    /// version runs (sting first, figure crossing / standing at the far end). Sound-only scares just play the sting.
    /// Optional burst (pipe spray) and a late sound (distant scream / bang).
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class JumpScare : MonoBehaviour
    {
        public string id;
        public AudioSource source;
        public AudioClip sting, late;
        [Tooltip("Rush: the scream that hits when the figure reaches the camera (played 2D, full volume).")] public AudioClip scream;
        [Range(0f, 1f)] public float volume = 1f;
        [Min(0f)] public float lateDelay = 1.8f;
        [Tooltip("Lights that black out. Empty: every light within lightRadius at start.")] public Light[] lights = new Light[0];
        [Min(0f)] public float lightRadius = 12f;
        [Tooltip("False: a sound-only scare, the lights stay on.")] public bool killLights = true;
        [Min(.2f)] public float blackout = 1.6f;
        [Header("Figure")]
        public GameObject phantom;
        public Vector3 phantomFrom, phantomTo;
        [Min(.05f)] public float phantomTime = .7f;
        [Tooltip("The figure appears ahead of the player and runs into the camera.")] public bool rush = true;
        [Min(2f)] public float rushSpeed = 15f;
        [Min(2f)] public float rushDistance = 8f;
        [Header("Burst")]
        public ParticleSystem burst;
        public bool Fired { get; private set; }

        static readonly int SpeedId = Animator.StringToHash("Speed");
        float[] baseIntensity;
        AudioSource flat;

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
                var found = new System.Collections.Generic.List<Light>();
                foreach (var l in FindObjectsByType<Light>())
                    if (l.type != LightType.Directional && l.GetComponentInParent<PlayerFlashlight>() == null && l.GetComponentInParent<ReservoirFirstPersonController>() == null
                        && Vector3.Distance(l.transform.position, transform.position) <= lightRadius) found.Add(l);
                lights = found.ToArray();
            }
        }

        void OnTriggerEnter(Collider other)
        {
            if (Fired || other.GetComponentInParent<PlayerHealth>() == null) return;
            var subs = FindAnyObjectByType<StorySubtitles>();
            if (subs != null && !string.IsNullOrEmpty(id) && subs.HasSpoken("scare_" + id)) { Fired = true; return; }
            Fired = true;
            subs?.MarkSpoken("scare_" + id);   // saved with the subtitles: a loaded game does not replay it
            var fp = other.GetComponentInParent<ReservoirFirstPersonController>();
            var view = fp != null ? fp.PlayerCamera : Camera.main;
            StartCoroutine(rush && phantom != null && view != null ? Rush(other.GetComponentInParent<BodycamCamera>(), view) : Run(other.GetComponentInParent<BodycamCamera>()));
        }

        void CaptureLights()
        {
            baseIntensity = new float[lights.Length];
            for (int i = 0; i < lights.Length; i++) if (lights[i] != null) baseIntensity[i] = lights[i].intensity;
        }

        /// <summary>2D source for the hit: the scream must not be thinned by distance or occlusion.</summary>
        void PlayFlat(AudioClip clip, float vol)
        {
            if (clip == null) return;
            if (flat == null) { flat = gameObject.AddComponent<AudioSource>(); flat.playOnAwake = false; flat.spatialBlend = 0f; flat.priority = 0; flat.volume = 1f; }
            flat.PlayOneShot(clip, Mathf.Clamp01(vol) * GameSettings.Sfx);
        }

        // ------------------------------------------------------------------ rush

        IEnumerator Rush(BodycamCamera cam, Camera view)
        {
            CaptureLights();
            if (burst != null) burst.Play(true);
            // the lights die with a dull clunk, then nothing
            SetLights(0f);
            yield return new WaitForSeconds(.45f);

            // where it stands: straight down the player's line of sight, short of the first wall
            Vector3 eye = view.transform.position, fwd = view.transform.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < .01f) fwd = transform.forward; fwd.Normalize();
            float dist = rushDistance;
            if (Physics.Raycast(eye, fwd, out var wall, rushDistance + .6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) dist = Mathf.Max(3f, wall.distance - .6f);
            float floorY = Physics.Raycast(eye + fwd * dist, Vector3.down, out var ground, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? ground.point.y : eye.y - 1.6f;
            var pos = new Vector3(eye.x, floorY, eye.z) + fwd * dist;

            phantom.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(-fwd));
            var an = phantom.GetComponentInChildren<Animator>();
            if (an != null) { an.SetFloat(SpeedId, 7f); an.speed = 1.8f; }
            phantom.SetActive(true);

            // it is already coming: strobe, getting brighter the closer it gets
            float start = Time.time;
            while (Time.time - start < 2f)
            {
                eye = view.transform.position;
                var to = new Vector3(eye.x, floorY, eye.z) - pos; to.y = 0f;
                if (to.magnitude < .9f) break;
                pos += to.normalized * Mathf.Min(to.magnitude, rushSpeed * Time.deltaTime);
                phantom.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(to));
                float near = 1f - Mathf.Clamp01(to.magnitude / dist);
                SetLights(Mathf.PerlinNoise(Time.time * 30f, 3.1f) > .5f - near * .3f ? .5f + near * .5f : .03f);
                yield return null;
            }

            // in your face
            PlayFlat(scream, 1f);
            PlayFlat(sting, .9f * volume);
            if (cam != null) cam.Kick(new Vector3(0f, -.04f, -.09f), new Vector3(-9f, Random.Range(-6f, 6f), Random.Range(-8f, 8f)));
            FindAnyObjectByType<BodycamOverlay>()?.Glitch(.35f);
            SetLights(1f);
            yield return new WaitForSeconds(.09f);
            phantom.SetActive(false);
            if (an != null) { an.SetFloat(SpeedId, 0f); an.speed = 1f; }
            SetLights(0f);
            yield return new WaitForSeconds(blackout * .7f);
            for (int f = 0; f < 6; f++) { SetLights(f % 2 == 0 ? .7f : .1f); yield return new WaitForSeconds(Random.Range(.04f, .12f)); }
            SetLights(1f);
            if (late != null && source != null) { yield return new WaitForSeconds(lateDelay); source.PlayOneShot(late, volume * .7f * GameSettings.Sfx); }
        }

        // ------------------------------------------------------------------ classic (sound-only / crossing figure)

        IEnumerator Run(BodycamCamera cam)
        {
            CaptureLights();
            if (source != null && sting != null) source.PlayOneShot(sting, volume * GameSettings.Sfx);
            if (cam != null) cam.Kick(new Vector3(0f, -.015f, -.03f), new Vector3(-3f, Random.Range(-2f, 2f), Random.Range(-3f, 3f)));
            if (burst != null) burst.Play(true);
            SetLights(0f);
            yield return new WaitForSeconds(.18f);

            // the figure, caught in a stutter of light
            if (phantom != null)
            {
                phantom.SetActive(true);
                for (float t = 0; t < phantomTime; t += Time.deltaTime)
                {
                    float k = t / phantomTime;
                    phantom.transform.position = Vector3.Lerp(phantomFrom, phantomTo, k);
                    SetLights(Mathf.PerlinNoise(Time.time * 22f, 3.1f) > .45f ? .8f : .05f);
                    yield return null;
                }
                phantom.SetActive(false);
            }
            SetLights(0f);
            yield return new WaitForSeconds(blackout);
            // stutter back on
            for (int f = 0; f < 6; f++) { SetLights(f % 2 == 0 ? .7f : .1f); yield return new WaitForSeconds(Random.Range(.04f, .12f)); }
            SetLights(1f);
            if (late != null && source != null) { yield return new WaitForSeconds(lateDelay); source.PlayOneShot(late, volume * .7f * GameSettings.Sfx); }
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
