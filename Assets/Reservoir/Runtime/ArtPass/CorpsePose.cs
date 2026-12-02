using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// Inert resident body (incident site 4): lies where the editor bake (CorpseBake) left it, or plays the death
    /// state to its end on load when there is no baked pose, and keeps water running out of the mouth.
    /// </summary>
    public sealed class CorpsePose : MonoBehaviour
    {
        public ParticleSystem mouthWater;
        [Tooltip("Head bone of the visible body (set by the bake).")] public Transform head;
        [Tooltip("The pose was baked in the editor: never let an Animator overwrite it.")] public bool baked;
        static readonly int DeadId = Animator.StringToHash("Dead");

        void Start()
        {
            if (baked)
            {
                foreach (var a in GetComponentsInChildren<Animator>(true)) a.enabled = false;
            }
            else
            {
                var animator = GetComponentInChildren<Animator>();
                if (animator != null && animator.runtimeAnimatorController != null)
                {
                    foreach (var p in animator.parameters)
                        if (p.nameHash == DeadId && p.type == AnimatorControllerParameterType.Bool) animator.SetBool(DeadId, true);
                    for (int i = 0; i < 60; i++) animator.Update(.1f);
                    animator.enabled = false;
                }
            }
            if (mouthWater == null) return;
            var h = head;
            if (h == null) foreach (var t in GetComponentsInChildren<Transform>())
                if (t.name.EndsWith("Head") || t.name.EndsWith(":Head")) { h = t; break; }
            if (h != null) mouthWater.transform.position = h.position + h.up * .1f + Vector3.up * .05f;
            mouthWater.Play();
        }
    }
}
