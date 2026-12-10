using UnityEditor; using UnityEngine; using UnityEditor.Compilation;
public static class NarrCheck {
 public static string Run() {
  AssetDatabase.Refresh();
  var c = Resources.Load<AudioClip>("NewsNarration");
  var imp = AssetImporter.GetAtPath("Assets/_Game/Narr/Resources/NewsNarration.mp3") as AudioImporter;
  var f = typeof(Reservoir.NewsEnding).GetField("voice", System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
  if (f == null) CompilationPipeline.RequestScriptCompilation();
  return (c == null ? "CLIP NULL" : $"clip {c.name} len {c.length:F2}s ch {c.channels} hz {c.frequency} 3D {imp?.threeD} load {imp?.defaultSampleSettings.loadType}") + $" voiceField(new code compiled) {f != null}";
 }
}
