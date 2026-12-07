var m = typeof(Reservoir.Editor.FloorLayoutPass).GetMethod("ImageNote", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
var src = System.IO.File.ReadAllText("Assets/Reservoir/Editor/CaseNotePass.cs");
if (m == null) return "OLD CODE";
var r = Reservoir.Editor.FloorLayoutPass.ApplyCaseNotes();
var sb = new System.Text.StringBuilder(r);
foreach (var n in UnityEngine.Object.FindObjectsByType<Reservoir.CaseNote>(UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None)) { var b = n.GetComponent<UnityEngine.MeshFilter>().sharedMesh.bounds.size; sb.AppendLine($"{n.noteId}: {b.x:F2} x {b.y:F2} m"); }
return sb.ToString();
