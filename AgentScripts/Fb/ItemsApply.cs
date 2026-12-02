using System.Linq; using System.Text; using UnityEngine; using UnityEditor; using UnityEditor.SceneManagement; using TMPro; using Reservoir;
var sb = new StringBuilder();
var p = Object.FindAnyObjectByType<ReservoirFirstPersonController>(FindObjectsInactive.Include);
if (p.GetComponent<PlayerInventory>() == null) p.gameObject.AddComponent<PlayerInventory>();
var bar = p.GetComponent<ItemQuickbar>(); if (bar == null) bar = p.gameObject.AddComponent<ItemQuickbar>();
var hud = Object.FindAnyObjectByType<CombatHUD>(FindObjectsInactive.Include);
var font = hud.GetComponentInChildren<TMP_Text>(true).font;
var so = new SerializedObject(bar); so.FindProperty("font").objectReferenceValue = font; so.ApplyModifiedPropertiesWithoutUndo();
sb.AppendLine("quickbar on " + p.name + " font " + font?.name + "; window enabled " + p.GetComponent<InventoryWindow>()?.enabled);
var hints = new System.Collections.Generic.Dictionary<string,string> {
 { "Story_incident1", "물병: [E]로 주워 두고 [1] 키로 마셔 수분을 회복합니다 — 수분은 움직일 때만 줄고, 물속에서는 더 빨리 줄어듭니다" },
 { "Story_incident3", "박카스: [E]로 주워 두고 [2] 키로 마셔 체력을 회복합니다 (케미라이트는 [3] 키로 꺾어서 던집니다)" } };
foreach (var z in Object.FindObjectsByType<StoryZone>(FindObjectsInactive.Include)) if (hints.TryGetValue(z.name, out var h)) { z.hint = h; EditorUtility.SetDirty(z); sb.AppendLine("hint " + z.name); }
foreach (var z in Object.FindObjectsByType<StoryZone>(FindObjectsInactive.Include)) if (z.hint != null && z.hint.Contains("바로 마셔")) sb.AppendLine("STALE hint " + z.name + ": " + z.hint);
sb.AppendLine("pickups " + Object.FindObjectsByType<RecoveryPickup>(FindObjectsInactive.Include).Length);
EditorUtility.SetDirty(p.gameObject); EditorSceneManager.MarkSceneDirty(p.gameObject.scene); EditorSceneManager.SaveOpenScenes();
return sb.ToString();
