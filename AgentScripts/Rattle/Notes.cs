var f = typeof(Reservoir.Editor.FloorLayoutPass).GetField("NoteImages", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
if (f == null) return "OLD CODE";
return Reservoir.Editor.FloorLayoutPass.ApplyCaseNotes();
