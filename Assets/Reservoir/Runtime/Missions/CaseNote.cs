using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// A case note lying at an incident site. [E] picks it up and unlocks its 사건일지 entry (<see cref="IncidentLog"/>,
    /// unlock key <c>note_&lt;noteId&gt;</c>). The key is recorded with the story ids, so saves keep it and a loaded game
    /// hides notes that were already taken.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CaseNote : MonoBehaviour, IInteractable
    {
        public string noteId;
        public string title = "사건노트";

        StorySubtitles subtitles;
        float nextCheck;

        public string UnlockKey => KeyFor(noteId);
        public static string KeyFor(string id) => "note_" + id;
        public GameObject InteractionObject => gameObject;
        public string Prompt => $"[E] {title} 줍기";

        void Start() => subtitles = FindAnyObjectByType<StorySubtitles>(FindObjectsInactive.Include);

        void Update()
        {
            // a restored save may already contain this note
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + .5f;
            if (subtitles != null && subtitles.HasSpoken(UnlockKey)) gameObject.SetActive(false);
        }

        public bool TryInteract(PlayerHealth health, PlayerHydration hydration, out string result)
        {
            if (health != null && health.IsDead) { result = "사용할 수 없습니다."; return false; }
            if (subtitles == null) subtitles = FindAnyObjectByType<StorySubtitles>(FindObjectsInactive.Include);
            subtitles?.MarkSpoken(UnlockKey);
            result = $"{title} 획득  —  [J] 사건일지";
            return true;
        }
    }
}
