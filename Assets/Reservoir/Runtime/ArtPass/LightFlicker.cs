using UnityEngine;

namespace Reservoir
{
    /// <summary>An aging ballast: subtle instability, infrequent brief dropouts, and a smooth authored power dip.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Light))]
    public sealed class LightFlicker : MonoBehaviour
    {
        [Range(0f, 1f)] public float dropTo = .62f;
        [Min(.5f)] public float minGap = 14f, maxGap = 38f;
        public Renderer[] emissive;
        Light self;
        float baseIntensity, nextAt, stutterEnds, seed, dipStart = -100f, dipDuration, dipFloor;
        Color[] originalEmission;
        MaterialPropertyBlock block;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        void Awake()
        {
            self = GetComponent<Light>(); baseIntensity = self.intensity;
            seed = Random.Range(0f, 100f); nextAt = Time.time + Random.Range(minGap, maxGap);
            block = new MaterialPropertyBlock();
            originalEmission = new Color[emissive == null ? 0 : emissive.Length];
            for (int i=0;i<originalEmission.Length;i++)
                if (emissive[i] != null && emissive[i].sharedMaterial != null &&
                    emissive[i].sharedMaterial.HasProperty(EmissionId))
                    originalEmission[i] = emissive[i].sharedMaterial.GetColor(EmissionId);
        }
        /// <summary>&gt;= 0: forces the level (0 = off, 1 = full) for scripted blackouts; -1 = normal behaviour.</summary>
        public float Override { get; set; } = -1f;
        public void Dip(float duration, float floor)
        {
            dipStart = Time.time; dipDuration = Mathf.Max(.2f, duration); dipFloor = Mathf.Clamp01(floor);
        }
        void Update()
        {
            float k = .985f + Mathf.PerlinNoise(seed, Time.time * .8f) * .015f;
            if (Time.time >= nextAt)
            {
                stutterEnds = Time.time + Random.Range(.07f, .18f);
                nextAt = stutterEnds + Random.Range(minGap, Mathf.Max(minGap, maxGap));
            }
            if (Time.time < stutterEnds) k *= Random.value < .38f ? dropTo : .96f;
            float elapsed = Time.time - dipStart;
            if (elapsed >= 0 && elapsed < dipDuration)
            {
                float t = elapsed / dipDuration;
                float dip = t < .08f ? Mathf.SmoothStep(1, dipFloor, t / .08f) :
                    t < .28f ? dipFloor : Mathf.SmoothStep(dipFloor, 1, (t - .28f) / .72f);
                k *= dip;
            }
            if (Override >= 0f) k = Override;   // scripted blackout (JumpScare)
            self.intensity = baseIntensity * k;
            if (emissive == null) return;
            for (int i=0;i<emissive.Length;i++)
            {
                var r=emissive[i]; if (r == null) continue;
                r.GetPropertyBlock(block); block.SetColor(EmissionId, originalEmission[i] * k); r.SetPropertyBlock(block);
            }
        }
        void OnDisable()
        {
            if (self != null) self.intensity = baseIntensity;
            if (emissive == null || originalEmission == null || block == null) return;
            for(int i=0;i<emissive.Length && i<originalEmission.Length;i++)
                if(emissive[i]!=null){emissive[i].GetPropertyBlock(block);block.SetColor(EmissionId,originalEmission[i]);emissive[i].SetPropertyBlock(block);}
        }
    }
}
