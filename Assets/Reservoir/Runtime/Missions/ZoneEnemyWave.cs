using System.Collections;
using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// Keeps its enemies inactive until the player walks into this trigger, then wakes them
    /// (skipping ones already killed in a loaded save) and sends them at the player.
    /// Used for residents stepping out from behind the B3 pillars one group at a time.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class ZoneEnemyWave : MonoBehaviour
    {
        public GameObject[] enemies = new GameObject[0];
        public bool alertOnSpawn = true;
        public ArtAudioCue cue;
        public bool Spawned { get; private set; }

        void Awake()
        {
            GetComponent<BoxCollider>().isTrigger = true;
            foreach (var e in enemies) if (e != null) e.SetActive(false);
        }

        void OnTriggerEnter(Collider other)
        {
            if (Spawned || other.GetComponentInParent<PlayerHealth>() == null) return;
            Spawned = true;
            var session = FinalSession.Instance;
            foreach (var e in enemies)
            {
                if (e == null) continue;
                var id = e.GetComponent<StableSaveId>();
                if (session != null && id != null && session.IsEnemyDead(id.Id)) continue;
                e.SetActive(true);
            }
            cue?.Play();
            if (alertOnSpawn) StartCoroutine(AlertNextFrame());
        }

        IEnumerator AlertNextFrame()
        {
            yield return null;
            yield return null;
            foreach (var e in enemies)
                if (e != null && e.activeInHierarchy && e.TryGetComponent(out EnemyAI ai)) ai.Alert(Time.time);
        }
    }
}
