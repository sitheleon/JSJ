using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// Placed by STEP 13 on each imported environment root. Remembers which blockout shell renderers
    /// (floor / ceiling / side walls) were hidden behind the model so the pass can restore them.
    /// The hidden objects keep their colliders, so gameplay and the baked NavMesh are unchanged.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnvironmentShellHidden : MonoBehaviour
    {
        public Renderer[] hiddenRenderers = new Renderer[0];
        /// <summary>Renderers the pass switched on (e.g. a cover cube under a broken prop); switched off again on restore.</summary>
        public Renderer[] shownRenderers = new Renderer[0];
        /// <summary>Solid colliders of hidden dressing props (the model's own colliders replace them); re-enabled on restore.</summary>
        public Collider[] disabledColliders = new Collider[0];

        public void Restore()
        {
            foreach (var r in hiddenRenderers)
                if (r != null) r.enabled = true;
            foreach (var r in shownRenderers)
                if (r != null) r.enabled = false;
            foreach (var c in disabledColliders)
                if (c != null) c.enabled = true;
            hiddenRenderers = new Renderer[0];
            shownRenderers = new Renderer[0];
            disabledColliders = new Collider[0];
        }
    }
}
