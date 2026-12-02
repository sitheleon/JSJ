using System.IO; using System.Linq; using System.Text; using UnityEngine; using UnityEditor;
var sb = new StringBuilder();
var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Assets/clight.gltf");
if (asset == null) return "no asset";
var g = (GameObject)Object.Instantiate(asset); g.hideFlags = HideFlags.DontSave;
g.transform.position = new Vector3(0, -800, 0);
var rs = g.GetComponentsInChildren<Renderer>(true);
var all = rs[0].bounds; foreach (var r in rs) all.Encapsulate(r.bounds);
sb.AppendLine($"renderers {rs.Length} bounds c{all.center - g.transform.position:F1} s{all.size:F1}");
int verts = 0; foreach (var f in g.GetComponentsInChildren<MeshFilter>(true)) verts += f.sharedMesh.vertexCount;
sb.AppendLine("verts " + verts);
foreach (var r in rs.Where(r => !r.name.StartsWith("CapDeco") && r.name.Length > 1 || r.name=="Capsule" ))
  sb.AppendLine($" {r.transform.parent?.name}/{r.name} mat {r.sharedMaterial?.name} shader {r.sharedMaterial?.shader.name} c{r.bounds.center - g.transform.position:F1} s{r.bounds.size:F1}");
var deco = rs.Where(r=>r.name.StartsWith("CapDeco")).ToArray(); var db = deco[0].bounds; foreach(var d in deco) db.Encapsulate(d.bounds);
sb.AppendLine($" deco {deco.Length} c{db.center - g.transform.position:F1} s{db.size:F1}");
var fog = RenderSettings.fog; RenderSettings.fog = false;
var amb = RenderSettings.ambientMode; var sky=RenderSettings.ambientSkyColor; RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(.45f,.45f,.45f);
var lg = new GameObject("ClL"){hideFlags=HideFlags.HideAndDontSave}; var l = lg.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.6f; lg.transform.rotation = Quaternion.Euler(40, -30, 0);
var cg = new GameObject("ClC"){hideFlags=HideFlags.HideAndDontSave}; var cam = cg.AddComponent<Camera>(); cam.enabled=false; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.25f,.27f,.3f); cam.fieldOfView = 30; cam.nearClipPlane = 1; cam.farClipPlane = 50000;
var rt = new RenderTexture(900, 1200, 24); var img = new Texture2D(900, 1200, TextureFormat.RGB24, false);
float dist = all.size.magnitude * 2.1f;
var views = new (string,Vector3,float)[]{ ("front", new Vector3(0,.1f,-1), 1f), ("side", new Vector3(1,.1f,0),1f), ("back", new Vector3(0,.1f,1),1f), ("q", new Vector3(-1,.4f,1),1f), ("cap", new Vector3(1,.6f,-.6f), .35f), ("text", new Vector3(-1,0,-.15f), .55f) };
foreach (var (n, dir, zoom) in views) {
  var target = n=="cap" ? db.center : n=="text" ? all.center + Vector3.up*all.size.y*.1f : all.center;
  cam.transform.position = target + dir.normalized * dist * zoom; cam.transform.LookAt(target);
  cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; img.ReadPixels(new Rect(0,0,900,1200),0,0); img.Apply(); RenderTexture.active=null;
  File.WriteAllBytes($"Screenshots/Chemlight/model_{n}.png", img.EncodeToPNG());
}
cam.targetTexture = null; RenderSettings.fog = fog; RenderSettings.ambientMode = amb; RenderSettings.ambientSkyColor = sky;
Object.DestroyImmediate(cg); Object.DestroyImmediate(lg); Object.DestroyImmediate(g); rt.Release();
return sb.ToString();
