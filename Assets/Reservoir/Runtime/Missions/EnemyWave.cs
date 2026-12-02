using System.Collections;
using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// Keeps a group of enemies inactive until the mission reaches <see cref="requiredStage"/>,
    /// then activates them (skipping ones already killed in a loaded save) and optionally
    /// sends them straight at the player.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyWave : MonoBehaviour
    {
        public MissionManager mission;
        public MissionStage requiredStage = MissionStage.Escape;
        public GameObject[] enemies = new GameObject[0];
        public bool alertOnSpawn = true;
        [TextArea] public string subtitle;
        public StorySubtitles subtitles;

        public bool Spawned { get; private set; }

        void Awake()
        {
            foreach (var e in enemies) if (e != null && !Spawned) e.SetActive(false);
        }

        void OnEnable()
        {
            if (mission != null) mission.StageChanged += OnStage;
        }

        void OnDisable()
        {
            if (mission != null) mission.StageChanged -= OnStage;
        }

        void Start()
        {
            if (mission != null) OnStage(mission.Stage);
        }

        void OnStage(MissionStage stage)
        {
            if (Spawned || stage < requiredStage || stage == MissionStage.Complete) return;
            Spawned = true;
            var session = FinalSession.Instance;
            foreach (var e in enemies)
            {
                if (e == null) continue;
                var id = e.GetComponent<StableSaveId>();
                if (session != null && id != null && session.IsEnemyDead(id.Id)) continue;
                e.SetActive(true);
            }
            bool restoring = session != null && session.IsRestoring;
            if (!restoring && !string.IsNullOrEmpty(subtitle) && subtitles != null) subtitles.PlayOnce("wave_" + name, subtitle);
            if (alertOnSpawn && !restoring) StartCoroutine(AlertNextFrame());
        }

        IEnumerator AlertNextFrame()
        {
            // Let EnemyAI.Start place the agents on the NavMesh first.
            yield return null;
            yield return null;
            foreach (var e in enemies)
                if (e != null && e.activeInHierarchy && e.TryGetComponent(out EnemyAI ai)) ai.Alert(Time.time);
        }
    }
}
