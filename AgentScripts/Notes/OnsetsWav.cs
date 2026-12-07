using System.Linq; using System.Text; using System.IO; using UnityEngine; using UnityEditor;
var sb = new StringBuilder();
string[] paths = Directory.GetFiles("Assets/_Game", "*.wav", SearchOption.AllDirectories).Where(p => new[]{"amb_","player_heart","sfx_exit_alarm","sfx_pipe","breath_loop","물 떨어","브금","enemy_idle","player_wade"}.Any(k => Path.GetFileName(p).StartsWith(k))).ToArray();
foreach (var p in paths) {
  var b = File.ReadAllBytes(p); int pos = 12; int ch = 1, rate = 44100, bits = 16; int dataOff = -1, dataLen = 0;
  while (pos + 8 <= b.Length) { string id = Encoding.ASCII.GetString(b, pos, 4); int len = System.BitConverter.ToInt32(b, pos + 4);
    if (id == "fmt ") { ch = System.BitConverter.ToInt16(b, pos + 10); rate = System.BitConverter.ToInt32(b, pos + 12); bits = System.BitConverter.ToInt16(b, pos + 22); }
    if (id == "data") { dataOff = pos + 8; dataLen = System.Math.Min(len, b.Length - dataOff); break; } pos += 8 + len + (len & 1); }
  if (dataOff < 0 || bits != 16) { sb.AppendLine(p + " unsupported bits " + bits); continue; }
  int frames = dataLen / (2 * ch); int win = rate / 100; int n = frames / win; var env = new float[n];
  for (int i = 0; i < n; i++) { double s = 0; for (int k = 0; k < win; k++) { float v = System.BitConverter.ToInt16(b, dataOff + ((i * win + k) * ch) * 2) / 32768f; s += v * v; } env[i] = Mathf.Sqrt((float)(s / win)); }
  float peak = env.Max(); int onsets = 0; int last = -10;
  for (int i = 1; i < n; i++) if (env[i] > peak * .25f && env[i] > env[i-1] * 1.8f && (i - last) > 3) { onsets++; last = i; }
  float len2 = frames / (float)rate;
  sb.AppendLine($"{Path.GetFileName(p)}: {len2:F1}s onsets {onsets} ({onsets/len2:F1}/s)");
}
return sb.ToString();
