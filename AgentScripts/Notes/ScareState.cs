using System.Linq; using UnityEngine; using Reservoir;
var gsm = GameStateManager.Instance; if (gsm != null && gsm.State != ReservoirGameState.Playing) gsm.SetState(ReservoirGameState.Playing);
Time.timeScale = .02f;
var js = Object.FindObjectsByType<JumpScare>(FindObjectsInactive.Include).First(j => j.id == "b1_alley");
var cam = Object.FindAnyObjectByType<PlayerInteractor>().GetComponent<ReservoirFirstPersonController>().PlayerCamera;
return $"phantom active {js.phantom.activeSelf} dist {Vector3.Distance(js.phantom.transform.position, cam.transform.position):F1}";
