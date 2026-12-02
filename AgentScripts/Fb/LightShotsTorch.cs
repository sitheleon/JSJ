using System.IO; using System.Linq; using System.Text; using UnityEngine; using UnityEngine.Rendering.Universal; using Reservoir;
var tag = System.IO.File.Exists("AgentScripts/Fb/shot_tag.txt") ? System.IO.File.ReadAllText("AgentScripts/Fb/shot_tag.txt").Trim() : "x";
var sb = new StringBuilder();
var main = Object.FindAnyObjectByType<ReservoirFirstPersonController>().PlayerCamera;
var go = new GameObject("LightShotCam"){hideFlags=HideFlags.HideAndDontSave}; var cam = go.AddComponent<Camera>(); cam.CopyFrom(main); cam.enabled=false;
var d = go.AddComponent<UniversalAdditionalCameraData>(); d.renderPostProcessing=true; d.volumeLayerMask=~0;
var lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude).Where(l=>l.type==LightType.Point && l.GetComponentInParent<ReservoirFirstPersonController>()==null).ToList();
var b1 = lights.Where(l=>l.transform.position.y>-3).OrderByDescending(l=>l.intensity).First();
var b2 = lights.Where(l=>l.transform.position.y<-3 && l.transform.position.y>-10).OrderByDescending(l=>l.intensity).First();
var views = new (Vector3 pos, Vector3 look)[] {
  (main.transform.position, main.transform.position + main.transform.forward*10),
  (b1.transform.position + new Vector3(0,-1.2f,-5f), b1.transform.position + new Vector3(0,-1.5f,0)),
  (b2.transform.position + new Vector3(0,-1.2f,-5f), b2.transform.position + new Vector3(0,-1.5f,0)) };
var tg=new GameObject("T"){hideFlags=HideFlags.HideAndDontSave}; tg.transform.SetParent(go.transform,false); tg.transform.localPosition=new Vector3(.14f,-.13f,.08f); var tl=tg.AddComponent<Light>(); var pf=Object.FindAnyObjectByType<PlayerFlashlight>(FindObjectsInactive.Include); tl.type=LightType.Spot; tl.intensity=pf.intensity; tl.range=pf.range; tl.spotAngle=58; tl.innerSpotAngle=22; tl.shadows=LightShadows.Soft;
var rt = new RenderTexture(960,540,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB); var img = new Texture2D(960,540,TextureFormat.RGB24,false);
Directory.CreateDirectory("Screenshots/Lighting");
for (int i=0;i<views.Length;i++){
  cam.transform.SetPositionAndRotation(views[i].pos, Quaternion.LookRotation(views[i].look-views[i].pos)); cam.targetTexture=rt; cam.Render();
  RenderTexture.active=rt; img.ReadPixels(new Rect(0,0,960,540),0,0); img.Apply(); RenderTexture.active=null;
  var px = img.GetPixels(); float lum = px.Average(c=>c.r*.2126f+c.g*.7152f+c.b*.0722f);
  File.WriteAllBytes($"Screenshots/Lighting/{tag}_{i}.png", img.EncodeToPNG()); sb.AppendLine($"{tag}_{i} lum {lum:0.000}"); }
cam.targetTexture=null; Object.DestroyImmediate(go); rt.Release();
return sb.ToString();
