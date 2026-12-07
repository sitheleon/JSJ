using System.Linq; using UnityEngine; using Reservoir;
var gsm = GameStateManager.Instance; if (gsm != null) gsm.SetState(ReservoirGameState.Playing);
var player = Object.FindAnyObjectByType<PlayerInteractor>(); var fpc = player.GetComponent<ReservoirFirstPersonController>(); fpc.SetCursorCaptured(true);
string prompt = player.CurrentPrompt; bool ok = player.InteractCurrent();
return $"prompt '{prompt}' interact {ok}";
