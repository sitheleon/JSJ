using System.Linq; using System.Text; using UnityEngine; using TMPro; using Reservoir;
var ui = Object.FindAnyObjectByType<SessionUI>(FindObjectsInactive.Include); var sb = new StringBuilder();
void Dump(Transform t, int d) { var r = t as RectTransform; var tx = t.GetComponent<TMP_Text>(); var im = t.GetComponent<UnityEngine.UI.Image>();
 sb.AppendLine(new string(' ', d*2) + t.name + (t.gameObject.activeSelf?"":" [off]") + (r? $" anc {r.anchorMin}-{r.anchorMax} pos {r.anchoredPosition} size {r.sizeDelta}":"") + (tx? $" TEXT fs{tx.fontSize} '{tx.text.Replace("\n","\\n")}'":"") + (im? $" IMG {im.color}":""));
 foreach (Transform c in t) Dump(c, d+1); }
Dump(ui.ending.transform, 0);
return sb.ToString();
