using System.Text; using UnityEngine; using UnityEditor; using Reservoir;
var sb=new StringBuilder(); var subs = Object.FindAnyObjectByType<StorySubtitles>(FindObjectsInactive.Include); var ss=new SerializedObject(subs); var panel=(GameObject)ss.FindProperty("panel").objectReferenceValue; var rt=panel.GetComponent<RectTransform>();
var cv = panel.GetComponentInParent<Canvas>(); var sc = cv.GetComponent<UnityEngine.UI.CanvasScaler>();
sb.AppendLine($"panel anchorMin {rt.anchorMin} anchorMax {rt.anchorMax} pivot {rt.pivot} pos {rt.anchoredPosition} size {rt.sizeDelta} canvas {cv.name} ref {sc?.referenceResolution} match {sc?.matchWidthOrHeight}");
return sb.ToString();
