using System.Linq; using System.Text; using UnityEngine; using Reservoir;
var sb = new StringBuilder();
string N(Object o) => o ? o.name : "-";
foreach (var j in Object.FindObjectsByType<JumpScare>(FindObjectsInactive.Include)) sb.AppendLine($"JS {j.name} id {j.id} sting {N(j.sting)}({(j.sting?j.sting.length:0):F2}) late {N(j.late)} vol {j.volume} lights {j.killLights} phantom {(j.phantom?j.phantom.name:"-")} t {j.phantomTime} from {j.phantomFrom:F1} to {j.phantomTo:F1} src {N(j.source)} srcVol {(j.source?j.source.volume:0)} blend {(j.source?j.source.spatialBlend:0)}");
foreach (var e in Object.FindObjectsByType<ScareEvent>(FindObjectsInactive.Include)) sb.AppendLine($"SE {e.name} id {e.id} kind {e.kind} sting {N(e.sting)} payoff {N(e.payoff)} vol {e.volume} param {e.figureParam} phantom {(e.phantom?e.phantom.name:"-")}");
// every MonoBehaviour field holding AudioClip(s)
var clips = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<string>>();
foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include)) {
  if (mb == null) continue;
  foreach (var f in mb.GetType().GetFields(System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)) {
    var v = f.GetValue(mb);
    var list = v is AudioClip c ? new[]{c} : v is AudioClip[] a ? a : null; if (list == null) continue;
    foreach (var cl in list) if (cl) { var k = cl.name; if (!clips.ContainsKey(k)) clips[k] = new(); var tag = mb.GetType().Name + "." + f.Name; if (!clips[k].Contains(tag)) clips[k].Add(tag); }
  }
}
foreach (var s in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include)) if (s.clip) { var k = s.clip.name; if (!clips.ContainsKey(k)) clips[k] = new(); var tag = "AudioSource" + (s.loop ? "(loop)" : "") + ":" + s.name; if (clips[k].Count < 6 && !clips[k].Contains(tag)) clips[k].Add(tag); }
foreach (var kv in clips.OrderBy(k => k.Key)) sb.AppendLine($"CLIP {kv.Key}: {string.Join(", ", kv.Value.Take(6))}");
return sb.ToString();
