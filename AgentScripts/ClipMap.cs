using System.Linq; using System.Text; using System.Reflection; using UnityEngine; using UnityEditor;
var sb = new StringBuilder(); var seen = new System.Collections.Generic.Dictionary<string,int>();
foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
{
  if (mb == null) continue; var t = mb.GetType(); if (t.Namespace == null || !t.Namespace.StartsWith("Reservoir")) continue;
  foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
  {
    string v = null;
    if (f.FieldType == typeof(AudioClip)) { var c = f.GetValue(mb) as AudioClip; v = c ? c.name : "-"; }
    else if (f.FieldType == typeof(AudioClip[])) { var c = f.GetValue(mb) as AudioClip[]; v = c == null ? "-" : string.Join(",", c.Select(x => x ? x.name : "null").Distinct()); }
    else continue;
    var key = t.Name + "." + f.Name + " = " + v; seen[key] = seen.TryGetValue(key, out var n) ? n + 1 : 1;
  }
}
foreach (var kv in seen.OrderBy(k => k.Key)) sb.AppendLine(kv.Key + "  x" + kv.Value);
// loose AudioSources with a clip
var srcs = Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include).Where(s => s.clip).GroupBy(s => s.clip.name + (s.loop ? " loop" : "")).Select(g => g.Key + " x" + g.Count() + " e.g. " + g.First().name);
sb.AppendLine("SOURCES: " + string.Join(" | ", srcs));
return sb.ToString();
