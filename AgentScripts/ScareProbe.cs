// Play-mode run of the SC_ scares: teleport into each trigger, look the way a player would, log what happens, grab frames → Screenshots/Scares
using System.IO; using System.Linq; using System.Text; using System.Threading.Tasks; using UnityEngine; using Reservoir;
var sb = new StringBuilder();
var gsm = GameStateManager.Instance;
void Play() { if (gsm != null && gsm.IsReady && gsm.State != ReservoirGameState.Playing) gsm.SetState(ReservoirGameState.Playing); }
async Task Frames(int n) { for (int i = 0; i < n; i++) { Play(); await Task.Yield(); } }
async Task<bool> Until(System.Func<bool> c, float secs) { var t = System.DateTime.Now; while ((System.DateTime.Now - t).TotalSeconds < secs) { Play(); if (c()) return true; await Task.Yield(); } return false; }
await Frames(30);
var player = Object.FindAnyObjectByType<ReservoirFirstPersonController>();
var cam = player.PlayerCamera; var cc = player.GetComponent<CharacterController>();
var torch = player.GetComponent<PlayerFlashlight>(); if (!torch.Owned) torch.Grant(true); torch.torch.enabled = true;
string dir = Path.GetFullPath("Screenshots/Scares"); Directory.CreateDirectory(dir);
void Shot(string name)
{
    var rt = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
    cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
    var tex = new Texture2D(960, 540, TextureFormat.RGB24, false); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); tex.Apply(); RenderTexture.active = null;
    File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG()); Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
}
void Put(Vector3 feet, Vector3 look)
{
    cc.enabled = false; var flat = look; flat.y = 0;
    player.transform.SetPositionAndRotation(feet, Quaternion.LookRotation(flat)); cc.enabled = true; Physics.SyncTransforms();
    cam.transform.rotation = Quaternion.LookRotation(look);
}
void Look(Vector3 dir) { var flat = dir; flat.y = 0; player.transform.rotation = Quaternion.LookRotation(flat); cam.transform.rotation = Quaternion.LookRotation(dir); }
var all = Object.FindObjectsByType<ScareEvent>(FindObjectsInactive.Include).ToDictionary(s => s.id);
Vector3 Feet(Component s) => s.transform.position + Vector3.down * 1.5f + Vector3.up * .05f;
void Kick(Component s) { s.SendMessage("OnTriggerEnter", cc, SendMessageOptions.DontRequireReceiver); }

// --- peek
{
    var s = all["b1_peek"]; Put(Feet(s), Vector3.back); await Frames(3);
    if (!s.Armed) { Kick(s); await Frames(2); }
    sb.Append($"peek armed={s.Armed} phantom={s.phantom.activeSelf} fired(looking away)={s.Fired}; ");
    await Until(() => false, 1.0f);
    sb.Append($"after 1s away fired={s.Fired}; ");
    var head = s.figureFrom + Vector3.up * 1.5f; Look(head - cam.transform.position);
    Shot("peek_1_seen");
    bool gone = await Until(() => !s.phantom.activeSelf, 6f);
    sb.Append($"looked → gone={gone} fired={s.Fired}; ");
    Shot("peek_2_after");
}
// --- charge
{
    var s = all["b2_charge"]; Put(Feet(s), Vector3.left + Vector3.forward * .0f); Look(Vector3.forward); await Frames(3);
    if (!s.Armed) { Kick(s); await Frames(2); }
    await Until(() => false, .8f);
    sb.Append($"\ncharge armed={s.Armed} fired(looking at wall)={s.Fired}; ");
    Look((s.figureFrom - Feet(s)).normalized);
    bool on = await Until(() => s.phantom.activeSelf, 6f);
    float minD = 99; int shots = 0;
    var t0 = System.DateTime.Now;
    while (s.phantom.activeSelf && (System.DateTime.Now - t0).TotalSeconds < 12)
    {
        Play(); var d = Vector3.Distance(s.phantom.transform.position, player.transform.position); minD = Mathf.Min(minD, d);
        if ((shots == 0 && d < 6.5f) || (shots == 1 && d < 3f)) Shot("charge_" + (++shots));
        await Task.Yield();
    }
    sb.Append($"looked east → fired={s.Fired} figure appeared={on} closest={minD:0.0} m, gone={!s.phantom.activeSelf}; ");
}
// --- torch death on the stair
{
    var s = all["stair_torch"]; torch.torch.enabled = true; float baseI = torch.torch.intensity;
    Put(Feet(s) + Vector3.back * .3f, Vector3.forward + Vector3.down * .5f); await Frames(3);
    if (!s.Armed) { Kick(s); await Frames(2); }
    bool dark = await Until(() => !torch.torch.enabled, 6f);
    bool breath = await Until(() => s.source.isPlaying, 6f);
    var behind = s.source.transform.position - cam.transform.position;
    sb.Append($"\ntorch fired={s.Fired} torchOff={dark} breathPlaying={breath} source behind dot={Vector3.Dot(cam.transform.forward, behind.normalized):0.00} dist={behind.magnitude:0.00}; ");
    Shot("torch_1_dark");
    torch.torch.enabled = true; await Frames(2); sb.Append($"F pressed→ still off={!torch.torch.enabled}; ");
    Look(-cam.transform.forward); 
    bool back = await Until(() => torch.torch.enabled && torch.torch.intensity >= baseI * .99f, 8f);
    await Until(() => false, .6f);
    sb.Append($"turned around → torch back={back}; ");
    Shot("torch_2_turned");
}
// --- pool splash (JumpScare)
{
    var j = Object.FindObjectsByType<JumpScare>(FindObjectsInactive.Include).First(x => x.id == "b2_pool");
    Put(j.transform.position + Vector3.down * 1.4f, Vector3.right + Vector3.back * .6f); await Frames(3);
    if (!j.Fired) { j.SendMessage("OnTriggerEnter", cc); await Frames(2); }
    await Until(() => false, .3f);
    sb.Append($"\npool fired={j.Fired} spray={j.burst.isPlaying} particles={j.burst.particleCount} audio={j.source.isPlaying}; ");
    Look(j.burst.transform.position + Vector3.up * .6f - cam.transform.position); Shot("pool_splash");
}
return sb.ToString();
