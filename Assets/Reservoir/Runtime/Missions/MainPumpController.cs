using System;
using UnityEngine;
namespace Reservoir
{
    [DisallowMultipleComponent]
    public sealed class MainPumpController : MonoBehaviour, IPersistentInteractable
    {
        [SerializeField] private MissionManager mission;
        [SerializeField] private Light[] controlLights;
        [SerializeField] private GameObject runningIndicator;
        [SerializeField] private GameObject stoppedIndicator;
        [SerializeField] private Transform switchHandle;
        [SerializeField] private TMPro.TMP_Text statusText;
        public event Action Stopped;
        public bool IsRunning { get; private set; } = true;
        public string Prompt => IsRunning ? "[E] 메인 급수 펌프 정지" : "메인 펌프 : OFF";
        public GameObject InteractionObject => gameObject;
        public bool TryInteract(PlayerHealth health, PlayerHydration hydration, out string result)
        {
            if (!IsRunning) { result = "메인 펌프는 이미 정지되었습니다."; return false; }
            if (mission == null || !mission.AllValvesClosed) { result = "모든 급수 밸브를 먼저 차단해야 합니다."; return false; }
            if (health != mission.Player || !mission.CanStopPump) { result = "현재 목표를 먼저 완료하십시오."; return false; }
            IsRunning = false;
            if (switchHandle != null) switchHandle.localRotation = Quaternion.Euler(0, 0, -35);
            if (runningIndicator != null) runningIndicator.SetActive(false);
            if (stoppedIndicator != null) stoppedIndicator.SetActive(true);
            if (statusText != null) { statusText.text = "MAIN PUMP\nOFF / 공급 차단"; statusText.color = Color.cyan; }
            if (controlLights != null) foreach (var light in controlLights)
                if (light != null) { light.color = new Color(.35f, .8f, 1f); light.intensity = 1.6f; }
            // Residual floodwater remains hazardous. Never disable a WaterZone here.
            result = "급수 공급이 차단되었습니다. 비상 출입구로 이동하십시오.";
            Stopped?.Invoke();
            return true;
        }
        public void RestoreSavedState(bool running) { IsRunning=running;if(switchHandle!=null)switchHandle.localRotation=Quaternion.Euler(0,0,running?35:-35);if(runningIndicator!=null)runningIndicator.SetActive(running);if(stoppedIndicator!=null)stoppedIndicator.SetActive(!running);if(statusText!=null)statusText.text=running?"MAIN PUMP\nON / 공급 중":"MAIN PUMP\nOFF / 공급 차단";if(!running&&controlLights!=null)foreach(var light in controlLights)if(light!=null){light.color=new Color(.35f,.8f,1);light.intensity=1.6f;} }
    }
}
