using UnityEngine;
using UnityEngine.InputSystem;

namespace Reservoir
{
    /// <summary>Hand torch on the player camera. F toggles.</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerFlashlight : MonoBehaviour
    {
        public Light torch;
        public bool startOn = true;
        [Min(0f)] public float intensity = 5f;
        [Min(1f)] public float range = 22f;
        public AudioSource clickSource;
        ReservoirFirstPersonController movement;

        public bool IsOn => torch != null && torch.enabled;

        void Awake()
        {
            movement = GetComponent<ReservoirFirstPersonController>();
            if (torch == null)
            {
                var cam = movement != null ? movement.PlayerCamera : GetComponentInChildren<Camera>();
                var go = new GameObject("Flashlight");
                go.transform.SetParent(cam != null ? cam.transform : transform, false);
                go.transform.localPosition = new Vector3(.18f, -.12f, .1f);
                go.transform.localRotation = Quaternion.Euler(1.5f, -1.5f, 0);
                torch = go.AddComponent<Light>();
            }
            torch.type = LightType.Spot;
            torch.spotAngle = 58f;
            torch.innerSpotAngle = 22f;
            torch.range = range;
            torch.intensity = intensity;
            torch.color = new Color(1f, .95f, .86f);
            torch.shadows = LightShadows.Soft;
            torch.shadowStrength = .9f;
            torch.shadowNearPlane = .2f;
            torch.enabled = startOn;
        }

        void Update()
        {
            var k = Keyboard.current;
            if (k == null || movement == null || !movement.InputCaptured) return;
            if (k.fKey.wasPressedThisFrame)
            {
                torch.enabled = !torch.enabled;
                if (clickSource != null) clickSource.Play();
            }
        }
    }
}
