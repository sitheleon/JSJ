using System.Linq; using System.Text; using UnityEngine; using UnityEngine.UI;
public static class HudTree {
 public static string Run() {
  var sb = new StringBuilder();
  foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay).OrderBy(c => c.sortingOrder)) {
   sb.AppendLine($"== {c.name} (parent {c.transform.parent?.name}) order {c.sortingOrder} active {c.gameObject.activeInHierarchy}");
   foreach (var g in c.GetComponentsInChildren<Graphic>(true).Where(g => g.gameObject.activeInHierarchy && g.color.a > .01f).Take(60)) {
    var r = g.rectTransform; var t = g as TMPro.TMP_Text;
    sb.AppendLine($"   {r.parent.name}/{g.name} anchor {r.anchorMin} pos {r.anchoredPosition} size {r.sizeDelta} {(t ? "'" + t.text.Replace("\n", " ").Substring(0, Mathf.Min(30, t.text.Length)) + "' fs " + t.fontSize : g.GetType().Name)}");
   }
  }
  return sb.ToString();
 }
}
