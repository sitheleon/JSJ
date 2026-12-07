using UnityEngine;

namespace Reservoir
{
    /// <summary>Ripples (and a little spray) under anything that wades: the player and the residents.</summary>
    [DisallowMultipleComponent]
    public sealed class WaterWader : MonoBehaviour
    {
        public float stride = .55f, strength = 1f, idleInterval = 1.8f;
        public int droplets = 4;
        EnemyHealth enemyHealth; Vector3 last; float idleAt;
        public bool InWater { get; private set; }

        void Awake() { enemyHealth = GetComponent<EnemyHealth>(); }
        void OnEnable() { last = transform.position; }

        void Update()
        {
            if (enemyHealth != null && enemyHealth.IsDead) { InWater = false; return; }
            var pos = transform.position;
            InWater = WaterSurface.TryGetSurface(pos, .15f, 1.4f, out float h);
            if (!InWater) { last = pos; return; }
            var delta = pos - last; delta.y = 0;
            float moved = delta.magnitude;
            if (moved >= stride)
            {
                float speed = moved / Mathf.Max(Time.deltaTime, 1e-3f);
                var at = new Vector3(pos.x, h, pos.z) + delta.normalized * .15f;
                WaterRipples.Emit(at, strength * Mathf.Clamp(.5f + moved, .6f, 1.4f));
                WaterRipples.Splash(at, droplets, Mathf.Clamp(.6f + speed * .12f, .7f, 1.8f), .7f);
                last = pos; idleAt = Time.time + idleInterval;
            }
            else if (Time.time >= idleAt)
            {
                WaterRipples.Emit(new Vector3(pos.x, h, pos.z), strength * .3f);
                idleAt = Time.time + idleInterval * Random.Range(.8f, 1.3f);
            }
        }
    }
}
