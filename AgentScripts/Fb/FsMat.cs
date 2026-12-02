UnityEditor.AssetDatabase.ImportAsset("Assets/Reservoir/Shaders/ReservoirWater.shader", UnityEditor.ImportAssetOptions.ForceUpdate);
var m = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>("Assets/_Game/Water/M_Water_Flood.mat");
m.SetFloat("_WaveStrength", .38f); m.SetFloat("_FoamAmount", .55f); m.SetFloat("_FlowSpeed", .14f); UnityEditor.EditorUtility.SetDirty(m); UnityEditor.AssetDatabase.SaveAssets();
var sh = UnityEngine.Shader.Find("Reservoir/Water");
return "err " + UnityEditor.ShaderUtil.ShaderHasError(sh);
