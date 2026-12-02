using System.Collections.Generic;
using UnityEngine;

namespace Reservoir
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class WaterZone : MonoBehaviour
    {
        private readonly Dictionary<ReservoirFirstPersonController, HashSet<Collider>> players = new();
        private readonly Dictionary<EnemyAI, HashSet<Collider>> enemies = new();

        private readonly List<ReservoirFirstPersonController> expiredPlayers = new();
        private readonly List<EnemyAI> expiredEnemies = new();

        private void Awake()
        {
            var volume = GetComponent<BoxCollider>();
            volume.isTrigger = true;
        }

        private void LateUpdate()
        {
            var box = GetComponent<BoxCollider>();
            if (box == null || !box.enabled) return;
            Bounds bounds = box.bounds;

            expiredPlayers.Clear();
            foreach (var pair in players)
            {
                pair.Value.RemoveWhere(collider => collider == null || !bounds.Intersects(collider.bounds));
                if (pair.Value.Count == 0) expiredPlayers.Add(pair.Key);
            }
            foreach (var player in expiredPlayers)
            {
                players.Remove(player);
                if (player != null) NotifyPlayer(player, false);
            }

            expiredEnemies.Clear();
            foreach (var pair in enemies)
            {
                pair.Value.RemoveWhere(collider => collider == null || !bounds.Intersects(collider.bounds));
                if (pair.Value.Count == 0) expiredEnemies.Add(pair.Key);
            }
            foreach (var enemy in expiredEnemies)
            {
                enemies.Remove(enemy);
                if (enemy != null) enemy.SetWaterOccupancy(this, false);
            }
        }

        private void NotifyPlayer(ReservoirFirstPersonController player, bool inside)
        {
            player.SetWaterZone(this, inside);
            var hydration = player.GetComponent<PlayerHydration>();
            if (hydration != null) hydration.SetWaterZone(this, inside);
        }

        private void OnTriggerEnter(Collider other)
        {
            var player = other.GetComponentInParent<ReservoirFirstPersonController>();
            if (player != null)
            {
                if (!players.TryGetValue(player, out var contacts))
                {
                    contacts = new HashSet<Collider>();
                    players.Add(player, contacts);
                    NotifyPlayer(player, true);
                }
                contacts.Add(other);
                return;
            }

            var enemy = other.GetComponentInParent<EnemyAI>();
            if (enemy == null || enemies.TryGetValue(enemy, out var existing) && !existing.Add(other)) return;
            if (existing == null)
            {
                existing = new HashSet<Collider>();
                enemies.Add(enemy, existing);
            }
            existing.Add(other);
            if (existing.Count == 1) enemy.SetWaterOccupancy(this, true);
        }

        private void OnTriggerExit(Collider other)
        {
            var player = other.GetComponentInParent<ReservoirFirstPersonController>();
            if (player != null && players.TryGetValue(player, out var playerContacts))
            {
                playerContacts.Remove(other);
                if (playerContacts.Count == 0)
                {
                    players.Remove(player);
                    NotifyPlayer(player, false);
                }
                return;
            }

            var enemy = other.GetComponentInParent<EnemyAI>();
            if (enemy == null || !enemies.TryGetValue(enemy, out var contacts)) return;
            contacts.Remove(other);
            if (contacts.Count == 0)
            {
                enemies.Remove(enemy);
                enemy.SetWaterOccupancy(this, false);
            }
        }

        private void OnDisable()
        {
            foreach (var player in players.Keys)
                if (player != null) player.SetWaterZone(this, false);
            foreach (var enemy in enemies.Keys)
                if (enemy != null) enemy.SetWaterOccupancy(this, false);
            players.Clear();
            enemies.Clear();
        }

        private void OnDrawGizmosSelected()
        {
            var box = GetComponent<BoxCollider>();
            if (box == null) return;
            Gizmos.color = new Color(.1f, .75f, .9f, .35f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(box.center, box.size);
        }
    }
}
