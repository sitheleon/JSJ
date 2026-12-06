using System.Linq; using System.Text; using UnityEngine; using TMPro;
var sb = new StringBuilder();
string P(Transform t) => t.parent == null ? t.name : P(t.parent) + "/" + t.name;
foreach (var t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include).Where(t => t.font == null || !t.font.name.Contains("Korean")))
  sb.AppendLine($"{P(t.transform)} font={t.font?.name} \"{t.text.Replace("\n","\n")}\"");
foreach (var t in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include)) sb.AppendLine($"LEGACY {P(t.transform)} \"{t.text}\"");
return sb.ToString();
