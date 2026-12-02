using System.Linq;
using UnityEngine;
using UnityEditor;
string Avg(Texture t){ var rt=RenderTexture.GetTemporary(32,32,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB); Graphics.Blit(t,rt); var tex=new Texture2D(32,32,TextureFormat.RGBA32,false); RenderTexture.active=rt; tex.ReadPixels(new Rect(0,0,32,32),0,0); RenderTexture.active=null; RenderTexture.ReleaseTemporary(rt); var px=tex.GetPixels(); return $"({px.Average(p=>p.r):F2},{px.Average(p=>p.g):F2},{px.Average(p=>p.b):F2})"; }
var sb=new System.Text.StringBuilder();
foreach (var n in new[]{"M_Concrete_Damp","M_Room_SteelPlate","M_Metal_Painted","M_Room_BasementWall"}){
  var m=AssetDatabase.FindAssets(n+" t:Material").Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<Material>).First(x=>x.name==n);
  sb.AppendLine($"{n} base {m.GetColor("_BaseColor")} map {m.GetTexture("_BaseMap")?.name} avg {Avg(m.GetTexture("_BaseMap"))} scale {m.GetTextureScale("_BaseMap")} bumpScale {m.GetFloat("_BumpScale")} occlStr {m.GetFloat("_OcclusionStrength")} detail {m.GetTexture("_DetailAlbedoMap")?.name} kw {string.Join(",",m.shaderKeywords)}");
}
return sb.ToString();
