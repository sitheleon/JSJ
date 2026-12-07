using System.Linq; using System.Text; using UnityEngine;
var a = Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(s => s.name == "AmbientBed_Audio");
var c = a.clip; var path = UnityEditor.AssetDatabase.GetAssetPath(c);
var b = System.IO.File.ReadAllBytes(path); int pos = 12, ch = 1, rate = 44100, off = -1, len = 0;
while (pos + 8 <= b.Length) { string id = Encoding.ASCII.GetString(b, pos, 4); int l = System.BitConverter.ToInt32(b, pos + 4); if (id == "fmt ") { ch = System.BitConverter.ToInt16(b, pos + 10); rate = System.BitConverter.ToInt32(b, pos + 12); } if (id == "data") { off = pos + 8; len = System.Math.Min(l, b.Length - off); break; } pos += 8 + l + (l & 1); }
int n = len / (2 * ch), win = rate / 40, nw = n / win; var hf = new float[nw]; float prev = 0;
for (int i = 0; i < nw * win; i++) { float v = System.BitConverter.ToInt16(b, off + i * ch * 2) / 32768f; float h = v - prev; prev = v; hf[i / win] += h * h; }
// 10 Hz periodicity: correlation of hf envelope at lag 4 windows (0.1 s) over runs
int runs = 0, longest = 0; for (int w = 0; w + 4 < nw; w++) { bool p = hf[w] > 1e-3f && hf[w + 4] > hf[w] * .5f && hf[w + 2] < hf[w] * .6f; runs = p ? runs + 1 : 0; longest = System.Math.Max(longest, runs); }
float peak = hf.Max(); int loud = hf.Count(x => x > peak * .3f);
return $"{path} {c.length:F2}s loop={a.loop} vol={a.volume} | longest 10Hz run {longest} windows ({longest * .025f:F2}s), loud windows {loud}";
