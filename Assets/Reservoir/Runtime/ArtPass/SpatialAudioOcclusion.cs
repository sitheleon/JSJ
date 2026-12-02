using UnityEngine;

namespace Reservoir
{
    /// <summary>Walls and closed machinery damp high frequencies; no allocation or volume-slider override.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource), typeof(AudioLowPassFilter))]
    public sealed class SpatialAudioOcclusion : MonoBehaviour
    {
        public Transform listener;
        public Transform sourceOwner;
        [Range(250f, 5000f)] public float obstructedCutoff = 1100f;
        [Min(.1f)] public float pollInterval = .3f;
        public LayerMask obstructionMask = Physics.DefaultRaycastLayers;
        AudioSource source;
        AudioLowPassFilter filter;
        readonly RaycastHit[] hits = new RaycastHit[12];
        float nextPoll, cutoff = 22000f, target = 22000f;
        public bool Obstructed { get; private set; }
        void Awake()
        {
            source = GetComponent<AudioSource>(); filter = GetComponent<AudioLowPassFilter>();
            filter.lowpassResonanceQ = 1f; filter.cutoffFrequency = 22000;
            nextPoll = Time.time + Random.Range(0f, pollInterval);
            if (listener == null && Camera.main != null) listener = Camera.main.transform;
        }
        void Update()
        {
            if (listener == null || source == null || source.spatialBlend < .1f || !source.isPlaying) return;
            if (Time.time >= nextPoll)
            {
                nextPoll = Time.time + pollInterval;
                Vector3 delta = transform.position - listener.position;
                float distance = delta.magnitude;
                Obstructed = false;
                if (distance > .5f)
                {
                    int count = Physics.RaycastNonAlloc(listener.position, delta / distance, hits, distance - .18f,
                        obstructionMask, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < count; i++)
                    {
                        var t = hits[i].transform;
                        if (t == null || t.IsChildOf(listener.root) || t == transform ||
                            (sourceOwner != null && t.IsChildOf(sourceOwner))) continue;
                        Obstructed = true; break;
                    }
                }
                target = Obstructed ? obstructedCutoff : 22000f;
            }
            cutoff = Mathf.Lerp(cutoff, target, 1f - Mathf.Exp(-Time.deltaTime * 5f));
            filter.cutoffFrequency = cutoff;
        }
        void OnDisable() { if (filter != null) filter.cutoffFrequency = 22000; }
    }
}
