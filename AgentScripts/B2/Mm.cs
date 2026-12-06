using System.Linq; using UnityEngine; using UnityEditor; using Reservoir;
var mms = Object.FindObjectsByType<MissionManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
var pump = Object.FindAnyObjectByType<MainPumpController>(FindObjectsInactive.Include);
var pm = new SerializedObject(pump).FindProperty("mission").objectReferenceValue;
var mmso = new SerializedObject(mms[0]); var vs = mmso.FindProperty("valves"); var pp = mmso.FindProperty("pump");
return $"managers {mms.Length} ({string.Join(",", mms.Select(m=>m.name))}); pump.mission {pm?.name} same {pm == mms[0]}; mm.valves {vs?.arraySize} [{(vs==null?"":string.Join(",", Enumerable.Range(0, vs.arraySize).Select(i => vs.GetArrayElementAtIndex(i).objectReferenceValue?.name)))}] mm.pump {pp?.objectReferenceValue?.name}";
