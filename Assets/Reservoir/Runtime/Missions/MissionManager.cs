using System;
using System.Linq;
using UnityEngine;

namespace Reservoir
{
    public enum MissionStage { Investigate, CrossReservoir, FindControlRoom, CloseValves, StopPump, Escape, Complete }

    [DisallowMultipleComponent]
    public sealed class MissionManager : MonoBehaviour
    {
        [SerializeField] private PlayerHealth player;
        [SerializeField] private ValveController[] valves;
        [SerializeField] private MainPumpController pump;
        [SerializeField] private StorySubtitles subtitles;
        public event Action<MissionStage> StageChanged;
        public event Action<int> ValveCountChanged;
        public MissionStage Stage { get; private set; }
        public PlayerHealth Player => player;
        public int ClosedValveCount => valves == null ? 0 : valves.Where(v => v != null && v.IsClosed).Distinct().Count();
        public bool AllValvesClosed => valves != null && valves.Length == 2 && valves.All(v => v != null && v.IsClosed) && valves.Distinct().Count() == 2;
        public bool CanOperate => player != null && !player.IsDead && Stage == MissionStage.CloseValves;
        public bool CanStopPump => player != null && !player.IsDead && Stage == MissionStage.StopPump && AllValvesClosed;
        public bool CanEscape => player != null && !player.IsDead && Stage == MissionStage.Escape && pump != null && !pump.IsRunning;
        private bool ownsPause;
        private float previousTimeScale;
        private static readonly string[] Objectives = {
            "지하 급수시설을 조사하십시오.", "임시 저류실을 확인하고 지하 2층으로 내려가십시오.",
            "급수 제어실을 찾으십시오.", "급수 밸브 2개를 차단하십시오.",
            "메인 급수 펌프를 정지하십시오.", "비상 출입구로 탈출하십시오.", "탈출 성공"
        };
        private string objectiveOverride;
        /// <summary>Raised when the objective text changes without a stage change (exit keypad / hold-out).</summary>
        public event Action ObjectiveChanged;
        public string Objective => !string.IsNullOrEmpty(objectiveOverride) && Stage < MissionStage.Complete ? objectiveOverride : Objectives[(int)Stage];
        public void SetObjectiveOverride(string text) { if (objectiveOverride == text) return; objectiveOverride = text; ObjectiveChanged?.Invoke(); }

        private void OnEnable()
        {
            if (valves != null) foreach (var valve in valves.Where(v => v != null).Distinct()) valve.Closed += OnValveClosed;
            if (pump != null) pump.Stopped += OnPumpStopped;
        }
        private void Start()
        {
            StageChanged?.Invoke(Stage);
            subtitles?.PlayOnce("start", "단수 신고가 계속 들어왔던 곳이 여기인가...");
        }
        private void OnDisable()
        {
            if (valves != null) foreach (var valve in valves.Where(v => v != null).Distinct()) valve.Closed -= OnValveClosed;
            if (pump != null) pump.Stopped -= OnPumpStopped;
        }
        public bool ReachZone(MissionStage required, PlayerHealth visitor)
        {
            if (visitor != player || visitor == null || visitor.IsDead || Stage != required ||
                required > MissionStage.FindControlRoom) return false;
            Advance();
            if (required == MissionStage.Investigate) subtitles?.PlayOnce("water", "이 물... 색이 이상한데?");
            if (required == MissionStage.FindControlRoom) subtitles?.PlayOnce("control", "여기서 공급을 차단할 수 있을 것 같아.");
            return true;
        }
        private void OnValveClosed(ValveController valve)
        {
            ValveCountChanged?.Invoke(ClosedValveCount);
            if (Stage == MissionStage.CloseValves && AllValvesClosed) Advance();
        }
        private void OnPumpStopped()
        {
            if (Stage != MissionStage.StopPump || !AllValvesClosed) return;
            Advance();
            subtitles?.PlayOnce("pump", "됐다. 이제 여기서 나가야 해.");
        }
        public bool TryEscape(PlayerHealth visitor)
        {
            if (visitor != player || !CanEscape) return false;
            Advance();
            subtitles?.Clear();
            if(GameStateManager.Instance!=null && GameStateManager.Instance.gameObject.scene==gameObject.scene) return true;
            var movement = player.GetComponent<ReservoirFirstPersonController>();
            movement.SetCursorCaptured(false);
            movement.enabled = false;
            player.GetComponent<PlayerInteractor>().enabled = false;
            player.GetComponent<PlayerWeapon>().enabled = false;
            previousTimeScale = Time.timeScale;
            ownsPause = true;
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return true;
        }
        private void Advance()
        {
            Stage = (MissionStage)((int)Stage + 1);
            StageChanged?.Invoke(Stage);
        }
        private void OnDestroy() { if (ownsPause) Time.timeScale = previousTimeScale; }
        public void RestoreSavedStage(MissionStage value) { Stage=(MissionStage)Mathf.Clamp((int)value,0,(int)MissionStage.Escape);ValveCountChanged?.Invoke(ClosedValveCount);StageChanged?.Invoke(Stage); }
    }
}

