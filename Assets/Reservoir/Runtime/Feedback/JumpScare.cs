using System.Collections;
using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// One-shot scare for a quiet stretch with no residents: walking into the trigger kills the nearby lights with a
    /// loud sting, a figure is caught in the flicker (crossing the far end, or standing there), then it is gone and the
    /// lights stutter back. Optional burst (pipe spray) and a late sound (distant scream / bang).
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class JumpScare : MonoBehaviour
    {
        public string id;
        public AudioSource source;
        public AudioClip sting, late;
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
        [Tooltip("Played the moment the figure reaches the end of its rush (phantomTo).")] public AudioClip scream;
        [Header("Burst")]
        public ParticleSystem burst;
        public bool Fired { get; private set; }

        float[] baseIntensity;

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
            StartCoroutine(Run(other.GetComponentInParent<BodycamCamera>()));
        }

        IEnumerator Run(BodycamCamera cam)
        {
            baseIntensity = new float[lights.Length];
            for (int i = 0; i < lights.Length; i++) if (lights[i] != null) baseIntensity[i] = lights[i].intensity;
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
                phantom.transform.position = phantomTo;
                if (scream != null && source != null) source.PlayOneShot(scream, volume * GameSettings.Sfx);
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
