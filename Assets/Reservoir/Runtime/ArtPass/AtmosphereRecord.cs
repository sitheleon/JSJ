using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// Placed by STEP 15 on its root object. Stores the light / fog values it overrode so the pass can be re-run or undone.
    /// Data only; does nothing at runtime.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AtmosphereRecord : MonoBehaviour
    {
        public Light[] lights = new Light[0];
        public float[] ranges = new float[0];
        public float[] intensities = new float[0];
        public bool fog;
        public FogMode fogMode;
        public Color fogColor, ambientLight;
        public float fogDensity, cameraFar;
        public Camera playerCamera;

        public void Restore()
        {
            for (int i = 0; i < lights.Length; i++)
                if (lights[i] != null) { lights[i].range = ranges[i]; lights[i].intensity = intensities[i]; }
            RenderSettings.fog = fog;
            RenderSettings.fogMode = fogMode;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;
            RenderSettings.ambientLight = ambientLight;
            if (playerCamera != null && cameraFar > 0) playerCamera.farClipPlane = cameraFar;
        }
    }
}
