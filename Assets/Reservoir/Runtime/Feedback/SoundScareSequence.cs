using System.Collections;
using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// Sound-only scare: once the mission has reached <see cref="requiredStage"/> and the player walks into the trigger,
    /// a timed run of 3D one-shots plays around the player (offsets are in the player's yaw frame: +z ahead, -z behind),
    /// with optional light stutters. Fires once; remembered in the save like the other scares ("scare_" + id).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class SoundScareSequence : MonoBehaviour
    {
        [System.Serializable]
        public struct Cue
        {
            public AudioClip clip;
            [Tooltip("Seconds from the trigger.")] [Min(0f)] public float delay;
            [Tooltip("Where it sounds, in the player's yaw frame (+z ahead, -z behind, +x right).")] public Vector3 offset;
            [Range(0f, 1f)] public float volume;
            [Tooltip("0 = 1.")] public float pitch;
            [Tooltip("Light stutter length in seconds (0: none).")] [Min(0f)] public float flicker;
        }

        public string id;
        public MissionManager mission;
        public MissionStage requiredStage = MissionStage.Escape;
        public Cue[] cues = new Cue[0];
        [Tooltip("Copied for mixer routing and rolloff.")] public AudioSource template;
        public Light[] lights = new Light[0];

        public bool Fired { get; private set; }
        public int Played { get; private set; }

        float[] baseIntensity;

        void Awake()
        {
            GetComponent<BoxCollider>().isTrigger = true;
            baseIntensity = new float[lights.Length];
            for (int i = 0; i < lights.Length; i++) baseIntensity[i] = lights[i] != null ? lights[i].intensity : 0f;
        }

        void OnTriggerEnter(Collider other) => Try(other);
        void OnTriggerStay(Collider other) => Try(other);   // the stage can change while the player stands inside

        void Try(Collider other)
        {
            if (Fired) return;
            var hp = other.GetComponentInParent<PlayerHealth>();
            if (hp == null || hp.IsDead) return;
            if (mission != null && (mission.Stage < requiredStage || mission.Stage == MissionStage.Complete)) return;
            var subs = FindAnyObjectByType<StorySubtitles>();
            if (subs != null && !string.IsNullOrEmpty(id) && subs.HasSpoken("scare_" + id)) { Fired = true; return; }
            Fired = true;
            subs?.MarkSpoken("scare_" + id);
            StartCoroutine(Run(hp.transform));
        }

        /// <summary>Plays the sequence now around <paramref name="player"/> (also used by tests/probes).</summary>
        public void Trigger(Transform player)
        {
            Fired = true;
            StartCoroutine(Run(player));
        }

        IEnumerator Run(Transform player)
        {
            var order = (Cue[])cues.Clone();
            System.Array.Sort(order, (a, b) => a.delay.CompareTo(b.delay));
            float t = 0f;
            foreach (var c in order)
            {
                if (c.delay > t) { yield return new WaitForSeconds(c.delay - t); t = c.delay; }
                if (player == null) yield break;
                var frame = Quaternion.Euler(0f, player.eulerAngles.y, 0f);
                OneShot(c, player.position + frame * c.offset);
                if (c.flicker > 0f) StartCoroutine(Stutter(c.flicker));
                Played++;
            }
        }

        void OneShot(Cue c, Vector3 at)
        {
            if (c.clip == null) return;
            var go = new GameObject("SoundScare_" + c.clip.name);
            go.transform.position = at;
            var s = go.AddComponent<AudioSource>();
            if (template != null)
            {
                s.outputAudioMixerGroup = template.outputAudioMixerGroup;
                s.rolloffMode = template.rolloffMode; s.minDistance = template.minDistance; s.maxDistance = Mathf.Max(template.maxDistance, 30f);
            }
            else { s.rolloffMode = AudioRolloffMode.Logarithmic; s.minDistance = 2f; s.maxDistance = 40f; }
            s.spatialBlend = 1f; s.dopplerLevel = 0f; s.playOnAwake = false;
            s.pitch = c.pitch > 0f ? c.pitch : 1f;
            s.clip = c.clip; s.volume = (c.volume > 0f ? c.volume : 1f) * GameSettings.Sfx;
            s.Play();
            Destroy(go, c.clip.length / s.pitch + .2f);
        }

        IEnumerator Stutter(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime) { SetLights(Mathf.PerlinNoise(Time.time * 22f, 1.7f) > .5f ? .8f : .05f); yield return null; }
            SetLights(1f);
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
