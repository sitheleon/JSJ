using System.Collections.Generic;
using UnityEngine;
namespace Reservoir
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class MissionZoneTrigger : MonoBehaviour
    {
        [SerializeField] private MissionManager mission;
        [SerializeField] private MissionStage requiredStage;
        private readonly HashSet<Collider> occupants = new();
        private bool completed;
        private void Awake() => GetComponent<BoxCollider>().isTrigger = true;
        private void OnEnable() { if (mission != null) mission.StageChanged += OnStageChanged; }
        private void OnDisable() { if (mission != null) mission.StageChanged -= OnStageChanged; occupants.Clear(); }
        private void OnTriggerEnter(Collider other)
        {
            if (mission == null || other.GetComponentInParent<PlayerHealth>() != mission.Player) return;
            occupants.Add(other);
            Evaluate();
        }
        private void OnTriggerExit(Collider other) => occupants.Remove(other);
        private void OnStageChanged(MissionStage stage) => Evaluate();
        private void Evaluate()
        {
            var volume = GetComponent<BoxCollider>();
            occupants.RemoveWhere(c => c == null || !c.enabled || !volume.bounds.Intersects(c.bounds));
            if (completed || occupants.Count == 0 || mission.Stage != requiredStage) return;
            completed = true; // Prevent event re-entry before advancing.
            if (!mission.ReachZone(requiredStage, mission.Player)) completed = false;
        }
    }
}