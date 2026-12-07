using System.Linq; using System.Text; using UnityEngine; using Reservoir;
var sb = new StringBuilder(); System.IO.Directory.CreateDirectory("Screenshots/CaseNotesPaper");
var go = new GameObject("CN_ShotCam"); var cam = go.AddComponent<Camera>(); cam.fieldOfView = 60; cam.nearClipPlane = .05f;
var rt = new RenderTexture(1280, 720, 24); cam.targetTexture = rt;
foreach (var n in Object.FindObjectsByType<CaseNote>(FindObjectsInactive.Include)) {
  var t = n.transform; var read = -t.forward;
  foreach (var (tag, dist, side) in new[]{("near", 1.3f, 0f), ("far", 4.0f, 1.2f), ("angle", .7f, .75f)}) {
    var pos = t.position + read * dist + Vector3.Cross(Vector3.up, read) * side; pos.y = t.position.y + .15f;
    go.transform.position = pos; go.transform.rotation = Quaternion.LookRotation(t.position - pos);
    cam.Render(); RenderTexture.active = rt; var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0,0,1280,720),0,0); tex.Apply(); RenderTexture.active = null;
    System.IO.File.WriteAllBytes($"Screenshots/CaseNotesPaper/{n.noteId}_{tag}.png", tex.EncodeToPNG()); Object.DestroyImmediate(tex);
    // is the note visible from the player's side? ray from camera
    bool seen = Physics.Raycast(pos, t.position - pos, out var h, 10f, ~0, QueryTriggerInteraction.Ignore) && h.collider.gameObject == n.gameObject;
    sb.AppendLine($"{n.noteId} {tag} first hit {(h.collider ? h.collider.name : "none")} ok={seen}");
  }
}
cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
return sb.ToString();
