using UnityEngine;
using UnityEngine.InputSystem;

namespace Reservoir
{
    /// <summary>Old fluorescent tube: mostly steady with occasional stutters.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Light))]
    public sealed class LightFlicker : MonoBehaviour
    {
        [Range(0f, 1f)] public float dropTo = .15f;
        [Min(.5f)] public float minGap = 2.5f, maxGap = 9f;
        public Renderer[] emissive;
        Light self;
        float baseIntensity, nextAt, stutterEnds;
        MaterialPropertyBlock block;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        void Awake()
        {
            self = GetComponent<Light>();
            baseIntensity = self.intensity;
            nextAt = Time.time + Random.Range(minGap, maxGap);
            block = new MaterialPropertyBlock();
        }

        void Update()
        {
            float k = 1f;
            if (Time.time >= nextAt)
            {
                stutterEnds = Time.time + Random.Range(.12f, .5f);
                nextAt = stutterEnds + Random.Range(minGap, maxGap);
            }
            if (Time.time < stutterEnds) k = Random.value < .5f ? dropTo : Random.Range(.6f, 1f);
            self.intensity = baseIntensity * k;
            if (emissive == null) return;
            foreach (var r in emissive)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor(EmissionId, new Color(.75f, .85f, .9f) * .9f * k);
                r.SetPropertyBlock(block);
            }
        }
    }
}
