using System.Linq; using System.Reflection; using System.Text; using UnityEngine; using UnityEngine.TextCore.LowLevel; using UnityEditor; using Reservoir;
public static class GlyphCheck {
 public static string Run() {
  var t = typeof(NewsEnding); var bf = BindingFlags.NonPublic | BindingFlags.Static; var all = new StringBuilder();
  foreach (var n in new[] { "Headlines", "Kickers" }) foreach (var s in (string[])t.GetField(n, bf).GetValue(null)) all.Append(s);
  foreach (var n in new[] { "Hook", "HookKicker", "Ticker" }) all.Append((string)t.GetField(n, bf).GetRawConstantValue());
  all.Append("화면제공 : 관할 경찰서 (출동 경찰관 바디캠)[Space] 건너뛰기RNN 속보LIVE06:42긴급●  REC   00:47:12녹화 종료");
  var chars = all.ToString().Distinct().Where(c => !char.IsWhiteSpace(c)).ToArray();
  var sb = new StringBuilder($"{chars.Length} distinct chars\n");
  foreach (var p in new[] { "Assets/Reservoir/Fonts/MalgunGothicBold.ttf", "Assets/Reservoir/Fonts/MalgunGothic.ttf" }) {
   var f = AssetDatabase.LoadAssetAtPath<Font>(p);
   var e = FontEngine.LoadFontFace(f, 90);
   var miss = chars.Where(c => !FontEngine.TryGetGlyphIndex(c, out uint gi) || gi == 0).ToArray();
   sb.AppendLine($"{p}: load {e} missing [{new string(miss)}] {string.Join(" ", miss.Select(c => ((int)c).ToString("X4")))}");
  }
  return sb.ToString();
 }
}
