using UnityEngine;

namespace Reservoir
{
    /// <summary>Ceiling drips: now and then a drop lands on a water surface at one of its points.</summary>
    [DisallowMultipleComponent]
    public sealed class WaterDrips : MonoBehaviour
    {
        public Vector3[] points = new Vector3[0];
        public Vector2 interval = new Vector2(1.2f, 3.5f);
        float[] nextAt;

        void Start() { nextAt = new float[points.Length]; for (int i = 0; i < nextAt.Length; i++) nextAt[i] = Time.time + Random.Range(0f, interval.y); }

        void Update()
        {
            for (int i = 0; i < points.Length; i++)
            {
                if (Time.time < nextAt[i]) continue;
                nextAt[i] = Time.time + Random.Range(interval.x, interval.y);
                var p = points[i];
                // Only where there is water right now (follows a rising flood). A drip point over a floor that is still
                // dry (the B3 flood before it starts) used to throw splash droplets up out of bare concrete.
                if (!WaterSurface.TryGetSurface(p + Vector3.down * .3f, .5f, 1f, out float h)) continue;
                p.y = h;
                WaterRipples.Emit(p, .55f);
                WaterRipples.Splash(p, 2, .9f, .25f);
            }
        }
    }
}
