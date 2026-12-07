using UnityEditor; using UnityEngine; using TMPro; using UnityEngine.TextCore.LowLevel;
AssetDatabase.Refresh();
const string ttfPath = "Assets/Reservoir/Fonts/MalgunGothicBold.ttf", outPath = "Assets/Reservoir/Resources/NewsBoldSDF.asset";
var src = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
if (src == null) return "no ttf";
var imp = (TrueTypeFontImporter)AssetImporter.GetAtPath(ttfPath); if (!imp.includeFontData) { imp.includeFontData = true; imp.SaveAndReimport(); }
if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(outPath) != null) AssetDatabase.DeleteAsset(outPath);
var fa = TMP_FontAsset.CreateFontAsset(src, 90, 9, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
fa.name = "NewsBoldSDF";
AssetDatabase.CreateAsset(fa, outPath);
fa.atlasTextures[0].name = "NewsBoldSDF Atlas"; AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
fa.material.name = "NewsBoldSDF Material"; AssetDatabase.AddObjectToAsset(fa.material, fa);
var so = new SerializedObject(fa); var p = so.FindProperty("m_ClearDynamicDataOnBuild"); if (p != null) { p.boolValue = true; so.ApplyModifiedPropertiesWithoutUndo(); }
EditorUtility.SetDirty(fa); AssetDatabase.SaveAssets();
return $"ok {AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(outPath)?.name} has 탈: {fa.HasCharacter('탈', false, true)}";
