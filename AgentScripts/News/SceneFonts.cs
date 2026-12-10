using System.Linq; using System.Text; using TMPro; using UnityEngine;
public static class SceneFonts {
 static bool Hangul(TMP_FontAsset f, int depth = 0) {
  if (f == null || depth > 4) return false;
  if (f.characterLookupTable.ContainsKey('가')) return true;
  if (f.atlasPopulationMode != AtlasPopulationMode.Static && f.sourceFontFile != null && f.sourceFontFile.name.Contains("Malgun")) return true;
  return f.fallbackFontAssetTable != null && f.fallbackFontAssetTable.Any(x => Hangul(x, depth + 1));
 }
 public static string Run() {
  var sb = new StringBuilder(); int n = 0;
  foreach (var t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include)) {
   n++;
   if (!Hangul(t.font)) sb.AppendLine($"NO-HANGUL font {(t.font ? t.font.name : "null")} on {t.transform.parent?.name}/{t.name} text '{(t.text ?? "").Replace("\n", " ").Substring(0, Mathf.Min(25, (t.text ?? "").Length))}'");
  }
  return $"{n} TMP texts\n" + sb;
 }
}
