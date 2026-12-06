using System.Linq; using UnityEngine; using Reservoir;
var gsm = GameStateManager.Instance; if (gsm != null) gsm.SetState(ReservoirGameState.Playing);
var player = Object.FindAnyObjectByType<PlayerInteractor>(); var fpc = player.GetComponent<ReservoirFirstPersonController>();
player.GetComponent<PlayerHealth>().Invulnerable = true;
var js = Object.FindObjectsByType<JumpScare>().First(j => j.id == "b1_alley");
var cc = player.GetComponent<CharacterController>(); if (cc) cc.enabled = false;
var p = js.transform.position; player.transform.position = new Vector3(p.x, 0.05f, p.z - 1.5f); player.transform.rotation = Quaternion.LookRotation(Vector3.forward);
if (cc) cc.enabled = true; fpc.PlayerCamera.transform.localRotation = Quaternion.identity;
Time.timeScale = .02f;   // slow motion so the captures catch the rush
js.SendMessage("OnTriggerEnter", player.GetComponent<Collider>() ?? player.GetComponentInChildren<Collider>());
return "fired " + js.Fired + " at " + player.transform.position.ToString("F1");
