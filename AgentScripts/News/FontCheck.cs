using System.Linq; using System.Reflection; using System.Text; using TMPro; using UnityEngine; using UnityEditor; using Reservoir;
public static class FontCheck {
 static string Describe(TMP_FontAsset f) {
  if (f == null) return "null";
  return $"{f.name} mode {f.atlasPopulationMode} src {(f.sourceFontFile != null ? f.sourceFontFile.name : "NONE")} chars {f.characterTable.Count} fallbacks [{string.Join(",", (f.fallbackFontAssetTable ?? new System.Collections.Generic.List<TMP_FontAsset>()).Select(x => x ? x.name : "null"))}] path {AssetDatabase.GetAssetPath(f)}";
 }
 static string Missing(TMP_FontAsset f, string s) {
  var miss = new StringBuilder();
  foreach (var ch in s.Distinct()) { if (char.IsWhiteSpace(ch)) continue; if (!f.characterLookupTable.ContainsKey(ch)) miss.Append(ch); }
  return miss.ToString();
 }
 public static string Run() {
  var sb = new StringBuilder();
  var t = typeof(NewsEnding); var bf = BindingFlags.NonPublic | BindingFlags.Static;
  var all = new StringBuilder();
  foreach (var n in new[] { "Headlines", "Kickers" }) foreach (var s in (string[])t.GetField(n, bf).GetValue(null)) all.Append(s);
  foreach (var n in new[] { "Hook", "HookKicker", "Ticker" }) all.Append((string)t.GetField(n, bf).GetRawConstantValue());
  all.Append("화면제공 : 관할 경찰서 (출동 경찰관 바디캠)[Space] 건너뛰기RNN속보LIVE06:42긴급●  REC   00:47:12녹화 종료");
  var bold = Resources.Load<TMP_FontAsset>("NewsBoldSDF");
  sb.AppendLine("bold: " + Describe(bold));
  sb.AppendLine("bold missing (static table): " + Missing(bold, all.ToString()));
  // ending text font used for ticker / captions
  var ui = Object.FindObjectsByType<SessionUI>(FindObjectsInactive.Include).FirstOrDefault();
  TMP_FontAsset font = null;
  if (ui != null) foreach (var x in ui.GetComponentsInChildren<TMP_Text>(true)) if (x.name == "EndingText") { font = x.font; break; }
  sb.AppendLine("ui: " + (ui ? ui.name : "none") + " font: " + Describe(font));
  if (font != null) sb.AppendLine("font missing (static table): " + Missing(font, all.ToString()));
  return sb.ToString();
 }
}
