using System.Linq; using UnityEngine; using Reservoir;
var subs = Object.FindAnyObjectByType<StorySubtitles>(); var hud = Object.FindAnyObjectByType<CombatHUD>();
var notes = Object.FindObjectsByType<CaseNote>(FindObjectsInactive.Include).Select(n => n.noteId);
var log = IncidentLog.Current; var unlockedField = typeof(IncidentLog).GetField("unlocked", System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
var set = (System.Collections.Generic.HashSet<int>)unlockedField.GetValue(log);
return $"spoken note_incident2 {subs.HasSpoken("note_incident2")} incident2_0 {subs.HasSpoken("incident2_0")} notes left [{string.Join(",", notes)}] unlocked [{string.Join(",", set.OrderBy(i=>i))}] count {log.UnlockedCount}";
