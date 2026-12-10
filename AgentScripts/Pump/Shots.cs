// Play-mode shots of the B2 main pump → Screenshots/Pump/<tag>_*.png. Tag read from Logs/ClaudeBridge/pumptag.txt
using System.IO; using System.Linq; using System.Text; using UnityEngine; using Reservoir;
var sb = new StringBuilder();
string tag = File.Exists("Logs/ClaudeBridge/pumptag.txt") ? File.ReadAllText("Logs/ClaudeBridge/pumptag.txt").Trim() : "x";
var gsm = GameStateManager.Instance;
void Play() { if (gsm != null && gsm.IsReady && gsm.State != ReservoirGameState.Playing) gsm.SetState(ReservoirGameState.Playing); }
for (int i = 0; i < 20; i++) { Play(); await System.Threading.Tasks.Task.Yield(); }
var player = Object.FindAnyObjectByType<ReservoirFirstPersonController>();
var cam = player.PlayerCamera;
var torch = player.GetComponent<PlayerFlashlight>();
string dir = Path.GetFullPath("Screenshots/Pump"); Directory.CreateDirectory(dir);
void Shot(string name, Vector3 eye, Vector3 target, bool light)
{
    if (light && !torch.Owned) torch.Grant(true);
    var cc = player.GetComponent<CharacterController>(); cc.enabled = false;
    var flat = target - eye; flat.y = 0;
    player.transform.SetPositionAndRotation(eye - Vector3.up * 1.65f, Quaternion.LookRotation(flat));
    cc.enabled = true; Physics.SyncTransforms();
    cam.transform.rotation = Quaternion.LookRotation(target - eye);
    if (torch.torch != null) { torch.torch.transform.rotation = cam.transform.rotation; torch.torch.enabled = light; }
    var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
    cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
    var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
    RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = null;
    File.WriteAllBytes(Path.Combine(dir, tag + "_" + name + ".png"), tex.EncodeToPNG());
    Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
    sb.Append(name + " ");
}
var pump = Object.FindAnyObjectByType<MainPumpController>().transform;
Shot("front", pump.TransformPoint(0.2f, 1.65f, -3.2f), pump.TransformPoint(0, 1.4f, 0), true);
Shot("oblique", pump.TransformPoint(-2.2f, 1.65f, -2.4f), pump.TransformPoint(0, 1.3f, .3f), true);
Shot("close", pump.TransformPoint(-0.3f, 1.6f, -1.2f), pump.TransformPoint(0, 1.2f, 0), true);
Shot("wide", pump.TransformPoint(1.5f, 1.65f, -6f), pump.TransformPoint(0, 1.5f, 0), true);
var ray = new Ray(pump.TransformPoint(-0.5f, 1.6f, -1.5f), (pump.TransformPoint(-0.6f, 1.1f, 0.3f) - pump.TransformPoint(-0.5f, 1.6f, -1.5f)).normalized);
sb.Append(Physics.Raycast(ray, out var hh, 4f, ~0, QueryTriggerInteraction.Ignore) ? "| ray hits " + hh.collider.name + " pump=" + (hh.collider.GetComponentInParent<MainPumpController>() != null) : "| ray miss");
pump.GetComponent<MainPumpController>().RestoreSavedState(false);
sb.Append(" ON active " + pump.Find("Supply_ON").gameObject.activeInHierarchy + " OFF active " + pump.Find("Supply_OFF").gameObject.activeInHierarchy + " ");
for (int k = 0; k < 4; k++) { Shot("off_close", pump.TransformPoint(-0.3f, 1.6f, -1.2f), pump.TransformPoint(0, 1.2f, 0), true); await System.Threading.Tasks.Task.Yield(); }
return sb.ToString();
