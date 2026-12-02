using UnityEngine;
using UnityEngine.InputSystem;

namespace Reservoir
{
    /// <summary>Bounce/fill light that mirrors a master light (so horror pulses dim both).</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Light))]
    public sealed class LightFollower : MonoBehaviour
    {
        public Light master;
        [Range(0f, 2f)] public float ratio = .3f;
        Light self;

        void Awake() => self = GetComponent<Light>();

        void LateUpdate()
        {
            if (master == null) return;
            self.enabled = master.enabled && master.gameObject.activeInHierarchy;
            self.intensity = master.intensity * ratio;
        }
    }
}
