using System.IO; using UnityEngine.Rendering; using UnityEngine.Rendering.Universal;
using UnityEngine; using Reservoir;
public static class TorchShots { public static string Run() {
 var fp = Object.FindAnyObjectByType<FlashlightPickup>(FindObjectsInactive.Include); var p = fp.transform.position;
 // hide ceilings for the top view
 var hidden = new System.Collections.Generic.List<Renderer>();
 foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.enabled && r.bounds.min.y > 2.2f) { r.enabled = false; hidden.Add(r); }

 foreach (var r in hidden) r.enabled = true;
 Shot.Take("approach2", new Vector3(p.x - 8f, 1.6f, 30.7f), new Vector3(p.x + 4f, 1.2f, 30.7f));
 Shot.Take("at2", new Vector3(p.x - 1.8f, 1.6f, 29.6f), p);
 return "ok";
}}
public static class Shot {
 public static void Take(string name, Vector3 pos, Vector3 lookAt, bool ortho = false, float size = 12f, float fov = 70f) {
  var go = new GameObject("TmpShotCam") { hideFlags = HideFlags.HideAndDontSave };
  var c = go.AddComponent<Camera>(); c.enabled = false; c.nearClipPlane = .05f; c.farClipPlane = 200f; c.fieldOfView = fov; c.orthographic = ortho; c.orthographicSize = size;
  go.transform.position = pos; go.transform.LookAt(lookAt, ortho ? Vector3.forward : Vector3.up);
  var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
  var req = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
  if (RenderPipeline.SupportsRenderRequest(c, req)) RenderPipeline.SubmitRenderRequest(c, req); else { c.targetTexture = rt; c.Render(); }
  var tex = new Texture2D(1280, 720, TextureFormat.RGBA32, false); var prev = RenderTexture.active; RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = prev;
  string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "Fb2")); Directory.CreateDirectory(dir);
  File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
  Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
 }
}
