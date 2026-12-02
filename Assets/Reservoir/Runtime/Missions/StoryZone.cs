using UnityEngine;

namespace Reservoir
{
    /// <summary>Plays a set of subtitle lines once when the player first walks into this trigger (incident sites, hints).</summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class StoryZone : MonoBehaviour
    {
        public StorySubtitles subtitles;
        public CombatHUD hud;
        public string id;
        [TextArea] public string[] lines = new string[0];
        [Tooltip("Optional HUD hint shown with the subtitles (e.g. item tutorial).")] public string hint;
        public bool Fired { get; private set; }

        void Awake() => GetComponent<BoxCollider>().isTrigger = true;

        void OnTriggerEnter(Collider other)
        {
            if (Fired || other.GetComponentInParent<PlayerHealth>() == null) return;
            Fired = true;
            if (subtitles != null)
                for (int i = 0; i < lines.Length; i++)
                    if (!string.IsNullOrEmpty(lines[i])) subtitles.PlayOnce(id + "_" + i, lines[i]);
            if (hud != null && !string.IsNullOrEmpty(hint)) hud.ShowItemMessage(hint, true);
        }
    }
}
