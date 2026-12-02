using UnityEngine;
namespace Reservoir
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class EscapeTrigger : MonoBehaviour
    {
        [SerializeField] private MissionManager mission;
        [SerializeField] private EscapeDoor door;
        [SerializeField] private CombatHUD hud;
        private void Awake() => GetComponent<BoxCollider>().isTrigger = true;
        private void OnTriggerEnter(Collider other)
        {
            var player = other.GetComponentInParent<PlayerHealth>();
            if (mission == null || player != mission.Player) return;
            if (door != null && door.IsOpen && mission.TryEscape(player)) return;
            if (mission.Stage == MissionStage.Complete) return;
            if (door != null && door.RequiresCode && mission.CanEscape) hud.ShowItemMessage(door.IsOpening ? "출입구가 열리는 중입니다... 버티십시오." : "출입구가 잠겨 있습니다. 옆의 비밀번호 입력기를 사용하십시오.", false);
            else hud.ShowItemMessage("급수 공급을 먼저 차단해야 합니다.", false);
        }
    }
}