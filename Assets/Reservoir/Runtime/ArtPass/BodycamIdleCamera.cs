using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// A body camera worn by someone standing still: slow breathing rise and fall, hand-held drift,
    /// and an occasional small shift of weight. Used on the main menu camera.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BodycamIdleCamera : MonoBehaviour
    {
        [Range(0f, 2f)] public float intensity = 1f;
        public float breathRate = .23f, breathHeight = .012f, drift = .6f;

        Vector3 basePos;
        Quaternion baseRot;
        float seed, shiftAt, shiftT = 1f;
        Vector3 shiftFrom, shiftTo, shift;

        void Awake()
        {
            basePos = transform.localPosition;
            baseRot = transform.localRotation;
            seed = Random.value * 50f;
            shiftAt = Time.unscaledTime + Random.Range(4f, 8f);
        }

        void LateUpdate()
        {
            float t = Time.unscaledTime;
            float breath = Mathf.Sin(t * breathRate * Mathf.PI * 2f);
            float n = t * .22f + seed;

            if (t > shiftAt) { shiftFrom = shift; shiftTo = new Vector3(Random.Range(-1f, 1f), Random.Range(-1.6f, 1.6f), Random.Range(-1.2f, 1.2f)); shiftT = 0f; shiftAt = t + Random.Range(5f, 10f); }
            if (shiftT < 1f) { shiftT = Mathf.Min(1f, shiftT + Time.unscaledDeltaTime / .9f); shift = Vector3.Lerp(shiftFrom, shiftTo, Mathf.SmoothStep(0f, 1f, shiftT)); }

            var rot = new Vector3(
                (Mathf.PerlinNoise(n, 1.3f) - .5f) * 2f * drift + breath * .35f,
                (Mathf.PerlinNoise(2.7f, n) - .5f) * 2f * drift,
                (Mathf.PerlinNoise(n, n + 4f) - .5f) * 1.2f * drift) + shift;
            transform.localPosition = basePos + new Vector3(0f, breath * breathHeight, 0f) * intensity;
            transform.localRotation = baseRot * Quaternion.Euler(rot * intensity);
        }
    }
}
