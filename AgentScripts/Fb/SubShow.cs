using UnityEngine; using Reservoir;
var gsm = GameStateManager.Instance; if (gsm != null && gsm.State != ReservoirGameState.Playing) gsm.SetState(ReservoirGameState.Playing);
var s = Object.FindAnyObjectByType<StorySubtitles>(); s.PlayOnce("probe2_" + Time.frameCount, "물이 차오르고 있다. 서둘러 급수 밸브를 찾아야 한다.");
Object.FindAnyObjectByType<CombatHUD>().ShowItemMessage("물병 사용: 수분 +35", true);
var panel = (GameObject)new UnityEditor.SerializedObject(s).FindProperty("panel").objectReferenceValue;
return "panel active " + panel.activeInHierarchy;
