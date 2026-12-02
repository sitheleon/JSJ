using System.IO; using System.Linq; using System.Text; using UnityEngine; using UnityEngine.Rendering.Universal; using Reservoir;
var tag = File.Exists("AgentScripts/Fb/shot_tag.txt") ? File.ReadAllText("AgentScripts/Fb/shot_tag.txt").Trim() : "x";
var sb = new StringBuilder();
var body = Object.FindAnyObjectByType<CorpsePose>(); var a = body.GetComponentInChildren<Animator>(true);
sb.AppendLine($"playing {Application.isPlaying} anim enabled {a.enabled}");
var st = a.GetCurrentAnimatorStateInfo(0); sb.AppendLine($"state death {st.IsName("Enemy_death")} hash {st.shortNameHash} t {st.normalizedTime:F2}");
foreach (var r in body.GetComponentsInChildren<SkinnedMeshRenderer>(true)) sb.AppendLine($" smr {r.name} en {r.enabled} bounds {r.bounds.center:F2} {r.bounds.size:F2}");
var hips = body.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name.EndsWith("Hips")); var head = body.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name.EndsWith("Head"));
sb.AppendLine($"hips {hips?.position:F2} head {head?.position:F2}");
var main = Object.FindAnyObjectByType<ReservoirFirstPersonController>().PlayerCamera;
var go = new GameObject("CS"){hideFlags=HideFlags.HideAndDontSave}; var cam = go.AddComponent<Camera>(); cam.CopyFrom(main); cam.enabled=false; cam.fieldOfView=60;
var d = go.AddComponent<UniversalAdditionalCameraData>(); d.renderPostProcessing=true; d.volumeLayerMask=~0;
var tl = go.AddComponent<Light>(); tl.type=LightType.Spot; tl.intensity=12; tl.range=30; tl.spotAngle=70;
var c = body.transform.position; 
var views = new[]{ c + new Vector3(1.6f,2.4f,1.6f), c + new Vector3(-1.6f,2.4f,-1.6f) };
var rt = new RenderTexture(960,540,24); var img = new Texture2D(960,540,TextureFormat.RGB24,false); Directory.CreateDirectory("Screenshots/Corpse");
for (int i=0;i<views.Length;i++){ cam.transform.SetPositionAndRotation(views[i], Quaternion.LookRotation(c+Vector3.up*.5f-views[i])); cam.targetTexture=rt; cam.Render(); RenderTexture.active=rt; img.ReadPixels(new Rect(0,0,960,540),0,0); img.Apply(); RenderTexture.active=null; File.WriteAllBytes($"Screenshots/Corpse/{tag}_{i}.png", img.EncodeToPNG()); }
cam.targetTexture=null; Object.DestroyImmediate(go);
return sb.ToString();
