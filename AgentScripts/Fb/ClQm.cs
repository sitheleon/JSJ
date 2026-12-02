using System.Linq; using UnityEngine; using Reservoir;
var s = Object.FindObjectsByType<ThrownChemlight>(FindObjectsSortMode.None).First(x=>x.name=="DryStick");
var r = s.GetComponentsInChildren<MeshRenderer>()[0]; var b = new MaterialPropertyBlock(); r.GetPropertyBlock(b);
var m = r.sharedMaterials[0];
return $"{r.name} mats {string.Join(",", r.sharedMaterials.Select(x=>x.name))} base {m.GetColor("_BaseColor")} emisKw {m.IsKeywordEnabled("_EMISSION")} mpb {b.GetColor("_EmissionColor")} lodgroup {s.GetComponentInChildren<LODGroup>().GetLODs()[0].renderers[0].name}";
