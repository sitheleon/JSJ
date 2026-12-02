using System.Linq;
using System.Text;
using UnityEngine;
using UnityEditor;

var sb = new StringBuilder();
var mats = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include).SelectMany(r => r.sharedMaterials).Where(m => m != null && m.shader.name == "Universal Render Pipeline/Lit" && m.IsKeywordEnabled("_METALLICSPECGLOSSMAP")).Distinct().ToList();
var cache = new System.Collections.Generic.Dictionary<Texture, Vector4>();
foreach (var m in mats)
{
    var t = m.GetTexture("_MetallicGlossMap");
    if (t == null) continue;
    if (!cache.TryGetValue(t, out var avg))
    {
        var rt = RenderTexture.GetTemporary(64, 64, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        Graphics.Blit(t, rt);
        var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false, true);
        RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 64, 64), 0, 0); RenderTexture.active = null; RenderTexture.ReleaseTemporary(rt);
        var px = tex.GetPixels();
        avg = new Vector4(px.Average(p => p.r), px.Average(p => p.g), px.Average(p => p.b), px.Average(p => p.a));
        cache[t] = avg; Object.DestroyImmediate(tex);
    }
    int users = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude).Count(r => r.sharedMaterials.Contains(m));
    sb.AppendLine($"{m.name,-28} users {users,4}  mask {t.name}  avg R(metal) {avg.x:F2} G {avg.y:F2} B {avg.z:F2} A(smooth) {avg.w:F2}  smoothScale {m.GetFloat("_Smoothness"):F2} occlMap {(m.GetTexture("_OcclusionMap") ? m.GetTexture("_OcclusionMap").name : "-")}");
}
return sb.ToString();
