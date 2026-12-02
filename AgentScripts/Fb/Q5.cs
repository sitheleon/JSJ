using UnityEngine; using Reservoir; using UnityEditor;
var s = Object.FindAnyObjectByType<StorySubtitles>(FindObjectsInactive.Include);
s.Clear(); var so = new SerializedObject(s); var panel = (GameObject)so.FindProperty("panel").objectReferenceValue; var label = (TMPro.TMP_Text)so.FindProperty("label").objectReferenceValue;
panel.SetActive(true); label.text = "바닥에 물이 차 있어... 단수라면서?";
Object.FindAnyObjectByType<CombatHUD>().ShowItemMessage("물속에서는 느려지고 목이 더 빨리 마릅니다. 놈들은 물속에서 훨씬 빨라집니다.", true);
return "ok";
