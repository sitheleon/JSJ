using System.Linq; using UnityEngine; using Reservoir;
var subs = Object.FindAnyObjectByType<StorySubtitles>(); subs.RestoreSpoken(subs.CaptureSpoken().Append("note_incident1").ToArray()); return "restored with note_incident1";
