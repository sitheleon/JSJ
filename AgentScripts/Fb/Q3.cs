using UnityEngine; using Reservoir; using UnityEditor;
var s = Object.FindAnyObjectByType<StorySubtitles>(FindObjectsInactive.Include);
s.PlayOnce("t2_" + Time.frameCount, "자막 테스트 라인");
var so = new SerializedObject(s); var panel = (GameObject)so.FindProperty("panel").objectReferenceValue; var label = (TMPro.TMP_Text)so.FindProperty("label").objectReferenceValue;
var t = panel.transform; string path = t.name; bool act = true; while (t.parent != null) { t = t.parent; path = t.name + (t.gameObject.activeSelf ? "" : "(OFF)") + "/" + path; }
var cg = panel.GetComponentInParent<CanvasGroup>();
var c = panel.GetComponentInParent<Canvas>();
return $"{path} active {panel.activeInHierarchy} label '{label.text}' color {label.color} cg {(cg ? cg.alpha.ToString() + " " + cg.name : "-")} canvas {c?.name} enabled {c?.enabled} sort {c?.sortingOrder} mode {c?.renderMode} subsEnabled {s.isActiveAndEnabled} rect {((RectTransform)panel.transform).anchoredPosition}";
