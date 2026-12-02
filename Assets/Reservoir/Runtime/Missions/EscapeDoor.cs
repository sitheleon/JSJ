using System.Collections;
using UnityEngine;
namespace Reservoir
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class EscapeDoor : MonoBehaviour
    {
        [SerializeField] private MissionManager mission;
        [SerializeField] private CombatHUD hud;
        [SerializeField] private Transform door;
        [SerializeField] private Collider blocker;
        [SerializeField] private UnityEngine.AI.NavMeshObstacle obstacle;
        [SerializeField] private TMPro.TMP_Text statusText;
        [Tooltip("Final level: the door never opens by itself; the exit keypad starts a timed opening (ExitSequence).")]
        [SerializeField] private bool requireCode;
        [SerializeField, Min(.1f)] private float liftHeight = 3.4f;
        private bool opening;
        private Vector3 closedPosition;
        public bool IsOpen { get; private set; }
        public bool RequiresCode => requireCode;
        public bool IsOpening => opening && !IsOpen;
        /// <summary>0 closed … 1 fully open.</summary>
        public float Progress { get; private set; }
        private void Awake()
        {
            GetComponent<BoxCollider>().isTrigger = true;
            if (door != null) closedPosition = door.localPosition;
        }
        private void OnEnable() { if (mission != null) mission.StageChanged += OnStageChanged; }
        private void OnDisable() { if (mission != null) mission.StageChanged -= OnStageChanged; }
        private void OnStageChanged(MissionStage stage) { if (stage == MissionStage.Escape && !requireCode) Unlock(); }
        private void OnTriggerEnter(Collider other)
        {
            if (mission == null || other.GetComponentInParent<PlayerHealth>() != mission.Player) return;
            if (!mission.CanEscape && !IsOpen) hud.ShowItemMessage("급수 공급을 먼저 차단해야 합니다.", false);
            else if (requireCode && !IsOpen) hud.ShowItemMessage(opening ? "출입구가 열리는 중입니다... 버티십시오." : "출입구가 잠겨 있습니다. 옆의 비밀번호 입력기를 사용하십시오.", false);
            else Unlock();
        }
        private void Unlock()
        {
            if (opening || IsOpen || !mission.CanEscape) return;
            opening = true;
            StartCoroutine(Open(1f, 0f));
        }
        /// <summary>Starts a slow opening: the shutter creeps up over <paramref name="seconds"/>, passable only at the end.</summary>
        public bool BeginTimedOpen(float seconds)
        {
            if (opening || IsOpen || mission == null || !mission.CanEscape) return false;
            opening = true;
            StartCoroutine(Open(seconds, .78f));
            return true;
        }
        /// <param name="crawl">Fraction of the lift spent creeping (first 95 % of the time), so it is clearly not open yet.</param>
        private IEnumerator Open(float seconds, float crawl)
        {
            if (statusText != null && seconds > 1f) { statusText.text = "UNLOCKING"; statusText.color = new Color(1f, .7f, .2f); }
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float k = t / seconds;
                // crawl: the shutter grinds up a little (still shut) for most of the time, then lifts fully at the end
                float lift = crawl > 0f ? (k < .95f ? Mathf.Lerp(0f, .18f, k / .95f) : Mathf.Lerp(.18f, 1f, Mathf.SmoothStep(0, 1, (k - .95f) / .05f))) : Mathf.SmoothStep(0, 1, k);
                Progress = k;
                if (door != null) door.localPosition = closedPosition + Vector3.up * (liftHeight * lift);
                yield return null;
            }
            Progress = 1f;
            if (door != null) door.localPosition = closedPosition + Vector3.up * liftHeight;
            if (blocker != null) blocker.enabled = false;
            if (obstacle != null) obstacle.enabled = false;
            IsOpen = true;
            if (statusText != null) { statusText.text = "EXIT / 개방"; statusText.color = Color.green; }
        }
    }
}
