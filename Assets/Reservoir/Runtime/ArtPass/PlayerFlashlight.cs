using UnityEngine;
using UnityEngine.InputSystem;

namespace Reservoir
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(130)]
    public sealed class PlayerFlashlight : MonoBehaviour
    {
        public Light torch;
        public bool startOn = true;
        [Tooltip("False: the player has to pick the flashlight up first (FlashlightPickup).")] public bool owned = true;
        public bool Owned => owned;
        [Min(0f)] public float intensity = 3.8f;
        [Min(1f)] public float range = 19f;
        [Range(20f,90f)] public float beamAngle = 62f;
        [Range(5f,60f)] public float hotSpotAngle = 27f;
        [Range(0f,5f)] public float beamInertia = 2.2f;
        public AudioSource clickSource;
        ReservoirFirstPersonController movement;
        Transform cameraTransform;
        Quaternion beamRotation;
        void Awake()
        {
            movement = GetComponent<ReservoirFirstPersonController>();
            var cam = movement != null ? movement.PlayerCamera : GetComponentInChildren<Camera>();
            cameraTransform = cam != null ? cam.transform : transform;
            if (torch == null)
            {
                var go = new GameObject("Flashlight"); go.transform.SetParent(cameraTransform,false);
                go.transform.localPosition = new Vector3(.16f,-.13f,.09f);
                torch = go.AddComponent<Light>();
            }
            torch.type = LightType.Spot; torch.spotAngle = beamAngle; torch.innerSpotAngle = Mathf.Min(hotSpotAngle,beamAngle);
            torch.range = range; torch.intensity = intensity; torch.color = new Color(1f,.955f,.88f);
            torch.shadows = LightShadows.Soft; torch.shadowStrength = .95f; torch.shadowNearPlane = .08f;
            torch.shadowBias = .035f; torch.shadowNormalBias = .12f; torch.enabled = startOn && owned;
            beamRotation = cameraTransform.rotation;
        }
        void Update()
        {
            var k=Keyboard.current;
            if(k==null || movement==null || !movement.InputCaptured)return;
            if(owned && k.fKey.wasPressedThisFrame){torch.enabled=!torch.enabled;if(clickSource!=null)clickSource.Play();}
        }
        /// <summary>Gives the player the flashlight and optionally switches it on.</summary>
        public void Grant(bool switchOn)
        {
            owned = true;
            if (torch != null && switchOn) { torch.enabled = true; if (clickSource != null) clickSource.Play(); }
        }
        void LateUpdate()
        {
            if(torch==null || cameraTransform==null)return;
            var target=cameraTransform.rotation*Quaternion.Euler(1.2f,-.7f,0);
            if(Quaternion.Angle(beamRotation,target)>45f)beamRotation=target;
            else beamRotation=Quaternion.Slerp(beamRotation,target,1f-Mathf.Exp(-Time.deltaTime*11f));
            var limited=Quaternion.RotateTowards(target,beamRotation,beamInertia);
            torch.transform.rotation=limited;
        }
    }
}
