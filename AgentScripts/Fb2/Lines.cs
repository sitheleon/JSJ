using System.Linq; using System.Text; using UnityEngine; using Reservoir;
var sb = new StringBuilder();
foreach (var z in Object.FindObjectsByType<StoryZone>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(z => z.id)) sb.AppendLine($"{z.id} [{z.gameObject.activeInHierarchy}] hint '{z.hint}': " + string.Join(" / ", z.lines));
foreach (var w in Object.FindObjectsByType<EnemyWave>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { var f = typeof(EnemyWave).GetField("subtitle", System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Instance); sb.AppendLine("wave " + w.name + ": " + f?.GetValue(w)); }
return sb.ToString();
