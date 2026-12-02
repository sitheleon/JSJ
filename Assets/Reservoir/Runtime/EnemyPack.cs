using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// Groups enemies into a horde: when any member sees the player, every living member
    /// joins the chase, and the pack keeps chasing as long as one member still has sight.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyPack : MonoBehaviour
    {
        [SerializeField] private EnemyAI[] members = new EnemyAI[0];
        [SerializeField, Min(.05f)] private float shareInterval = .25f;
        [SerializeField, Min(1f)] private float alertRadius = 30f;

        private float nextShareAt;

        public EnemyAI[] Members => members;

        public void SetMembers(EnemyAI[] value) => members = value ?? new EnemyAI[0];

        private void Update()
        {
            if (Time.time < nextShareAt || members == null) return;
            nextShareAt = Time.time + shareInterval;

            EnemyAI spotter = null;
            float latest = float.NegativeInfinity;
            foreach (var member in members)
            {
                if (member == null || !member.isActiveAndEnabled || !member.IsHunting) continue;
                if (member.LastSeenAt > latest)
                {
                    latest = member.LastSeenAt;
                    spotter = member;
                }
            }
            if (spotter == null) return;

            float radiusSqr = alertRadius * alertRadius;
            foreach (var member in members)
            {
                if (member == null || member == spotter || !member.isActiveAndEnabled) continue;
                if ((member.transform.position - spotter.transform.position).sqrMagnitude > radiusSqr) continue;
                member.Alert(latest);
            }
        }
    }
}
