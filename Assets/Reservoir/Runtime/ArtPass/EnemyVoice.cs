using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// A resident's voice and body: low breathing growls while idle, a snarl when it starts hunting,
    /// wet dragging footsteps while moving, and a falling death groan. Attack / hit cues stay on EnemyPresentation.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyVoice : MonoBehaviour
    {
        public EnemyAI ai;
        public EnemyHealth health;
        public AudioSource voice, feet;
        public AudioClip[] idle, alert, steps;
        public AudioClip death;
        public float stride = .85f;
        [Tooltip("Shortest time between two footfalls. A sprinting resident covers several strides a second; without this the steps run together into a machine-gun rattle.")]
        public float minStepInterval = .28f;
        public Vector2 idleGap = new Vector2(4f, 10f);

        float nextIdle, travelled, lastStep;
        EnemyState lastState;
        bool dead;
        Vector3 lastPos;

        void OnEnable() { if (health != null) health.Died += OnDied; lastPos = transform.position; nextIdle = Time.time + Random.Range(1f, idleGap.y); }
        void OnDisable() { if (health != null) health.Died -= OnDied; }

        void OnDied()
        {
            if (dead) return; dead = true;
            if (voice != null && death != null) { voice.Stop(); voice.pitch = Random.Range(.9f, 1.05f); voice.PlayOneShot(death, 1f); }
        }

        void Update()
        {
            if (dead || ai == null) return;
            var state = ai.State;
            if (state != lastState)
            {
                if (state == EnemyState.Chase && (lastState == EnemyState.Idle || lastState == EnemyState.Lured)) Say(alert, 1f);
                else if (state == EnemyState.Lured) { busyUntil = 0f; Say(idle, 1f); nextIdle = Time.time + Random.Range(idleGap.x, idleGap.y) * .6f; }   // turned toward the light: an audible tell that the lure took
                lastState = state;
            }
            if (Time.time > nextIdle)
            {
                Say(idle, state == EnemyState.Idle ? .55f : .8f);
                nextIdle = Time.time + Random.Range(idleGap.x, idleGap.y) * (ai.IsHunting ? .5f : 1f);
            }

            var p = transform.position; var d = p - lastPos; d.y = 0; lastPos = p;
            travelled += d.magnitude;
            if (travelled > stride && Time.time - lastStep >= minStepInterval && feet != null && steps != null && steps.Length > 0)
            {
                travelled = 0; lastStep = Time.time;
                feet.pitch = Random.Range(.88f, 1.08f);
                feet.PlayOneShot(steps[Random.Range(0, steps.Length)], ai.IsInWater ? .9f : .6f);
            }
        }

        void Say(AudioClip[] set, float vol)
        {
            if (voice == null || set == null || set.Length == 0 || Time.time < busyUntil) return;
            voice.pitch = Random.Range(.88f, 1.08f);
            var clip = set[Random.Range(0, set.Length)];
            voice.PlayOneShot(clip, vol);
            busyUntil = Time.time + clip.length / voice.pitch;
        }

        float busyUntil;
    }
}
