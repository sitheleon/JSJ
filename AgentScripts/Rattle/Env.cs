using System.Linq; using System.Text; using UnityEngine;
var sb = new StringBuilder();
foreach (var a in Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Where(a => a.loop && a.clip && (a.name == "RoomTone_Audio" || a.name == "AmbientBed_Audio"))) {
  var c = a.clip; int ch = c.channels, f = c.frequency; var d = new float[c.samples * ch]; bool ok = c.GetData(d, 0);
  sb.AppendLine($"{a.name} {c.name} len {c.length:F2}s ok {ok} load {c.loadType}");
  int win = f / 20; float prev = 0;
  var rms = new float[c.samples / win]; var hf = new float[rms.Length];
  for (int i = 0; i < rms.Length * win; i++) { float v = 0; for (int k = 0; k < ch; k++) v += d[i * ch + k]; v /= ch; rms[i / win] += v * v; float h = v - prev; prev = v; hf[i / win] += h * h; }
  for (int w = 0; w < rms.Length; w++) { rms[w] = Mathf.Sqrt(rms[w] / win); hf[w] = Mathf.Sqrt(hf[w] / win); }
  float med = rms.OrderBy(x => x).ElementAt(rms.Length / 2), hmed = hf.OrderBy(x => x).ElementAt(hf.Length / 2);
  sb.AppendLine($" median rms {med:F4} hf {hmed:F4}");
  // windows well above median (top events)
  var peaks = Enumerable.Range(0, rms.Length).Where(w => hf[w] > hmed * 3f || rms[w] > med * 3f).Select(w => $"{w * .05f:F2}s(r{rms[w] / med:F1}x h{hf[w] / hmed:F1}x)");
  sb.AppendLine(" loud: " + string.Join(" ", peaks.Take(80)));
  sb.AppendLine(" 4-9s hf x: " + string.Join(" ", Enumerable.Range(80, 100).Where(w => w < hf.Length).Select(w => (hf[w] / hmed).ToString("F1"))));
}
return sb.ToString();
