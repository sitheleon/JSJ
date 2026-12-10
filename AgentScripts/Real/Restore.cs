using System.Linq; using System.Text; using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using Reservoir;
public static class Restore {
 public static string Run() {
  var active = EditorSceneManager.GetActiveScene();
  if (active.isDirty) return "ABORT: scene has unsaved edits";
  var head = EditorSceneManager.OpenScene("Assets/_TmpHeadScene.unity", OpenSceneMode.Additive);
  var sb = new StringBuilder(); int pk = 0, am = 0;
  try {
   string Key(Component c) => c.name + "|" + c.transform.parent?.name;
   var hp = head.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RecoveryPickup>(true)).ToDictionary(Key, p => p);
   foreach (var p in active.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RecoveryPickup>(true))) {
    if (!hp.TryGetValue(Key(p), out var h)) continue;
    // drop the overrides this pass added (PickupVisual zeroed, glow light switched off), then the original transform
    foreach (var pv in p.GetComponentsInChildren<PickupVisual>(true)) if (PrefabUtility.IsPartOfPrefabInstance(pv)) PrefabUtility.RevertObjectOverride(pv, InteractionMode.AutomatedAction);
    foreach (var t in p.GetComponentsInChildren<Transform>(true)) if (t != p.transform && PrefabUtility.IsPartOfPrefabInstance(t.gameObject)) PrefabUtility.RevertObjectOverride(t.gameObject, InteractionMode.AutomatedAction);
    p.transform.localPosition = h.transform.localPosition; p.transform.localRotation = h.transform.localRotation; p.transform.localScale = h.transform.localScale;
    EditorUtility.SetDirty(p.transform); pk++;
   }
   var ha = head.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<AmmoPickup>(true)).ToDictionary(Key, a => a);
   foreach (var a in active.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<AmmoPickup>(true))) {
    if (!ha.TryGetValue(Key(a), out var h)) continue;
    var t = a.transform;
    foreach (Transform c in t.Cast<Transform>().ToArray()) Object.DestroyImmediate(c.gameObject);
    t.localPosition = h.transform.localPosition; t.localRotation = h.transform.localRotation; t.localScale = h.transform.localScale;
    if (t.TryGetComponent<MeshRenderer>(out var mr)) mr.enabled = h.GetComponent<MeshRenderer>().enabled;
    var col = t.GetComponent<BoxCollider>(); var hc = h.GetComponent<BoxCollider>(); col.size = hc.size; col.center = hc.center;
    foreach (Transform hc2 in h.transform) {
     var copy = Object.Instantiate(hc2.gameObject); copy.name = hc2.name;
     copy.transform.SetParent(t, false); copy.transform.localPosition = hc2.localPosition; copy.transform.localRotation = hc2.localRotation; copy.transform.localScale = hc2.localScale;
    }
    EditorUtility.SetDirty(a.gameObject); am++;
   }
  } finally { EditorSceneManager.CloseScene(head, true); }
  EditorSceneManager.MarkSceneDirty(active); EditorSceneManager.SaveScene(active);
  return $"restored {pk} pickups, {am} ammo boxes; scene saved";
 }
}
