using System.Collections;
using TMPro;
using UnityEngine;
namespace Reservoir
{
    [DisallowMultipleComponent]
    public sealed class MissionHUD : MonoBehaviour
    {
        [SerializeField] private MissionManager mission;
        [SerializeField] private TMP_Text objective;
        [SerializeField] private TMP_Text valveCount;
        [SerializeField] private RectTransform objectivePanel;
        [SerializeField] private GameObject successPanel;
        private Coroutine emphasis;
        public bool SuccessVisible => successPanel != null && successPanel.activeSelf;
        public string ObjectiveLabel => objective.text;
        public string ValveLabel => valveCount.text;
        private void OnEnable()
        {
            if (mission == null) return;
            mission.StageChanged += RefreshStage;
            mission.ValveCountChanged += RefreshCount;
            RefreshStage(mission.Stage);
        }
        private void OnDisable()
        {
            if (mission == null) return;
            mission.StageChanged -= RefreshStage;
            mission.ValveCountChanged -= RefreshCount;
            if (emphasis != null) StopCoroutine(emphasis);
            objectivePanel.localScale = Vector3.one;
        }
        private void RefreshStage(MissionStage stage)
        {
            objective.text = mission.Objective;
            RefreshCount(mission.ClosedValveCount);
            successPanel.SetActive(stage == MissionStage.Complete);
            if (emphasis != null) StopCoroutine(emphasis);
            emphasis = StartCoroutine(Emphasize());
        }
        private void RefreshCount(int count)
        {
            valveCount.text = "VALVES CLOSED   " + count + " / 2";
            valveCount.gameObject.SetActive(mission.Stage >= MissionStage.CloseValves && mission.Stage < MissionStage.Complete);
        }
        private IEnumerator Emphasize()
        {
            for (float t = 0; t < .65f; t += Time.unscaledDeltaTime)
            {
                float pulse = Mathf.Sin(t / .65f * Mathf.PI);
                objectivePanel.localScale = Vector3.one * (1f + .025f * pulse);
                objective.color = Color.Lerp(Color.white, new Color(.4f, 1f, .8f), pulse);
                yield return null;
            }
            objectivePanel.localScale = Vector3.one;
            objective.color = Color.white;
            emphasis = null;
        }
    }
}