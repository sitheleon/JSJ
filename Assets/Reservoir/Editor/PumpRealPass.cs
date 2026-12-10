using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Reservoir.Editor
{
    /// <summary>
    /// Main pump realism pass (2026-12-10, user: "MainPump 너무 폴리곤만 합친 느낌, 게임 무드는 현실배경").
    /// Imports two CC0 Poly Haven models (utility_box_02 cabinet, modular_industrial_pipes_01 kit) as URP PBR
    /// (ARM → URP mask map), then rebuilds the B2 pump station visuals around MainPumpController — see PumpRealPass.Build.cs.
    /// </summary>
    public static partial class PumpRealPass
    {
        const string Models = "Assets/_Game/Realistic/Models";
        const string MatDir = "Assets/_Game/Realistic/Materials";
        public const string CabinetFbx = Models + "/utility_box_02/utility_box_02_1k.fbx";
        public const string PipesFbx = Models + "/modular_industrial_pipes_01/modular_industrial_pipes_01_1k.fbx";

        public static string Import()
        {
            var log = new List<string>();
            foreach (var id in new[] { "utility_box_02", "modular_industrial_pipes_01" })
            {
                string dir = Models + "/" + id;
                // textures: diff sRGB, nor_gl normal map, arm → *_mask_2k.png (URP: R metal, G AO, A smoothness)
                foreach (var arm in Directory.GetFiles(dir, "*_arm_2k.jpg").Select(p => p.Replace('\\', '/')))
                {
                    string mask = arm.Replace("_arm_", "_mask_").Replace(".jpg", ".png");
                    if (!File.Exists(mask))
                    {
                        var src = new Texture2D(2, 2); src.LoadImage(File.ReadAllBytes(arm));
                        var px = src.GetPixels32();
                        for (int i = 0; i < px.Length; i++) { var c = px[i]; px[i] = new Color32(c.b, c.r, 0, (byte)(255 - c.g)); }
                        var dst = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false); dst.SetPixels32(px); dst.Apply();
                        File.WriteAllBytes(mask, dst.EncodeToPNG());
                        UnityEngine.Object.DestroyImmediate(src); UnityEngine.Object.DestroyImmediate(dst);
                        AssetDatabase.ImportAsset(mask);
                        log.Add("mask " + Path.GetFileName(mask));
                    }
                }
                AssetDatabase.Refresh();
                foreach (var tp in Directory.GetFiles(dir).Where(p => p.EndsWith(".jpg") || p.EndsWith(".png")).Select(p => p.Replace('\\', '/')))
                {
                    if (!(AssetImporter.GetAtPath(tp) is TextureImporter ti)) continue;
                    string f = Path.GetFileName(tp);
                    bool normal = f.Contains("_nor_gl_"), mask = f.Contains("_mask_"), arm = f.Contains("_arm_");
                    var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                    bool srgb = !normal && !mask && !arm;
                    if (ti.textureType == type && ti.sRGBTexture == srgb && ti.maxTextureSize == 2048 && ti.anisoLevel == 4) continue;
                    ti.textureType = type; ti.sRGBTexture = srgb; ti.mipmapEnabled = true; ti.maxTextureSize = 2048; ti.anisoLevel = 4;
                    ti.textureCompression = TextureImporterCompression.Compressed;
                    ti.SaveAndReimport();
                }

                string fbx = AssetDatabase.FindAssets("t:Model", new[] { dir }).Select(AssetDatabase.GUIDToAssetPath).First();
                var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
                bool changed = false;
                if (!mi.bakeAxisConversion) { mi.bakeAxisConversion = true; changed = true; }
                if (mi.importAnimation) { mi.importAnimation = false; changed = true; }
                if (mi.importCameras || mi.importLights) { mi.importCameras = false; mi.importLights = false; changed = true; }
                if (!mi.isReadable) { mi.isReadable = true; changed = true; }   // pipe pieces are measured by vertex
                if (mi.materialImportMode != ModelImporterMaterialImportMode.ImportStandard) { mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; changed = true; }
                if (changed) mi.SaveAndReimport();

                var prefixes = Directory.GetFiles(dir, "*_diff_2k.jpg").Select(p => Path.GetFileNameWithoutExtension(p)).Select(n => n.Substring(0, n.IndexOf("_diff_", StringComparison.Ordinal))).ToList();
                var mats = new Dictionary<string, Material>();
                foreach (var prefix in prefixes)
                {
                    string mp = $"{MatDir}/M_{prefix}.mat";
                    var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
                    if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, mp); }
                    Texture2D T(string kind) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{prefix}_{kind}_2k.{(kind == "mask" ? "png" : "jpg")}");
                    m.SetColor("_BaseColor", Color.white);
                    m.SetTexture("_BaseMap", T("diff")); m.SetTexture("_MainTex", T("diff"));
                    m.SetTexture("_BumpMap", T("nor_gl")); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP");
                    m.SetTexture("_MetallicGlossMap", T("mask")); m.SetFloat("_SmoothnessTextureChannel", 0f);
                    m.SetFloat("_Metallic", 1f); m.SetFloat("_Smoothness", 1f); m.EnableKeyword("_METALLICSPECGLOSSMAP");
                    m.SetTexture("_OcclusionMap", T("mask")); m.SetFloat("_OcclusionStrength", 1f); m.EnableKeyword("_OCCLUSIONMAP");
                    EditorUtility.SetDirty(m);
                    mats[prefix] = m;
                }
                bool remapped = false;
                foreach (var emb in AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Material>())
                {
                    string n = emb.name.ToLowerInvariant();
                    var target = mats.FirstOrDefault(kv => n.Contains(kv.Key.Split('_').Last().ToLowerInvariant()) && kv.Key.Contains("group")).Value
                                 ?? mats.OrderBy(kv => kv.Key.Length).First().Value;
                    var key = new AssetImporter.SourceAssetIdentifier(typeof(Material), emb.name);
                    if (mi.GetExternalObjectMap().TryGetValue(key, out var ex) && ex == target) continue;
                    mi.AddRemap(key, target); remapped = true;
                    log.Add($"{emb.name} → {target.name}");
                }
                if (remapped) mi.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();
            return "import: " + string.Join("; ", log);
        }
    }
}
