using UnityEngine; using Reservoir; using System.Reflection;
// args via env-less: edit constants below per shot
public static class Place {
 public static string Go(float x, float y, float z, float yaw, float pitch, bool torch) {
  var gsm = GameStateManager.Instance; if (gsm != null && gsm.State != ReservoirGameState.Playing) gsm.SetState(ReservoirGameState.Playing);
  var p = Object.FindAnyObjectByType<ReservoirFirstPersonController>();
  var cc = p.GetComponent<CharacterController>(); cc.enabled = false; p.transform.SetPositionAndRotation(new Vector3(x,y,z), Quaternion.Euler(0,yaw,0)); cc.enabled = true;
  typeof(ReservoirFirstPersonController).GetField("pitch", BindingFlags.NonPublic|BindingFlags.Instance).SetValue(p, pitch);
  var f = p.GetComponent<PlayerFlashlight>(); if (torch) { f.Grant(false); f.torch.enabled = true; } else if (f.torch) f.torch.enabled = false;
  var h = p.GetComponent<PlayerHealth>(); 
  return "ok " + p.transform.position + " state " + gsm?.State;
 }
 public static string Keep() { var gsm = GameStateManager.Instance; if (gsm != null && gsm.State != ReservoirGameState.Playing) gsm.SetState(ReservoirGameState.Playing); return "state " + gsm?.State + " t " + Time.time; }
}
