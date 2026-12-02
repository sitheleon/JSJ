using UnityEngine;

namespace Reservoir
{
    /// <summary>Bodycam-style UI blips (focus tick, confirm). OsdButton calls the scene's instance if there is one.</summary>
    [DisallowMultipleComponent]
    public sealed class UiSounds : MonoBehaviour
    {
        public static UiSounds Instance { get; private set; }
        public AudioSource source;
        public AudioClip hover, confirm;

        void OnEnable() { Instance = this; }
        void OnDisable() { if (Instance == this) Instance = null; }

        public static void Hover() { if (Instance != null && Instance.source != null && Instance.hover != null) Instance.source.PlayOneShot(Instance.hover, .5f); }
        public static void Confirm() { if (Instance != null && Instance.source != null && Instance.confirm != null) Instance.source.PlayOneShot(Instance.confirm, .7f); }
    }
}
