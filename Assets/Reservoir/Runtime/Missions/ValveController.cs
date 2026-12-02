using System;
using System.Collections;
using UnityEngine;

namespace Reservoir
{
    // Persistent fixtures use the same ray, E key, distance and HUD as recovery pickups.
    public interface IPersistentInteractable : IInteractable { }
    public enum ValveState { Open, Closed }

    [DisallowMultipleComponent]
    public sealed class ValveController : MonoBehaviour, IPersistentInteractable
    {
        [SerializeField] private string valveLabel = "밸브 A";
        [SerializeField] private Transform handle;
        [SerializeField] private MissionManager mission;
        [SerializeField] private CombatHUD hud;
        [SerializeField] private TMPro.TMP_Text statusText;
        [SerializeField, Min(.1f)] private float turnDuration = .7f;
        public event Action<ValveController> Closed;
        public ValveState State { get; private set; }
        public bool IsClosed => State == ValveState.Closed;
        public bool IsTurning { get; private set; }
        public Transform Handle => handle;
        public GameObject InteractionObject => gameObject;
        public string Prompt => IsClosed ? valveLabel + " : 차단 완료" : IsTurning ? "밸브 조작 중..." : "[E] " + valveLabel + " 차단";
        public bool TryInteract(PlayerHealth health, PlayerHydration hydration, out string result)
        {
            if (IsClosed || IsTurning) { result = IsClosed ? "이미 차단된 밸브입니다." : "밸브 조작 중입니다."; return false; }
            if (mission == null || health != mission.Player || !mission.CanOperate) { result = "급수 제어실을 먼저 조사하십시오."; return false; }
            IsTurning = true;
            result = valveLabel + " 차단 중...";
            StartCoroutine(Turn());
            return true;
        }
        private IEnumerator Turn()
        {
            Quaternion from = handle != null ? handle.localRotation : Quaternion.identity;
            Quaternion to = from * Quaternion.Euler(0f, 0f, 90f);
            for (float elapsed = 0f; elapsed < turnDuration; elapsed += Time.deltaTime)
            {
                if (handle != null) handle.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0, 1, elapsed / turnDuration));
                yield return null;
            }
            if (handle != null) handle.localRotation = to;
            State = ValveState.Closed;
            IsTurning = false;
            if (statusText != null) { statusText.text = valveLabel + "\nCLOSED"; statusText.color = new Color(.45f, 1f, .65f); }
            hud?.ShowItemMessage(valveLabel + " 차단 완료", true);
            Closed?.Invoke(this);
        }
        public void RestoreSavedState(bool closed) { StopAllCoroutines();IsTurning=false;State=closed?ValveState.Closed:ValveState.Open;if(handle!=null)handle.localRotation=Quaternion.Euler(0,0,closed?90:0);if(statusText!=null){statusText.text=valveLabel+(closed?"\nCLOSED":"\nOPEN");statusText.color=closed?new Color(.45f,1,.65f):Color.white;} }
    }
}
