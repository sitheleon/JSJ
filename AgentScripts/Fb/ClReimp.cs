using UnityEditor; using UnityEngine; using Reservoir;
AssetDatabase.ImportAsset("Assets/Reservoir/Resources/Chemlight_Thrown.prefab", ImportAssetOptions.ForceUpdate);
var pf = AssetDatabase.LoadAssetAtPath<ThrownChemlight>("Assets/Reservoir/Resources/Chemlight_Thrown.prefab");
var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Assets/Chemlight/M_Chemlight_TubeLit.mat");
UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation(); AssetDatabase.Refresh();
return "emission " + new SerializedObject(pf).FindProperty("emission").floatValue + " smooth " + m.GetFloat("_Smoothness") + " base " + m.GetColor("_BaseColor");
