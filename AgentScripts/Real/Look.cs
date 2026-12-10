// Play-mode close-ups of the drinks, the ammo box and a normal HUD frame. Writes Screenshots/Real/<tag>_*.png
using System.IO; using System.Linq; using System.Text; using UnityEngine; using Reservoir;
var tag = File.Exists("Logs/ClaudeBridge/realtag.txt") ? File.ReadAllText("Logs/ClaudeBridge/realtag.txt").Trim() : "before";
var sb = new StringBuilder();
var gsm = GameStateManager.Instance;
void Play() { if (gsm != null && gsm.IsReady && gsm.State != ReservoirGameState.Playing) gsm.SetState(ReservoirGameState.Playing); }
for (int i = 0; i < 20; i++) { Play(); await System.Threading.Tasks.Task.Yield(); }
var player = Object.FindAnyObjectByType<ReservoirFirstPersonController>();
player.GetComponent<PlayerHealth>().Invulnerable = true;
var cam = player.PlayerCamera;
var torch = player.GetComponent<PlayerFlashlight>(); if (!torch.Owned) torch.Grant(true);
foreach (var e in Object.FindObjectsByType<EnemyAI>(FindObjectsSortMode.None)) e.gameObject.SetActive(false);
string dir = Path.GetFullPath("Screenshots/Real"); Directory.CreateDirectory(dir);
void Place(Vector3 eye, Vector3 target) {
 var cc = player.GetComponent<CharacterController>(); cc.enabled = false;
 var flat = target - eye; flat.y = 0;
 player.transform.SetPositionAndRotation(eye - Vector3.up * 1.65f, Quaternion.LookRotation(flat));
 cc.enabled = true; Physics.SyncTransforms();
 cam.transform.rotation = Quaternion.LookRotation(target - eye);
 if (torch.torch != null) torch.torch.transform.rotation = cam.transform.rotation;
}
Camera shotCam = null; Light spot = null;
void Shot(string name, Vector3 eye, Vector3 target) {
 if (shotCam == null) {
  shotCam = Object.Instantiate(cam.gameObject).GetComponent<Camera>();
  foreach (Transform c in shotCam.transform.Cast<Transform>().ToArray()) Object.Destroy(c.gameObject);
  foreach (var mb in shotCam.GetComponents<MonoBehaviour>()) if (!(mb is UnityEngine.Rendering.Universal.UniversalAdditionalCameraData)) Object.Destroy(mb);
  var al = shotCam.GetComponent<AudioListener>(); if (al) Object.Destroy(al);
  shotCam.enabled = false; shotCam.nearClipPlane = .02f;
  spot = new GameObject("ShotTorch").AddComponent<Light>(); spot.type = LightType.Spot; spot.spotAngle = 60; spot.innerSpotAngle = 25; spot.range = 15; spot.intensity = torch.torch != null ? torch.torch.intensity : 3.8f; spot.color = torch.torch != null ? torch.torch.color : Color.white; spot.shadows = LightShadows.Soft;
 }
 shotCam.transform.position = eye; shotCam.transform.LookAt(target);
 spot.transform.position = eye + shotCam.transform.right * .18f - shotCam.transform.up * .12f; spot.transform.LookAt(target);
 bool torchWas = torch.torch != null && torch.torch.enabled; if (torch.torch) torch.torch.enabled = false; spot.enabled = true;
 var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
 shotCam.targetTexture = rt; for (int i = 0; i < 6; i++) shotCam.Render(); shotCam.targetTexture = null;
 if (torch.torch) torch.torch.enabled = torchWas; spot.enabled = false;
 var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
 RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = null;
 File.WriteAllBytes(Path.Combine(dir, tag + "_" + name + ".png"), tex.EncodeToPNG());
 Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
 sb.Append(name + " ");
}
void Close(string name, Transform t, float dist) {
 var r = t.GetComponentsInChildren<Renderer>().Where(x => x.enabled).ToArray();
 var b = r.Length > 0 ? r.Select(x => x.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; }) : new Bounds(t.position, Vector3.one * .3f);
 var c0 = b.center; var flat = new Vector3(.6f, 0, -.8f).normalized;
 // what a standing player sees (eye 1.6 m, ~1 m away, torch at full strength), then a gentle crouched close-up
 Shot(name, new Vector3(c0.x, b.min.y + 1.6f, c0.z) + flat * 1.0f, c0);
 float keep = spot != null ? spot.intensity : 3.8f; if (spot != null) spot.intensity = keep * .35f;
 Shot(name + "_close", c0 + flat * dist + Vector3.up * dist * .6f, c0);
 if (spot != null) spot.intensity = keep;
 sb.Append($"[{t.name} size {b.size.x:F2}x{b.size.y:F2}x{b.size.z:F2}] ");
}
var rec = Object.FindObjectsByType<RecoveryPickup>(FindObjectsSortMode.None);
foreach (var g in rec.GroupBy(x => x.name.Split(' ')[0].Split('_')[0] + "_" + x.GetType().Name)) sb.Append($"{g.Key}:{g.Count()} ");
var water = rec.FirstOrDefault(x => x.name.Contains("Water")); var bacchus = rec.FirstOrDefault(x => x.name.Contains("Bacchus"));
sb.AppendLine("\nrec names: " + string.Join(",", rec.Select(x => x.name).Distinct().Take(12)));
if (water) Close("water", water.transform, .4f);
if (bacchus) Close("bacchus", bacchus.transform, .3f);
var chem = rec.FirstOrDefault(x => x.name.Contains("Chemlight")); if (chem) Close("chemlight", chem.transform, .35f);
var ammo = Object.FindObjectsByType<AmmoPickup>(FindObjectsSortMode.None);
sb.AppendLine("\nammo: " + string.Join(",", ammo.Select(x => x.name).Distinct().Take(8)) + " n " + ammo.Length);
if (ammo.Length > 0) Close("ammo", ammo[0].transform, .38f);
// HUD: a real frame of the game view at spawn
var sp = GameObject.Find("PlayerSpawn");
Place(sp != null ? sp.transform.position + Vector3.up * 1.65f : new Vector3(1.6f, 1.65f, 3.5f), (sp != null ? sp.transform.position : new Vector3(1.6f, 0, 3.5f)) + new Vector3(0, 1.5f, 6f));
for (int i = 0; i < 10; i++) { Play(); await System.Threading.Tasks.Task.Yield(); }
ScreenCapture.CaptureScreenshot(Path.Combine(dir, tag + "_hud.png"));
for (int i = 0; i < 5; i++) await System.Threading.Tasks.Task.Yield();
return sb.ToString();
