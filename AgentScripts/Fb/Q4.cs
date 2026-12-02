using UnityEngine; using Reservoir; using UnityEditor; using System.Text;
var s = Object.FindAnyObjectByType<StorySubtitles>(FindObjectsInactive.Include);
s.PlayOnce("t3_" + Time.frameCount, "자막 테스트 라인 3");
var so = new SerializedObject(s); var panel = (GameObject)so.FindProperty("panel").objectReferenceValue;
var sb = new StringBuilder();
var t = panel.transform; while (t != null) { var rt = t as RectTransform; var cr = t.GetComponent<CanvasRenderer>(); var g = t.GetComponent<CanvasGroup>(); sb.AppendLine($"{t.name} scale {t.localScale} pos {(rt? rt.anchoredPosition.ToString():"")} amin {(rt?rt.anchorMin.ToString():"")} size {(rt?rt.sizeDelta.ToString():"")} cr {(cr? cr.GetAlpha().ToString():"-")} cg {(g? g.alpha.ToString():"-")}"); t = t.parent; }
var corners = new Vector3[4]; ((RectTransform)panel.transform).GetWorldCorners(corners); sb.AppendLine("corners " + corners[0] + " " + corners[2] + " screen " + Screen.width + "x" + Screen.height);
foreach (var tx in panel.GetComponentsInChildren<TMPro.TMP_Text>(true)) sb.AppendLine("text " + tx.name + " '" + tx.text + "' alpha " + tx.alpha + " size " + tx.fontSize + " enabled " + tx.enabled + " cr " + tx.canvasRenderer.GetAlpha());
return sb.ToString();
