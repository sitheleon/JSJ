using UnityEngine;

namespace Reservoir
{
    [DisallowMultipleComponent]
    public sealed class PickupVisual : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float bobHeight = .08f;
        [SerializeField, Min(0f)] private float bobSpeed = 1.5f;
        [SerializeField, Min(0f)] private float rotationSpeed = 24f;
        [SerializeField] private Light highlight;
        [SerializeField, Min(0f)] private float pulseAmount = .2f;

        private Vector3 startPosition;
        private float baseLightIntensity;

        private void Awake()
        {
            startPosition = transform.localPosition;
            if (highlight == null) highlight = GetComponentInChildren<Light>();
            if (highlight != null) baseLightIntensity = highlight.intensity;
        }

        private void Update()
        {
            float wave = Mathf.Sin(Time.time * bobSpeed);
            transform.localPosition = startPosition + Vector3.up * (wave * bobHeight);
            transform.Rotate(Vector3.up, rotationSpeed * Time.deltaTime, Space.Self);
            if (highlight != null)
                highlight.intensity = baseLightIntensity * (1f + (wave * .5f + .5f) * pulseAmount);
        }
    }
}