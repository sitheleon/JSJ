using System.Linq; using System.Text; using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using Reservoir;
public static class HeadCompare {
 public static string Run() {
  AssetDatabase.ImportAsset("Assets/_TmpHeadScene.unity");
  var active = EditorSceneManager.GetActiveScene();
  var head = EditorSceneManager.OpenScene("Assets/_TmpHeadScene.unity", OpenSceneMode.Additive);
  var sb = new StringBuilder();
  try {
   var hp = head.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RecoveryPickup>(true)).ToDictionary(p => p.name + "|" + p.transform.parent?.name, p => p, System.StringComparer.Ordinal);
   int match = 0, miss = 0; float maxDy = 0;
   foreach (var p in active.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RecoveryPickup>(true))) {
    if (hp.TryGetValue(p.name + "|" + p.transform.parent?.name, out var h)) { match++; maxDy = Mathf.Max(maxDy, Mathf.Abs(h.transform.position.y - p.transform.position.y)); }
    else { miss++; sb.AppendLine("  not in HEAD: " + p.name); }
   }
   sb.AppendLine($"pickups matched {match} missing {miss} max dy {maxDy:F2}");
   var ha = head.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<AmmoPickup>(true)).ToList();
   sb.AppendLine("HEAD ammo: " + string.Join(", ", ha.Select(a => $"{a.name} scl {a.transform.localScale} glint {a.transform.Find("Glint") != null}")));
  } finally { EditorSceneManager.CloseScene(head, true); }
  return sb.ToString();
 }
}
