using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;

var sb = new StringBuilder();
var rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
sb.AppendLine($"pipeline {AssetDatabase.GetAssetPath(rp)} quality level {QualitySettings.GetQualityLevel()} {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
sb.AppendLine($"HDR {rp.supportsHDR} msaa {rp.msaaSampleCount} renderScale {rp.renderScale} shadowDist {rp.shadowDistance} cascades {rp.shadowCascadeCount} mainShadowRes {rp.mainLightShadowmapResolution} addShadowRes {rp.additionalLightsShadowmapResolution} addLights {rp.additionalLightsRenderingMode} perObj {rp.maxAdditionalLightsCount} softShadows {rp.supportsSoftShadows}");
var rdField = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
foreach (ScriptableRendererData rd in (ScriptableRendererData[])rdField.GetValue(rp))
{
    if (rd == null) continue;
    sb.AppendLine($"renderer {AssetDatabase.GetAssetPath(rd)} features: {string.Join(", ", rd.rendererFeatures.Where(f=>f!=null).Select(f=>f.GetType().Name+(f.isActive?"":"(off)")))}");
    if (rd is UniversalRendererData urd) sb.AppendLine($"  path {urd.renderingMode} depthPriming {urd.depthPrimingMode}");
}
sb.AppendLine($"textureQuality(mipLimit) {QualitySettings.globalTextureMipmapLimit} aniso {QualitySettings.anisotropicFiltering} lodBias {QualitySettings.lodBias}");
var cam = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include).FirstOrDefault(c => c.name == "PlayerCamera");
if (cam != null) { var d = cam.GetUniversalAdditionalCameraData(); sb.AppendLine($"cam AA {d.antialiasing} {d.antialiasingQuality} post {d.renderPostProcessing} hdr {cam.allowHDR}"); }
sb.AppendLine($"reflection probes {Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Include).Length}, lights {Object.FindObjectsByType<Light>(FindObjectsInactive.Include).Length} (shadowed {Object.FindObjectsByType<Light>(FindObjectsInactive.Include).Count(l=>l.shadows!=LightShadows.None)}), lightmaps {LightmapSettings.lightmaps.Length}, ambient {RenderSettings.ambientMode} {RenderSettings.ambientLight}");
// materials used on renderers in scene: how many have normal maps
var mats = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include).SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().ToList();
sb.AppendLine($"scene materials {mats.Count}; with _BumpMap {mats.Count(m => m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") != null)}; with _OcclusionMap {mats.Count(m => m.HasProperty("_OcclusionMap") && m.GetTexture("_OcclusionMap") != null)}");
var byUse = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include).SelectMany(r => r.sharedMaterials.Where(m=>m!=null).Select(m => (m, area: r.bounds.size.x*r.bounds.size.z + r.bounds.size.y*(r.bounds.size.x+r.bounds.size.z)))).GroupBy(t=>t.m).Select(g=>(g.Key, a:g.Sum(t=>t.area))).OrderByDescending(t=>t.a).Take(25);
foreach (var (m, a) in byUse) sb.AppendLine($"  {a,8:0} m2  {m.name}  [{m.shader.name}] base {(m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") ? m.GetTexture("_BaseMap").name + " " + m.GetTexture("_BaseMap").width : "-")} normal {(m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") ? m.GetTexture("_BumpMap").name : "-")} tiling {(m.HasProperty("_BaseMap") ? m.GetTextureScale("_BaseMap").ToString("F2") : "")} smooth {(m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness").ToString("F2") : "")}");
return sb.ToString();
