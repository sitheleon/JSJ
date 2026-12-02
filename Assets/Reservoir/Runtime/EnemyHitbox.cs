using UnityEngine;

namespace Reservoir
{
    public enum HitRegion { Body, Head }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class EnemyHitbox : MonoBehaviour
    {
        [SerializeField] private EnemyHealth owner;
        [SerializeField] private HitRegion region;
        public EnemyHealth Owner => owner;
        public HitRegion Region => region;
        public int Damage => region == HitRegion.Head ? 3 : 1;

        private void Awake()
        {
            if (owner == null) owner = GetComponentInParent<EnemyHealth>();
        }

        public bool ApplyHit(Vector3 worldPoint)
        {
            return owner != null && owner.TakeDamage(Damage, region, worldPoint);
        }
    }
}
