using System.IO; using System.Text; using UnityEngine;
string M(string p) {
  var b = File.ReadAllBytes(p); int pos = 12, ch = 1, rate = 44100, off = -1, len = 0;
  while (pos + 8 <= b.Length) { string id = Encoding.ASCII.GetString(b, pos, 4); int l = System.BitConverter.ToInt32(b, pos + 4); if (id == "fmt ") { ch = System.BitConverter.ToInt16(b, pos + 10); rate = System.BitConverter.ToInt32(b, pos + 12); } if (id == "data") { off = pos + 8; len = System.Math.Min(l, b.Length - off); break; } pos += 8 + l + (l & 1); }
  int n = len / (2 * ch); float prev = 0; int win = rate / 200; int nw = n / win; var e = new float[nw];
  for (int i = 0; i < nw * win; i++) { float v = System.BitConverter.ToInt16(b, off + i * ch * 2) / 32768f; float hp = v - prev; prev = v; e[i / win] += hp * hp; }
  // modulation strength of the high-pass envelope at 11.8 Hz vs neighbours (DFT)
  float Mag(float f) { double re = 0, im = 0, mean = 0; foreach (var x in e) mean += x; mean /= e.Length; for (int i = 0; i < e.Length; i++) { double t = i / 200.0; re += (e[i] - mean) * System.Math.Cos(2 * System.Math.PI * f * t); im += (e[i] - mean) * System.Math.Sin(2 * System.Math.PI * f * t); } return (float)System.Math.Sqrt(re * re + im * im); }
  float tick = Mag(11.8f), bg = (Mag(9f) + Mag(14.5f) + Mag(7f) + Mag(17f)) / 4f;
  return $"11.8Hz/background = {tick / bg:F1}";
}
return "old " + M("C:/Users/pxvne/AppData/Local/Temp/claude/s/520413578030/scratchpad/vent_old.wav") + " | new " + M("Assets/_Game/Audio/amb_ventilation.wav");
