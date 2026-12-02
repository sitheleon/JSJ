using System;
using UnityEngine;

namespace Reservoir
{
    /// <summary>Rare, physical building sounds and single lamp dips at authored points of the route.</summary>
    [DisallowMultipleComponent]
    public sealed class BasementDread : MonoBehaviour
    {
        [Serializable] public sealed class Beat
        {
            public string label;
            public Vector3 listenerPoint;
            [Min(.5f)] public float radius = 3.5f;
            [Min(0f)] public float delay = .8f;
            public AudioSource source;
            public AudioClip clip;
            [Range(0f,1f)] public float gain = .35f;
            public LightFlicker lamp;
            public float lampDip = .32f;
            [NonSerialized] public bool pending, played;
            [NonSerialized] public float playAt;
        }
        public Transform player;
        public PlayerHealth health;
        public PlayerFoley foley;
        public Beat[] beats = new Beat[0];
        [Min(2f)] public float minimumGap = 7f;
        EnemyAI[] residents;
        float nextPoll, nextBeatAt;
        public int CompletedBeats { get; private set; }
        public float Unease { get; private set; }
        void Start()
        {
            residents = FindObjectsByType<EnemyAI>(FindObjectsInactive.Include);
            nextBeatAt = Time.time + 4f;
        }
        void Update()
        {
            if (player == null || Time.timeScale <= 0 || (health != null && health.IsDead)) return;
            foreach (var beat in beats)
            {
                if (beat.source != null) beat.source.volume = beat.gain * GameSettings.Sfx;
                if (beat.pending && !beat.played && Time.time >= beat.playAt)
                {
                    beat.pending = false; beat.played = true; CompletedBeats++;
                    if (beat.source != null && beat.clip != null) beat.source.PlayOneShot(beat.clip);
                    if (beat.lamp != null) beat.lamp.Dip(1.45f, beat.lampDip);
                }
            }
            if (Time.time < nextPoll) return;
            nextPoll = Time.time + .2f;
            float target = 0f;
            if (residents != null) foreach (var enemy in residents)
            {
                if (enemy == null || !enemy.gameObject.activeInHierarchy || enemy.State == EnemyState.Dead) continue;
                float distance = Vector3.Distance(player.position, enemy.transform.position);
                target = Mathf.Max(target, Mathf.InverseLerp(13f, 3f, distance) * (enemy.IsHunting ? 1f : .55f));
            }
            Unease = Mathf.MoveTowards(Unease, target, .2f * (target > Unease ? .55f : .18f));
            if (foley != null) foley.unease = Unease;
            if (Time.time < nextBeatAt) return;
            foreach (var beat in beats)
            {
                if (beat.played || beat.pending || beat.source == null || beat.clip == null) continue;
                Vector3 delta = player.position - beat.listenerPoint; delta.y = 0;
                if (delta.sqrMagnitude > beat.radius * beat.radius) continue;
                beat.pending = true; beat.playAt = Time.time + beat.delay;
                nextBeatAt = beat.playAt + minimumGap; break;
            }
        }
        void OnDisable() { if (foley != null) foley.unease = 0; }
    }
}
