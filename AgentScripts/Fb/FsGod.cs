using UnityEngine; using Reservoir; using System.Reflection;
public static class FsGod { public static string Go() {
 var d = Object.FindAnyObjectByType<DebugMenu>(FindObjectsInactive.Include);
 foreach (var n in new[] { "god", "freezeEnemies" }) { var f = typeof(DebugMenu).GetField(n, BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public); if (f != null) f.SetValue(d, true); }
 return "god set " + (d != null);
} }
