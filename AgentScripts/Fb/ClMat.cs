using UnityEngine; using UnityEditor; using Reservoir;
var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Assets/Chemlight/M_Chemlight_TubeLit.mat"); m.SetColor("_BaseColor", new Color(.05f,.14f,.07f,1)); m.SetFloat("_Smoothness", .15f); EditorUtility.SetDirty(m); AssetDatabase.SaveAssets();
foreach (var s in Object.FindObjectsByType<ThrownChemlight>(FindObjectsSortMode.None)) { var so = new SerializedObject(s); so.FindProperty("emission").floatValue = 2.4f; so.ApplyModifiedPropertiesWithoutUndo(); }
return "ok";
