#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    /// <summary>Renders the three quickbar items from their pickup prefabs into Resources/HudIcons (ItemQuickbar loads them).</summary>
    public static class HudIconRender
    {
        const string IconOut = "Assets/Reservoir/Resources/HudIcons";
        const string Recovery = "Assets/Reservoir/Prefabs/Recovery/";

        [MenuItem("Reservoir/HUD/Render Item Icons")]
        static void Menu() => Debug.Log(Render());

        public static string Render()
        {
            var made = new List<string>();
            foreach (var (prefab, name, yaw, tilt) in new[] { (Recovery + "PF_WaterBottle.prefab", "water", 205f, 0f), (Recovery + "PF_Bacchus.prefab", "bacchus", 200f, 0f), (Recovery + "PF_Chemlight.prefab", "chemlight", 0f, 0f) })
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(prefab); if (asset == null) continue;
                var pru = new PreviewRenderUtility();
                try
                {
                    var go = pru.InstantiatePrefabInScene(asset);
                    foreach (var l in go.GetComponentsInChildren<Light>(true)) l.enabled = false;
                    foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                        r.sharedMaterials = r.sharedMaterials.Select(m =>
                        {
                            if (m == null || m.renderQueue < 2500 || !m.HasColor("_BaseColor")) return m;
                            var c = new Material(m) { hideFlags = HideFlags.HideAndDontSave }; var col = m.GetColor("_BaseColor");
                            c.SetColor("_BaseColor", col.grayscale < .15f && col.r > col.b ? new Color(.32f, .12f, .03f, .92f) : new Color(.8f, .88f, .95f, .42f));
                            return c;
                        }).ToArray();
                    go.transform.rotation = Quaternion.Euler(0, yaw, tilt);
                    var rs = go.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
                    var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    var cam = pru.camera; cam.fieldOfView = 18; cam.nearClipPlane = .01f; cam.farClipPlane = 20;
                    float size = Mathf.Max(b.size.y, b.size.x, b.size.z) * 1.12f;
                    float dist = size * .5f / Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad);
                    var dir = Quaternion.Euler(14, -20, 0) * Vector3.back;
                    cam.transform.position = b.center - dir * -dist; cam.transform.LookAt(b.center);
                    pru.lights[0].intensity = 1.25f; pru.lights[0].transform.rotation = Quaternion.Euler(35, -40, 0);
                    pru.lights[1].intensity = .7f; pru.lights[1].transform.rotation = Quaternion.Euler(-10, 150, 0);
                    pru.ambientColor = new Color(.32f, .33f, .35f);
                    Texture2D Shot(Color bg)
                    {
                        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = bg;
                        pru.BeginStaticPreview(new Rect(0, 0, 256, 256)); pru.Render(true);
                        return pru.EndStaticPreview();
                    }
                    var black = Shot(Color.black); var white = Shot(Color.white);
                    var pb = black.GetPixels(); var pw = white.GetPixels(); var outPx = new Color[pb.Length];
                    for (int i = 0; i < pb.Length; i++)
                    {
                        float a = Mathf.Clamp01(1f - ((pw[i].r - pb[i].r) + (pw[i].g - pb[i].g) + (pw[i].b - pb[i].b)) / 3f);
                        var c = a > .003f ? pb[i] / Mathf.Max(a, .35f) : Color.clear; c.r = Mathf.Min(c.r, 1); c.g = Mathf.Min(c.g, 1); c.b = Mathf.Min(c.b, 1); c.a = a; outPx[i] = c;
                    }
                    var icon = new Texture2D(black.width, black.height, TextureFormat.RGBA32, false); icon.SetPixels(outPx); icon.Apply();
                    string p = IconOut + "/" + name + ".png";
                    File.WriteAllBytes(p, icon.EncodeToPNG());
                    Object.DestroyImmediate(icon); Object.DestroyImmediate(black); Object.DestroyImmediate(white);
                    AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
                    var imp = (TextureImporter)AssetImporter.GetAtPath(p);
                    imp.textureType = TextureImporterType.Sprite; imp.alphaIsTransparency = true; imp.mipmapEnabled = false; imp.SaveAndReimport();
                    made.Add(name);
                }
                finally { pru.Cleanup(); }
            }
            return "HUD icons: " + string.Join(", ", made);
        }
    }
}
#endif
