using System.Linq; using System.Text; using UnityEngine; using TMPro; using Reservoir;
var sb = new StringBuilder();
string P(Transform t) => t.parent == null ? t.name : P(t.parent) + "/" + t.name;
var refs = new System.Collections.Generic.HashSet<TMP_Text>();
var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
foreach (var d in Object.FindObjectsByType<EscapeDoor>(FindObjectsInactive.Include)) { var x = typeof(EscapeDoor).GetField("statusText", bf).GetValue(d) as TMP_Text; if (x) refs.Add(x); }
foreach (var d in Object.FindObjectsByType<MainPumpController>(FindObjectsInactive.Include)) { var x = typeof(MainPumpController).GetField("statusText", bf).GetValue(d) as TMP_Text; if (x) refs.Add(x); }
foreach (var t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include)) {
  bool kor = t.font != null && t.font.name.Contains("Korean");
  bool hasHangul = t.text.Any(c => c >= 0xAC00 && c <= 0xD7A3);
  if (!kor && (hasHangul || refs.Contains(t))) sb.AppendLine($"{P(t.transform)} [{t.GetType().Name}] font={t.font?.name} text=\"{t.text.Replace("\n","\n")}\"");
}
return sb.Length == 0 ? "none" : sb.ToString();
