using System.Linq; using System.Text; using UnityEngine; using UnityEngine.Networking;
var path = System.IO.Path.GetFullPath("Assets/_Game/Sound/브금 없이 소리 살짝 깔아도 좋을듯한_.mp3");
var req = UnityWebRequestMultimedia.GetAudioClip("file:///" + path.Replace("\\", "/"), AudioType.MPEG);
((DownloadHandlerAudioClip)req.downloadHandler).streamAudio = false; ((DownloadHandlerAudioClip)req.downloadHandler).compressed = false;
var op = req.SendWebRequest(); var sw = System.Diagnostics.Stopwatch.StartNew();
while (!op.isDone && sw.ElapsedMilliseconds < 8000) System.Threading.Thread.Sleep(20);
if (!op.isDone) return "timeout";
var c = DownloadHandlerAudioClip.GetContent(req); if (c == null) return "null clip " + req.error;
int ch = c.channels, f = c.frequency; var d = new float[c.samples * ch]; bool ok = c.GetData(d, 0);
var sb = new StringBuilder($"len {c.length:F2} ch {ch} f {f} ok {ok}\n");
int win = f / 40; float prev = 0; int nw = c.samples / win; var rms = new float[nw]; var hf = new float[nw];
for (int i = 0; i < nw * win; i++) { float v = 0; for (int k = 0; k < ch; k++) v += d[i * ch + k]; v /= ch; rms[i / win] += v * v; float h = v - prev; prev = v; hf[i / win] += h * h; }
for (int w = 0; w < nw; w++) { rms[w] = Mathf.Sqrt(rms[w] / win); hf[w] = Mathf.Sqrt(hf[w] / win); }
float med = rms.OrderBy(x => x).ElementAt(nw / 2), hmed = hf.OrderBy(x => x).ElementAt(nw / 2);
sb.AppendLine($"median rms {med:F4} hf {hmed:F4}");
for (int s = 0; s < (int)c.length; s++) sb.AppendLine($"{s,2}s rms: " + string.Join(" ", Enumerable.Range(s * 40, 40).Where(w => w < nw).Select(w => ((int)(rms[w] / med * 10)).ToString())) + "\n    hf : " + string.Join(" ", Enumerable.Range(s * 40, 40).Where(w => w < nw).Select(w => ((int)(hf[w] / hmed * 10)).ToString())));
return sb.ToString();
