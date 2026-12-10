using UnityEngine; using UnityEditor; using UnityEditor.SceneManagement; using System.Linq;
public static class ExitDur {
 public static string Run() {
  var s = Object.FindObjectsByType<Reservoir.ExitSequence>(FindObjectsInactive.Include);
  return EditorSceneManager.GetActiveScene().path + " dirty " + EditorSceneManager.GetActiveScene().isDirty + " | " + string.Join("; ", s.Select(e => $"{e.name} duration {e.duration} floodAt {e.floodAt} floodTime {e.floodTime} waves [{string.Join(",", e.waves.Select(w => w.at))}]"));
 }
}
