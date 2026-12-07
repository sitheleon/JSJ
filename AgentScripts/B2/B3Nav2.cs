using System.Linq; using System.Text; using UnityEngine; using UnityEngine.AI; using Unity.AI.Navigation;
var sb = new StringBuilder();
for (float z = 157; z <= 162; z += .5f) { bool ok = NavMesh.SamplePosition(new Vector3(28f, -13.6f, z), out var h, .3f, NavMesh.AllAreas); sb.Append($"{z}:{(ok ? "y" : "-")} "); }
sb.AppendLine();
foreach (var m in Object.FindObjectsByType<NavMeshModifier>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { var so = new UnityEditor.SerializedObject(m); var it = so.GetIterator(); var s = m.name + " en " + m.isActiveAndEnabled + ":"; it.NextVisible(true); while (it.NextVisible(false)) s += " " + it.name + "=" + (it.propertyType == UnityEditor.SerializedPropertyType.Boolean ? it.boolValue.ToString() : it.propertyType == UnityEditor.SerializedPropertyType.Integer ? it.intValue.ToString() : it.isArray ? it.arraySize.ToString() : "?"); sb.AppendLine(s); }
sb.AppendLine("active mods: " + NavMeshModifier.activeModifiers.Count);
return sb.ToString();
