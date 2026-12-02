using System.Linq; using System.Text; using UnityEngine; using UnityEditor;
var sb = new StringBuilder();
foreach (var g in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/_Game/Sound/Processed" }))
{
  var p = AssetDatabase.GUIDToAssetPath(g); var c = AssetDatabase.LoadAssetAtPath<AudioClip>(p);
  var imp = (AudioImporter)AssetImporter.GetAtPath(p);
  sb.Append($"{System.IO.Path.GetFileName(p)}: {c.length:0.00}s ch{c.channels} {c.frequency}Hz load={imp.defaultSampleSettings.loadType} ");
  // RMS envelope in 0.1 s windows (needs decompressed data)
  var d = new float[c.samples * c.channels];
  if (c.GetData(d, 0)) {
    int win = c.frequency / 40 * c.channels; float peak = d.Max(Mathf.Abs);
    var env = new StringBuilder(); 
    for (int i = 0; i + win <= d.Length && env.Length < 400; i += win) { double s = 0; for (int k = 0; k < win; k++) s += d[i + k] * d[i + k]; float r = Mathf.Sqrt((float)(s / win)); env.Append(" .:-=+*#%@"[Mathf.Clamp((int)(r / Mathf.Max(peak,1e-5f) * 30), 0, 9)]); }
    sb.Append($"peak {peak:0.00}\n  {env}");
  } else sb.Append("(no data)");
  sb.AppendLine();
}
return sb.ToString();
