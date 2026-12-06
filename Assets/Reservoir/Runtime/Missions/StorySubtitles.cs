using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
namespace Reservoir
{
    [DisallowMultipleComponent]
    public sealed class StorySubtitles : MonoBehaviour
    {
        [SerializeField] private TMP_Text label;
        [SerializeField] private GameObject panel;
        [Tooltip("Off: lines are only recorded (saves, incident log unlocks, one-shot events) — the story is read in the incident log [J].")]
        [SerializeField] private bool showLines = false;
        public bool ShowLines { get => showLines; set => showLines = value; }
        private readonly HashSet<string> spoken = new();
        private readonly Queue<string> pending = new();
        private Coroutine playback;
        public int PlayedCount => spoken.Count;
        public string CurrentLine => label != null ? label.text : "";
        public void PlayOnce(string id, string line)
        {
            if (!spoken.Add(id)) return;
            Spoken?.Invoke(id);
            if (!showLines) return;
            pending.Enqueue(line);
            if (playback == null) playback = StartCoroutine(PlayQueue());
        }
        private IEnumerator PlayQueue()
        {
            while (pending.Count > 0)
            {
                panel.SetActive(true);
                label.text = pending.Dequeue();
                yield return new WaitForSeconds(3f);
                panel.SetActive(false);
                label.text = "";
                yield return new WaitForSeconds(.15f);
            }
            playback = null;
        }
        public void Clear()
        {
            if (playback != null) StopCoroutine(playback);
            playback = null;
            pending.Clear();
            if (panel != null) panel.SetActive(false);
            if (label != null) label.text = "";
        }
        private void OnDisable() => Clear();
        public bool HasSpoken(string id) => spoken.Contains(id);
        /// <summary>Records an id without showing anything (saved with the spoken lines).</summary>
        public void MarkSpoken(string id) { if (!string.IsNullOrEmpty(id)) spoken.Add(id); }
        public event System.Action<string> Spoken;
        public string[] CaptureSpoken()=>System.Linq.Enumerable.ToArray(spoken);
        public void RestoreSpoken(string[] values) {Clear();spoken.Clear();if(values!=null)foreach(var value in values)spoken.Add(value);}
    }
}
