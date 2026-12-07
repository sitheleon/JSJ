using System.Linq; using UnityEngine; using Reservoir;
var n = Object.FindObjectsByType<CaseNote>(FindObjectsInactive.Include).First(x => x.noteId == "incident1"); return "incident1 note active " + n.gameObject.activeSelf + " log count " + IncidentLog.Current.UnlockedCount;
