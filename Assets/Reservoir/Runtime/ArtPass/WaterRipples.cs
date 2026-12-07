using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// Feeds the water shader its ring ripples (global arrays) and owns the shared splash particle system.
    /// Anything can call <see cref="Emit"/> / <see cref="Splash"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(500)]
    public sealed class WaterRipples : MonoBehaviour
    {
        public const int Max = 32;
        public static WaterRipples Instance { get; private set; }
        public ParticleSystem splash;
        public AudioClip[] splashClips;
        public int Emitted { get; private set; }

        static readonly int RipplesId = Shader.PropertyToID("_WaterRipples"), DataId = Shader.PropertyToID("_WaterRippleData"),
            CountId = Shader.PropertyToID("_WaterRippleCount"), TimeId = Shader.PropertyToID("_WaterTime");
        readonly Vector4[] ripples = new Vector4[Max], data = new Vector4[Max];
        int next, count;

        void OnEnable() { Instance = this; }
        void OnDisable() { if (Instance == this) Instance = null; Shader.SetGlobalFloat(CountId, 0); }

        public static void Emit(Vector3 position, float strength)
        {
            var w = Instance; if (w == null) return;
            w.ripples[w.next] = new Vector4(position.x, position.y, position.z, Time.time);
            w.data[w.next] = new Vector4(strength, 0, 0, 0);
            w.next = (w.next + 1) % Max; w.count = Mathf.Min(w.count + 1, Max); w.Emitted++;
        }

        /// <summary>Droplets thrown up from the surface; <paramref name="up"/> ≈ how hard (m/s).</summary>
        public static void Splash(Vector3 position, int droplets, float up, float spread, float volume = 0f)
        {
            var w = Instance; if (w == null) return;
            if (w.splash != null)
            {
                var ep = new ParticleSystem.EmitParams();
                for (int i = 0; i < droplets; i++)
                {
                    var r = Random.insideUnitCircle * spread;
                    ep.position = position + new Vector3(r.x * .3f, .01f, r.y * .3f);
                    ep.velocity = new Vector3(r.x, Random.Range(.5f, 1f) * up, r.y);
                    ep.startSize = Random.Range(.012f, .035f);
                    ep.startLifetime = Random.Range(.35f, .7f);
                    w.splash.Emit(ep, 1);
                }
            }
            if (volume > 0f && w.splashClips != null && w.splashClips.Length > 0)
                AudioSource.PlayClipAtPoint(w.splashClips[Random.Range(0, w.splashClips.Length)], position, volume);
        }

        void LateUpdate()
        {
            Shader.SetGlobalFloat(TimeId, Time.time);
            Shader.SetGlobalVectorArray(RipplesId, ripples);
            Shader.SetGlobalVectorArray(DataId, data);
            Shader.SetGlobalFloat(CountId, count);
        }
    }
}
