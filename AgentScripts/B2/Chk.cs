var t = System.Type.GetType("Reservoir.Editor.FloorLayoutPass, Reservoir.Editor") ?? System.AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Reservoir.Editor.FloorLayoutPass")).FirstOrDefault(x => x != null);
var m = t?.GetMethod("B2Redesign");
var v = System.AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Reservoir.ValveAmbush")).FirstOrDefault(x => x != null);
return (m != null ? "fresh" : "stale") + " ambush " + (v != null);
