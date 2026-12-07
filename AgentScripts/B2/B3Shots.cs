var a = Reservoir.Editor.FloorLayoutPass.B3Shots(false); var b = Reservoir.Editor.FloorLayoutPass.B3Shots(true);
var m = typeof(Reservoir.Editor.FloorLayoutPass).GetMethod("PlanShot", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
return a + b + " plan params: " + string.Join(",", System.Linq.Enumerable.Select(m.GetParameters(), p => p.ParameterType.Name + " " + p.Name));
