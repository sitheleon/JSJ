using UnityEngine; using Reservoir;
GameStateManager.Instance.SetState(ReservoirGameState.Playing); Time.timeScale = 1;
var th = Object.FindAnyObjectByType<ChemlightThrower>(); th.Last.Ignite(); return "lit";
