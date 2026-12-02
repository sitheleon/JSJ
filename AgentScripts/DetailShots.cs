// Play-mode close-ups for the detail pass: pump cabinet, a conduit wall, a fluorescent fitting. Writes Screenshots/Detail/*.png
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using Reservoir;

var sb = new StringBuilder();
var gsm = GameStateManager.Instance;
void Play() { if (gsm != null && gsm.IsReady && gsm.State != ReservoirGameState.Playing) gsm.SetState(ReservoirGameState.Playing); }
for (int i = 0; i < 20; i++) { Play(); await System.Threading.Tasks.Task.Yield(); }
var player = Object.FindAnyObjectByType<ReservoirFirstPersonController>();
var cam = player.PlayerCamera;
var torch = player.GetComponent<PlayerFlashlight>();
if (!torch.Owned) torch.Grant(true);
string dir = Path.GetFullPath("Screenshots/Detail"); Directory.CreateDirectory(dir);

void Shot(string name, Vector3 eye, Vector3 target)
{
    var cc = player.GetComponent<CharacterController>();
    cc.enabled = false;
    var flat = target - eye; flat.y = 0;
    player.transform.SetPositionAndRotation(eye - Vector3.up * 1.65f, Quaternion.LookRotation(flat));
    cc.enabled = true; Physics.SyncTransforms();
    cam.transform.rotation = Quaternion.LookRotation(target - eye);
    if (torch.torch != null) torch.torch.transform.rotation = cam.transform.rotation;
    var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
    cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
    var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
    RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = null;
    File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
    Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
    sb.Append(name + " ");
}

var pump = Object.FindAnyObjectByType<MainPumpController>().transform;
Shot("pump_front", pump.TransformPoint(0.3f, 1.65f, -2.6f), pump.TransformPoint(0, 1.45f, 0));
Shot("pump_close", pump.TransformPoint(-0.7f, 1.55f, -1.1f), pump.TransformPoint(-0.6f, 1.1f, 0));

// the B1 start corridor's left wall carries a conduit run: look at it obliquely from mid-corridor
var start = GameObject.Find("PlayerSpawn") != null ? GameObject.Find("PlayerSpawn").transform.position : new Vector3(1.6f, 0f, 3.5f);
var eye0 = new Vector3(1.0f, 1.65f, 5f);
if (Physics.Raycast(eye0, Vector3.left, out var wallHit, 6f))
    Shot("conduit_wall", eye0 + Vector3.left * (wallHit.distance - 1.4f), wallHit.point + Vector3.up * .9f + Vector3.forward * 2.5f);
else sb.Append("(no wall left of " + eye0 + ") ");
if (Physics.Raycast(eye0, Vector3.left, out var wh2, 6f))
    Shot("wall_base", eye0 + Vector3.left * (wh2.distance - 1.6f) + Vector3.down * .2f, new Vector3(wh2.point.x, .25f, wh2.point.z + 1.8f));
var lamp = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).FirstOrDefault(t => t.name == "DT_Fluorescent");
if (lamp != null) Shot("fitting", lamp.position + Vector3.down * 1.5f + Vector3.forward * 1.2f, lamp.position);
return sb.ToString();
