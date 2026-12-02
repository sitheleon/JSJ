using UnityEngine; using Reservoir; using System.Text;
var fp = Object.FindAnyObjectByType<FlashlightPickup>(FindObjectsInactive.Include); var sb = new StringBuilder();
sb.AppendLine($"pickup {fp.transform.position} active {fp.gameObject.activeInHierarchy} rot {fp.transform.rotation.eulerAngles} up {fp.transform.up}");
foreach (var l in fp.GetComponentsInChildren<Light>(true)) sb.AppendLine($"{l.name} en {l.enabled} act {l.gameObject.activeInHierarchy} {l.type} int {l.intensity} range {l.range} pos {l.transform.position} fwd {l.transform.forward} mode {l.lightmapBakeType} renderMode {l.renderMode}");
var asset = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset; sb.AppendLine("maxAdditional " + asset.maxAdditionalLightsCount + " mode " + asset.additionalLightsRenderingMode);
return sb.ToString();
